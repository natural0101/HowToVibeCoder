using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Enforces the strict Floor 1 cap of maximum 3 active Bug Frogs spawned from the 3 vent mouths.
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
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            if (LevelDesignStageConfig.HideAllCharacters) return;
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;

            _frogs.RemoveAll(f => f == null);
            int players = EconomyProgressionConfig.GetPlayerCount();
            int maxConcurrent = EconomyProgressionConfig.GetMaxConcurrentFrogs(players);
            int floorLimit = EconomyProgressionConfig.GetMaxFrogsPerFloor(players);
            if (_frogs.Count >= maxConcurrent || _totalSpawnedOnFloor >= floorLimit) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = 5.5f / EconomyProgressionConfig.GetSpawnScale(players);
                SpawnOneFrog(gsm);
            }
        }

        private void SpawnOneFrog(GameStateManager gsm)
        {
            int players = EconomyProgressionConfig.GetPlayerCount();
            if (_frogs.Count >= EconomyProgressionConfig.GetMaxConcurrentFrogs(players) ||
                _totalSpawnedOnFloor >= EconomyProgressionConfig.GetMaxFrogsPerFloor(players))
            {
                return;
            }
            Vector3 pos = VentMouths[_ventIndex % VentMouths.Length];
            _ventIndex++;
            // Choose a clear landing just outside the vent, never inside a bench.
            for (int step=0; step<16; step++)
            {
                Vector3 landing=pos + Quaternion.Euler(0,step*45,0)*Vector3.forward*(.6f+step/8);
                if (Physics.CheckSphere(landing+Vector3.up*.40f,.32f,~0,QueryTriggerInteraction.Ignore)) continue;
                pos=landing;
                break;
            }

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
            frog.DollarValue = EconomyProgressionConfig.GetFrogValue(tier);
            _totalSpawnedOnFloor++;
            _frogs.Add(frog);
        }
    }
}
