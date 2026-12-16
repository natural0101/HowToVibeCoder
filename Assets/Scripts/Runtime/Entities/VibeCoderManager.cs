using System;
using System.Collections.Generic;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.Soul;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Maintains Floor 1 Vibe Coder population across all 12 species.
    /// Host-authoritative in LAN/Steam Co-op (skips local spawning on Guest).
    /// </summary>
    // Sample the finished desk/bait pose after the individual NPC has animated its head.
    [DefaultExecutionOrder(100)]
    public sealed class VibeCoderManager : MonoBehaviour
    {
        public static VibeCoderManager Instance { get; private set; }
        public int MaxActiveCoders = 6;
        public IReadOnlyList<VibeCoderNPC> ActiveCoders => _active;
        private readonly List<VibeCoderNPC> _active = new List<VibeCoderNPC>();
        private float _spawnTimer = 2f;
        private bool _distanceHintShown;
        private int _nextSpeciesCursor;
        private bool _baitWaveStarted;
        private bool _pendingRoster;
        private float _lastBaitRemaining;
        private Vector3 _lastBaitPosition;
        private readonly DeskGlance _speaker = new DeskGlance();
        private readonly DeskGlance _listener = new DeskGlance();
        private float _conversationTimer = 2.5f;
        private float _exchangeAge = -1f;
        private int _conversationCursor;

        private const float ConversationRange = 7f;
        private const float GlanceDuration = 1.65f;
        private const float ReplyDelay = .48f;

        private const float SafeBaitDistance = 7.5f;
        public static float RetreatRemaining(Vector3 player, Vector3 bait)
        {
            Vector3 offset = player - bait;
            offset.y = 0f;
            // The western doorway frames the first approach. Backing all the way
            // to coffee puts a wall behind the player and hides the recruit.
            var game = GameStateManager.Instance;
            bool tutorial = game && game.TeachingFirstCatch && bait == game.ActiveBaitPosition &&
                (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive);
            return Mathf.Max(0f, (tutorial ? 3.65f : SafeBaitDistance) - offset.magnitude);
        }

        private const float ArrivalInterval = 6.5f;
        private const float StrictShinyChance = 0.10f;

        [Serializable]
        public sealed class SavedCoder
        {
            public int SpeciesIndex;
            public int OfficeRig;
            public InternDroneCompanion.SavedDelivery Delivery;
            public CoderAIState State;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Health, Ego;
            public string DeskKey;
            public float WorkSecondsLeft, BreakSecondsLeft;
            public float BaitDelay;
            public bool Distracted;
            public bool Shiny, Guru, Enforcer, BossRogue;
        }

        public static SavedCoder[] CapturePopulation()
        {
            var npcs = UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            var saved = new SavedCoder[npcs.Length];
            for (int i = 0; i < npcs.Length; i++)
            {
                var npc = npcs[i];
                // A rollback without a new packet must not attach the former
                // host's cargo to the first free pair of hands.
                bool remote = npc.RemoteCarry(out var ground);
                saved[i] = new SavedCoder { SpeciesIndex = npc.SpeciesIndex, State = remote ? CoderAIState.Subdued : npc.State,
                    OfficeRig = npc.LocalHirePose ? npc.OfficeRig : 0,
                    Position = remote ? ground : npc.SavePosition, Rotation = npc.transform.rotation,
                    Delivery = InternDroneCompanion.Instance ? InternDroneCompanion.Instance.CaptureDelivery(npc) : default,
                    Health = npc.Health, Ego = npc.Ego, Shiny = npc.IsShiny,
                    BaitDelay = npc.SavedBaitDelay,
                    DeskKey = npc.DeskKey, Distracted = npc.IsSlacking,
                    WorkSecondsLeft = npc.WorkSecondsLeft, BreakSecondsLeft = npc.BreakSecondsLeft,
                    Guru = npc.IsGuru, Enforcer = npc.IsEnforcer, BossRogue = npc.name == "RogueCoder" };
            }
            return saved;
        }

        [Serializable]
        internal struct ArrivalState
        {
            public bool Recorded, WaveStarted, DistanceHintShown;
            public int NextSpecies;
            public float Remaining;
        }

        // Sold coders are no longer in the scene. The remaining actors cannot
        // tell us which door/species comes next or how far along the wave is.
        internal ArrivalState CaptureArrivals()
        {
            var game = GameStateManager.Instance;
            bool sameBait = game && game.FreeWifiBaitActive && !IsNewBait(game);
            return new ArrivalState {
                Recorded = true, NextSpecies = _nextSpeciesCursor, Remaining = Mathf.Max(0, _spawnTimer),
                WaveStarted = sameBait && _baitWaveStarted, DistanceHintShown = sameBait && _distanceHintShown
            };
        }

        private bool IsNewBait(GameStateManager game) =>
            game.FreeWifiBaitTimer > _lastBaitRemaining || game.ActiveBaitPosition != _lastBaitPosition;

        internal void RestorePopulation(SavedCoder[] saved, ArrivalState arrivals)
        {
            foreach (var npc in UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
            {
                npc.gameObject.SetActive(false);
                Destroy(npc.gameObject);
            }
            _pendingRoster = false;
            _active.Clear();
            var gsm = GameStateManager.Instance;
            gsm.CarriedCoder = null;
            gsm.SlackingCount = 0;
            // Older saves only stored the population. Preserve the old fallback
            // without granting an extra instant arrival on every Continue.
            _nextSpeciesCursor = arrivals.Recorded ? Mathf.Clamp(arrivals.NextSpecies, 0, int.MaxValue / 2) : saved?.Length ?? 0;
            _baitWaveStarted = gsm.FreeWifiBaitActive && (!arrivals.Recorded || arrivals.WaveStarted);
            _lastBaitRemaining = gsm.FreeWifiBaitTimer;
            _lastBaitPosition = gsm.ActiveBaitPosition;
            _spawnTimer = arrivals.Recorded && float.IsFinite(arrivals.Remaining)
                ? Mathf.Clamp(arrivals.Remaining, 0, ArrivalInterval)
                : ArrivalInterval / EconomyProgressionConfig.GetSpawnScale();
            _distanceHintShown = gsm.FreeWifiBaitActive && arrivals.DistanceHintShown;
            if (saved == null) return;
            foreach (var data in saved)
            {
                if (data == null) continue;
                var npc = new GameObject(data.BossRogue ? "RogueCoder" : "VibeCoder_Restored").AddComponent<VibeCoderNPC>();
                var location = data.State == CoderAIState.Carried || data.State == CoderAIState.SeatedAtDesk
                    ? data.Position : SupportedPosition(data.Position);
                npc.Initialize(data.SpeciesIndex, location, data.Guru, data.Enforcer, data.Shiny,
                    gsm.CurrentFloor == 1 && (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive)
                        ? data.OfficeRig : 0);
                npc.transform.SetPositionAndRotation(location, data.Rotation);
                FloorThreatDirector.InitializeThreatHealth(npc);
                npc.Health = Mathf.Clamp(data.Health, 1f, npc.MaxHealth);
                npc.Ego = Mathf.Clamp(data.Ego, 0f, 100f);
                if (data.State == CoderAIState.SeatedAtDesk)
                {
                    var desk = InteractableStation.ResolveDesk(data.DeskKey, data.Position);
                    float remaining = data.Distracted ? data.BreakSecondsLeft : data.WorkSecondsLeft;
                    if (desk) desk.SeatCoder(npc, remaining, data.Distracted);
                    else npc.SeatAtWorkstation(data.Position, data.Rotation, remaining, data.Distracted);
                }
                // Drone cargo must never take the player's hands, even if it is
                // restored first or the current co-op session has no solo helper.
                else if (data.State == CoderAIState.Carried && data.Delivery.IsHauling)
                {
                    if (!InternDroneCompanion.Instance || !InternDroneCompanion.Instance.TryRestoreDelivery(npc, data.Delivery))
                        npc.DropFromCarry(new Vector3(data.Position.x, .01f, data.Position.z));
                }
                else if (data.State == CoderAIState.Carried && gsm.CarriedCoder == null)
                {
                    npc.State = CoderAIState.Carried;
                    gsm.CarriedCoder = npc;
                    if (npc.VisualRoot && !npc.LocalHirePose) npc.VisualRoot.localScale = Vector3.one * .62f;
                    foreach (var collider in npc.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                }
                else if (data.State == CoderAIState.Subdued || data.State == CoderAIState.Carried)
                {
                    // A mid-throw save has no flight velocity; land upright and catchable on reload.
                    // The same applies to extra carried actors when only one can return to the player's hands.
                    npc.DropFromCarry(new Vector3(data.Position.x, .01f, data.Position.z));
                    if (data.State == CoderAIState.Subdued && data.Delivery.State == InternDroneState.MovingToCoder &&
                        InternDroneCompanion.Instance)
                        InternDroneCompanion.Instance.TryRestoreDelivery(npc, data.Delivery);
                }
                else
                {
                    npc.State = data.State;
                    npc.SavedBaitDelay = data.BaitDelay;
                }
                if (!data.Guru && !data.Enforcer && !data.BossRogue && npc.State != CoderAIState.SeatedAtDesk) _active.Add(npc);
                if (data.BossRogue && ElevatorBossController.Instance) ElevatorBossController.Instance.RegisterRestoredRogue(npc);
                FloorThreatDirector.Instance?.RegisterRestoredActor(npc);
            }
        }

        private static readonly Vector3[] SpawnDoors =
        {
            new Vector3(4.10f, 0f, 15.2f),
            new Vector3(7.45f, 0f, 15.2f),
            new Vector3(-14.5f, 0f, 4.0f),
            new Vector3(14.5f, 0f, 4.0f)
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private static bool IsOfficeActive(GameStateManager gsm)
        {
            return gsm && gsm.CurrentFloor == 1 && !LevelDesignStageConfig.HideAllCharacters &&
                !CampaignLiftTransition.IsActive && !GameSaveSystem.IsLoadPending && !DeveloperConsoleController.IsFloorChangePending;
        }

        internal void MarkTeamRoster() => _pendingRoster = true;

        // A host handoff can reset the session counters even when there are
        // no other players left. The scene keeps the roster, including empty.
        internal static void AdoptOffice(GameStateManager game)
        {
            var owner = Instance;
            if (!owner || !owner._pendingRoster || !game || game.CurrentFloor != 1 ||
                GameSaveSystem.IsLoadPending || !LanCoopSession.Instance || LanCoopSession.Instance.Role != CoopRole.Host) return;
            owner._pendingRoster = false;
            owner._active.Clear();
            foreach (var actor in FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
            {
                if (!actor || !actor.isActiveAndEnabled) continue;
                actor.AdoptTeamState(game);
                if (actor.IsGuru || actor.IsEnforcer)
                    FloorThreatDirector.Instance?.RegisterRestoredActor(actor);
                else if (actor.State != CoderAIState.SeatedAtDesk && actor.name != "RogueCoder")
                    owner._active.Add(actor);
            }
            // No timer, spawn cursor or arrival history is transmitted.
            // Treat a live signal like Continue, never a free first arrival.
            // If the host renewed the very same signal after our estimate
            // expired, keep at most one arrival interval on takeover.
            if (game.FreeWifiBaitActive && game.FreeWifiBaitTimer <= 0f)
                game.FreeWifiBaitTimer = ArrivalInterval;
            owner._lastBaitRemaining = game.FreeWifiBaitTimer;
            owner._lastBaitPosition = game.ActiveBaitPosition;
            owner._baitWaveStarted = game.FreeWifiBaitActive;
            owner._distanceHintShown = false;
            owner._spawnTimer = ArrivalInterval / EconomyProgressionConfig.GetSpawnScale();
            owner._nextSpeciesCursor = Mathf.Max(owner._nextSpeciesCursor, owner._active.Count);
        }

        internal static bool CanPopulateFloor(GameStateManager gsm)
        {
            if (!IsOfficeActive(gsm) || GameSaveSystem.HostOwnsCheckpoint) return false;
            AdoptOffice(gsm);
            return true;
        }

        private static bool CanGlance(VibeCoderNPC npc, GameStateManager gsm)
        {
            if (!npc || !npc.isActiveAndEnabled || !npc.VisualRoot || npc.IsThrown || npc.IsGuru || npc.IsEnforcer) return false;
            if (npc.State == CoderAIState.SeatedAtDesk) return true;
            if (npc.State != CoderAIState.LuredAtBait || !gsm.FreeWifiBaitActive) return false;
            Vector3 offset = npc.transform.position - gsm.ActiveBaitPosition;
            return offset.x * offset.x + offset.z * offset.z <= 1.75f * 1.75f;
        }

        private void LateUpdate()
        {
            var gsm = GameStateManager.Instance;
            if (!IsOfficeActive(gsm) || gsm.CurrentScreen != GameScreen.Playing)
            {
                EndExchange();
                return;
            }
            if (_exchangeAge >= 0f)
            {
                _exchangeAge += Time.deltaTime;
                if (_exchangeAge >= GlanceDuration + ReplyDelay || !CanGlance(_speaker.Coder, gsm) ||
                    !CanGlance(_listener.Coder, gsm) || !_speaker.Head || !_listener.Head)
                    EndExchange();
                else
                {
                    _speaker.Pose(_exchangeAge, false);
                    _listener.Pose(_exchangeAge - ReplyDelay, true);
                }
                return;
            }
            _conversationTimer -= Time.deltaTime;
            if (_conversationTimer > 0f) return;
            _conversationTimer = 3f;
            var player = PlayerFPSController.Instance;
            if (!player) return;

            // Seated and guest replicas are deliberately absent from the host spawn-quota list.
            var coders = FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            for (int i = 0; i < coders.Length; i++)
            {
                int index = (_conversationCursor + i) % coders.Length;
                var first = coders[index];
                if (!CanGlance(first, gsm) || (first.transform.position - player.transform.position).sqrMagnitude > 18f * 18f) continue;
                for (int j = 1; j < coders.Length; j++)
                {
                    var second = coders[(index + j) % coders.Length];
                    if (!CanGlance(second, gsm) || first.State != second.State) continue;
                    Vector3 between = second.transform.position - first.transform.position;
                    if (between.sqrMagnitude < .04f || between.sqrMagnitude > ConversationRange * ConversationRange) continue;
                    Vector3 eye = Vector3.up * (first.State == CoderAIState.SeatedAtDesk ? 1.2f : 1.55f);
                    if (Physics.Linecast(first.transform.position + eye, second.transform.position + eye, out var hit,
                        ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(second.transform)) continue;
                    if (!_speaker.Begin(first, between) || !_listener.Begin(second, -between))
                    {
                        EndExchange();
                        continue;
                    }
                    _conversationCursor = index + 1;
                    _exchangeAge = 0f;
                    _conversationTimer = 5f;
                    return;
                }
            }
        }

        private void OnDisable() => EndExchange();

        private void EndExchange()
        {
            _speaker.Clear();
            _listener.Clear();
            _exchangeAge = -1f;
        }

        private sealed class DeskGlance
        {
            public VibeCoderNPC Coder { get; private set; }
            public Transform Head { get; private set; }
            private Quaternion _startFacing, _before, _applied;
            private float _turn;
            private bool _posed;

            public bool Begin(VibeCoderNPC coder, Vector3 toward)
            {
                foreach (var bone in coder.VisualRoot.GetComponentsInChildren<Transform>())
                {
                    if (!string.Equals(bone.name, "Head", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(bone.name, "Head_Mesh", StringComparison.OrdinalIgnoreCase)) continue;
                    Head = bone;
                    Coder = coder;
                    Vector3 local = coder.transform.InverseTransformDirection(toward);
                    _turn = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -44f, 44f);
                    _startFacing = Quaternion.Inverse(coder.transform.rotation) * bone.rotation;
                    return true;
                }
                return false;
            }

            public void Pose(float age, bool replying)
            {
                ReleasePose();
                if (age <= 0f || age >= GlanceDuration) return;
                float weight = Mathf.SmoothStep(0f, 1f, age / .30f) *
                    Mathf.SmoothStep(0f, 1f, (GlanceDuration - age) / .44f);
                float beat = Mathf.Clamp01((age - .35f) / .75f);
                float nod = replying ? Mathf.Sin(beat * Mathf.PI) * 13f : -4f;
                Quaternion target = Coder.transform.rotation * Quaternion.Euler(nod, _turn, _turn * .07f) * _startFacing;
                _before = Head.localRotation;
                Head.rotation = Quaternion.Slerp(Head.rotation, target, weight);
                _applied = Head.localRotation;
                _posed = true;
            }

            private void ReleasePose()
            {
                // Never undo a new pose authored by an animation, pickup or state transition.
                if (_posed && Head && Head.localRotation == _applied) Head.localRotation = _before;
                _posed = false;
            }

            public void Clear()
            {
                ReleasePose();
                Coder = null;
                Head = null;
            }
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (!CanPopulateFloor(gsm) || gsm.CurrentScreen != GameScreen.Playing) return;

            _active.RemoveAll(c => c == null || c.State == CoderAIState.SeatedAtDesk);

            // Core hunting rule: NO spontaneous timer-based spawning without an active Free Wi-Fi bait!
            if (!gsm.FreeWifiBaitActive || gsm.FreeWifiBaitTimer <= 0f)
            {
                _baitWaveStarted = false;
                _lastBaitRemaining = 0f;
                _distanceHintShown = false;
                return;
            }

            // Both the desk and portable lure renew the countdown without going inactive.
            if (IsNewBait(gsm))
            {
                _baitWaveStarted = false;
                _distanceHintShown = false;
            }
            _lastBaitRemaining = gsm.FreeWifiBaitTimer;
            _lastBaitPosition = gsm.ActiveBaitPosition;

            // Both the objective and arrivals use the same retreat threshold.
            var player = PlayerFPSController.Instance;
            if (!player) return;
            if (RetreatRemaining(player.transform.position, gsm.ActiveBaitPosition) > 0f)
            {
                // The live card owns the distance hint. A timed banner survives the
                // first arrival and tells players to retreat while trying to catch it.
                if (_active.Count == 0 && !gsm.CarriedCoder) _distanceHintShown = true;
                return;
            }

            int players = EconomyProgressionConfig.GetPlayerCount();
            MaxActiveCoders = EconomyProgressionConfig.GetMaxActiveCoders(players);
            float spawnInterval = ArrivalInterval / EconomyProgressionConfig.GetSpawnScale(players);

            // An empty floor gets one immediate arrival per bait, not one after every capture.
            if (!_baitWaveStarted && _active.Count == 0) _spawnTimer = 0f;
            _baitWaveStarted = true;
            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f && _active.Count < MaxActiveCoders)
            {
                _spawnTimer = SpawnNextCoder() ? spawnInterval : .5f;
            }
        }

        // The F1 slab is split around the two flights. Office AI walks on a
        // horizontal plane and cannot use the player's descending ramp.
        public static bool OverStairwell(Vector3 p) =>
            p.x > -6.8f && p.x < -3.2f && p.z > .6f && p.z < 4.8f;

        internal static Vector3 SupportedPosition(Vector3 p)
        {
            if (!OverStairwell(p) || GameStateManager.Instance?.CurrentFloor != 1) return p;
            // A dropped passenger (or an old save) belongs at the top exit,
            // not over the lower flight or on the other side of a guard rail.
            Vector3 exit = new Vector3(-2.65f, .01f, 1.47f);
            return TryFindSpawnPosition(exit, out var clear) ? clear : exit;
        }

        internal static bool TryFindSpawnPosition(Vector3 origin, out Vector3 position)
        {
            // Same footprint as VibeCoderNPC.Initialize. Return failure rather than forcing an occupied spawn.
            origin.y = .02f;
            for (int ring = 0; ring <= 3; ring++)
            {
                int samples = ring == 0 ? 1 : 8;
                for (int step = 0; step < samples; step++)
                {
                    Vector3 direction = Quaternion.Euler(0f, step * 45f, 0f) * Vector3.forward;
                    position = origin + direction * (ring * .52f);
                    if (OverStairwell(position) && GameStateManager.Instance?.CurrentFloor == 1) continue;
                    if (!Physics.CheckCapsule(position + Vector3.up * .48f, position + Vector3.up * 1.4f,
                        .42f, ~0, QueryTriggerInteraction.Ignore) &&
                        Physics.Raycast(position + Vector3.up * .08f, Vector3.down, .16f, ~0, QueryTriggerInteraction.Ignore))
                        return true;
                }
            }
            position = default;
            return false;
        }

        // The central gap, not the west office wall, leads to the upper landing.
        internal static bool BehindCoffeeWall(Vector3 bait) =>
            bait.x > -6.8f && bait.x < 1.75f && bait.z > .6f && bait.z < 5.2f;

        public VibeCoderNPC SpawnNextCoder()
        {
            var gsm = GameStateManager.Instance;
            if (!CanPopulateFloor(gsm)) return null;
            // Lobby exits first, then the west and east wings as their gates open.
            int doorCount = SpawnDoors.Length;
            if (!gsm.WestUnlocked) doorCount = 2;
            else if (!gsm.EastUnlocked) doorCount = 3;
            Vector3 pos = default;
            int door = 0;
            int firstDoor = _nextSpeciesCursor % doorCount;
            if (gsm.TeachingFirstCatch && _active.Count == 0 && doorCount >= 3)
            {
                // The dock is by the west exit. For G, prefer the nearest open
                // exit instead of making the player wait behind a partition.
                firstDoor = 2;
                if (!gsm.TeachingDeskCatch)
                {
                    float best = float.MaxValue;
                    var player = PlayerFPSController.Instance;
                    for (int i = 0; i < doorCount; i++)
                    {
                        if (player && (SpawnDoors[i] - player.transform.position).sqrMagnitude < 9f) continue;
                        var bait = gsm.ActiveBaitPosition;
                        float dist = Vector3.Distance(SpawnDoors[i], bait);
                        if (i == 2 && BehindCoffeeWall(bait))
                        {
                            var gap = new Vector3(0f, 0f, 6f);
                            dist = Vector3.Distance(SpawnDoors[i], gap) + Vector3.Distance(gap, bait);
                        }
                        if (dist >= best) continue;
                        best = dist;
                        firstDoor = i;
                    }
                }
            }
            for (; door < doorCount; door++)
                if (TryFindSpawnPosition(SpawnDoors[(firstDoor + door) % doorCount], out pos)) break;
            if (door == doorCount) return null;
            int species = _nextSpeciesCursor % GameStateManager.VibeCoderSpecies.Length;
            float rareLuckBonus = HubDecorProgression.Instance?.RareCoderLuckBonus ?? 0f;
            if (rareLuckBonus > 0f &&
                GameStateManager.VibeCoderSpecies[species].Rarity == VibeCoderRarity.Common &&
                UnityEngine.Random.value < rareLuckBonus)
            {
                // Hub decor rare luck rolls a Rare/Epic/Legendary species instead of Common.
                var rareCandidates = new List<int>();
                for (int i = 0; i < GameStateManager.VibeCoderSpecies.Length; i++)
                {
                    if (GameStateManager.VibeCoderSpecies[i].Rarity != VibeCoderRarity.Common &&
                        GameStateManager.VibeCoderSpecies[i].Rarity != VibeCoderRarity.Uncommon)
                    {
                        rareCandidates.Add(i);
                    }
                }
                if (rareCandidates.Count > 0)
                {
                    species = rareCandidates[UnityEngine.Random.Range(0, rareCandidates.Count)];
                }
            }

            // Strictly 10% (1 in 10) Shiny chance for all coders — unlocks 777 HR-Roulette at Veronika's booth.
            bool isShiny = UnityEngine.Random.value < StrictShinyChance;
            var go = new GameObject($"VibeCoder_{species}");
            var npc = go.AddComponent<VibeCoderNPC>();
            npc.Initialize(species, pos, false, false, isShiny);
            _nextSpeciesCursor++;
            _active.Add(npc);
            return npc;
        }
    }
}
