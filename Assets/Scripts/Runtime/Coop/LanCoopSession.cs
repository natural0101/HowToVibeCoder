using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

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
        private sealed class RoomInbox
        {
            private readonly Queue<(IPEndPoint ep, ulong sender, CoopPacketDto pkt)> _packets = new();
            public volatile bool ReceiverFailed;

            public void Enqueue(IPEndPoint ep, ulong sender, CoopPacketDto pkt)
            {
                lock (_packets)
                    if (_packets.Count < MaxPendingPackets) _packets.Enqueue((ep, sender, pkt));
            }

            public bool TryDequeue(out (IPEndPoint ep, ulong sender, CoopPacketDto pkt) item)
            {
                lock (_packets)
                {
                    if (_packets.Count != 0)
                    {
                        item = _packets.Dequeue();
                        return true;
                    }
                    item = default;
                    return false;
                }
            }

            public void DiscardDepartedSteamPackets(SteamCoopTransport steam)
            {
                // A rejoin with the same Steam ID must not revive the old peer's queued actions.
                lock (_packets)
                {
                    for (int remaining = _packets.Count; remaining > 0; remaining--)
                    {
                        var item = _packets.Dequeue();
                        if (item.ep != null || steam.IsOtherLobbyMember(item.sender))
                            _packets.Enqueue(item);
                    }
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
        private int _cliLanTestSnapshots;
        private bool _cliLanTestDone;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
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
            OnWorldSnapshotJson += _ => _cliLanTestSnapshots++;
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

            bool passed = _cliLanTestRole == "HOST"
                ? (_remoteAvatars.Count >= 1 && _cliLanTestRxPackets >= 2 && _cliLanTestElapsed >= 1.5f)
                : (_remoteAvatars.Count >= 1 && _cliLanTestRxPackets >= 2 && _cliLanTestSnapshots >= 1);

            if (passed)
            {
                _cliLanTestDone = true;
                Debug.Log($"[Lan2ProcTest] LAN_2PROC_{_cliLanTestRole}_OK peers={_remoteAvatars.Count} rxPackets={_cliLanTestRxPackets} snapshots={_cliLanTestSnapshots} sec={_cliLanTestElapsed:F2}");
                ShutdownSession();
                Application.Quit(0);
                return;
            }

            if (_cliLanTestElapsed >= 18f)
            {
                _cliLanTestDone = true;
                Debug.LogError($"[Lan2ProcTest] LAN_2PROC_{_cliLanTestRole}_TIMEOUT peers={_remoteAvatars.Count} rxPackets={_cliLanTestRxPackets} snapshots={_cliLanTestSnapshots}");
                ShutdownSession();
                Application.Quit(2);
            }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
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
                return;
            }

            if ((_steamLobbyId != 0 && (_steamLobbyId != steam.CurrentLobbyId || _steamOwnerId != steam.LobbyOwnerId)) ||
                (_gameSocket != null && (!steam.IsLobbyOwner || _hostEndpoint != null)))
            {
                if (_gameSocket != null && Role != CoopRole.Offline)
                {
                    var leave = new CoopPacketDto { kind = "bye", playerId = LocalPlayerId };
                    byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(leave));
                    if (_hostEndpoint != null) SendRawUdp(_hostEndpoint, bytes);
                    foreach (var endpoint in _guestEndpoints.Values) SendRawUdp(endpoint, bytes);
                }
                ResetSessionState();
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
                GetComponent<CoopWorldSync>()?.ResetSessionState();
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
            RemoveDepartedSteamPeers(steam);
            _statusText = new CoopStatusMessage("Комната Steam: игроков {0}/{1}", "Steam room: {0}/{1} players", "Steam 房间：{0}/{1} 名玩家", ConnectedPlayerCount, MaxPlayers);
            SendHelloPacket();
        }

        private void RemoveDepartedSteamPeers(SteamCoopTransport steam)
        {
            _incoming.DiscardDepartedSteamPackets(steam);
            _stalePeerIds.Clear();
            foreach (var kv in _remoteAvatars)
                if (!_guestEndpoints.ContainsKey(kv.Key) && kv.Value != null && kv.Value.SteamId != 0 &&
                    !steam.IsOtherLobbyMember(kv.Value.SteamId))
                    _stalePeerIds.Add(kv.Key);
            foreach (int id in _stalePeerIds) RemovePeer(id);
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
            GameStateManager.Instance?.RequestBanner(StatusText, 3.0f);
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
            GameStateManager.Instance?.RequestBanner(StatusText, 3.2f);
        }

        public void StartHost()
        {
            StartCoopHost(false);
        }

        private bool TryStartLanHostSockets()
        {
            try
            {
                _gameSocket = new UdpClient(GameplayPort);
                _gameSocket.EnableBroadcast = true;
                _discoverySocket = new UdpClient();
                _discoverySocket.EnableBroadcast = true;

                StartReceiver();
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

        public void JoinHost(string ipAddress)
        {
            if (!IPAddress.TryParse(string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim(), out var ip) ||
                ip.AddressFamily != AddressFamily.InterNetwork || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast))
            {
                _statusText = new CoopStatusMessage("Неверный IP-адрес. Проверь IPv4-адрес ведущего.", "Invalid IP address. Check the host's IPv4 address.", "IP 地址无效，请检查房主的 IPv4 地址。");
                return;
            }
            if (_hostEndpoint != null && _hostEndpoint.Address.Equals(ip)) return;
            ShutdownSession();
            EnsureSteamSubscriptions();
            try
            {
                _hostEndpoint = new IPEndPoint(ip, GameplayPort);
                _gameSocket = new UdpClient(0);
                StartReceiver();
                _joinDeadline = Time.unscaledTime + PeerTimeout;
                SendHelloPacket();
                _statusText = new CoopStatusMessage("Подключаемся к {0}…", "Connecting to {0}…", "正在连接到 {0}…", ip);
                GameStateManager.Instance?.RequestBanner(StatusText, 3.0f);
            }
            catch (Exception)
            {
                ResetSessionState();
                _statusText = new CoopStatusMessage("Не удалось открыть сетевое подключение.", "Could not open the network connection.", "无法打开网络连接。");
            }
        }

        public void StartLanDiscoveryScan()
        {
            try
            {
                if (_discoverySocket != null || _gameSocket != null || Role != CoopRole.Offline) return;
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

        private void ResetSessionState()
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
            // A receive already in flight can only enqueue into the old room's queue.
            _incoming = new RoomInbox();
            _guestEndpoints.Clear();
            _peerLastSeenTime.Clear();
            _discoveredHosts.Clear();
            _hostEndpoint = null;
            _hostPlayerId = 0;
            _remoteCarrierId = 0;
            _steamLobbyId = _steamOwnerId = 0;
            _nextHelloTime = _syncSendTimer = _beaconTimer = 0f;
            _joinDeadline = 0f;
            _joinRetryDelay = 0.5f;
            _localFiredSinceLastSend = false;
            _statusText = default;
            Role = CoopRole.Offline;
            GetComponent<CoopWorldSync>()?.ResetSessionState();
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

        public void BroadcastCoderThrow(int coderNetId, Vector3 origin, Vector3 velocity)
        {
            if (!IsCoopActive) return;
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
                        SendRawUdp(kv.Value, bytes);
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
                playerId = LocalPlayerId,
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

        private void StartReceiver()
        {
            var socket = _gameSocket;
            var queue = _incoming;
            new Thread(() => ReceiveLoop(socket, queue)) { IsBackground = true }.Start();
        }

        private static bool Within(float value, float limit) => value >= -limit && value <= limit;
        internal static bool IsWorldCoordinate(float value) => Within(value, 10000f);
        internal static bool IsValidYaw(float value) => Within(value, 3600f);

        private static bool IsValidPacket(CoopPacketDto pkt)
        {
            if (pkt.playerId <= 0 || (pkt.displayName != null && pkt.displayName.Length > MaxNameLength) ||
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
                case "ff":
                    return pkt.targetPlayerId > 0 && pkt.intArg >= 0 && pkt.intArg <= (int)WeaponType.SawedOff;
                case "carry_partner":
                case "revive":
                case "full":
                    return pkt.targetPlayerId > 0;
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

        private static void ReceiveLoop(UdpClient socket, RoomInbox queue)
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (true)
            {
                try
                {
                    byte[] raw = socket.Receive(ref any);
                    if (TryReadDatagram(raw, MaxJsonPacketBytes, out var dto) && IsValidPacket(dto))
                        queue.Enqueue(any, 0, dto);
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset) { }
                catch (SocketException) { queue.ReceiverFailed = true; return; }
            }
        }

        private void Update()
        {
            EnsureSteamSubscriptions();
            if (_incoming.ReceiverFailed)
            {
                var steam = SteamCoopTransport.Instance;
                if (Role == CoopRole.Host && steam != null && steam.InSteamLobby)
                {
                    _gameSocket?.Close();
                    _discoverySocket?.Close();
                    _gameSocket = _discoverySocket = null;
                    // The failed receiver has stopped. Keep pending Steam messages for this room.
                    _incoming.ReceiverFailed = false;
                    _stalePeerIds.Clear();
                    _stalePeerIds.AddRange(_guestEndpoints.Keys);
                    foreach (int id in _stalePeerIds) RemovePeer(id);
                }
                else EndLanJoin(HostDisconnected);
            }
            ProcessIncomingPackets();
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
                _statusText = HostDisconnected;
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
            _statusText = reason;
            GameStateManager.Instance?.RequestBanner(StatusText, 3f);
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
                    _statusText = HostDisconnected;
                    GameStateManager.Instance?.RequestBanner(StatusText, 3f);
                    return;
                }
                RemovePeer(id);
            }
        }

        private static CoopStatusMessage HostDisconnected => new CoopStatusMessage("Связь с ведущим потеряна. Можно подключиться заново.", "Disconnected from the host. You can join again.", "已与房主断开连接，可重新加入。");

        private void RemovePeer(int id)
        {
            _peerLastSeenTime.Remove(id);
            bool wasLanGuest = _guestEndpoints.Remove(id);
            if (wasLanGuest)
                SteamCoopTransport.Instance?.SetLanGuestCount(_guestEndpoints.Count);
            if (Role == CoopRole.Host)
                RelayPeerPacket(new CoopPacketDto { kind = "bye", playerId = id }, wasLanGuest);
            var local = PlayerFPSController.Instance;
            if (_remoteCarrierId == id)
            {
                local?.SetCarriedByRemotePartner(false, Vector3.zero);
                _remoteCarrierId = 0;
            }
            if (!_remoteAvatars.TryGetValue(id, out var avatar)) return;
            _remoteAvatars.Remove(id);
            if (avatar == null) return;
            if (avatar.SteamId != 0) SteamProximityVoice.Instance?.RemoveEmitter(avatar.SteamId);
            if (local != null && local.CarriedPartner == avatar) local.ReleaseCarriedPartner(false);
            Destroy(avatar.gameObject);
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
                    if (pkt.kind != "bye") RelayPeerPacket(pkt, ep != null);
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

                switch (pkt.kind)
                {
                    case "bye":
                        if (Role == CoopRole.Guest && pkt.playerId == _hostPlayerId)
                        {
                            if (_hostEndpoint != null)
                            {
                                EndLanJoin(HostDisconnected);
                                return;
                            }
                            // Steam may migrate ownership; don't leave a surviving room on bye.
                            _hostPlayerId = 0;
                            _joinDeadline = Time.unscaledTime + PeerTimeout;
                        }
                        RemovePeer(pkt.playerId);
                        break;
                    case "hello":
                    case "pose":
                    {
                        if (_remoteAvatars.ContainsKey(pkt.playerId) || _remoteAvatars.Count < MaxPlayers - 1)
                        {
                            RemotePartnerAvatar avatar = GetOrCreateRemoteAvatar(pkt.playerId);
                            avatar.ApplyNetworkState(pkt);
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
                                var gsm = GameStateManager.Instance;
                                if (gsm != null)
                                {
                                    gsm.Cash = pkt.cash;
                                    gsm.SeatedCodersCount = pkt.seated;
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
                    case "throw":
                    {
                        HandleCoderThrowPacket(pkt);
                        break;
                    }
                    case "carry_partner":
                    {
                        if (pkt.targetPlayerId == LocalPlayerId)
                        {
                            if (!pkt.boolArg && _remoteCarrierId != pkt.playerId) break;
                            _remoteCarrierId = pkt.boolArg ? pkt.playerId : 0;
                            PlayerFPSController.Instance?.SetCarriedByRemotePartner(pkt.boolArg, new Vector3(pkt.px, pkt.py, pkt.pz));
                        }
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
            if (sendToSteam) steam.BroadcastJson(json, pkt.kind != "pose");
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

        private void HandleDownedPacket(CoopPacketDto pkt)
        {
            if (!_remoteAvatars.ContainsKey(pkt.playerId) && _remoteAvatars.Count >= MaxPlayers - 1) return;
            RemotePartnerAvatar avatar = GetOrCreateRemoteAvatar(pkt.playerId);
            if (!string.IsNullOrWhiteSpace(pkt.displayName))
            {
                avatar.SetDisplayName(pkt.displayName);
            }
            avatar.SetDownedState(pkt.downed);

            if (pkt.downed)
            {
                StudioAudioSystem.Instance?.PlaySfx("radio_chirp", 0.85f, 0.78f);
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.FormatT(
                        "Напарник {0} УПАЛ! [E] Поднять / [R] Донести до Вероники!",
                        "Partner {0} is DOWN! [E] Revive / [R] Carry to Veronika!",
                        avatar.DisplayName),
                    4.0f);
            }
        }

        private void HandleCoderThrowPacket(CoopPacketDto pkt)
        {
            Vector3 origin = new Vector3(pkt.px, pkt.py, pkt.pz);
            Vector3 velocity = new Vector3(pkt.vx, pkt.vy, pkt.vz);
            var sync = CoopWorldSync.Instance;
            VibeCoderNPC coder = sync != null ? sync.FindCoderByNetId(pkt.intArg) : null;
            if (coder != null)
            {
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

        private void SendRawUdp(IPEndPoint target, byte[] bytes)
        {
            if (_gameSocket == null || target == null || bytes == null || bytes.Length == 0 || bytes.Length > MaxJsonPacketBytes) return;
            try
            {
                _gameSocket.Send(bytes, bytes.Length, target);
            }
            catch
            {
                // Ignore transient UDP drops
            }
        }

        private RemotePartnerAvatar GetOrCreateRemoteAvatar(int playerId)
        {
            if (_remoteAvatars.TryGetValue(playerId, out var existing) && existing != null)
                return existing;

            var go = new GameObject($"CoopPartner_{playerId}");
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
        private GameObject _mountedWeapon;
        private GameObject _mountedHat;
        private GameObject _mountedEyewear;
        private CapsuleCollider _hitCollider;
        private TextMesh _nameplate;
        private Transform _nameplateBg;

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
        private float _emoteTimer;
        private float _flinchTimer;
        private Vector3 _flinchDir;

        public void Initialize(int playerId)
        {
            PlayerId = playerId;
            DisplayName = LocalizationDB.FormatT("Напарник #{0}", "Partner #{0}", playerId % 1000);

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

        private void HandleNameplateLanguageChanged(string _)
        {
            if (!_hasRemoteDisplayName)
                DisplayName = LocalizationDB.FormatT("Напарник #{0}", "Partner #{0}", PlayerId % 1000);
            ApplyNameplateFont();
            RefreshNameplateText();
        }

        private void ApplyNameplateFont()
        {
            if (_nameplate == null) return;
            Font font = LocalizationDB.GetBodyFont();
            if (font == null) return;
            _nameplate.font = font;
            var renderer = _nameplate.GetComponent<MeshRenderer>();
            if (renderer != null && font.material != null)
                renderer.sharedMaterial = font.material;
        }

        private bool UseReviewedShotgunPose => _shotgunMountCalibrated &&
            _currentWeapon == WeaponType.SawedOff && !IsDowned && !IsCarriedByLocal &&
            ActiveEmote == CoopEmoteKind.None;

        private void CreateNameplate()
        {
            var npGo = new GameObject("PartnerNameplate");
            npGo.transform.SetParent(transform, false);
            npGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            _nameplate = npGo.AddComponent<TextMesh>();
            _nameplate.anchor = TextAnchor.MiddleCenter;
            _nameplate.alignment = TextAlignment.Center;
            _nameplate.characterSize = 0.0115f;
            _nameplate.fontSize = 64;
            _nameplate.color = new Color(0.95f, 0.96f, 0.90f, 1f);

            ApplyNameplateFont();

            // Dark translucent backing plate so nameplate text stays crisp against bright posters & walls
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "NameplateBg";
            bg.transform.SetParent(npGo.transform, false);
            bg.transform.localPosition = new Vector3(0f, 0f, 0.025f);
            bg.transform.localScale = new Vector3(1.15f, 0.28f, 1f);
            var bgCol = bg.GetComponent<Collider>();
            if (bgCol != null)
            {
                if (Application.isPlaying) Destroy(bgCol); else DestroyImmediate(bgCol);
            }
            var bgRend = bg.GetComponent<Renderer>();
            if (bgRend != null)
            {
                var bgShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                var bgMat = new Material(bgShader);
                bgMat.color = new Color(0.06f, 0.05f, 0.05f, 0.84f);
                bgRend.sharedMaterial = bgMat;
                bgRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bgRend.receiveShadows = false;
            }
            _nameplateBg = bg.transform;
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
            IsCarriedByLocal = carried;
            if (carried) _shotgunPose?.Release();
            if (_hitCollider != null)
            {
                _hitCollider.enabled = !carried;
            }
            if (!carried && _heroRoot != null)
            {
                _heroRoot.transform.localScale = Vector3.one;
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
            return IsDowned && !IsCarriedByLocal && local != null && !local.IsDowned && local.CarriedPartner == null;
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

            if (pkt.downed != IsDowned && !IsCarriedByLocal)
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
            if (!UseReviewedShotgunPose) _shotgunPose?.Release();
            float rawDt = Time.deltaTime;
            float dt = rawDt > 0.0001f ? rawDt : 0.5f;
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

            if (IsCarriedByLocal && PlayerFPSController.Instance != null)
            {
                var carrier = PlayerFPSController.Instance;
                Quaternion yawRot = Quaternion.Euler(0f, carrier.CurrentYaw, 0f);
                Vector3 right = yawRot * Vector3.right;
                Vector3 fwd = yawRot * Vector3.forward;
                float bobY = Mathf.Sin(animClock * 8.5f) * 0.028f * Mathf.Clamp01(carrier.HorizontalSpeed / 3f);
                transform.position = carrier.transform.position + right * 0.46f + fwd * 0.42f + Vector3.up * (1.22f + bobY);
                transform.rotation = yawRot * Quaternion.Euler(70f, 150f, -16f);
                if (_heroRoot != null)
                {
                    _heroRoot.transform.localPosition = Vector3.zero;
                    _heroRoot.transform.localRotation = Quaternion.identity;
                    _heroRoot.transform.localScale = Vector3.one * 0.56f;
                }
                LateUpdate();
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
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (_nameplate == null) return;
            Camera cam = PlayerFPSController.Instance != null && PlayerFPSController.Instance.PlayerCamera != null
                ? PlayerFPSController.Instance.PlayerCamera
                : Camera.main;
            if (cam != null)
            {
                _nameplate.transform.rotation = cam.transform.rotation;
            }
            _nameplate.transform.localPosition = IsDowned
                ? new Vector3(0f, 0.92f, 0f)
                : new Vector3(0f, 2.18f, 0f);

            if (_nameplateBg != null && !string.IsNullOrEmpty(_nameplate.text))
            {
                string[] lines = _nameplate.text.Split('\n');
                int maxChars = 6;
                for (int i = 0; i < lines.Length; i++)
                    if (lines[i].Length > maxChars) maxChars = lines[i].Length;
                float w = Mathf.Clamp(maxChars * 0.044f + 0.22f, 0.65f, 2.35f);
                float h = lines.Length >= 2 ? 0.34f : 0.20f;
                _nameplateBg.localScale = new Vector3(w, h, 1f);
            }

            if (IsDowned)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 7.5f);
                _nameplate.color = Color.Lerp(new Color(1f, 0.28f, 0.22f, 1f), new Color(1f, 0.85f, 0.24f, 1f), pulse);
            }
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
                switch (ActiveEmote)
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

            if (IsCarriedByLocal)
            {
                _nameplate.text = LocalizationDB.FormatT("НА ПЛЕЧЕ: {0}", "CARRYING: {0}", DisplayName);
                _nameplate.color = new Color(1f, 0.88f, 0.35f, 1f);
                return;
            }

            if (IsDowned)
            {
                _nameplate.text = LocalizationDB.FormatT(
                    "{0}\nУПАЛ! [E] ПОДНЯТЬ / [R] НЕСТИ",
                    "{0}\nDOWN! [E] REVIVE / [R] CARRY",
                    DisplayName);
                _nameplate.color = new Color(1f, 0.32f, 0.24f, 1f);
                return;
            }

            string micTag = IsSpeaking ? " [MIC]" : string.Empty;
            string emoteLine = ActiveEmote switch
            {
                CoopEmoteKind.Point => LocalizationDB.T("\n→ СМОТРИ ТУДА!", "\n→ LOOK THERE!"),
                CoopEmoteKind.Facepalm => LocalizationDB.T("\n× РУКАЛИЦО...", "\n× FACEPALM..."),
                CoopEmoteKind.ComeHere => LocalizationDB.T("\nВСЕ КО МНЕ!", "\nCOME HERE!"),
                CoopEmoteKind.Dance90s => LocalizationDB.T("\nДИСКО 90-Х!", "\n90s DANCE!"),
                _ => string.Empty
            };

            _nameplate.text = DisplayName + micTag + emoteLine;
            _nameplate.color = ActiveEmote != CoopEmoteKind.None
                ? new Color(1f, 0.90f, 0.42f, 1f)
                : (IsSpeaking ? new Color(0.45f, 0.96f, 0.72f, 1f) : new Color(0.95f, 0.96f, 0.90f, 1f));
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
