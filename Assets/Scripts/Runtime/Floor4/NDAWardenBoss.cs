using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed class NDAWardenBoss : MonoBehaviour, IDamageable
    {
        public Transform VisualRoot, UpperAnchor, GroundAnchor;
        public Transform EntranceLeft, EntranceRight;
        public float EntranceTravel = 1.65f;
        public Transform[] DroneAnchors = new Transform[4];
        public GameObject ProjectilePrefab;
        public float MaxHealth = 6600f, Health = 6600f, DroneMaxHealth = 650f;
        public bool Active { get; private set; }
        public bool Defeated { get; private set; }
        public float RemainingDroneHealth { get { float sum = 0; foreach (float hp in _droneHealth) sum += hp; return sum; } }
        public int Phase => RemainingDroneHealth > 0 ? 1 : Health > MaxHealth * .33f ? 2 : 3;
        public bool Grounded => Active && RemainingDroneHealth <= 0 && _landing <= 0;
        private (string language, int count, string text) _cameraHint;

        private string CameraHint()
        {
            int count = 0;
            foreach (float hp in _droneHealth) if (hp > 0) count++;
            string language = LocalizationDB.CurrentLanguage;
            if (_cameraHint.language != language || _cameraHint.count != count)
                _cameraHint = (language, count, LocalizationDB.FormatT("КАМЕРЫ ЩИТА: {0}/4. ПОДНИМИСЬ НА БАЛКОН И РАЗБЕЙ ИХ!", "SHIELD CAMERAS LEFT: {0}/4. DESTROY THEM FROM THE BALCONY!", count));
            return _cameraHint.text;
        }

        public string Hint => Phase == 1 ? CameraHint()
            : _landing > 0 ? LocalizationDB.T("КАМЕРЫ ОСЛЕПЛИ. ХРАНИТЕЛЬ СПУСКАЕТСЯ!", "CAMERAS BLINDED. THE WARDEN IS DESCENDING!")
            : Phase == 3 ? LocalizationDB.T("ПРОТОКОЛ ЛИКВИДАЦИИ! УКЛОНИСЬ ОТ РЫВКА И БЕЙ В ПАУЗЕ!", "PURGE PROTOCOL! DODGE THE CHARGE AND STRIKE DURING RECOVERY!")
            : LocalizationDB.T("ЩИТ СНЯТ. ПЕРЕПРЫГИВАЙ КРУГ, УХОДИ В СТОРОНУ ОТ РЫВКА!", "SHIELD DOWN. JUMP THE RING, SIDESTEP THE CHARGE!", "护盾已破。跳过冲击环，向侧面躲开冲锋！");
        private readonly float[] _droneHealth = new float[4];
        private readonly NDAWardenDrone[] _drones = new NDAWardenDrone[4];
        private Vector3 _home, _ground, _upper, _lockedAim, _landingFrom, _chargeDirection;
        private Quaternion _homeRotation;
        private Vector3 _visualRest, _entranceLeftRest, _entranceRightRest;
        private float _intro, _landing, _attack = 2f, _windup, _charge, _recovery, _elapsed;
        private int _attackIndex, _droneCursor;
        private readonly AttackWindupCue _cue = new();
        private readonly AttackWindupCue _cameraLock = new();
        private readonly AttackWindupCue _dashLeftRail = new();
        private readonly AttackWindupCue _dashRightRail = new();
        private readonly LineRenderer[] _droneShimmers = new LineRenderer[4];
        private LineRenderer _recoveryShimmer;
        private GameObject _attackWarning;
        private bool _lockedCharge;
        private int _lockedDrone = -1;
        private float _windupDuration;
        private const float SlamRadius = 5f, ChargeSpeed = 13f, ChargeSeconds = .6f, ChargeHitRadius = 1.7f;
        private const float VolleyWindup = 1.25f, VolleyCooldown = 1.8f;
        private const float SlamWindup = 1.15f, ChargeWindup = 1f;
        private const float LandingRecovery = 1.8f, ChargeRecovery = 2.2f;
        private bool _initialized;
        private bool _resumeDrones;
        private DepartmentBossPresentation _presentation;
        private WardenMotion _motion;
        private bool _settling;
        private string _introBannerText;
        private const float EntranceStep = .65f;
        private void Start() => Initialize();
        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true; _home = transform.position; _homeRotation = transform.rotation;
            if (VisualRoot)
            {
                _visualRest = VisualRoot.localPosition;
            }
            if (EntranceLeft) _entranceLeftRest = EntranceLeft.localPosition;
            if (EntranceRight) _entranceRightRest = EntranceRight.localPosition;
            _ground = GroundAnchor ? GroundAnchor.position : _home;
            _upper = UpperAnchor ? UpperAnchor.position : _home + new Vector3(0, 3.2f, -5f);
            DroneAnchors ??= Array.Empty<Transform>();
            for (int i = 0; i < 4; i++)
            {
                if (i >= DroneAnchors.Length || !DroneAnchors[i]) continue;
                var drone = DroneAnchors[i].GetComponent<NDAWardenDrone>();
                if (!drone) drone = DroneAnchors[i].gameObject.AddComponent<NDAWardenDrone>();
                drone.Bind(this, i);
                _drones[i] = drone;
                _droneHealth[i] = DroneMaxHealth;
                if (!DroneAnchors[i].GetComponentInChildren<Collider>()) { var c = DroneAnchors[i].gameObject.AddComponent<SphereCollider>(); c.radius = .55f; }
            }
            if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 3.2f; c.radius = .65f; c.center = Vector3.up * 1.6f; }
            // After a close charge the player is directly in front of the visor.
            // Tip away from them, not through their first-person camera.
            _presentation = new DepartmentBossPresentation(transform, VisualRoot, fallBack: true);
            if (VisualRoot) _motion = new WardenMotion(transform, VisualRoot);
            transform.position = _upper; _presentation.SetColliders(false); ParkEntrance();
        }
        public void BeginEncounter()
        {
            if (Active || Defeated) return;
            Initialize(); _motion?.Reset(); _presentation.Restore(); Active = true; _intro = 3; _attack = 2;
            transform.position = _upper; AnimateEntrance();
            if (RemainingDroneHealth <= 0f) BeginLanding();
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.BossFight);
            _introBannerText=LocalizationDB.T("ДОПУСК ОТОЗВАН. ХРАНИТЕЛЬ NDA АКТИВИРУЕТ ЧЕТЫРЕ КАМЕРЫ!\nПробел — пропустить. Esc — пауза.", "CLEARANCE REVOKED. THE NDA WARDEN IS ACTIVATING FOUR CAMERAS!\nSpace to skip. Esc to pause.", "权限已撤销。NDA 守卫正在启动四个摄像头！\n空格跳过，Esc 暂停。");
            GameStateManager.Instance?.RequestBanner(_introBannerText, _intro);
        }
        private void Update()
        {
            if (_resumeDrones)
            {
                _resumeDrones = false;
                if (Active) UpdateEntranceDrones(3f - _intro);
            }
            if (Defeated)
            {
                if (Time.deltaTime <= 0f) return;
                if (_settling) _motion.Settle(Time.deltaTime);
                else _presentation?.Tick(Time.deltaTime);
                return;
            }
            _motion?.Release();
            if (!Active || !GameStateManager.Instance || GameStateManager.Instance.CurrentScreen != GameScreen.Playing) return;
            float dt = Time.deltaTime; _elapsed += dt;
            if (_intro > 0) { _intro = Mathf.Max(0, _intro - dt); AnimateEntrance(); return; }
            if (_landing > 0)
            {
                _landing = Mathf.Max(0, _landing - dt);
                transform.position = Vector3.Lerp(_landingFrom, _ground, Mathf.SmoothStep(0, 1, 1 - _landing / 2f));
                if (_landing == 0)
                {
                    SetRecovery(LandingRecovery);
                    CombatJuiceVFX.Instance?.SpawnShockwaveRing(_ground + Vector3.up * .05f, 3f, .5f);
                }
                return;
            }
            var player = PlayerFPSController.Instance;
            if (!player) return;
            if (Phase == 1)
            {
                for (int i = 0; i < _drones.Length; i++)
                {
                    if (CanFireDrone(i) && !(_windup > 0 && i == _lockedDrone))
                        _drones[i].FlyPatrol(_elapsed, dt);
                }
            }
            Vector3 delta = player.transform.position - transform.position; delta.y = 0;
            if (_charge > 0)
            {
                float step = Mathf.Min(dt, _charge);
                _charge = Mathf.Max(0, _charge - dt);
                Floor2Movement.Move(transform, _chargeDirection * step * ChargeSpeed, .65f, 3.1f);
                if (Vector3.Distance(player.transform.position, transform.position) < ChargeHitRadius)
                {
                    player.TakeDamage(30f, transform.position); _charge = 0;
                }
                if (_charge <= 0f && Active) SetRecovery(ChargeRecovery);
                return;
            }
            if (_recovery > 0f)
            {
                // Hold the landing spot so the player can close in and punish the strike.
                SetRecovery(Mathf.Max(0f, _recovery - dt));
                return;
            }
            Vector3 facing = _windup > 0f && _lockedCharge ? _chargeDirection : delta;
            if (facing.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), dt * 3);
            if (Phase > 1 && _windup <= 0 && delta.magnitude > 3.8f)
            {
                Vector3 target = transform.position + delta.normalized * dt * (Phase == 3 ? 2.8f : 1.8f);
                target.x = Mathf.Clamp(target.x, _ground.x - 7, _ground.x + 7); target.z = Mathf.Clamp(target.z, _ground.z - 5, _ground.z + 7);
                Floor2Movement.Move(transform, target - transform.position, .65f, 3.1f);
            }
            if (_windup > 0)
            {
                _windup -= dt;
                if (_windup <= 0) Attack();
                return;
            }
            if ((_attack -= dt) > 0) return;
            int phase = Phase;
            _lockedAim = player.transform.position;
            bool chargeTurn = (phase == 2 && _attackIndex % 3 == 2) || (phase == 3 && _attackIndex % 2 == 0);
            _lockedCharge = chargeTurn && delta.sqrMagnitude > .01f;
            _lockedDrone = phase == 1 ? NextFiringDrone() : -1;
            if (phase == 1 && _lockedDrone < 0) return; // All surviving cameras are temporarily disabled.
            _windup = _windupDuration = phase == 1 ? VolleyWindup : _lockedCharge ? ChargeWindup : SlamWindup;
            _chargeDirection = Vector3.ProjectOnPlane(_lockedAim - transform.position, Vector3.up).normalized;
            string warning = phase == 1 ? LocalizationDB.T("КАМЕРЫ НАВОДЯТСЯ!", "CAMERAS LOCKING ON!") : _lockedCharge ? LocalizationDB.T("РЫВОК! В СТОРОНУ!", "CHARGE! DODGE!") : LocalizationDB.T("УДАР NDA! ПРЫГАЙ!", "NDA SLAM! JUMP!");
            Vector3 warningPosition = _lockedDrone >= 0 ? _drones[_lockedDrone].transform.position + Vector3.up : transform.position + Vector3.up * 3.7f;
            _attackWarning = CombatJuiceVFX.Instance?.SpawnHologramBubble(warningPosition, warning, _windup);
            StudioAudioSystem.Instance?.PlaySfx("boss_siren", .6f, phase == 3 ? 1.2f : .85f);
        }
        private bool CanFireDrone(int index) => index >= 0 && _droneHealth[index] > 0f &&
            _drones[index] && _drones[index].isActiveAndEnabled;
        private int NextFiringDrone()
        {
            for (int step = 0; step < _droneHealth.Length; step++)
            {
                int i = (_droneCursor + step) % _droneHealth.Length;
                if (CanFireDrone(i)) return i;
            }
            return -1;
        }
        private void LateUpdate()
        {
            if (Active && !Defeated && VisualRoot && VisualRoot.gameObject.activeInHierarchy)
            {
                float dt = GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing
                    ? Time.deltaTime : 0f;
                _motion?.Pose(dt, _intro, _landing, _ground, Grounded, _recovery,
                    _windup > 0 ? 1f - _windup / _windupDuration : -1f, _lockedCharge, _charge);
            }
            bool vulnerable = Active && !Defeated && _intro <= 0f;
            for (int i = 0; i < _drones.Length; i++)
                SetWeakpointShimmer(ref _droneShimmers[i], _drones[i] ? _drones[i].transform : null,
                    vulnerable && CanFireDrone(i), .55f, -.06f, _elapsed * 1.25f + i * .24f);
            SetWeakpointShimmer(ref _recoveryShimmer, transform, vulnerable && Grounded && _recovery > 0f,
                .76f, 1.55f, _elapsed * 2f);
            if (!Active || Defeated || _windup <= 0f) { HideWindupCues(); return; }
            float progress = 1f - _windup / _windupDuration;
            if (Phase == 1)
            {
                if (CanFireDrone(_lockedDrone))
                {
                    Vector3 origin = _drones[_lockedDrone].transform.position;
                    _cameraLock.RadiusAt(transform, origin, Mathf.Lerp(1.25f, .65f, progress), progress);
                    _cue.Aim(transform, origin, _lockedAim + Vector3.up, progress);
                }
                else { _cue.Hide(); _cameraLock.Hide(); }
            }
            else if (_lockedCharge)
            {
                Vector3 start = transform.position + Vector3.up * .09f;
                Vector3 travel = _chargeDirection * (ChargeSpeed * ChargeSeconds);
                Vector3 halfWidth = Vector3.Cross(Vector3.up, _chargeDirection) * ChargeHitRadius;
                _dashLeftRail.Aim(transform, start - halfWidth, start + travel - halfWidth, progress);
                _dashRightRail.Aim(transform, start + halfWidth, start + travel + halfWidth, progress);

                // The arrow advances down the locked lane, then holds bright at the tip before release.
                Vector3 arrowDepth = _chargeDirection * .85f;
                float sweep = Mathf.SmoothStep(0f, 1f, progress / .8f);
                Vector3 tip = start + Vector3.Lerp(arrowDepth, travel, sweep);
                float lockGlow = Mathf.InverseLerp(.6f, .8f, progress);
                _cue.Aim(transform, tip - arrowDepth - halfWidth, tip, lockGlow);
                _cameraLock.Aim(transform, tip, tip - arrowDepth + halfWidth, lockGlow);
            }
            else
            {
                _cue.Radius(transform, SlamRadius, progress);
                _cameraLock.Radius(transform, Mathf.Lerp(.7f, SlamRadius, progress), progress);
            }
        }
        private static void SetWeakpointShimmer(ref LineRenderer line, Transform target, bool visible,
            float radius, float height, float cycle)
        {
            if (!visible || !target)
            {
                if (line) line.enabled = false;
                return;
            }
            if (!line)
            {
                var band = new GameObject("Exposed weakpoint scan");
                band.layer = target.gameObject.layer;
                band.transform.SetParent(target, false);
                line = band.AddComponent<LineRenderer>();
                line.sharedMaterial = AttackWindupCue.Material;
                line.useWorldSpace = false;
                line.loop = true;
                line.receiveShadows = false;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.positionCount = 32;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float angle = 2f * Mathf.PI * i / line.positionCount;
                    line.SetPosition(i, radius * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
                }
            }
            float sweep = .5f - .5f * Mathf.Cos(cycle * 2f * Mathf.PI);
            float glint = sweep * sweep * sweep;
            line.enabled = true;
            line.transform.localPosition = Vector3.up * (height + (sweep - .5f) * radius * .55f);
            line.startWidth = line.endWidth = Mathf.Lerp(.022f, .065f, glint);
            line.startColor = line.endColor = Color.Lerp(new Color(.1f, .75f, 1f), Color.white, glint);
        }
        private void Attack()
        {
            _attackIndex++;
            if (Phase == 1)
            {
                // Shooting down the marked camera interrupts this volley; another cannot fire unannounced.
                if (CanFireDrone(_lockedDrone))
                {
                    Vector3 origin = _drones[_lockedDrone].transform.position;
                    Floor2Projectile.Launch(origin, _lockedAim + Vector3.up - origin, 12, 17, gameObject, ProjectilePrefab);
                    _droneCursor = (_lockedDrone + 1) % _droneHealth.Length;
                }
                _attack = VolleyCooldown;
            }
            else if (_lockedCharge)
            {
                _charge = ChargeSeconds;
                _attack = .7f;
            }
            else
            {
                bool purge = Phase == 3;
                SetRecovery(purge ? 1.35f : 1.65f);
                _attack = purge ? .7f : 1f;
                CombatJuiceVFX.Instance?.SpawnShockwaveRing(transform.position + Vector3.up * .08f, SlamRadius, .6f);
                var p = PlayerFPSController.Instance;
                if (p && p.IsGrounded && Vector3.Distance(p.transform.position, transform.position) < SlamRadius) p.TakeDamage(purge ? 27 : 22, transform.position);
            }
        }
        private void SetRecovery(float seconds)
        {
            if (seconds > 0f && _recovery <= 0f) _motion?.BeginRecovery(seconds);
            _recovery = seconds;
        }
        private void HideWindupCues()
        {
            _cue.Hide();
            _cameraLock.Hide();
            _dashLeftRail.Hide();
            _dashRightRail.Hide();
        }
        private void CancelWindup()
        {
            _windup = 0;
            _lockedDrone = -1;
            _lockedCharge = false;
            HideWindupCues();
            if (_attackWarning) Destroy(_attackWarning);
        }
        private static float GetBossDamageMultiplier()
        {
            var prog = WeaponProgressionState.EnsureInstance();
            var weapon = WeaponSystem.Instance != null ? WeaponSystem.Instance.EquippedWeapon : WeaponType.Belt;
            return Mathf.Max(1f, prog.GetAggregatedWeaponStats(weapon).BossAndSbDamageMultiplier);
        }
        public bool DamageDrone(int index, DamageInfo info)
        {
            if (!isActiveAndEnabled || !Active || Defeated || _intro > 0 || index < 0 || index >= _drones.Length ||
                !_drones[index] || _droneHealth[index] <= 0 || !float.IsFinite(info.Amount) || info.Amount <= 0f) return false;
            _droneHealth[index] = Mathf.Max(0, _droneHealth[index] - info.Amount * GetBossDamageMultiplier());
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 12, Color.cyan);
            if (_droneHealth[index] == 0)
            {
                CombatJuiceVFX.Instance?.SpawnExplosionBurst(_drones[index].transform.position, .55f);
                _drones[index].gameObject.SetActive(false);
                if (RemainingDroneHealth <= 0)
                {
                    BeginLanding();
                    GameStateManager.Instance?.RequestBanner(Hint, 3f);
                }
            }
            return true;
        }
        internal void InterruptDrone(int index)
        {
            if (_windup <= 0f || index != _lockedDrone) return;
            CancelWindup();
            _attack = VolleyCooldown;
        }
        internal void DetachDrone(NDAWardenDrone drone, int index)
        {
            if (index < 0 || index >= _drones.Length || !ReferenceEquals(_drones[index], drone)) return;
            _drones[index] = null;
            if (_droneHealth[index] <= 0f) return;
            _droneHealth[index] = 0f;
            if (Active && gameObject.scene.isLoaded && RemainingDroneHealth <= 0f) BeginLanding();
        }
        private void BeginLanding()
        {
            CancelWindup();
            _landingFrom = transform.position;
            _landing = 2f;
            _attackIndex = 0;
            _attack = .7f;
        }
        public bool ApplyDamage(DamageInfo info)
        {
            if (!isActiveAndEnabled || !Active || Defeated || _intro > 0 || !float.IsFinite(info.Amount) || info.Amount <= 0f) return false;
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 8, Grounded ? Color.yellow : Color.cyan);
            if (!Grounded) return false;
            // Landing, a spent charge, or a completed slam exposes the joints.
            float opening = _recovery > 0f ? 2.5f : 1f;
            int previousPhase = Phase;
            Health = Mathf.Max(0, Health - info.Amount * opening * GetBossDamageMultiplier());
            if (Health == 0)
            {
                Active = false; Defeated = true; _charge = 0; CancelWindup(); _presentation.PowerDown();
                _settling = _motion?.Fall(false) == true;
                Floor2Projectile.ClearFrom(gameObject);
                CombatJuiceVFX.Instance?.SpawnExplosionBurst(transform.position + Vector3.up * 1.5f, 1.4f);
                Floor4Director.Instance?.BossCompleted();
            }
            else if (previousPhase == 2 && Phase == 3)
            {
                // Cancel an unspent warning; a charge already underway keeps its locked course and recovery.
                CancelWindup();
                _attackIndex = 0;
                _attack = 1.5f;
                GameStateManager.Instance?.RequestBanner(Hint, _attack);
            }
            return true;
        }
        private void ParkEntrance()
        {
            if (VisualRoot) { VisualRoot.gameObject.SetActive(false); VisualRoot.localPosition = _visualRest + Vector3.back * EntranceStep; }
            SetEntranceDoors(0f);
            foreach (var anchor in DroneAnchors) if (anchor) anchor.gameObject.SetActive(false);
        }
        private void SetEntranceDoors(float open)
        {
            if (EntranceLeft) EntranceLeft.localPosition = _entranceLeftRest + Vector3.left * (EntranceTravel * open);
            if (EntranceRight) EntranceRight.localPosition = _entranceRightRest + Vector3.right * (EntranceTravel * open);
        }
        public float IntroRemaining => _intro;
        public void SkipEntrance()
        {
            if (!Active || Defeated || _intro <= 0) return;
            _intro = 0;
            AnimateEntrance();
        }
        private void AnimateEntrance()
        {
            float elapsed = 3f - _intro;
            SetEntranceDoors(Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .6f)));
            if (VisualRoot)
            {
                VisualRoot.gameObject.SetActive(elapsed >= .6f);
                float entered = Mathf.SmoothStep(0, 1, Mathf.Clamp01((elapsed - .6f) / 2f));
                VisualRoot.localPosition = _visualRest + Vector3.back * ((1f - entered) * EntranceStep);
            }
            UpdateEntranceDrones(elapsed);
            _presentation.SetColliders(_intro <= 0);
            if(_intro <= 0)ClearIntroBanner();
        }
        private void UpdateEntranceDrones(float elapsed)
        {
            for (int i = 0; i < _drones.Length; i++)
                if (_drones[i]) _drones[i].gameObject.SetActive(_droneHealth[i] > 0 && elapsed >= .6f + i * .35f);
        }
        private void ClearIntroBanner()
        {
            if(!string.IsNullOrEmpty(_introBannerText))HowToVibeCoder.UI.GameUIManager.Instance?.DismissBannerIfCurrent(_introBannerText);
            _introBannerText=null;
        }
        private void OnDisable()
        {
            if (!Defeated) _motion?.Release();
            CancelWindup();
            if (_recoveryShimmer) _recoveryShimmer.enabled = false;
            foreach (var line in _droneShimmers) if (line) line.enabled = false;
            ClearIntroBanner();
            if (Active)
            {
                Floor2Projectile.ClearFrom(gameObject);
                // Scene siblings need parking only if the hierarchy hasn't already hidden them.
                if (!gameObject.scene.isLoaded) return;
                _resumeDrones = true;
                foreach (var drone in _drones)
                    if (drone && drone.gameObject.activeInHierarchy) drone.gameObject.SetActive(false);
            }
        }
        public void ResetEncounter()
        {
            ClearIntroBanner();
            Initialize(); _motion?.Reset(); _presentation.Restore(); Active = Defeated = false; Health = MaxHealth;
            CancelWindup();
            _intro = _landing = _charge = _recovery = _elapsed = 0; _attack = 2; _attackIndex = _droneCursor = 0;
            foreach (var drone in _drones) if (drone) drone.ReturnToStation();
            transform.SetPositionAndRotation(_upper, _homeRotation); _presentation.SetColliders(false);
            for (int i = 0; i < _drones.Length; i++)
                _droneHealth[i] = _drones[i] ? DroneMaxHealth : 0f;
            ParkEntrance();
            Floor2Projectile.ClearFrom(gameObject); StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
        }
        [Serializable] public sealed class Snapshot { public bool Active, Defeated; public float Health, MaxHealth, Landing, Intro, Recovery; public float[] DroneHealth; public Vector3 Position, LandingFrom; public Quaternion Rotation; }
        public Snapshot CaptureState() => new Snapshot { Active = Active, Defeated = Defeated, Health = Health, MaxHealth = MaxHealth, Landing = _landing, Intro = _intro, Recovery = _recovery, DroneHealth = (float[])_droneHealth.Clone(), Position = transform.position, Rotation = transform.rotation, LandingFrom = _landingFrom };
        private static Vector3 RestoreArenaPosition(Vector3 position, Vector3 fallback, DepartmentArenaLock arena)
        {
            if (float.IsNaN(position.sqrMagnitude) || float.IsInfinity(position.sqrMagnitude)) return fallback;
            if (arena && arena.Contains(fallback)) return arena.Contains(position) ? position : fallback;
            return position == Vector3.zero ? fallback : position;
        }
        public void RestoreState(Snapshot saved)
        {
            if (saved == null)
            {
                if (Active || Defeated) ResetEncounter();
                return;
            }
            ClearIntroBanner();
            Floor2Projectile.ClearFrom(gameObject);
            Initialize(); _motion?.Reset(); _presentation.Restore(); Active = saved.Active && !saved.Defeated; Defeated = saved.Defeated;
            if (float.IsFinite(saved.MaxHealth) && saved.MaxHealth > 0f) MaxHealth = saved.MaxHealth;
            else if (float.IsFinite(saved.Health)) MaxHealth = Mathf.Max(MaxHealth, saved.Health);
            Health = float.IsNaN(saved.Health) ? MaxHealth : Mathf.Clamp(saved.Health, 0, MaxHealth);
            CancelWindup();
            _elapsed = 0;
            _attackIndex = _droneCursor = 0;
            foreach (var drone in _drones) if (drone) drone.ReturnToStation();
            for (int i = 0; i < 4; i++)
            {
                float hp = Active && saved.DroneHealth != null && i < saved.DroneHealth.Length ? saved.DroneHealth[i] : DroneMaxHealth;
                if (float.IsNaN(hp)) hp = DroneMaxHealth;
                _droneHealth[i] = _drones[i] && !Defeated ? Mathf.Clamp(hp, 0f, DroneMaxHealth) : 0f;
                if (_drones[i]) _drones[i].gameObject.SetActive(Active && _droneHealth[i] > 0f);
            }
            var arena = Floor4Director.Instance ? Floor4Director.Instance.Arena : null;
            _landing = float.IsNaN(saved.Landing) ? 0f : Mathf.Clamp(saved.Landing, 0f, 2f);
            _landingFrom = RestoreArenaPosition(saved.LandingFrom, _upper, arena);
            Vector3 fallback = RemainingDroneHealth > 0f ? _upper : _ground;
            if (_landing > 0f)
                fallback = Vector3.Lerp(_landingFrom, _ground, Mathf.SmoothStep(0f, 1f, 1f - _landing / 2f));
            float rotationLength = Quaternion.Dot(saved.Rotation, saved.Rotation);
            Quaternion rotation = rotationLength > 1e-8f && !float.IsInfinity(rotationLength) ? saved.Rotation.normalized : _homeRotation;
            transform.SetPositionAndRotation(RestoreArenaPosition(saved.Position, fallback, arena), rotation);
            _attack = 2; _intro = float.IsFinite(saved.Intro) ? Mathf.Clamp(saved.Intro, 0, 3) : 0f; _windup = _charge = _recovery = 0;
            if (Active && _landing <= 0f && RemainingDroneHealth <= 0f && transform.position == _upper && _upper != _ground)
                BeginLanding();
            if (Defeated) { SetEntranceDoors(1f); _presentation.PowerDown(true); _settling = _motion?.Fall(true) == true; }
            else if (!Active) { transform.position = _upper; _presentation.SetColliders(false); ParkEntrance(); }
            else if (_intro > 0) AnimateEntrance();
            else
            {
                SetEntranceDoors(1f);
                if (VisualRoot) VisualRoot.localPosition = _visualRest;
                if (Grounded && float.IsFinite(saved.Recovery))
                {
                    _recovery = Mathf.Clamp(saved.Recovery, 0f, ChargeRecovery);
                    _motion?.BeginRecovery(_recovery > LandingRecovery ? ChargeRecovery : LandingRecovery);
                }
            }
        }
    }
}
