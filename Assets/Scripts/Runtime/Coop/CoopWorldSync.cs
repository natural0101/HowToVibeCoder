using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using HowToVibeCoder.Soul;
using UnityEngine;

namespace HowToVibeCoder.Coop
{
    [Serializable]
    public struct CoderSnapshotDto
    {
        public int netId;
        public int speciesIdx;
        public bool isShiny;
        public bool distracted;
        public bool isGuru;
        public bool isEnforcer;
        public float px, py, pz;
        public float yaw;
        public int state;
        public float hp;
    }

    // A zero verdict means no ending, including packets from older builds.
    [Serializable]
    public struct SharedFinalReport
    {
        public int verdict, earned, sold, priorDesks, shiny;
        public float seconds;

        internal bool IsValid => verdict is 1 or 2 && earned >= 0 && sold >= 0 && priorDesks >= 0 && shiny >= 0 &&
            float.IsFinite(seconds) && seconds >= 0f && seconds < int.MaxValue;
    }

    // Optional on the wire. Zero debt and zero stability are real values,
    // so an old peer must be distinguishable from a tripped circuit.
    [Serializable]
    public struct SharedVitals
    {
        public bool present;
        public float techDebt, prodStability, maxHp, maxShieldHp;

        internal bool ValidFor(WorldSnapshotDto world)
        {
            if (!(techDebt >= 0f && techDebt <= 100f && prodStability >= 0f && prodStability <= 100f)) return false;
            if (maxHp == 0f && maxShieldHp == 0f)
                return world.bossState == (int)ElevatorBossState.Inactive && world.bossHp == 0f && world.bossShield == 0f;
            return float.IsFinite(maxHp) && float.IsFinite(maxShieldHp) && maxHp >= 1f && maxShieldHp >= 1f &&
                world.bossHp <= maxHp && world.bossShield <= maxShieldHp;
        }
    }

    [Serializable]
    public sealed class WorldSnapshotDto
    {
        public long sequence;
        public string sceneName;
        public int arrivedFrom;
        public SharedFinalReport finalReport;
        public SharedVitals vitals;
        public bool factoryCopy;
        public Floor3Director.TeamTasks farmTasks;
        public Floor4Director.TeamTasks securityTasks;
        public int cash;
        public int seated;
        public bool hasKeycard;
        public bool elevatorRepaired;
        public bool wifiActive;
        public float baitX, baitY, baitZ;
        public int spilledCoolersMask;

        public int bossState;
        public float bossHp;
        public float bossShield;
        public int bossPhase;
        public float bossX, bossY, bossZ;
        public float bossYaw;

        public List<CoderSnapshotDto> coders = new List<CoderSnapshotDto>();
    }

    /// <summary>
    /// Authoritative Host -> Guest 3-Player Co-op World Synchronization:
    /// - Auto-attached to LanCoopSession in Awake() (zero scene rebuild dependency)
    /// - Host broadcasts compact world snapshots every 0.12s (VibeCoderNPCs, shared Cash/Flags/Bait,
    ///   Spilled Water Coolers bitmask, Elevator Boss state & transform)
    /// - Guest smoothly applies snapshots (creating/updating/removing VibeCoderNPCs by NetId via ApplyNetworkSnapshot)
    /// - Includes RunLocalLoopbackVerification(out string report) for automated 2-peer UDP QA testing.
    /// </summary>
    public sealed class CoopWorldSync : MonoBehaviour
    {
        public static CoopWorldSync Instance { get; private set; }

        public const float SnapshotInterval = 0.12f;
        // Full roster, including seated coders and scripted spawns, not just active enemies.
        private const int MaxSnapshotCoders = 128;

        private LanCoopSession _session;
        private float _sendTimer;
        private long _lastReceivedSequence;
        private bool _receivedVitals;
        private long _servicedThrough;
        internal static bool MirrorsVitals => Instance && Instance._receivedVitals &&
            Instance._session && Instance._session.Role == CoopRole.Guest;
        internal long ObservedWorld => _lastReceivedSequence;

        // Both peers can press E against one world. Only a strictly newer
        // view of the rack may authorise another 30-point service.
        internal bool AcceptService(long observed)
        {
            long latest = _outgoingSnapshot.sequence;
            if (!_session || _session.Role != CoopRole.Host || observed <= _servicedThrough ||
                observed > latest || latest - observed > 20) return false;
            _servicedThrough = latest;
            return true;
        }

        internal void MarkService()
        {
            if (_session && _session.Role == CoopRole.Host) _servicedThrough = _outgoingSnapshot.sequence;
        }
        internal int AppliedSnapshots { get; private set; }
        private long _outgoingPingSequence;
        private SatirePointerAndRitual _pager;
        private Material _pingMaterial;
        private readonly Dictionary<int, PartnerPing> _partnerPings = new Dictionary<int, PartnerPing>();

        private sealed class PartnerPing
        {
            public LineRenderer Pin;
            public long Sequence;
            public Vector3 Target;
            public Color Tint;
            public float StartedAt;
            public float ExpiresAt;
        }

