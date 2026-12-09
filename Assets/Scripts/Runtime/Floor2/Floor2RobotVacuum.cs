using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Low-profile commercial robot vacuum patrolling the Floor 2 corridor runner.
    /// Features raycast/bumper obstacle avoidance (walls, sofas, tables, clutter),
    /// spinning side brushes &amp; drive wheels, MaterialPropertyBlock LED status ring,
    /// gentle pushable/kickable Rigidbody physics, and audible beep/chirp SFX when bumped.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Floor2RobotVacuum : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly Color PatrolLedColor = new Color(0.14f, 0.92f, 0.78f, 1f);
        private static readonly Color AvoidLedColor = new Color(1.0f, 0.65f, 0.14f, 1f);
        private static readonly Color BumpLedColor = new Color(1.0f, 0.34f, 0.18f, 1f);

        [Header("Patrol Corridor Bounds")]
        [SerializeField] private Vector3 patrolCenter = new Vector3(0f, 0.016f, 4.0f);
        [SerializeField] private Vector2 patrolHalfExtents = new Vector2(1.95f, 11.2f);
        [SerializeField] private float cruiseSpeed = 0.62f;
        [SerializeField] private float turnSpeedDeg = 125f;

        [Header("Obstacle & Bumper Sensors")]
        [SerializeField] private float sensorDistance = 0.72f;
        [SerializeField] private float sensorHeight = 0.085f;
        [SerializeField] private float bumperCheckRadius = 0.055f;
        [SerializeField] private LayerMask obstacleMask = ~0;

        [Header("Physics & Bump Response")]
        [SerializeField] private float bumpChirpCooldown = 0.55f;
        [SerializeField] private float kickRecoverySeconds = 0.48f;
        [SerializeField] private float hardKickThresholdSpeed = 2.4f;

        [Header("Visual Rig")]
        [SerializeField] private Renderer ledRingRenderer;
        [SerializeField] private Transform bumperVisual;
        [SerializeField] private Transform[] sideBrushes = Array.Empty<Transform>();
        [SerializeField] private Transform[] driveWheels = Array.Empty<Transform>();

        private Rigidbody _rb;
        private MaterialPropertyBlock _ledBlock;
        private PhysicsMaterial _glideMaterial;

        private float _targetYaw;
        private float _avoidTurnCooldown;
        private float _backupTimer;
        private float _kickRecoverTimer;
        private float _bumpChirpTimer;
        private float _ledAlertTimer;
        private Color _ledAlertColor = AvoidLedColor;
        private Vector3 _bumperRestLocalPos;
        private bool _hasBumperRest;
        private float _bumperRecoil;

        private readonly RaycastHit[] _rayHits = new RaycastHit[4];

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
            EnsureNonStaticProbeLighting();

            _ledBlock = new MaterialPropertyBlock();
            if (ledRingRenderer == null)
            {
                var ledTf = transform.Find("LedStatusRing");
                if (ledTf != null) ledRingRenderer = ledTf.GetComponent<Renderer>();
            }
            if (bumperVisual == null)
            {
                bumperVisual = transform.Find("FrontBumper");
            }
            if (sideBrushes == null || sideBrushes.Length == 0)
            {
                var bL = transform.Find("SideBrush_L");
                var bR = transform.Find("SideBrush_R");
                if (bL != null && bR != null) sideBrushes = new[] { bL, bR };
            }
            if (driveWheels == null || driveWheels.Length == 0)
            {
                var wL = transform.Find("DriveWheel_L");
                var wR = transform.Find("DriveWheel_R");
                if (wL != null && wR != null) driveWheels = new[] { wL, wR };
            }
            if (bumperVisual != null)
            {
                _bumperRestLocalPos = bumperVisual.localPosition;
                _hasBumperRest = true;
            }

            _targetYaw = transform.eulerAngles.y;
            ApplyLedVisual(PatrolLedColor, 1.35f);
        }

        private void ConfigureRigidbody()
        {
            _rb.mass = 4.2f;
            _rb.linearDamping = 1.2f;
            _rb.angularDamping = 4.5f;
            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            _glideMaterial = new PhysicsMaterial("VacuumGlide")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                if (col != null) col.sharedMaterial = _glideMaterial;
            }
        }

        private void EnsureNonStaticProbeLighting()
        {
#if UNITY_EDITOR
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null) continue;
                r.receiveGI = ReceiveGI.LightProbes;
            }
