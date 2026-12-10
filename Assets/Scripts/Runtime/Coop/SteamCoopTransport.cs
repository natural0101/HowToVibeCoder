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
        public bool IsLobbyOwner => InSteamLobby && LobbyOwnerId != 0 && LobbyOwnerId == LocalSteamId;
        public ulong LobbyOwnerId { get; private set; }
        public bool IsRoomPending => _requestedRoom.HasValue;
        public ulong CurrentLobbyId { get; private set; }
        public ulong LocalSteamId { get; private set; }
        public string LocalSteamName { get; private set; } = string.Empty;
        public int LobbyMemberCount { get; private set; }
        private CoopStatusMessage _lastStatus = new CoopStatusMessage("Подключаем Steam…", "Connecting to Steam…", "正在连接 Steam…");
        public string LastStatus => _lastStatus.Text;
        internal CoopStatusMessage RoomStatus => _lastStatus;

        public event Action<ulong, string> OnJsonPacketReceived;
        public event Action<int> OnLobbyMembersChanged;
        public event Action<ulong, byte[], int> OnVoicePacketReceived;

        private bool _steamInitialized;
        private bool _pendingOpenInviteOverlay;
        private bool _shuttingDown;

        // Only one native operation at a time; null = no room, zero = create, otherwise join by ID.
        private ulong? _requestedRoom;
        private RoomOperation _inFlight;
        private ulong _unclaimedLobby;
        private readonly List<IDisposable> _roomCallbacks = new List<IDisposable>();

        private sealed class RoomOperation
        {
            public ulong Target;
            public float Deadline;
            public IDisposable Callback;
            public bool Cancelled;
        }
        private int _roomCapacity = LanCoopSession.MaxPlayers;
        private int _lanGuestCount;

        private Callback<SteamServersDisconnected_t> _cbDisconnected;
        private Callback<GameLobbyJoinRequested_t> _cbGameLobbyJoinRequested;
        private Callback<LobbyChatUpdate_t> _cbLobbyChatUpdate;
        private Callback<P2PSessionRequest_t> _cbP2PSessionRequest;
        private Callback<P2PSessionConnectFail_t> _cbP2PSessionConnectFail;

        private byte[] _jsonRecvBuffer = new byte[16384];
        private byte[] _voiceRecvBuffer = new byte[16384];

        private readonly List<ulong> _otherMemberIds = new List<ulong>(3);
        private readonly List<(ulong Id, string Name)> _members = new List<(ulong, string)>(3);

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
                if (_steamInitialized)
                {
                    DisposeCallbacks();
                    SteamAPI.Shutdown();
                }
                _steamInitialized = false;
                IsSteamAvailable = false;
                _lastStatus = new CoopStatusMessage("Steam недоступен. Доступна локальная сеть. Причина: {0}", "Steam unavailable. LAN is available. Reason: {0}", "Steam 不可用，可使用局域网。原因：{0}", ex.GetType().Name);
                Debug.LogWarning($"[SteamCoopTransport] Steam initialization skipped: {ex.Message}");
            }
        }

        private void RegisterCallbacks()
        {
            _cbDisconnected = Callback<SteamServersDisconnected_t>.Create(OnSteamDisconnected);
            _cbGameLobbyJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);
            _cbLobbyChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
            _cbP2PSessionRequest = Callback<P2PSessionRequest_t>.Create(OnP2PSessionRequest);
            _cbP2PSessionConnectFail = Callback<P2PSessionConnectFail_t>.Create(OnP2PSessionConnectFail);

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

            if (IsLobbyOwner || _requestedRoom == 0) return;
            if (InSteamLobby) LeaveLobby();
            _roomCapacity = Mathf.Clamp(maxMembers, 1, LanCoopSession.MaxPlayers);
            _lastStatus = new CoopStatusMessage("Создаём комнату Steam для друзей…", "Creating a Steam room for friends…", "正在创建 Steam 好友房间…");
            _requestedRoom = 0;
            StartRequestedRoom();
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

            if (CurrentLobbyId == lobbyId || _requestedRoom == lobbyId) return;
            if (InSteamLobby) LeaveLobby();
            _pendingOpenInviteOverlay = false;
            _roomCapacity = LanCoopSession.MaxPlayers;
            _lastStatus = new CoopStatusMessage("Подключаемся к комнате Steam…", "Joining the Steam room…", "正在加入 Steam 房间…");
            _requestedRoom = lobbyId;
            StartRequestedRoom();
        }

        private void StartRequestedRoom()
        {
            ReleaseUnclaimedLobby();
            if (!_requestedRoom.HasValue || _inFlight != null) return;
            var operation = new RoomOperation { Target = _requestedRoom.Value, Deadline = Time.realtimeSinceStartup + 15f };
            _inFlight = operation;
            try
            {
                bool creating = operation.Target == 0;
                SteamAPICall_t handle = creating
                    ? SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, SteamMemberLimit)
                    : SteamMatchmaking.JoinLobby(new CSteamID(operation.Target));
                if (handle == SteamAPICall_t.Invalid)
                {
                    FinishRoomRequest(operation, 0);
                    return;
                }

                if (creating)
                {
                    var result = CallResult<LobbyCreated_t>.Create((cb, failed) =>
                        FinishRoomRequest(operation, !failed && cb.m_eResult == EResult.k_EResultOK ? cb.m_ulSteamIDLobby : 0));
                    operation.Callback = result;
                    _roomCallbacks.Add(result);
                    result.Set(handle);
                }
                else
                {
                    var result = CallResult<LobbyEnter_t>.Create((cb, failed) =>
                    {
                        var response = (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse;
                        FinishRoomRequest(operation,
                            !failed && response == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess ? cb.m_ulSteamIDLobby : 0,
                            !failed && response == EChatRoomEnterResponse.k_EChatRoomEnterResponseFull);
                    });
                    operation.Callback = result;
                    _roomCallbacks.Add(result);
                    result.Set(handle);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] Room request failed: {ex.Message}");
                FinishRoomRequest(operation, 0);
            }
        }

        public void LeaveLobby()
        {
            CloseRoom(new CoopStatusMessage("Steam подключён: {0}", "Steam connected: {0}", "Steam 已连接：{0}", LocalSteamName));
        }

        private void CloseRoom(CoopStatusMessage status)
        {
            _lanGuestCount = 0;
            _pendingOpenInviteOverlay = false;
            if (!InSteamLobby && !IsRoomPending) return;
            if (_inFlight != null) _inFlight.Cancelled = true;
            _requestedRoom = null;
            ReleaseUnclaimedLobby();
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
                _lastStatus = status;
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
                    if (!IsRoomPending) CreateFriendsLobby();
                }
            }
            catch (Exception ex)
            {
                _pendingOpenInviteOverlay = false;
                _lastStatus = new CoopStatusMessage("Не удалось открыть приглашения. Проверь оверлей Steam.", "Could not open invitations. Check the Steam overlay.", "无法打开邀请窗口，请检查 Steam 叠加界面。");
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

            return Array.ConvertAll(GetLobbyMembers(), member => member.Name);
        }

        public (ulong Id, string Name)[] GetLobbyMembers()
        {
            var members = _members.ToArray();
            for (int i = 0; i < members.Length; i++)
                if (string.IsNullOrWhiteSpace(members[i].Name))
                    members[i].Name = LocalizationDB.Format("Игрок №{0}", i + 1);
            return members;
        }

        public bool IsOtherLobbyMember(ulong steamId) => _otherMemberIds.Contains(steamId);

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

            if (_inFlight != null && Time.realtimeSinceStartup >= _inFlight.Deadline)
                FinishRoomRequest(_inFlight, 0, timedOut: true);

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
                    if (msgSize > MaxPacketBufferSize)
                    {
                        SteamNetworking.ReadP2PPacket(_jsonRecvBuffer, (uint)_jsonRecvBuffer.Length, out _, out _, ChannelJson);
                        continue;
                    }

                    EnsureBufferCapacity(ref _jsonRecvBuffer, (int)msgSize);
                    if (SteamNetworking.ReadP2PPacket(_jsonRecvBuffer, (uint)_jsonRecvBuffer.Length, out uint bytesRead, out CSteamID sender, ChannelJson))
                    {
                        if (bytesRead == 0 || !IsOtherLobbyMember(sender.m_SteamID)) continue;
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
                    if (msgSize > MaxPacketBufferSize)
                    {
                        SteamNetworking.ReadP2PPacket(_voiceRecvBuffer, (uint)_voiceRecvBuffer.Length, out _, out _, ChannelVoice);
                        continue;
                    }

                    EnsureBufferCapacity(ref _voiceRecvBuffer, (int)msgSize);
                    if (SteamNetworking.ReadP2PPacket(_voiceRecvBuffer, (uint)_voiceRecvBuffer.Length, out uint bytesRead, out CSteamID sender, ChannelVoice))
                    {
                        if (bytesRead == 0 || !IsOtherLobbyMember(sender.m_SteamID)) continue;
                        OnVoicePacketReceived?.Invoke(sender.m_SteamID, _voiceRecvBuffer, (int)bytesRead);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] DrainVoicePackets error: {ex.Message}");
            }
        }

        private void ReleaseUnclaimedLobby()
        {
            if (_unclaimedLobby == 0 || _requestedRoom == _unclaimedLobby) return;
            if (CurrentLobbyId != _unclaimedLobby)
                SteamMatchmaking.LeaveLobby(new CSteamID(_unclaimedLobby));
            _unclaimedLobby = 0;
        }

        private void FinishRoomRequest(RoomOperation operation, ulong lobbyId, bool full = false, bool timedOut = false)
        {
            // Keep a timed-out result registered: Steam may still complete its native join later.
            if (!timedOut && operation.Callback != null)
            {
                _roomCallbacks.Remove(operation.Callback);
                operation.Callback.Dispose();
                operation.Callback = null;
            }

            bool current = operation == _inFlight;
            if (current) _inFlight = null;
            if (!current || operation.Cancelled || operation.Target != _requestedRoom)
            {
                if (lobbyId != 0 && CurrentLobbyId != lobbyId)
                {
                    // A retry into the same lobby may already own this native membership.
                    if (_requestedRoom == lobbyId) _unclaimedLobby = lobbyId;
                    else SteamMatchmaking.LeaveLobby(new CSteamID(lobbyId));
                }
                StartRequestedRoom();
                return;
            }

            _requestedRoom = null;
            if (lobbyId == 0)
            {
                _pendingOpenInviteOverlay = false;
                ReleaseUnclaimedLobby();
                if (operation.Target == 0)
                    _lastStatus = new CoopStatusMessage("Не удалось создать комнату Steam. Попробуй ещё раз.", "Could not create the Steam room. Try again.", "无法创建 Steam 房间，请重试。");
                else if (full)
                    _lastStatus = new CoopStatusMessage("В комнате Steam нет свободных мест.", "The Steam room is full.", "Steam 房间已满。");
                else
                    _lastStatus = new CoopStatusMessage("Не удалось войти в комнату Steam. Проверь приглашение и попробуй ещё раз.", "Could not join the Steam room. Check the invitation and try again.", "无法加入 Steam 房间，请检查邀请后重试。");
                OnLobbyMembersChanged?.Invoke(0);
                return;
            }

            CurrentLobbyId = lobbyId;
            InSteamLobby = true;
            ReleaseUnclaimedLobby();
            if (operation.Target == 0)
            {
                var lobby = new CSteamID(lobbyId);
                try
                {
                    SteamMatchmaking.SetLobbyData(lobby, "game", "HowToVibeCoder");
                    SteamMatchmaking.SetLobbyData(lobby, "host", LocalSteamName);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SteamCoopTransport] Optional room metadata unavailable: {ex.Message}");
                }
            }
            RefreshLobbyState();
            TryOpenPendingInviteOverlay();
        }

        private void OnSteamDisconnected(SteamServersDisconnected_t cb)
        {
            CloseRoom(new CoopStatusMessage("Соединение со Steam потеряно. Проверь подключение и войди снова.", "Steam disconnected. Check your connection and rejoin.", "Steam 连接已断开，请检查网络后重新加入。"));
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
            if (cb.m_ulSteamIDUserChanged == LocalSteamId &&
                (cb.m_rgfChatMemberStateChange & (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered) == 0)
            {
                CloseRoom(new CoopStatusMessage("Ты больше не в комнате Steam.", "You are no longer in the Steam room.", "你已离开 Steam 房间。"));
                return;
            }
            RefreshLobbyState();
        }

        private void OnP2PSessionRequest(P2PSessionRequest_t cb)
        {
            if (!IsSteamAvailable || !InSteamLobby || CurrentLobbyId == 0) return;

            try
            {
                if (IsOtherLobbyMember(cb.m_steamIDRemote.m_SteamID))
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
            if (!IsOtherLobbyMember(cb.m_steamIDRemote.m_SteamID)) return;
            Debug.LogWarning($"[SteamCoopTransport] P2P connect fail with {cb.m_steamIDRemote.m_SteamID} (err={cb.m_eP2PSessionError})");
            if (cb.m_steamIDRemote.m_SteamID == LobbyOwnerId)
                CloseRoom(new CoopStatusMessage("Связь с ведущим потеряна. Войди в комнату Steam снова.", "Lost contact with the host. Rejoin the Steam room.", "与房主的连接已断开，请重新加入 Steam 房间。"));
            else
                SteamNetworking.CloseP2PSessionWithUser(cb.m_steamIDRemote);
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
                _lastStatus = new CoopStatusMessage("Не удалось открыть приглашения. Проверь оверлей Steam.", "Could not open invitations. Check the Steam overlay.", "无法打开邀请窗口，请检查 Steam 叠加界面。");
                Debug.LogWarning($"[SteamCoopTransport] Delayed invite overlay error: {ex.Message}");
            }
        }

        private int SteamMemberLimit => Mathf.Clamp(_roomCapacity - _lanGuestCount, 1, LanCoopSession.MaxPlayers);

        public void SetLanGuestCount(int count)
        {
            int bounded = Mathf.Clamp(count, 0, LanCoopSession.MaxPlayers - 1);
            if (_lanGuestCount == bounded) return;
            _lanGuestCount = bounded;
            if (IsLobbyOwner) SteamMatchmaking.SetLobbyMemberLimit(new CSteamID(CurrentLobbyId), SteamMemberLimit);
        }

        private void RefreshLobbyState()
        {
            try
            {
                var lobby = new CSteamID(CurrentLobbyId);
                int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
                ulong ownerId = SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID;
                if (count < 1 || count > LanCoopSession.MaxPlayers || ownerId == 0)
                {
                    CloseRoom(new CoopStatusMessage("Комната Steam недоступна. Выбери комнату на 1–3 игроков.", "Steam room unavailable. Choose a room for 1–3 players.", "Steam 房间不可用，请选择 1 至 3 人房间。"));
                    return;
                }

                _members.Clear();
                for (int i = 0; i < count; i++)
                {
                    var member = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                    if (member.m_SteamID == 0) continue;
                    string name = member.m_SteamID == LocalSteamId ? LocalSteamName : SteamFriends.GetFriendPersonaName(member);
                    _members.Add((member.m_SteamID, name));
                }

                if (!_members.Exists(member => member.Id == LocalSteamId))
                {
                    CloseRoom(new CoopStatusMessage("Ты больше не в комнате Steam.", "You are no longer in the Steam room.", "你已离开 Steam 房间。"));
                    return;
                }
                foreach (ulong previous in _otherMemberIds)
                    if (!_members.Exists(member => member.Id == previous))
                        SteamNetworking.CloseP2PSessionWithUser(new CSteamID(previous));

                _otherMemberIds.Clear();
                foreach (var member in _members)
                    if (member.Id != LocalSteamId) _otherMemberIds.Add(member.Id);
                LobbyMemberCount = _members.Count;
                LobbyOwnerId = ownerId;
                if (IsLobbyOwner && SteamMatchmaking.GetLobbyMemberLimit(lobby) != SteamMemberLimit)
                    SteamMatchmaking.SetLobbyMemberLimit(lobby, SteamMemberLimit);

                _lastStatus = IsLobbyOwner
                    ? new CoopStatusMessage("Комната Steam: ты ведущий, игроков {0}/3", "Steam room: you are the host, {0}/3 players", "Steam 房间：你是房主，{0}/3 名玩家", LobbyMemberCount)
                    : new CoopStatusMessage("Комната Steam: ты гость, игроков {0}/3", "Steam room: you are a guest, {0}/3 players", "Steam 房间：你是访客，{0}/3 名玩家", LobbyMemberCount);
                OnLobbyMembersChanged?.Invoke(LobbyMemberCount);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] RefreshLobbyState error: {ex.Message}");
                CloseRoom(new CoopStatusMessage("Не удалось обновить комнату Steam. Войди снова.", "Could not refresh the Steam room. Rejoin to reconnect.", "无法刷新 Steam 房间，请重新加入。"));
            }
        }

        private void ResetLobbyState()
        {
            InSteamLobby = false;
            LobbyOwnerId = 0;
            CurrentLobbyId = 0;
            LobbyMemberCount = 0;
            _otherMemberIds.Clear();
            _members.Clear();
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
                if (InSteamLobby || IsRoomPending)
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
            try { _cbDisconnected?.Dispose(); } catch { }
            try { _cbGameLobbyJoinRequested?.Dispose(); } catch { }
            try { _cbLobbyChatUpdate?.Dispose(); } catch { }
            try { _cbP2PSessionRequest?.Dispose(); } catch { }
            try { _cbP2PSessionConnectFail?.Dispose(); } catch { }
            foreach (var callback in _roomCallbacks) callback.Dispose();
            _roomCallbacks.Clear();
            _inFlight = null;

            _cbDisconnected = null;
            _cbGameLobbyJoinRequested = null;
            _cbLobbyChatUpdate = null;
            _cbP2PSessionRequest = null;
            _cbP2PSessionConnectFail = null;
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
