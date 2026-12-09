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
        private AudioSource _localAudio;
        private MaterialPropertyBlock _ledBlock;
        private AudioClip _happyChirpClip;
        private AudioClip _startledChirpClip;
        private AudioClip _softBumperClickClip;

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

            _localAudio = GetComponent<AudioSource>();
            if (_localAudio == null) _localAudio = gameObject.AddComponent<AudioSource>();
            _localAudio.playOnAwake = false;
            _localAudio.spatialBlend = 1f;
            _localAudio.minDistance = 1.2f;
            _localAudio.maxDistance = 14f;
            _localAudio.volume = 0.65f;

            _targetYaw = transform.eulerAngles.y;
            BuildProceduralChirps();
            ApplyLedVisual(PatrolLedColor, 1.35f);
        }

        private void ConfigureRigidbody()
        {
            _rb.mass = 4.2f;
            _rb.linearDamping = 2.8f;
            _rb.angularDamping = 4.5f;
            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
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
                    PlayChirp(_softBumperClickClip, 0.32f, 1.0f);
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

            if (hardKick && _bumpChirpTimer <= 0f && _rb != null && _rb.linearVelocity.y < 0.4f)
            {
                _rb.AddForce(Vector3.up * 0.55f, ForceMode.VelocityChange);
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
                    PlayChirp(_softBumperClickClip, 0.28f, 0.96f);
                }
            }
        }

        private void PlayBumpChirp(bool startled)
        {
            if (_bumpChirpTimer > 0f) return;
            _bumpChirpTimer = bumpChirpCooldown;
            AudioClip clip = startled ? _startledChirpClip : _happyChirpClip;
            float pitch = UnityEngine.Random.Range(0.95f, 1.07f);
            PlayChirp(clip, 0.78f, pitch);
        }

        private void PlayChirp(AudioClip clip, float volumeScale, float pitch)
        {
            if (clip == null) return;
            if (StudioAudioSystem.Instance != null)
            {
                StudioAudioSystem.Instance.PlaySfxAtPoint(clip, transform.position, volumeScale, pitch);
                return;
            }
            if (_localAudio != null)
            {
                _localAudio.pitch = pitch;
                _localAudio.PlayOneShot(clip, volumeScale);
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

        private void BuildProceduralChirps()
        {
            _happyChirpClip = CreateToneSequenceClip("vacuum_chirp_happy", 0.24f, (t) =>
            {
                // Crisp friendly ascending two-note robot beep (880 Hz -> 1318 Hz)
                if (t < 0.095f)
                {
                    float env = Mathf.Sin((t / 0.095f) * Mathf.PI);
                    return Mathf.Sin(2f * Mathf.PI * 880f * t) * env * 0.65f;
                }
                if (t >= 0.115f)
                {
                    float localT = t - 0.115f;
                    float env = Mathf.Sin(Mathf.Clamp01(localT / 0.125f) * Mathf.PI);
                    return Mathf.Sin(2f * Mathf.PI * 1318.5f * localT) * env * 0.72f;
                }
                return 0f;
            });

            _startledChirpClip = CreateToneSequenceClip("vacuum_chirp_startled", 0.28f, (t) =>
            {
                // Descending startled robot chirp (1180 Hz -> 520 Hz)
                float env = Mathf.Exp(-t * 8.5f) * Mathf.Clamp01(t / 0.01f);
                float freq = Mathf.Lerp(1180f, 520f, Mathf.Clamp01(t / 0.22f));
                float mod = 1f + 0.12f * Mathf.Sin(2f * Mathf.PI * 36f * t);
                return Mathf.Sin(2f * Mathf.PI * freq * mod * t) * env * 0.78f;
            });

            _softBumperClickClip = CreateToneSequenceClip("vacuum_bumper_click", 0.09f, (t) =>
            {
                float env = Mathf.Exp(-t * 42f);
                return Mathf.Sin(2f * Mathf.PI * 640f * t) * env * 0.45f;
            });
        }

        private void OnDestroy()
        {
            if (_happyChirpClip != null) Destroy(_happyChirpClip);
            if (_startledChirpClip != null) Destroy(_startledChirpClip);
            if (_softBumperClickClip != null) Destroy(_softBumperClickClip);
        }

        private static AudioClip CreateToneSequenceClip(string name, float durationSeconds, Func<float, float> sampleFn)
        {
            const int sampleRate = 22050;
            int samplesCount = Mathf.Max(256, Mathf.RoundToInt(sampleRate * durationSeconds));
            float[] data = new float[samplesCount];
            for (int i = 0; i < samplesCount; i++)
            {
                float t = i / (float)sampleRate;
                data[i] = Mathf.Clamp(sampleFn(t), -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, samplesCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
