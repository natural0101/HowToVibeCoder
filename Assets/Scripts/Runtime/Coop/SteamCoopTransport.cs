using System;
using System.Collections.Generic;
using System.Text;
using HowToVibeCoder.Core;
using Steamworks;
using UnityEngine;

namespace HowToVibeCoder.Coop
{
    /// <summary>
    /// Steamworks.NET P2P Transport & Friends Lobby manager for up to 3 players.
    /// - Safely skips SteamAPI.Init() in Application.isBatchMode or when Steam client is closed,
    ///   allowing seamless LAN / offline fallback without ever crashing.
    /// - Channel 0: UTF-8 JSON gameplay/state packets.
    /// - Channel 1: Compressed Steam Voice packets for SteamProximityVoice.
    /// </summary>
    public sealed class SteamCoopTransport : MonoBehaviour
    {
        public static SteamCoopTransport Instance { get; private set; }

        private const int ChannelJson = 0;
        private const int ChannelVoice = 1;
        private const int MaxPacketsPerChannelPerFrame = 64;
        private const int MaxPacketBufferSize = 262144;

        public bool IsSteamAvailable { get; private set; }
        public bool InSteamLobby { get; private set; }
        public bool IsLobbyOwner { get; private set; }
        public ulong CurrentLobbyId { get; private set; }
        public ulong LocalSteamId { get; private set; }
        public string LocalSteamName { get; private set; } = string.Empty;
        public int LobbyMemberCount { get; private set; }
        private CoopStatusMessage _lastStatus = new CoopStatusMessage("Подключаем Steam…", "Connecting to Steam…", "正在连接 Steam…");
        public string LastStatus => _lastStatus.Text;

        public event Action<ulong, string> OnJsonPacketReceived;
        public event Action<int> OnLobbyMembersChanged;
        public event Action<ulong, byte[], int> OnVoicePacketReceived;

        private bool _steamInitialized;
        private bool _pendingOpenInviteOverlay;
        private bool _shuttingDown;

        private Callback<LobbyCreated_t> _cbLobbyCreated;
        private Callback<LobbyEnter_t> _cbLobbyEnter;
        private Callback<GameLobbyJoinRequested_t> _cbGameLobbyJoinRequested;
        private Callback<LobbyChatUpdate_t> _cbLobbyChatUpdate;
        private Callback<P2PSessionRequest_t> _cbP2PSessionRequest;
        private Callback<P2PSessionConnectFail_t> _cbP2PSessionConnectFail;

        private CallResult<LobbyCreated_t> _crLobbyCreated;
        private CallResult<LobbyEnter_t> _crLobbyEnter;

        private byte[] _jsonRecvBuffer = new byte[16384];
        private byte[] _voiceRecvBuffer = new byte[16384];

        private readonly List<ulong> _otherMemberIds = new List<ulong>(3);
        private readonly List<string> _memberNames = new List<string>(3);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
            SteamProximityVoice.EnsureInstance();
        }

