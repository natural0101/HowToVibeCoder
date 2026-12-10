using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class MinerLeviathanBoss : MonoBehaviour, IDamageable
    {
        public Transform VisualRoot, CoreAnchor, ShaftCover;
        public DepartmentShaftHatch ShaftHatch;
        public Transform[] CableTips = new Transform[4];
        public GameObject ProjectilePrefab;
        public Renderer CoreRenderer;
        public float MaxHealth = 6000f, Health = 6000f, Heat;
        public bool Active { get; private set; }
        public bool Defeated { get; private set; }
        public bool CoreExposed => Active && _frozen > 0f;
        internal float RackWarmth => Active && !CoreExposed ? Mathf.InverseLerp(40f, VentHeat, Heat) : 0f;
        public int Phase => Health > MaxHealth * .66f ? 1 : Health > MaxHealth * .33f ? 2 : 3;
        public string Hint => CoreExposed ? LocalizationDB.T("БРОНЯ ЗАМЁРЗЛА! БЕЙ В СИНЕЕ ЯДРО!", "ARMOR FROZEN! STRIKE THE BLUE CORE!")
            : Heat >= VentHeat ? LocalizationDB.T("КУЛЕРЫ КРАСНЫЕ! ОТКРОЙ КРИОКЛАПАН!", "FANS ARE RED! OPEN A CRYO VALVE!")
            : LocalizationDB.FormatT("ПЕРЕГРЕВ {0:0}%. УКЛОНЯЙСЯ ОТ КАБЕЛЕЙ И ЖДИ КРАСНЫХ КУЛЕРОВ.", "HEAT {0:0}%. DODGE CABLES AND WAIT FOR RED FANS.", Heat);
        private float _frozen, _intro, _attack = 2f, _windup;
        private int _attackIndex;
        private BossGroundWarning _sweepCue;
        private static readonly Color SweepAmber = new Color(1f, .38f, .05f);
        private readonly AttackWindupCue[] _surgeLanes = { new(), new(), new(), new(), new() };
        private GameObject _combatNotice;
        private const float WindupSeconds = 1.15f, SweepRadius = 9f;
        private const float VentHeat = 75f, CryoOpening = 11f, ThawWarning = 2f;
        private readonly List<(Light light, Color restColor)> _rackLights = new();
        private float _displayedRackWarmth;
        private const float PhaseShiftSeconds = 1.35f;
        private static readonly Color PhaseCyan = new Color(.05f, .85f, 1f);
        private static readonly Color PhaseViolet = new Color(.68f, .12f, .98f);
        private static readonly Color PhaseCrimson = new Color(1f, .025f, .085f);
        private Light _phaseLight;
        private Color _phaseShiftFrom;
        private float _phaseShiftRemaining;
        private Vector3 _center, _visualRest, _lockedAim, _surgeRight, _coverRest;
        private Quaternion _homeRotation;
        private bool _initialized;
        private MaterialPropertyBlock _coreBlock;
        private int _coreMaterialIndex = -1;
        private DepartmentBossPresentation _presentation;
        private string _introBannerText;
        private const float ParkDepth = 3.7f;
        private void Start() => Initialize();
        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true; _center = transform.position;
            _homeRotation = transform.rotation;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.gameObject.scene == gameObject.scene && light.name == "RackAisleFill")
                    _rackLights.Add((light, light.color));
            if (VisualRoot) _visualRest = VisualRoot.localPosition;
            if (ShaftCover) _coverRest = ShaftCover.localPosition;
            if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 3.4f; c.radius = 1.15f; c.center = Vector3.up * 1.7f; }
            if (CoreAnchor)
            {
                var weakpoint = CoreAnchor.GetComponent<MinerLeviathanCore>();
                if (!weakpoint) weakpoint = CoreAnchor.gameObject.AddComponent<MinerLeviathanCore>();
                weakpoint.Owner = this;
                if (!CoreAnchor.GetComponent<Collider>()) { var c = CoreAnchor.gameObject.AddComponent<SphereCollider>(); c.radius = .65f; }
            }
            _coreBlock = new MaterialPropertyBlock();
            if (CoreRenderer)
            {
                var materials = CoreRenderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].name.IndexOf("Reactor ceramic channels", StringComparison.OrdinalIgnoreCase) >= 0)
                    { _coreMaterialIndex = i; break; }
            }
            // Side-light the shell and the floor, away from the core's blue vulnerability signal.
            _phaseLight = new GameObject("Leviathan chassis spill").AddComponent<Light>();
            _phaseLight.transform.SetParent(VisualRoot ? VisualRoot : transform, false);
            _phaseLight.transform.localPosition = new Vector3(-1.45f, 2.45f, -.8f);
            _phaseLight.type = LightType.Point;
            _phaseLight.shadows = LightShadows.None;
            _phaseLight.enabled = false;
            _presentation = new DepartmentBossPresentation(transform, VisualRoot);
            if (!Active && !Defeated) Park();
        }
        public void BeginEncounter()
        {
            if (!isActiveAndEnabled || Active || Defeated) return;
            Initialize(); _presentation.Restore(); Active = true; _intro = 3.4f; Heat = 0;
            RefreshPhaseLight();
            Park();
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.BossFight);
            _introBannerText=LocalizationDB.T("ОХЛАЖДЕНИЕ ОТКЛЮЧЕНО. МАЙНЕР-ЛЕВИАФАН ПОДНИМАЕТСЯ ИЗ ШАХТЫ!\nПробел — пропустить. Esc — пауза.", "COOLING OFFLINE. THE MINER LEVIATHAN IS RISING FROM THE SHAFT!\nSpace to skip. Esc to pause.", "冷却已关闭。矿工利维坦正从竖井升起！\n空格跳过，Esc 暂停。");
            GameStateManager.Instance?.RequestBanner(_introBannerText, _intro);
        }
        private void Update()
        {
            if (Defeated) { _presentation?.Tick(Time.deltaTime); return; }
            if (!Active || !GameStateManager.Instance || GameStateManager.Instance.CurrentScreen != GameScreen.Playing) return;
            float dt = Time.deltaTime;
            if (_phaseShiftRemaining > 0f)
            {
                _phaseShiftRemaining = Mathf.Max(0f, _phaseShiftRemaining - dt);
                RefreshPhaseLight();
            }
            if (_intro > 0)
            {
                _intro = Mathf.Max(0, _intro - dt);
                AnimateEntrance();
                return;
            }
            _frozen = Mathf.Max(0, _frozen - dt);
            if (!CoreExposed) Heat = Mathf.Min(100f, Heat + dt * (5.5f + Phase));
            if (CoreExposed) return;
            var player = PlayerFPSController.Instance;
            if (!player) return;
            // Plant the boss from the first warning frame until impact: neither the
            // sweep boundary nor the origin of the volley should chase a dodge.
            if (_windup > 0)
            {
                _windup -= dt;
                if (_windup <= 0) Attack();
                return;
            }
            Vector3 delta = player.transform.position - transform.position; delta.y = 0;
            if (delta.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(delta), dt * 1.5f);
            if (delta.magnitude > 7f)
            {
                Vector3 target = transform.position + delta.normalized * dt * 1.3f;
                target.x = Mathf.Clamp(target.x, _center.x - 6, _center.x + 6); target.z = Mathf.Clamp(target.z, _center.z - 5, _center.z + 4);
                Floor2Movement.Move(transform, target - transform.position, 1.1f, 3.2f);
            }
            if ((_attack -= dt) <= 0)
            {
                _lockedAim = player.transform.position + Vector3.up;
                Vector3 side = Vector3.Cross(Vector3.up, _lockedAim - SurgeOrigin);
                _surgeRight = side.sqrMagnitude > .0001f ? side.normalized : transform.right;
                _windup = WindupSeconds;
                _combatNotice = CombatJuiceVFX.Instance?.SpawnHologramBubble(transform.position + Vector3.up * 3.5f,
                    _attackIndex % 2 == 0 ? LocalizationDB.T("КАБЕЛИ! ПРЫГАЙ!", "CABLE SWEEP! JUMP!") : LocalizationDB.T("СКАЧОК НАПРЯЖЕНИЯ! В СТОРОНУ!", "POWER SURGE! DODGE!"), WindupSeconds);
                StudioAudioSystem.Instance?.PlaySfx("boss_siren", .6f, .7f);
            }
        }
        private void LateUpdate()
        {
            SetRackWarmth(RackWarmth);
            if (!Active || Defeated || _intro > 0f) return;
            float progress = Mathf.Clamp01(1f - _windup / WindupSeconds);
            bool sweep = _attackIndex % 2 == 0;
            UpdateCoreGlow(progress, sweep);
            if (_windup <= 0f) return;
            if (sweep)
            {
                _sweepCue ??= BossGroundWarning.Create(transform, SweepAmber);
                _sweepCue.Show(transform.position, SweepRadius, progress);
            }
            else
                for (int i = 0; i < SurgeCount; i++)
                    _surgeLanes[i].Aim(transform, SurgeOrigin, SurgeTarget(i), progress);
        }
        private void UpdateCoreGlow(float progress, bool sweep)
        {
            if (!CoreRenderer) return;
            Color emission = new Color(Heat * .06f, .05f, .01f);
            if (CoreExposed)
                emission = new Color(.05f, 4f, 8f) * Mathf.Lerp(.4f, 1f, Mathf.Clamp01(_frozen / ThawWarning));
            else if (_windup > 0f)
            {
                // The reactor is visible from inside the sweep; reserve cyan for exposed armor.
                Color start = sweep ? SweepAmber : new Color(1f, .12f, .44f);
                Color end = sweep ? new Color(1f, .82f, .35f) : new Color(1f, .58f, .8f);
                emission = Color.Lerp(start, end, progress) * Mathf.Lerp(3f, 7f, progress);
            }
            _coreBlock.SetColor("_EmissionColor", emission);
            _coreBlock.SetColor("emissiveFactor", emission);
            if (_coreMaterialIndex >= 0) CoreRenderer.SetPropertyBlock(_coreBlock, _coreMaterialIndex);
            else CoreRenderer.SetPropertyBlock(_coreBlock);
        }
        private void RefreshPhaseLight()
        {
            if (!_phaseLight) return;
            _phaseLight.enabled = isActiveAndEnabled && Active && !Defeated;
            if (!_phaseLight.enabled) return;

            var target = Phase == 1 ? PhaseCyan : Phase == 2 ? PhaseViolet : PhaseCrimson;
            float t = Mathf.Clamp01(1f - _phaseShiftRemaining / PhaseShiftSeconds);
            float swell = 4f * t * (1f - t);
            _phaseLight.color = Color.Lerp(_phaseShiftFrom, target, Mathf.SmoothStep(0f, 1f, t));
            _phaseLight.intensity = 3f + Phase + 14f * swell;
            _phaseLight.range = 5f + 3.5f * swell;
        }
        private void SetRackWarmth(float warmth)
        {
            if (Mathf.Approximately(warmth, _displayedRackWarmth)) return;
            _displayedRackWarmth = warmth;
            // Warm the spill from the racks without washing out their red throttle indicators.
            foreach (var (light, restColor) in _rackLights)
                if (light) light.color = Color.Lerp(restColor, new Color(1f, .48f, .22f), .55f * warmth);
        }
        private Vector3 SurgeOrigin => CoreAnchor ? CoreAnchor.position : transform.position + Vector3.up * 2f;
        private int SurgeCount => 2 + Phase;
        private Vector3 SurgeTarget(int lane) => _lockedAim + _surgeRight * ((lane - (SurgeCount - 1) * .5f) * .8f);
        private void HideWindup()
        {
            _sweepCue?.Hide();
            foreach (var lane in _surgeLanes) lane.Hide();
            ClearCombatNotice();
        }
        private void ClearCombatNotice()
        {
            if (_combatNotice)
            {
                _combatNotice.SetActive(false);
                Destroy(_combatNotice);
            }
            _combatNotice = null;
        }
        private void Attack()
        {
            HideWindup();
            // A lethal sweep calls ResetEncounter synchronously through TakeDamage.
            _attack = Phase == 3 ? 2.2f : 3f;
            var player = PlayerFPSController.Instance;
            if (_attackIndex++ % 2 == 0)
            {
                CombatJuiceVFX.Instance?.SpawnShockwaveRing(transform.position + Vector3.up * .08f, SweepRadius, .7f);
                if (player && player.IsGrounded && Vector3.Distance(player.transform.position, transform.position) < SweepRadius)
                    player.TakeDamage(18f + Phase * 2f, transform.position);
            }
            else
            {
                Vector3 origin = SurgeOrigin;
                for (int i = 0; i < SurgeCount; i++)
                    Floor2Projectile.Launch(origin, SurgeTarget(i) - origin, 11f, 16f, gameObject, ProjectilePrefab);
            }
        }
        public bool VentCryo(Vector3 valvePosition)
        {
            if (!isActiveAndEnabled || !Active || Defeated || _intro > 0 || Heat < VentHeat || CoreExposed) return false;
            // Timing the valve to interrupt a telegraphed attack earns an extra windup's worth of hits.
            _frozen = CryoOpening + (_windup > 0f ? WindupSeconds : 0f);
            Heat = 0; _windup = 0; _attack = 2.5f;
            HideWindup();
            Vector3 core = CoreAnchor ? CoreAnchor.position : transform.position + Vector3.up * 1.7f;
            VolumetricLightningVFX.SpawnArc(valvePosition + Vector3.up, core, .8f, .16f, 3);
            CombatJuiceVFX.Instance?.SpawnWaterSplash(core, Vector3.up);
            StudioAudioSystem.Instance?.PlaySfx("water_splash", 1f, .65f);
            GameStateManager.Instance?.RequestBanner(Hint, 3f);
            return true;
        }
        public bool ApplyDamage(DamageInfo info) => ReceiveDamage(info, 1f);
        public bool DamageCore(DamageInfo info) => ReceiveDamage(info, 3f);
        private static float GetBossDamageMultiplier()
        {
            var prog = WeaponProgressionState.EnsureInstance();
            var weapon = WeaponSystem.Instance != null ? WeaponSystem.Instance.EquippedWeapon : WeaponType.Belt;
            return Mathf.Max(1f, prog.GetAggregatedWeaponStats(weapon).BossAndSbDamageMultiplier);
        }
        private bool ReceiveDamage(DamageInfo info, float multiplier)
        {
            if (!isActiveAndEnabled || !Active || Defeated || _intro > 0 || !float.IsFinite(info.Amount) || info.Amount < 0f) return false;
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 8, CoreExposed ? Color.cyan : new Color(1f, .4f, .05f));
            if (!CoreExposed) return false;
            int previousPhase = Phase;
            Health = Mathf.Max(0, Health - info.Amount * multiplier * GetBossDamageMultiplier());
            if (Health == 0)
            {
                Active = false; Defeated = true; _frozen = 0f;
                _phaseShiftRemaining = 0f;
                RefreshPhaseLight();
                HideWindup();
                _presentation.PowerDown();
                Floor2Projectile.ClearFrom(gameObject);
                CombatJuiceVFX.Instance?.SpawnExplosionBurst(transform.position + Vector3.up, 1.5f);
                Floor3Director.Instance?.BossCompleted();
            }
            else if (Phase != previousPhase)
            {
                _phaseShiftFrom = _phaseLight.color;
                _phaseShiftRemaining = PhaseShiftSeconds;
                RefreshPhaseLight();
                ClearCombatNotice();
                string phaseText = LocalizationDB.FormatT("ФАЗА {0}", "PHASE {0}", Phase);
                _combatNotice = CombatJuiceVFX.Instance?.SpawnHologramBubble(SurgeOrigin + Vector3.up * 1.5f, phaseText, 1.3f);
            }
            return true;
        }
        public float IntroRemaining => isActiveAndEnabled ? _intro : 0f;
        public void SkipEntrance()
        {
            if (!Active || Defeated || IntroRemaining <= 0f) return;
            _intro = 0;
            AnimateEntrance();
        }
        private void AnimateEntrance()
        {
                float elapsed = 3.4f - _intro;
                if (VisualRoot) { VisualRoot.gameObject.SetActive(elapsed >= .65f); VisualRoot.localPosition = _visualRest - Vector3.up * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - .65f) / 2.1f))) * ParkDepth; }
                if (_intro <= 0) { _presentation.SetColliders(true); ClearIntroBanner(); }
                float open = elapsed < .65f ? Mathf.SmoothStep(0, 1, elapsed / .65f) : elapsed < 2.75f ? 1f : Mathf.SmoothStep(1, 0, (elapsed - 2.75f) / .65f);
                if(ShaftHatch)ShaftHatch.SetOpen(open);
                else if (ShaftCover)
                {
                    ShaftCover.localPosition = _coverRest + Vector3.right * (open * 8f);
                }
        }
        private void Park()
        {
            if (VisualRoot) { VisualRoot.localPosition = _visualRest - Vector3.up * ParkDepth; VisualRoot.gameObject.SetActive(false); }
            _presentation.SetColliders(false);
            if(ShaftHatch)ShaftHatch.SetOpen(0);
        }
        private void ClearIntroBanner()
        {
            if(!string.IsNullOrEmpty(_introBannerText))HowToVibeCoder.UI.GameUIManager.Instance?.DismissBannerIfCurrent(_introBannerText);
            _introBannerText=null;
        }
        private void OnEnable() => RefreshPhaseLight();
        private void OnDisable()
        {
            if (Active) Floor2Projectile.ClearFrom(gameObject);
            _phaseShiftRemaining = 0f;
            if (_phaseLight) _phaseLight.enabled = false;
            SetRackWarmth(0f);
            _windup = 0f;
            HideWindup();
            ClearIntroBanner();
        }
        public void ResetEncounter()
        {
            ClearIntroBanner();
            Initialize(); _presentation.Restore();
            Active = false; Defeated = false; Health = MaxHealth; Heat = _frozen = _windup = _intro = 0; _attack = 2f;
            _phaseShiftRemaining = 0f;
            RefreshPhaseLight();
            _attackIndex = 0; HideWindup();
            transform.SetPositionAndRotation(_center, _homeRotation); Park();
            if (ShaftCover) ShaftCover.localPosition = _coverRest;
            Floor2Projectile.ClearFrom(gameObject);
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
        }
        [Serializable] public sealed class Snapshot { public bool Active, Defeated; public float MaxHealth, Health, Heat, Frozen, Intro; public int AttackIndex; public Vector3 Position; public Quaternion Rotation; }
        public Snapshot CaptureState() => new Snapshot { Active = Active, Defeated = Defeated, MaxHealth = MaxHealth, Health = Health, Heat = Heat, Frozen = _frozen, Intro = _intro, AttackIndex = _attackIndex, Position = transform.position, Rotation = transform.rotation };
        public void RestoreState(Snapshot saved)
        {
            if (saved == null)
            {
                if (Active || Defeated) ResetEncounter();
                return;
            }
            ClearIntroBanner();
            Floor2Projectile.ClearFrom(gameObject);
            Initialize(); _presentation.Restore(); Active = saved.Active && !saved.Defeated; Defeated = saved.Defeated;
            if (float.IsFinite(saved.MaxHealth) && saved.MaxHealth > 0f) MaxHealth = saved.MaxHealth;
            // Legacy snapshots did not record the scaled maximum. Keep at least the surviving HP.
            else if (Active && float.IsFinite(saved.Health)) MaxHealth = Mathf.Max(MaxHealth, saved.Health);
            Health = Defeated ? 0f : float.IsFinite(saved.Health) ? Mathf.Clamp(saved.Health, 0f, MaxHealth) : MaxHealth;
            _phaseShiftRemaining = 0f;
            RefreshPhaseLight();
            Heat = Active && float.IsFinite(saved.Heat) ? Mathf.Clamp(saved.Heat, 0f, 100f) : 0f;
            _frozen = Active && float.IsFinite(saved.Frozen) ? Mathf.Clamp(saved.Frozen, 0f, CryoOpening + WindupSeconds) : 0f;
            // Only the visual descends into the shaft. Never restore the combat body outside the sealed arena.
            Vector3 position = saved.Position;
            position.y = _center.y;
            var arena = Floor3Director.Instance ? Floor3Director.Instance.Arena : null;
            if (!float.IsFinite(position.sqrMagnitude) || (arena && arena.Contains(_center) && !arena.Contains(position))) position = _center;
            float rotationLengthSq = Quaternion.Dot(saved.Rotation, saved.Rotation);
            var rotation = float.IsFinite(rotationLengthSq) && rotationLengthSq > 1e-8f ? saved.Rotation.normalized : _homeRotation;
            transform.SetPositionAndRotation(position, rotation);
            _attack = 2f; _windup = 0f;
            _intro = Active && float.IsFinite(saved.Intro) ? Mathf.Clamp(saved.Intro, 0f, 3.4f) : 0f;
            _attackIndex = saved.AttackIndex; HideWindup();
            if (VisualRoot) VisualRoot.localPosition = _visualRest;
            if (ShaftCover) ShaftCover.localPosition = _coverRest;
            if(ShaftHatch)ShaftHatch.SetOpen(0);
            if (Defeated) _presentation.PowerDown(true);
            else if (!Active) Park();
            else if (_intro > 0) { _presentation.SetColliders(false); AnimateEntrance(); }
        }
    }
}