        private readonly List<InteractableStation> _waterCoolers = new List<InteractableStation>();
        private readonly Dictionary<int, VibeCoderNPC> _coderLookup = new Dictionary<int, VibeCoderNPC>();
        private readonly Dictionary<int, VibeCoderNPC> _rosterCandidates = new Dictionary<int, VibeCoderNPC>();
        // Keep the first unused positive ID and only the sparse reservations above it.
        // Replicas may inherit IDs far beyond the new host's local NPC counter.
        private readonly HashSet<int> _reservedIds = new HashSet<int>();
        private long _firstUnusedId = 1;
        private bool _hasSessionRoster;
        private readonly HashSet<int> _seenNetIds = new HashSet<int>();
        private readonly WorldSnapshotDto _outgoingSnapshot = new WorldSnapshotDto();

        private bool _coolersCached;
        private int _earlySpills;
        private bool _hasBossTarget;
        private Vector3 _bossTargetPos;
        private float _bossTargetYaw;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _session = GetComponent<LanCoopSession>();
        }

        private void OnEnable()
        {
            SetPager(SatirePointerAndRitual.Instance);
            if (_session == null) _session = GetComponent<LanCoopSession>() ?? LanCoopSession.Instance;
            if (_session != null)
            {
                _session.OnWorldSnapshotJson += HandleWorldSnapshotJson;
            }
        }

        private void OnDisable()
        {
            SetPager(null);
            ClearPartnerPings();
            if (_pingMaterial != null) Destroy(_pingMaterial);
            _pingMaterial = null;
            if (_session != null)
            {
                _session.OnWorldSnapshotJson -= HandleWorldSnapshotJson;
            }
        }

        internal void ResetSessionState(bool preserveRosterIds = false)
        {
            ClearPartnerPings();
            _lastReceivedSequence = 0;
            _receivedVitals = false;
            _servicedThrough = _outgoingSnapshot.sequence;
            AppliedSnapshots = 0;
            _sendTimer = 0f;
            _hasBossTarget = false;
            // A new owner adopts the old identities; a new room has no such history.
            _hasSessionRoster = false;
            if (!preserveRosterIds)
            {
                _coderLookup.Clear();
                _reservedIds.Clear();
                _firstUnusedId = 1;
            }
            _rosterCandidates.Clear();
            _seenNetIds.Clear();
            _outgoingSnapshot.coders.Clear();
            _coolersCached = false;
        }

        private void Update()
        {
            if (_session == null) _session = LanCoopSession.Instance;
            if (_session == null || !_session.IsCoopActive || GameSaveSystem.IsTravelPending) return;
            SetPager(SatirePointerAndRitual.Instance);
            UpdatePartnerPings();

            if (_session.Role == CoopRole.Host)
            {
                VibeCoderManager.AdoptOffice(GameStateManager.Instance);
                if (_session.ConnectedPlayerCount < 2 || GameSaveSystem.IsLoadPending) return;
                _sendTimer -= GameStateManager.UnscaledStep;
                if (_sendTimer <= 0f)
                {
                    _sendTimer = SnapshotInterval;
                    BroadcastWorldSnapshot();
                }
            }
            else if (_session.Role == CoopRole.Guest && _hasBossTarget)
            {
                var boss = ElevatorBossController.Instance;
                if (boss != null && boss.IsActive)
                {
                    float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
                    boss.transform.position = Vector3.Lerp(boss.transform.position, _bossTargetPos, blend);
                    boss.transform.rotation = Quaternion.Slerp(boss.transform.rotation, Quaternion.Euler(0f, _bossTargetYaw, 0f), blend);
                }
            }
        }

        private void SetPager(SatirePointerAndRitual pager)
        {
            if (_pager == pager) return;
            if (_pager != null) _pager.OnPagerPinged -= BroadcastPagerPing;
            _pager = pager;
            if (_pager != null) _pager.OnPagerPinged += BroadcastPagerPing;
        }

        private void BroadcastPagerPing(PingTargetCategory category, Vector3 position)
        {
            if (_session == null || !_session.IsCoopActive) return;
            _session.SendCustomPacket(new CoopPacketDto
            {
                kind = "ping", sequence = ++_outgoingPingSequence, intArg = (int)category,
                px = position.x, py = position.y, pz = position.z
            }, true);
        }

        internal void HandlePartnerPing(CoopPacketDto packet)
        {
            if (!isActiveAndEnabled || packet.sequence <= 0) return;
            if (!_partnerPings.TryGetValue(packet.playerId, out var ping))
            {
                if (_partnerPings.Count >= LanCoopSession.MaxPlayers - 1) return;
                ping = new PartnerPing { Pin = CreatePartnerPin() };
                _partnerPings.Add(packet.playerId, ping);
            }
            if (packet.sequence <= ping.Sequence) return;
            ping.Sequence = packet.sequence;
            ping.Target = new Vector3(packet.px, packet.py, packet.pz);
            ping.Tint = (PingTargetCategory)packet.intArg switch
            {
                PingTargetCategory.Boss => new Color(1f, 0.22f, 0.22f),
                PingTargetCategory.ServerOrP1 => new Color(1f, 0.35f, 0.12f),
                PingTargetCategory.WaterPuddle => new Color(0.22f, 0.85f, 1f),
                PingTargetCategory.VibeCoder => new Color(0.32f, 0.98f, 0.55f),
                PingTargetCategory.SlotMachine777 => new Color(1f, 0.84f, 0.15f),
                _ => new Color(1f, 0.78f, 0.26f)
            };
            float now = Time.unscaledTime;
            // Nearby corrections glide. A different target gets its own entrance at the hit point.
            if (now >= ping.ExpiresAt || (ping.Pin.transform.position - ping.Target).sqrMagnitude > 1f)
            {
                ping.Pin.enabled = false;
                ping.Pin.transform.position = ping.Target;
                ping.StartedAt = now;
            }
            ping.ExpiresAt = now + SatirePointerAndRitual.PingMarkerLifetime;
        }

