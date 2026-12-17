using HowToVibeCoder.Entities;
using System;
using System.Collections;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HowToVibeCoder.Player
{
    /// <summary>
    /// Smooth Unity 6 FPS Controller:
    /// - CharacterController WASD, Sprint, Crouch, Jump, Gravity
    /// - Smooth MouseLook with configurable sensitivity & recoil spring
    /// - Procedural walk/sprint head bob, landing dip, camera trauma shake, real Time.timeScale hitstop, directional hit arc
    /// - Center-screen [E] interaction raycast + [H] Coffee, [F] Drop Coder, [G] Wi-Fi Bait, [C] CO2, [P] Pager.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerFPSController : MonoBehaviour
    {
        public static PlayerFPSController Instance { get; private set; }

        [Header("References")]
        public Camera PlayerCamera;
        public Transform CameraPivot;

        [Header("Movement")]
        public float WalkSpeed = 3.4f;
        public float SprintSpeed = 6.4f;
        public float CrouchSpeed = 2.0f;
        public float JumpHeight = 1.25f;
        public float Gravity = -22f;
        public float StandHeight = 1.82f;
        public float CrouchHeight = 1.18f;
        public float StandEyeY = 1.66f;
        public float CrouchEyeY = 1.02f;

        [Header("Look & Feel")]
        public float MouseSensitivity = 2.0f;
        public float FieldOfView = 74f;
        public float InteractDistance = 3.6f;

        [Header("Vitals")]
        public float MaxHealth = 100f;
        public float Health = 100f;
        public float MaxStamina = 100f;
        public float Stamina = 100f;

        public IInteractable CurrentInteractable { get; private set; }
        public string CurrentPromptText { get; private set; } = string.Empty;
        public float LastDamageAngleDeg { get; private set; }
        public float DamageIndicatorAlpha { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool ReviewForceCrouch { get; set; }
        public bool IsSprinting { get; private set; }
        public float HorizontalSpeed { get; private set; }
        private VibeCoderNPC _passingHire;
        public bool IsGrounded => _cc != null && _cc.isGrounded;
        public float CurrentYaw => transform.eulerAngles.y;
        public float CurrentPitch => _pitch;

        // Viral Co-op state (Downed / Revive / Shoulder Carry)
        public bool IsDowned { get; private set; }
        public float DownedBleedoutTimer { get; private set; }
        public RemotePartnerAvatar CarriedPartner { get; private set; }

        private const float DownedEyeY = 0.62f;
        private const float DownedCapsuleHeight = 0.92f;
        private const float DownedCrawlSpeed = 1.4f;
        private const float DownedBleedoutDuration = EconomyProgressionConfig.CoopDownedWindowSeconds;
        private float TargetCapsuleHeight => IsDowned ? DownedCapsuleHeight : (IsCrouching ? CrouchHeight : StandHeight);
        private float TargetEyeY
        {
            get
            {
                if (IsDowned) return DownedEyeY;
                if (!IsCrouching) return StandEyeY;
                float clearance = Mathf.InverseLerp(DownedCapsuleHeight, CrouchHeight, _cc.height);
                return Mathf.Lerp(DownedEyeY, CrouchEyeY, clearance);
            }
        }

        private const float Co2CooldownSeconds = 12f;
        public float PagerCooldownRemaining => _pagerCooldown;
        public float Co2CooldownRemaining => _co2Cooldown;

        public void RestoreEquipmentCooldowns(float pager, float co2)
        {
            // The longest legal pager duration is twice the base with passive modifiers.
            _pagerCooldown = float.IsFinite(pager) ? Mathf.Clamp(pager, 0f, EconomyProgressionConfig.PagerCooldownSeconds * 2f) : 0f;
            _co2Cooldown = float.IsFinite(co2) ? Mathf.Clamp(co2, 0f, Co2CooldownSeconds) : 0f;
        }

        public float ReviveHoldProgress => Mathf.Clamp01(_reviveHoldTimer / EconomyProgressionConfig.CoopReviveHoldSeconds);

        private const float ImpulseDecayRate = 6.5f;
        private Vector3 _externalImpulseVel;
        private float _comedyRollTilt;
        private float _carryPartnerSyncTimer;
        private float _emoteCooldown;
        private bool _carriedByRemotePartner;
        private Vector3 _remoteCarrierShoulderPos;

        private CharacterController _cc;
        private float _authoredStep;
        private Collider[] _headroomHits = new Collider[16];
        private float _pushSpeed;
        private float _pitch;
        private float _verticalVel;
        private float _jumpBufferedUntil = float.NegativeInfinity;
        private float _groundGraceUntil = float.NegativeInfinity;
        private float _bobPhase;
        private float _bobAmplitude;
        private float _strafeRoll;
        private float _currentEyeY;
        private float _eyeVelocity;
        private float _airTime;
        private float _landDipOffset;
        private float _landDipVelocity;

        // Recoil spring, camera shake, FOV kick & real Time.timeScale hitstop
        private const float HitstopTimeScale = 0.06f;
        private const float ImpactShakeSeconds = 0.065f;
        private float _impactShakeUntil;
        private Vector2 _recoilOffset;
        private Vector2 _recoilVelocity;
        private float _shakeTrauma;
        private float _fovKick;
        private Coroutine _hitstopRoutine;
        private float _damageSlowTimer;
        private readonly float _damageSlowDuration = 0.25f;
        private bool _sprintExhausted;
        private bool _wasSprinting;
        private const float SprintResumeDelay = 0.10f;
        private float _sprintResumeAt;
        private float _staticDashCooldown;
        private float _baseMaxHealth = 100f;
        private float _baseMaxStamina = 100f;
        private float _co2Cooldown;
        private float _pagerCooldown;
        private float _reviveHoldTimer;
        private RemotePartnerAvatar _revivingPartner;
        private bool _revivePromptHeld;
        private const float PromptRefreshSeconds = 0.08f;
        private float _nextPromptRefresh;
        private string _promptLanguage;
        private GameObject _deployedBaitProp;
        private Light _baitLight;
        public bool DamageSlowed => _damageSlowTimer > 0;
        // Start on Ground Floor (Y=-3.80m) inside the wrecked street entry hall — climb the tech stairs up to Floor 1!
        public static readonly Vector3 LobbyRespawn = new Vector3(-8.40f, -3.75f, -2.00f);
        public static readonly Vector3 Floor1FoyerPoint = new Vector3(-2.10f, 0.05f, 1.85f);
        public static readonly Vector3 ReceptionRecovery = new Vector3(0f, .08f, 8f);

        public void TeleportToEntranceSpawn()
        {
            var floor2 = HowToVibeCoder.Floor2.Floor2Director.Instance;
            var upperFloor = CampaignProgress.Active;
            Relocate(upperFloor?.RespawnPosition ?? (floor2 ? floor2.EntryPosition : LobbyRespawn),
                upperFloor != null || floor2 ? 180f : 90f, 0f);
        }

        public void RestoreSavedPose(Vector3 position, float yaw, float pitch, float health, float stamina)
        {
            IsDowned = false;
            Health = Mathf.Clamp(health, 1f, MaxHealth);
            Stamina = Mathf.Clamp(stamina, 0f, MaxStamina);
            Relocate(position, yaw, pitch);
        }

        private void Relocate(Vector3 position, float yaw, float pitch)
        {
            CancelHitstop();
            ResetLocomotion();
            ClearInteraction();
            _sprintExhausted = false;
            _damageSlowTimer = 0f;
            DamageIndicatorAlpha = 0f;
            _recoilOffset = _recoilVelocity = Vector2.zero;
            _shakeTrauma = _fovKick = _comedyRollTilt = 0f;

            if (_cc != null)
            {
                _cc.enabled = false;
                IsCrouching = !IsDowned && (ReviewForceCrouch || ExpansionBlockedAt(position, CrouchHeight, StandHeight));
                _cc.height = IsCrouching && ExpansionBlockedAt(position, DownedCapsuleHeight, CrouchHeight)
                    ? DownedCapsuleHeight : TargetCapsuleHeight;
                _cc.center = Vector3.up * (_cc.height * 0.5f);
            }
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (_cc != null) _cc.enabled = true;

            _pitch = Mathf.Clamp(pitch, -82f, 82f);
            _currentEyeY = TargetEyeY;
            _eyeVelocity = 0f;
            if (CameraPivot != null)
            {
                CameraPivot.localPosition = Vector3.up * _currentEyeY;
                CameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
            if (PlayerCamera != null)
            {
                PlayerCamera.transform.localRotation = Quaternion.identity;
                PlayerCamera.fieldOfView = FieldOfView;
            }
            if (TryGetComponent<WeaponSystem>(out var weapon)) weapon.ResetTransientState();
            Physics.SyncTransforms();
        }

        public event Action<float> OnPlayerDamaged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _cc = GetComponent<CharacterController>();
            _authoredStep = _cc.stepOffset;
            _currentEyeY = StandEyeY;
            _baseMaxHealth = MaxHealth;
            _baseMaxStamina = MaxStamina;

            // Corrupt/old prefs must never produce a degenerate camera projection or
            // unusable mouse input. Fall back in memory; keep the user's stored values.
            MouseSensitivity = PlayerLookPreferences.ReadSensitivity();
            FieldOfView = PlayerLookPreferences.ReadFov();

            if (CameraPivot == null)
            {
                var pivotGo = new GameObject("CameraPivot");
                pivotGo.transform.SetParent(transform, false);
                pivotGo.transform.localPosition = new Vector3(0f, StandEyeY, 0f);
                CameraPivot = pivotGo.transform;
            }
            if (PlayerCamera == null)
            {
                PlayerCamera = GetComponentInChildren<Camera>();
            }
        }

        private void Start()
        {
            if (PlayerCamera != null)
            {
                PlayerCamera.fieldOfView = FieldOfView;
            }
        }

        private void OnDisable()
        {
            CancelHitstop();
            ClearGameplayInput();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;

            if (DeveloperConsoleController.IsOpen)
            {
                ClearGameplayInput();
                return;
            }

            if (gsm.CurrentScreen == GameScreen.Knockout)
            {
                ClearGameplayInput();
                // Keep the medical report readable until an explicit recovery action.
                if (gsm.ScreenChangedFrame != Time.frameCount && GameInput.GetKeyDown(KeyCode.Space))
                    RecoverFromKnockout();
                return;
            }
            if (gsm.ScreenChangedFrame != Time.frameCount
                && !HowToVibeCoder.Floor2.VibeCodePromptSystem.IsModalOpen
                && HowToVibeCoder.Floor2.VibeCodePromptSystem.ClosedFrame != Time.frameCount
                && GameInput.GetKeyDown(KeyCode.Escape))
            {
                if (gsm.CurrentScreen == GameScreen.Playing)
                {
                    ClearGameplayInput();
                    CancelHitstop();
                    gsm.SetScreen(GameScreen.Pause);
                    return;
                }
                if (gsm.CurrentScreen == GameScreen.Pause)
                {
                    gsm.SetScreen(GameScreen.Playing);
                    return;
                }
            }

            if (gsm.CurrentScreen != GameScreen.Playing)
            {
                ClearGameplayInput();
                return;
            }

            float dt = Time.deltaTime;
            _co2Cooldown = Mathf.Max(0f, _co2Cooldown - dt);
            _pagerCooldown = Mathf.Max(0f, _pagerCooldown - dt);
            _emoteCooldown = Mathf.Max(0f, _emoteCooldown - dt);
            _staticDashCooldown = Mathf.Max(0f, _staticDashCooldown - dt);
            DamageIndicatorAlpha = Mathf.Max(0f, DamageIndicatorAlpha - dt * 1.45f);

            if (IsDowned)
            {
                DownedBleedoutTimer = Mathf.Max(0f, DownedBleedoutTimer - dt);
                if (DownedBleedoutTimer <= 0f)
                {
                    IsDowned = false;
                    _carriedByRemotePartner = false;
                    SteamProximityVoice.Instance?.SetLocalKnockedOut(false);
                    LanCoopSession.Instance?.NotifyLocalDowned(false);
                    TriggerKnockout(gsm);
                    return;
                }
            }

            if (HowToVibeCoder.Floor2.VibeCodePromptSystem.IsModalOpen)
            {
                SyncPassiveVitals(gsm.GetActivePassiveStats());
                ClearGameplayInput();
                return;
            }

            SampleSlipInput(gsm);
            HandleMouseLook(dt);
            HandleMovement(dt);
            if (DeveloperConsoleController.GodModeEnabled)
            {
                Health = MaxHealth;
                Stamina = MaxStamina;
            }
            HandleCameraEffects(dt);
            HandleInteractionRaycast();
            HandleCarriedPartner(dt, gsm);
            if (!DeveloperConsoleController.NoclipEnabled) HandleUtilityHotkeys(gsm);
            UpdateDeployedBaitVisual(gsm);
        }

        private void LateUpdate()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;
            UpdateCarriedCoderShoulderPose(gsm);
        }

        /// <summary>
        /// Places any carried VibeCoder cleanly on the player's RIGHT SHOULDER (fireman's carry):
        /// shifted right &amp; below eye line with torso/legs draped back-right behind the shoulder
        /// so legs NEVER poke across the center of the camera and forward vision stays 100% clear.
        /// </summary>
        private void UpdateCarriedCoderShoulderPose(GameStateManager gsm)
        {
            if (gsm.CarriedCoder == null) return;
            Transform carriedTf = gsm.CarriedCoder.transform;
            if (carriedTf == null) return;

            Quaternion yawRot = Quaternion.Euler(0f, CurrentYaw, 0f);
            Vector3 right = yawRot * Vector3.right;
            Vector3 forward = yawRot * Vector3.forward;

            float moveWeight = Mathf.Clamp01(HorizontalSpeed / Mathf.Max(0.1f, WalkSpeed));
            float bobY = Mathf.Sin(_bobPhase) * 0.026f * moveWeight + Mathf.Sin(Time.time * 2.1f) * 0.006f;
            float bobRoll = Mathf.Cos(_bobPhase * 0.5f) * 2.4f * moveWeight;

            if (gsm.CarriedCoder is VibeCoderNPC hire && hire.LocalHirePose)
            {
                Vector3 shoulder = transform.position + right * .56f - forward * .155f +
                    Vector3.up * (_currentEyeY - .25f + bobY);
                hire.PlaceOnShoulder(shoulder, yawRot, bobRoll);
                return;
            }

            // Right-shoulder fireman's carry anchor: far right (+0.62m), slightly ahead of shoulder (+0.16m),
            // and well below eye level (1.00m vs 1.66m eye); pitched back (-112 deg) so body & legs drape
            // cleanly over the right shoulder toward the back — ZERO limbs in front of the face!
            float shoulderY = _currentEyeY - 0.64f + bobY;
            carriedTf.position = transform.position + right * 0.62f + forward * 0.16f + Vector3.up * shoulderY;
            carriedTf.rotation = yawRot * Quaternion.Euler(-112f, 18f, -14f + bobRoll);

            if (gsm.CarriedCoder is VibeCoderNPC npc && npc.VisualRoot != null)
            {
                npc.VisualRoot.localPosition = Vector3.zero;
                npc.VisualRoot.localRotation = Quaternion.identity;
                npc.VisualRoot.localScale = Vector3.one * 0.48f;
            }
        }

        // A cinematic owns the camera, not the player's movement, health or inventory.
        // Match both look axes at the cut so the next mouse delta starts from this view.
        internal void FaceAfterIntro(Vector3 target)
        {
            if (!PlayerCamera || !CameraPivot) return;
            Vector3 direction = target - PlayerCamera.transform.position;
            if (direction.x * direction.x + direction.z * direction.z < .01f) return;
            transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 0f);
            _pitch = Mathf.Clamp(-Mathf.Asin(direction.normalized.y) * Mathf.Rad2Deg, -82f, 82f);
            CameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        // These held notebooks take the movement/aim controls. Keep the
        // office clock, gravity and hazards running, not blind movement input.
        // On release show the target again before accepting a new press.
        private bool _readingSlips, _closingSlips;

        private void SampleSlipInput(GameStateManager game)
        {
            bool reading = Floor2.RetroNotes.Reading(game) || Floor3.BatchNotes.Reading(game) ||
                Floor4.AuditFile.HandlingPaper(game);
            _closingSlips = !reading && (_readingSlips || UI.GameUIManager.SlipWasVisible(game.CurrentFloor));
            _readingSlips = reading;
        }

        private void HandleMouseLook(float dt)
        {
            Vector2 delta = _readingSlips || _closingSlips ? Vector2.zero : GameInput.MouseDelta * MouseSensitivity;
            transform.Rotate(Vector3.up, delta.x);
            _pitch = Mathf.Clamp(_pitch - delta.y, -82f, 82f);

            // Apply the kick at fire time; only its critically damped return runs here.
            const float returnRate = 26f;
            float decay = Mathf.Exp(-returnRate * dt);
            Vector2 spring = _recoilVelocity + returnRate * _recoilOffset;
            _recoilOffset = (_recoilOffset + spring * dt) * decay;
            _recoilVelocity = (_recoilVelocity - returnRate * spring * dt) * decay;
        }

        private void HandleMovement(float dt)
        {
            var gsm = GameStateManager.Instance;
            var passives = gsm != null ? gsm.GetActivePassiveStats() : default;
            if (gsm != null) SyncPassiveVitals(passives);
            if (DeveloperConsoleController.NoclipEnabled)
            {
                ResetLocomotion();
                Vector2 flyIn = GameInput.MoveAxis;
                Transform basis = PlayerCamera != null ? PlayerCamera.transform : transform;
                Vector3 dir = basis.forward * flyIn.y + basis.right * flyIn.x;
                if (GameInput.GetKey(KeyCode.Space)) dir += Vector3.up;
                if (GameInput.GetKey(KeyCode.LeftControl) || GameInput.GetKey(KeyCode.C)) dir -= Vector3.up;
                if (dir.sqrMagnitude > 1f) dir.Normalize();
                float flySpeed = (GameInput.GetKey(KeyCode.LeftShift) ? 18f : 7.5f) * DeveloperConsoleController.SpeedMultiplier;
                if (_cc != null && _cc.enabled) _cc.enabled = false;
                transform.position += dir * (flySpeed * dt);
                HorizontalSpeed = dir.magnitude * flySpeed;
                return;
            }
            if (_cc != null && !_cc.enabled) _cc.enabled = true;

            if (IsDowned && _carriedByRemotePartner)
            {
                ResetLocomotion();
                Vector3 nextPos = Vector3.Lerp(transform.position, _remoteCarrierShoulderPos, 1f - Mathf.Exp(-14f * dt));
                nextPos.x = Mathf.Clamp(nextPos.x, -37.2f, 37.2f);
                nextPos.z = Mathf.Clamp(nextPos.z, -37.2f, 37.2f);
                _cc.enabled = false;
                transform.position = nextPos;
                _cc.enabled = true;
                return;
            }

            // The flat office has only low thresholds. The controller's usual
            // stair step plus the round foot can climb a 48 cm planter mid-catch.
            // Keep the authored rise on the service stairs and outside solo F1.
            bool office = gsm && gsm.CurrentFloor == 1 && transform.position.y >= -.15f &&
                !VibeCoderManager.OverStairwell(transform.position) &&
                (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive);
            float rise = office ? Mathf.Min(.12f, _authoredStep) : _authoredStep;
            if (_cc.stepOffset != rise) _cc.stepOffset = rise;

            Vector2 input = _readingSlips ? Vector2.zero : GameInput.MoveAxis;
            // Clearance can change while rising or when a downed player is revived.
            IsCrouching = !IsDowned && (GameInput.GetKey(KeyCode.LeftControl)
                || ReviewForceCrouch
                || ExpansionBlockedAt(transform.position, _cc.height, StandHeight));

            bool shiftHeld = !IsDowned && (GameInput.GetKey(KeyCode.LeftShift) || GameInput.GetKey(KeyCode.RightShift));
            if (Stamina <= 0f) _sprintExhausted = true;
            if (!shiftHeld || Stamina >= MaxStamina * 0.25f) _sprintExhausted = false;
            bool wantsSprint = shiftHeld && input.y > 0.1f && !IsCrouching && !_sprintExhausted && Stamina > 0f;
            bool carryingCoder = gsm != null && gsm.CarriedCoder != null && !gsm.HasUpgrade(Sidegrade.CarryHarness);
            bool carryingAny = carryingCoder || CarriedPartner != null;
            bool canSprint = wantsSprint && !carryingAny && !IsDowned;
            float now = Time.time;
            // Read the same input frame as the weapon, including a press and release between updates.
            if (GameInput.GetMouseButton(0) || GameInput.GetMouseButtonDown(0))
                _sprintResumeAt = now + SprintResumeDelay;
            IsSprinting = canSprint && now >= _sprintResumeAt;

            float staminaMult = passives.StaminaMultiplier > 0.01f ? passives.StaminaMultiplier : 1f;
            float carrySpeedMult = passives.CarrySpeedMultiplier > 0.01f ? passives.CarrySpeedMultiplier : 1f;

            if (IsSprinting && !_wasSprinting && _staticDashCooldown <= 0f && gsm != null && gsm.StylePoints >= 200f &&
                (passives.BadgeFlags & BadgeSpecialFlags.HighStyleStaticDash) != 0)
            {
                TriggerHighStyleStaticDash(passives);
            }
            // Returning from a shot while Shift stays held is not a new dash.
            _wasSprinting = IsSprinting || (canSprint && _wasSprinting);

            if (IsSprinting)
            {
                Stamina = Mathf.Max(0f, Stamina - 22f * dt);
            }
            else
            {
                Stamina = Mathf.Min(MaxStamina, Stamina + 18f * staminaMult * dt);
            }

            float speed = IsDowned
                ? DownedCrawlSpeed
                : (IsCrouching ? CrouchSpeed : (IsSprinting ? SprintSpeed : WalkSpeed));
            if (!IsDowned && !IsCrouching) speed *= Soul.SatirePointerAndRitual.ToastPace(this);
            if (!IsDowned && carryingAny) speed *= Mathf.Clamp(0.78f * carrySpeedMult, 0.45f, 1.15f);
            speed *= Mathf.Lerp(1f, 0.85f, Mathf.Clamp01(_damageSlowTimer / _damageSlowDuration));
            _damageSlowTimer = Mathf.Max(0f, _damageSlowTimer - dt);

            Vector3 moveDir = (transform.right * input.x + transform.forward * input.y);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();
            _pushSpeed = moveDir.magnitude * speed;

            if (_cc.isGrounded && _verticalVel <= 0f)
            {
                _verticalVel = -2.5f;
                _groundGraceUntil = now + 0.08f;
            }
            if (IsDowned || IsCrouching || _readingSlips)
                _jumpBufferedUntil = float.NegativeInfinity;
            else if (GameInput.GetKeyDown(KeyCode.Space))
                _jumpBufferedUntil = now + 0.10f;
            if (now <= _jumpBufferedUntil && now <= _groundGraceUntil && _verticalVel <= 0f)
            {
                _verticalVel = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                _jumpBufferedUntil = _groundGraceUntil = float.NegativeInfinity;
                Stamina = Mathf.Max(0f, Stamina - 10f);
            }
            float verticalStepSpeed = _verticalVel + Gravity * dt * 0.5f;
            _verticalVel += Gravity * dt;

            // Smooth crouch / downed height transition
            float targetHeight = TargetCapsuleHeight;
            float height = _cc.height;
            if (IsCrouching && ExpansionBlockedAt(transform.position, height, CrouchHeight))
                targetHeight = height;
            if (height != targetHeight)
            {
                height = Mathf.Lerp(height, targetHeight, 1f - Mathf.Exp(-14f * dt));
                if (Mathf.Abs(targetHeight - height) < 0.001f) height = targetHeight;
                _cc.height = height;
            }
            Vector3 center = new Vector3(0f, height * 0.5f, 0f);
            if (_cc.center != center) _cc.center = center;

            Vector3 start = transform.position;
            Vector3 horizontalImpulse = new Vector3(_externalImpulseVel.x, 0f, _externalImpulseVel.z);
            float impulseRetention = Mathf.Exp(-ImpulseDecayRate * dt);
            // Integrate the decaying kick through the frame, not at its initial speed for the whole hitch.
            Vector3 impulseTravel = horizontalImpulse * ((1f - impulseRetention) / ImpulseDecayRate);
            _externalImpulseVel *= impulseRetention;
            Vector3 velocity = moveDir * speed + Vector3.up * verticalStepSpeed;
            Vector3 step = velocity * dt + impulseTravel;
            if (_passingHire && _passingHire.IsThrown)
                step = _passingHire.ClearLanding(start, step, dt);
            else _passingHire = null;
            CollisionFlags contacts = _cc.Move(step);
            if ((contacts & CollisionFlags.Above) != 0 && _verticalVel > 0f) _verticalVel = 0f;

            bool groundedNow = _cc.isGrounded;
            if (!groundedNow)
            {
                _airTime += dt;
            }
            else
            {
                if (_airTime > 0.10f)
                {
                    // Ignore a shallow step; a full jump dips about 2.5 cm, a hard fall at most 4.4 cm.
                    float impact = Mathf.InverseLerp(2.5f, 11f, -verticalStepSpeed);
                    _landDipVelocity = -2.6f * impact;
                }
                _airTime = 0f;
            }

            // Clamp inside Floor 1 skyscraper bounds (-37.2 .. 37.2)
            Vector3 afterMove = transform.position;
            Vector3 p = afterMove;
            p.x = Mathf.Clamp(p.x, -37.2f, 37.2f);
            p.z = Mathf.Clamp(p.z, -37.2f, 37.2f);
            if (p != afterMove) transform.position = p;

            Vector3 travel = p - start;
            travel.y = 0f;
            // Count only travel along the input, not pushing into a wall or being knocked back.
            float stride = Mathf.Clamp(Vector3.Dot(travel, moveDir.normalized), 0f, speed * dt);
            HorizontalSpeed = dt > 0f ? stride / dt : 0f;
            float gait = groundedNow ? Mathf.Clamp01(HorizontalSpeed / Mathf.Max(WalkSpeed, 0.1f)) : 0f;
            float leanDegrees = IsDowned ? 0f : IsCrouching ? 1f : IsSprinting ? 3f : 1.8f;
            _strafeRoll = Mathf.Lerp(_strafeRoll, -input.x * gait * leanDegrees, 1f - Mathf.Exp(-16f * dt));
            float amplitude = IsDowned || IsCrouching ? 0.010f : IsSprinting ? 0.029f : 0.020f;
            _bobAmplitude = Mathf.Lerp(_bobAmplitude, amplitude * gait, 1f - Mathf.Exp(-12f * dt));
            if (groundedNow)
                _bobPhase = Mathf.Repeat(_bobPhase + stride * (IsSprinting ? 2.0f : 2.6f), 4f * Mathf.PI);
        }

        private bool ExpansionBlockedAt(Vector3 feet, float currentHeight, float targetHeight)
        {
            if (targetHeight <= currentHeight) return false;
            // Inset the sides to tolerate a flush wall, but keep the top at full target height.
            float radius = Mathf.Max(0.001f, _cc.radius - 0.02f);
            Vector3 from = feet + Vector3.up * (currentHeight - radius);
            Vector3 to = feet + Vector3.up * (targetHeight - radius);
            while (true)
            {
                int count = Physics.OverlapCapsuleNonAlloc(from, to, radius, _headroomHits,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = _headroomHits[i];
                    if (hit && !hit.transform.IsChildOf(transform) && !Floor2.Floor2Director.WalkableFrog(hit)) return true;
                }
                if (count < _headroomHits.Length) return false;
                // A full buffer of self colliders may have hidden a real ceiling.
                _headroomHits = new Collider[_headroomHits.Length * 2];
            }
        }

        private void ResetLocomotion()
        {
            _jumpBufferedUntil = _groundGraceUntil = float.NegativeInfinity;
            _verticalVel = 0f;
            _airTime = 0f;
            _landDipOffset = _landDipVelocity = 0f;
            _bobPhase = _bobAmplitude = _strafeRoll = 0f;
            _pushSpeed = HorizontalSpeed = 0f;
            _externalImpulseVel = Vector3.zero;
            IsCrouching = false;
            IsSprinting = _wasSprinting = false;
            _sprintResumeAt = 0f;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.collider != null ? hit.collider.attachedRigidbody : null;
            if (rb == null || rb.isKinematic) return;
            if (hit.moveDirection.y < -0.35f) return;

            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            if (pushDir.sqrMagnitude < 0.001f) return;
            pushDir.Normalize();

            // Move invokes this callback before the frame's actual displacement is known.
            hit.collider.GetComponentInParent<HowToVibeCoder.Floor2.Floor2RobotVacuum>()?.OnPlayerBumped(pushDir, _pushSpeed);

            float targetSpeed = Mathf.Clamp(_pushSpeed * 0.78f, 1.35f, 5.4f);
            float currentAlongPush = Vector3.Dot(new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z), pushDir);
            float neededDelta = targetSpeed - currentAlongPush;
            if (neededDelta <= 0.01f) return;

            float impulseStep = neededDelta * (1f - Mathf.Exp(-11f * Time.deltaTime));
            rb.AddForceAtPosition(pushDir * impulseStep, hit.point, ForceMode.VelocityChange);
        }

        private static void DampCameraHeight(ref float height, ref float velocity, float target, float rate, float dt)
        {
            // Exact critically damped spring; keep velocity through stance reversals and long frames.
            float offset = height - target;
            float spring = velocity + rate * offset;
            float decay = Mathf.Exp(-rate * dt);
            height = target + (offset + spring * dt) * decay;
            velocity = (velocity - rate * spring * dt) * decay;
        }

        private void HandleCameraEffects(float dt)
        {
            if (CameraPivot == null) return;

            DampCameraHeight(ref _currentEyeY, ref _eyeVelocity, TargetEyeY, 32f, dt);
            DampCameraHeight(ref _landDipOffset, ref _landDipVelocity, 0f, 22f, dt);

            float bobY = Mathf.Sin(_bobPhase) * _bobAmplitude;
            float bobX = Mathf.Cos(_bobPhase * 0.5f) * _bobAmplitude * 0.3f;

            _shakeTrauma = Mathf.Max(0f, _shakeTrauma - dt * 2.1f);
            float shakePitch = 0f, shakeYaw = 0f, shakeRoll = 0f;
            if (_shakeTrauma > 0f)
            {
                float shakeSq = _shakeTrauma * _shakeTrauma;
                shakePitch = (Mathf.PerlinNoise(Time.time * 28f, 1.1f) * 2f - 1f) * 3.8f * shakeSq;
                shakeYaw = (Mathf.PerlinNoise(2.3f, Time.time * 28f) * 2f - 1f) * 3.2f * shakeSq;
                shakeRoll = (Mathf.PerlinNoise(Time.time * 24f, 7.7f) * 2f - 1f) * 2.4f * shakeSq;
            }

            // Roll only: the impact stays visible during hitstop without moving the center ray.
            float impactRemaining = (_impactShakeUntil - Time.unscaledTime) / ImpactShakeSeconds;
            if (impactRemaining > 0f)
                shakeRoll += 0.75f * impactRemaining * Mathf.Cos(2f * Mathf.PI * impactRemaining);

            _comedyRollTilt = Mathf.Lerp(_comedyRollTilt, 0f, 1f - Mathf.Exp(-8f * dt));
            float downedRoll = IsDowned ? 9.5f : 0f;

            CameraPivot.localPosition = new Vector3(bobX, _currentEyeY + bobY + _landDipOffset, 0f);
            float finalPitch = Mathf.Clamp(_pitch - _recoilOffset.y + shakePitch, -86f, 86f);
            CameraPivot.localRotation = Quaternion.Euler(finalPitch, _recoilOffset.x + shakeYaw, _strafeRoll + shakeRoll + _comedyRollTilt + downedRoll);

            _fovKick = Mathf.Lerp(_fovKick, 0f, 1f - Mathf.Exp(-14f * dt));
            if (PlayerCamera != null)
            {
                float sprintWeight = IsSprinting ? Mathf.Clamp01(HorizontalSpeed / Mathf.Max(0.1f, SprintSpeed)) : 0f;
                float stanceFov = IsCrouching ? -2f : 4.5f * sprintWeight;
                float targetFov = FieldOfView + stanceFov + _fovKick;
                float currentFov = PlayerCamera.fieldOfView;
                if (currentFov != targetFov)
                    PlayerCamera.fieldOfView = Mathf.Abs(currentFov - targetFov) < 0.001f
                        ? targetFov : Mathf.Lerp(currentFov, targetFov, 1f - Mathf.Exp(-16f * dt));
            }
        }

        private RaycastHit[] _sightHits = new RaycastHit[64];

        public bool WorldRay(Ray ray, float range, out RaycastHit nearest, QueryTriggerInteraction triggers = QueryTriggerInteraction.Collide)
            => TrySightHit(ray, range, triggers, false, out nearest);

        private bool TrySightHit(Ray ray, float range, QueryTriggerInteraction triggers, bool forInteraction, out RaycastHit nearest)
        {
            if (!Physics.Raycast(ray, out nearest, range, ~0, triggers)) return false;
            if (IsSightCandidate(nearest.collider, forInteraction)) return true;

            // A self collider or a passive trigger is in front. NonAlloc results are
            // unordered, so a full buffer cannot prove that the closest wall was returned.
            int count;
            while ((count = Physics.RaycastNonAlloc(ray, _sightHits, range, ~0, triggers)) == _sightHits.Length)
                _sightHits = new RaycastHit[_sightHits.Length * 2];
            nearest = default;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = _sightHits[i];
                if (hit.distance >= closest || !IsSightCandidate(hit.collider, forInteraction)) continue;
                nearest = hit;
                closest = hit.distance;
            }
            return closest < float.PositiveInfinity;
        }

        private bool IsSightCandidate(Collider col, bool forInteraction)
        {
            return col && !col.transform.IsChildOf(transform) &&
                (!forInteraction || !col.isTrigger || col.GetComponentInParent<IInteractable>() != null);
        }

        private void ClearGameplayInput()
        {
            _readingSlips = _closingSlips = false;
            _jumpBufferedUntil = _groundGraceUntil = float.NegativeInfinity;
            _sprintResumeAt = 0f;
            ClearInteraction();
        }

        private bool _showingHirePass;

        private void ClearInteraction()
        {
            CurrentInteractable = null;
            CurrentPromptText = string.Empty;
            _showingHirePass = false;
            _reviveHoldTimer = 0f;
            _revivingPartner = null;
        }

        internal bool TryInteractionHit(Ray ray, out RaycastHit hit) =>
            TrySightHit(ray, InteractDistance, QueryTriggerInteraction.Collide, true, out hit);

        private void HandleInteractionRaycast()
        {
            if (PlayerCamera == null || _readingSlips)
            {
                ClearInteraction();
                return;
            }

            Ray ray = new Ray(PlayerCamera.transform.position, PlayerCamera.transform.forward);
            if (TryInteractionHit(ray, out RaycastHit hit))
            {
                var interactable = hit.collider.GetComponentInParent<IInteractable>();
                if (interactable != null && interactable.CanInteract())
                {
                    // The station ray can touch a monitor across the aisle, several metres
                    // from the seat itself. Keep its vacancy sign but only offer a nearby handoff.
                    if (interactable is InteractableStation { Kind: StationKind.GalleyWorkstation } desk &&
                        GameStateManager.Instance.CarriedCoder is VibeCoderNPC hire && hire.LocalHirePose &&
                        (desk.SeatPosition - transform.position).sqrMagnitude > 2.2f * 2.2f)
                    {
                        ClearInteraction();
                        return;
                    }
                    // Resolve aim, eligibility and input every frame. Only throttle rebuilding HUD strings.
                    // The same E must never become a paid signature (or
                    // open HR's shop) in the frame a guest loses this prompt.
                    var game = GameStateManager.Instance;
                    bool pass = game && game.CarriedCoder is VibeCoderNPC && Narrative.HireRelay.Guest(game) &&
                        interactable is VeronikaBoothController or InteractableStation { Kind: StationKind.GalleyWorkstation };
                    bool changed = _showingHirePass != pass;
                    bool stale = _closingSlips || changed && interactable == CurrentInteractable;
                    _showingHirePass = pass;
                    bool refresh = changed || interactable != CurrentInteractable || _promptLanguage != LocalizationDB.CurrentLanguage
                        || Time.unscaledTime >= _nextPromptRefresh;
                    CurrentInteractable = interactable;
                    _promptLanguage = LocalizationDB.CurrentLanguage;

                    // Co-op free revive: hold [E] for 4 seconds on a downed partner (20s bleedout window)
                    if (!IsDowned && interactable is RemotePartnerAvatar downedPartner && downedPartner.IsDowned)
                    {
                        if (_revivingPartner != downedPartner)
                        {
                            _revivingPartner = downedPartner;
                            _reviveHoldTimer = 0f;
                            refresh = true;
                        }
                        bool held = GameInput.GetKey(KeyCode.E);
                        refresh |= held != _revivePromptHeld;
                        _revivePromptHeld = held;
                        if (refresh) _nextPromptRefresh = Time.unscaledTime + PromptRefreshSeconds;
                        if (held)
                        {
                            GameStateManager.Instance?.NotifyPlayerActivity();
                            _reviveHoldTimer += Time.deltaTime;
                            if (refresh)
                            {
                                int pct = Mathf.Clamp(Mathf.RoundToInt(ReviveHoldProgress * 100f), 0, 100);
                                CurrentPromptText = LocalizationDB.FormatT(
                                    "[E] Поднимаем {0}... {1}% (бесплатно)",
                                    "[E] Reviving {0}... {1}% (free)",
                                    downedPartner.DisplayName, pct);
                            }
                            if (_reviveHoldTimer >= EconomyProgressionConfig.CoopReviveHoldSeconds)
                            {
                                ClearInteraction();
                                downedPartner.SetDownedState(false);
                                LanCoopSession.Instance?.BroadcastReviveAction(downedPartner.PlayerId, true);
                                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.9f, 1.15f);
                                GameStateManager.Instance?.RequestBanner(
                                    LocalizationDB.FormatT(
                                        "Напарник {0} поднят бесплатно за 4 сек!",
                                        "Partner {0} revived for free in 4s!",
                                        downedPartner.DisplayName),
                                    3.0f);
                            }
                        }
                        else
                        {
                            _reviveHoldTimer = Mathf.Max(0f, _reviveHoldTimer - Time.deltaTime * 2f);
                            if (refresh)
                                CurrentPromptText = LocalizationDB.FormatT(
                                    "[E] Зажми 4с — поднять {0} (бесплатно) | [R] Нести",
                                    "[E] Hold 4s to revive {0} (free) | [R] Carry",
                                    downedPartner.DisplayName);
                        }
                        return;
                    }

                    refresh |= _revivingPartner != null;
                    _reviveHoldTimer = 0f;
                    _revivingPartner = null;
                    if (refresh)
                    {
                        CurrentPromptText = interactable.GetPromptText();
                        _nextPromptRefresh = Time.unscaledTime + PromptRefreshSeconds;
                    }
                    if (!stale && GameInput.GetKeyDown(KeyCode.E))
                    {
                        GameStateManager.Instance?.NotifyPlayerActivity();
                        interactable.Interact(gameObject);
                        _nextPromptRefresh = 0f;
                    }
                    return;
                }
            }

            ClearInteraction();
        }

        private void HandleCarriedPartner(float dt, GameStateManager gsm)
        {
            if (CarriedPartner == null) return;

            if (!CarriedPartner.IsDowned || IsDowned)
            {
                ReleaseCarriedPartner(true);
                return;
            }

            // Auto-revive when carried within 3.5m of HR Veronika / Medical Reception
            var veronika = VeronikaBoothController.Instance;
            if (veronika != null && Vector3.Distance(transform.position, veronika.transform.position) <= 3.5f)
            {
                var rescued = CarriedPartner;
                rescued.SetDownedState(false);
                ReleaseCarriedPartner(false);
                LanCoopSession.Instance?.BroadcastReviveAction(rescued.PlayerId, true);
                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.9f, 1.15f);
                gsm?.RequestBanner(
                    LocalizationDB.FormatT(
                        "Вероника откачала напарника {0} на ресепшене!",
                        "Veronika patched up {0} at HR Medical!",
                        rescued.DisplayName),
                    3.2f);
                return;
            }

            _carryPartnerSyncTimer -= dt;
            if (_carryPartnerSyncTimer <= 0f)
            {
                _carryPartnerSyncTimer = 0.08f;
                Vector3 shoulderPos = transform.position + transform.right * 0.45f + Vector3.up * 0.85f;
                LanCoopSession.Instance?.BroadcastPartnerCarry(CarriedPartner.PlayerId, true, shoulderPos);
            }
        }

        public void ReleaseCarriedPartner(bool notifyRemote = true)
        {
            if (CarriedPartner == null) return;
            var partner = CarriedPartner;
            CarriedPartner = null;
            partner.SetCarriedByLocal(false);
            if (notifyRemote)
            {
                Vector3 dropPos = transform.position + transform.forward * 1.1f;
                dropPos.y = 0.02f;
                LanCoopSession.Instance?.BroadcastPartnerCarry(partner.PlayerId, false, dropPos);
            }
        }

        public void SetCarriedByRemotePartner(bool carried, Vector3 shoulderPos)
        {
            _carriedByRemotePartner = carried && IsDowned;
            _remoteCarrierShoulderPos = shoulderPos;
        }

        private bool PaperCoversItems(GameStateManager game)
        {
            if (game.CurrentScreen != GameScreen.Playing || _readingSlips || _closingSlips) return true;
            // E may just have handed us the first slip. Check what LateUpdate
            // will show, not only what was already held before the pickup.
            return game.CurrentFloor switch
            {
                1 => UI.GameUIManager.DispatchRequest(game).HasValue,
                2 => Floor2.RetroNotes.Reading(game),
                3 => Floor3.BatchNotes.Reading(game),
                4 => UI.GameUIManager.AuditCoversInput(game),
                _ => false
            };
        }

        private void HandleUtilityHotkeys(GameStateManager gsm)
        {
            // [R] Shoulder-Carry Downed Teammate (or put down)
            if (GameInput.GetKeyDown(KeyCode.R) && !IsDowned)
            {
                if (CarriedPartner != null)
                {
                    ReleaseCarriedPartner(true);
                    StudioAudioSystem.Instance?.PlaySfx("land_thud", 0.72f, 0.92f);
                    gsm.RequestBanner(LocalizationDB.T("Напарник опущен на пол [R].", "Partner set down [R]."), 2.0f);
                }
                else if (gsm.CarriedCoder == null && CurrentInteractable is RemotePartnerAvatar downedPartner && downedPartner.IsDowned)
                {
                    CarriedPartner = downedPartner;
                    downedPartner.SetCarriedByLocal(true);
                    _carryPartnerSyncTimer = 0f;
                    StudioAudioSystem.Instance?.PlaySfx("land_thud", 0.82f, 0.86f);
                    gsm.RequestBanner(
                        LocalizationDB.FormatT(
                            "Тащи {0} к Веронике (автоподъём) или нажми [R] опустить!",
                            "Carry {0} to Veronika (auto-revive) or press [R] to drop!",
                            downedPartner.DisplayName),
                        3.2f);
                }
            }

            // Quick Co-op Emotes: [F1] Point, [F2] Facepalm, [F3] Come Here, [F4] 90s Dance
            if (!IsDowned && _emoteCooldown <= 0f)
            {
                CoopEmoteKind emote = CoopEmoteKind.None;
                if (GameInput.GetKeyDown(KeyCode.F1)) emote = CoopEmoteKind.Point;
                else if (GameInput.GetKeyDown(KeyCode.F2)) emote = CoopEmoteKind.Facepalm;
                else if (GameInput.GetKeyDown(KeyCode.F3)) emote = CoopEmoteKind.ComeHere;
                else if (IsF4PressedThisFrame()) emote = CoopEmoteKind.Dance90s;

                if (emote != CoopEmoteKind.None)
                {
                    TriggerLocalEmote(emote, gsm);
                }
            }

            // Let the partner and emote controls above work, but never
            // spend an item behind the paper or on the release frame.
            if (IsDowned || PaperCoversItems(gsm)) return;

            // [H] Drink Espresso Coffee (+35 HP, +40 Stamina)
            if (GameInput.GetKeyDown(KeyCode.H))
            {
                if (gsm.CoffeeCharges > 0 && Health < MaxHealth)
                {
                    gsm.CoffeeCharges--;
                    Health = Mathf.Min(MaxHealth, Health + 35f);
                    Stamina = Mathf.Min(MaxStamina, Stamina + 40f);
                    StudioAudioSystem.Instance?.PlaySfx("coffee_sip", 0.9f);
                    Soul.SatirePointerAndRitual.ShowDrink(this);
                    gsm.RequestBanner(LocalizationDB.T("Эспрессо зарядил +35 HP", "Espresso restored +35 HP"), 2.0f);
                }
                else if (gsm.CoffeeCharges <= 0)
                {
                    gsm.RequestBanner(LocalizationDB.T("Кофе кончился — завари у кофемашины", "Out of coffee — brew more at the coffee machine"), 2.2f);
                }
            }

            // [F] Throw / Pass Carried Subdued Coder in an arc
            if (GameInput.GetKeyDown(KeyCode.F) && gsm.CarriedCoder is VibeCoderNPC carried)
            {
                Camera cam = PlayerCamera != null ? PlayerCamera : Camera.main;
                Vector3 camFwd = cam != null ? cam.transform.forward : transform.forward;
                if (carried.LocalHirePose)
                {
                    if (!carried.TryReleaseFromShoulder(this, camFwd))
                    {
                        gsm.RequestBanner(LocalizationDB.T("Мало места. Отойди от стены или повернись к проходу.",
                            "No room. Step back or face an open aisle.", "空间不足。请后退或面向通道。"), 1.8f);
                        return;
                    }
                    _passingHire = carried;
                }
                else
                {
                    Vector3 eyePos = cam != null ? cam.transform.position : (transform.position + Vector3.up * 1.45f);

                    float spawnDist = 0.85f;
                    if (Physics.Raycast(eyePos, camFwd, out RaycastHit wallHit, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!wallHit.transform.IsChildOf(transform))
                            spawnDist = Mathf.Max(0.35f, wallHit.distance - 0.30f);
                    }

                    Vector3 throwOrigin = eyePos + camFwd * spawnDist;
                    Vector3 throwVelocity = camFwd * 10.5f + Vector3.up * 4.2f;

                    gsm.CarriedCoder = null;
                    carried.LaunchThrown(throwOrigin, throwVelocity);
                    LanCoopSession.Instance?.BroadcastCoderThrow(carried.NetId, throwOrigin, throwVelocity);
                    StudioAudioSystem.Instance?.PlaySfx("belt_whip", 0.85f, 1.32f);
                    StudioAudioSystem.Instance?.PlaySfx("land_thud", 0.55f, 1.25f);
                }
                WeaponSystem.Instance?.RestoreWeaponAfterCarry();
                AddRecoil(1.1f, 0f);
                AddFovKick(1.4f);
                if (!carried.LocalHirePose)
                    gsm.RequestBanner(
                        LocalizationDB.T("Бросок кадра! Напарник, лови!", "Coder tossed! Catch, partner!", "投出程序员！队友接住！"),
                        2.4f);
            }

            // [G] Deploy Free Wi-Fi Bait at player's forward floor position
            if (GameInput.GetKeyDown(KeyCode.G))
            {
                if (gsm.BaitStock > 0)
                {
                    Vector3 flatFwd = transform.forward;
                    flatFwd.y = 0f;
                    if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
                    flatFwd.Normalize();

                    float placeDist = 1.4f;
                    if (Physics.Raycast(transform.position + Vector3.up * 0.8f, flatFwd, out RaycastHit wallHit, 1.65f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!wallHit.transform.IsChildOf(transform))
                            placeDist = Mathf.Max(0.55f, wallHit.distance - 0.30f);
                    }

                    Vector3 baitPos = transform.position + flatFwd * placeDist;
                    // The basement and the stairs sit below Y=0. Never spend a laptop
                    // on another storey, inside a desk, or over the edge of a landing.
                    if ((gsm.CurrentFloor == 1 && transform.position.y < -.15f) ||
                        !Physics.Raycast(baitPos + Vector3.up * .55f, Vector3.down, out var support,
                            .85f, ~0, QueryTriggerInteraction.Ignore) ||
                        support.normal.y < .97f || Mathf.Abs(support.point.y - transform.position.y) > .3f ||
                        Physics.CheckBox(support.point + Vector3.up * .15f, gsm.CurrentFloor == 1 ? new Vector3(.11f, .1f, .08f) : new Vector3(.21f, .13f, .15f),
                            transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    {
                        gsm.BaitFeedback(LocalizationDB.T("Для приманки нужен свободный ровный пол в офисе.",
                            "Find a clear, level spot on the office floor for the bait.", "请在办公室找一块平坦的空地放置诱饵。"), 2.5f);
                        return;
                    }
                    baitPos = support.point;

                    gsm.BaitStock--;
                    gsm.ActiveBaitOrigin = WifiBaitOrigin.Portable;
                    gsm.ActiveBaitYaw = transform.eulerAngles.y + 180f;
                    gsm.ActiveBaitPosition = baitPos;
                    gsm.FreeWifiBaitActive = true;
                    gsm.FreeWifiBaitTimer = 35f;
                    SpawnOrMoveDeployedBaitProp(baitPos);
                    if (gsm.CurrentFloor == 2)
                        foreach (var employee in FindObjectsByType<Floor2.Floor2Employee>(FindObjectsSortMode.None))
                            employee.LureTo(baitPos, 12f);
                    StudioAudioSystem.Instance?.PlaySfx("bait_deploy", 0.9f);
                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.65f, 1.25f);
                    if (!Narrative.HiringNotice.TryPost(gsm))
                        gsm.BaitFeedback(gsm.CurrentFloor == 1
                            ? LocalizationDB.T("Маячок включён. Wi-Fi работает 35 секунд.", "Beacon on. Wi-Fi lasts 35 seconds.", "信标已开启。Wi-Fi 将持续 35 秒。")
                            : LocalizationDB.T("Ноутбук с бесплатным Wi-Fi установлен здесь!", "Free Wi-Fi laptop bait deployed here!", "免费 Wi-Fi 诱饵笔记本已部署在此！"), 2.8f);
                }
                else
                {
                    gsm.BaitFeedback(gsm.CurrentFloor == 1 && !gsm.WestUnlocked
                        ? LocalizationDB.T("Попроси приманку у Вероники [E].", "Ask Veronika for bait [E].", "找维罗妮卡领取诱饵 [E]。")
                        : gsm.CurrentFloor == 1
                        ? LocalizationDB.T("Возьми приманки у маячка или у Вероники.", "Get more bait at the beacon or from Veronika.", "在信标处或维罗妮卡那里补充诱饵。")
                        : gsm.CurrentFloor == 2
                        ? LocalizationDB.T("За приманками — к стойке Алисы [E].",
                            "Out of bait. Ask Alice by the lift for more [E].", "诱饵用完了。去电梯旁找爱丽丝补充 [E]。")
                        : LocalizationDB.T("Приманки кончились.", "Out of bait.", "诱饵用完了。"), 2.2f);
                }
            }

            // [C] Portable CO2 Cryo-Blast (requires Sidegrade.PortableCo2 — Q belongs 100% to weapon quick-toggle!)
            if (GameInput.GetKeyDown(KeyCode.C) && gsm.HasUpgrade(Sidegrade.PortableCo2) && _co2Cooldown <= 0f)
            {
                _co2Cooldown = Co2CooldownSeconds;
                if (!CoopWorldSync.MirrorsVitals) gsm.TechDebt = Mathf.Max(0f, gsm.TechDebt - 25f);
                gsm.SecurityLevel = Mathf.Max(0f, gsm.SecurityLevel - 8f);
                if (WeaponSystem.Instance != null) WeaponSystem.Instance.SolderingHeat = 0f;

                Vector3 blastCenter = transform.position + transform.forward * 2.0f + Vector3.up * 1.0f;
                CombatJuiceVFX.Instance?.SpawnImpactSparks(blastCenter, transform.forward, 28, new Color(0.78f, 0.96f, 1f));
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.72f, 1.45f);

                Collider[] cols = Physics.OverlapSphere(blastCenter, 3.6f);
                for (int i = 0; i < cols.Length; i++)
                {
                    var npc = cols[i].GetComponentInParent<VibeCoderNPC>();
                    if (npc == null || npc.State == CoderAIState.Carried || npc.State == CoderAIState.SeatedAtDesk) continue;
                    Vector3 pushDir = (npc.transform.position - transform.position).normalized;
                    npc.ApplyDamage(new DamageInfo
                    {
                        Amount = 14f,
                        EgoBreakMultiplier = 2.0f,
                        ArmorPiercing = 0.5f,
                        Kind = DamageKind.Electric,
                        HitPoint = npc.transform.position + Vector3.up,
                        HitDirection = pushDir,
                        Instigator = gameObject
                    });
                }

                AddCameraShake(0.18f);
                gsm.RequestBanner(LocalizationDB.T("Крио-импульс CO2 выпущен!", "CO2 cryo blast deployed!", "CO2 冰雾脉冲已释放！"), 2.2f);
            }

            // [P] Pager upgrade (-35 Security, 90s cooldown to prevent infinite raid-cancel spam)
            if (GameInput.GetKeyDown(KeyCode.P) && gsm.HasUpgrade(Sidegrade.Pager) && FloorThreatDirector.Instance != null && FloorThreatDirector.Instance.RaidCount > 0)
            {
                if (_pagerCooldown > 0f)
                {
                    gsm.RequestBanner(LocalizationDB.FormatT(
                        "Пейджер Крыши перезаряжается ({0} с)",
                        "Roof Pager cooling down ({0}s)",
                        Mathf.CeilToInt(_pagerCooldown)), 2.2f);
                }
                else
                {
                    float pagerMult = gsm.GetActivePassiveStats().PagerCooldownMultiplier;
                    _pagerCooldown = EconomyProgressionConfig.PagerCooldownSeconds * Mathf.Clamp(pagerMult, 0.40f, 2f);
                    FloorThreatDirector.Instance.ClearRaid();
                    gsm.SecurityLevel = Mathf.Max(0f, gsm.SecurityLevel - 35f);
                    gsm.NotifyPlayerActivity();
                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f);
                    gsm.RequestBanner(LocalizationDB.FormatT(
                        "Пейджер Крыши: рейд отозван, СБ −35 (КД {0} с)!",
                        "Roof Pager: raid recalled, Security −35 ({0}s CD)!",
                        Mathf.RoundToInt(_pagerCooldown)), 2.6f);
                }
            }

            // Tactical consumables: [6] Coffee 3-in-1, [7] Anti-Bug Spray, [8] Backup Floppy 1998, [9] Rosin Flux, [0] Deadline Bar
            if (GameInput.GetKeyDown(KeyCode.Alpha6)) TryUseConsumableHotkey(gsm, ConsumableId.Coffee3In1);
            else if (GameInput.GetKeyDown(KeyCode.Alpha7)) TryUseConsumableHotkey(gsm, ConsumableId.AntiBugSpray);
            else if (GameInput.GetKeyDown(KeyCode.Alpha8)) TryUseConsumableHotkey(gsm, ConsumableId.BackupFloppy1998);
            else if (GameInput.GetKeyDown(KeyCode.Alpha9)) TryUseConsumableHotkey(gsm, ConsumableId.RosinFlux);
            else if (GameInput.GetKeyDown(KeyCode.Alpha0)) TryUseConsumableHotkey(gsm, ConsumableId.DeadlineBar);
        }

        internal void SyncPassiveVitals(AggregatedPassiveStats passives)
        {
            float targetMaxHp = Mathf.Max(50f, _baseMaxHealth + passives.BonusMaxHp);
            if (!Mathf.Approximately(MaxHealth, targetMaxHp))
            {
                float delta = targetMaxHp - MaxHealth;
                MaxHealth = targetMaxHp;
                Health = delta > 0f ? Mathf.Min(MaxHealth, Health + delta) : Mathf.Min(Health, MaxHealth);
            }

            float targetMaxStamina = Mathf.Max(50f, _baseMaxStamina * passives.StaminaMultiplier);
            if (!Mathf.Approximately(MaxStamina, targetMaxStamina))
            {
                float delta = targetMaxStamina - MaxStamina;
                MaxStamina = targetMaxStamina;
                Stamina = delta > 0f ? Mathf.Min(MaxStamina, Stamina + delta) : Mathf.Min(Stamina, MaxStamina);
            }
        }

        private void TriggerHighStyleStaticDash(AggregatedPassiveStats passives)
        {
            _staticDashCooldown = 2.5f;
            Vector3 center = transform.position + Vector3.up * 1.0f;
            float dmg = 24f * Mathf.Max(0.5f, passives.SynergyDamageMultiplier);
            int hits = 0;

            Collider[] cols = Physics.OverlapSphere(center, 4.2f);
            var hitNpcs = new System.Collections.Generic.HashSet<VibeCoderNPC>();
            for (int i = 0; i < cols.Length; i++)
            {
                var npc = cols[i].GetComponentInParent<VibeCoderNPC>();
                if (npc == null || !hitNpcs.Add(npc)) continue;
                if (npc.State == CoderAIState.Carried || npc.State == CoderAIState.SeatedAtDesk || npc.State == CoderAIState.Subdued)
                    continue;
                Vector3 dir = (npc.transform.position - transform.position).normalized;
                npc.ApplyDamage(new DamageInfo
                {
                    Amount = dmg,
                    EgoBreakMultiplier = 1.6f,
                    ArmorPiercing = 0.6f,
                    Kind = DamageKind.Electric,
                    HitPoint = npc.transform.position + Vector3.up,
                    HitDirection = dir,
                    Instigator = gameObject
                });
                hits++;
            }

            CombatJuiceVFX.Instance?.SpawnImpactSparks(center + transform.forward * 1.1f, transform.forward, 20, new Color(0.28f, 0.92f, 1f));
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.72f, 1.32f);
            if (hits > 0)
            {
                AddFovKick(2.2f);
            }
        }

        private void TryUseConsumableHotkey(GameStateManager gsm, ConsumableId id)
        {
            var prog = WeaponProgressionState.EnsureInstance();
            var def = CorporateBadgeCatalog.GetConsumable(id);
            if (def == null) return;

            if (prog.GetConsumableCount(id) <= 0)
            {
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Нет расходника: {0} (купи у Вероники)",
                    "Out of {0} (buy at Veronika's)",
                    def.LocalizedName), 2.0f);
                return;
            }

            float cd = prog.GetConsumableCooldownRemaining(id);
            if (cd > 0f)
            {
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "{0}: перезарядка ({1} с)",
                    "{0}: cooling down ({1}s)",
                    def.LocalizedName, Mathf.CeilToInt(cd)), 1.8f);
                return;
            }

            Vector3 origin = PlayerCamera != null
                ? PlayerCamera.transform.position + PlayerCamera.transform.forward * 2.2f
                : transform.position + transform.forward * 2.2f;
            if (!prog.UseConsumable(id, origin)) return;
            if (id == ConsumableId.Coffee3In1) Soul.SatirePointerAndRitual.ShowDrink(this);

            gsm.NotifyPlayerActivity();
            string sfx = id switch
            {
                ConsumableId.Coffee3In1 => "coffee_sip",
                ConsumableId.AntiBugSpray => "water_splash",
                ConsumableId.RosinFlux => "solder_zap",
                _ => "case_tick"
            };
            StudioAudioSystem.Instance?.PlaySfx(sfx, 0.85f, 1.08f);

            if (id != ConsumableId.BackupFloppy1998 && id != ConsumableId.DeadlineBar)
            {
                gsm.RequestBanner($"{def.LocalizedName}: {def.LocalizedEffect}", 2.8f);
            }
        }

        private void SpawnOrMoveDeployedBaitProp(Vector3 worldPos)
        {
            if (_deployedBaitProp == null)
            {
                _deployedBaitProp = new GameObject("DeployedWifiBaitProp");

                bool pocket = GameStateManager.Instance.CurrentFloor == 1;
                if (pocket)
                {
                    var radio = Resources.Load<GameObject>("F1PocketWifi");
                    if (radio) Instantiate(radio, _deployedBaitProp.transform, false);
                    else Debug.LogError("Missing pocket Wi-Fi beacon");
                }
                else
                {
                    var laptop = RuntimeModelLoader.TryInstantiateModel("Floor2_CAD", "f2_laptop", _deployedBaitProp.transform);
                    if (laptop == null)
                        Debug.LogError("Wi-Fi bait CAD missing from GameAssetRegistry: Floor2_CAD/f2_laptop");
                    else
                    {
                        laptop.name = "WifiBaitLaptopCAD";
                        laptop.transform.localPosition = Vector3.up * .006f;
                        foreach (var collider in laptop.GetComponentsInChildren<Collider>()) Destroy(collider);
                    }
                }

                var lightGo = new GameObject("WifiBeaconLight");
                lightGo.transform.SetParent(_deployedBaitProp.transform, false);
                lightGo.transform.localPosition = pocket ? new Vector3(0f, .10f, .094f) : new Vector3(0f, 0.35f, 0f);
                _baitLight = lightGo.AddComponent<Light>();
                _baitLight.type = LightType.Point;
                _baitLight.color = new Color(0.25f, 0.90f, 1.0f);
                _baitLight.range = pocket ? .43f : 1.2f;
                _baitLight.intensity = .22f;
                _baitLight.shadows = LightShadows.None;
            }

            _deployedBaitProp.transform.position = worldPos;
            _deployedBaitProp.transform.rotation = Quaternion.Euler(0f, GameStateManager.Instance.ActiveBaitYaw, 0f);
            _deployedBaitProp.SetActive(true);
        }

        private void UpdateDeployedBaitVisual(GameStateManager gsm)
        {
            if (!gsm.FreeWifiBaitActive || gsm.ActiveBaitOrigin != WifiBaitOrigin.Portable)
            {
                if (_deployedBaitProp && _deployedBaitProp.activeSelf) _deployedBaitProp.SetActive(false);
                return;
            }

            if (!_deployedBaitProp || !_deployedBaitProp.activeSelf)
                SpawnOrMoveDeployedBaitProp(gsm.ActiveBaitPosition);
            if (_baitLight != null)
                _baitLight.intensity = (gsm.CurrentFloor == 1 ? .12f : 1f) * (.20f + .035f * Mathf.Sin(Time.time * 3f));
        }

        public void AddRecoil(float pitchKick, float yawKick)
        {
            _recoilOffset += new Vector2(yawKick * 0.4f, pitchKick * 0.5f);
        }

        public void AddCameraShake(float trauma)
        {
            _shakeTrauma = Mathf.Clamp01(_shakeTrauma + trauma);
        }

        public void AddFovKick(float kick)
        {
            _fovKick = Mathf.Clamp(_fovKick + kick, -4f, 9f);
        }

        public void TriggerHitstop(float seconds)
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;
            float dur = Mathf.Clamp(seconds, 0.025f, 0.055f);
            _impactShakeUntil = Time.unscaledTime + ImpactShakeSeconds;
            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(HitstopCoroutine(dur));
        }

        private IEnumerator HitstopCoroutine(float duration)
        {
            Time.timeScale = HitstopTimeScale;
            yield return new WaitForSecondsRealtime(duration);
            ReleaseHitstopTimeScale();
            _hitstopRoutine = null;
        }

        private void CancelHitstop()
        {
            _impactShakeUntil = 0f;
            if (_hitstopRoutine == null) return;
            StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = null;
            ReleaseHitstopTimeScale();
        }

        private void ReleaseHitstopTimeScale()
        {
            // A pause or lift may already have taken control of the clock.
            var gsm = GameStateManager.Instance;
            if (Time.timeScale == HitstopTimeScale && gsm != null && gsm.CurrentScreen == GameScreen.Playing)
            {
                Time.timeScale = 1f;
            }
        }

        private static bool IsF4PressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.f4Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F4);
