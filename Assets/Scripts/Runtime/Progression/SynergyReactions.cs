using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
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
        public const float DefaultDoorWeldSeconds = 15f;
        public const float DefaultTurnstileShockSeconds = 15f;
        public const float SteamCloudDurationSeconds = 10f;
        public const float SteamCloudRadiusMeters = 5.5f;
        public const float HotCoffeeDurationSeconds = 14f;
        public const float ElectrifiedPuddleDurationSeconds = 6.5f;

        private static SynergyReactions _instance;
        public static SynergyReactions Instance => _instance;
        private GameStateManager _gameState;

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
            if (_gameState != null) _gameState.OnScreenChanged -= OnScreenChanged;
            _gameState = gameState;
            if (_gameState != null) _gameState.OnScreenChanged += OnScreenChanged;
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.MainMenu || screen == GameScreen.Victory)
                ClearWorldEffects();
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

            if (!IsTargetWetShocked(target) || !_wetCapturesThisThrow.Add(target.GetInstanceID())) return false;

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
                LocalizedTitle = LocalizationDB.T("СИНЕРГИЯ: МОКРЫЙ ПРОМПТ!", "SYNERGY: WET PROMPT!"),
                LocalizedDetail = LocalizationDB.T(
                    "Поимка в электро-луже: ×2 скорость Сачка и бонус Стиля!",
                    "Electrified puddle capture: 2x Net speed & Style bonus!")
            };
            EmitSynergy(payload);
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
            if (_pendingProjectile.HasValue && Time.time <= _pendingProjectile.Value.ExpireTime)
            {
                var p = _pendingProjectile.Value;
                _pendingProjectile = null;

                float synergyMult = GetSynergyDamageMultiplier();
                Vector3 dir = beltForward.sqrMagnitude > 0.001f ? beltForward.normalized : p.Direction;

                var result = new BuckleBoostResult
                {
                    Triggered = true,
                    BoostedWeapon = p.SourceWeapon,
                    BoostOrigin = beltOrigin,
                    BoostDirection = dir,
                    VelocityMultiplier = 2.20f,
                    DamageMultiplier = 1.45f * synergyMult,
                    BlastRadius = p.SourceWeapon == WeaponType.SawedOff ? 3.8f : 2.6f
                };

                var payload = new SynergyReactionEvent
                {
                    Type = SynergyType.BuckleBoost,
                    WorldPosition = beltOrigin,
                    Radius = result.BlastRadius,
                    BonusDamage = 45f * result.DamageMultiplier,
                    CaptureSpeedMultiplier = 1f,
                    StylePointsAwarded = 45f * GetStylePointsMultiplier(),
                    DurationSeconds = 0f,
                    LocalizedTitle = LocalizationDB.T("СИНЕРГИЯ: БУСТ ОТ ПРЯЖКИ!", "SYNERGY: BUCKLE BOOST!"),
                    LocalizedDetail = LocalizationDB.T(
                        "Удар Ремнём разогнал снаряд: ×2.2 скорость и ударная волна!",
                        "The belt turned your shot into a forward shockwave!")
                };
                EmitSynergy(payload);
                return result;
            }

            return new BuckleBoostResult { Triggered = false, VelocityMultiplier = 1f, DamageMultiplier = 1f };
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
                LocalizedTitle = LocalizationDB.T("СИНЕРГИЯ: КОФЕ В СЕРВЕРНУЮ!", "SYNERGY: COFFEE TO SERVER ROOM!"),
                LocalizedDetail = LocalizationDB.T(
                    "Паровое облако скрывает от турелей и камер СБ на 10 сек!",
                    "Steam cloud conceals you from SEC turrets and cameras for 10s!")
            };
            EmitSynergy(payload);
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
                LocalizedTitle = LocalizationDB.T("СИНЕРГИЯ: ПАЙКА ШЛЮЗА!", "SYNERGY: AIRLOCK WELDED!"),
                LocalizedDetail = LocalizationDB.T(
                    $"Дверь СБ заварена на {Mathf.RoundToInt(durationSeconds)} сек — подкрепления задержаны.",
                    $"SEC door welded shut for {Mathf.RoundToInt(durationSeconds)}s — reinforcements blocked.")
            };
            EmitSynergy(payload);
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
                LocalizedTitle = LocalizationDB.T("СИНЕРГИЯ: ТУРНИКЕТ ПОД ТОКОМ!", "SYNERGY: ELECTRIFIED TURNSTILE!"),
                LocalizedDetail = LocalizationDB.T(
                    $"Турникет бьёт охрану СБ током на {Mathf.RoundToInt(durationSeconds)} сек!",
                    $"Turnstile shocks passing SEC guards for {Mathf.RoundToInt(durationSeconds)}s!")
            };
            EmitSynergy(payload);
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

            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (z.Kind != SynergyZoneKind.AntiBugGasCloud) continue;
                if (Vector3.Distance(hitPosition, z.Position) > z.Radius + 1.0f) continue;

                z.Kind = SynergyZoneKind.IgnitedGasCloud;
                z.ConcealsFromSecurity = false;
                z.Radius *= 1.2f;
                z.RemainingSeconds = Mathf.Min(z.RemainingSeconds, 4.5f);
                z.DamagePerSecond = 40f * GetSynergyDamageMultiplier();

                var payload = new SynergyReactionEvent
                {
                    Type = SynergyType.AntiBugIgnition,
                    WorldPosition = z.Position,
                    Radius = z.Radius,
                    BonusDamage = 55f * GetSynergyDamageMultiplier(),
                    CaptureSpeedMultiplier = 1f,
                    StylePointsAwarded = 36f * GetStylePointsMultiplier(),
                    DurationSeconds = z.RemainingSeconds,
                    LocalizedTitle = LocalizationDB.T("СИНЕРГИЯ: ПОДЖОГ АНТИ-БАГА!", "SYNERGY: ANTI-BUG IGNITION!"),
                    LocalizedDetail = LocalizationDB.T(
                        "Очередь воспламенила газовое облако!",
                        "Gunfire ignited the Anti-Bug gas cloud!")
                };
                EmitSynergy(payload);
                return true;
            }
            return false;
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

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
