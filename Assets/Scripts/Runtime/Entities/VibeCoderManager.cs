using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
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
        private int _nextSpeciesCursor;
        private int _spawnedCount;
        private bool _earlyShinySpawned;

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
            _earlyShinySpawned = Array.Exists(saved, coder => coder.Shiny);
            _spawnTimer = 6.5f;
        }

        private static readonly Vector3[] SpawnDoors =
        {
            new Vector3(4.10f, 0f, 15.6f),
            new Vector3(7.45f, 0f, 15.6f),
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

            // Keep the office alive from second 1: 2 ambient non-hostile coders bustling in the wings before meeting Veronika!
            int targetCap = (!gsm.MetVeronika && !gsm.FreeWifiBaitActive) ? 2 : MaxActiveCoders;

            // Guarantee immediate response when Free Wi-Fi bait is active and no coders are present
            if (gsm.FreeWifiBaitActive && _active.Count == 0 && targetCap > 0)
            {
                SpawnNextCoder();
                _spawnTimer = 6.5f;
                return;
            }

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f && _active.Count < targetCap)
            {
                _spawnTimer = 6.5f;
                SpawnNextCoder();
            }
        }

        public VibeCoderNPC SpawnNextCoder()
        {
            var gsm = GameStateManager.Instance;
            int doorIdx = (gsm != null && !gsm.MetVeronika)
                ? (2 + (_nextSpeciesCursor % 2)) // West/East wings only before Veronika intro
                : (_nextSpeciesCursor % SpawnDoors.Length);
            Vector3 pos = SpawnDoors[doorIdx];
            int species = _nextSpeciesCursor % GameStateManager.VibeCoderSpecies.Length;
            var speciesDef = GameStateManager.VibeCoderSpecies[species];

            bool isShiny = speciesDef.Rarity >= VibeCoderRarity.Rare || UnityEngine.Random.value < 0.25f;
            // Guarantee at least 1 shiny coder within the first 3 spawned so players feel the thrill early
            if (!_earlyShinySpawned && _spawnedCount == 2)
            {
                isShiny = true;
            }
            if (isShiny)
            {
                _earlyShinySpawned = true;
            }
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
