using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.VFX;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Progression
{
    /// <summary>
    /// Cross-cutting environmental & weapon-combo synergy types.
    /// </summary>
    public enum SynergyType
    {
        WetPrompt = 0,          // Паяльник × лужа кулера × Сачок
        BuckleBoost = 1,        // Удар Ремнём при выстреле Обреза / броске Сачка
        CoffeeToServerRoom = 2, // Прострел кофемашины → горячая лужа → разряд Паяльника = паровое облако
        WeldAirlock = 3,        // Паяльник заваривает дверь СБ (15с) или электризует турникет
        AntiBugIgnition = 4     // Спрей «Анти-Баг» + очередь Узи = воспламенение облака
    }

    /// <summary>
    /// Kind of temporary world reaction zone tracked by SynergyReactions.
    /// </summary>
    public enum SynergyZoneKind
    {
        WaterCoolerPuddle = 0,
        ElectrifiedPuddle = 1,
        HotCoffeePuddle = 2,
        SteamCloudConcealment = 3,
        AntiBugGasCloud = 4,
        IgnitedGasCloud = 5
    }

    /// <summary>
    /// Active environmental zone tracked in world space.
    /// </summary>
    [Serializable]
    public sealed class ActiveSynergyZone
    {
        public int ZoneId;
        public SynergyZoneKind Kind;
        public Vector3 Position;
        public float Radius;
        public float RemainingSeconds;
        public float MaxDuration;
        internal float WaterChargeRemaining;
        public float DamagePerSecond;
        public bool ConcealsFromSecurity;
        public bool SlowsTargets;
        public bool StunsTargets;
    }

    /// <summary>
    /// Payload broadcast whenever a synergy reaction triggers.
    /// </summary>
    public struct SynergyReactionEvent
    {
        public SynergyType Type;
        public Vector3 WorldPosition;
        public float Radius;
        public float BonusDamage;
        public float CaptureSpeedMultiplier;
        public float StylePointsAwarded;
        public float DurationSeconds;
        public string LocalizedTitle;
        public string LocalizedDetail;
    }

    /// <summary>
    /// Result of a Belt × SawedOff/CaptureNet Buckle Boost check.
    /// </summary>
    public struct BuckleBoostResult
    {
        public bool Triggered;
        public WeaponType BoostedWeapon;
        public Vector3 BoostOrigin;
        public Vector3 BoostDirection;
        public float VelocityMultiplier;
        public float DamageMultiplier;
        public float BlastRadius;
    }

    /// <summary>
    /// Tracks recently launched SawedOff or CaptureNet projectiles eligible for Buckle Boost.
    /// </summary>
    internal struct PendingBoostProjectile
    {
        public WeaponType SourceWeapon;
        public Vector3 Direction;
        public float ExpireTime;
    }

    /// <summary>
    /// Tracks welded SEC doors and electrified turnstiles.
    /// </summary>
    internal struct InteractiveLockState
    {
        public GameObject Target;
        public float ExpireTime;
        public bool IsElectrifiedTurnstile;
        public float ShockDamage;
    }

    /// <summary>
    /// Central physical-elemental environmental synergy system for How to Vibe Coder:
    /// 1) «Мокрый промпт» (SolderingIron × Water Cooler Puddle × CaptureNet)
    /// 2) «Буст от пряжки» (Belt swing × SawedOff shot / CaptureNet throw)
    /// 3) «Кофе в серверную» (Coffee Machine shot → Hot Puddle → SolderingIron = Steam Cloud vs Turrets/SEC)
    /// 4) «Пайка шлюза» (SolderingIron welds SEC door for 15s or electrifies turnstile)
    /// </summary>
    public sealed class SynergyReactions : MonoBehaviour
    {
        // Covers the shared attack recovery after a net throw (0.36s) or shotgun blast (0.56s).
        public const float BuckleBoostWindowSeconds = 0.80f;
        private const float BuckleBoostMinAimDot = 0.5f;       // Up to 60° of redirection.
        private const float BuckleBoostPrecisionDot = 0.94f;   // Within 20° of the shot.
        public const float DefaultDoorWeldSeconds = 15f;
        public const float DefaultTurnstileShockSeconds = 15f;
        public const float SteamCloudDurationSeconds = 10f;
        public const float SteamCloudRadiusMeters = 5.5f;
        public const float HotCoffeeDurationSeconds = 14f;
        public const float ElectrifiedPuddleDurationSeconds = 6.5f;

        private static SynergyReactions _instance;
        public static SynergyReactions Instance => _instance;
        private GameStateManager _gameState;
        private int _shiftRankMinimum;
        private bool _shiftScoreDirty;

        private readonly List<ActiveSynergyZone> _zones = new List<ActiveSynergyZone>();
        private PendingBoostProjectile? _pendingProjectile;
        private readonly Dictionary<int, InteractiveLockState> _weldedDoors = new Dictionary<int, InteractiveLockState>();
        private readonly Dictionary<int, InteractiveLockState> _electrifiedTurnstiles = new Dictionary<int, InteractiveLockState>();
        private readonly Dictionary<int, float> _wetShockedTargets = new Dictionary<int, float>();
        private readonly HashSet<int> _wetCapturesThisThrow = new HashSet<int>();
        private readonly Dictionary<VibeCoderNPC, float> _baseNpcMoveSpeeds = new Dictionary<VibeCoderNPC, float>();
        private readonly HashSet<VibeCoderNPC> _slowedThisTick = new HashSet<VibeCoderNPC>();
        private float _zoneEffectTickTimer;
        private const float ZoneEffectTickInterval = 0.45f;

        private int _nextZoneId = 1;

        public event Action<SynergyReactionEvent> OnSynergyTriggered;
        public event Action<ActiveSynergyZone> OnZoneSpawned;
        public event Action<ActiveSynergyZone> OnZoneExpired;

        public IReadOnlyList<ActiveSynergyZone> ActiveZones => _zones;

        public static SynergyReactions EnsureInstance()
        {
            if (_instance != null) return _instance;
            var existing = FindFirstObjectByType<SynergyReactions>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var go = new GameObject(nameof(SynergyReactions));
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SynergyReactions>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            SceneManager.activeSceneChanged += OnSceneChanged;
            BindGameState(GameStateManager.Instance);
        }

        private void OnDestroy()
        {
            if (_instance != this) return;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            BindGameState(null);
            ClearWorldEffects();
            _instance = null;
        }

        private void OnSceneChanged(Scene previous, Scene next)
        {
            ClearWorldEffects();
            BindGameState(GameStateManager.Instance);
        }

        private void BindGameState(GameStateManager gameState)
        {
            if (_gameState == gameState) return;
            if (_gameState != null)
            {
                _gameState.OnScreenChanged -= OnScreenChanged;
                _gameState.OnEconomyChanged -= MarkShiftScoreDirty;
            }
            _gameState = gameState;
            _shiftScoreDirty = false;
            if (_gameState != null)
            {
                _shiftRankMinimum = CurrentShiftRank().MinimumScore;
                _gameState.OnScreenChanged += OnScreenChanged;
                _gameState.OnEconomyChanged += MarkShiftScoreDirty;
            }
        }

        private void OnScreenChanged(GameScreen screen)
        {
            // Loading a shift restores its totals before entering play; that is not a promotion.
            if (screen == GameScreen.Playing && !_shiftScoreDirty) _shiftRankMinimum = CurrentShiftRank().MinimumScore;
            if (screen == GameScreen.MainMenu || screen == GameScreen.Victory)
            {
                _shiftScoreDirty = false;
                ClearWorldEffects();
            }
        }

        private ShiftResultRank.Result CurrentShiftRank() =>
            ShiftResultRank.Calculate(_gameState.TotalEarned, _gameState.TotalCodersSoldToHr, _gameState.ShinyCodersCaught);

        private void MarkShiftScoreDirty()
        {
            _shiftScoreDirty = _gameState.HasStartedShift && _gameState.CurrentScreen != GameScreen.MainMenu;
        }

        private void LateUpdate()
        {
            // Cash and HR can both pay in one action. Queue one promotion after their immediate banners.
            if (!_shiftScoreDirty || _gameState == null || _gameState.CurrentScreen != GameScreen.Playing) return;
            _shiftScoreDirty = false;
            var result = CurrentShiftRank();
            int previous = _shiftRankMinimum;
            _shiftRankMinimum = result.MinimumScore;
            if (result.MinimumScore <= previous) return;

            string message = result.NextRank == null
                ? string.Format(LocalizationDB.T("Высший ранг смены: {0} ({1}+).",
                    "Top shift rank: {0} ({1}+).", "班次最高评级：{0}（{1}分起）。"), result.Rank, result.MinimumScore)
                : string.Format(LocalizationDB.T("Ранг смены: {0} ({1}+). Очков до {2}: {3}.",
                    "Shift rank: {0} ({1}+). Points to {2}: {3}.", "班次评级：{0}（{1}分起）。距{2}级还差{3}分。"),
                    result.Rank, result.MinimumScore, result.NextRank, result.PointsToNextRank);
            _gameState.QueueBanner(message, 3f);
        }

        private void ClearWorldEffects()
        {
            foreach (var kv in _baseNpcMoveSpeeds)
                if (kv.Key != null) kv.Key.MoveSpeed = kv.Value;
            _baseNpcMoveSpeeds.Clear();
            _slowedThisTick.Clear();
            _wetShockedTargets.Clear();
            _wetCapturesThisThrow.Clear();
            _weldedDoors.Clear();
            _electrifiedTurnstiles.Clear();
            _pendingProjectile = null;
            _zoneEffectTickTimer = 0f;
            _zones.Clear();
        }

        private void Update()
        {
            float now = Time.time;
            float dt = Time.deltaTime;

            // Tick active zones
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                var zone = _zones[i];
                if (zone.Kind == SynergyZoneKind.ElectrifiedPuddle)
                {
                    zone.WaterChargeRemaining -= dt;
                    if (zone.WaterChargeRemaining <= 0f)
                    {
                        zone.Kind = SynergyZoneKind.WaterCoolerPuddle;
                        zone.StunsTargets = false;
                        zone.DamagePerSecond = 0f;
                    }
                }
                if (zone.MaxDuration <= 0f) continue; // persistent puddle
                zone.RemainingSeconds -= dt;
                if (zone.RemainingSeconds <= 0f)
                {
                    _zones.RemoveAt(i);
                    OnZoneExpired?.Invoke(zone);
                }
            }

            // Expire welded doors & electrified turnstiles
            PruneLocks(_weldedDoors, now);
            PruneLocks(_electrifiedTurnstiles, now);

            // Expire wet-shocked target windows
            if (_wetShockedTargets.Count > 0)
            {
                var expired = new List<int>();
                foreach (var kv in _wetShockedTargets)
                {
                    if (now >= kv.Value) expired.Add(kv.Key);
                }
                for (int i = 0; i < expired.Count; i++)
                    _wetShockedTargets.Remove(expired[i]);
            }

            // Tick environmental zone effects (slow / stun / DoT) on nearby VibeCoderNPCs
            _zoneEffectTickTimer += dt;
            if (_zoneEffectTickTimer >= ZoneEffectTickInterval)
            {
                float tickDt = _zoneEffectTickTimer;
                _zoneEffectTickTimer = 0f;
                TickZoneEffectsOnNpcs(tickDt);
            }
        }

        private void TickZoneEffectsOnNpcs(float tickDt)
        {
            _slowedThisTick.Clear();

            if (_zones.Count > 0)
            {
                var npcs = FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
                for (int n = 0; n < npcs.Length; n++)
                {
                    var npc = npcs[n];
                    if (npc == null || !npc.gameObject.activeInHierarchy) continue;
                    if (npc.State == CoderAIState.SeatedAtDesk || npc.State == CoderAIState.Carried || npc.State == CoderAIState.Subdued)
                        continue;

                    Vector3 npcPos = npc.transform.position;
                    float strongestSlowMult = 1f;

                    for (int zIdx = 0; zIdx < _zones.Count; zIdx++)
                    {
                        var zone = _zones[zIdx];
                        if (zone.Kind != SynergyZoneKind.HotCoffeePuddle &&
                            zone.Kind != SynergyZoneKind.AntiBugGasCloud &&
                            zone.Kind != SynergyZoneKind.IgnitedGasCloud &&
                            zone.Kind != SynergyZoneKind.ElectrifiedPuddle)
                        {
                            continue;
                        }

                        Vector3 delta = npcPos - zone.Position;
                        if (!TouchesZone(zone, delta))
                            continue;
                        delta.y = 0f; // Damage direction stays horizontal, contact does not.

                        if (zone.Kind == SynergyZoneKind.HotCoffeePuddle)
                        {
                            strongestSlowMult = Mathf.Min(strongestSlowMult, 0.55f);
                            float dmg = Mathf.Max(2f, zone.DamagePerSecond * tickDt);
                            npc.ApplyDamage(new DamageInfo
                            {
                                Amount = dmg,
                                EgoBreakMultiplier = 1.15f,
                                ArmorPiercing = 0.4f,
                                Kind = DamageKind.SolderingIron,
                                HitPoint = npcPos + Vector3.up * 0.9f,
                                HitDirection = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward,
                                Instigator = gameObject
                            });
                        }
                        else if (zone.Kind == SynergyZoneKind.AntiBugGasCloud)
                        {
                            strongestSlowMult = Mathf.Min(strongestSlowMult, 0.45f);
                            float stunEgoDmg = Mathf.Max(2.5f, 8f * tickDt);
                            npc.ApplyDamage(new DamageInfo
                            {
                                Amount = stunEgoDmg,
                                EgoBreakMultiplier = 1.9f,
                                ArmorPiercing = 0.2f,
                                Kind = DamageKind.Net,
                                HitPoint = npcPos + Vector3.up * 1.1f,
                                HitDirection = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward,
                                Instigator = gameObject
                            });
                        }
                        else if (zone.Kind == SynergyZoneKind.IgnitedGasCloud)
                        {
                            strongestSlowMult = Mathf.Min(strongestSlowMult, 0.60f);
                            float burnDmg = Mathf.Max(6f, zone.DamagePerSecond * tickDt);
                            npc.ApplyDamage(new DamageInfo
                            {
                                Amount = burnDmg,
                                EgoBreakMultiplier = 1.6f,
                                ArmorPiercing = 0.75f,
                                Kind = DamageKind.SolderingIron,
                                HitPoint = npcPos + Vector3.up * 1.0f,
                                HitDirection = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward,
                                Instigator = gameObject
                            });
                        }
                        else if (zone.Kind == SynergyZoneKind.ElectrifiedPuddle)
                        {
                            strongestSlowMult = Mathf.Min(strongestSlowMult, 0.25f);
                            MarkTargetShockedInPuddle(npc.gameObject, 2.5f);
                            float shockDmg = Mathf.Max(4f, zone.DamagePerSecond * tickDt);
                            npc.ApplyDamage(new DamageInfo
                            {
                                Amount = shockDmg,
                                EgoBreakMultiplier = 1.5f,
                                ArmorPiercing = 0.6f,
                                Kind = DamageKind.Electric,
                                HitPoint = npcPos + Vector3.up * 0.9f,
                                HitDirection = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward,
                                Instigator = gameObject
                            });
                        }
                    }

                    if (strongestSlowMult < 0.99f && npc != null)
                    {
                        if (!_baseNpcMoveSpeeds.ContainsKey(npc))
                            _baseNpcMoveSpeeds[npc] = npc.MoveSpeed;
                        float baseSpeed = _baseNpcMoveSpeeds[npc];
                        npc.MoveSpeed = Mathf.Min(baseSpeed, Mathf.Max(0.45f, baseSpeed * strongestSlowMult));
                        _slowedThisTick.Add(npc);
                    }
                }
            }

            if (_baseNpcMoveSpeeds.Count > 0)
            {
                var toRestore = new List<VibeCoderNPC>();
                foreach (var kv in _baseNpcMoveSpeeds)
                {
                    if (kv.Key == null || !_slowedThisTick.Contains(kv.Key))
                        toRestore.Add(kv.Key);
                }
                for (int i = 0; i < toRestore.Count; i++)
                {
                    var npc = toRestore[i];
                    if (npc != null && _baseNpcMoveSpeeds.TryGetValue(npc, out float baseSpeed))
                        npc.MoveSpeed = baseSpeed;
                    _baseNpcMoveSpeeds.Remove(npc);
                }
            }
        }

        // =========================================================================
        // 1. «МОКРЫЙ ПРОМПТ» (Паяльник × лужа кулера × Сачок)
        // =========================================================================

        /// <summary>
        /// Registers a water cooler puddle (persistent if duration <= 0).
        /// </summary>
        public ActiveSynergyZone RegisterWaterCoolerPuddle(Vector3 position, float radius = 2.6f, float duration = 0f)
        {
            if (!IsFinite(radius) || !IsFinite(duration)) return null;
            var zone = new ActiveSynergyZone
            {
                ZoneId = _nextZoneId++,
                Kind = SynergyZoneKind.WaterCoolerPuddle,
                Position = position,
                Radius = Mathf.Max(0.8f, radius),
                RemainingSeconds = duration,
                MaxDuration = duration,
                SlowsTargets = true
            };
            _zones.Add(zone);
            OnZoneSpawned?.Invoke(zone);
            return zone;
        }

        /// <summary>
        /// Called when SolderingIron (or Arc-Whip Belt / Short Circuit Ball Lightning) discharges near a puddle or coffee spill.
        /// Electrifies water puddles and converts hot coffee puddles into concealing steam clouds.
        /// </summary>
        public int ApplySolderDischarge(Vector3 position, float reachRadius = 3.0f, bool roomWideBallLightning = false)
        {
            if (!IsFinite(reachRadius)) return 0;
            float synergyMult = GetWaterCoffeeDamageMultiplier();
            float effectiveRadius = Mathf.Max(reachRadius, roomWideBallLightning ? 14f : 0f);
            int reactions = 0;

            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                var zone = _zones[i];
                float dist = Vector3.Distance(position, zone.Position);
                if (dist > effectiveRadius + zone.Radius) continue;

                if (zone.Kind == SynergyZoneKind.WaterCoolerPuddle || zone.Kind == SynergyZoneKind.ElectrifiedPuddle)
                {
                    zone.Kind = SynergyZoneKind.ElectrifiedPuddle;
                    zone.WaterChargeRemaining = ElectrifiedPuddleDurationSeconds;
                    zone.DamagePerSecond = 22f * synergyMult;
                    zone.StunsTargets = true;
                    reactions++;
                }
                else if (zone.Kind == SynergyZoneKind.HotCoffeePuddle)
                {
                    // Convert hot coffee puddle -> Steam Cloud («Кофе в серверную»)
                    Vector3 coffeePos = zone.Position;
                    _zones.RemoveAt(i);
                    OnZoneExpired?.Invoke(zone);

                    SpawnSteamCloud(coffeePos, SteamCloudRadiusMeters, SteamCloudDurationSeconds);
                    reactions++;
                }
            }

            return reactions;
        }

        /// <summary>
        /// Marks a coder/enemy as stunned by an electrified puddle so CaptureNet can trigger «Мокрый промпт».
        /// </summary>
        public void MarkTargetShockedInPuddle(GameObject target, float windowSeconds = 4.5f)
        {
            if (target == null || !IsFinite(windowSeconds)) return;
            int id = target.GetInstanceID();
            float until = Time.time + Mathf.Max(0.5f, windowSeconds);
            if (!_wetShockedTargets.TryGetValue(id, out float previous) || until > previous)
                _wetShockedTargets[id] = until;
        }

        private static bool TouchesZone(ActiveSynergyZone zone, Vector3 offset)
        {
            float contactRadius = zone.Radius + (zone.Kind == SynergyZoneKind.ElectrifiedPuddle ? 0.6f : 0.5f);
            return offset.sqrMagnitude <= contactRadius * contactRadius;
        }

        public bool IsTargetWetShocked(GameObject target)
        {
            if (target == null) return false;
            int id = target.GetInstanceID();
            if (_wetShockedTargets.TryGetValue(id, out float expire) && Time.time < expire)
                return true;

            // Also check live proximity to any electrified puddle
            Vector3 pos = target.transform.position;
            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (z.Kind == SynergyZoneKind.ElectrifiedPuddle &&
                    TouchesZone(z, pos - z.Position))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Evaluates CaptureNet catch on a target. If target is shocked in/from an electrified puddle,
        /// triggers «Мокрый промпт» (+Style bonus and 2x capture speed).
        /// </summary>
        public bool TryTriggerWetPromptCapture(GameObject target, out float captureSpeedMultiplier, out float styleBonus)
        {
            captureSpeedMultiplier = 1f;
            styleBonus = 0f;

            if (!IsTargetWetShocked(target)) return false;
            if (target.TryGetComponent<VibeCoderNPC>(out var coder) && !coder.IsGuru && !coder.IsEnforcer &&
                (coder.State == CoderAIState.Carried || coder.State == CoderAIState.SeatedAtDesk || coder.State == CoderAIState.Subdued))
                return false;
            if (!_wetCapturesThisThrow.Add(target.GetInstanceID())) return false;

            // Damage and style are per target; the throw has only one recovery timer.
            if (_wetCapturesThisThrow.Count == 1) captureSpeedMultiplier = 2f;
            styleBonus = 38f * GetStylePointsMultiplier();
            _wetShockedTargets.Remove(target.GetInstanceID());

            var payload = new SynergyReactionEvent
            {
                Type = SynergyType.WetPrompt,
                WorldPosition = target.transform.position,
                Radius = 2.8f,
                BonusDamage = 25f * GetWaterCoffeeDamageMultiplier(),
                CaptureSpeedMultiplier = captureSpeedMultiplier,
                StylePointsAwarded = styleBonus,
                DurationSeconds = 0f,
                LocalizedTitle = LocalizationDB.T("Синергия: Мокрый промпт!", "Synergy: Wet Prompt!", "联动：落水提示词！"),
                LocalizedDetail = LocalizationDB.T(
                    "Цель под током: сачок наносит на 50% больше урона.",
                    "Shocked target: the net deals 50% more damage.",
                    "目标触电，捕虫网伤害提高50%。")
            };
            EmitSynergy(payload);
            if (Application.isPlaying && target && _wetCapturesThisThrow.Count <= 3)
            {
                Vector3 contact = CameraSideOf(target.transform.position + Vector3.up * 0.65f, 0.35f);
                VolumetricLightningVFX.SpawnArc(contact - Vector3.up * 0.28f, contact + Vector3.up * 0.22f,
                    lifetime: 0.16f, width: 0.032f, forks: 1);
            }
            return true;
        }

        // =========================================================================
        // 2. «БУСТ ОТ ПРЯЖКИ» (Ремень × Обрез / Сачок)
        // =========================================================================

        /// <summary>
        /// Call when SawedOff fires or CaptureNet is thrown to open the Buckle Boost timing window.
        /// </summary>
        public void RegisterProjectileLaunch(WeaponType weapon, Vector3 origin, Vector3 direction)
        {
            if (weapon != WeaponType.SawedOff && weapon != WeaponType.CaptureNet) return;
            if (weapon == WeaponType.CaptureNet) _wetCapturesThisThrow.Clear();

            var overclock = WeaponProgressionState.Instance?.GetEquippedOverclock(weapon);
            float window = BuckleBoostWindowSeconds;
            if (overclock != null && (overclock.Modifiers.SpecialFlags & OverclockSpecialFlags.BolasThrowMode) != 0)
                window += overclock.Modifiers.SpecialCooldownSeconds;

            _pendingProjectile = new PendingBoostProjectile
            {
                SourceWeapon = weapon,
                Direction = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward,
                ExpireTime = Time.time + window
            };
        }

        /// <summary>
        /// Call when Belt swings. If the last SawedOff shot or CaptureNet throw is still eligible,
        /// triggers Ultrakill-style «Буст от пряжки» (Projectile Boost).
        /// </summary>
        public BuckleBoostResult TryTriggerBuckleBoost(Vector3 beltOrigin, Vector3 beltForward)
        {
            var miss = new BuckleBoostResult { VelocityMultiplier = 1f, DamageMultiplier = 1f };
            if (!_pendingProjectile.HasValue) return miss;

            var shot = _pendingProjectile.Value;
            _pendingProjectile = null; // Only the first follow-up swing can catch the shot.
            if (Time.time > shot.ExpireTime) return miss;

            Vector3 direction = beltForward.normalized;
            float alignment = Vector3.Dot(direction, shot.Direction);
            if (alignment < BuckleBoostMinAimDot) return miss;

            bool precise = alignment >= BuckleBoostPrecisionDot;
            var result = new BuckleBoostResult
            {
                Triggered = true,
                BoostedWeapon = shot.SourceWeapon,
                BoostOrigin = beltOrigin,
                BoostDirection = direction,
                VelocityMultiplier = 2.20f,
                DamageMultiplier = 1.45f * GetSynergyDamageMultiplier() * (precise ? 1.20f : 1f),
                BlastRadius = shot.SourceWeapon == WeaponType.SawedOff ? 3.8f : 2.6f
            };

            EmitSynergy(new SynergyReactionEvent
            {
                Type = SynergyType.BuckleBoost,
                WorldPosition = beltOrigin,
                Radius = result.BlastRadius,
                BonusDamage = 45f * result.DamageMultiplier,
                CaptureSpeedMultiplier = 1f,
                StylePointsAwarded = 45f * GetStylePointsMultiplier(),
                LocalizedTitle = LocalizationDB.T("Синергия: Буст от пряжки!", "Synergy: Buckle Boost!", "联动：皮带扣助推！"),
                LocalizedDetail = precise
                    ? LocalizationDB.T("Точно по выстрелу: +20% урона ударной волны.",
                        "On target: +20% shockwave damage.", "精准追击：冲击波伤害提高20%。")
                    : LocalizationDB.T("Щелчок ремня послал вперёд ударную волну.",
                        "Your belt strike sent a shockwave forward.", "皮带一甩，冲击波直冲前方。")
            });
            if (precise && Application.isPlaying)
            {
                // Link the buckle to the existing blast ring, rather than drawing a second explosion.
                Vector3 start = beltOrigin + direction * 0.9f - Vector3.up * 0.22f;
                CombatJuiceVFX.Instance?.SpawnBulletTracer(start, beltOrigin + direction * 5f, lifetime: 0.12f);
            }
            return result;
        }

        // =========================================================================
        // 3. «КОФЕ В СЕРВЕРНУЮ» (Узи/выстрел × Кофемашина → горячая лужа → Паяльник = пар)
        // =========================================================================

        /// <summary>
        /// Called when a coffee machine is shot (typically with Micro-Uzi or Sawed-Off).
        /// Spawns a slippery hot coffee puddle that can be vaporized by SolderingIron.
        /// </summary>
        public ActiveSynergyZone TriggerCoffeeMachineShot(Vector3 machinePosition, WeaponType sourceWeapon)
        {
            // Repeated shots at one machine refresh its spill instead of stacking damage.
            float damage = 8f * GetWaterCoffeeDamageMultiplier();
            foreach (var spill in _zones)
            {
                if (spill.Kind != SynergyZoneKind.HotCoffeePuddle || spill.Position != machinePosition) continue;
                spill.RemainingSeconds = HotCoffeeDurationSeconds;
                spill.DamagePerSecond = damage;
                return spill;
            }

            var zone = new ActiveSynergyZone
            {
                ZoneId = _nextZoneId++,
                Kind = SynergyZoneKind.HotCoffeePuddle,
                Position = machinePosition,
                Radius = 3.2f,
                RemainingSeconds = HotCoffeeDurationSeconds,
                MaxDuration = HotCoffeeDurationSeconds,
                DamagePerSecond = damage,
                SlowsTargets = true
            };
            _zones.Add(zone);
            OnZoneSpawned?.Invoke(zone);
            return zone;
        }

        private ActiveSynergyZone SpawnSteamCloud(Vector3 position, float radius, float duration)
        {
            // A fresh spill at the same machine renews the cloud, not its style award.
            foreach (var cloud in _zones)
            {
                if (cloud.Kind != SynergyZoneKind.SteamCloudConcealment || cloud.Position != position) continue;
                cloud.RemainingSeconds = duration;
                return cloud;
            }

            var steam = new ActiveSynergyZone
            {
                ZoneId = _nextZoneId++,
                Kind = SynergyZoneKind.SteamCloudConcealment,
                Position = position,
                Radius = radius,
                RemainingSeconds = duration,
                MaxDuration = duration,
                ConcealsFromSecurity = true
            };
            _zones.Add(steam);
            OnZoneSpawned?.Invoke(steam);

            var payload = new SynergyReactionEvent
            {
                Type = SynergyType.CoffeeToServerRoom,
                WorldPosition = position,
                Radius = radius,
                BonusDamage = 20f * GetWaterCoffeeDamageMultiplier(),
                CaptureSpeedMultiplier = 1f,
                StylePointsAwarded = 42f * GetStylePointsMultiplier(),
                DurationSeconds = duration,
                LocalizedTitle = LocalizationDB.T("Синергия: Кофе в серверную!", "Synergy: Server Room Coffee!", "联动：机房咖啡！"),
                LocalizedDetail = string.Format(LocalizationDB.T(
                    "Кофе вскипел. Паровая завеса продержится {0} с.",
                    "The coffee boiled into a steam screen for {0}s.",
                    "咖啡沸腾了，蒸汽幕持续{0}秒。"), Mathf.RoundToInt(duration))
            };
            EmitSynergy(payload);
            if (Application.isPlaying)
            {
                Vector3 vent = CameraSideOf(position + Vector3.up * 0.85f, 0.5f);
                CombatJuiceVFX.Instance?.SpawnWaterSplash(vent, Vector3.up + (vent - position).normalized * 0.2f);
            }
            return steam;
        }

        /// <summary>
        /// Returns true if the given world position is hidden inside an active steam cloud
        /// (turrets and SEC cameras lose target lock).
        /// </summary>
        public bool IsConcealedBySteam(Vector3 worldPosition)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (z.ConcealsFromSecurity && Vector3.Distance(worldPosition, z.Position) <= z.Radius)
                    return true;
            }
            return false;
        }

        // =========================================================================
        // 4. «ПАЙКА ШЛЮЗА» (Паяльник × Двери СБ / Турникеты)
        // =========================================================================

        /// <summary>
        /// Welds a security door shut for 15s (default) to block SEC reinforcements.
        /// </summary>
        public bool TryWeldSecurityDoor(GameObject doorObject, float durationSeconds = DefaultDoorWeldSeconds)
        {
            if (doorObject == null || !IsFinite(durationSeconds) || IsDoorWelded(doorObject)) return false;
            int id = doorObject.GetInstanceID();
            durationSeconds = Mathf.Max(2f, durationSeconds);

            _weldedDoors[id] = new InteractiveLockState
            {
                Target = doorObject,
                ExpireTime = Time.time + durationSeconds,
                IsElectrifiedTurnstile = false,
                ShockDamage = 0f
            };

            var payload = new SynergyReactionEvent
            {
                Type = SynergyType.WeldAirlock,
                WorldPosition = doorObject.transform.position,
                Radius = 2.0f,
                BonusDamage = 0f,
                CaptureSpeedMultiplier = 1f,
                StylePointsAwarded = 30f * GetStylePointsMultiplier(),
                DurationSeconds = durationSeconds,
                LocalizedTitle = LocalizationDB.T("Синергия: Шлюз заварен!", "Synergy: Airlock Welded!", "联动：气闸焊死！"),
                LocalizedDetail = string.Format(LocalizationDB.T(
                    "Подкрепление СБ не пройдёт через эту дверь {0} с.",
                    "This door blocks SEC reinforcements for {0}s.",
                    "安保增援在{0}秒内无法通过这扇门。"), Mathf.RoundToInt(durationSeconds))
            };
            EmitSynergy(payload);
            ShowLockContact(doorObject, false);
            return true;
        }

        public bool IsDoorWelded(GameObject doorObject)
        {
            return GetDoorWeldRemaining(doorObject) > 0f;
        }

        public float GetDoorWeldRemaining(GameObject doorObject)
        {
            if (doorObject == null) return 0f;
            if (_weldedDoors.TryGetValue(doorObject.GetInstanceID(), out var state))
                return Mathf.Max(0f, state.ExpireTime - Time.time);
            return 0f;
        }

        /// <summary>
        /// Reprograms an office turnstile with the Soldering Iron to shock SEC guards passing through.
        /// </summary>
        public bool TryElectrifyTurnstile(GameObject turnstileObject, float durationSeconds = DefaultTurnstileShockSeconds)
        {
            if (turnstileObject == null || !IsFinite(durationSeconds) || IsTurnstileElectrified(turnstileObject, out _)) return false;
            int id = turnstileObject.GetInstanceID();
            durationSeconds = Mathf.Max(2f, durationSeconds);
            float shockDamage = 35f * GetSynergyDamageMultiplier();

            _electrifiedTurnstiles[id] = new InteractiveLockState
            {
                Target = turnstileObject,
                ExpireTime = Time.time + durationSeconds,
                IsElectrifiedTurnstile = true,
                ShockDamage = shockDamage
            };

            var payload = new SynergyReactionEvent
            {
                Type = SynergyType.WeldAirlock,
                WorldPosition = turnstileObject.transform.position,
                Radius = 2.4f,
                BonusDamage = shockDamage,
                CaptureSpeedMultiplier = 1f,
                StylePointsAwarded = 32f * GetStylePointsMultiplier(),
                DurationSeconds = durationSeconds,
                LocalizedTitle = LocalizationDB.T("Синергия: Турникет под током!", "Synergy: Live Turnstile!", "联动：闸机带电！"),
                LocalizedDetail = string.Format(LocalizationDB.T(
                    "Заряд на планках продержится {0} с.",
                    "The bars stay charged for {0}s.",
                    "闸杆带电，持续{0}秒。"), Mathf.RoundToInt(durationSeconds))
            };
            EmitSynergy(payload);
            ShowLockContact(turnstileObject, true);
            return true;
        }

        public bool IsTurnstileElectrified(GameObject turnstileObject, out float shockDamage)
        {
            shockDamage = 0f;
            if (turnstileObject == null) return false;
            if (_electrifiedTurnstiles.TryGetValue(turnstileObject.GetInstanceID(), out var state) &&
                Time.time < state.ExpireTime)
            {
                shockDamage = state.ShockDamage;
                return true;
            }
            return false;
        }

        // =========================================================================
        // CONSUMABLE SYNERGY: ANTI-BUG SPRAY GAS CLOUD + UZI IGNITION
        // =========================================================================

        public ActiveSynergyZone SpawnAntiBugGasCloud(Vector3 position, float durationSeconds = 8f, float radius = 4.2f)
        {
            if (!IsFinite(durationSeconds) || durationSeconds <= 0f || !IsFinite(radius) || radius <= 0f)
                return null;

            var cloud = new ActiveSynergyZone
            {
                ZoneId = _nextZoneId++,
                Kind = SynergyZoneKind.AntiBugGasCloud,
                Position = position,
                Radius = radius,
                RemainingSeconds = durationSeconds,
                MaxDuration = durationSeconds,
                SlowsTargets = true,
                ConcealsFromSecurity = true
            };
            _zones.Add(cloud);
            OnZoneSpawned?.Invoke(cloud);
            return cloud;
        }

        public bool TryIgniteGasCloud(Vector3 hitPosition, WeaponType weapon)
        {
            if (weapon != WeaponType.MicroUzi && weapon != WeaponType.SawedOff) return false;

            ActiveSynergyZone cloud = null;
            float closestDistanceSqr = float.PositiveInfinity;
            foreach (var zone in _zones)
            {
                if (zone.Kind != SynergyZoneKind.AntiBugGasCloud) continue;
                float distanceSqr = (hitPosition - zone.Position).sqrMagnitude;
                if (distanceSqr <= zone.Radius * zone.Radius && distanceSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distanceSqr;
                    cloud = zone;
                }
            }
            if (cloud == null) return false;

            float damageMultiplier = GetSynergyDamageMultiplier();
            cloud.Kind = SynergyZoneKind.IgnitedGasCloud;
            cloud.ConcealsFromSecurity = false;
            cloud.Radius *= 1.2f;
            cloud.RemainingSeconds = Mathf.Min(cloud.RemainingSeconds, 4.5f);
            cloud.DamagePerSecond = 40f * damageMultiplier;

            EmitSynergy(new SynergyReactionEvent
            {
                Type = SynergyType.AntiBugIgnition,
                WorldPosition = cloud.Position,
                Radius = cloud.Radius,
                BonusDamage = 55f * damageMultiplier,
                CaptureSpeedMultiplier = 1f,
                StylePointsAwarded = 36f * GetStylePointsMultiplier(),
                DurationSeconds = cloud.RemainingSeconds,
                LocalizedTitle = LocalizationDB.T("Синергия: «Анти-Баг» вспыхнул!", "Synergy: Anti-Bug Flare-Up!", "联动：「除虫」喷雾起火！"),
                LocalizedDetail = LocalizationDB.T(
                    "Выстрел поджёг газ. Кодеры в облаке получают урон от огня.",
                    "Gunfire lit the gas. Coders in the cloud take burn damage.",
                    "子弹点燃了气雾，雾里的程序员会受到灼烧伤害。")
            });
            if (Application.isPlaying)
            {
                // Gunfire already marks the bullet contact; show where the burning cloud reaches.
                CombatJuiceVFX.Instance?.SpawnShockwaveRing(cloud.Position, cloud.Radius, 0.26f);
            }
            return true;
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static Vector3 CameraSideOf(Vector3 center, float offset)
        {
            var camera = Camera.main;
            return camera ? Vector3.MoveTowards(center, camera.transform.position, offset) : center;
        }

        private static void ShowLockContact(GameObject target, bool electrified)
        {
            if (!Application.isPlaying || !target) return;
            Vector3 point = CameraSideOf(target.transform.position + Vector3.up * 0.75f, 0.22f);
            Vector3 normal = Vector3.up;
            var camera = Camera.main;
            if (camera && Physics.Raycast(camera.transform.position, camera.transform.forward, out var hit,
                6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(target.transform))
            {
                normal = hit.normal;
                point = hit.point + normal * 0.03f;
            }

            if (electrified)
            {
                Vector3 across = Vector3.Cross(normal, Vector3.up);
                if (across.sqrMagnitude < 0.001f) across = Vector3.Cross(normal, Vector3.forward);
                across.Normalize();
                VolumetricLightningVFX.SpawnArc(point - across * 0.18f, point + across * 0.18f,
                    lifetime: 0.14f, width: 0.035f, forks: 1);
            }
            else
            {
                CombatJuiceVFX.Instance?.SpawnImpactSparks(point, normal, 12, new Color(1f, 0.55f, 0.18f), spawnScorch: false);
            }
        }

        private void EmitSynergy(in SynergyReactionEvent payload)
        {
            if (GameStateManager.Instance != null && !string.IsNullOrEmpty(payload.LocalizedTitle))
            {
                GameStateManager.Instance.QueueBanner($"{payload.LocalizedTitle} {payload.LocalizedDetail}", 3.0f);
            }
            OnSynergyTriggered?.Invoke(payload);
        }

        private static float GetSynergyDamageMultiplier()
        {
            return WeaponProgressionState.Instance != null
                ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().SynergyDamageMultiplier
                : 1f;
        }

        private static float GetWaterCoffeeDamageMultiplier()
        {
            float bonus = WeaponProgressionState.Instance != null &&
                          WeaponProgressionState.Instance.IsConsumableBuffActive(ConsumableId.RosinFlux) ? 0.50f : 0f;
            return GetSynergyDamageMultiplier() + bonus;
        }

        private static float GetStylePointsMultiplier()
        {
            return WeaponProgressionState.Instance != null
                ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().StylePointsMultiplier
                : 1f;
        }

        private static void PruneLocks(Dictionary<int, InteractiveLockState> dict, float now)
        {
            if (dict.Count == 0) return;
            var expired = new List<int>();
            foreach (var kv in dict)
            {
                if (kv.Value.Target == null || now >= kv.Value.ExpireTime)
                    expired.Add(kv.Key);
            }
            for (int i = 0; i < expired.Count; i++)
                dict.Remove(expired[i]);
        }
    }
}
