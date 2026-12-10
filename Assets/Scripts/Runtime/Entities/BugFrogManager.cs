using System.Collections;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Spawns Floor 1 frogs from the three vents, within the current party's floor and concurrent limits.
    /// </summary>
    public sealed class BugFrogManager : MonoBehaviour
    {
        public static BugFrogManager Instance { get; private set; }
        public const int MaxFrogsOnFloor = 3;
        public int TotalSpawnedOnFloor => _totalSpawnedOnFloor;
        public int RemainingFloorFrogs => Mathf.Max(0, EconomyProgressionConfig.GetMaxFrogsPerFloor() - _totalSpawnedOnFloor);

        private readonly List<BugFrogNPC> _frogs = new List<BugFrogNPC>();
        private float _spawnTimer = 0.35f;
        private int _ventIndex;
        private int _totalSpawnedOnFloor;
        private const float EmergenceDistance = 0.2f;
        private const float EmergenceHeight = 0.19f;

        public void ResetFloorFrogQuota()
        {
            _totalSpawnedOnFloor = 0;
        }

        private static readonly Vector3[] VentMouths =
        {
            new Vector3(8.2f, 0f, 11.65f),
            new Vector3(-7.6f, 0f, 11.4f),
            new Vector3(2.2f, 0f, 4.5f)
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

        private void OnDestroy()
        {
            foreach (var frog in _frogs)
                if (frog) { frog.gameObject.SetActive(false); Destroy(frog.gameObject); }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (LevelDesignStageConfig.HideAllCharacters) return;
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentFloor != 1 || gsm.CurrentScreen != GameScreen.Playing ||
                CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending || DeveloperConsoleController.IsFloorChangePending) return;

            _frogs.RemoveAll(f => f == null);
            int players = EconomyProgressionConfig.GetPlayerCount();
            int maxConcurrent = EconomyProgressionConfig.GetMaxConcurrentFrogs(players);
            int floorLimit = EconomyProgressionConfig.GetMaxFrogsPerFloor(players);
            if (_frogs.Count >= maxConcurrent || _totalSpawnedOnFloor >= floorLimit) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = SpawnOneFrog(gsm) ? 5.5f / EconomyProgressionConfig.GetSpawnScale(players) : 0.5f;
            }
        }

        private bool SpawnOneFrog(GameStateManager gsm)
        {
            if (!TryFindLanding(out Vector3 pos, out Vector3 direction)) return false;

            BugFrogTier tier = BugFrogTier.Hopper1Dollar;
            float roll = UnityEngine.Random.value;
            if (gsm.HasWeapon(WeaponType.CaptureNet))
            {
                if (roll > 0.88f) tier = BugFrogTier.Hotfix8Dollar;
                else if (roll > 0.62f) tier = BugFrogTier.Crash4Dollar;
                else if (roll > 0.30f) tier = BugFrogTier.Syntax2Dollar;
            }
            else if (roll > 0.55f)
            {
                tier = BugFrogTier.Syntax2Dollar;
            }

            var go = new GameObject($"BugFrog_{tier}");
            var frog = go.AddComponent<BugFrogNPC>();
            frog.Initialize(tier, pos);
            go.transform.rotation = Quaternion.LookRotation(direction);
            var visual = go.transform.Find("FrogVisualRoot");
            if (visual != null) frog.StartCoroutine(EmergeFromVent(visual, gsm));
            _totalSpawnedOnFloor++;
            _frogs.Add(frog);
            return true;
        }

        private bool TryFindLanding(out Vector3 landing, out Vector3 direction)
        {
            for (int vent = 0; vent < VentMouths.Length; vent++)
            {
                Vector3 mouth = VentMouths[_ventIndex];
                _ventIndex = (_ventIndex + 1) % VentMouths.Length;
                for (int step = 0; step < 16; step++)
                {
                    direction = Quaternion.Euler(0f, (step % 8) * 45f, 0f) * Vector3.forward;
                    landing = mouth + direction * (step < 8 ? 0.6f : 1.6f);
                    Vector3 center = landing + Vector3.up * 0.4f;
                    // The outer fallback must not put a catchable frog on the far side of a blocked vent exit.
                    if (step >= 8 && Physics.CheckCapsule(mouth + direction * 0.6f + Vector3.up * 0.4f,
                        center, 0.32f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Raycast(landing + Vector3.up * 0.08f, Vector3.down, 0.16f, ~0, QueryTriggerInteraction.Ignore) &&
                        !Physics.CheckCapsule(center - direction * EmergenceDistance,
                        center + Vector3.up * EmergenceHeight, 0.32f, ~0, QueryTriggerInteraction.Ignore))
                        return true;
                }
            }
            landing = direction = Vector3.zero;
            return false;
        }

        private static IEnumerator EmergeFromVent(Transform visual, GameStateManager gsm)
        {
            // Only offset the model: the catch collider stays at the landing and the NPC owns its hop timing.
            const float duration = 0.28f;
            float elapsed = 0f;
            visual.localPosition = Vector3.back * EmergenceDistance;
            while (elapsed < duration)
            {
                yield return null;
                if (gsm == null) break;
                if (gsm.CurrentScreen != GameScreen.Playing) continue;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                visual.localPosition = Vector3.back * (EmergenceDistance * (1f - t))
                    + Vector3.up * (4f * EmergenceHeight * t * (1f - t));
            }
            visual.localPosition = Vector3.zero;
        }
    }
}
