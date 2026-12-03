using System;
using System.Collections.Concurrent;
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

        public CoopRole Role { get; private set; } = CoopRole.Offline;
        public int LocalPlayerId { get; private set; }
        private CoopStatusMessage _statusText;
        public string StatusText => _statusText.Text;
        public int ConnectedPlayerCount => Role == CoopRole.Offline ? 1 : Mathf.Min(MaxPlayers, 1 + _remoteAvatars.Count);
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
        private Thread _receiveThread;
        private volatile bool _running;

        private readonly ConcurrentQueue<(IPEndPoint ep, CoopPacketDto pkt)> _incoming =
            new ConcurrentQueue<(IPEndPoint, CoopPacketDto)>();
        private readonly Dictionary<int, IPEndPoint> _guestEndpoints = new Dictionary<int, IPEndPoint>();
        private readonly Dictionary<int, RemotePartnerAvatar> _remoteAvatars = new Dictionary<int, RemotePartnerAvatar>();
        private readonly Dictionary<int, float> _peerLastSeenTime = new Dictionary<int, float>();
        private readonly List<DiscoveredLanHost> _discoveredHosts = new List<DiscoveredLanHost>();
        private readonly List<int> _stalePeerIds = new List<int>(4);

        private IPEndPoint _hostEndpoint;
        private int _hostPlayerId;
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

            // Client retries hello until host responds
            if (_cliLanTestRole == "CLIENT" && _remoteAvatars.Count == 0 && _cliLanTestElapsed > 0.35f)
            {
                SendHelloPacket();
            }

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
            if (WeaponSystem.Instance != null)
            {
                WeaponSystem.Instance.OnWeaponFired -= HandleLocalWeaponFired;
            }
            UnsubscribeSteam();
            ShutdownSession();
        }

        private void EnsureSteamSubscriptions()
        {
            if (_steamSubscribed) return;
            var steam = SteamCoopTransport.EnsureInstance();
            if (steam == null) return;
            steam.OnJsonPacketReceived += HandleSteamJsonPacket;
            steam.OnLobbyMembersChanged += HandleSteamLobbyMembersChanged;
            _steamSubscribed = true;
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
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var dto = JsonUtility.FromJson<CoopPacketDto>(json);
                if (string.IsNullOrEmpty(dto.kind) || dto.playerId == LocalPlayerId) return;
                if (dto.steamId == 0) dto.steamId = steamId;

                var steam = SteamCoopTransport.Instance;
                if (Role == CoopRole.Offline && steam != null && steam.InSteamLobby)
                {
                    Role = steam.IsLobbyOwner ? CoopRole.Host : CoopRole.Guest;
                }

                _incoming.Enqueue((null, dto));
            }
            catch
            {
                // Ignore malformed packets safely
            }
        }

        private void HandleSteamLobbyMembersChanged(int count)
        {
            var steam = SteamCoopTransport.Instance;
            if (steam == null) return;

            if (steam.InSteamLobby)
            {
                if (Role == CoopRole.Offline)
                {
                    Role = steam.IsLobbyOwner ? CoopRole.Host : CoopRole.Guest;
                }
                else if (steam.IsLobbyOwner && Role != CoopRole.Host)
                {
                    Role = CoopRole.Host;
                }

                _statusText = new CoopStatusMessage("Комната Steam: игроков {0}/{1}", "Steam room: {0}/{1} players", "Steam 房间：{0}/{1} 名玩家", Mathf.Clamp(count, 1, MaxPlayers), MaxPlayers);

                SendHelloPacket();
            }
        }

        public void StartSoloShift()
        {
            ShutdownSession();
            _statusText = new CoopStatusMessage("Одиночная смена", "Solo shift", "单人班次");
        }

        public void StartCoopHost(bool preferSteam = true)
        {
            ShutdownSession();
            EnsureSteamSubscriptions();

            bool steamHosted = false;
            if (preferSteam)
            {
                var steam = SteamCoopTransport.EnsureInstance();
                if (steam != null && steam.IsSteamAvailable)
                {
                    steam.CreateFriendsLobby(MaxPlayers);
                    steamHosted = true;
                }
            }

            bool lanBound = TryStartLanHostSockets(out string lanError);
            if (!steamHosted && !lanBound)
            {
                _statusText = new CoopStatusMessage("Не удалось создать комнату: {0}", "Could not create the room: {0}", "无法创建房间：{0}", lanError);
                ShutdownSession();
                return;
            }

            Role = CoopRole.Host;
            _hostPlayerId = LocalPlayerId;
            _statusText = steamHosted
                ? new CoopStatusMessage("Комната Steam / LAN: до 3 игроков", "Steam / LAN room: up to 3 players", "Steam / 局域网房间：最多 3 名玩家")
                : new CoopStatusMessage("Комната в локальной сети открыта. Порт {0}.", "LAN room is open. Port {0}.", "局域网房间已开启，端口 {0}。", GameplayPort);
            GameStateManager.Instance?.RequestBanner(StatusText, 3.0f);
        }

        public void OpenSteamInvite()
        {
            EnsureSteamSubscriptions();
            var steam = SteamCoopTransport.EnsureInstance();
            if (steam != null && steam.IsSteamAvailable)
            {
                if (!steam.InSteamLobby)
                {
                    steam.CreateFriendsLobby(MaxPlayers);
                }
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

        private bool TryStartLanHostSockets(out string error)
        {
            error = string.Empty;
            try
            {
                _gameSocket = new UdpClient(GameplayPort);
                _gameSocket.EnableBroadcast = true;
                _discoverySocket = new UdpClient();
                _discoverySocket.EnableBroadcast = true;

                _running = true;
                _receiveThread = new Thread(ReceiveLoop) { IsBackground = true };
                _receiveThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { _gameSocket?.Close(); } catch { }
                try { _discoverySocket?.Close(); } catch { }
                _gameSocket = null;
                _discoverySocket = null;
                _running = false;
                return false;
            }
        }

        public void JoinHost(string ipAddress)
        {
            ShutdownSession();
            EnsureSteamSubscriptions();
            try
            {
                if (!IPAddress.TryParse(string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim(), out var ip))
                {
                    _statusText = new CoopStatusMessage("Неверный IP-адрес. Проверь адрес ведущего.", "Invalid IP address. Check the host address.", "IP 地址无效，请检查房主的地址。");
                    return;
                }

                _hostEndpoint = new IPEndPoint(ip, GameplayPort);
                _gameSocket = new UdpClient(0);

                Role = CoopRole.Guest;
                _hostPlayerId = 0;
                _running = true;
                _receiveThread = new Thread(ReceiveLoop) { IsBackground = true };
                _receiveThread.Start();

                SendHelloPacket();

                _statusText = new CoopStatusMessage("Подключено к {0}", "Connected to {0}", "已连接到 {0}", ip);
                GameStateManager.Instance?.RequestBanner(StatusText, 3.0f);
            }
            catch (Exception ex)
            {
                _statusText = new CoopStatusMessage("Не удалось подключиться: {0}", "Could not connect: {0}", "无法连接：{0}", ex.Message);
                ShutdownSession();
            }
        }

        public void StartLanDiscoveryScan()
        {
            try
            {
                if (_discoverySocket != null) return;
                _discoverySocket = new UdpClient(DiscoveryPort);
                _discoverySocket.EnableBroadcast = true;
                _discoverySocket.Client.ReceiveTimeout = 20;
            }
            catch
            {
                // Port already bound by host on same machine — ignore gracefully
            }
        }

        public void ShutdownSession()
        {
            _running = false;
            try { _gameSocket?.Close(); } catch { }
            try { _discoverySocket?.Close(); } catch { }
            _gameSocket = null;
            _discoverySocket = null;
            _guestEndpoints.Clear();
            _peerLastSeenTime.Clear();
            _hostEndpoint = null;
            _hostPlayerId = 0;

            var steam = SteamCoopTransport.Instance;
            if (steam != null && steam.InSteamLobby)
            {
                steam.LeaveLobby();
            }

            foreach (var kv in _remoteAvatars)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _remoteAvatars.Clear();
            Role = CoopRole.Offline;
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

            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                roster[0].DisplayName
            };

            foreach (var kv in _remoteAvatars)
            {
                if (roster.Count >= MaxPlayers) break;
                var avatar = kv.Value;
                if (avatar == null) continue;

                bool speaking = avatar.SteamId != 0 && voice != null && voice.IsPeerSpeaking(avatar.SteamId);
                string name = string.IsNullOrWhiteSpace(avatar.DisplayName)
                    ? LocalizationDB.FormatT("Напарник #{0}", "Partner #{0}", avatar.PlayerId % 1000)
                    : avatar.DisplayName;
                seenNames.Add(name);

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
                string[] steamNames = steam.GetMemberNames();
                if (steamNames != null)
                {
                    int syntheticIdx = 1;
                    for (int i = 0; i < steamNames.Length && roster.Count < MaxPlayers; i++)
                    {
                        string n = steamNames[i];
                        if (string.IsNullOrWhiteSpace(n) || !seenNames.Add(n)) continue;
                        roster.Add(new CoopLobbyMemberInfo
                        {
                            PlayerId = -(syntheticIdx++),
                            DisplayName = n,
                            IsHost = false,
                            IsLocal = false,
                            IsDowned = false,
                            IsSpeaking = false
                        });
                    }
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
            SendCustomPacket(new CoopPacketDto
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
            }, true);
        }

        private string GetLocalDisplayName()
        {
            var steam = SteamCoopTransport.Instance;
            if (steam != null && !string.IsNullOrWhiteSpace(steam.LocalSteamName))
            {
                return steam.LocalSteamName;
            }
            string machine = Environment.MachineName;
            return string.IsNullOrWhiteSpace(machine) ? LocalizationDB.T("Игрок", "Player") : machine;
        }

        private void ReceiveLoop()
        {
            IPEndPoint any = new IPEndPoint(IPAddress.Any, 0);
            while (_running && _gameSocket != null)
            {
                try
                {
                    byte[] raw = _gameSocket.Receive(ref any);
                    if (raw == null || raw.Length == 0) continue;
                    string json = Encoding.UTF8.GetString(raw);
                    var dto = JsonUtility.FromJson<CoopPacketDto>(json);
                    if (!string.IsNullOrEmpty(dto.kind) && dto.playerId != LocalPlayerId)
                    {
                        _incoming.Enqueue((new IPEndPoint(any.Address, any.Port), dto));
                    }
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void Update()
        {
            EnsureSteamSubscriptions();
            ProcessIncomingPackets();
            PollDiscoveryBeacon();
            UpdateVoicePeerPositions();
            PruneStalePeers();

            if (Role == CoopRole.Offline) return;

            float dt = GameStateManager.UnscaledStep;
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

            TickCliLanSelfTest(dt);
        }

        private void UpdateVoicePeerPositions()
        {
            var voice = SteamProximityVoice.Instance;
            if (voice == null) return;

            foreach (var kv in _remoteAvatars)
            {
                var avatar = kv.Value;
                if (avatar == null) continue;
                if (avatar.SteamId != 0)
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
                if (now - kv.Value > 18f)
                {
                    _stalePeerIds.Add(kv.Key);
                }
            }

            for (int i = 0; i < _stalePeerIds.Count; i++)
            {
                int id = _stalePeerIds[i];
                _peerLastSeenTime.Remove(id);
                _guestEndpoints.Remove(id);
                if (_remoteAvatars.TryGetValue(id, out var avatar))
                {
                    if (avatar != null)
                    {
                        if (PlayerFPSController.Instance != null && PlayerFPSController.Instance.CarriedPartner == avatar)
                        {
                            avatar.SetCarriedByLocal(false);
                        }
                        Destroy(avatar.gameObject);
                    }
                    _remoteAvatars.Remove(id);
                }
            }
        }

        private void ProcessIncomingPackets()
        {
            var steam = SteamCoopTransport.Instance;

            while (_incoming.TryDequeue(out var item))
            {
                var ep = item.ep;
                var pkt = item.pkt;

                if (pkt.playerId != 0 && pkt.playerId != LocalPlayerId)
                {
                    _peerLastSeenTime[pkt.playerId] = Time.unscaledTime;
                    _cliLanTestRxPackets++;
                }

                if (Role == CoopRole.Host && pkt.playerId != 0)
                {
                    if (ep != null && !_guestEndpoints.ContainsKey(pkt.playerId) && _remoteAvatars.Count < MaxPlayers - 1)
                    {
                        _guestEndpoints[pkt.playerId] = ep;
                    }

                    // Relay LAN packets to other LAN guests AND to Steam peers if hybrid
                    if (ep != null)
                    {
                        byte[] relayBytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(pkt));
                        foreach (var kv in _guestEndpoints)
                        {
                            if (kv.Key != pkt.playerId) SendRawUdp(kv.Value, relayBytes);
                        }
                        if (steam != null && steam.InSteamLobby)
                        {
                            steam.BroadcastJson(JsonUtility.ToJson(pkt), pkt.kind != "pose");
                        }
                    }
                    else if (_guestEndpoints.Count > 0)
                    {
                        // Packet came from Steam P2P -> bridge to any LAN UDP guests
                        byte[] relayBytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(pkt));
                        foreach (var kv in _guestEndpoints)
                        {
                            if (kv.Key != pkt.playerId) SendRawUdp(kv.Value, relayBytes);
                        }
                    }
                }

                if (Role == CoopRole.Guest && pkt.boolArg && (pkt.kind == "hello" || pkt.kind == "pose"))
                {
                    _hostPlayerId = pkt.playerId;
                }

                switch (pkt.kind)
                {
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
                            PlayerFPSController.Instance?.SetCarriedByRemotePartner(pkt.boolArg, new Vector3(pkt.px, pkt.py, pkt.pz));
                        }
                        break;
                    }
                }
            }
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
            try
            {
                while (_discoverySocket.Available > 0)
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] raw = _discoverySocket.Receive(ref remote);
                    var dto = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(raw));
                    if (dto.kind != "beacon" || dto.playerId == LocalPlayerId) continue;

                    string ip = remote.Address.ToString();
                    var existing = _discoveredHosts.Find(h => h.Address == ip);
                    if (existing == null)
                    {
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
            if (_gameSocket == null || target == null || bytes == null) return;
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
        public string DisplayName { get; private set; } = "Напарник";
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

        private void OnDisable()
        {
            _shotgunPose?.Release();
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

            Font font = LocalizationDB.GetBodyFont();
            if (font != null)
            {
                _nameplate.font = font;
                var mr = _nameplate.GetComponent<MeshRenderer>();
                if (mr != null && font.material != null)
                {
                    mr.sharedMaterial = font.material;
                }
            }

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
                else if (_currentWeapon == WeaponType.SolderingIron)
                {
                    VolumetricLightningVFX.SpawnArc(muzzle, muzzle + transform.forward * 2.2f, 0.18f, 0.09f, 2);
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
                    "{0}\n★ УПАЛ! [E] ПОДНЯТЬ / [R] НЕСТИ",
                    "{0}\n★ DOWN! [E] REVIVE / [R] CARRY",
                    DisplayName);
                _nameplate.color = new Color(1f, 0.32f, 0.24f, 1f);
                return;
            }

            string micTag = IsSpeaking ? " [MIC]" : string.Empty;
            string emoteLine = ActiveEmote switch
            {
                CoopEmoteKind.Point => LocalizationDB.T("\n→ СМОТРИ ТУДА!", "\n→ LOOK THERE!"),
                CoopEmoteKind.Facepalm => LocalizationDB.T("\n× РУКАЛИЦО...", "\n× FACEPALM..."),
                CoopEmoteKind.ComeHere => LocalizationDB.T("\n★ ВСЕ КО МНЕ!", "\n★ COME HERE!"),
                CoopEmoteKind.Dance90s => LocalizationDB.T("\n♪ ДИСКО 90-Х!", "\n♪ 90s DANCE!"),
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