#endif
        }

        private void TriggerLocalEmote(CoopEmoteKind emote, GameStateManager gsm)
        {
            _emoteCooldown = 0.45f;
            LanCoopSession.Instance?.BroadcastEmote(emote);

            string sfx = emote switch
            {
                CoopEmoteKind.Dance90s => "slot_win_fanfare",
                CoopEmoteKind.ComeHere => "radio_chirp",
                CoopEmoteKind.Facepalm => "land_thud",
                _ => "case_tick"
            };
            float pitch = emote switch
            {
                CoopEmoteKind.Facepalm => 0.75f,
                CoopEmoteKind.ComeHere => 1.2f,
                CoopEmoteKind.Dance90s => 1.15f,
                _ => 1.05f
            };
            StudioAudioSystem.Instance?.PlaySfx(sfx, 0.72f, pitch);

            string banner = emote switch
            {
                CoopEmoteKind.Point => LocalizationDB.T("Жест [F1]: Туда!", "Emote [F1]: Pointing ahead!"),
                CoopEmoteKind.Facepalm => LocalizationDB.T("Жест [F2]: Рукалицо...", "Emote [F2]: Facepalm..."),
                CoopEmoteKind.ComeHere => LocalizationDB.T("Жест [F3]: Все ко мне!", "Emote [F3]: Come here!"),
                CoopEmoteKind.Dance90s => LocalizationDB.T("Жест [F4]: Танцы 90-х!", "Emote [F4]: 90s Dance!"),
                _ => string.Empty
            };
            if (!string.IsNullOrEmpty(banner))
            {
                gsm?.RequestBanner(banner, 2.0f);
            }
        }

        public void ReviveFromDowned()
        {
            if (!IsDowned) return;
            IsDowned = false;
            DownedBleedoutTimer = 0f;
            _carriedByRemotePartner = false;
            Health = MaxHealth * 0.65f;
            Stamina = MaxStamina * 0.75f;
            SteamProximityVoice.Instance?.SetLocalKnockedOut(false);
            LanCoopSession.Instance?.NotifyLocalDowned(false);
            StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.85f, 1.15f);
            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.T("Напарник поднял тебя! (+65 HP)", "Partner revived you! (+65 HP)"),
                3.0f);
        }

        // Distance in open space. Use normal controller movement so walls and
        // player input can interrupt the recoil, without turning the camera.
        internal void ApplyReleaseRecoil(Vector3 travel)
        {
            travel.y = 0f;
            _externalImpulseVel += Vector3.ClampMagnitude(travel, 1.8f) * ImpulseDecayRate;
        }

        public void ApplySurfaceDrift(Vector3 velocityDelta)
        {
            velocityDelta.y = 0f;
            _externalImpulseVel = Vector3.ClampMagnitude(_externalImpulseVel + velocityDelta, 6f);
        }

        public void ApplyComedyKnockback(Vector3 impulse, string jokeLine)
        {
            _externalImpulseVel += impulse;
            if (impulse.y > 0.5f && _cc != null && _cc.isGrounded)
            {
                _verticalVel = Mathf.Max(_verticalVel, Mathf.Clamp(impulse.y, 2.2f, 5.5f));
            }
            _comedyRollTilt = UnityEngine.Random.value < 0.5f ? -14f : 14f;
            AddCameraShake(0.32f);
            AddFovKick(3.2f);
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.88f, 1.15f);
            if (!string.IsNullOrEmpty(jokeLine))
            {
                GameStateManager.Instance?.RequestBanner(jokeLine, 3.0f);
            }
        }

        public void TakeDamage(float amount, Vector3 sourceWorldPos)
        {
            if (DeveloperConsoleController.GodModeEnabled)
            {
                Health = MaxHealth;
                Stamina = MaxStamina;
                return;
            }
            var gsm = GameStateManager.Instance;
            if (amount <= 0f || gsm == null || gsm.CurrentScreen != GameScreen.Playing || IsDowned) return;

            float turretMult = gsm.GetActivePassiveStats().TurretDamageTakenMultiplier;
            if (!Mathf.Approximately(turretMult, 1f) && IsTurretOrHazardSource(sourceWorldPos))
            {
                amount *= turretMult;
            }

            _damageSlowTimer = _damageSlowDuration;
            DamageIndicatorAlpha = 1f;
            Health = Mathf.Max(0f, Health - amount);
            AddCameraShake(Mathf.Clamp01(amount / 45f));

            Vector3 toSource = sourceWorldPos - transform.position;
            toSource.y = 0f;
            if (toSource.sqrMagnitude > 0.001f)
            {
                Vector3 local = transform.InverseTransformDirection(toSource.normalized);
                LastDamageAngleDeg = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            }

            OnPlayerDamaged?.Invoke(amount);

            if (Health <= 0f)
            {
                bool coopAlive = LanCoopSession.Instance != null && LanCoopSession.Instance.ConnectedPlayerCount > 1;
                if (coopAlive)
                {
                    EnterDownedState(gsm);
                }
                else
                {
                    TriggerKnockout(gsm);
                }
            }
        }

        private void EnterDownedState(GameStateManager gsm)
        {
            CancelHitstop();
            IsDowned = true;
            DownedBleedoutTimer = DownedBleedoutDuration;
            _carriedByRemotePartner = false;
            ReleaseCarriedPartner(true);

            if (gsm != null && gsm.CarriedCoder is VibeCoderNPC carried)
            {
                Vector3 dropPos = transform.position + transform.forward * 0.8f;
                dropPos.y = 0.01f;
                gsm.CarriedCoder = null;
                carried.DropFromCarry(dropPos);
            }

            SteamProximityVoice.Instance?.SetLocalKnockedOut(true);
            LanCoopSession.Instance?.NotifyLocalDowned(true);
            StudioAudioSystem.Instance?.PlaySfx("land_thud", 0.95f, 0.72f);
            gsm?.RequestBanner(
                LocalizationDB.T(
                    "ТЫ УПАЛ! Ползи к напарнику — [E] поднять или [R] донести до Вероники!",
                    "YOU'RE DOWN! Crawl to your partner — [E] Revive or [R] Carry to Veronika!"),
                4.2f);
        }

        private void TriggerKnockout(GameStateManager gsm)
        {
            CancelHitstop();
            ReleaseCarriedPartner(true);
            if (gsm.CarriedCoder is VibeCoderNPC carried)
            {
                Vector3 dropPos = transform.position + transform.forward * 0.8f;
                dropPos.y = 0.01f;
                gsm.CarriedCoder = null;
                carried.DropFromCarry(dropPos);
            }
            int lost = gsm.ApplySoftWipe();
            gsm.LastKnockoutFine = lost;
            gsm.FailDefense();
            if (FloorThreatDirector.Instance) FloorThreatDirector.Instance.ClearRaid();
            if (ElevatorBossController.Instance) ElevatorBossController.Instance.ResetAfterKnockout();
            if (gsm.CurrentFloor == 1) VibeCoderNPC.EndOfficeChase(gameObject.scene);
            if (HowToVibeCoder.Floor2.Floor2Director.Instance) HowToVibeCoder.Floor2.Floor2Director.Instance.HandleKnockout();
            CampaignProgress.Active?.HandleKnockout();
            gsm.SetScreen(GameScreen.Knockout);
        }

        private static bool IsTurretOrHazardSource(Vector3 sourceWorldPos)
        {
            Collider[] cols = Physics.OverlapSphere(sourceWorldPos, 2.2f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                if (c.GetComponentInParent<VibeCoderNPC>() != null) return false;
                string n = c.name.ToLowerInvariant();
                string p = c.transform.root != null ? c.transform.root.name.ToLowerInvariant() : string.Empty;
                if (n.Contains("turret") || n.Contains("laser") || n.Contains("camera") || n.Contains("drone") || n.Contains("hazard") || n.Contains("missile") ||
                    p.Contains("turret") || p.Contains("laser") || p.Contains("camera") || p.Contains("drone") || p.Contains("hazard") || p.Contains("boss"))
                {
                    return true;
                }
            }
            return false;
        }

        public void RecoverFromKnockout()
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentScreen == GameScreen.Knockout)
            {
                RecoverAtReception(gsm);
            }
        }

        public void RecoverAtReception(GameStateManager gsm)
        {
            if (gsm == null) return;
            IsDowned = false;
            DownedBleedoutTimer = 0f;
            _carriedByRemotePartner = false;
            ReleaseCarriedPartner(true);
            SteamProximityVoice.Instance?.SetLocalKnockedOut(false);
            LanCoopSession.Instance?.NotifyLocalDowned(false);

            Health = MaxHealth;
            Stamina = MaxStamina;
            gsm.CoffeeCharges = 2;
            var floor2 = HowToVibeCoder.Floor2.Floor2Director.Instance;
            // After reporting to HR the player is already upstairs. Never send
            // them back through the basement tutorial facing the street.
            if (gsm.CurrentFloor == 1)
            {
                if (gsm.MetVeronika) Relocate(ReceptionRecovery, 0f, 2f);
                else Relocate(LobbyRespawn, 90f, 0f);
            }
            else Relocate(CampaignProgress.Active?.RespawnPosition ?? (floor2 ? floor2.EntryPosition : LobbyRespawn),
                CurrentYaw, CurrentPitch);
            gsm.SetScreen(GameScreen.Playing);
            if (gsm.CurrentFloor == 1) return;
            gsm.RequestBanner(LocalizationDB.T("Медпункт HR: снаряжение при тебе. Смена продолжается.", "HR Medical: your gear is intact. Shift continues."));
        }

        public void SetSensitivity(float sens)
        {
            MouseSensitivity = PlayerLookPreferences.StoreSensitivity(sens);
        }

        public void SetFov(float fov)
        {
            FieldOfView = PlayerLookPreferences.StoreFov(fov);
            if (PlayerCamera != null) PlayerCamera.fieldOfView = FieldOfView;
        }
    }
}
