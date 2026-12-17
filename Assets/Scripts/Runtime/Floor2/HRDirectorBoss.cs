using System;
using System.Collections.Generic;
using System.Linq;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;
using ScreenFace = HowToVibeCoder.Floor2.HRDirectorMonitor.Screen;

namespace HowToVibeCoder.Floor2
{
    public sealed class HRDirectorBoss : MonoBehaviour, IDamageable
    {
        public const float MonitorMaxHealth = 900f;
        private const float CeilingParkHeight = 5.1f;
        private const float BeamRange = 30f;
        private const int MaxSalvoShots = 4;
        public Transform VisualRoot, FrontCamera, CeilingHatch;
        public Transform[] MonitorAnchors = new Transform[3];
        public GameObject ProjectilePrefab;
        public float MaxHealth = 5400f, Health = 5400f;
        public float[] MonitorHealth = { MonitorMaxHealth, MonitorMaxHealth, MonitorMaxHealth };
        public bool Active { get; private set; }
        public bool Defeated { get; private set; }
        public int Phase => MonitorsRemaining >= 3 ? 1 : MonitorsRemaining == 2 ? 2 : 3;
        public int MonitorsRemaining => MonitorHealth.Count(value => value > 0);
        public bool CoreExposed => MonitorsRemaining == 0;
        public string Hint => CoreExposed
            ? LocalizationDB.T("КРЕСЛО НА ПОЛУ! БЕЙ В КОРПУС МАКСА!", "CHAIR GROUNDED! HIT MAX'S BODY!")
            : LocalizationDB.FormatT("СБЕЙ МОНИТОРЫ-КРЫЛЬЯ: {0}/3. ЛАМПА ОСЛАБЛЯЕТ ЗАЩИТУ.", "BREAK THE MONITOR WINGS: {0}/3. RING LIGHTS WEAKEN THEM.", 3 - MonitorsRemaining);
        private float _intro, _attackTimer, _windup, _flash, _hintTime;
        private Vector3 _center, _visualRest, _hatchRest;
        private readonly Ray[] _shotPaths = new Ray[MaxSalvoShots];
        private readonly LineRenderer[] _tellLines = new LineRenderer[MaxSalvoShots];
        private int ShotCount => _lockedLaserAttack ? 1 : _salvoPhase + 1;
        private float _windupDuration;
        private bool _lockedLaserAttack;
        private readonly HRDirectorMonitor[] _wings = new HRDirectorMonitor[3];
        private readonly Dictionary<ScreenFace, Texture2D> _screenFaces = new();
        private int _firingWing = -1;
        private int _salvoPhase;
        private Collider _bodyCollider;
        private int _attackIndex;
        private bool _initialized;
        private DepartmentBossPresentation _presentation;
        private DirectorSeat _seat;
        private Light _phaseGlow;
        private MaterialPropertyBlock _auraBlock;
        private string _introBannerText;
        private void Start() => Initialize();
        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true; _center = transform.position;
            if (VisualRoot) _visualRest = VisualRoot.localPosition;
            if (CeilingHatch) _hatchRest = CeilingHatch.localPosition;
            if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 2.4f; c.radius = .65f; c.center = Vector3.up * 1.2f; }
            _bodyCollider = GetComponent<Collider>();
            for (int i = 0; MonitorAnchors != null && i < Mathf.Min(_wings.Length, MonitorAnchors.Length); i++)
            {
                var anchor = MonitorAnchors[i];
                if (!anchor) continue;
                var monitor = anchor.GetComponent<HRDirectorMonitor>() ?? anchor.gameObject.AddComponent<HRDirectorMonitor>();
                _wings[i] = monitor;
                monitor.Bind(this, i);
                if (!anchor.GetComponent<Collider>()) { var col = anchor.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(.82f, .56f, .2f); }
            }
            for (int i = 0; i < _tellLines.Length; i++)
            {
                var cue = new GameObject(i == 0 ? "F2_LaserPointer" : $"F2_SalvoLane_{i}");
                cue.transform.SetParent(transform, false);
                var line = cue.AddComponent<LineRenderer>();
                line.sharedMaterial = AttackWindupCue.Material;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = 2;
                line.enabled = false;
                _tellLines[i] = line;
            }
            if (VisualRoot)
            {
                var glow = new GameObject("Max hover underglow");
                glow.transform.SetParent(VisualRoot, false);
                glow.transform.localPosition = Vector3.up * .32f;
                _phaseGlow = glow.AddComponent<Light>();
                _phaseGlow.type = LightType.Point;
                _phaseGlow.shadows = LightShadows.None;
                _phaseGlow.enabled = false;
                _auraBlock = new MaterialPropertyBlock();
            }
            _seat = DirectorSeat.Mount(VisualRoot);
            _presentation = new DepartmentBossPresentation(transform, VisualRoot);
            RestoreMonitors(MonitorHealth);
            if (CeilingHatch && !Active && !Defeated) Park();
        }
        public void BeginEncounter()
        {
            if (Active || Defeated) return;
            Initialize(); _presentation.Restore(); _seat?.Reset(); Active = true; _intro = 3.2f; _attackTimer = 1.8f;
            ApplyPhaseAura();
            UpdateWingPoses(0f);
            AnimateEntrance();
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.BossFight);
            _introBannerText=LocalizationDB.T("МАКС: ПОЧЕМУ ТАСКА НЕ В ДЖИРЕ?! СБЕЙ ТРИ МОНИТОРА-КРЫЛА!", "MAX: WHY ISN'T THE TASK IN JIRA?! BREAK HIS THREE MONITOR WINGS!");
            GameStateManager.Instance?.RequestBanner(_introBannerText, _intro);
        }
        private void ApplyPhaseAura()
        {
            if (!_phaseGlow) return;
            int wings = MonitorsRemaining;
            Color tint = wings switch
            {
                3 => new Color(.18f, .8f, 1f),
                2 => new Color(1f, .58f, .12f),
                1 => new Color(1f, .16f, .06f),
                _ => Color.black
            };
            // The pool contracts with each lost wing; the grounded chair has no hover power.
            _seat?.SetRing(tint, wings > 0);
            _phaseGlow.color = tint;
            _phaseGlow.range = 1.2f + .7f * wings;
            _phaseGlow.intensity = .8f + .4f * wings;
            _phaseGlow.enabled = wings > 0;
            foreach (var renderer in VisualRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var material = slots[i];
                    if (!material || !material.name.StartsWith("Warm white diffuser", StringComparison.Ordinal)) continue;
                    string emission = material.HasProperty("emissiveFactor") ? "emissiveFactor" : "_EmissionColor";
                    if (!material.HasProperty(emission)) continue;
                    renderer.GetPropertyBlock(_auraBlock, i);
                    _auraBlock.SetColor(emission, tint * 2f);
                    renderer.SetPropertyBlock(_auraBlock, i);
                }
            }
        }

        private void Update()
        {
            if (Defeated) { _presentation?.Tick(Time.deltaTime); _seat?.Roll(Time.deltaTime); return; }
            var gsm = GameStateManager.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.Playing || !Active || Defeated) return;
            float dt = Time.deltaTime;
            _hintTime -= dt; _flash = Mathf.Max(0, _flash - dt);
            if (_intro > 0)
            {
                _intro = Mathf.Max(0, _intro - dt);
                AnimateEntrance();
                UpdateWingPoses(dt);
                return;
            }
            var player = PlayerFPSController.Instance;
            if (!player) return;
            // Hold the firing position through the tell so a sidestep actually clears the beam.
            if (_windup <= 0f)
            {
                bool grounded = CoreExposed;
                Vector3 delta = player.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(delta), dt * (_flash > 0 ? .4f : 2f));
                if (!grounded && _flash <= 0f)
                {
                    Vector3 target = _center + new Vector3(Mathf.Sin(Time.time * .4f) * 4f, 0, Mathf.Cos(Time.time * .4f) * 2.5f);
                    Floor2Movement.Move(transform, Vector3.ClampMagnitude(target - transform.position, dt * 2.5f), .8f, 2.5f);
                }
                if (VisualRoot)
                    VisualRoot.localPosition = _visualRest + Vector3.up * (grounded ? -.18f : .12f + Mathf.Sin(Time.time * 2f) * .06f);
            }
            if (CoreExposed) _seat?.Settle(dt);
            else _seat?.Float(dt);
            if (_windup > 0)
            {
                _windup -= dt;
                if (_windup <= 0) FireAttack();
                else UpdateTellIntensity();
            }
            else if ((_attackTimer -= dt) <= 0)
            {
                _salvoPhase = Phase;
                _firingWing = NextFiringWing();
                _lockedLaserAttack = _salvoPhase >= 2 && _attackIndex % 2 == 1;
                // Later spreads come faster; the instant-hit beam always gives extra warning.
                _windupDuration = 1.15f - .15f * (_salvoPhase - 1);
                if (_lockedLaserAttack) _windupDuration += .4f;
                _windup = _windupDuration;
                LockShotPaths(player.transform);
                if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("solder_zap", .55f, 1.4f);
                if (_salvoPhase == 3 && _lockedLaserAttack)
                    GameStateManager.Instance.RequestBanner(LocalizationDB.T("СОЗВОН НА 40 МИНУТ! УЙДИ С ЛУЧА!", "FORTY-MINUTE CALL! LEAVE THE LASER!"), 1.5f);
            }
            UpdateWingPoses(dt);
        }

        private void UpdateWingPoses(float dt)
        {
            float charge = _windup > 0f ? 1f - _windup / _windupDuration : 0f;
            for (int i = 0; i < _wings.Length; i++)
            {
                if (!_wings[i] || MonitorHealth[i] <= 0f) continue;
                bool firing = _windup > 0f && i == _firingWing;
                var face = i == 1 ? ScreenFace.Appraising : ScreenFace.Board;
                if (_flash > 0f) face = ScreenFace.Dazzled;
                if (firing) face = _lockedLaserAttack ? ScreenFace.Beam : ScreenFace.Salvo;
                _wings[i].Pose(MonitorHealth[i] / MonitorMaxHealth, firing ? charge : 0f, _flash > 0f, dt, face);
            }
        }

        internal Texture2D FaceTexture(ScreenFace face)
        {
            if (!_screenFaces.TryGetValue(face, out var texture))
            {
                texture = HRDirectorMonitor.DrawFace(face);
                _screenFaces.Add(face, texture);
            }
            return texture;
        }

        private void OnDestroy()
        {
            foreach (var face in _screenFaces.Values)
            {
                if (Application.isPlaying) Destroy(face);
                else DestroyImmediate(face);
            }
        }
        private int NextFiringWing()
        {
            for (int step = 0; step < _wings.Length; step++)
            {
                int i = (_attackIndex + step) % _wings.Length;
                if (_wings[i] && MonitorHealth[i] > 0f) return i;
            }
            return -1;
        }

        private Vector3 AttackOrigin => _firingWing >= 0 ? _wings[_firingWing].transform.position :
            FrontCamera ? FrontCamera.position : transform.position + Vector3.up * 1.9f;

        private void LockShotPaths(Transform player)
        {
            Vector3 origin = AttackOrigin;
            Vector3 toAim = player.position + Vector3.up - origin;
            Vector3 direction = toAim.normalized;
            float range = _lockedLaserAttack ? BeamRange : toAim.magnitude;
            for (int i = 0; i < ShotCount; i++)
            {
                float offset = _lockedLaserAttack ? 0f : i - _salvoPhase * .5f;
                var ray = new Ray(origin + transform.right * (offset * .3f), Quaternion.Euler(0, offset * 6f, 0) * direction);
                _shotPaths[i] = ray;
                // Show the lane past the player's current body, but not through solid cover.
                var blocker = FirstShotHit(ray, range, player);
                var line = _tellLines[i];
                line.SetPosition(0, ray.origin);
                line.SetPosition(1, blocker.collider ? blocker.point : ray.GetPoint(range));
                line.enabled = true;
            }
            UpdateTellIntensity();
        }

        private RaycastHit FirstShotHit(Ray ray, float range, Transform ignorePlayer = null)
        {
            RaycastHit nearest = default;
            foreach (var hit in Physics.RaycastAll(ray, range, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = hit.collider.transform;
                if (target.IsChildOf(transform) || (ignorePlayer && target.IsChildOf(ignorePlayer))) continue;
                if (!nearest.collider || hit.distance < nearest.distance) nearest = hit;
            }
            return nearest;
        }

        private void UpdateTellIntensity()
        {
            float progress = Mathf.Clamp01(1f - _windup / _windupDuration);
            Color start = _lockedLaserAttack ? new Color(1f, .12f, .05f) : new Color(1f, .52f, .08f);
            Color tint = Color.Lerp(start, new Color(1f, .8f, .45f), progress);
            float width = Mathf.Lerp(.026f, _lockedLaserAttack ? .108f : .057f, progress);
            for (int i = 0; i < ShotCount; i++)
            {
                var line = _tellLines[i];
                line.startColor = line.endColor = tint;
                line.startWidth = width;
                line.endWidth = width * .75f;
            }
        }

        private void FireAttack()
        {
            if (_firingWing >= 0) _wings[_firingWing].Recoil();
            CancelWindup();
            _attackIndex++;
            _attackTimer = CoreExposed ? 3f : 2.8f - .55f * (_salvoPhase - 1);
            if (_lockedLaserAttack) _attackTimer += .65f;
            if (_lockedLaserAttack)
            {
                var ray = _shotPaths[0];
                var hit = FirstShotHit(ray, BeamRange);
                if (hit.collider)
                {
                    var player = hit.collider.GetComponentInParent<PlayerFPSController>();
                    if (player)
                    {
                        player.TakeDamage(14f, ray.origin);
                        if (_salvoPhase == 3) (player.GetComponent<Floor2PlayerDebuff>() ?? player.gameObject.AddComponent<Floor2PlayerDebuff>()).Slow(2.5f);
                    }
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(hit.point, hit.normal, 10, new Color(1f, .2f, .05f));
                }
                CombatJuiceVFX.Instance?.SpawnBulletTracer(ray.origin, hit.collider ? hit.point : ray.GetPoint(BeamRange), .055f, .16f);
            }
            else
                for (int i = 0; i < ShotCount; i++)
                    Floor2Projectile.Launch(_shotPaths[i].origin, _shotPaths[i].direction, 12f, 13f, gameObject, ProjectilePrefab);
        }
        private void AnimateEntrance()
        {
            float elapsed = 3.2f - _intro;
            float descent = Mathf.Clamp01((elapsed - .5f) / 2.2f);
            if (VisualRoot)
            {
                VisualRoot.gameObject.SetActive(!CeilingHatch || elapsed >= .5f);
                float travel = CeilingHatch ? CeilingParkHeight : 2.2f;
                VisualRoot.localPosition = _visualRest + Vector3.up * ((1 - descent) * travel);
                _seat?.Lower(elapsed, travel, _visualRest.y);
            }
            if (CeilingHatch)
            {
                float open = elapsed < .5f ? Mathf.SmoothStep(0, 1, elapsed / .5f) : elapsed < 2.7f ? 1 : Mathf.SmoothStep(1, 0, (elapsed - 2.7f) / .5f);
                CeilingHatch.localPosition = _hatchRest + Vector3.right * (open * 4.5f);
            }
            if (_bodyCollider) _bodyCollider.enabled = _intro <= 0;
            if (_intro <= 0) ClearIntroBanner();
        }
        public void Flash(float duration)
        {
            if (!Active || Defeated) return;
            float bonus = Floor2Director.Instance && Floor2Director.Instance.CatRecruited ? 1.5f : 1f;
            _flash = Mathf.Max(_flash, duration * bonus); CancelWindup();
            UpdateWingPoses(0f);
            _attackTimer = Mathf.Max(_attackTimer, 2f);
            GameStateManager.Instance?.RequestBanner(LocalizationDB.T("ЛАМПА ПЕРЕГРУЖЕНА! МОНИТОРЫ УЯЗВИМЫ!", "CAMERA OVEREXPOSED! MONITORS VULNERABLE!"), 2f);
        }
        private void CancelWindup()
        {
            _windup = 0f;
            _firingWing = -1;
            foreach (var line in _tellLines)
                if (line) line.enabled = false;
        }
        private static float GetBossDamageMultiplier()
        {
            var prog = WeaponProgressionState.EnsureInstance();
            var weapon = WeaponSystem.Instance != null ? WeaponSystem.Instance.EquippedWeapon : WeaponType.Belt;
            return Mathf.Max(1f, prog.GetAggregatedWeaponStats(weapon).BossAndSbDamageMultiplier);
        }
        public bool DamageMonitor(int index, DamageInfo info)
        {
            if (!Active || Defeated || _intro > 0 || index < 0 || index >= 3 || MonitorHealth[index] <= 0) return false;
            MonitorHealth[index] = Mathf.Max(0, MonitorHealth[index] - info.Amount * (_flash > 0 ? 1.8f : 1f) * GetBossDamageMultiplier());
            if (_wings[index]) _wings[index].Recoil();
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 12, Color.cyan);
            if (MonitorHealth[index] == 0)
            {
                if (_wings[index]) _wings[index].gameObject.SetActive(false);
                ApplyPhaseAura();
                StudioAudioSystem.Instance?.PlaySfx("glass_break", .85f);
                PlayerFPSController.Instance?.AddCameraShake(.18f);
                PlayerFPSController.Instance?.TriggerHitstop(.04f);
                GameStateManager.Instance?.RequestBanner(Hint, 3f);
                if (_windup > 0 && _firingWing == index)
                {
                    CancelWindup();
                    _attackTimer = 1.25f;
                }
                if (CoreExposed)
                {
                    _seat?.Touchdown();
                    CancelWindup(); _attackTimer = 4f;
                    GameStateManager.Instance.CoffeeCharges = GameStateManager.Instance.MaxCoffeeCharges;
                    CombatJuiceVFX.Instance?.SpawnShockwaveRing(transform.position, 4f, .5f);
                }
            }
            return true;
        }
        public bool ApplyDamage(DamageInfo info)
        {
            if (!Active || Defeated || _intro > 0) return false;
            if (!CoreExposed)
            {
                if (_hintTime <= 0) { _hintTime = 3f; GameStateManager.Instance?.RequestBanner(Hint, 2.5f); }
                CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 6, Color.cyan);
                return false;
            }
            Health = Mathf.Max(0, Health - info.Amount * GetBossDamageMultiplier());
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 7, new Color(1f, .6f, .25f));
            if (Health <= 0)
            {
                Defeated = true; Active = false; CancelWindup();
                Floor2Projectile.ClearFrom(gameObject);
                _seat?.Tip();
                _presentation.PowerDown();
                Floor2Director.Instance?.BossCompleted();
            }
            return true;
        }
        private void Park()
        {
            if (VisualRoot) { VisualRoot.localPosition = _visualRest + Vector3.up * CeilingParkHeight; VisualRoot.gameObject.SetActive(false); }
            _presentation.SetColliders(false);
        }
        private void ClearIntroBanner()
        {
            if(!string.IsNullOrEmpty(_introBannerText))HowToVibeCoder.UI.GameUIManager.Instance?.DismissBannerIfCurrent(_introBannerText);
            _introBannerText=null;
        }
        private void OnEnable()
        {
            if (!Active) return;
            ApplyPhaseAura();
            UpdateWingPoses(0f);
        }
        private void OnDisable()
        {
            _seat?.SetRing(Color.black, false);
            if (_phaseGlow) _phaseGlow.enabled = false;
            if (Active)
            {
                Floor2Projectile.ClearFrom(gameObject);
                foreach (var wing in _wings)
                    if (wing) wing.ResetPose();
            }
            CancelWindup();
            ClearIntroBanner();
        }
        public void ResetEncounter()
        {
            ClearIntroBanner();
            Initialize(); _presentation.Restore(); _seat?.Reset();
            Active = false; Defeated = false; Health = MaxHealth;
            RestoreMonitors(null);
            _intro = 0;
            ResetAttackState();
            transform.position = _center;
            if (VisualRoot) VisualRoot.localPosition = _visualRest + (CeilingHatch ? Vector3.up * CeilingParkHeight : Vector3.zero);
            if (CeilingHatch) CeilingHatch.localPosition = _hatchRest;
            if (CeilingHatch) Park();
            else if (_bodyCollider) _bodyCollider.enabled = true;
            Floor2Projectile.ClearFrom(gameObject);
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
        }
        private void ResetAttackState()
        {
            CancelWindup();
            _attackIndex = 0;
            _hintTime = _flash = 0f;
            foreach (var wing in _wings)
                if (wing) wing.ResetPose();
        }
        private void RestoreMonitors(float[] savedHealth)
        {
            if (MonitorHealth == null || MonitorHealth.Length != _wings.Length)
                MonitorHealth = new float[_wings.Length];
            for (int i = 0; i < _wings.Length; i++)
            {
                var wing = _wings[i];
                // An unbound hit target must not keep the body permanently shielded.
                if (!wing) { MonitorHealth[i] = 0f; continue; }
                float health = savedHealth != null && i < savedHealth.Length ? savedHealth[i] : MonitorMaxHealth;
                MonitorHealth[i] = float.IsNaN(health) ? MonitorMaxHealth : Mathf.Clamp(health, 0f, MonitorMaxHealth);
                wing.gameObject.SetActive(MonitorHealth[i] > 0f);
                if (MonitorHealth[i] > 0f && MonitorHealth[i] < MonitorMaxHealth)
                    wing.Pose(MonitorHealth[i] / MonitorMaxHealth, 0f, false, 0f, ScreenFace.Board);
            }
        }
        [Serializable] public sealed class Snapshot { public bool Active, Defeated; public float Health, Intro; public float[] Monitors; public Vector3 Position; public Quaternion Rotation; }
        public Snapshot CaptureState() => new Snapshot { Active = Active, Defeated = Defeated, Health = Health, Intro = _intro, Monitors = (float[])MonitorHealth.Clone(), Position = transform.position, Rotation = transform.rotation };
        public void RestoreState(Snapshot saved)
        {
            if (saved == null)
            {
                if (Active || Defeated) ResetEncounter();
                return;
            }
            ClearIntroBanner();
            Floor2Projectile.ClearFrom(gameObject);
            float? previousSeat = Active && !Defeated && _intro <= 0f ? _seat?.Height : null;
            Initialize(); _presentation.Restore(); _seat?.Reset(); Active = saved.Active && !saved.Defeated; Defeated = saved.Defeated; Health = Mathf.Clamp(saved.Health, 0, MaxHealth);
            ResetAttackState();
            RestoreMonitors(saved.Monitors);
            if (Active) { ApplyPhaseAura(); UpdateWingPoses(0f); }
            // Only the visual changes height. A missing legacy position must not strand Max outside the gates.
            Vector3 position = saved.Position;
            position.y = _center.y;
            var arena = Floor2Director.Instance ? Floor2Director.Instance.Arena : null;
            if (!float.IsFinite(position.sqrMagnitude) || (arena && arena.Contains(_center) && !arena.Contains(position)))
                position = _center;
            var rotation = float.IsFinite(Quaternion.Dot(saved.Rotation, saved.Rotation)) ? saved.Rotation.normalized : transform.rotation;
            transform.SetPositionAndRotation(position, rotation);
            _attackTimer = 2f;
            _intro = Mathf.Clamp(saved.Intro, 0, 3.2f);
            if (Defeated) { _intro = 0; if (CeilingHatch) CeilingHatch.localPosition = _hatchRest; _presentation.PowerDown(true); _seat?.Roll(0); }
            else if (_intro > 0) AnimateEntrance();
            else { bool parked = CeilingHatch && !Active && !Defeated; if (VisualRoot) VisualRoot.localPosition = _visualRest + (parked ? Vector3.up * CeilingParkHeight : Vector3.zero); if (CeilingHatch) CeilingHatch.localPosition = _hatchRest; if (_bodyCollider) _bodyCollider.enabled = !parked; if (parked) Park(); }
            if (Active && _intro <= 0 && CoreExposed)
            {
                if (previousSeat.HasValue) _seat?.Touchdown(previousSeat.Value);
                _seat?.Settle(0);
            }
            else if (Active && _intro <= 0) _seat?.CatchFromRest(previousSeat);
        }
    }
}
