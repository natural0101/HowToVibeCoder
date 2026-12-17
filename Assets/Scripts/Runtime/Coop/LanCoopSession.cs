using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.Soul;
using HowToVibeCoder.VFX;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Coop
{
    public enum CoopRole
    {
        Offline = 0,
        Host = 1,
        Guest = 2
    }

    public enum CoopEmoteKind
    {
        None = 0,
        Point = 1,
        Facepalm = 2,
        ComeHere = 3,
        Dance90s = 4
    }

    public struct CoopLobbyMemberInfo
    {
        public int PlayerId;
        public string DisplayName;
        public bool IsHost;
        public bool IsLocal;
        public bool IsDowned;
        public bool IsSpeaking;
    }

    [Serializable]
    public struct CoopPacketDto
    {
        public string kind;
        public int floor;
        public int playerId;
        public int appearance;
        public int weapon;
        public float px, py, pz;
        public float yaw, pitch;
        public bool crouching;
        public bool firing;
        public int cash;
        public float bossHp;
        public float bossShield;
        public int seated;
        public string label;

        // Hybrid Steam P2P + Viral Co-op extensions
        public string displayName;
        public ulong steamId;
        public bool downed;
        public int targetPlayerId;
        public int intArg;
        public bool boolArg;
        public float vx, vy, vz;
        public string payload;
        public long sequence;
    }

    public sealed class DiscoveredLanHost
    {
        public string Address;
        public string HostName;
        public int Players;
        public float LastSeenTime;
    }

    /// <summary>
    /// Hybrid Unity 6 3-Player Co-op session supporting Steam P2P Friends Lobbies + LAN UDP fallback:
    /// - Automatic LAN beacon discovery on UDP port 27915 and gameplay sync on UDP port 27916
    /// - Seamless Steam P2P JSON packet routing through SteamCoopTransport + 3D proximity voice updates
    /// - Full viral co-op actions: Downed/Revive/Carry, Throw Subdued Coders, Comedy Friendly-Fire, Quick Emotes
    /// - Auto-attaches CoopWorldSync for authoritative Host -> Guest world state synchronization.
    /// </summary>
    public sealed class LanCoopSession : MonoBehaviour
    {
        public static LanCoopSession Instance { get; private set; }

        public const int DiscoveryPort = 27915;
        public const int GameplayPort = 27916;
        public const int MaxPlayers = 3;
        internal const int MaxJsonPacketBytes = 60 * 1024;
        private const int MaxPendingPackets = 128;
        private const int MaxPacketsPerFrame = 32;
        private const int MaxNameLength = 128;
        private static readonly UTF8Encoding PacketEncoding = new UTF8Encoding(false, true);
        private const float PeerTimeout = 18f;

        public CoopRole Role { get; private set; } = CoopRole.Offline;
        public int LocalPlayerId { get; private set; }
        private CoopStatusMessage _statusText;
        public string StatusText => _statusText.Text;
        public int ConnectedPlayerCount
        {
            get
            {
                if (Role == CoopRole.Offline) return 1;
                var steam = SteamCoopTransport.Instance;
                int reserved = steam != null && steam.InSteamLobby ? steam.LobbyMemberCount + _guestEndpoints.Count : 1;
                return Mathf.Clamp(Mathf.Max(1 + _remoteAvatars.Count, reserved), 1, MaxPlayers);
            }
        }
        public bool IsCoopActive => Role != CoopRole.Offline;

        public string TransportModeLabel
        {
            get
            {
                var steam = SteamCoopTransport.Instance;
                if (steam != null && steam.InSteamLobby)
                {
                    return LocalizationDB.T("Steam P2P (Друзья)", "Steam P2P (Friends)");
                }
                if (Role != CoopRole.Offline)
                {
                    return "LAN / IP";
                }
                return LocalizationDB.T("Соло", "Solo");
            }
        }

        public IReadOnlyList<DiscoveredLanHost> DiscoveredHosts => _discoveredHosts;
        public IReadOnlyCollection<RemotePartnerAvatar> RemoteAvatars => _remoteAvatars.Values;

        public event Action<string> OnWorldSnapshotJson;

        private UdpClient _gameSocket;
        private UdpClient _discoverySocket;
        internal bool HasOpenUdpSocket => _gameSocket != null || _discoverySocket != null;
        private sealed class RoomInbox
        {
            private readonly Queue<(IPEndPoint ep, ulong sender, CoopPacketDto pkt)> _packets = new();
            public void Enqueue(IPEndPoint ep, ulong sender, CoopPacketDto pkt)
            {
                if (_packets.Count < MaxPendingPackets) _packets.Enqueue((ep, sender, pkt));
            }

            public bool TryDequeue(out (IPEndPoint ep, ulong sender, CoopPacketDto pkt) item)
            {
                if (_packets.Count != 0)
                {
                    item = _packets.Dequeue();
                    return true;
                }
                item = default;
                return false;
            }

            public void DiscardDepartedSteamPackets(SteamCoopTransport steam)
            {
                // A rejoin with the same Steam ID must not revive the old peer's queued actions.
                for (int remaining = _packets.Count; remaining > 0; remaining--)
                {
                    var item = _packets.Dequeue();
                    if (item.ep != null || steam.IsOtherLobbyMember(item.sender))
                        _packets.Enqueue(item);
                }
            }
        }

        private RoomInbox _incoming = new RoomInbox();
        private readonly Dictionary<int, IPEndPoint> _guestEndpoints = new Dictionary<int, IPEndPoint>();
        private readonly Dictionary<int, RemotePartnerAvatar> _remoteAvatars = new Dictionary<int, RemotePartnerAvatar>();
        private readonly Dictionary<int, float> _peerLastSeenTime = new Dictionary<int, float>();
        private readonly List<DiscoveredLanHost> _discoveredHosts = new List<DiscoveredLanHost>();
        private readonly List<int> _stalePeerIds = new List<int>(4);

        private IPEndPoint _hostEndpoint;
        private int _hostPlayerId;
        private int _remoteCarrierId;
        private int _remotePassengerId;
        private long _outgoingCarrySequence;
        private long _outgoingPoseSequence;
        private float _carrySampleTime;
        private float _carrySampleInterval;
        private Vector3 _previousShoulder;
        private Vector3 _nextShoulder;
        // The carrier repeats its shoulder position every 80 ms. A lost UDP drop must not pin the passenger.
        private const float CarryLeaseSeconds = 1f;
        private ulong _steamLobbyId;
        private ulong _steamOwnerId;
        private float _joinDeadline;
        private float _nextHelloTime;
        private float _joinRetryDelay = 0.5f;
        private float _syncSendTimer;
        private float _beaconTimer;
        private bool _localFiredSinceLastSend;
        private bool _steamSubscribed;
        private string _cliLanTestRole;
        private float _cliLanTestElapsed;
        private int _cliLanTestRxPackets;
        private int _cliLanWorldsSent;
        private int _cliLanPosesSent;
        private bool _cliLanTestDone;
        private int _destination;
        private int _following;
        private float _nextRideAttempt;
        internal int ArrivedFrom { get; private set; }
        internal bool FollowingHostTo(int floor) => Role == CoopRole.Guest && _following == floor;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // The authored component shares GameSystems with every scene service.
                // A returning room must not destroy the new floor's game state or audio.
                Destroy(this);
                return;
            }
            if (GetComponent<GameStateManager>())
            {
                var room = new GameObject("CoopRoom");
                SceneManager.MoveGameObjectToScene(room, gameObject.scene);
                room.AddComponent<LanCoopSession>();
                Destroy(this);
                return;
            }
            Instance = this;
            LocalPlayerId = UnityEngine.Random.Range(1000, 999999);

            if (GetComponent<CoopWorldSync>() == null)
            {
                gameObject.AddComponent<CoopWorldSync>();
            }
        }

        private void Start()
        {
            if (WeaponSystem.Instance != null)
            {
                WeaponSystem.Instance.OnWeaponFired += HandleLocalWeaponFired;
            }
            EnsureSteamSubscriptions();
            TryInitializeCliLanSelfTest();
        }

        private void TryInitializeCliLanSelfTest()
        {
            if (!GameProfile.ReviewRequested) return;
            string[] cliArgs = Environment.GetCommandLineArgs();
            for (int i = 0; i < cliArgs.Length; i++)
            {
                if (string.Equals(cliArgs[i], "-lanTestHost", StringComparison.OrdinalIgnoreCase))
                {
                    _cliLanTestRole = "HOST";
                    break;
                }
                if (string.Equals(cliArgs[i], "-lanTestClient", StringComparison.OrdinalIgnoreCase))
                {
                    _cliLanTestRole = "CLIENT";
                    break;
                }
            }
            if (string.IsNullOrEmpty(_cliLanTestRole)) return;

            AudioListener.volume = 0f;
            GameStateManager.Instance?.StartNewShift(false);
            if (_cliLanTestRole == "HOST")
            {
                StartCoopHost(false);
                Debug.Log($"[Lan2ProcTest] HOST started on UDP port {GameplayPort} (playerId={LocalPlayerId})");
            }
            else
            {
                JoinHost("127.0.0.1");
                Debug.Log($"[Lan2ProcTest] CLIENT joining 127.0.0.1:{GameplayPort} (playerId={LocalPlayerId})");
            }
        }

        private void TickCliLanSelfTest(float dt)
        {
            if (string.IsNullOrEmpty(_cliLanTestRole) || _cliLanTestDone) return;
            _cliLanTestElapsed += dt;

            // A long first frame can exceed 1.5 s before the first world update.
            // Verify real traffic in both directions, not time since process startup.
            int snapshots = _cliLanTestRole == "HOST" ? _cliLanWorldsSent : GetComponent<CoopWorldSync>().AppliedSnapshots;
            bool passed = _remoteAvatars.Count >= 1 && _cliLanTestRxPackets >= 2 && snapshots >= 2 &&
                (_cliLanTestRole != "HOST" || _cliLanPosesSent >= 1);

            if (passed)
            {
                _cliLanTestDone = true;
                string receipt = $"[Lan2ProcTest] LAN_2PROC_{_cliLanTestRole}_OK peers={_remoteAvatars.Count} rxPackets={_cliLanTestRxPackets} snapshots={snapshots} sec={_cliLanTestElapsed:F2} cash={GameStateManager.Instance?.Cash} audio={AudioListener.volume}";
                ShutdownSession();
                if (_cliLanTestRole == "CLIENT" && (!GameSaveSystem.DetachedGuest || !GameSaveSystem.HostOwnsCheckpoint))
                {
                    Debug.LogError("[Lan2ProcTest] Guest lost checkpoint protection after leaving the room");
                    Application.Quit(3);
                    return;
                }
                Debug.Log(receipt);
                Application.Quit(0);
                return;
            }

            if (_cliLanTestElapsed >= 18f)
            {
                _cliLanTestDone = true;
                Debug.LogError($"[Lan2ProcTest] LAN_2PROC_{_cliLanTestRole}_TIMEOUT peers={_remoteAvatars.Count} rxPackets={_cliLanTestRxPackets} snapshots={snapshots}");
                ShutdownSession();
                Application.Quit(2);
            }
        }

        // Keep only the room during an actual lift ride, never during a manual
        // load, restart or return to the menu. The new scene owns it on arrival.
        internal void BoardLift(int next)
        {
            if (!IsCoopActive || _destination != 0) return;
            _destination = next;
            var local = PlayerFPSController.Instance;
            if (local)
            {
                local.ReleaseCarriedPartner(false);
                local.SetCarriedByRemotePartner(false, Vector3.zero);
            }
            if (WeaponSystem.Instance) WeaponSystem.Instance.OnWeaponFired -= HandleLocalWeaponFired;
            GetComponent<CoopWorldSync>().ResetSessionState();
            _remotePassengerId = _remoteCarrierId = 0;
            _localFiredSinceLastSend = false;
            foreach (var avatar in _remoteAvatars.Values)
                if (avatar)
                {
                    avatar.SetRemoteCarrier(null);
                    avatar.gameObject.SetActive(false);
                }
            SceneManager.sceneLoaded += LandRoom;
            DontDestroyOnLoad(gameObject);
        }

        private void LandRoom(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            SceneManager.sceneLoaded -= LandRoom;
            bool arrived = scene.name == GameSaveSystem.SceneForFloor(_destination);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            ArrivedFrom = arrived ? _destination - 1 : 0;
            _following = _destination = 0;
            _incoming = new RoomInbox();
            if (WeaponSystem.Instance) WeaponSystem.Instance.OnWeaponFired += HandleLocalWeaponFired;
            if (!arrived) { ShutdownSession(); return; }
            foreach (int id in _remoteAvatars.Keys) _peerLastSeenTime[id] = Time.unscaledTime;
            SendHelloPacket();
        }

        internal void FollowHost(int next)
        {
            var g = GameStateManager.Instance;
            if (!g || !g.HasStartedShift || Role != CoopRole.Guest || g.CurrentFloor + 1 != next ||
                next < 2 || next > 4 || GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive ||
                (g.CurrentScreen != GameScreen.Playing && g.CurrentScreen != GameScreen.Victory &&
                 g.CurrentScreen != GameScreen.EscapeDossier) || Time.unscaledTime < _nextRideAttempt) return;
            _following = next;
            _nextRideAttempt = Time.unscaledTime + 2f;
            if (!CampaignLiftTransition.TryBegin(next)) _following = 0;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= LandRoom;
            if (WeaponSystem.Instance != null)
            {
                WeaponSystem.Instance.OnWeaponFired -= HandleLocalWeaponFired;
            }
            UnsubscribeSteam();
            ShutdownSession();
            Instance = null;
        }

        private void EnsureSteamSubscriptions()
        {
            if (_steamSubscribed) return;
            var steam = SteamCoopTransport.EnsureInstance();
            if (steam == null) return;
            steam.OnJsonPacketReceived += HandleSteamJsonPacket;
            steam.OnLobbyMembersChanged += HandleSteamLobbyMembersChanged;
            _steamSubscribed = true;
            if (steam.InSteamLobby) HandleSteamLobbyMembersChanged(steam.LobbyMemberCount);
        }

        private void UnsubscribeSteam()
        {
            if (!_steamSubscribed) return;
            var steam = SteamCoopTransport.Instance;
            if (steam != null)
            {
                steam.OnJsonPacketReceived -= HandleSteamJsonPacket;
                steam.OnLobbyMembersChanged -= HandleSteamLobbyMembersChanged;
            }
            _steamSubscribed = false;
        }

        private void HandleLocalWeaponFired(WeaponType wt, Vector3 origin, Vector3 dir)
        {
            _localFiredSinceLastSend = true;
        }

        private void HandleSteamJsonPacket(ulong steamId, string json)
        {
            var steam = SteamCoopTransport.Instance;
            if (Role == CoopRole.Offline || steam == null || !steam.IsOtherLobbyMember(steamId) ||
                string.IsNullOrEmpty(json) || json.Length > MaxJsonPacketBytes) return;
            try
            {
                var dto = JsonUtility.FromJson<CoopPacketDto>(json);
                if (!IsValidPacket(dto)) return;
                if (steamId != steam.LobbyOwnerId)
                {
                    if (dto.kind == "world" || dto.kind == "full") return;
                    if (dto.kind == "hello" || dto.kind == "pose") dto.boolArg = false;
                    dto.steamId = steamId;
                }
                else if (dto.boolArg && (dto.kind == "hello" || dto.kind == "pose"))
                    dto.steamId = steamId;
                else if (dto.steamId != steamId)
                    dto.steamId = 0; // The owner bridges LAN guests, never another Steam identity.

                _incoming.Enqueue(null, steamId, dto);
            }
            catch (ArgumentException)
            {
                // Ignore malformed packets safely
            }
        }

        private void HandleSteamLobbyMembersChanged(int count)
        {
            var steam = SteamCoopTransport.Instance;
            if (steam == null) return;

            if (!steam.InSteamLobby)
            {
                if (Role == CoopRole.Host && _gameSocket != null)
                {
                    RemoveDepartedSteamPeers(steam);
                    _statusText = new CoopStatusMessage("Комната в локальной сети открыта. Порт {0}.", "LAN room is open. Port {0}.", "局域网房间已开启，端口 {0}。", GameplayPort);
                }
                else if (_hostEndpoint == null)
                {
                    ResetSessionState();
                    _statusText = steam.RoomStatus;
                }
                _steamLobbyId = _steamOwnerId = 0;
                if (steam.RoomEndedUnexpectedly && _hostEndpoint == null)
                    GameStateManager.Instance?.RequestBanner(steam.RoomStatus.Text, 3.2f);
                return;
            }

            bool hostChanged = _steamLobbyId == steam.CurrentLobbyId && _steamOwnerId != 0 && _steamOwnerId != steam.LobbyOwnerId;
            if ((_steamLobbyId != 0 && (_steamLobbyId != steam.CurrentLobbyId || hostChanged)) ||
                (_gameSocket != null && (!steam.IsLobbyOwner || _hostEndpoint != null)))
            {
                if (_gameSocket != null && Role != CoopRole.Offline)
                {
                    var leave = new CoopPacketDto { kind = "bye", playerId = LocalPlayerId };
                    byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(leave));
                    if (_hostEndpoint != null) SendRawUdp(_hostEndpoint, bytes);
                    foreach (var endpoint in _guestEndpoints.Values) SendRawUdp(endpoint, bytes);
                }
                ResetSessionState(preserveRosterIds: _steamLobbyId == steam.CurrentLobbyId);
            }
            else if (_gameSocket == null && _discoverySocket != null)
            {
                // An invite can complete while the offline LAN browser still owns the discovery port.
                _discoverySocket.Close();
                _discoverySocket = null;
                _discoveredHosts.Clear();
            }

            if (_steamOwnerId != steam.LobbyOwnerId)
            {
                _hostPlayerId = 0;
                _joinDeadline = Time.unscaledTime + PeerTimeout;
            }
            _steamLobbyId = steam.CurrentLobbyId;
            _steamOwnerId = steam.LobbyOwnerId;
            Role = steam.IsLobbyOwner ? CoopRole.Host : CoopRole.Guest;
            if (steam.IsLobbyOwner)
            {
                _hostPlayerId = LocalPlayerId;
                // A Steam member may have joined just before the LAN reservation reached Steam.
                _stalePeerIds.Clear();
                foreach (int id in _guestEndpoints.Keys) _stalePeerIds.Add(id);
                for (int i = _stalePeerIds.Count - 1; i >= 0 && count + _guestEndpoints.Count > MaxPlayers; i--)
                {
                    int id = _stalePeerIds[i];
                    SendRoomFull(_guestEndpoints[id], id);
                    RemovePeer(id);
                }
                steam.SetLanGuestCount(_guestEndpoints.Count);
            }
            RemoveDepartedSteamPeers(steam, announce: !hostChanged);
            _statusText = new CoopStatusMessage("Комната Steam: игроков {0}/{1}", "Steam room: {0}/{1} players", "Steam 房间：{0}/{1} 名玩家", ConnectedPlayerCount, MaxPlayers);
            if (hostChanged)
                GameStateManager.Instance?.RequestBanner(steam.IsLobbyOwner
                    ? LocalizationDB.T("Теперь ты ведущий.", "You are now the host.", "你现在是房主。")
                    : LocalizationDB.T("В комнате новый ведущий.", "The room has a new host.", "房间已更换房主。"), 3.2f);
            SendHelloPacket();
        }

        private void RemoveDepartedSteamPeers(SteamCoopTransport steam, bool announce = false)
        {
            _incoming.DiscardDepartedSteamPackets(steam);
            _stalePeerIds.Clear();
            foreach (var kv in _remoteAvatars)
                if (!_guestEndpoints.ContainsKey(kv.Key) && kv.Value != null && kv.Value.SteamId != 0 &&
                    !steam.IsOtherLobbyMember(kv.Value.SteamId))
                    _stalePeerIds.Add(kv.Key);
            foreach (int id in _stalePeerIds) RemovePeer(id, announce);
        }

        public void StartSoloShift()
        {
            ShutdownSession();
            _statusText = new CoopStatusMessage("Одиночная смена", "Solo shift", "单人班次");
        }

        public void StartCoopHost(bool preferSteam = true)
        {
            EnsureSteamSubscriptions();
            var steam = SteamCoopTransport.Instance;
            bool useSteam = preferSteam && steam != null && steam.IsSteamAvailable;
            if (Role == CoopRole.Host)
            {
                // Reopening the host screen may add Steam, but never kicks existing LAN guests.
                if (!useSteam || steam.IsLobbyOwner || steam.IsCreatingRoom) return;
            }
            else
            {
                if (Role == CoopRole.Offline && _hostEndpoint == null && useSteam && steam.IsCreatingRoom) return;
                ShutdownSession();
                Role = TryStartLanHostSockets() ? CoopRole.Host : CoopRole.Offline;
                _hostPlayerId = Role == CoopRole.Host ? LocalPlayerId : 0;
            }

            if (useSteam)
            {
                steam.SetLanGuestCount(_guestEndpoints.Count);
                steam.CreateFriendsLobby(MaxPlayers);
            }
            bool steamRequested = useSteam && (steam.IsRoomPending || steam.InSteamLobby);
            if (!steamRequested && Role != CoopRole.Host)
            {
                _statusText = new CoopStatusMessage("Не удалось открыть комнату. Проверь сетевое подключение и порт {0}.", "Could not open the room. Check the network connection and port {0}.", "无法开启房间，请检查网络连接和端口 {0}。", GameplayPort);
                return;
            }

            _statusText = steamRequested
                ? new CoopStatusMessage("Создаём комнату Steam для друзей…", "Creating a Steam room for friends…", "正在创建 Steam 好友房间…")
                : new CoopStatusMessage("Комната в локальной сети открыта. Порт {0}.", "LAN room is open. Port {0}.", "局域网房间已开启，端口 {0}。", GameplayPort);
            PresentRoomStatus(3.0f, entering: true);
        }

        public void OpenSteamInvite()
        {
            EnsureSteamSubscriptions();
            var steam = SteamCoopTransport.EnsureInstance();
            if (steam != null && steam.IsSteamAvailable)
            {
                steam.OpenInviteOverlay();
                return;
            }

            _statusText = new CoopStatusMessage("Steam не подключён. Пригласи друзей по IP.", "Steam is offline. Invite friends by IP address.", "Steam 未连接，请通过 IP 地址邀请好友。");
            PresentRoomStatus(3.2f);
        }

        public void StartHost()
        {
            StartCoopHost(false);
        }

        private bool TryStartLanHostSockets()
        {
            try
            {
                // A review may exercise the ordinary lobby buttons as well as
                // the CLI harness. Neither path should advertise a room.
                if (GameProfile.ReviewRequested)
                {
                    _gameSocket = new UdpClient(new IPEndPoint(IPAddress.Loopback, GameplayPort));
                    _gameSocket.Client.Blocking = false;
                    return true;
                }
                _gameSocket = new UdpClient(GameplayPort);
                _gameSocket.Client.Blocking = false;
                _gameSocket.EnableBroadcast = true;
                _discoverySocket = new UdpClient();
                _discoverySocket.EnableBroadcast = true;

                return true;
            }
            catch (Exception)
            {
                try { _gameSocket?.Close(); } catch { }
                try { _discoverySocket?.Close(); } catch { }
                _gameSocket = null;
                _discoverySocket = null;
                return false;
            }
        }

        internal bool AwaitingLanHost => Role == CoopRole.Offline && _hostEndpoint != null;
        internal string LanHostAddress => _hostEndpoint?.Address.ToString();

        internal void CancelPendingLanJoin()
        {
            // A reply processed before Back is an established room. Otherwise
            // use the normal timeout path to retire the inbox and stop retries.
            if (AwaitingLanHost)
                EndLanJoin(new CoopStatusMessage("Подключение отменено.", "Connection cancelled.", "已取消连接。"));
        }

        internal bool CheckJoinAddress(string ipAddress, out IPAddress ip)
        {
            if (!IPAddress.TryParse(string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim(), out ip) ||
                ip.AddressFamily != AddressFamily.InterNetwork || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast))
            {
                _statusText = new CoopStatusMessage("Неверный IP-адрес. Проверь IPv4-адрес ведущего.", "Invalid IP address. Check the host's IPv4 address.", "IP 地址无效，请检查房主的 IPv4 地址。");
                return false;
            }
            if (GameProfile.ReviewRequested && !IPAddress.IsLoopback(ip))
            {
                _statusText = new CoopStatusMessage("В режиме проверки доступен только этот ПК.",
                    "Review sessions only connect to this PC.", "测试模式仅可连接本机。");
                return false;
            }
            return true;
        }

        public void JoinHost(string ipAddress)
        {
            if (!CheckJoinAddress(ipAddress, out var ip)) return;
            if (_hostEndpoint != null && _hostEndpoint.Address.Equals(ip)) return;
            ShutdownSession();
            EnsureSteamSubscriptions();
            try
            {
                _hostEndpoint = new IPEndPoint(ip, GameplayPort);
                _gameSocket = GameProfile.ReviewRequested
                    ? new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))
                    : new UdpClient(0);
                _gameSocket.Client.Blocking = false;
                _joinDeadline = Time.unscaledTime + PeerTimeout;
                SendHelloPacket();
                _statusText = new CoopStatusMessage("Подключаемся к {0}…", "Connecting to {0}…", "正在连接到 {0}…", ip);
                PresentRoomStatus(3.0f, entering: true);
            }
            catch (Exception)
            {
                ResetSessionState();
                _statusText = new CoopStatusMessage("Не удалось открыть сетевое подключение.", "Could not open the network connection.", "无法打开网络连接。");
            }
        }

        public void StartLanDiscoveryScan()
        {
            if (GameProfile.ReviewRequested) return;
            try
            {
                if (HasOpenUdpSocket || Role != CoopRole.Offline) return;
                _discoverySocket = new UdpClient(DiscoveryPort);
                _discoverySocket.EnableBroadcast = true;
                _discoverySocket.Client.ReceiveTimeout = 20;
            }
            catch
            {
                _discoverySocket?.Close();
                _discoverySocket = null;
            }
        }

        public void ShutdownSession()
        {
            if (Role != CoopRole.Offline)
                SendCustomPacket(new CoopPacketDto { kind = "bye", playerId = LocalPlayerId }, true);
            ResetSessionState();
            SteamCoopTransport.Instance?.LeaveLobby();
        }

        private void ResetSessionState(bool preserveRosterIds = false)
        {
            if (Role == CoopRole.Offline && _hostEndpoint != null && _gameSocket != null)
            {
                // A cancelled or timed-out join may already have reserved a slot on the host.
                var bye = new CoopPacketDto { kind = "bye", playerId = LocalPlayerId };
                SendRawUdp(_hostEndpoint, Encoding.UTF8.GetBytes(JsonUtility.ToJson(bye)));
            }
            try { _gameSocket?.Close(); } catch { }
            try { _discoverySocket?.Close(); } catch { }
            _gameSocket = null;
            _discoverySocket = null;
            _incoming = new RoomInbox();
            _guestEndpoints.Clear();
            _peerLastSeenTime.Clear();
            _discoveredHosts.Clear();
            _hostEndpoint = null;
            _hostPlayerId = 0;
            _remoteCarrierId = 0;
            _remotePassengerId = 0;
            _steamLobbyId = _steamOwnerId = 0;
            _nextHelloTime = _syncSendTimer = _beaconTimer = 0f;
            _joinDeadline = 0f;
            _joinRetryDelay = 0.5f;
            _localFiredSinceLastSend = false;
            _statusText = default;
            _following = ArrivedFrom = 0;
            _nextRideAttempt = 0f;
            Role = CoopRole.Offline;
            GetComponent<CoopWorldSync>()?.ResetSessionState(preserveRosterIds);
            var local = PlayerFPSController.Instance;
            local?.ReleaseCarriedPartner(false);
            local?.SetCarriedByRemotePartner(false, Vector3.zero);
            foreach (var kv in _remoteAvatars)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _remoteAvatars.Clear();
        }

        public List<CoopLobbyMemberInfo> GetLobbyRoster()
        {
            var roster = new List<CoopLobbyMemberInfo>(MaxPlayers);
            var voice = SteamProximityVoice.Instance;
            var player = PlayerFPSController.Instance;

            roster.Add(new CoopLobbyMemberInfo
            {
                PlayerId = LocalPlayerId,
                DisplayName = GetLocalDisplayName(),
                IsHost = Role == CoopRole.Host || Role == CoopRole.Offline,
                IsLocal = true,
                IsDowned = player != null && player.IsDowned,
                IsSpeaking = voice != null && voice.IsLocalSpeaking
            });

            var seenSteamIds = new HashSet<ulong>();
            foreach (var kv in _remoteAvatars)
            {
                if (roster.Count >= MaxPlayers) break;
                var avatar = kv.Value;
                if (avatar == null) continue;

                bool speaking = avatar.SteamId != 0 && voice != null && voice.IsPeerSpeaking(avatar.SteamId);
                string name = string.IsNullOrWhiteSpace(avatar.DisplayName)
                    ? LocalizationDB.FormatT("Напарник #{0}", "Partner #{0}", avatar.PlayerId % 1000)
                    : avatar.DisplayName;
                seenSteamIds.Add(avatar.SteamId);

                roster.Add(new CoopLobbyMemberInfo
                {
                    PlayerId = avatar.PlayerId,
                    DisplayName = name,
                    IsHost = Role == CoopRole.Guest && avatar.PlayerId == _hostPlayerId,
                    IsLocal = false,
                    IsDowned = avatar.IsDowned,
                    IsSpeaking = speaking
                });
            }

            // Include newly joined Steam lobby members even before their first pose packet arrives
            var steam = SteamCoopTransport.Instance;
            if (steam != null && steam.InSteamLobby && roster.Count < MaxPlayers)
            {
                foreach (var member in steam.GetLobbyMembers())
                {
                    if (roster.Count >= MaxPlayers) break;
                    if (member.Id == steam.LocalSteamId || !seenSteamIds.Add(member.Id)) continue;
                    roster.Add(new CoopLobbyMemberInfo
                    {
                        PlayerId = -roster.Count,
                        DisplayName = member.Name,
                        IsHost = member.Id == steam.LobbyOwnerId
                    });
                }
            }

            return roster;
        }

        public bool TryGetRemoteAvatar(int playerId, out RemotePartnerAvatar avatar)
        {
            if (_remoteAvatars.TryGetValue(playerId, out avatar) && avatar != null)
            {
                return true;
            }
            avatar = null;
            return false;
        }

        public void BroadcastEmote(CoopEmoteKind emote)
        {
            if (emote == CoopEmoteKind.None || !IsCoopActive) return;
            SendCustomPacket(new CoopPacketDto
            {
                kind = "emote",
                playerId = LocalPlayerId,
                displayName = GetLocalDisplayName(),
                intArg = (int)emote
            }, true);
        }

        public void BroadcastFriendlyFire(int targetPlayerId, Vector3 impulse, int weaponType)
        {
            if (!IsCoopActive) return;
            SendCustomPacket(new CoopPacketDto
            {
                kind = "ff",
                playerId = LocalPlayerId,
                targetPlayerId = targetPlayerId,
                intArg = weaponType,
                vx = impulse.x,
                vy = impulse.y,
                vz = impulse.z,
                displayName = GetLocalDisplayName()
            }, true);
        }

        public void BroadcastReviveAction(int targetPlayerId, bool completed)
        {
            if (!IsCoopActive) return;
            SendCustomPacket(new CoopPacketDto
            {
                kind = "revive",
                playerId = LocalPlayerId,
                targetPlayerId = targetPlayerId,
                boolArg = completed,
                displayName = GetLocalDisplayName()
            }, true);
        }

        internal void RequestService(InteractableStation station, bool outage, long observed) =>
            RequestStation(station, outage ? "p1_repair" : "rack_service", (int)station.Kind, observed);

        internal void RequestFarmTask(Floor3Station station, long revision) =>
            RequestStation(station, "farm_task", (int)station.Kind, revision);

        internal void RequestSecurityTask(Floor4Station station) =>
            RequestStation(station, "security_task", (int)station.Kind, 0);

        private void RequestStation(Component station, string kind, int action, long revision)
        {
            if (Role != CoopRole.Guest || _hostPlayerId == 0 || !station) return;
            if (!station.TryGetComponent<BoxCollider>(out var trigger) || !trigger.enabled) return;
            var target = trigger.bounds.center;
            SendCustomPacket(new CoopPacketDto { kind = kind, intArg = action, sequence = revision,
                px = target.x, py = target.y, pz = target.z }, true);
        }

        private void HandleStationRequest(CoopPacketDto packet)
        {
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (Role != CoopRole.Host || !game || !player || game.CurrentFloor != packet.floor ||
                game.CurrentScreen != GameScreen.Playing ||
                !TryGetRemoteAvatar(packet.playerId, out var avatar) || !avatar.isActiveAndEnabled ||
                avatar.IsDowned || avatar.IsCarriedByTeammate) return;

            // The request only identifies a station. Resolve it from the peer's last pose with
            // the same reach, walls and passive-trigger rules used for the local interaction.
            Vector3 eye = avatar.transform.position + Vector3.up * 1.55f;
            Vector3 target = new Vector3(packet.px, packet.py, packet.pz);
            if (!player.TryInteractionHit(new Ray(eye, target - eye), out var hit)) return;
            if ((hit.collider.bounds.center - target).sqrMagnitude > .0001f) return;
            if (packet.kind is "p1_repair" or "rack_service")
            {
                var rack = hit.collider.GetComponentInParent<InteractableStation>();
                if (!rack || !rack.CanInteract() || !rack.CanService(game) || (int)rack.Kind != packet.intArg ||
                    game.InOutage != (packet.kind == "p1_repair") || CampaignLiftTransition.IsActive ||
                    GameSaveSystem.IsLoadPending || !CoopWorldSync.Instance || !CoopWorldSync.Instance.AcceptService(packet.sequence)) return;
                rack.Interact(avatar.gameObject);
                return;
            }
            if (packet.kind == "farm_task")
            {
                var farm = Floor3Director.Instance;
                var terminal = hit.collider.GetComponentInParent<Floor3Station>();
                if (!farm || farm.Finished || !terminal || (int)terminal.Kind != packet.intArg ||
                    !terminal.CanInteract() || !terminal.CanAdvance(farm)) return;
                // Two players can turn a wheel at once. Only the first input for the
                // observed circuit revision counts; a delayed repeat is not a mistake.
                if (terminal.Kind == Floor3StationKind.CryoValve && packet.sequence != farm.CircuitRevision) return;
                terminal.Interact(avatar.gameObject);
                return;
            }
            var director = Floor4Director.Instance;
            var station = hit.collider.GetComponentInParent<Floor4Station>();
            if (!director || director.Finished || !station || (int)station.Kind != packet.intArg ||
                !station.CanInteract() || !station.CanAdvance(director)) return;
            station.Interact(avatar.gameObject);
        }

        internal void RequestDeskReminder(int netId)
        {
            if (Role != CoopRole.Guest || _hostPlayerId == 0 || netId <= 0) return;
            SendCustomPacket(new CoopPacketDto { kind = "remind", playerId = LocalPlayerId, intArg = netId }, true);
        }

        private void HandleDeskReminder(CoopPacketDto packet)
        {
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (Role != CoopRole.Host || !game || !player || game.CurrentScreen != GameScreen.Playing ||
                packet.floor != game.CurrentFloor || !TryGetRemoteAvatar(packet.playerId, out var avatar) ||
                !avatar.isActiveAndEnabled || avatar.IsDowned || avatar.IsCarriedByTeammate) return;

            var coder = CoopWorldSync.Instance?.FindCoderByNetId(packet.intArg);
            if (!coder || !coder.IsSlacking) return;
            // Trust the host's roster and the peer's last pose, never an action-supplied position.
            var eye = avatar.transform.position + Vector3.up * 1.55f;
            var toDesk = coder.transform.position + Vector3.up * 1.25f - eye;
            if (Physics.Raycast(eye, toDesk, out var hit, player.InteractDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<VibeCoderNPC>() == coder)
                coder.ResumeDeskWork();
        }

        public void BroadcastCoderThrow(int coderNetId, Vector3 origin, Vector3 velocity)
        {
            var sync = CoopWorldSync.Instance;
            if (!IsCoopActive || _hostPlayerId == 0 || sync == null || !sync.CanBroadcastCoderThrow(coderNetId)) return;
            SendCustomPacket(new CoopPacketDto
            {
                kind = "throw",
                playerId = LocalPlayerId,
                intArg = coderNetId,
                px = origin.x,
                py = origin.y,
                pz = origin.z,
                vx = velocity.x,
                vy = velocity.y,
                vz = velocity.z
            }, true);
        }

        public void NotifyLocalDowned(bool downed)
        {
            if (!IsCoopActive) return;
            SendCustomPacket(new CoopPacketDto
            {
                kind = "downed",
                playerId = LocalPlayerId,
                sequence = ++_outgoingPoseSequence,
                downed = downed,
                displayName = GetLocalDisplayName()
            }, true);
        }

        public void BroadcastPartnerCarry(int targetPlayerId, bool carrying, Vector3 shoulderPos)
        {
            if (!IsCoopActive) return;
            SendCustomPacket(new CoopPacketDto
            {
                kind = "carry_partner",
                playerId = LocalPlayerId,
                sequence = ++_outgoingCarrySequence,
                targetPlayerId = targetPlayerId,
                boolArg = carrying,
                px = shoulderPos.x,
                py = shoulderPos.y,
                pz = shoulderPos.z
            }, !carrying);
        }

        public void SendCustomPacket(CoopPacketDto pkt, bool reliable = false)
        {
            if (Role == CoopRole.Offline) return;

            if (pkt.playerId == 0) pkt.playerId = LocalPlayerId;
            pkt.floor = GameStateManager.Instance ? GameStateManager.Instance.CurrentFloor : 0;
            var steam = SteamCoopTransport.Instance;
            if (pkt.steamId == 0 && steam != null) pkt.steamId = steam.LocalSteamId;

            string json = JsonUtility.ToJson(pkt);
            if (Encoding.UTF8.GetByteCount(json) > MaxJsonPacketBytes) return;

            if (steam != null && steam.InSteamLobby)
            {
                steam.BroadcastJson(json, reliable);
            }

            if (_gameSocket != null)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                if (Role == CoopRole.Guest && _hostEndpoint != null)
                {
                    SendRawUdp(_hostEndpoint, bytes);
                }
                else if (Role == CoopRole.Host && _guestEndpoints.Count > 0)
                {
                    foreach (var kv in _guestEndpoints)
                    {
                        if (SendRawUdp(kv.Value, bytes) && _cliLanTestRole == "HOST")
                        {
                            if (pkt.kind == "world") _cliLanWorldsSent++;
                            if (pkt.kind == "pose") _cliLanPosesSent++;
                        }
                    }
                }
            }
        }

        private void SendHelloPacket()
        {
            var player = PlayerFPSController.Instance;
            var hello = new CoopPacketDto
            {
                kind = "hello",
                floor = GameStateManager.Instance ? GameStateManager.Instance.CurrentFloor : 0,
                playerId = LocalPlayerId,
                sequence = ++_outgoingPoseSequence,
                appearance = GameAppearance.Current.Pack(),
                weapon = WeaponSystem.Instance != null ? (int)WeaponSystem.Instance.EquippedWeapon : 0,
                px = player != null ? player.transform.position.x : 0f,
                py = player != null ? player.transform.position.y : 0f,
                pz = player != null ? player.transform.position.z : 0f,
                yaw = player != null ? player.CurrentYaw : 0f,
                pitch = player != null ? player.CurrentPitch : 0f,
                downed = player != null && player.IsDowned,
                boolArg = Role == CoopRole.Host,
                displayName = GetLocalDisplayName()
            };
            if (Role == CoopRole.Offline && _hostEndpoint != null)
                SendRawUdp(_hostEndpoint, Encoding.UTF8.GetBytes(JsonUtility.ToJson(hello)));
            else
                SendCustomPacket(hello, true);
            if (Role == CoopRole.Offline && _hostEndpoint != null)
            {
                _nextHelloTime = Time.unscaledTime + _joinRetryDelay;
                _joinRetryDelay = Mathf.Min(4f, _joinRetryDelay * 2f);
            }
            else _nextHelloTime = Time.unscaledTime + 1f;
        }

        private string GetLocalDisplayName()
        {
            var steam = SteamCoopTransport.Instance;
            string name = steam != null && !string.IsNullOrWhiteSpace(steam.LocalSteamName)
                ? steam.LocalSteamName : Environment.MachineName;
            if (string.IsNullOrWhiteSpace(name)) return LocalizationDB.T("Игрок", "Player");
            return name.Length <= MaxNameLength ? name : name.Substring(0, MaxNameLength);
        }

        private static bool Within(float value, float limit) => value >= -limit && value <= limit;
        internal static bool IsWorldCoordinate(float value) => Within(value, 10000f);
        internal static bool IsValidYaw(float value) => Within(value, 3600f);

        private static bool IsValidPacket(CoopPacketDto pkt)
        {
            if (pkt.playerId <= 0 || pkt.sequence < 0 || (pkt.displayName != null && pkt.displayName.Length > MaxNameLength) ||
                !string.IsNullOrEmpty(pkt.label) || (pkt.kind != "world" && !string.IsNullOrEmpty(pkt.payload)))
                return false;

            if (!IsWorldCoordinate(pkt.px) || !IsWorldCoordinate(pkt.py) || !IsWorldCoordinate(pkt.pz) ||
                !Within(pkt.vx, 1000f) || !Within(pkt.vy, 1000f) || !Within(pkt.vz, 1000f)) return false;

            switch (pkt.kind)
            {
                case "hello":
                case "pose":
                    return IsValidYaw(pkt.yaw) && Within(pkt.pitch, 360f) &&
                        pkt.weapon >= 0 && pkt.weapon <= (int)WeaponType.SawedOff;
                case "world":
                    return !string.IsNullOrEmpty(pkt.payload) ||
                        (pkt.cash >= 0 && pkt.seated >= 0 && pkt.bossHp >= 0f && pkt.bossHp <= float.MaxValue &&
                         pkt.bossShield >= 0f && pkt.bossShield <= float.MaxValue);
                case "emote":
                    return pkt.intArg >= (int)CoopEmoteKind.Point && pkt.intArg <= (int)CoopEmoteKind.Dance90s;
                case "ping":
                    return pkt.sequence > 0 && pkt.intArg >= (int)PingTargetCategory.WaterPuddle &&
                        pkt.intArg <= (int)PingTargetCategory.EmptyOrGeneric;
                case "ff":
                    return pkt.targetPlayerId > 0 && pkt.intArg >= 0 && pkt.intArg <= (int)WeaponType.SawedOff;
                case "carry_partner":
                    return pkt.targetPlayerId > 0 && pkt.targetPlayerId != pkt.playerId;
                case "revive":
                case "full":
                    return pkt.targetPlayerId > 0;
                case "p1_repair":
                    return pkt.floor == 1 && pkt.sequence > 0 &&
                        (pkt.intArg == (int)StationKind.ServerRack || pkt.intArg == (int)StationKind.BugTerminal);
                case "rack_service":
                    return pkt.floor == 1 && pkt.sequence > 0 && pkt.intArg == (int)StationKind.ServerRack;
                case "farm_task":
                    return pkt.floor == 3 && Floor3Station.IsTeamTask((Floor3StationKind)pkt.intArg);
                case "security_task":
                    return pkt.floor == 4 && Floor4Station.IsTeamTask((Floor4StationKind)pkt.intArg);
                case "remind":
                case "throw":
                    return pkt.intArg > 0;
                case "downed":
                case "bye":
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryReadDatagram(byte[] raw, int limit, out CoopPacketDto packet)
        {
            packet = default;
            if (raw == null || raw.Length == 0 || raw.Length > limit) return false;
            try
            {
                packet = JsonUtility.FromJson<CoopPacketDto>(PacketEncoding.GetString(raw));
                return true;
            }
            catch (ArgumentException) { return false; } // Invalid UTF-8 or JSON in this datagram only.
        }

        // Poll on the owning thread: room teardown cannot race a blocking Receive or a late enqueue.
        private bool PollGameSocket()
        {
            if (_gameSocket == null) return true;
            var any = new IPEndPoint(IPAddress.Any, 0);
            for (int i = 0; i < MaxPacketsPerFrame; i++)
            {
                try
                {
                    if (!_gameSocket.Client.Poll(0, SelectMode.SelectRead)) break;
                    byte[] raw = _gameSocket.Receive(ref any);
                    if (TryReadDatagram(raw, MaxJsonPacketBytes, out var dto) && IsValidPacket(dto))
                        _incoming.Enqueue(any, 0, dto);
                }
                catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { break; }
                catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset) { }
                catch (SocketException) { return false; }
            }
            return true;
        }

        private void Update()
        {
            if (_destination != 0 || GameSaveSystem.IsTravelPending) return;
            EnsureSteamSubscriptions();
            if (!PollGameSocket())
            {
                var steam = SteamCoopTransport.Instance;
                if (Role == CoopRole.Host && steam != null && steam.InSteamLobby)
                {
                    _gameSocket?.Close();
                    _discoverySocket?.Close();
                    _gameSocket = _discoverySocket = null;
                    _stalePeerIds.Clear();
                    _stalePeerIds.AddRange(_guestEndpoints.Keys);
                    foreach (int id in _stalePeerIds) RemovePeer(id);
                    AnnounceStatus(new CoopStatusMessage("Связь по локальной сети потеряна. Комната Steam открыта.", "LAN disconnected. The Steam room is still open.", "局域网连接已断开，Steam 房间仍然开放。"));
                }
                else EndLanJoin(new CoopStatusMessage("Связь по локальной сети потеряна.", "LAN connection lost.", "局域网连接已断开。"));
            }
            ProcessIncomingPackets();
            UpdateRemoteCarry();
            PollDiscoveryBeacon();
            UpdateVoicePeerPositions();
            PruneStalePeers();

            float dt = GameStateManager.UnscaledStep;
            TickCliLanSelfTest(dt);
            if (Role == CoopRole.Offline)
            {
                if (_hostEndpoint != null)
                {
                    if (Time.unscaledTime >= _joinDeadline)
                        EndLanJoin(new CoopStatusMessage("Ведущий не ответил. Проверь адрес и попробуй снова.", "The host did not respond. Check the address and try again.", "房主未响应，请检查地址后重试。"));
                    else if (Time.unscaledTime >= _nextHelloTime)
                        SendHelloPacket();
                }
                return;
            }
            if (Role == CoopRole.Guest && _hostPlayerId == 0 && Time.unscaledTime >= _joinDeadline)
            {
                ShutdownSession();
                AnnounceStatus(HostDisconnected);
                return;
            }
            if (PlayerFPSController.Instance == null && Time.unscaledTime >= _nextHelloTime)
                SendHelloPacket();
            _syncSendTimer -= dt;
            if (_syncSendTimer <= 0f)
            {
                _syncSendTimer = 1f / 20f; // 20Hz smooth state sync
                BroadcastLocalPoseAndState();
            }

            if (Role == CoopRole.Host && _discoverySocket != null)
            {
                _beaconTimer -= dt;
                if (_beaconTimer <= 0f)
                {
                    _beaconTimer = 1.5f;
                    SendDiscoveryBeacon();
                }
            }
        }

        private void EndLanJoin(CoopStatusMessage reason)
        {
            ResetSessionState();
            AnnounceStatus(reason);
        }

        private void AnnounceStatus(CoopStatusMessage reason)
        {
            _statusText = reason;
            PresentRoomStatus(3.2f);
        }

        // A room has its own live status line. Writing to the hidden HUD
        // here would clear a paused conversation and play it on the next shift.
        private void PresentRoomStatus(float duration, bool entering = false)
        {
            var game = GameStateManager.Instance;
            if (!game || game.CurrentScreen == GameScreen.CoopLobby) return;
            // Host and Join are dispatched before SetScreen(CoopLobby).
            if (entering && (game.CurrentScreen is GameScreen.Settings or GameScreen.MainMenu)) return;
            game.RequestBanner(StatusText, duration);
        }

        private void SendRoomFull(IPEndPoint endpoint, int playerId)
        {
            var full = new CoopPacketDto { kind = "full", playerId = LocalPlayerId, targetPlayerId = playerId };
            SendRawUdp(endpoint, Encoding.UTF8.GetBytes(JsonUtility.ToJson(full)));
        }

        private void UpdateVoicePeerPositions()
        {
            var voice = SteamProximityVoice.Instance;
            var steam = SteamCoopTransport.Instance;
            if (voice == null || steam == null || !steam.InSteamLobby) return;

            foreach (var kv in _remoteAvatars)
            {
                var avatar = kv.Value;
                if (avatar == null) continue;
                if (steam.IsOtherLobbyMember(avatar.SteamId))
                {
                    voice.UpdatePeerPosition(avatar.SteamId, avatar.transform.position);
                    avatar.SetSpeakingState(voice.IsPeerSpeaking(avatar.SteamId));
                }
            }
        }

        private void PruneStalePeers()
        {
            if (Role == CoopRole.Offline || _peerLastSeenTime.Count == 0) return;

            float now = Time.unscaledTime;
            _stalePeerIds.Clear();
            foreach (var kv in _peerLastSeenTime)
            {
                if (now - kv.Value > PeerTimeout)
                {
                    _stalePeerIds.Add(kv.Key);
                }
            }

            for (int i = 0; i < _stalePeerIds.Count; i++)
            {
                int id = _stalePeerIds[i];
                if (Role == CoopRole.Guest && id == _hostPlayerId)
                {
                    ShutdownSession();
                    AnnounceStatus(HostDisconnected);
                    return;
                }
                RemovePeer(id, announce: true);
            }
        }

        private static CoopStatusMessage HostDisconnected => new CoopStatusMessage("Связь с ведущим потеряна. Войди снова.", "Host connection lost. Rejoin the room.", "与房主的连接已断开，请重新加入。");

        private void RemovePeer(int id, bool announce = false)
        {
            if (Role == CoopRole.Guest && id == _hostPlayerId)
            {
                // Steam can report the departing member before it announces the next owner.
                _hostPlayerId = 0;
                _joinDeadline = Time.unscaledTime + PeerTimeout;
                GetComponent<CoopWorldSync>()?.ResetSessionState(preserveRosterIds: _steamLobbyId != 0);
            }
            _peerLastSeenTime.Remove(id);
            bool wasLanGuest = _guestEndpoints.Remove(id);
            if (wasLanGuest)
                SteamCoopTransport.Instance?.SetLanGuestCount(_guestEndpoints.Count);
            if (Role == CoopRole.Host)
                RelayPeerPacket(new CoopPacketDto { kind = "bye", playerId = id }, wasLanGuest);
            var local = PlayerFPSController.Instance;
            if (_remoteCarrierId == id || _remotePassengerId == id) ClearRemoteCarry();
            GetComponent<CoopWorldSync>()?.RemovePartnerPing(id);
            if (!_remoteAvatars.TryGetValue(id, out var avatar)) return;
            _remoteAvatars.Remove(id);
            if (avatar == null) return;
            if (avatar.SteamId != 0) SteamProximityVoice.Instance?.RemoveEmitter(avatar.SteamId);
            if (local != null && local.CarriedPartner == avatar) local.ReleaseCarriedPartner(false);
            Destroy(avatar.gameObject);
            if (announce)
                GameStateManager.Instance?.RequestBanner(LocalizationDB.T("Напарник отключился.", "A teammate disconnected.", "一名队友已断开连接。"), 3.2f);
        }

        private void ProcessIncomingPackets()
        {
            var steam = SteamCoopTransport.Instance;

            for (int i = 0; i < MaxPacketsPerFrame && _incoming.TryDequeue(out var item); i++)
            {
                var ep = item.ep;
                var pkt = item.pkt;
                if (ep != null && _gameSocket == null) continue;
                if (pkt.playerId <= 0 || pkt.playerId == LocalPlayerId) continue;
                bool presence = pkt.kind == "hello" || pkt.kind == "pose";
                if (_hostEndpoint != null && !Equals(_hostEndpoint, ep)) continue;
                if (ep == null)
                {
                    if (steam == null || !steam.IsOtherLobbyMember(item.sender)) continue;
                    if (_remoteAvatars.TryGetValue(pkt.playerId, out var existingPeer) && existingPeer != null &&
                        existingPeer.SteamId != pkt.steamId) continue;
                    if (pkt.steamId != 0 && presence)
                    {
                        bool duplicate = false;
                        foreach (var avatar in _remoteAvatars.Values)
                            if (avatar != null && avatar.SteamId == pkt.steamId && avatar.PlayerId != pkt.playerId)
                                duplicate = true;
                        if (duplicate) continue;
                    }
                }
                if (_hostEndpoint != null && pkt.kind == "full" && pkt.targetPlayerId == LocalPlayerId &&
                    (_hostPlayerId == 0 || _hostPlayerId == pkt.playerId))
                {
                    EndLanJoin(new CoopStatusMessage("Комната заполнена (3/3).", "Room full (3/3).", "房间已满（3/3）。"));
                    return;
                }
                if (Role == CoopRole.Offline)
                {
                    if (_hostEndpoint == null) continue;
                    if (!presence || !pkt.boolArg) continue;
                    Role = CoopRole.Guest;
                    _statusText = new CoopStatusMessage("Подключено к {0}", "Connected to {0}", "已连接到 {0}", _hostEndpoint.Address);
                }
                if (Role == CoopRole.Host)
                {
                    // A guest never authors the world, even when bridging two transports.
                    if (pkt.kind == "world" || pkt.kind == "full") continue;
                    if (presence) pkt.boolArg = false;
                    if (ep != null)
                    {
                        if (_guestEndpoints.TryGetValue(pkt.playerId, out var previous))
                        {
                            if (!previous.Equals(ep))
                            {
                                // Same player retrying from a fresh ephemeral port.
                                if (pkt.kind != "hello" || !previous.Address.Equals(ep.Address) ||
                                    _guestEndpoints.ContainsValue(ep)) continue;
                                _guestEndpoints[pkt.playerId] = ep;
                            }
                        }
                        else
                        {
                            if (pkt.kind != "hello" || _remoteAvatars.ContainsKey(pkt.playerId)) continue;
                            if (_guestEndpoints.ContainsValue(ep)) continue;
                            if (ConnectedPlayerCount >= MaxPlayers)
                            {
                                SendRoomFull(ep, pkt.playerId);
                                continue;
                            }
                            _guestEndpoints.Add(pkt.playerId, ep);
                            steam?.SetLanGuestCount(_guestEndpoints.Count);
                        }
                        pkt.steamId = 0; // LAN peers have no Steam voice session in this room.
                    }
                    else if (_guestEndpoints.ContainsKey(pkt.playerId) ||
                             (!_remoteAvatars.ContainsKey(pkt.playerId) && (!presence || _remoteAvatars.Count >= MaxPlayers - 1)))
                        continue;
                    // RemovePeer relays a single bye for both explicit leaves and timeouts.
                    if (pkt.kind is not ("bye" or "remind" or "p1_repair" or "rack_service" or "farm_task" or "security_task"))
                        RelayPeerPacket(pkt, ep != null);
                }

                if (Role == CoopRole.Guest && pkt.boolArg && presence)
                {
                    if (_hostPlayerId != 0 && _hostPlayerId != pkt.playerId) continue;
                    _hostPlayerId = pkt.playerId;
                }
                if (pkt.kind == "world" && pkt.playerId != _hostPlayerId) continue;
                if (!_remoteAvatars.ContainsKey(pkt.playerId) && (!presence || _remoteAvatars.Count >= MaxPlayers - 1)) continue;
                _peerLastSeenTime[pkt.playerId] = Time.unscaledTime;
                _cliLanTestRxPackets++;
                if (pkt.kind != "world" && pkt.kind != "bye" && pkt.floor != 0 &&
                    GameStateManager.Instance && pkt.floor != GameStateManager.Instance.CurrentFloor)
                {
                    if (presence && _remoteAvatars.TryGetValue(pkt.playerId, out var away) && away)
                        away.gameObject.SetActive(false);
                    continue;
                }

                switch (pkt.kind)
                {
                    case "bye":
                        if (_hostEndpoint != null && pkt.playerId == _hostPlayerId)
                        {
                            EndLanJoin(new CoopStatusMessage("Ведущий закрыл комнату.", "The host closed the room.", "房主已关闭房间。"));
                            return;
                        }
                        RemovePeer(pkt.playerId, announce: true);
                        break;
                    case "hello":
                    case "pose":
                    {
                        if (_remoteAvatars.ContainsKey(pkt.playerId) || _remoteAvatars.Count < MaxPlayers - 1)
                        {
                            RemotePartnerAvatar avatar = GetOrCreateRemoteAvatar(pkt.playerId);
                            if (!avatar.gameObject.activeSelf) avatar.gameObject.SetActive(true);
                            bool wasDowned = avatar.IsDowned;
                            avatar.ApplyNetworkState(pkt);
                            if (!wasDowned && avatar.IsDowned) AnnounceDowned();
                        }
                        if (pkt.kind == "hello" && Role == CoopRole.Host)
                        {
                            SendHelloPacket();
                        }
                        break;
                    }
                    case "world":
                    {
                        if (Role == CoopRole.Guest)
                        {
                            if (!string.IsNullOrEmpty(pkt.payload))
                            {
                                OnWorldSnapshotJson?.Invoke(pkt.payload);
                            }
                            else
                            {
                                // Even a legacy cash-only packet cannot rewrite a final receipt.
                                var security = Floor4Director.Instance;
                                if (security && (security.Finished || security.HasHostReport)) break;
                                var gsm = GameStateManager.Instance;
                                if (gsm != null)
                                {
                                    gsm.HasHostWorld = true;
                                    Narrative.MeetingMinutes.ReceivedWorld(gsm);
                                    Narrative.FactoryShare.ReceivedCopy(gsm, false);
                                    // Legacy balance-only messages cannot certify a new ending.
                                    if (gsm.CurrentFloor == 1 && gsm.Verdict == AgentVerdict.Pending &&
                                        (gsm.BossDefeated || gsm.BossEscapedPursuit)) gsm.SharedLiftAct = true;
                                    gsm.Cash = pkt.cash;
                                    gsm.SeatedCodersCount = pkt.seated;
                                    if (gsm.CurrentFloor == 1) gsm.ReceiveOfficeRates(null);
                                }
                                var boss = ElevatorBossController.Instance;
                                if (boss != null && boss.IsActive)
                                {
                                    boss.Hp = pkt.bossHp;
                                    boss.ShieldHp = pkt.bossShield;
                                }
                            }
                        }
                        break;
                    }
                    case "emote":
                    {
                        if (TryGetRemoteAvatar(pkt.playerId, out var avatar))
                        {
                            avatar.TriggerEmote((CoopEmoteKind)Mathf.Clamp(pkt.intArg, 0, 4));
                        }
                        break;
                    }
                    case "ping":
                        GetComponent<CoopWorldSync>()?.HandlePartnerPing(pkt);
                        break;
                    case "ff":
                    {
                        HandleFriendlyFirePacket(pkt);
                        break;
                    }
                    case "revive":
                    {
                        HandleRevivePacket(pkt);
                        break;
                    }
                    case "downed":
                    {
                        HandleDownedPacket(pkt);
                        break;
                    }
                    case "p1_repair":
                    case "rack_service":
                    case "farm_task":
                    case "security_task":
                        HandleStationRequest(pkt);
                        break;
                    case "remind":
                        HandleDeskReminder(pkt);
                        break;
                    case "throw":
                    {
                        HandleCoderThrowPacket(pkt);
                        break;
                    }
                    case "carry_partner":
                    {
                        HandlePartnerCarry(pkt);
                        break;
                    }
                }
            }
        }

        private void RelayPeerPacket(CoopPacketDto pkt, bool fromLan)
        {
            var steam = SteamCoopTransport.Instance;
            bool sendToSteam = fromLan && steam != null && steam.InSteamLobby;
            if (_guestEndpoints.Count == 0 && !sendToSteam) return;
            string json = JsonUtility.ToJson(pkt);
            if (_guestEndpoints.Count > 0)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                foreach (var peer in _guestEndpoints)
                    if (peer.Key != pkt.playerId) SendRawUdp(peer.Value, bytes);
            }
            if (sendToSteam) steam.BroadcastJson(json, pkt.kind != "pose" && (pkt.kind != "carry_partner" || !pkt.boolArg));
        }

        private void HandleFriendlyFirePacket(CoopPacketDto pkt)
        {
            Vector3 impulse = new Vector3(pkt.vx, pkt.vy, pkt.vz);
            WeaponType wt = (WeaponType)Mathf.Clamp(pkt.intArg, 0, 5);

            if (pkt.targetPlayerId == LocalPlayerId)
            {
                string jokeLine = wt switch
                {
                    WeaponType.Belt => LocalizationDB.T(
                        "Эй! Ты чё ремнём по своим лупишь?!",
                        "Hey! Why are you whipping your own partner?!"),
                    WeaponType.SolderingIron => LocalizationDB.T(
                        "Ай! Паяльник убери, я свой!",
                        "Ow! Watch that soldering iron, I'm on your side!"),
                    _ => LocalizationDB.T(
                        "Осторожнее! Своих не бей!",
                        "Watch it! Friendly fire!")
                };
                PlayerFPSController.Instance?.ApplyComedyKnockback(impulse, jokeLine);
            }
            else if (TryGetRemoteAvatar(pkt.targetPlayerId, out var targetAvatar))
            {
                targetAvatar.TriggerFriendlyFireFlinch(impulse);
            }
        }

        private void HandleRevivePacket(CoopPacketDto pkt)
        {
            if (!pkt.boolArg) return;
            if (_remotePassengerId == pkt.targetPlayerId) ClearRemoteCarry();

            if (pkt.targetPlayerId == LocalPlayerId)
            {
                PlayerFPSController.Instance?.ReviveFromDowned();
            }
            else if (TryGetRemoteAvatar(pkt.targetPlayerId, out var avatar))
            {
                avatar.SetDownedState(false);
                if (PlayerFPSController.Instance != null && PlayerFPSController.Instance.CarriedPartner == avatar)
                {
                    PlayerFPSController.Instance.ReleaseCarriedPartner(false);
                }
            }
        }

        private void HandlePartnerCarry(CoopPacketDto pkt)
        {
            if (!TryGetRemoteAvatar(pkt.playerId, out var carrier) || !carrier.AcceptCarrySequence(pkt.sequence)) return;
            if (!pkt.boolArg)
            {
                if (_remoteCarrierId == pkt.playerId && _remotePassengerId == pkt.targetPlayerId)
                    ClearRemoteCarry();
                return;
            }

            var local = PlayerFPSController.Instance;
            if (carrier.IsDowned || local == null || local.CarriedPartner != null) return;
            RemotePartnerAvatar passenger = null;
            if (pkt.targetPlayerId == LocalPlayerId)
            {
                if (!local.IsDowned) return;
            }
            else if (!TryGetRemoteAvatar(pkt.targetPlayerId, out passenger) || !passenger.IsDowned) return;

            float now = Time.unscaledTime;
            if (_remoteCarrierId != 0 && _remoteCarrierId != pkt.playerId && now - _carrySampleTime < CarryLeaseSeconds) return;
            bool newCarry = _remoteCarrierId != pkt.playerId || _remotePassengerId != pkt.targetPlayerId;
            Vector3 shoulder = new Vector3(pkt.px, pkt.py, pkt.pz);
            if (newCarry)
            {
                ClearRemoteCarry();
                _remoteCarrierId = pkt.playerId;
                _remotePassengerId = pkt.targetPlayerId;
                passenger?.SetRemoteCarrier(carrier);
            }

            float elapsed = now - _carrySampleTime;
            // Restart from the visible point, not the last packet. Bursts in a single frame
            // collapse to the newest endpoint; a pickup or teleport never sweeps across the room.
            _previousShoulder = newCarry || elapsed > 0.3f || (shoulder - _nextShoulder).sqrMagnitude > 9f
                ? shoulder : InterpolatedShoulder(now);
            if (newCarry || elapsed > 0.001f)
                _carrySampleInterval = Mathf.Clamp(elapsed, 0.04f, 0.12f);
            _nextShoulder = shoulder;
            _carrySampleTime = now;
        }

        private Vector3 InterpolatedShoulder(float now) =>
            Vector3.Lerp(_previousShoulder, _nextShoulder, (now - _carrySampleTime) / _carrySampleInterval);

        private void UpdateRemoteCarry()
        {
            if (_remoteCarrierId == 0) return;
            var local = PlayerFPSController.Instance;
            float now = Time.unscaledTime;
            bool passengerDown = _remotePassengerId == LocalPlayerId
                ? local != null && local.IsDowned
                : TryGetRemoteAvatar(_remotePassengerId, out var passenger) && passenger.IsDowned;
            if (!passengerDown || now - _carrySampleTime >= CarryLeaseSeconds ||
                !TryGetRemoteAvatar(_remoteCarrierId, out var carrier) || carrier.IsDowned)
            {
                ClearRemoteCarry();
                return;
            }
            if (_remotePassengerId == LocalPlayerId)
                local.SetCarriedByRemotePartner(true, InterpolatedShoulder(now));
        }

        private void ClearRemoteCarry()
        {
            if (_remotePassengerId == LocalPlayerId)
                PlayerFPSController.Instance?.SetCarriedByRemotePartner(false, Vector3.zero);
            else if (TryGetRemoteAvatar(_remotePassengerId, out var passenger))
                passenger.SetRemoteCarrier(null);
            _remoteCarrierId = _remotePassengerId = 0;
        }

        private void HandleDownedPacket(CoopPacketDto pkt)
        {
            if (!_remoteAvatars.ContainsKey(pkt.playerId) && _remoteAvatars.Count >= MaxPlayers - 1) return;
            RemotePartnerAvatar avatar = GetOrCreateRemoteAvatar(pkt.playerId);
            if (!avatar.AcceptPoseSequence(pkt.sequence)) return;
            if (!string.IsNullOrWhiteSpace(pkt.displayName))
            {
                avatar.SetDisplayName(pkt.displayName);
            }
            if (pkt.downed && !avatar.IsDowned) AnnounceDowned();
            avatar.SetDownedState(pkt.downed);
        }

        private static void AnnounceDowned()
        {
            StudioAudioSystem.Instance?.PlaySfx("radio_chirp", 0.85f, 0.78f);
            GameStateManager.Instance?.RequestBanner(LocalizationDB.T(
                "Напарник ранен. Удерживай [E], чтобы поднять, или нажми [R], чтобы нести.",
                "Teammate down. Hold [E] to revive or press [R] to carry.",
                "队友倒地。按住 [E] 救起，或按 [R] 背起。"), 4f);
        }

        private void HandleCoderThrowPacket(CoopPacketDto pkt)
        {
            Vector3 origin = new Vector3(pkt.px, pkt.py, pkt.pz);
            Vector3 velocity = new Vector3(pkt.vx, pkt.vy, pkt.vz);
            var sync = CoopWorldSync.Instance;
            VibeCoderNPC coder = sync != null ? sync.FindCoderByNetId(pkt.intArg) : null;
            if (coder != null)
            {
                // A late pass is not a second hire after the host has
                // already signed this seat or picked the candidate up.
                if (coder.State == CoderAIState.SeatedAtDesk || Role == CoopRole.Host &&
                    coder.State == CoderAIState.Carried) return;
                coder.LaunchThrown(origin, velocity);
                StudioAudioSystem.Instance?.PlaySfxAtPoint("belt_whip", origin, 0.8f, 1.3f);
            }
        }

        private void BroadcastLocalPoseAndState()
        {
            var player = PlayerFPSController.Instance;
            if (player == null) return;

            var pose = new CoopPacketDto
            {
                kind = "pose",
                playerId = LocalPlayerId,
                sequence = ++_outgoingPoseSequence,
                appearance = GameAppearance.Current.Pack(),
                weapon = WeaponSystem.Instance != null ? (int)WeaponSystem.Instance.EquippedWeapon : 0,
                px = player.transform.position.x,
                py = player.transform.position.y,
                pz = player.transform.position.z,
                yaw = player.CurrentYaw,
                pitch = player.CurrentPitch,
                crouching = player.IsCrouching,
                firing = _localFiredSinceLastSend,
                downed = player.IsDowned,
                boolArg = Role == CoopRole.Host,
                displayName = GetLocalDisplayName()
            };
            _localFiredSinceLastSend = false;

            SendCustomPacket(pose, false);
        }

        private void SendDiscoveryBeacon()
        {
            if (_discoverySocket == null) return;
            try
            {
                var beacon = new CoopPacketDto
                {
                    kind = "beacon",
                    playerId = LocalPlayerId,
                    seated = ConnectedPlayerCount,
                    label = GetLocalDisplayName()
                };
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(beacon));
                _discoverySocket.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
            }
            catch
            {
                // Ignore broadcast errors on restricted interfaces
            }
        }

        private void PollDiscoveryBeacon()
        {
            if (Role != CoopRole.Offline || _discoverySocket == null) return;
            float now = Time.unscaledTime;
            for (int i = _discoveredHosts.Count - 1; i >= 0; i--)
                if (now - _discoveredHosts[i].LastSeenTime > 5f) _discoveredHosts.RemoveAt(i);
            try
            {
                for (int i = 0; i < 8 && _discoverySocket.Available > 0; i++)
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] raw = _discoverySocket.Receive(ref remote);
                    if (!TryReadDatagram(raw, 2048, out var dto) || dto.kind != "beacon" ||
                        dto.playerId <= 0 || dto.playerId == LocalPlayerId ||
                        dto.seated < 1 || dto.seated > MaxPlayers || (dto.label != null && dto.label.Length > MaxNameLength)) continue;

                    string ip = remote.Address.ToString();
                    var existing = _discoveredHosts.Find(h => h.Address == ip);
                    if (existing == null)
                    {
                        if (_discoveredHosts.Count >= 32) continue;
                        existing = new DiscoveredLanHost { Address = ip };
                        _discoveredHosts.Add(existing);
                    }
                    existing.HostName = string.IsNullOrEmpty(dto.label) ? ip : dto.label;
                    existing.Players = Mathf.Clamp(dto.seated, 1, MaxPlayers);
                    existing.LastSeenTime = Time.unscaledTime;
                }
            }
            catch
            {
                // Non-blocking poll
            }
        }

        private bool SendRawUdp(IPEndPoint target, byte[] bytes)
        {
            if (_gameSocket == null || target == null || bytes == null || bytes.Length == 0 || bytes.Length > MaxJsonPacketBytes) return false;
            try
            {
                return _gameSocket.Send(bytes, bytes.Length, target) == bytes.Length;
            }
            catch
            {
                // Ignore transient UDP drops
                return false;
            }
        }

        private RemotePartnerAvatar GetOrCreateRemoteAvatar(int playerId)
        {
            if (_remoteAvatars.TryGetValue(playerId, out var existing) && existing != null)
                return existing;

            var go = new GameObject($"CoopPartner_{playerId}");
            go.transform.SetParent(transform, true);
            var avatar = go.AddComponent<RemotePartnerAvatar>();
            avatar.Initialize(playerId);
            _remoteAvatars[playerId] = avatar;
            return avatar;
        }
    }

    /// <summary>
    /// Articulated 3D remote co-op partner avatar:
    /// - Loads Hero90s_Unity (or char_partner_90s fallback), applies live synced GameAppearance & weapons
    /// - Implements IInteractable with CapsuleCollider for [E] Revive and [R] Shoulder Carry when Downed
    /// - Renders camera-facing 3D overhead nameplate with Speaking icon, Emote labels, and Downed alert
    /// - Animates Quick Emotes (Point, Facepalm, ComeHere, Dance90s) and comedy friendly-fire flinch.
    /// </summary>
    public sealed class RemotePartnerAvatar : MonoBehaviour, IInteractable
    {
        public int PlayerId { get; private set; }
        public ulong SteamId { get; private set; }
        public string DisplayName { get; private set; }
        private bool _hasRemoteDisplayName;
        public bool IsDowned { get; private set; }
        public bool IsCarriedByLocal { get; private set; }
        public bool IsCarriedByTeammate => _remoteCarrier != null;
        public bool IsSpeaking { get; private set; }
        public CoopEmoteKind ActiveEmote { get; private set; }

        public Transform RightArmBone;
        public Transform RightForearmBone;
        public Transform LeftArmBone;
        public Transform LeftForearmBone;
        public Transform SpineBone;
        public Transform HeadBone;
        public Transform SocketWeaponR;
        public Transform SocketHat;
        public Transform SocketEyewear;

        private HeroWeaponPoseDriver _shotgunPose;
        private bool _shotgunMountCalibrated;
        private GameObject _heroRoot;
        private PartnerSuit _suit;
        private PartnerLocomotion _stride;
        private bool _crouchVisual;
        private GameObject _mountedWeapon;
        private GameObject _mountedHat;
        private GameObject _mountedEyewear;
        private CapsuleCollider _hitCollider;
        private Canvas _nameplateCanvas;
        private UnityEngine.UI.Text _nameplate;
        private RectTransform _reviveCross;

        private Quaternion _rightArmRestLocalRot = Quaternion.identity;
        private Quaternion _rightForearmRestLocalRot = Quaternion.identity;
        private Quaternion _leftArmRestLocalRot = Quaternion.identity;
        private Quaternion _leftForearmRestLocalRot = Quaternion.identity;
        private Quaternion _spineRestLocalRot = Quaternion.identity;
        private Quaternion _headRestLocalRot = Quaternion.identity;
        private WeaponType _currentWeapon = WeaponType.BareHands;

        private int _lastPackedAppearance = -1;
        private int _lastWeapon = -1;
        private Vector3 _targetPos;
        private float _targetYaw;
        private float _targetPitch;
        private bool _hasInitialPose;
        private long _lastPoseSequence;
        private long _lastCarrySequence;
        private RemotePartnerAvatar _remoteCarrier;
        private float _mountStartedAt;
        private Vector3 _mountFromPosition;
        private Quaternion _mountFromRotation;
        private float _emoteTimer;
        private float _flinchTimer;
        private Vector3 _flinchDir;

        public void Initialize(int playerId)
        {
            PlayerId = playerId;
            DisplayName = DefaultPartnerName();

            _heroRoot = RuntimeModelLoader.TryInstantiateModel("Hero", "Hero90s_Unity", transform)
                ?? RuntimeModelLoader.TryInstantiateModel("Characters", "char_partner_90s", transform);

            if (_heroRoot == null)
            {
                _heroRoot = new GameObject("CoopHeroStandIn");
                _heroRoot.transform.SetParent(transform, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(_heroRoot.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                Destroy(body.GetComponent<Collider>());
                body.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(181, 34, 46, 255));
            }
            else
            {
                _heroRoot.transform.localPosition = Vector3.zero;
                _heroRoot.transform.localRotation = Quaternion.identity;
                _heroRoot.transform.localScale = Vector3.one;
                foreach (var c in _heroRoot.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }

            // Root capsule collider for [E] revive raycasts, [R] carry, and Belt/Solder friendly-fire hits
            _hitCollider = gameObject.AddComponent<CapsuleCollider>();
            _hitCollider.center = new Vector3(0f, 0.92f, 0f);
            _hitCollider.radius = 0.44f;
            _hitCollider.height = 1.84f;

            RightArmBone = FindRecursive(_heroRoot.transform, "RightUpperArm")
                ?? FindRecursive(_heroRoot.transform, "RightArm");
            RightForearmBone = FindRecursive(_heroRoot.transform, "RightLowerArm");
            LeftArmBone = FindRecursive(_heroRoot.transform, "LeftUpperArm")
                ?? FindRecursive(_heroRoot.transform, "LeftArm");
            LeftForearmBone = FindRecursive(_heroRoot.transform, "LeftLowerArm");
            SpineBone = FindRecursive(_heroRoot.transform, "Spine")
                ?? FindRecursive(_heroRoot.transform, "UpperChest")
                ?? FindRecursive(_heroRoot.transform, "Chest");
            HeadBone = FindRecursive(_heroRoot.transform, "Head");
            Transform rightHand = FindRecursive(_heroRoot.transform, "RightHand");

            if (RightArmBone != null) _rightArmRestLocalRot = RightArmBone.localRotation;
            if (RightForearmBone != null) _rightForearmRestLocalRot = RightForearmBone.localRotation;
            if (LeftArmBone != null) _leftArmRestLocalRot = LeftArmBone.localRotation;
            if (LeftForearmBone != null) _leftForearmRestLocalRot = LeftForearmBone.localRotation;
            if (SpineBone != null) _spineRestLocalRot = SpineBone.localRotation;
            if (HeadBone != null) _headRestLocalRot = HeadBone.localRotation;

            SocketWeaponR = FindRecursive(_heroRoot.transform, "Socket_Weapon_R");
            SocketHat = FindRecursive(_heroRoot.transform, "Socket_Hat");
            SocketEyewear = FindRecursive(_heroRoot.transform, "Socket_Eyewear");

            if (SocketWeaponR == null)
            {
                Transform handParent = rightHand ?? RightForearmBone ?? RightArmBone ?? _heroRoot.transform;
                var sw = new GameObject("Socket_Weapon_R");
                sw.transform.SetParent(handParent, false);
                sw.transform.localPosition = handParent == _heroRoot.transform
                    ? new Vector3(0.32f, 0.82f, 0.08f)
                    : new Vector3(0f, 0.08f, 0.04f);
                SocketWeaponR = sw.transform;
            }
            if (SocketHat == null)
            {
                var sh = new GameObject("Socket_Hat");
                sh.transform.SetParent(_heroRoot.transform, false);
                sh.transform.localPosition = new Vector3(0f, 1.675f, -0.009f);
                SocketHat = sh.transform;
            }
            if (SocketEyewear == null)
            {
                var se = new GameObject("Socket_Eyewear");
                se.transform.SetParent(_heroRoot.transform, false);
                se.transform.localPosition = new Vector3(0f, 1.595f, 0.109f);
                SocketEyewear = se.transform;
            }

            if (!HeroWeaponPoseDriver.TryCreate(_heroRoot, SocketWeaponR, out _shotgunPose, out string poseError))
                Debug.LogWarning("[RemotePartnerAvatar] Reviewed shotgun pose unavailable: " + poseError);

            if (HeadBone)
            {
                // Capture the authored rest fit once, before the first pose.
                // Imported sockets already parented to bones stay untouched.
                if (SocketHat.parent == _heroRoot.transform) SocketHat.SetParent(HeadBone, true);
                if (SocketEyewear.parent == _heroRoot.transform) SocketEyewear.SetParent(HeadBone, true);
            }
            if (Application.isPlaying) _suit = new PartnerSuit(transform, _heroRoot.transform);
            CreateNameplate();
            RefreshNameplateText();
        }

        private void OnEnable()
        {
            LocalizationDB.OnLanguageChanged += HandleNameplateLanguageChanged;
            HandleNameplateLanguageChanged(LocalizationDB.CurrentLanguage);
        }

        private void OnDisable()
        {
            LocalizationDB.OnLanguageChanged -= HandleNameplateLanguageChanged;
            _shotgunPose?.Release();
        }

        private void OnDestroy() => _suit?.Release();

        private void HandleNameplateLanguageChanged(string _)
        {
            if (!_hasRemoteDisplayName)
                DisplayName = DefaultPartnerName();
            ApplyNameplateFont();
            RefreshNameplateText();
        }

        private string DefaultPartnerName() =>
            LocalizationDB.T("Напарник #", "Partner #", "队友 #") + (PlayerId % 1000);

        private void ApplyNameplateFont()
        {
            if (_nameplate != null)
                _nameplate.font = LocalizationDB.GetBodyFont();
        }

        private bool UseReviewedShotgunPose => _shotgunMountCalibrated &&
            _currentWeapon == WeaponType.SawedOff && !IsDowned && !IsCarriedByLocal &&
            ActiveEmote == CoopEmoteKind.None;

        private void CreateNameplate()
        {
            var npGo = new GameObject("PartnerNameplate", typeof(RectTransform), typeof(Canvas));
            npGo.transform.SetParent(transform, false);
            _nameplateCanvas = npGo.GetComponent<Canvas>();
            _nameplateCanvas.renderMode = RenderMode.WorldSpace;
            _nameplateCanvas.enabled = false;
            var backing = npGo.AddComponent<UnityEngine.UI.Image>();
            backing.color = new Color32(23, 24, 28, 240);
            backing.raycastTarget = false;

            var textGo = new GameObject("Name", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            textGo.transform.SetParent(npGo.transform, false);
            _nameplate = textGo.GetComponent<UnityEngine.UI.Text>();
            _nameplate.rectTransform.anchorMin = Vector2.zero;
            _nameplate.rectTransform.anchorMax = Vector2.one;
            _nameplate.alignment = TextAnchor.MiddleCenter;
            _nameplate.fontSize = 32;
            _nameplate.supportRichText = false;
            _nameplate.raycastTarget = false;
            _nameplate.horizontalOverflow = HorizontalWrapMode.Overflow;
            _nameplate.verticalOverflow = VerticalWrapMode.Overflow;
            ApplyNameplateFont();

            _reviveCross = (RectTransform)new GameObject("ReviveBeacon", typeof(RectTransform)).transform;
            _reviveCross.SetParent(npGo.transform, false);
            _reviveCross.anchorMin = _reviveCross.anchorMax = new Vector2(0f, 0.5f);
            _reviveCross.anchoredPosition = new Vector2(28f, 0f);
            CreateBeaconBar("Horizontal", new Vector2(28f, 8f));
            CreateBeaconBar("Vertical", new Vector2(8f, 28f));
        }

        private void CreateBeaconBar(string part, Vector2 size)
        {
            var bar = new GameObject(part, typeof(RectTransform), typeof(UnityEngine.UI.Image))
                .GetComponent<UnityEngine.UI.Image>();
            bar.rectTransform.SetParent(_reviveCross, false);
            bar.rectTransform.sizeDelta = size;
            bar.raycastTarget = false;
            bar.color = new Color32(255, 190, 75, 255);
        }

        public void SetDisplayName(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return;
            _hasRemoteDisplayName = true;
            if (DisplayName != displayName)
            {
                DisplayName = displayName;
                RefreshNameplateText();
            }
        }

        public void SetDownedState(bool downed)
        {
            if (IsDowned == downed) return;
            IsDowned = downed;
            if (downed) _shotgunPose?.Release();
            if (!downed && IsCarriedByLocal)
            {
                SetCarriedByLocal(false);
            }
            RefreshNameplateText();
        }

        public void SetCarriedByLocal(bool carried)
        {
            if (IsCarriedByLocal == carried) return;
            IsCarriedByLocal = carried;
            UpdateCarryAttachment();
        }

        internal void SetRemoteCarrier(RemotePartnerAvatar carrier)
        {
            if (_remoteCarrier == carrier) return;
            _remoteCarrier = carrier;
            UpdateCarryAttachment();
        }

        // Zero is the unsequenced legacy protocol; stop accepting it after a sequenced sample.
        private static bool AcceptSequence(long sequence, ref long last)
        {
            if (last > 0 && sequence <= last) return false;
            last = sequence;
            return true;
        }

        internal bool AcceptCarrySequence(long sequence) => AcceptSequence(sequence, ref _lastCarrySequence);
        internal bool AcceptPoseSequence(long sequence) => AcceptSequence(sequence, ref _lastPoseSequence);

        private void UpdateCarryAttachment()
        {
            bool carried = IsCarriedByLocal || IsCarriedByTeammate;
            if (_hitCollider != null) _hitCollider.enabled = !carried;
            if (carried)
            {
                _shotgunPose?.Release();
                _mountStartedAt = Time.time;
                _mountFromPosition = transform.position;
                _mountFromRotation = transform.rotation;
            }
            RefreshNameplateText();
        }

        public void SetSpeakingState(bool speaking)
        {
            if (IsSpeaking == speaking) return;
            IsSpeaking = speaking;
            RefreshNameplateText();
        }

        public void TriggerEmote(CoopEmoteKind emote)
        {
            ActiveEmote = emote;
            if (emote != CoopEmoteKind.None) _shotgunPose?.Release();
            _emoteTimer = emote == CoopEmoteKind.None ? 0f : 2.8f;
            RefreshNameplateText();
        }

        public void TriggerFriendlyFireFlinch(Vector3 pushDir)
        {
            _flinchTimer = 0.45f;
            _flinchDir = pushDir.sqrMagnitude > 0.001f ? pushDir.normalized : -transform.forward;
        }

        public bool CanInteract()
        {
            var local = PlayerFPSController.Instance;
            return IsDowned && !IsCarriedByLocal && !IsCarriedByTeammate && local != null && !local.IsDowned && local.CarriedPartner == null;
        }

        public string GetPromptText()
        {
            return LocalizationDB.FormatT(
                "[E] Поднять {0} / [R] Взять на плечо",
                "[E] Revive {0} / [R] Shoulder Carry",
                DisplayName);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            SetDownedState(false);
            LanCoopSession.Instance?.BroadcastReviveAction(PlayerId, true);
            StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.85f, 1.12f);
            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.FormatT(
                    "Напарник {0} поднят на ноги!",
                    "Partner {0} revived!",
                    DisplayName),
                2.8f);
        }

        public void ApplyNetworkState(CoopPacketDto pkt)
        {
            if (!AcceptPoseSequence(pkt.sequence)) return;
            _crouchVisual = pkt.crouching;
            if (pkt.steamId != 0) SteamId = pkt.steamId;
            if (!string.IsNullOrWhiteSpace(pkt.displayName)) SetDisplayName(pkt.displayName);

            _targetPos = new Vector3(pkt.px, pkt.py, pkt.pz);
            _targetYaw = pkt.yaw;
            _targetPitch = pkt.pitch;
            if (!_hasInitialPose)
            {
                _hasInitialPose = true;
                transform.position = _targetPos;
                transform.rotation = Quaternion.Euler(0f, _targetYaw, 0f);
            }

            if (pkt.downed != IsDowned)
            {
                SetDownedState(pkt.downed);
            }

            if (pkt.appearance != _lastPackedAppearance)
            {
                _lastPackedAppearance = pkt.appearance;
                var app = GameAppearance.Unpack(pkt.appearance);
                app.ApplyMaterialsToCharacter(_heroRoot);
                SwapAccessory(ref _mountedHat, SocketHat, app.HatAsset);
                SwapAccessory(ref _mountedEyewear, SocketEyewear, app.EyewearAsset);
                if (_mountedHat) CharacterWardrobeStage.FitHeadwear(_mountedHat.transform, app.HatAsset);
                if (_mountedEyewear) CharacterWardrobeStage.FitEyewear(_mountedEyewear.transform, app.EyewearAsset);
            }

            if (pkt.weapon != _lastWeapon)
            {
                _lastWeapon = pkt.weapon;
                _currentWeapon = (WeaponType)Mathf.Clamp(pkt.weapon, 0, 5);
                SwapWeapon(_currentWeapon);
            }

            if (pkt.firing && SocketWeaponR != null)
            {
                Vector3 muzzle = SocketWeaponR.position + transform.forward * 0.25f;
                if (_currentWeapon == WeaponType.MicroUzi || _currentWeapon == WeaponType.SawedOff)
                {
                    CombatJuiceVFX.Instance?.SpawnMuzzleFlash(muzzle, transform.forward, 0.85f, _currentWeapon == WeaponType.SawedOff);
                    CombatJuiceVFX.Instance?.SpawnBulletTracer(muzzle, muzzle + transform.forward * 18f, 0.028f, 0.06f);
                }
            }
        }

        private void Update()
        {
            // Release before the carried-player early return as well as ordinary
            // weapon/emote transitions. Legacy poses never inherit curled fingers.
            _stride?.RemoveLayer();
            if (!UseReviewedShotgunPose) _shotgunPose?.Release();
            float rawDt = Time.deltaTime;
            float dt = Application.isPlaying ? rawDt : 0.5f;
            float animClock = Time.time > 0.01f ? Time.time : 0.72f;

            if (_emoteTimer > 0f && rawDt > 0.0001f)
            {
                _emoteTimer -= rawDt;
                if (_emoteTimer <= 0f)
                {
                    ActiveEmote = CoopEmoteKind.None;
                    RefreshNameplateText();
                }
            }

            if (_flinchTimer > 0f)
            {
                _flinchTimer = Mathf.Max(0f, _flinchTimer - rawDt);
            }

            if (_mountedWeapon != null)
            {
                bool showWeapon = !IsDowned && !IsCarriedByLocal && ActiveEmote == CoopEmoteKind.None;
                if (_mountedWeapon.activeSelf != showWeapon)
                    _mountedWeapon.SetActive(showWeapon);
            }

            var localCarrier = IsCarriedByLocal ? PlayerFPSController.Instance : null;
            if (localCarrier != null || IsCarriedByTeammate)
            {
                _stride?.Reset();
                Transform carrier = localCarrier != null ? localCarrier.transform : _remoteCarrier.transform;
                Quaternion yawRot = Quaternion.Euler(0f, carrier.eulerAngles.y, 0f);
                float bobY = localCarrier != null
                    ? Mathf.Sin(animClock * 8.5f) * 0.028f * Mathf.Clamp01(localCarrier.HorizontalSpeed / 3f) : 0f;
                Vector3 shoulder = carrier.position + yawRot * new Vector3(0.46f, 1.22f + bobY, 0.42f);
                float mount = Application.isPlaying ? Mathf.SmoothStep(0f, 1f, (Time.time - _mountStartedAt) / 0.18f) : 1f;
                transform.SetPositionAndRotation(Vector3.Lerp(_mountFromPosition, shoulder, mount),
                    Quaternion.Slerp(_mountFromRotation, yawRot * Quaternion.Euler(70f, 150f, -16f), mount));
                if (_heroRoot != null)
                {
                    float blend = 1f - Mathf.Exp(-20f * dt);
                    var model = _heroRoot.transform;
                    model.localPosition = Vector3.Lerp(model.localPosition, Vector3.zero, blend);
                    model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.identity, blend);
                    model.localScale = Vector3.Lerp(model.localScale, Vector3.one * 0.56f, blend);
                }
                if (!Application.isPlaying) LateUpdate();
                return;
            }

            transform.position = Vector3.Lerp(transform.position, _targetPos, 1f - Mathf.Exp(-14f * dt));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _targetYaw, 0f), 1f - Mathf.Exp(-14f * dt));

            if (_heroRoot != null)
            {
                float flinchWave = _flinchTimer > 0f ? Mathf.Sin((_flinchTimer / 0.45f) * Mathf.PI) : 0f;
                Vector3 localFlinch = transform.InverseTransformDirection(_flinchDir);
                float flinchPitch = flinchWave * -22f * Mathf.Clamp(localFlinch.z, -1f, 1f);
                float flinchRoll = flinchWave * 18f * Mathf.Clamp(localFlinch.x, -1f, 1f);
                if (Application.isPlaying && _hasInitialPose && !IsDowned && ActiveEmote != CoopEmoteKind.Dance90s)
                {
                    if (_stride == null) _stride = new PartnerLocomotion(transform, _heroRoot.transform);
                    if (_stride.Ready && (_currentWeapon == WeaponType.BareHands || ActiveEmote != CoopEmoteKind.None))
                    {
                        _stride.Reaction = new Vector2(flinchPitch, flinchRoll);
                        flinchPitch = flinchRoll = 0f;
                    }
                }
                else _stride?.Reset();

                float danceBobY = (!IsDowned && ActiveEmote == CoopEmoteKind.Dance90s)
                    ? Mathf.Abs(Mathf.Sin(animClock * 9.5f)) * 0.11f
                    : 0f;
                float danceYaw = (!IsDowned && ActiveEmote == CoopEmoteKind.Dance90s)
                    ? Mathf.Sin(animClock * 4.75f) * 24f
                    : 0f;
                float danceRoll = (!IsDowned && ActiveEmote == CoopEmoteKind.Dance90s)
                    ? Mathf.Cos(animClock * 9.5f) * 14f
                    : 0f;

                Vector3 targetLocalPos = IsDowned
                    ? new Vector3(0f, 0.22f, 0.72f)
                    : new Vector3(0f, danceBobY, 0f);
                Quaternion targetLocalRot = IsDowned
                    ? Quaternion.Euler(-78f, 18f, 12f + Mathf.Sin(animClock * 3.2f) * 4f)
                    : Quaternion.Euler(flinchPitch, danceYaw, flinchRoll + danceRoll);
                _heroRoot.transform.localPosition = Vector3.Lerp(_heroRoot.transform.localPosition, targetLocalPos, 1f - Mathf.Exp(-12f * dt));
                _heroRoot.transform.localRotation = Quaternion.Slerp(_heroRoot.transform.localRotation, targetLocalRot, 1f - Mathf.Exp(-12f * dt));
                _heroRoot.transform.localScale = Vector3.Lerp(_heroRoot.transform.localScale, Vector3.one, 1f - Mathf.Exp(-12f * dt));
            }

            UpdateArticulatedEmoteAndAim(dt, animClock);
            if (_stride != null && _stride.Ready && !IsDowned && ActiveEmote != CoopEmoteKind.Dance90s)
            {
                Transform model = _heroRoot.transform;
                if (model.localPosition.sqrMagnitude < .000001f &&
                    Mathf.Abs(model.localScale.x - 1f) < .001f && Quaternion.Angle(model.localRotation, Quaternion.identity) < .25f)
                    _stride.Animate(dt, _crouchVisual, ActiveEmote, _currentWeapon == WeaponType.BareHands || ActiveEmote != CoopEmoteKind.None);
                else _stride.Reset();
            }
            if (!Application.isPlaying) LateUpdate();
        }

        private void LateUpdate()
        {
            _suit?.Drape();
            if (_nameplateCanvas == null) return;
            var player = PlayerFPSController.Instance;
            Camera cam = player != null ? player.PlayerCamera : null;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null)
            {
                _nameplateCanvas.enabled = false;
                return;
            }

            bool rescue = IsDowned && !IsCarriedByLocal && !IsCarriedByTeammate;
            float height = IsCarriedByLocal || IsCarriedByTeammate ? 0.42f : IsDowned ? 1.02f : 2.18f;
            Vector3 anchor = transform.position + Vector3.up * height;
            Vector3 viewport = cam.WorldToViewportPoint(anchor);
            _nameplateCanvas.enabled = rescue || (viewport.z > cam.nearClipPlane && viewport.z < cam.farClipPlane);
            if (!_nameplateCanvas.enabled) return;
            if (_nameplateCanvas.worldCamera != cam) _nameplateCanvas.worldCamera = cam;

            if (rescue)
            {
                // Pin off-screen rescues inside the view. Targets behind the camera must not mirror left/right.
                Vector2 extent = ((RectTransform)_nameplateCanvas.transform).rect.size * 0.5f + Vector2.one * 16f;
                float edgeX = Mathf.Max(0.10f, 0.5f - extent.x / (1440f * cam.aspect));
                float edgeY = Mathf.Max(0.10f, 0.5f - extent.y / 1440f);
                Vector2 offset = new Vector2(viewport.x - 0.5f, viewport.y - 0.5f);
                bool behind = viewport.z <= cam.nearClipPlane;
                if (behind)
                {
                    Vector3 bearing = cam.transform.InverseTransformPoint(anchor);
                    offset = new Vector2(bearing.x / cam.aspect, bearing.y - Mathf.Abs(bearing.z));
                    if (offset.sqrMagnitude < 0.0001f) offset = Vector2.down;
                }
                float spill = Mathf.Max(Mathf.Abs(offset.x) / edgeX, Mathf.Abs(offset.y) / edgeY);
                if (behind || spill > 1f) offset /= spill;
                // Draw at the same bearing in front of desks and walls.
                viewport = new Vector3(0.5f + offset.x, 0.5f + offset.y, cam.nearClipPlane + 0.03f);
                anchor = cam.ViewportToWorldPoint(viewport);
                float pulse = 1f + 0.10f * Mathf.Sin(Time.unscaledTime * 4f);
                _reviveCross.localScale = Vector3.one * pulse;
            }
            float frustumHeight = cam.orthographic ? 2f * cam.orthographicSize :
                2f * viewport.z * Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
            Transform plate = _nameplateCanvas.transform;
            plate.SetPositionAndRotation(anchor, cam.transform.rotation);
            plate.localScale = Vector3.one * (frustumHeight / 1440f);
        }

        private void UpdateArticulatedEmoteAndAim(float dt, float animClock = 0.72f)
        {
            float blend = 1f - Mathf.Exp(-12f * dt);
            if (_shotgunPose != null && UseReviewedShotgunPose)
            {
                // Legacy code owns Spine/Head; return them to their neutral base
                // before the driver aims their common Chest child. The four old
                // arm Euler assignments below must not run in this branch.
                if (SpineBone != null) SpineBone.localRotation = Quaternion.Slerp(SpineBone.localRotation, _spineRestLocalRot, blend);
                if (HeadBone != null) HeadBone.localRotation = Quaternion.Slerp(HeadBone.localRotation, _headRestLocalRot, blend);
                _shotgunPose.Apply(true, _targetPitch, blend);
                return;
            }
            _shotgunPose?.Release();
            Quaternion targetRightArm = _currentWeapon == WeaponType.BareHands
                ? _rightArmRestLocalRot
                : _rightArmRestLocalRot * Quaternion.Euler(Mathf.Clamp(_targetPitch, -45f, 45f) - 74f, 0f, 0f);
            Quaternion targetRightFore = _currentWeapon == WeaponType.BareHands
                ? _rightForearmRestLocalRot
                : _rightForearmRestLocalRot * Quaternion.Euler(-12f, 0f, 0f);
            Quaternion targetLeftArm = _leftArmRestLocalRot;
            Quaternion targetLeftFore = _leftForearmRestLocalRot;
            Quaternion targetSpine = _spineRestLocalRot;
            Quaternion targetHead = _headRestLocalRot;

            if (IsDowned)
            {
                // Downed pose: reaching one hand up for revive while other braces on chest
                targetRightArm = _rightArmRestLocalRot * Quaternion.Euler(-118f + Mathf.Sin(animClock * 4f) * 8f, 12f, 16f);
                targetRightFore = _rightForearmRestLocalRot * Quaternion.Euler(-18f, 0f, 0f);
                targetLeftArm = _leftArmRestLocalRot * Quaternion.Euler(-42f, -20f, -12f);
                targetLeftFore = _leftForearmRestLocalRot * Quaternion.Euler(-75f, 0f, 0f);
                targetHead = _headRestLocalRot * Quaternion.Euler(22f, -10f, 0f);
            }
            else if (ActiveEmote != CoopEmoteKind.None)
            {
                float t = animClock;
                bool directed = _stride != null && _stride.Signals && ActiveEmote != CoopEmoteKind.Dance90s;
                if (directed)
                {
                    targetRightArm = _rightArmRestLocalRot;
                    targetRightFore = _rightForearmRestLocalRot;
                    if (ActiveEmote == CoopEmoteKind.Facepalm)
                        targetHead *= Quaternion.Euler(12f, Mathf.Sin(t * 5.2f) * 4f, 0f);
                }
                else switch (ActiveEmote)
                {
                    case CoopEmoteKind.Point:
                    {
                        float jab = Mathf.Sin(t * 7.5f) * 6f;
                        targetRightArm = _rightArmRestLocalRot * Quaternion.Euler(-92f + jab, 0f, 0f);
                        targetRightFore = _rightForearmRestLocalRot;
                        break;
                    }
                    case CoopEmoteKind.Facepalm:
                    {
                        targetRightArm = _rightArmRestLocalRot * Quaternion.Euler(-138f, 22f, -26f);
                        targetRightFore = _rightForearmRestLocalRot * Quaternion.Euler(-62f, 0f, 0f);
                        targetHead = _headRestLocalRot * Quaternion.Euler(14f, Mathf.Sin(t * 5.2f) * 18f, 0f);
                        break;
                    }
                    case CoopEmoteKind.ComeHere:
                    {
                        float wave = Mathf.Sin(t * 11f) * 24f;
                        targetRightArm = _rightArmRestLocalRot * Quaternion.Euler(-132f, 0f, 18f + wave * 0.5f);
                        targetRightFore = _rightForearmRestLocalRot * Quaternion.Euler(-38f + wave, 0f, 0f);
                        break;
                    }
                    case CoopEmoteKind.Dance90s:
                    {
                        float beat = Mathf.Sin(t * 9.5f);
                        float offBeat = Mathf.Cos(t * 9.5f);
                        targetSpine = _spineRestLocalRot * Quaternion.Euler(beat * 12f, offBeat * 18f, beat * 16f);
                        targetHead = _headRestLocalRot * Quaternion.Euler(beat * 14f, -offBeat * 14f, 0f);
                        targetRightArm = _rightArmRestLocalRot * Quaternion.Euler(-142f + beat * 28f, 0f, 38f);
                        targetRightFore = _rightForearmRestLocalRot * Quaternion.Euler(-48f, 0f, 0f);
                        targetLeftArm = _leftArmRestLocalRot * Quaternion.Euler(-122f - beat * 28f, 0f, -38f);
                        targetLeftFore = _leftForearmRestLocalRot * Quaternion.Euler(-52f, 0f, 0f);
                        break;
                    }
                }
            }

            if (RightArmBone != null) RightArmBone.localRotation = Quaternion.Slerp(RightArmBone.localRotation, targetRightArm, blend);
            if (RightForearmBone != null) RightForearmBone.localRotation = Quaternion.Slerp(RightForearmBone.localRotation, targetRightFore, blend);
            if (LeftArmBone != null) LeftArmBone.localRotation = Quaternion.Slerp(LeftArmBone.localRotation, targetLeftArm, blend);
            if (LeftForearmBone != null) LeftForearmBone.localRotation = Quaternion.Slerp(LeftForearmBone.localRotation, targetLeftFore, blend);
            if (SpineBone != null) SpineBone.localRotation = Quaternion.Slerp(SpineBone.localRotation, targetSpine, blend);
            if (HeadBone != null) HeadBone.localRotation = Quaternion.Slerp(HeadBone.localRotation, targetHead, blend);
        }

        private void RefreshNameplateText()
        {
            if (_nameplate == null) return;
            // Steam names can contain line breaks and emoji; never split a displayed character.
            string singleLine = System.Text.RegularExpressions.Regex.Replace(
                DisplayName ?? string.Empty, @"[\p{Cc}\p{Zl}\p{Zp}]+", " ").Trim();
            if (singleLine.Length == 0) singleLine = DefaultPartnerName();
            var name = new System.Globalization.StringInfo(singleLine);
            string title = name.LengthInTextElements > 22 ? name.SubstringByTextElements(0, 21) + "…" : singleLine;
            string state;
            bool rescue = IsDowned && !IsCarriedByLocal && !IsCarriedByTeammate;
            if (IsCarriedByLocal)
                state = LocalizationDB.T("У вас на плече", "On your shoulder", "你正在背负");
            else if (IsCarriedByTeammate)
                state = LocalizationDB.T("Несёт напарник", "Being carried", "队友正在背负");
            else if (rescue)
                state = LocalizationDB.T("Нужна помощь", "Needs help", "需要救助");
            else
            {
                if (IsSpeaking) title += LocalizationDB.T(" [МИК]", " [MIC]", " [语音]");
                state = ActiveEmote switch
                {
                    CoopEmoteKind.Point => LocalizationDB.T("Смотри туда!", "Look there!", "看那边！"),
                    CoopEmoteKind.Facepalm => LocalizationDB.T("Рукалицо", "Facepalm", "捂脸"),
                    CoopEmoteKind.ComeHere => LocalizationDB.T("Все ко мне!", "Come here!", "来我这边！"),
                    CoopEmoteKind.Dance90s => LocalizationDB.T("Диско 90-х!", "90s dance!", "九十年代迪斯科！"),
                    _ => string.Empty
                };
            }

            _nameplate.text = string.IsNullOrEmpty(state) ? title : title + "\n" + state;
            _nameplate.color = IsDowned || ActiveEmote != CoopEmoteKind.None ? new Color32(255, 231, 176, 255) :
                IsSpeaking ? new Color32(147, 245, 196, 255) : new Color32(249, 246, 232, 255);
            _reviveCross.gameObject.SetActive(rescue);
            float leftInset = rescue ? 54f : 12f;
            var bounds = (RectTransform)_nameplateCanvas.transform;
            bounds.sizeDelta = new Vector2(_nameplate.preferredWidth + leftInset + 12f, _nameplate.preferredHeight + 10f);
            _nameplate.rectTransform.offsetMin = new Vector2(leftInset, 5f);
            _nameplate.rectTransform.offsetMax = new Vector2(-12f, -5f);
        }

        private void SwapWeapon(WeaponType wt)
        {
            _shotgunPose?.Release();
            _shotgunMountCalibrated = false;
            if (_mountedWeapon != null) Destroy(_mountedWeapon);
            _mountedWeapon = null;
            if (wt == WeaponType.BareHands || SocketWeaponR == null) return;

            int idx = (int)wt - 1;
            if (idx < 0 || idx >= GameStateManager.WeaponModelNames.Length) return;
            _mountedWeapon = RuntimeModelLoader.TryInstantiateModel("Weapons", GameStateManager.WeaponModelNames[idx], SocketWeaponR);
            if (_mountedWeapon != null)
            {
                foreach (var c in _mountedWeapon.GetComponentsInChildren<Collider>(true)) Destroy(c);
                if (wt == WeaponType.SawedOff && _shotgunPose != null)
                {
                    _shotgunPose.MountShotgun(_mountedWeapon.transform);
                    _shotgunMountCalibrated = true;
                }
                else
                {
                    _mountedWeapon.transform.localPosition = Vector3.zero;
                    _mountedWeapon.transform.localRotation = (wt == WeaponType.MicroUzi || wt == WeaponType.SawedOff)
                        ? Quaternion.Euler(0f, 180f, 0f)
                        : Quaternion.identity;
                    _mountedWeapon.transform.localScale = Vector3.one * (wt == WeaponType.MicroUzi ? 0.78f : 0.88f);
                }
            }
            else
            {
                _mountedWeapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _mountedWeapon.transform.SetParent(SocketWeaponR, false);
                _mountedWeapon.transform.localScale = new Vector3(0.08f, 0.12f, 0.36f);
                Destroy(_mountedWeapon.GetComponent<Collider>());
                _mountedWeapon.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(Color.gray, 0.7f, 0.6f);
            }
        }

        private static void SwapAccessory(ref GameObject current, Transform socket, string assetName)
        {
            if (current != null) Destroy(current);
            current = null;
            if (socket == null || string.IsNullOrEmpty(assetName)) return;
            current = RuntimeModelLoader.TryInstantiateModel("Cosmetics", assetName, socket);
            if (current != null)
            {
                current.transform.localPosition = Vector3.zero;
                current.transform.localRotation = Quaternion.identity;
                current.transform.localScale = Vector3.one;
                foreach (var c in current.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
        }

        private static Transform FindRecursive(Transform root, string exact)
        {
            if (root == null) return null;
            if (root.name == exact) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindRecursive(root.GetChild(i), exact);
                if (found != null) return found;
            }
            return null;
        }
    }
}