        public static SteamCoopTransport EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<SteamCoopTransport>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            var go = new GameObject("SteamCoopTransport");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<SteamCoopTransport>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent == null)
            {
                if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            }

            InitializeSteam();
        }

        private void InitializeSteam()
        {
            if (Application.isBatchMode)
            {
                IsSteamAvailable = false;
                _lastStatus = new CoopStatusMessage("Steam отключён в этом режиме. Доступна локальная сеть.", "Steam is disabled in this mode. LAN is available.", "此模式已禁用 Steam，可使用局域网。");
                Debug.Log("[SteamCoopTransport] Batchmode detected — skipping SteamAPI.Init().");
                return;
            }

            try
            {
                if (!Packsize.Test())
                {
                    IsSteamAvailable = false;
                    _lastStatus = new CoopStatusMessage("Модуль Steam несовместим. Доступна локальная сеть.", "Steam module is incompatible. LAN is available.", "Steam 模块不兼容，可使用局域网。");
                    Debug.LogWarning("[SteamCoopTransport] Steamworks Packsize.Test() failed.");
                    return;
                }

                if (!DllCheck.Test())
                {
                    IsSteamAvailable = false;
                    _lastStatus = new CoopStatusMessage("Модуль Steam не загрузился. Доступна локальная сеть.", "Steam module could not load. LAN is available.", "无法加载 Steam 模块，可使用局域网。");
                    Debug.LogWarning("[SteamCoopTransport] Steamworks DllCheck.Test() failed.");
                    return;
                }

                if (!SteamAPI.Init())
                {
                    IsSteamAvailable = false;
                    _lastStatus = new CoopStatusMessage("Steam не подключён. Можно играть по локальной сети.", "Steam is offline. You can play over LAN.", "Steam 未连接，可通过局域网联机。");
                    Debug.Log("[SteamCoopTransport] SteamAPI.Init() returned false (Steam not running). Using LAN / Offline mode.");
                    return;
                }

                _steamInitialized = true;
                IsSteamAvailable = true;
                LocalSteamId = SteamUser.GetSteamID().m_SteamID;
                LocalSteamName = SteamFriends.GetPersonaName();
                if (string.IsNullOrWhiteSpace(LocalSteamName)) LocalSteamName = $"Steam #{LocalSteamId % 10000:0000}";
                _lastStatus = new CoopStatusMessage("Steam подключён: {0}", "Steam connected: {0}", "Steam 已连接：{0}", LocalSteamName);

                try
                {
                    SteamNetworking.AllowP2PPacketRelay(true);
                }
                catch
                {
                    // Relay preference is best-effort
                }

                RegisterCallbacks();
                CheckCommandLineLobbyJoin();
                Debug.Log($"[SteamCoopTransport] Steam initialized: {LocalSteamName} ({LocalSteamId})");
            }
            catch (Exception ex)
            {
                _steamInitialized = false;
                IsSteamAvailable = false;
                _lastStatus = new CoopStatusMessage("Steam недоступен. Доступна локальная сеть. Причина: {0}", "Steam unavailable. LAN is available. Reason: {0}", "Steam 不可用，可使用局域网。原因：{0}", ex.GetType().Name);
                Debug.LogWarning($"[SteamCoopTransport] Steam initialization skipped: {ex.Message}");
            }
        }

        private void RegisterCallbacks()
        {
            _cbLobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            _cbLobbyEnter = Callback<LobbyEnter_t>.Create(OnLobbyEnter);
            _cbGameLobbyJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);
            _cbLobbyChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
            _cbP2PSessionRequest = Callback<P2PSessionRequest_t>.Create(OnP2PSessionRequest);
            _cbP2PSessionConnectFail = Callback<P2PSessionConnectFail_t>.Create(OnP2PSessionConnectFail);

            _crLobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreatedCallResult);
            _crLobbyEnter = CallResult<LobbyEnter_t>.Create(OnLobbyEnterCallResult);
        }

        private void CheckCommandLineLobbyJoin()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], "+connect_lobby", StringComparison.OrdinalIgnoreCase) &&
                        ulong.TryParse(args[i + 1], out ulong lobbyId) && lobbyId != 0)
                    {
                        JoinLobby(lobbyId);
                        break;
                    }
                }
            }
            catch
            {
                // Ignore malformed command-line arguments
            }
        }

        public void CreateFriendsLobby(int maxMembers = 3)
        {
            if (!IsSteamAvailable)
            {
                _lastStatus = new CoopStatusMessage("Steam не подключён. Создай комнату в локальной сети.", "Steam is offline. Create a LAN room.", "Steam 未连接，请创建局域网房间。");
                return;
            }

            try
            {
                if (InSteamLobby)
                {
                    LeaveLobby();
                }

                int clampedMax = Mathf.Clamp(maxMembers, 2, 3);
                _lastStatus = new CoopStatusMessage("Создаём комнату Steam для друзей…", "Creating a Steam room for friends…", "正在创建 Steam 好友房间…");
                SteamAPICall_t handle = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, clampedMax);
                _crLobbyCreated?.Set(handle);
            }
            catch (Exception ex)
            {
                _pendingOpenInviteOverlay = false;
                _lastStatus = new CoopStatusMessage("Не удалось создать комнату Steam: {0}", "Could not create the Steam room: {0}", "无法创建 Steam 房间：{0}", ex.Message);
                Debug.LogWarning($"[SteamCoopTransport] CreateFriendsLobby failed: {ex.Message}");
            }
        }

        public void JoinLobby(ulong lobbyId)
        {
            if (!IsSteamAvailable)
            {
                _lastStatus = new CoopStatusMessage("Для входа в комнату Steam запусти клиент Steam.", "Start Steam to join a Steam room.", "请启动 Steam 客户端以加入 Steam 房间。");
                return;
            }

            if (lobbyId == 0)
            {
                _lastStatus = new CoopStatusMessage("Не удалось найти комнату: неверный номер Steam.", "Could not find the room: invalid Steam room ID.", "无法找到房间：Steam 房间编号无效。");
                return;
            }

            try
            {
                if (InSteamLobby && CurrentLobbyId != lobbyId)
                {
                    LeaveLobby();
                }

                _lastStatus = new CoopStatusMessage("Подключаемся к комнате Steam…", "Joining the Steam room…", "正在加入 Steam 房间…");
                SteamAPICall_t handle = SteamMatchmaking.JoinLobby(new CSteamID(lobbyId));
                _crLobbyEnter?.Set(handle);
            }
            catch (Exception ex)
            {
                _lastStatus = new CoopStatusMessage("Не удалось войти в комнату Steam: {0}", "Could not join the Steam room: {0}", "无法加入 Steam 房间：{0}", ex.Message);
                Debug.LogWarning($"[SteamCoopTransport] JoinLobby failed: {ex.Message}");
            }
        }

        public void LeaveLobby()
        {
            _pendingOpenInviteOverlay = false;
            if (!IsSteamAvailable)
            {
                ResetLobbyState();
                return;
            }

            try
            {
                if (InSteamLobby && CurrentLobbyId != 0)
                {
                    for (int i = 0; i < _otherMemberIds.Count; i++)
                    {
                        try
                        {
                            SteamNetworking.CloseP2PSessionWithUser(new CSteamID(_otherMemberIds[i]));
                        }
                        catch
                        {
                            // Best-effort P2P session cleanup
                        }
                    }

                    SteamMatchmaking.LeaveLobby(new CSteamID(CurrentLobbyId));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] LeaveLobby error: {ex.Message}");
            }
            finally
            {
                ResetLobbyState();
                _lastStatus = IsSteamAvailable
                    ? new CoopStatusMessage("Steam подключён: {0}", "Steam connected: {0}", "Steam 已连接：{0}", LocalSteamName)
                    : new CoopStatusMessage("Steam не подключён. Доступна локальная сеть.", "Steam is offline. LAN is available.", "Steam 未连接，可使用局域网。");
                OnLobbyMembersChanged?.Invoke(0);
            }
        }

        public void OpenInviteOverlay()
        {
            if (!IsSteamAvailable)
            {
                _lastStatus = new CoopStatusMessage("Steam не подключён. Пригласи друзей по IP.", "Steam is offline. Invite friends by IP address.", "Steam 未连接，请通过 IP 地址邀请好友。");
                return;
            }

            try
            {
                if (InSteamLobby && CurrentLobbyId != 0)
                {
                    SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(CurrentLobbyId));
                    _lastStatus = new CoopStatusMessage("Открыто окно приглашения друзей в Steam.", "Steam friend invitations are open.", "Steam 好友邀请窗口已打开。");
                }
                else
                {
                    _pendingOpenInviteOverlay = true;
                    CreateFriendsLobby(3);
                }
            }
            catch (Exception ex)
            {
                _pendingOpenInviteOverlay = false;
                _lastStatus = new CoopStatusMessage("Не удалось открыть приглашения Steam: {0}", "Could not open Steam invitations: {0}", "无法打开 Steam 邀请窗口：{0}", ex.Message);
                Debug.LogWarning($"[SteamCoopTransport] OpenInviteOverlay failed: {ex.Message}");
            }
        }

        public void BroadcastJson(string json, bool reliable = false)
        {
            if (!IsSteamAvailable || !InSteamLobby || string.IsNullOrEmpty(json)) return;

            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                EP2PSend sendType = reliable ? EP2PSend.k_EP2PSendReliable : EP2PSend.k_EP2PSendUnreliableNoDelay;

                for (int i = 0; i < _otherMemberIds.Count; i++)
                {
                    ulong targetId = _otherMemberIds[i];
                    if (targetId == 0 || targetId == LocalSteamId) continue;
                    SteamNetworking.SendP2PPacket(new CSteamID(targetId), bytes, (uint)bytes.Length, sendType, ChannelJson);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] BroadcastJson error: {ex.Message}");
            }
        }

        public void SendJsonToHost(string json, bool reliable = false)
        {
            if (!IsSteamAvailable || !InSteamLobby || CurrentLobbyId == 0 || string.IsNullOrEmpty(json)) return;

            try
            {
                CSteamID owner = SteamMatchmaking.GetLobbyOwner(new CSteamID(CurrentLobbyId));
                if (owner.m_SteamID == 0 || owner.m_SteamID == LocalSteamId) return;

                byte[] bytes = Encoding.UTF8.GetBytes(json);
                EP2PSend sendType = reliable ? EP2PSend.k_EP2PSendReliable : EP2PSend.k_EP2PSendUnreliableNoDelay;
                SteamNetworking.SendP2PPacket(owner, bytes, (uint)bytes.Length, sendType, ChannelJson);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] SendJsonToHost error: {ex.Message}");
            }
        }

        public void BroadcastVoiceCompressed(byte[] buffer, int length)
        {
            if (!IsSteamAvailable || !InSteamLobby || buffer == null || length <= 0) return;

            int sendLen = Mathf.Min(length, buffer.Length);
            try
            {
                for (int i = 0; i < _otherMemberIds.Count; i++)
                {
                    ulong targetId = _otherMemberIds[i];
                    if (targetId == 0 || targetId == LocalSteamId) continue;
                    SteamNetworking.SendP2PPacket(
                        new CSteamID(targetId),
                        buffer,
                        (uint)sendLen,
                        EP2PSend.k_EP2PSendUnreliableNoDelay,
                        ChannelVoice);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] BroadcastVoiceCompressed error: {ex.Message}");
            }
        }

        public string[] GetMemberNames()
        {
            if (!IsSteamAvailable)
            {
                return Array.Empty<string>();
            }

            if (!InSteamLobby || CurrentLobbyId == 0)
            {
                return string.IsNullOrEmpty(LocalSteamName) ? Array.Empty<string>() : new[] { LocalSteamName };
            }

            var names = _memberNames.ToArray();
            for (int i = 0; i < names.Length; i++)
                if (string.IsNullOrWhiteSpace(names[i])) names[i] = LocalizationDB.Format("Игрок №{0}", i + 1);
            return names;
        }

        public ulong[] GetOtherMemberIds()
        {
            if (!IsSteamAvailable || !InSteamLobby || _otherMemberIds.Count == 0)
            {
                return Array.Empty<ulong>();
            }

            return _otherMemberIds.ToArray();
        }

        private void Update()
        {
            if (!IsSteamAvailable || !_steamInitialized || _shuttingDown) return;

            try
            {
                SteamAPI.RunCallbacks();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] RunCallbacks error: {ex.Message}");
                return;
            }

            DrainJsonPackets();
            DrainVoicePackets();
        }

        private void DrainJsonPackets()
        {
            try
            {
                int processed = 0;
                while (processed < MaxPacketsPerChannelPerFrame &&
                       SteamNetworking.IsP2PPacketAvailable(out uint msgSize, ChannelJson))
                {
                    processed++;
                    if (msgSize == 0) continue;

                    if (msgSize > MaxPacketBufferSize)
                    {
                        byte[] discard = new byte[Mathf.Min((int)msgSize, MaxPacketBufferSize)];
                        SteamNetworking.ReadP2PPacket(discard, (uint)discard.Length, out _, out _, ChannelJson);
                        continue;
                    }

                    EnsureBufferCapacity(ref _jsonRecvBuffer, (int)msgSize);
                    if (SteamNetworking.ReadP2PPacket(_jsonRecvBuffer, (uint)_jsonRecvBuffer.Length, out uint bytesRead, out CSteamID sender, ChannelJson))
                    {
                        if (bytesRead == 0 || sender.m_SteamID == LocalSteamId) continue;
                        string json = Encoding.UTF8.GetString(_jsonRecvBuffer, 0, (int)bytesRead);
                        OnJsonPacketReceived?.Invoke(sender.m_SteamID, json);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] DrainJsonPackets error: {ex.Message}");
            }
        }

        private void DrainVoicePackets()
        {
            try
            {
                int processed = 0;
                while (processed < MaxPacketsPerChannelPerFrame &&
                       SteamNetworking.IsP2PPacketAvailable(out uint msgSize, ChannelVoice))
                {
                    processed++;
                    if (msgSize == 0) continue;

                    if (msgSize > MaxPacketBufferSize)
                    {
                        byte[] discard = new byte[Mathf.Min((int)msgSize, MaxPacketBufferSize)];
                        SteamNetworking.ReadP2PPacket(discard, (uint)discard.Length, out _, out _, ChannelVoice);
                        continue;
                    }

                    EnsureBufferCapacity(ref _voiceRecvBuffer, (int)msgSize);
                    if (SteamNetworking.ReadP2PPacket(_voiceRecvBuffer, (uint)_voiceRecvBuffer.Length, out uint bytesRead, out CSteamID sender, ChannelVoice))
                    {
                        if (bytesRead == 0 || sender.m_SteamID == LocalSteamId) continue;
                        OnVoicePacketReceived?.Invoke(sender.m_SteamID, _voiceRecvBuffer, (int)bytesRead);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] DrainVoicePackets error: {ex.Message}");
            }
        }

        private void OnLobbyCreatedCallResult(LobbyCreated_t cb, bool ioFailure)
        {
            if (ioFailure)
            {
                _pendingOpenInviteOverlay = false;
                _lastStatus = new CoopStatusMessage("Steam не ответил при создании комнаты. Попробуй ещё раз.", "Steam did not respond while creating the room. Try again.", "创建房间时 Steam 未响应，请重试。");
                return;
            }
            OnLobbyCreated(cb);
        }

        private void OnLobbyCreated(LobbyCreated_t cb)
        {
            if (!IsSteamAvailable) return;

            if (cb.m_eResult != EResult.k_EResultOK)
            {
                _pendingOpenInviteOverlay = false;
                _lastStatus = new CoopStatusMessage("Не удалось создать комнату Steam: {0}", "Could not create the Steam room: {0}", "无法创建 Steam 房间：{0}", cb.m_eResult);
                Debug.LogWarning($"[SteamCoopTransport] LobbyCreated failed: {cb.m_eResult}");
                return;
            }

            bool alreadyTracked = InSteamLobby && CurrentLobbyId == cb.m_ulSteamIDLobby;
            CurrentLobbyId = cb.m_ulSteamIDLobby;
            InSteamLobby = CurrentLobbyId != 0;

            if (InSteamLobby && !alreadyTracked)
            {
                try
                {
                    var lobby = new CSteamID(CurrentLobbyId);
                    SteamMatchmaking.SetLobbyData(lobby, "game", "HowToVibeCoder");
                    SteamMatchmaking.SetLobbyData(lobby, "host", LocalSteamName);
                    SteamMatchmaking.SetLobbyJoinable(lobby, true);
                }
                catch
                {
                    // Metadata is optional
                }

                RefreshLobbyState();
                TryOpenPendingInviteOverlay();
            }
        }

        private void OnLobbyEnterCallResult(LobbyEnter_t cb, bool ioFailure)
        {
            if (ioFailure)
            {
                _pendingOpenInviteOverlay = false;
                _lastStatus = new CoopStatusMessage("Steam не ответил при входе в комнату. Попробуй ещё раз.", "Steam did not respond while joining the room. Try again.", "加入房间时 Steam 未响应，请重试。");
                return;
            }
            OnLobbyEnter(cb);
        }

        private void OnLobbyEnter(LobbyEnter_t cb)
        {
            if (!IsSteamAvailable) return;

            if (cb.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                _pendingOpenInviteOverlay = false;
                ResetLobbyState();
                _lastStatus = new CoopStatusMessage("Не удалось войти в комнату Steam: {0}", "Could not join the Steam room: {0}", "无法加入 Steam 房间：{0}", (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse);
                Debug.LogWarning($"[SteamCoopTransport] LobbyEnter failed: {cb.m_EChatRoomEnterResponse}");
                return;
            }

            CurrentLobbyId = cb.m_ulSteamIDLobby;
            InSteamLobby = CurrentLobbyId != 0;
            RefreshLobbyState();
            TryOpenPendingInviteOverlay();
        }

        private void OnGameLobbyJoinRequested(GameLobbyJoinRequested_t cb)
        {
            if (!IsSteamAvailable) return;
            if (cb.m_steamIDLobby.m_SteamID != 0)
            {
                Debug.Log($"[SteamCoopTransport] Accepting Steam friend invite -> lobby {cb.m_steamIDLobby.m_SteamID}");
                JoinLobby(cb.m_steamIDLobby.m_SteamID);
            }
        }

        private void OnLobbyChatUpdate(LobbyChatUpdate_t cb)
        {
            if (!IsSteamAvailable || !InSteamLobby || cb.m_ulSteamIDLobby != CurrentLobbyId) return;
            RefreshLobbyState();
        }

        private void OnP2PSessionRequest(P2PSessionRequest_t cb)
        {
            if (!IsSteamAvailable || !InSteamLobby || CurrentLobbyId == 0) return;

            try
            {
                if (IsMemberOfCurrentLobby(cb.m_steamIDRemote.m_SteamID))
                {
                    SteamNetworking.AcceptP2PSessionWithUser(cb.m_steamIDRemote);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] AcceptP2PSession error: {ex.Message}");
            }
        }

        private void OnP2PSessionConnectFail(P2PSessionConnectFail_t cb)
        {
            Debug.LogWarning($"[SteamCoopTransport] P2P connect fail with {cb.m_steamIDRemote.m_SteamID} (err={cb.m_eP2PSessionError})");
        }

        private void TryOpenPendingInviteOverlay()
        {
            if (!_pendingOpenInviteOverlay || !InSteamLobby || CurrentLobbyId == 0) return;
            _pendingOpenInviteOverlay = false;

            try
            {
                SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(CurrentLobbyId));
                _lastStatus = new CoopStatusMessage("Комната Steam готова. Пригласи друзей в открытом окне.", "Steam room ready. Invite friends in the open window.", "Steam 房间已就绪，请在打开的窗口中邀请好友。");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] Delayed invite overlay error: {ex.Message}");
            }
        }

        private bool IsMemberOfCurrentLobby(ulong steamId)
        {
            if (!IsSteamAvailable || !InSteamLobby || CurrentLobbyId == 0 || steamId == 0) return false;

            try
            {
                var lobby = new CSteamID(CurrentLobbyId);
                int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
                for (int i = 0; i < count; i++)
                {
                    if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == steamId)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Ignore query failure
            }

            return false;
        }

        private void RefreshLobbyState()
        {
            _otherMemberIds.Clear();
            _memberNames.Clear();

            if (!IsSteamAvailable || !InSteamLobby || CurrentLobbyId == 0)
            {
                LobbyMemberCount = 0;
                IsLobbyOwner = false;
                OnLobbyMembersChanged?.Invoke(0);
                return;
            }

            try
            {
                var lobby = new CSteamID(CurrentLobbyId);
                CSteamID owner = SteamMatchmaking.GetLobbyOwner(lobby);
                IsLobbyOwner = owner.m_SteamID == LocalSteamId;

                int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
                LobbyMemberCount = Mathf.Max(0, count);

                int nameLimit = Mathf.Min(count, 3);
                for (int i = 0; i < count; i++)
                {
                    CSteamID member = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                    ulong memberId = member.m_SteamID;
                    if (memberId == 0) continue;

                    if (memberId != LocalSteamId)
                    {
                        _otherMemberIds.Add(memberId);
                    }

                    if (_memberNames.Count < nameLimit)
                    {
                        string persona = memberId == LocalSteamId
                            ? LocalSteamName
                            : SteamFriends.GetFriendPersonaName(member);
                        _memberNames.Add(persona);
                    }
                }

                _lastStatus = IsLobbyOwner
                    ? new CoopStatusMessage("Комната Steam: ты ведущий, игроков {0}/3", "Steam room: you are the host, {0}/3 players", "Steam 房间：你是房主，{0}/3 名玩家", LobbyMemberCount)
                    : new CoopStatusMessage("Комната Steam: ты гость, игроков {0}/3", "Steam room: you are a guest, {0}/3 players", "Steam 房间：你是访客，{0}/3 名玩家", LobbyMemberCount);
                OnLobbyMembersChanged?.Invoke(LobbyMemberCount);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] RefreshLobbyState error: {ex.Message}");
            }
        }

        private void ResetLobbyState()
        {
            InSteamLobby = false;
            IsLobbyOwner = false;
            CurrentLobbyId = 0;
            LobbyMemberCount = 0;
            _otherMemberIds.Clear();
            _memberNames.Clear();
        }

        private static void EnsureBufferCapacity(ref byte[] buffer, int needed)
        {
            if (buffer != null && buffer.Length >= needed) return;
            int nextSize = buffer != null ? buffer.Length : 4096;
            while (nextSize < needed && nextSize < MaxPacketBufferSize)
            {
                nextSize *= 2;
            }
            buffer = new byte[Mathf.Min(Mathf.Max(nextSize, needed), MaxPacketBufferSize)];
        }

        private void ShutdownSteam()
        {
            if (_shuttingDown) return;
            _shuttingDown = true;

            try
            {
                if (InSteamLobby)
                {
                    LeaveLobby();
                }
            }
            catch
            {
                // Ignore shutdown errors
            }

            DisposeCallbacks();

            if (_steamInitialized)
            {
                _steamInitialized = false;
                IsSteamAvailable = false;
                try
                {
                    SteamAPI.Shutdown();
                }
                catch
                {
                    // Ignore shutdown errors
                }
            }
        }

        private void DisposeCallbacks()
        {
            try { _cbLobbyCreated?.Dispose(); } catch { }
            try { _cbLobbyEnter?.Dispose(); } catch { }
            try { _cbGameLobbyJoinRequested?.Dispose(); } catch { }
            try { _cbLobbyChatUpdate?.Dispose(); } catch { }
            try { _cbP2PSessionRequest?.Dispose(); } catch { }
            try { _cbP2PSessionConnectFail?.Dispose(); } catch { }
            try { _crLobbyCreated?.Dispose(); } catch { }
            try { _crLobbyEnter?.Dispose(); } catch { }

            _cbLobbyCreated = null;
            _cbLobbyEnter = null;
            _cbGameLobbyJoinRequested = null;
            _cbLobbyChatUpdate = null;
            _cbP2PSessionRequest = null;
            _cbP2PSessionConnectFail = null;
            _crLobbyCreated = null;
            _crLobbyEnter = null;
        }

        private void OnApplicationQuit()
        {
            if (Instance == this)
            {
                ShutdownSteam();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                ShutdownSteam();
                Instance = null;
            }
        }
    }
}
