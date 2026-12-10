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
    public sealed class VibeCoderManager : MonoBehaviour
    {
        public static VibeCoderManager Instance { get; private set; }
        public int MaxActiveCoders = 6;
        public IReadOnlyList<VibeCoderNPC> ActiveCoders => _active;
        private readonly List<VibeCoderNPC> _active = new List<VibeCoderNPC>();
        private float _spawnTimer = 2f;
        private float _baitTooCloseHintTimer;
        private int _nextSpeciesCursor;
        private bool _baitWaveStarted;
        private float _lastBaitRemaining;
        private Vector3 _lastBaitPosition;

        private const float SafeBaitDistance = 7.5f;
        private const float BaitTooCloseHintInterval = 4.0f;
        private const float StrictShinyChance = 0.10f;

        [Serializable]
        public sealed class SavedCoder
        {
            public int SpeciesIndex;
            public CoderAIState State;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Health, Ego;
            public bool Shiny, Guru, Enforcer, BossRogue;
        }

        public static SavedCoder[] CapturePopulation()
        {
            var npcs = UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            var saved = new SavedCoder[npcs.Length];
            for (int i = 0; i < npcs.Length; i++)
            {
                var npc = npcs[i];
                saved[i] = new SavedCoder { SpeciesIndex = npc.SpeciesIndex, State = npc.State,
                    Position = npc.transform.position, Rotation = npc.transform.rotation,
                    Health = npc.Health, Ego = npc.Ego, Shiny = npc.IsShiny,
                    Guru = npc.IsGuru, Enforcer = npc.IsEnforcer, BossRogue = npc.name == "RogueCoder" };
            }
            return saved;
        }

        public void RestorePopulation(SavedCoder[] saved)
        {
            foreach (var npc in UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
            {
                npc.gameObject.SetActive(false);
                Destroy(npc.gameObject);
            }
            _active.Clear();
            var gsm = GameStateManager.Instance;
            gsm.CarriedCoder = null;
            _nextSpeciesCursor = 0;
            // Loading an active lure resumes its cadence rather than granting another free arrival.
            _baitWaveStarted = gsm.FreeWifiBaitActive;
            _lastBaitRemaining = gsm.FreeWifiBaitTimer;
            _lastBaitPosition = gsm.ActiveBaitPosition;
            _spawnTimer = 6.5f / EconomyProgressionConfig.GetSpawnScale();
            _baitTooCloseHintTimer = 0f;
            if (saved == null) return;
            foreach (var data in saved)
            {
                if (data == null) continue;
                var npc = new GameObject(data.BossRogue ? "RogueCoder" : "VibeCoder_Restored").AddComponent<VibeCoderNPC>();
                npc.Initialize(data.SpeciesIndex, data.Position, data.Guru, data.Enforcer, data.Shiny);
                npc.transform.SetPositionAndRotation(data.Position, data.Rotation);
                FloorThreatDirector.InitializeThreatHealth(npc);
                npc.Health = Mathf.Clamp(data.Health, 1f, npc.MaxHealth);
                npc.Ego = Mathf.Clamp(data.Ego, 0f, 100f);
                if (data.State == CoderAIState.SeatedAtDesk)
                    npc.SeatAtWorkstation(data.Position, data.Rotation);
                else if (data.State == CoderAIState.Carried && gsm.CarriedCoder == null)
                {
                    npc.State = CoderAIState.Carried;
                    gsm.CarriedCoder = npc;
                    if (npc.VisualRoot) npc.VisualRoot.localScale = Vector3.one * .62f;
                    foreach (var collider in npc.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                }
                else if (data.State == CoderAIState.Subdued || data.State == CoderAIState.Carried)
                {
                    // A mid-throw save has no flight velocity; land upright and catchable on reload.
                    // The same applies to extra carried actors when only one can return to the player's hands.
                    npc.DropFromCarry(new Vector3(data.Position.x, .01f, data.Position.z));
                }
                else npc.State = data.State;
                if (!data.Guru && !data.Enforcer && !data.BossRogue && npc.State != CoderAIState.SeatedAtDesk) _active.Add(npc);
                if (data.BossRogue && ElevatorBossController.Instance) ElevatorBossController.Instance.RegisterRestoredRogue(npc);
                FloorThreatDirector.Instance?.RegisterRestoredActor(npc);
            }
            _nextSpeciesCursor = saved.Length;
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

        internal static bool CanPopulateFloor(GameStateManager gsm)
        {
            return gsm && gsm.CurrentFloor == 1 && !LevelDesignStageConfig.HideAllCharacters &&
                !CampaignLiftTransition.IsActive && !GameSaveSystem.IsLoadPending && !DeveloperConsoleController.IsFloorChangePending &&
                !(LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Guest);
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
                _baitTooCloseHintTimer = 0f;
                return;
            }

            // Both the desk and portable lure renew the countdown without going inactive.
            if (gsm.FreeWifiBaitTimer > _lastBaitRemaining || gsm.ActiveBaitPosition != _lastBaitPosition)
                _baitWaveStarted = false;
            _lastBaitRemaining = gsm.FreeWifiBaitTimer;
            _lastBaitPosition = gsm.ActiveBaitPosition;

            // Coders only emerge from doors once the player steps back to a safe ambush distance (>= 7.5m from bait).
            var player = PlayerFPSController.Instance;
            if (!player) return;
            Vector3 offset = player.transform.position - gsm.ActiveBaitPosition;
            if (offset.x * offset.x + offset.z * offset.z < SafeBaitDistance * SafeBaitDistance)
            {
                _baitTooCloseHintTimer -= Time.deltaTime;
                if (_baitTooCloseHintTimer <= 0f)
                {
                    _baitTooCloseHintTimer = BaitTooCloseHintInterval;
                    gsm.RequestBanner(
                        LocalizationDB.T(
                            "Отойди подальше от приманки, чтобы вайб-кодеры вышли!",
                            "Step further away from the bait so vibe coders come out!",
                            "离诱饵远一点，程序员才会出来！"),
                        2.5f);
                }
                return;
            }

            _baitTooCloseHintTimer = 0f;

            int players = EconomyProgressionConfig.GetPlayerCount();
            MaxActiveCoders = EconomyProgressionConfig.GetMaxActiveCoders(players);
            float spawnInterval = 6.5f / EconomyProgressionConfig.GetSpawnScale(players);

            // An empty floor gets one immediate arrival per bait, not one after every capture.
            if (!_baitWaveStarted && _active.Count == 0) _spawnTimer = 0f;
            _baitWaveStarted = true;
            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f && _active.Count < MaxActiveCoders)
            {
                _spawnTimer = SpawnNextCoder() ? spawnInterval : .5f;
            }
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
                    if (!Physics.CheckCapsule(position + Vector3.up * .48f, position + Vector3.up * 1.4f,
                        .42f, ~0, QueryTriggerInteraction.Ignore) &&
                        Physics.Raycast(position + Vector3.up * .08f, Vector3.down, .16f, ~0, QueryTriggerInteraction.Ignore))
                        return true;
                }
            }
            position = default;
            return false;
        }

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
            for (; door < doorCount; door++)
                if (TryFindSpawnPosition(SpawnDoors[(_nextSpeciesCursor + door) % doorCount], out pos)) break;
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
