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
    /// - Skip native Steam startup in batch and review sessions. During ordinary
    ///   play, fall back to LAN when Steam is unavailable.
    /// - Channel 0: UTF-8 JSON gameplay/state packets.
    /// - Channel 1: Compressed Steam Voice packets for SteamProximityVoice.
    /// </summary>
    public sealed class SteamCoopTransport : MonoBehaviour
    {
        public static SteamCoopTransport Instance { get; private set; }

        private const int ChannelJson = 0;
        private const int ChannelVoice = 1;
        private const int MaxPacketsPerChannelPerFrame = 16;
        private const int MaxUnreliablePacketBytes = 1200;
        internal const int MaxVoicePacketBytes = 64 * 1024;
        private const int MaxRoomAttempts = 3;
        private const float RoomTimeoutSeconds = 15f;
        private static readonly UTF8Encoding PacketEncoding = new UTF8Encoding(false, true);

        public bool IsSteamAvailable { get; private set; }
        public bool InSteamLobby { get; private set; }
        public bool IsLobbyOwner => InSteamLobby && LobbyOwnerId != 0 && LobbyOwnerId == LocalSteamId;
        public ulong LobbyOwnerId { get; private set; }
        public bool IsRoomPending => _requestedRoom.HasValue;
        internal bool IsCreatingRoom => _requestedRoom == 0;
        public ulong CurrentLobbyId { get; private set; }
        public ulong LocalSteamId { get; private set; }
        public string LocalSteamName { get; private set; } = string.Empty;
        public int LobbyMemberCount { get; private set; }
        private CoopStatusMessage _lastStatus = new CoopStatusMessage("Подключаем Steam…", "Connecting to Steam…", "正在连接 Steam…");
        public string LastStatus => _lastStatus.Text;
        internal CoopStatusMessage RoomStatus => _lastStatus;
        internal bool RoomEndedUnexpectedly { get; private set; }

        public event Action<ulong, string> OnJsonPacketReceived;
        public event Action<int> OnLobbyMembersChanged;
        public event Action<ulong, byte[], int> OnVoicePacketReceived;

        private bool _steamInitialized;
        private bool _pendingOpenInviteOverlay;
        private bool _shuttingDown;

        // Only one native operation at a time; null = no room, zero = create, otherwise join by ID.
        private ulong? _requestedRoom;
        private int _roomAttempts;
        private float _nextRoomAttemptAt;
        private RoomOperation _inFlight;
        private readonly HashSet<ulong> _enteredLobbies = new HashSet<ulong>();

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
        private Callback<LobbyEnter_t> _cbLobbyEnter;
        private Callback<LobbyChatUpdate_t> _cbLobbyChatUpdate;
        private Callback<LobbyDataUpdate_t> _cbLobbyDataUpdate;
        private Callback<P2PSessionRequest_t> _cbP2PSessionRequest;
        private Callback<P2PSessionConnectFail_t> _cbP2PSessionConnectFail;

        private readonly byte[] _jsonRecvBuffer = new byte[LanCoopSession.MaxJsonPacketBytes];
        private readonly byte[] _voiceRecvBuffer = new byte[MaxVoicePacketBytes];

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
            if (Application.isBatchMode || GameProfile.ReviewRequested)
            {
                IsSteamAvailable = false;
                _lastStatus = new CoopStatusMessage("Steam отключён в этом режиме. Доступна локальная сеть.", "Steam is disabled in this mode. LAN is available.", "此模式已禁用 Steam，可使用局域网。");
                Debug.Log("[SteamCoopTransport] Batch or review session: native Steam startup skipped.");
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
                    try { SteamAPI.Shutdown(); }
                    catch (Exception shutdownError) { Debug.LogWarning($"[SteamCoopTransport] Steam shutdown: {shutdownError.Message}"); }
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
            _cbLobbyEnter = Callback<LobbyEnter_t>.Create(OnNativeLobbyEnter);
            _cbLobbyChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
            _cbLobbyDataUpdate = Callback<LobbyDataUpdate_t>.Create(OnLobbyDataUpdate);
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
            if (_inFlight != null) _inFlight.Cancelled = true;
            _roomCapacity = Mathf.Clamp(maxMembers, 1, LanCoopSession.MaxPlayers);
            RoomEndedUnexpectedly = false;
            _lastStatus = new CoopStatusMessage("Создаём комнату Steam для друзей…", "Creating a Steam room for friends…", "正在创建 Steam 好友房间…");
            _requestedRoom = 0;
            _roomAttempts = 0;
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
            if (_inFlight != null) _inFlight.Cancelled = true;
            _pendingOpenInviteOverlay = false;
            _roomCapacity = LanCoopSession.MaxPlayers;
            RoomEndedUnexpectedly = false;
            _lastStatus = new CoopStatusMessage("Подключаемся к комнате Steam…", "Joining the Steam room…", "正在加入 Steam 房间…");
            _requestedRoom = lobbyId;
            _roomAttempts = 0;
            StartRequestedRoom();
        }

        private void StartRequestedRoom()
        {
            if (!_requestedRoom.HasValue || _inFlight != null || _shuttingDown) return;
            float now = Time.realtimeSinceStartup;
            if (now < _nextRoomAttemptAt) return;
            var operation = new RoomOperation { Target = _requestedRoom.Value, Deadline = now + RoomTimeoutSeconds };
            _inFlight = operation;
            _roomAttempts++;
            try
            {
                bool creating = operation.Target == 0;
                SteamAPICall_t handle = creating
                    ? SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, SteamMemberLimit)
                    : SteamMatchmaking.JoinLobby(new CSteamID(operation.Target));
                if (handle == SteamAPICall_t.Invalid)
                {
                    FinishRoomRequest(operation, 0, retryable: true);
                    return;
                }

                if (creating)
                {
                    var result = CallResult<LobbyCreated_t>.Create((cb, failed) =>
                        FinishRoomRequest(operation, !failed && cb.m_eResult == EResult.k_EResultOK ? cb.m_ulSteamIDLobby : 0,
                            retryable: failed || cb.m_eResult == EResult.k_EResultBusy || cb.m_eResult == EResult.k_EResultTimeout ||
                                cb.m_eResult == EResult.k_EResultNoConnection || cb.m_eResult == EResult.k_EResultServiceUnavailable));
                    operation.Callback = result;
                    result.Set(handle);
                }
                else
                {
                    var result = CallResult<LobbyEnter_t>.Create((cb, failed) =>
                    {
                        var response = (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse;
                        FinishRoomRequest(operation,
                            !failed && response == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess ? cb.m_ulSteamIDLobby : 0,
                            !failed && response == EChatRoomEnterResponse.k_EChatRoomEnterResponseFull,
                            retryable: failed || response == EChatRoomEnterResponse.k_EChatRoomEnterResponseError);
                    });
                    operation.Callback = result;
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
            var status = InSteamLobby ? LeftRoom :
                new CoopStatusMessage("Подключение к комнате отменено.", "Room request cancelled.", "已取消房间请求。");
            CloseRoom(status, unexpected: false);
        }

        private static CoopStatusMessage LeftRoom => new CoopStatusMessage("Ты больше не в комнате Steam.", "You are no longer in the Steam room.", "你已离开 Steam 房间。");

        private void CloseRoom(CoopStatusMessage status, bool unexpected = true)
        {
            _lanGuestCount = 0;
            _pendingOpenInviteOverlay = false;
            if (!InSteamLobby && !IsRoomPending) return;
            if (_inFlight != null) _inFlight.Cancelled = true;
            _requestedRoom = null;
            ReleaseUnclaimedLobbies();
            try
            {
                if (IsSteamAvailable && InSteamLobby && CurrentLobbyId != 0)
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

                    LeaveNativeLobby(CurrentLobbyId);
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
                RoomEndedUnexpectedly = unexpected;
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
            if (!IsSteamAvailable || !InSteamLobby || _otherMemberIds.Count == 0) return;

            try
            {
                byte[] bytes = EncodeJsonPacket(json);
                if (bytes == null) return;
                EP2PSend sendType = GetSendType(reliable, bytes.Length);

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

                byte[] bytes = EncodeJsonPacket(json);
                if (bytes == null) return;
                EP2PSend sendType = GetSendType(reliable, bytes.Length);
                SteamNetworking.SendP2PPacket(owner, bytes, (uint)bytes.Length, sendType, ChannelJson);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] SendJsonToHost error: {ex.Message}");
            }
        }

        private static byte[] EncodeJsonPacket(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > LanCoopSession.MaxJsonPacketBytes ||
                PacketEncoding.GetByteCount(json) > LanCoopSession.MaxJsonPacketBytes) return null;
            return PacketEncoding.GetBytes(json);
        }

        private static EP2PSend GetSendType(bool reliable, int length) =>
            reliable || length > MaxUnreliablePacketBytes ? EP2PSend.k_EP2PSendReliable : EP2PSend.k_EP2PSendUnreliableNoDelay;

        public void BroadcastVoiceCompressed(byte[] buffer, int length)
        {
            if (!IsSteamAvailable || !InSteamLobby || buffer == null || length <= 0 ||
                length > buffer.Length || length > MaxVoicePacketBytes) return;
            try
            {
                for (int i = 0; i < _otherMemberIds.Count; i++)
                {
                    ulong targetId = _otherMemberIds[i];
                    if (targetId == 0 || targetId == LocalSteamId) continue;
                    SteamNetworking.SendP2PPacket(
                        new CSteamID(targetId),
                        buffer,
                        (uint)length,
                        GetSendType(false, length),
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

            try
            {
                SteamAPI.RunCallbacks();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] RunCallbacks error: {ex.Message}");
            }

            if (_inFlight != null && Time.realtimeSinceStartup >= _inFlight.Deadline)
                FinishRoomRequest(_inFlight, 0, timedOut: true);
            ReleaseUnclaimedLobbies();
            StartRequestedRoom();
            DrainChannel(ChannelJson, _jsonRecvBuffer);
            DrainChannel(ChannelVoice, _voiceRecvBuffer);
        }

        private void DrainChannel(int channel, byte[] buffer)
        {
            try
            {
                int processed = 0;
                while (processed < MaxPacketsPerChannelPerFrame &&
                       SteamNetworking.IsP2PPacketAvailable(out uint msgSize, channel))
                {
                    processed++;
                    // Steam consumes and truncates oversized packets. Never dispatch a truncated payload.
                    if (!SteamNetworking.ReadP2PPacket(buffer, (uint)buffer.Length, out uint bytesRead, out CSteamID sender, channel)) break;
                    if (msgSize == 0 || msgSize > buffer.Length || bytesRead != msgSize || !IsOtherLobbyMember(sender.m_SteamID)) continue;
                    if (channel == ChannelVoice)
                    {
                        OnVoicePacketReceived?.Invoke(sender.m_SteamID, buffer, (int)bytesRead);
                        continue;
                    }

                    string json;
                    try { json = PacketEncoding.GetString(buffer, 0, (int)bytesRead); }
                    catch (DecoderFallbackException) { continue; }
                    OnJsonPacketReceived?.Invoke(sender.m_SteamID, json);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamCoopTransport] Packet channel {channel}: {ex.Message}");
            }
        }

        private void OnNativeLobbyEnter(LobbyEnter_t cb)
        {
            // Steam sends this global notification even if its per-request CallResult has expired.
            if (cb.m_ulSteamIDLobby != 0 && (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse ==
                EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                _enteredLobbies.Add(cb.m_ulSteamIDLobby);
        }

        private void ReleaseUnclaimedLobbies()
        {
            if (_enteredLobbies.Count == 0) return;
            _enteredLobbies.RemoveWhere(ReleaseUnclaimedLobby);
        }

        private bool ReleaseUnclaimedLobby(ulong lobbyId)
        {
            if (CurrentLobbyId == lobbyId) return true;
            // The global event can precede the matching CallResult; a create has no known ID yet.
            if (_requestedRoom == lobbyId || (_inFlight != null && !_inFlight.Cancelled && _inFlight.Target == 0))
                return false;
            LeaveNativeLobby(lobbyId);
            return true;
        }

        private static void LeaveNativeLobby(ulong lobbyId)
        {
            try { SteamMatchmaking.LeaveLobby(new CSteamID(lobbyId)); }
            catch (Exception ex) { Debug.LogWarning($"[SteamCoopTransport] LeaveLobby error: {ex.Message}"); }
        }

        private void FinishRoomRequest(RoomOperation operation, ulong lobbyId, bool full = false, bool timedOut = false, bool retryable = false)
        {
            if (operation.Callback != null)
            {
                operation.Callback.Dispose();
                operation.Callback = null;
            }

            bool current = operation == _inFlight;
            if (current) _inFlight = null;
            if (!current || operation.Cancelled || operation.Target != _requestedRoom)
            {
                if (lobbyId != 0) _enteredLobbies.Add(lobbyId);
                return;
            }

            if (lobbyId == 0 && (retryable || timedOut))
            {
                // Back off even after the final attempt so repeated clicks cannot spin a failed native call.
                _nextRoomAttemptAt = Time.realtimeSinceStartup + (1 << (_roomAttempts - 1));
                if (_roomAttempts < MaxRoomAttempts) return;
            }

            _requestedRoom = null;
            if (lobbyId == 0)
            {
                _pendingOpenInviteOverlay = false;
                if (operation.Target == 0)
                    _lastStatus = new CoopStatusMessage("Не удалось создать комнату Steam. Попробуй ещё раз.", "Could not create the Steam room. Try again.", "无法创建 Steam 房间，请重试。");
                else if (full)
                    _lastStatus = new CoopStatusMessage("В комнате Steam нет свободных мест.", "The Steam room is full.", "Steam 房间已满。");
                else if (timedOut)
                    _lastStatus = new CoopStatusMessage("Комната Steam не ответила. Попробуй ещё раз.", "The Steam room timed out. Try again.", "Steam 房间响应超时，请重试。");
                else
                    _lastStatus = new CoopStatusMessage("Не удалось войти в комнату Steam. Проверь приглашение и попробуй ещё раз.", "Could not join the Steam room. Check the invitation and try again.", "无法加入 Steam 房间，请检查邀请后重试。");
                RoomEndedUnexpectedly = true;
                OnLobbyMembersChanged?.Invoke(0);
                return;
            }

            CurrentLobbyId = lobbyId;
            _nextRoomAttemptAt = 0f;
            InSteamLobby = true;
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
            CloseRoom(new CoopStatusMessage("Нет связи со Steam. Подключись к Steam и войди снова.", "Steam connection lost. Reconnect to Steam, then rejoin.", "Steam 连接已断开。请重新连接 Steam 后再加入房间。"));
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
            if (cb.m_ulSteamIDUserChanged == LocalSteamId)
            {
                var change = (EChatMemberStateChange)cb.m_rgfChatMemberStateChange;
                if ((change & EChatMemberStateChange.k_EChatMemberStateChangeBanned) != 0)
                {
                    CloseRoom(new CoopStatusMessage("Доступ в эту комнату закрыт. Выбери другую.", "You are banned from this room. Choose another.", "你已被禁止加入此房间，请选择其他房间。"));
                    return;
                }
                if ((change & EChatMemberStateChange.k_EChatMemberStateChangeKicked) != 0)
                {
                    CloseRoom(new CoopStatusMessage("Тебя исключили из комнаты.", "You were removed from the room.", "你已被移出房间。"));
                    return;
                }
                if ((change & EChatMemberStateChange.k_EChatMemberStateChangeDisconnected) != 0)
                {
                    CloseRoom(new CoopStatusMessage("Связь с комнатой потеряна. Войди снова.", "Room connection lost. Rejoin to continue.", "已与房间断开连接，请重新加入。"));
                    return;
                }
                if ((change & EChatMemberStateChange.k_EChatMemberStateChangeLeft) != 0)
                {
                    CloseRoom(LeftRoom);
                    return;
                }
            }
            RefreshLobbyState();
        }

        private void OnLobbyDataUpdate(LobbyDataUpdate_t cb)
        {
            // Steam reports ownership transfers as lobby metadata, even when nobody joins or leaves.
            if (!InSteamLobby || cb.m_bSuccess == 0 || cb.m_ulSteamIDLobby != CurrentLobbyId ||
                cb.m_ulSteamIDMember != CurrentLobbyId) return;
            RefreshLobbyState(onlyIfOwnerChanged: true);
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
            var peer = cb.m_steamIDRemote;
            if (!IsOtherLobbyMember(peer.m_SteamID)) return;
            // The callback identifies a peer, not the room or connection attempt that failed.
            if (SteamNetworking.GetP2PSessionState(peer, out var state) && state.m_eP2PSessionError == 0 &&
                (state.m_bConnectionActive != 0 || state.m_bConnecting != 0)) return;

            Debug.LogWarning($"[SteamCoopTransport] P2P connect fail with {peer.m_SteamID} (err={cb.m_eP2PSessionError})");
            SteamNetworking.CloseP2PSessionWithUser(peer);
            // An owner's P2P failure can arrive before Steam reports the new owner.
            // Keep the lobby for migration; LanCoopSession times out a genuinely unreachable host.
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

        private void RefreshLobbyState(bool onlyIfOwnerChanged = false)
        {
            try
            {
                var lobby = new CSteamID(CurrentLobbyId);
                ulong ownerId = SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID;
                if (onlyIfOwnerChanged && ownerId == LobbyOwnerId) return;
                int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
                if (count > LanCoopSession.MaxPlayers)
                {
                    CloseRoom(new CoopStatusMessage("Комната Steam недоступна. Выбери комнату на 1–3 игроков.", "Steam room unavailable. Choose a room for 1–3 players.", "Steam 房间不可用，请选择 1 至 3 人房间。"));
                    return;
                }
                if (count < 1 || ownerId == 0)
                {
                    CloseRoom(new CoopStatusMessage("Комната Steam недоступна. Проверь приглашение.", "Steam room unavailable. Check your invite.", "Steam 房间不可用，请检查邀请。"));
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
                    CloseRoom(LeftRoom);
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
            try { _cbLobbyEnter?.Dispose(); } catch { }
            try { _cbLobbyChatUpdate?.Dispose(); } catch { }
            try { _cbLobbyDataUpdate?.Dispose(); } catch { }
            try { _cbP2PSessionRequest?.Dispose(); } catch { }
            try { _cbP2PSessionConnectFail?.Dispose(); } catch { }
            try { _inFlight?.Callback?.Dispose(); } catch { }
            _inFlight = null;
            _requestedRoom = null;
            ReleaseUnclaimedLobbies();
            _pendingOpenInviteOverlay = false;
            ResetLobbyState();

            _cbDisconnected = null;
            _cbGameLobbyJoinRequested = null;
            _cbLobbyEnter = null;
            _cbLobbyChatUpdate = null;
            _cbLobbyDataUpdate = null;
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