        private LineRenderer CreatePartnerPin()
        {
            var go = new GameObject("PartnerPagerPin");
            go.transform.SetParent(transform, false);
            var pin = go.AddComponent<LineRenderer>();
            if (_pingMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null && shader.isSupported) _pingMaterial = new Material(shader);
            }
            pin.sharedMaterial = _pingMaterial != null ? _pingMaterial : Canvas.GetDefaultCanvasMaterial();
            pin.useWorldSpace = false;
            pin.loop = true;
            pin.numCornerVertices = 2;
            pin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pin.receiveShadows = false;
            pin.positionCount = 7;
            // Screen-facing outline; the tip stays just clear of the selected surface.
            pin.SetPositions(new[]
            {
                new Vector3(0f, 0.02f, -0.07f), new Vector3(-0.18f, 0.25f, -0.07f),
                new Vector3(-0.18f, 0.38f, -0.07f), new Vector3(-0.08f, 0.48f, -0.07f),
                new Vector3(0.08f, 0.48f, -0.07f), new Vector3(0.18f, 0.38f, -0.07f),
                new Vector3(0.18f, 0.25f, -0.07f)
            });
            pin.enabled = false;
            return pin;
        }

        private void UpdatePartnerPings()
        {
            if (_partnerPings.Count == 0) return;
            float now = Time.unscaledTime;
            float blend = 1f - Mathf.Exp(-17f * Time.unscaledDeltaTime);
            var player = PlayerFPSController.Instance;
            var camera = player != null ? player.PlayerCamera : null;
            if (camera == null || !camera.isActiveAndEnabled) camera = Camera.main;
            foreach (var ping in _partnerPings.Values)
            {
                float remaining = ping.ExpiresAt - now;
                var pin = ping.Pin;
                pin.enabled = remaining > 0f && camera != null;
                if (!pin.enabled) continue;

                var marker = pin.transform;
                marker.position = Vector3.Lerp(marker.position, ping.Target, blend);
                marker.rotation = camera.transform.rotation;
                float distance = Vector3.Distance(camera.transform.position, ping.Target);
                float entrance = Mathf.SmoothStep(0f, 1f, (now - ping.StartedAt) / 0.16f);
                float size = Mathf.Clamp(distance * 0.085f, 0.7f, 4f) * Mathf.Lerp(0.7f, 1f, entrance);
                marker.localScale = Vector3.one * size;
                pin.widthMultiplier = 0.04f * Mathf.Sqrt(size);
                var color = ping.Tint;
                color.a = entrance * Mathf.SmoothStep(0f, 1f, remaining / 0.42f);
                pin.startColor = pin.endColor = color;
            }
        }

        internal void RemovePartnerPing(int playerId)
        {
            if (!_partnerPings.TryGetValue(playerId, out var ping)) return;
            _partnerPings.Remove(playerId);
            ping.Pin.enabled = false;
            Destroy(ping.Pin.gameObject);
        }

        private void ClearPartnerPings()
        {
            foreach (var ping in _partnerPings.Values)
            {
                ping.Pin.enabled = false;
                Destroy(ping.Pin.gameObject);
            }
            _partnerPings.Clear();
        }

        private void CacheWaterCoolersIfNeeded()
        {
            if (_coolersCached && _waterCoolers.Count > 0) return;
            _waterCoolers.Clear();
            var stations = FindObjectsByType<InteractableStation>(FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null && stations[i].Kind == StationKind.WaterCooler)
                {
                    _waterCoolers.Add(stations[i]);
                }
            }

            // Deterministic spatial ordering so Host and Guest assign identical bitmask indices
            _waterCoolers.Sort((a, b) =>
            {
                int cmpX = Mathf.RoundToInt(a.transform.position.x * 10f).CompareTo(Mathf.RoundToInt(b.transform.position.x * 10f));
                if (cmpX != 0) return cmpX;
                return Mathf.RoundToInt(a.transform.position.z * 10f).CompareTo(Mathf.RoundToInt(b.transform.position.z * 10f));
            });
            _coolersCached = true;
        }

        public VibeCoderNPC FindCoderByNetId(int netId)
        {
            return _hasSessionRoster && netId > 0 && _coderLookup.TryGetValue(netId, out var npc) &&
                npc != null && npc.isActiveAndEnabled && npc.NetId == netId ? npc : null;
        }

        internal bool CanBroadcastCoderThrow(int netId)
        {
            var target = FindCoderByNetId(netId);
            if (target == null) return false;
            // Local input supplies an ID, not the object. A fresh spawn can collide between snapshots.
            foreach (var npc in FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
                if (npc != null && npc != target && npc.NetId == netId) return false;
            return true;
        }

        private bool IsReservedId(int id) => id < _firstUnusedId || _reservedIds.Contains(id);

        private void ReserveId(int id)
        {
            if (id < _firstUnusedId) return;
            _reservedIds.Add(id);
            while (_firstUnusedId <= int.MaxValue && _reservedIds.Remove((int)_firstUnusedId))
                _firstUnusedId++;
        }

        internal void PublishEnding()
        {
            if (_session && _session.Role == CoopRole.Host && _session.ConnectedPlayerCount > 1)
                BroadcastWorldSnapshot(reliable: true);
        }

        private void BroadcastWorldSnapshot(bool reliable = false)
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || GameSaveSystem.IsLoadPending) return;
            var boss = ElevatorBossController.Instance;
            CacheWaterCoolersIfNeeded();

            _outgoingSnapshot.sequence++;
            _outgoingSnapshot.sceneName = gameObject.scene.name;
            _outgoingSnapshot.arrivedFrom = _session.ArrivedFrom;
            var security = Floor4Director.Instance;
            var farm = Floor3Director.Instance;
            _outgoingSnapshot.farmTasks = gsm.CurrentFloor == 3 && farm ? farm.CaptureTeamTasks() : default;
            _outgoingSnapshot.securityTasks = gsm.CurrentFloor == 4 && security ? security.CaptureTeamTasks() : default;
            // The host can leave the receipt before the guest's doors open.
            // A signature alone is not the ending; crossing the exit is.
            _outgoingSnapshot.finalReport = gsm.CurrentFloor == 4 && security && security.Finished &&
                security.Boss && security.Boss.Defeated && security.Verdict is 1 or 2
                ? new SharedFinalReport
                {
                    verdict = security.Verdict, earned = gsm.TotalEarned, sold = gsm.TotalCodersSoldToHr,
                    priorDesks = gsm.PriorDeskPlacements, shiny = gsm.ShinyCodersCaught, seconds = gsm.ShiftTimer
                } : default;
            _outgoingSnapshot.factoryCopy = gsm.CurrentFloor >= 2 && FactoryShare.HasCopy(gsm);
            _outgoingSnapshot.cash = gsm.Cash;
            _outgoingSnapshot.seated = gsm.SeatedCodersCount;
            _outgoingSnapshot.vitals = new SharedVitals
            {
                present = true, techDebt = gsm.TechDebt, prodStability = gsm.ProdStability,
                maxHp = boss ? boss.MaxHp : 0f, maxShieldHp = boss ? boss.MaxShieldHp : 0f
            };
            _outgoingSnapshot.hasKeycard = gsm.HasElevatorKeycard;
            _outgoingSnapshot.elevatorRepaired = gsm.ElevatorRepaired;
            _outgoingSnapshot.wifiActive = gsm.FreeWifiBaitActive;
            _outgoingSnapshot.baitX = gsm.ActiveBaitPosition.x;
            _outgoingSnapshot.baitY = gsm.ActiveBaitPosition.y;
            _outgoingSnapshot.baitZ = gsm.ActiveBaitPosition.z;

            int coolerMask = 0;
            for (int i = 0; i < _waterCoolers.Count && i < 31; i++)
            {
                if (_waterCoolers[i] != null && _waterCoolers[i].IsEmpty)
                {
                    coolerMask |= (1 << i);
                }
            }
            _outgoingSnapshot.spilledCoolersMask = coolerMask;

            if (boss != null)
            {
                _outgoingSnapshot.bossState = (int)boss.State;
                _outgoingSnapshot.bossHp = boss.Hp;
                _outgoingSnapshot.bossShield = boss.ShieldHp;
                _outgoingSnapshot.bossPhase = boss.Phase;
                _outgoingSnapshot.bossX = boss.transform.position.x;
                _outgoingSnapshot.bossY = boss.transform.position.y;
                _outgoingSnapshot.bossZ = boss.transform.position.z;
                _outgoingSnapshot.bossYaw = boss.transform.eulerAngles.y;
            }
            else
            {
                _outgoingSnapshot.bossState = 0;
                _outgoingSnapshot.bossHp = 0f;
                _outgoingSnapshot.bossShield = 0f;
                _outgoingSnapshot.bossPhase = 1;
            }

            _outgoingSnapshot.coders.Clear();
            var coders = FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            // Guests remove absent coders. Never publish or partially reassign an oversized roster.
            if (coders.Length > MaxSnapshotCoders) return;
            _rosterCandidates.Clear();
            for (int i = 0; i < coders.Length; i++)
            {
                var npc = coders[i];
                if (npc == null) continue;
                if (npc.NetId <= 0 || IsReservedId(npc.NetId) &&
                    (!_coderLookup.TryGetValue(npc.NetId, out var owner) || owner != npc))
                {
                    if (_firstUnusedId > int.MaxValue) return;
                    npc.NetId = (int)_firstUnusedId;
                }
                ReserveId(npc.NetId);
                _rosterCandidates.Add(npc.NetId, npc);

                Vector3 p = npc.transform.position;
                _outgoingSnapshot.coders.Add(new CoderSnapshotDto
                {
                    netId = npc.NetId,
                    speciesIdx = npc.SpeciesIndex,
                    isShiny = npc.IsShiny,
                    distracted = npc.IsSlacking,
                    isGuru = npc.IsGuru,
                    isEnforcer = npc.IsEnforcer,
                    px = p.x,
                    py = p.y,
                    pz = p.z,
                    yaw = npc.transform.eulerAngles.y,
                    state = (int)npc.State,
                    hp = npc.Health
                });
            }

            _coderLookup.Clear();
            foreach (var entry in _rosterCandidates) _coderLookup.Add(entry.Key, entry.Value);
            _hasSessionRoster = true;
            string payload = JsonUtility.ToJson(_outgoingSnapshot);
            _session.SendCustomPacket(new CoopPacketDto
            {
                kind = "world",
                playerId = _session.LocalPlayerId,
                cash = _outgoingSnapshot.cash,
                seated = _outgoingSnapshot.seated,
                bossHp = _outgoingSnapshot.bossHp,
                bossShield = _outgoingSnapshot.bossShield,
                payload = payload
            }, reliable);
        }

        private void HandleWorldSnapshotJson(string json)
        {
            if (_session == null || _session.Role != CoopRole.Guest || string.IsNullOrEmpty(json) ||
                json.Length > LanCoopSession.MaxJsonPacketBytes) return;

            WorldSnapshotDto snap;
            try
            {
                snap = JsonUtility.FromJson<WorldSnapshotDto>(json);
            }
            catch (ArgumentException)
            {
                return;
            }
            if (snap == null || snap.sequence < 0) return;
            // Legacy hosts send no sequence; accept them until the first sequenced snapshot.
            if (_lastReceivedSequence > 0 && snap.sequence <= _lastReceivedSequence) return;
            if (!IsValidSnapshot(snap)) return;

            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            if (!string.IsNullOrEmpty(snap.sceneName) && snap.sceneName != gameObject.scene.name)
            {
                // A signed host departure can only bring an already participating guest
                // to the immediately following floor. Never load a remote path or save.
                int next = gsm.CurrentFloor + 1;
                if (AppliedSnapshots > 0 && snap.sequence > 0 && snap.arrivedFrom == gsm.CurrentFloor &&
                    snap.sceneName == GameSaveSystem.SceneForFloor(next))
                    _session.FollowHost(next);
                return;
            }
            // The ending is terminal for this scene. Later periodic packets must not replay it.
            var security = Floor4Director.Instance;
            if (security && (security.Finished || security.HasHostReport)) return;
            if (snap.finalReport.verdict != 0 && (!security || gsm.CurrentFloor != 4 ||
                !gsm.HasStartedShift || gsm.CurrentScreen == GameScreen.MainMenu || GameSaveSystem.IsLoadPending)) return;
            _lastReceivedSequence = snap.sequence;
            gsm.HasHostWorld = true;
            MeetingMinutes.ReceivedWorld(gsm);
            FactoryShare.ReceivedCopy(gsm, gsm.CurrentFloor >= 2 && snap.factoryCopy);
            gsm.Cash = snap.cash;
            gsm.SeatedCodersCount = snap.seated;
            if (snap.vitals.present)
            {
                _receivedVitals = true;
                gsm.TechDebt = snap.vitals.techDebt;
                gsm.ProdStability = snap.vitals.prodStability;
            }
            gsm.HasElevatorKeycard = snap.hasKeycard;
            gsm.ElevatorRepaired = snap.elevatorRepaired;
            var bait = new Vector3(snap.baitX, snap.baitY, snap.baitZ);
            if (gsm.CurrentFloor == 1) gsm.ReceiveOfficeWifi(snap.wifiActive, bait);
            else
            {
                gsm.FreeWifiBaitActive = snap.wifiActive;
                gsm.ActiveBaitPosition = bait;
            }

            // Start may still be preparing the room. Keep just the newest
            // mask (including zero) and restore it without replaying input.
            if (gsm.CurrentFloor == 1 && GameSaveSystem.IsLoadPending) _earlySpills = snap.spilledCoolersMask;
            else ApplyCoolerBitmask(snap.spilledCoolersMask);
            ApplyBossSnapshot(snap);
            if (gameObject.scene.name == GameSaveSystem.SceneForFloor(1))
                gsm.ReceiveLiftAct((ElevatorBossState)snap.bossState);
            ApplyCodersSnapshot(snap.coders, gsm);
            if (snap.farmTasks.present && Floor3Director.Instance) Floor3Director.Instance.ApplyTeamTasks(snap.farmTasks);
            if (snap.securityTasks.present && security) security.ApplyTeamTasks(
                snap.securityTasks, AppliedSnapshots == 0, snap.finalReport.verdict != 0);
            if (snap.finalReport.verdict != 0) security.ReceiveEnding(snap.finalReport, snap.cash);
            AppliedSnapshots++;
        }

        private bool IsValidSnapshot(WorldSnapshotDto snap)
        {
            if (snap.vitals.present && (snap.sequence <= 0 || !snap.vitals.ValidFor(snap))) return false;
            if (_receivedVitals && !snap.vitals.present) return false;
            if (snap.farmTasks.present && (snap.sceneName != GameSaveSystem.SceneForFloor(3) ||
                snap.sequence <= 0 || !snap.farmTasks.Valid)) return false;
            if (snap.securityTasks.present && (snap.sceneName != GameSaveSystem.SceneForFloor(4) ||
                snap.sequence <= 0 || !snap.securityTasks.Valid)) return false;
            if (snap.finalReport.verdict != 0 && (snap.sceneName != GameSaveSystem.SceneForFloor(4) ||
                snap.sequence <= 0 || !snap.finalReport.IsValid || snap.seated != 0 ||
                (snap.securityTasks.present && snap.securityTasks.verdict != snap.finalReport.verdict))) return false;
            if (snap.coders == null || snap.coders.Count > MaxSnapshotCoders || snap.cash < 0 || snap.seated < 0 ||
                snap.spilledCoolersMask < 0 || snap.bossPhase < 1 || snap.bossPhase > 3 ||
                snap.bossState < (int)ElevatorBossState.Inactive || snap.bossState > (int)ElevatorBossState.EscapedPursuit ||
                !IsValidHealth(snap.bossHp) || !IsValidHealth(snap.bossShield) ||
                !IsValidPosition(snap.baitX, snap.baitY, snap.baitZ) ||
                !IsValidPosition(snap.bossX, snap.bossY, snap.bossZ) || !LanCoopSession.IsValidYaw(snap.bossYaw))
                return false;

            _seenNetIds.Clear();
            foreach (var coder in snap.coders)
            {
                if (coder.netId <= 0 || !_seenNetIds.Add(coder.netId) ||
                    coder.speciesIdx < 0 || coder.speciesIdx >= GameStateManager.VibeCoderSpecies.Length ||
                    coder.state < (int)CoderAIState.Patrolling || coder.state > (int)CoderAIState.SeatedAtDesk ||
                    (coder.distracted && coder.state != (int)CoderAIState.SeatedAtDesk) ||
                    !IsValidHealth(coder.hp) || !IsValidPosition(coder.px, coder.py, coder.pz) ||
                    !LanCoopSession.IsValidYaw(coder.yaw))
                    return false;
            }
            return true;
        }

        private static bool IsValidPosition(float x, float y, float z) =>
            LanCoopSession.IsWorldCoordinate(x) && LanCoopSession.IsWorldCoordinate(y) && LanCoopSession.IsWorldCoordinate(z);

        private static bool IsValidHealth(float hp) => hp >= 0f && !float.IsInfinity(hp);

        internal void FinishEarlyOffice()
        {
            ApplyCoolerBitmask(_earlySpills, true);
            _earlySpills = 0;
        }

        private void ApplyCoolerBitmask(int mask, bool silent = false)
        {
            if (mask == 0) return;
            CacheWaterCoolersIfNeeded();
            for (int i = 0; i < _waterCoolers.Count && i < 31; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                var cooler = _waterCoolers[i];
                if (cooler != null && !cooler.IsEmpty)
                {
                    if (!silent && cooler.CanInteract())
                    {
                        cooler.Interact(gameObject);
                    }
                    else
                    {
                        cooler.RestoreTeamSpill();
                    }
                }
            }
        }

        private void ApplyBossSnapshot(WorldSnapshotDto snap)
        {
            var boss = ElevatorBossController.Instance;
            if (boss == null) return;

            bool changed = boss.State != (ElevatorBossState)snap.bossState;
            boss.State = (ElevatorBossState)snap.bossState;
            if (snap.vitals.present && snap.vitals.maxHp > 0f)
                boss.ReceiveCapacities(snap.vitals.maxHp, snap.vitals.maxShieldHp);
            boss.Hp = snap.bossHp;
            boss.ShieldHp = snap.bossShield;
            boss.Phase = snap.bossPhase;

            // EscapedPursuit still animates the doors. It must not bring the
            // actor back in front of the passenger on the next snapshot.
            if (boss.State is ElevatorBossState.Defeated or ElevatorBossState.EscapedPursuit)
            {
                _hasBossTarget = false;
                boss.EndSharedEncounter(changed);
                return;
            }
            if (boss.IsActive)
            {
                if (boss.BossVisualRoot != null && !boss.BossVisualRoot.activeSelf)
                {
                    boss.BossVisualRoot.SetActive(true);
                }
                _bossTargetPos = new Vector3(snap.bossX, snap.bossY, snap.bossZ);
                _bossTargetYaw = snap.bossYaw;
                if (!_hasBossTarget)
                {
                    boss.transform.position = _bossTargetPos;
                    boss.transform.rotation = Quaternion.Euler(0f, _bossTargetYaw, 0f);
                }
                _hasBossTarget = true;
            }
            else
            {
                _hasBossTarget = false;
            }
        }

        private void ApplyCodersSnapshot(List<CoderSnapshotDto> coders, GameStateManager gsm)
        {
            _rosterCandidates.Clear();
            var existing = FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                var npc = existing[i];
                if (npc != null && npc.NetId > 0)
                {
                    // A local spawn can share a replica's ID. Keep the known replica regardless of scan order.
                    if (!_rosterCandidates.ContainsKey(npc.NetId) ||
                        (_coderLookup.TryGetValue(npc.NetId, out var known) && known == npc))
                        _rosterCandidates[npc.NetId] = npc;
                }
            }

            for (int i = 0; i < coders.Count; i++)
            {
                var c = coders[i];

                _rosterCandidates.TryGetValue(c.netId, out var npc);
                if (npc != null)
                {
                    // A guest may already have rolled a different NPC with the same local ID.
                    bool matches = npc.SpeciesIndex == c.speciesIdx && npc.IsGuru == c.isGuru &&
                        npc.IsEnforcer == c.isEnforcer && (!npc.IsShiny || c.isShiny);
                    if (gsm.CarriedCoder == npc)
                    {
                        if (matches && _coderLookup.TryGetValue(c.netId, out var previous) && previous == npc)
                        {
                            if (gsm.CurrentFloor != 1 || c.state != (int)CoderAIState.SeatedAtDesk) continue;
                            // The very same employee has a signed desk now.
                            // The guest cannot keep a second copy on a shoulder.
                            gsm.CarriedCoder = null;
                        }
                        else
                        {
                            npc.NetId = 0;
                            npc = null;
                        }
                    }
                    else if (!matches)
                    {
                        npc.gameObject.SetActive(false);
                        Destroy(npc.gameObject);
                        npc = null;
                    }
                }

                var position = new Vector3(c.px, c.py, c.pz);
                if (npc == null)
                {
                    var go = new GameObject($"NetVibeCoder_{c.netId}");
                    npc = go.AddComponent<VibeCoderNPC>();
                    npc.Initialize(c.speciesIdx, position, c.isGuru, c.isEnforcer, c.isShiny);
                    npc.NetId = c.netId;
                    _rosterCandidates[c.netId] = npc;
                }

                npc.ApplyNetworkSnapshot(position, c.yaw,
                    (CoderAIState)c.state, c.hp, c.isShiny, c.distracted);
            }

            for (int i = 0; i < existing.Length; i++)
            {
                var npc = existing[i];
                if (npc == null || !npc.gameObject.activeSelf) continue;
                if (!_seenNetIds.Contains(npc.NetId) ||
                    !_rosterCandidates.TryGetValue(npc.NetId, out var survivor) || survivor != npc)
                {
                    if (gsm.CarriedCoder == npc)
                    {
                        if (gsm.CurrentFloor != 1 || !_coderLookup.TryGetValue(npc.NetId, out var previous) || previous != npc)
                        {
                            npc.NetId = 0;
                            continue;
                        }
                        // A known replica is gone from the complete roster.
                        // It cannot remain available for another HR payment.
                        gsm.CarriedCoder = null;
                    }
                    npc.gameObject.SetActive(false);
                    Destroy(npc.gameObject);
                }
            }
            _coderLookup.Clear();
            gsm.SlackingCount = 0;
            bool office = gsm.CurrentFloor == 1 && gsm.ReceivedLiftWorld;
            if (office) InteractableStation.ClearTeamSeats();
            foreach (var coder in coders)
            {
                if (coder.distracted) gsm.SlackingCount++;
                ReserveId(coder.netId);
                var actor = _rosterCandidates[coder.netId];
                _coderLookup.Add(coder.netId, actor);
                if (!office) continue;
                actor.DeskKey = null;
                if (coder.state == (int)CoderAIState.SeatedAtDesk)
                    InteractableStation.BindTeamSeat(actor, new Vector3(coder.px, coder.py, coder.pz));
            }
            if (office)
            {
                gsm.ReceiveOfficeRates(coders);
                if (VibeCoderManager.Instance) VibeCoderManager.Instance.MarkTeamRoster();
            }
            _hasSessionRoster = true;
        }

        /// <summary>
        /// Automated QA loopback test verifying all 3 co-op peers (Host + Guest1 + Guest2) over 127.0.0.1 UDP:
        /// tests 3-player pose/hello, WorldSnapshotDto broadcast to both guests, emote, friendly-fire, revive, and coder throw packets.
        /// </summary>
        public static bool RunLocalLoopbackVerification(out string report)
        {
            UdpClient hostSock = null;
            UdpClient guest1Sock = null;
            UdpClient guest2Sock = null;
            var sb = new StringBuilder();
            try
            {
                hostSock = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                guest1Sock = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                guest2Sock = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                hostSock.Client.ReceiveTimeout = 600;
                guest1Sock.Client.ReceiveTimeout = 600;
                guest2Sock.Client.ReceiveTimeout = 600;

                var hostEp = (IPEndPoint)hostSock.Client.LocalEndPoint;
                var guest1Ep = (IPEndPoint)guest1Sock.Client.LocalEndPoint;
                var guest2Ep = (IPEndPoint)guest2Sock.Client.LocalEndPoint;

                // 1. Both Guest1 (Slot #2) & Guest2 (Slot #3) -> Host hello + pose
                var hello1 = new CoopPacketDto { kind = "hello", playerId = 2002, displayName = "QA_Guest1", px = 3.5f, py = 0.05f, pz = 8.25f, yaw = 135f, weapon = (int)WeaponType.Belt };
                var hello2 = new CoopPacketDto { kind = "hello", playerId = 3003, displayName = "QA_Guest2", px = -2.4f, py = 0.05f, pz = 9.10f, yaw = 210f, weapon = (int)WeaponType.SolderingIron };
                byte[] h1b = Encoding.UTF8.GetBytes(JsonUtility.ToJson(hello1));
                byte[] h2b = Encoding.UTF8.GetBytes(JsonUtility.ToJson(hello2));
                guest1Sock.Send(h1b, h1b.Length, hostEp);
                guest2Sock.Send(h2b, h2b.Length, hostEp);

                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                var rx1 = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(hostSock.Receive(ref from)));
                var rx2 = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(hostSock.Receive(ref from)));
                bool gotBoth = (rx1.playerId == 2002 && rx2.playerId == 3003) || (rx1.playerId == 3003 && rx2.playerId == 2002);
                if (!gotBoth || rx1.kind != "hello" || rx2.kind != "hello")
                {
                    report = "FAIL: 3-peer hello packet mismatch";
                    return false;
                }
                sb.AppendLine("PASS: 3-peer (Host+Guest1+Guest2) hello/pose loopback verified.");

                // 2. Host -> Guest1 & Guest2 full WorldSnapshotDto
                var worldSnap = new WorldSnapshotDto
                {
                    cash = 1337,
                    seated = 2,
                    hasKeycard = true,
                    elevatorRepaired = false,
                    wifiActive = true,
                    baitX = 4.65f,
                    baitY = 0f,
                    baitZ = 12.15f,
                    spilledCoolersMask = 0b0101,
                    bossState = (int)ElevatorBossState.Combat,
                    bossHp = 840f,
                    bossShield = 95f,
                    bossPhase = 2,
                    bossX = 0f,
                    bossY = 0f,
                    bossZ = -15.5f,
                    bossYaw = 180f,
                    coders = new List<CoderSnapshotDto>
                    {
                        new CoderSnapshotDto
                        {
                            netId = 101,
                            speciesIdx = 6,
                            isShiny = true,
                            px = -6.2f,
                            py = 0.01f,
                            pz = 4.4f,
                            yaw = 45f,
                            state = (int)CoderAIState.Subdued,
                            hp = 12f
                        }
                    }
                };
                var worldPkt = new CoopPacketDto
                {
                    kind = "world",
                    playerId = 1001,
                    cash = worldSnap.cash,
                    payload = JsonUtility.ToJson(worldSnap)
                };
                byte[] worldBytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(worldPkt));
                hostSock.Send(worldBytes, worldBytes.Length, guest1Ep);
                hostSock.Send(worldBytes, worldBytes.Length, guest2Ep);

                foreach (var gs in new[] { guest1Sock, guest2Sock })
                {
                    var rxWorldPkt = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(gs.Receive(ref from)));
                    var rxWorld = JsonUtility.FromJson<WorldSnapshotDto>(rxWorldPkt.payload);
                    if (rxWorld == null || rxWorld.cash != 1337 || !rxWorld.hasKeycard || rxWorld.spilledCoolersMask != 5 ||
                        rxWorld.bossPhase != 2 || rxWorld.coders == null || rxWorld.coders.Count != 1 ||
                        rxWorld.coders[0].netId != 101 || !rxWorld.coders[0].isShiny)
                    {
                        report = "FAIL: 3-peer world snapshot round-trip mismatch";
                        return false;
                    }
                }
                sb.AppendLine("PASS: Host->Guest1+Guest2 WorldSnapshotDto (3/3 slots) verified.");

                // 3. Viral packets: emote, friendly-fire, revive, throw to both guests
                var viralPackets = new[]
                {
                    new CoopPacketDto { kind = "emote", playerId = 1001, intArg = (int)CoopEmoteKind.Dance90s },
                    new CoopPacketDto { kind = "ff", playerId = 1001, targetPlayerId = 2002, intArg = (int)WeaponType.Belt, vx = 8.5f, vy = 3.2f, vz = 0f },
                    new CoopPacketDto { kind = "revive", playerId = 1001, targetPlayerId = 2002, boolArg = true },
                    new CoopPacketDto { kind = "throw", playerId = 2002, intArg = 101, px = 1f, py = 1.5f, pz = 2f, vx = 0f, vy = 4.2f, vz = 10.5f }
                };
                for (int i = 0; i < viralPackets.Length; i++)
                {
                    byte[] raw = Encoding.UTF8.GetBytes(JsonUtility.ToJson(viralPackets[i]));
                    hostSock.Send(raw, raw.Length, guest1Ep);
                    hostSock.Send(raw, raw.Length, guest2Ep);
                    foreach (var gs in new[] { guest1Sock, guest2Sock })
                    {
                        var rx = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(gs.Receive(ref from)));
                        if (rx.kind != viralPackets[i].kind || rx.intArg != viralPackets[i].intArg)
                        {
                            report = $"FAIL: viral packet '{viralPackets[i].kind}' mismatch";
                            return false;
                        }
                    }
                }
                sb.AppendLine("PASS: 3-peer viral packets (emote/ff/revive/throw) verified.");
                report = sb.ToString().Trim();
                return true;
            }
            catch (Exception ex)
            {
                report = $"FAIL: Loopback exception: {ex.Message}";
                return false;
            }
            finally
            {
                try { hostSock?.Close(); } catch { }
                try { guest1Sock?.Close(); } catch { }
                try { guest2Sock?.Close(); } catch { }
            }
        }
    }
}
