using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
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
        internal BugFrogNPC DeskFrog { get; private set; }
        internal bool HasDeskFrog => DeskFrog && !DeskFrog.IsCaught;

        // The last spawn can still be hopping around. A caught actor remains in the list
        // until Unity finishes the frame, so neither the issued quota nor Count is enough.
        public int UncaughtOnFloor
        {
            get
            {
                int count = RemainingFloorFrogs;
                foreach (var frog in _frogs)
                    if (frog.Npc && !frog.Npc.IsCaught) count++;
                return count;
            }
        }

        private sealed class FloorFrog
        {
            public BugFrogNPC Npc;
            public Transform Visual;
            public bool Airborne, PlayerClose;
            public float SpawnedAt;
            public float EchoAt = float.NegativeInfinity;
            public Vector3 EchoOffset;
        }

        private readonly List<FloorFrog> _frogs = new List<FloorFrog>();
        private float _floorTime;
        private float _nextChorusAt;
        private float _spawnTimer = 0.35f;
        private int _ventIndex;
        private int _totalSpawnedOnFloor;
        private const float EmergenceDistance = 0.2f;
        private const float EmergenceHeight = 0.19f;
        private const float EmergenceDuration = 0.28f;
        private const float EchoDuration = 0.32f;

        public void ResetFloorFrogQuota()
        {
            _totalSpawnedOnFloor = 0;
        }

        [System.Serializable] public struct SavedFrog
        {
            public BugFrogTier Tier;
            public Vector3 Landing;
            public float Yaw;
            public bool OnCounter;
        }

        [System.Serializable] public sealed class Snapshot
        {
            public int Issued, NextVent;
            public float SpawnDelay;
            public SavedFrog[] Alive;
        }

        internal Snapshot CaptureState()
        {
            var alive = new List<SavedFrog>(_frogs.Count);
            foreach (var entry in _frogs)
            {
                var frog = entry.Npc;
                // Destroy is deferred to frame end; never duplicate a frog already in a pocket.
                if (!frog || frog.IsCaught) continue;
                alive.Add(new SavedFrog { Tier = frog.Tier, Landing = frog.SaveLanding,
                    Yaw = frog.transform.eulerAngles.y, OnCounter = frog == DeskFrog });
            }
            return new Snapshot { Issued = _totalSpawnedOnFloor, NextVent = _ventIndex,
                SpawnDelay = _spawnTimer, Alive = alive.ToArray() };
        }

        internal void RestoreState(Snapshot saved, int pocketCount)
        {
            ClearFrogs();
            // Legacy saves did not record turn-ins. Count only known captures;
            // inventing the rest could leave a new player without a first catch.
            int maxIssued = EconomyProgressionConfig.GetMaxFrogsPerFloor(3);
            _totalSpawnedOnFloor = Mathf.Clamp(Mathf.Max(saved?.Issued ?? 0, pocketCount), 0, maxIssued);
            if (saved == null) return;
            _ventIndex = Mathf.Clamp(saved.NextVent, 0, VentMouths.Length - 1);
            _spawnTimer = Mathf.Clamp(saved.SpawnDelay, 0f, 5.5f);
            if (saved.Alive == null) return;
            int limit = Mathf.Min(EconomyProgressionConfig.GetMaxConcurrentFrogs(3), _totalSpawnedOnFloor - pocketCount);
            foreach (var frog in saved.Alive)
            {
                if (_frogs.Count >= limit) break;
                if ((uint)frog.Tier > (uint)BugFrogTier.Hotfix8Dollar) continue;
                if (frog.OnCounter && !HasDeskFrog && PlaceAtReception()) continue;
                CreateFrog(frog.Tier, frog.Landing, Quaternion.Euler(0f, frog.Yaw, 0f), emerging: false);
            }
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
            ClearFrogs();
            if (Instance == this) Instance = null;
        }

        private void ClearFrogs()
        {
            foreach (var frog in _frogs)
                if (frog.Npc) { frog.Npc.gameObject.SetActive(false); Destroy(frog.Npc.gameObject); }
            _frogs.Clear();
            DeskFrog = null;
        }

        private void Update()
        {
            if (LevelDesignStageConfig.HideAllCharacters) return;
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentFloor != 1 || gsm.CurrentScreen != GameScreen.Playing ||
                CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending || DeveloperConsoleController.IsFloorChangePending) return;

            _frogs.RemoveAll(f => !f.Npc);
            _floorTime += Time.deltaTime;
            UpdateFrogChorus();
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
            // Count the demonstration against both quotas. The visitor may take it
            // before talking, leave it there, or deposit any other frog first.
            if (_totalSpawnedOnFloor == 0 && !gsm.MetVeronika && PlaceAtReception())
            {
                _totalSpawnedOnFloor++;
                return true;
            }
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

            CreateFrog(tier, pos, Quaternion.LookRotation(direction), emerging: true);
            _totalSpawnedOnFloor++;
            return true;
        }

        private bool PlaceAtReception()
        {
            var booth = VeronikaBoothController.Instance;
            if (!booth || !booth.isActiveAndEnabled || HasDeskFrog) return false;
            Vector3 perch = booth.CounterPerch;
            DeskFrog = CreateFrog(BugFrogTier.Hopper1Dollar, perch, booth.transform.rotation, emerging: false);
            DeskFrog.Perch(perch);
            return true;
        }

        private BugFrogNPC CreateFrog(BugFrogTier tier, Vector3 pos, Quaternion rotation, bool emerging)
        {
            var go = new GameObject($"BugFrog_{tier}");
            var frog = go.AddComponent<BugFrogNPC>();
            frog.Initialize(tier, pos);
            go.transform.rotation = rotation;
            var visual = go.transform.Find("FrogVisualRoot");
            if (visual && emerging) visual.localPosition = Vector3.back * EmergenceDistance;
            _frogs.Add(new FloorFrog { Npc = frog, Visual = visual,
                SpawnedAt = emerging ? _floorTime : _floorTime - EmergenceDuration });
            return frog;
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

        private void UpdateFrogChorus()
        {
            var player = PlayerFPSController.Instance;
            Vector3 playerPosition = player ? player.transform.position : Vector3.zero;
            bool startled = false;
            FloorFrog leader = null;
            foreach (var frog in _frogs)
            {
                Vector3 position = frog.Npc.transform.position;
                bool airborne = frog.Npc.InFlight;
                if (airborne && !frog.Airborne) leader = frog;
                frog.Airborne = airborne;
                float radius = frog.PlayerClose ? 3.6f : 2.8f;
                bool close = player && (position - playerPosition).sqrMagnitude < radius * radius;
                startled |= close && !frog.PlayerClose;
                frog.PlayerClose = close;
                UpdateVisualHop(frog);
            }

            if ((!startled && leader == null) || _floorTime < _nextChorusAt) return;
            Vector3 origin = startled ? playerPosition : leader.Npc.transform.position;
            float range = startled ? 5f : 10f;
            foreach (var frog in _frogs)
            {
                if (frog.Airborne || !frog.Visual || _floorTime - frog.SpawnedAt < EmergenceDuration) continue;
                Vector3 away = Vector3.ProjectOnPlane(frog.Npc.transform.position - origin, Vector3.up);
                float distance = away.magnitude;
                if (distance > range) continue;
                Vector3 direction = distance > 0.01f ? away / distance : frog.Npc.transform.forward;
                float strength = Mathf.Lerp(1f, 0.65f, distance / range);
                frog.EchoOffset = (direction * (startled ? 0.15f : 0.075f) + Vector3.up * 0.16f) * strength;
                frog.EchoAt = _floorTime + distance * 0.022f;
                _nextChorusAt = _floorTime + 1.8f;
            }
        }

        private void UpdateVisualHop(FloorFrog frog)
        {
            if (!frog.Visual) return;
            float age = _floorTime - frog.SpawnedAt;
            if (age < EmergenceDuration)
            {
                float t = age / EmergenceDuration;
                frog.Visual.localPosition = Vector3.back * (EmergenceDistance * (1f - t))
                    + Vector3.up * (4f * EmergenceHeight * t * (1f - t));
                return;
            }
            // A short sideways recoil lives inside the catch sphere; the NPC still owns locomotion and squash.
            float beat = Mathf.Clamp01((_floorTime - frog.EchoAt) / EchoDuration);
            float arc = 4f * beat * (1f - beat);
            frog.Visual.localPosition = frog.Npc.transform.InverseTransformDirection(frog.EchoOffset) * arc;
        }
    }
}
