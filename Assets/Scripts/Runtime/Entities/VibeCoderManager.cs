using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.Soul;
using HowToVibeCoder.VFX;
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
        private int _spawnedCount;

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
            if (saved == null) return;
            foreach (var data in saved)
            {
                var npc = new GameObject(data.BossRogue ? "RogueCoder" : "VibeCoder_Restored").AddComponent<VibeCoderNPC>();
                npc.Initialize(data.SpeciesIndex, data.Position, data.Guru, data.Enforcer, data.Shiny);
                npc.transform.SetPositionAndRotation(data.Position, data.Rotation);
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
                else npc.State = data.State == CoderAIState.Carried ? CoderAIState.Subdued : data.State;
                if (!data.Guru && !data.Enforcer && !data.BossRogue && npc.State != CoderAIState.SeatedAtDesk) _active.Add(npc);
                if (data.BossRogue && ElevatorBossController.Instance) ElevatorBossController.Instance.RegisterRestoredRogue(npc);
                FloorThreatDirector.Instance?.RegisterRestoredActor(npc);
            }
            _spawnedCount = saved.Length;
            _nextSpeciesCursor = saved.Length;
            _spawnTimer = 6.5f;
            _baitTooCloseHintTimer = 0f;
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
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            if (LevelDesignStageConfig.HideAllCharacters) return;
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;

            // Host is authoritative for Vibe Coder spawning in Co-op
            if (LanCoopSession.Instance != null && LanCoopSession.Instance.Role == CoopRole.Guest)
            {
                return;
            }

            _active.RemoveAll(c => c == null || c.State == CoderAIState.SeatedAtDesk);

            // Core hunting rule: NO spontaneous timer-based spawning without an active Free Wi-Fi bait!
            if (!gsm.FreeWifiBaitActive)
            {
                _baitTooCloseHintTimer = 0f;
                return;
            }

            // Coders only emerge from doors once the player steps back to a safe ambush distance (>= 7.5m from bait).
            var player = PlayerFPSController.Instance;
            if (player != null)
            {
                Vector3 baitPos = gsm.ActiveBaitPosition;
                Vector3 playerPos = player.transform.position;
                float dx = playerPos.x - baitPos.x;
                float dz = playerPos.z - baitPos.z;
                if (dx * dx + dz * dz < SafeBaitDistance * SafeBaitDistance)
                {
                    _baitTooCloseHintTimer -= Time.deltaTime;
                    if (_baitTooCloseHintTimer <= 0f)
                    {
                        _baitTooCloseHintTimer = BaitTooCloseHintInterval;
                        gsm.RequestBanner(
                            LocalizationDB.T(
                                "Отойди подальше от приманки, чтобы вайб-кодеры вышли!",
                                "Step further away from the bait so vibe coders come out!"),
                            2.5f);
                    }
                    return;
                }
            }

            _baitTooCloseHintTimer = 0f;

            int players = EconomyProgressionConfig.GetPlayerCount();
            MaxActiveCoders = EconomyProgressionConfig.GetMaxActiveCoders(players);
            float spawnInterval = 6.5f / EconomyProgressionConfig.GetSpawnScale(players);

            // Immediate response when Free Wi-Fi bait is active, player is at safe distance, and no coders are out yet
            if (_active.Count == 0 && MaxActiveCoders > 0)
            {
                SpawnNextCoder();
                _spawnTimer = spawnInterval;
                return;
            }

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f && _active.Count < MaxActiveCoders)
            {
                _spawnTimer = spawnInterval;
                SpawnNextCoder();
            }
        }

        public VibeCoderNPC SpawnNextCoder()
        {
            var gsm = GameStateManager.Instance;
            int doorIdx = (gsm != null && !gsm.WestUnlocked)
                ? (_nextSpeciesCursor % 2) // Lobby doors only while west/east wings are still locked
                : (_nextSpeciesCursor % SpawnDoors.Length);
            Vector3 pos = SpawnDoors[doorIdx];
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
            _spawnedCount++;

            var go = new GameObject($"VibeCoder_{_nextSpeciesCursor % GameStateManager.VibeCoderSpecies.Length}");
            var npc = go.AddComponent<VibeCoderNPC>();
            npc.Initialize(species, pos, false, false, isShiny);
            _nextSpeciesCursor++;
            _active.Add(npc);
            return npc;
        }
    }
}