#endif
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _avoidTurnCooldown = Mathf.Max(0f, _avoidTurnCooldown - dt);
            _bumpChirpTimer = Mathf.Max(0f, _bumpChirpTimer - dt);
            _ledAlertTimer = Mathf.Max(0f, _ledAlertTimer - dt);

            float speed = _rb != null ? new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.z).magnitude : 0f;
            for (int i = 0; i < sideBrushes.Length; i++)
            {
                if (sideBrushes[i] == null) continue;
                float dir = (i & 1) == 0 ? 1f : -1f;
                sideBrushes[i].Rotate(Vector3.up, dir * (220f + speed * 260f) * dt, Space.Self);
            }

            for (int i = 0; i < driveWheels.Length; i++)
            {
                if (driveWheels[i] == null) continue;
                driveWheels[i].Rotate(Vector3.right, speed * 520f * dt, Space.Self);
            }

            if (_hasBumperRest && bumperVisual != null)
            {
                _bumperRecoil = Mathf.MoveTowards(_bumperRecoil, 0f, dt * 0.08f);
                bumperVisual.localPosition = _bumperRestLocalPos + Vector3.back * _bumperRecoil;
            }

            UpdateStatusLed();
        }

        private void FixedUpdate()
        {
            if (_rb == null) return;
            float dt = Time.fixedDeltaTime;

            if (_kickRecoverTimer > 0f)
            {
                _kickRecoverTimer = Mathf.Max(0f, _kickRecoverTimer - dt);
                _targetYaw = transform.eulerAngles.y;
                return;
            }

            if (_backupTimer > 0f)
            {
                _backupTimer = Mathf.Max(0f, _backupTimer - dt);
                SteerHorizontalVelocity(-transform.forward * (cruiseSpeed * 0.55f), dt, 7.5f);
                RotateTowardTargetYaw(dt, 1.35f);
                return;
            }

            EvaluateCorridorBoundsAndSensors();
            RotateTowardTargetYaw(dt, 1f);
            _rb.WakeUp();
            SteerHorizontalVelocity(transform.forward * cruiseSpeed, dt, 6.5f);
        }

        private void EvaluateCorridorBoundsAndSensors()
        {
            Vector3 pos = transform.position;
            float dx = pos.x - patrolCenter.x;
            float dz = pos.z - patrolCenter.z;

            if ((Mathf.Abs(dx) > patrolHalfExtents.x || Mathf.Abs(dz) > patrolHalfExtents.y) && _avoidTurnCooldown <= 0f)
            {
                Vector3 toCenter = new Vector3(
                    Mathf.Abs(dx) > patrolHalfExtents.x ? -Mathf.Sign(dx) : transform.forward.x,
                    0f,
                    Mathf.Abs(dz) > patrolHalfExtents.y ? -Mathf.Sign(dz) : transform.forward.z);
                if (toCenter.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, toCenter.normalized) < 0.45f)
                {
                    _targetYaw = Quaternion.LookRotation(toCenter.normalized, Vector3.up).eulerAngles.y + UnityEngine.Random.Range(-18f, 18f);
                    _avoidTurnCooldown = 0.55f;
                    return;
                }
            }

            bool frontBlocked = CastObstacle(transform.forward, sensorDistance, out float frontDist);
            if (!frontBlocked) return;

            if (_avoidTurnCooldown <= 0f)
            {
                Vector3 leftDir = Quaternion.Euler(0f, -38f, 0f) * transform.forward;
                Vector3 rightDir = Quaternion.Euler(0f, 38f, 0f) * transform.forward;
                bool leftBlocked = CastObstacle(leftDir, sensorDistance * 1.15f, out float leftDist);
                bool rightBlocked = CastObstacle(rightDir, sensorDistance * 1.15f, out float rightDist);

                float turnDelta;
                if (leftBlocked && !rightBlocked)
                    turnDelta = UnityEngine.Random.Range(58f, 92f);
                else if (rightBlocked && !leftBlocked)
                    turnDelta = -UnityEngine.Random.Range(58f, 92f);
                else if (!leftBlocked && !rightBlocked)
                    turnDelta = (leftDist >= rightDist ? -1f : 1f) * UnityEngine.Random.Range(55f, 85f);
                else
                    turnDelta = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * UnityEngine.Random.Range(115f, 155f);

                _targetYaw = Mathf.Repeat(_targetYaw + turnDelta, 360f);
                _avoidTurnCooldown = 0.45f;
                TriggerLedAlert(AvoidLedColor, 0.5f);

                if (frontDist < 0.34f)
                {
                    _backupTimer = 0.22f;
                    _bumperRecoil = 0.012f;
                    PlayChirp("land_thud", 0.32f, 1.15f);
                }
            }
        }

        private bool CastObstacle(Vector3 dir, float distance, out float closestDist)
        {
            closestDist = distance;
            Vector3 origin = transform.position + Vector3.up * sensorHeight;
            int count = Physics.SphereCastNonAlloc(origin, bumperCheckRadius, dir.normalized, _rayHits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
            bool hitAny = false;
            for (int i = 0; i < count; i++)
            {
                var hit = _rayHits[i];
                if (hit.collider == null) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.rigidbody == _rb) continue;
                // Ignore floor surfaces below horizontal normal threshold
                if (hit.normal.y > 0.65f) continue;

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    hitAny = true;
                }
            }
            return hitAny;
        }

        private void SteerHorizontalVelocity(Vector3 targetHorizVel, float dt, float responsiveness)
        {
            Vector3 vel = _rb.linearVelocity;
            Vector3 currentHoriz = new Vector3(vel.x, 0f, vel.z);
            Vector3 nextHoriz = Vector3.Lerp(currentHoriz, targetHorizVel, 1f - Mathf.Exp(-responsiveness * dt));
            _rb.linearVelocity = new Vector3(nextHoriz.x, vel.y, nextHoriz.z);
        }

        private void RotateTowardTargetYaw(float dt, float speedMultiplier)
        {
            float currentYaw = transform.eulerAngles.y;
            float nextYaw = Mathf.MoveTowardsAngle(currentYaw, _targetYaw, turnSpeedDeg * speedMultiplier * dt);
            _rb.MoveRotation(Quaternion.Euler(0f, nextYaw, 0f));
        }

        /// <summary>
        /// Called by PlayerFPSController.OnControllerColliderHit when the player walks or sprints into the vacuum.
        /// </summary>
        public void OnPlayerBumped(Vector3 pushDir, float playerSpeed)
        {
            Vector3 flatDir = new Vector3(pushDir.x, 0f, pushDir.z);
            if (flatDir.sqrMagnitude < 0.001f) flatDir = transform.forward;
            flatDir.Normalize();

            bool hardKick = playerSpeed >= hardKickThresholdSpeed;
            _kickRecoverTimer = Mathf.Max(_kickRecoverTimer, hardKick ? kickRecoverySeconds : kickRecoverySeconds * 0.65f);
            _bumperRecoil = 0.016f;

            // Deflect target patrol yaw away from the bump direction so it steers clear naturally
            _targetYaw = Quaternion.LookRotation(flatDir, Vector3.up).eulerAngles.y + UnityEngine.Random.Range(-28f, 28f);

            if (_rb != null)
            {
                _rb.WakeUp();
                _rb.AddForce(flatDir * (Mathf.Clamp(playerSpeed, 1.35f, 5.4f) * 0.45f), ForceMode.VelocityChange);
                if (hardKick && _bumpChirpTimer <= 0f && _rb.linearVelocity.y < 0.4f)
                {
                    _rb.AddForce(Vector3.up * 0.55f, ForceMode.VelocityChange);
                }
            }

            TriggerLedAlert(BumpLedColor, 0.75f);
            PlayBumpChirp(hardKick);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.collider == null) return;

            var player = collision.collider.GetComponentInParent<PlayerFPSController>();
            if (player != null)
            {
                Vector3 pushDir = transform.position - player.transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = transform.forward;
                pushDir.Normalize();

                float speed = Mathf.Clamp(player.HorizontalSpeed, 1.35f, 5.4f);
                if (_rb != null && _kickRecoverTimer <= 0.05f)
                {
                    _rb.AddForce(pushDir * (speed * 0.55f), ForceMode.VelocityChange);
                }
                OnPlayerBumped(pushDir, player.HorizontalSpeed);
                return;
            }

            // React cleanly to walls, furniture, or kicked corridor props
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.GetContact(0);
                if (contact.normal.y < 0.55f && _avoidTurnCooldown <= 0f)
                {
                    Vector3 reflect = Vector3.Reflect(transform.forward, new Vector3(contact.normal.x, 0f, contact.normal.z).normalized);
                    if (reflect.sqrMagnitude > 0.01f)
                        _targetYaw = Quaternion.LookRotation(reflect.normalized, Vector3.up).eulerAngles.y;
                    else
                        _targetYaw = Mathf.Repeat(_targetYaw + 130f, 360f);

                    _avoidTurnCooldown = 0.45f;
                    _backupTimer = 0.16f;
                    _bumperRecoil = 0.014f;
                    TriggerLedAlert(AvoidLedColor, 0.45f);
                    PlayChirp("land_thud", 0.28f, 1.15f);
                }
            }
        }

        private void PlayBumpChirp(bool startled)
        {
            if (_bumpChirpTimer > 0f) return;
            _bumpChirpTimer = bumpChirpCooldown;
            string sfxName = startled ? "ui_click" : "ui_hover";
            float pitch = UnityEngine.Random.Range(0.95f, 1.07f);
            PlayChirp(sfxName, 0.78f, pitch);
        }

        private void PlayChirp(string clipName, float volumeScale, float pitch)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (StudioAudioSystem.Instance != null)
            {
                StudioAudioSystem.Instance.PlaySfxAtPoint(clipName, transform.position, volumeScale, pitch);
            }
        }

        private void TriggerLedAlert(Color color, float duration)
        {
            _ledAlertColor = color;
            _ledAlertTimer = Mathf.Max(_ledAlertTimer, duration);
        }

        private void UpdateStatusLed()
        {
            if (ledRingRenderer == null || _ledBlock == null) return;
            if (_ledAlertTimer > 0f)
            {
                float pulse = 1.4f + 0.8f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
                ApplyLedVisual(_ledAlertColor, pulse);
            }
            else
            {
                float breathe = 1.0f + 0.35f * Mathf.Sin(Time.time * 2.6f);
                ApplyLedVisual(PatrolLedColor, breathe);
            }
        }

        private void ApplyLedVisual(Color color, float emissionBoost)
        {
            if (ledRingRenderer == null || _ledBlock == null) return;
            _ledBlock.SetColor(BaseColorId, color);
            _ledBlock.SetColor(EmissionColorId, color * emissionBoost);
            ledRingRenderer.SetPropertyBlock(_ledBlock);
        }

        private void OnDestroy()
        {
            if (_glideMaterial != null)
            {
                Destroy(_glideMaterial);
                _glideMaterial = null;
            }
        }
    }
}
