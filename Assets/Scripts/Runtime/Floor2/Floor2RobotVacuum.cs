using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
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

        private static readonly Color PatrolLedColor = new Color(0.12f, 0.90f, 0.23f);
        private static readonly Color BumpLedColor = new Color(1.0f, 0.52f, 0.06f);
        private static readonly Color TurboLedColor = new Color(0.05f, 0.90f, 1f);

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
        [SerializeField, Min(1f)] private float escapeTurnMultiplier = 2f;

        [Header("Visual Rig")]
        [SerializeField] private Renderer ledRingRenderer;
        [SerializeField] private Transform bumperVisual;
        [SerializeField] private Transform[] sideBrushes = Array.Empty<Transform>();
        [SerializeField] private Transform[] driveWheels = Array.Empty<Transform>();

        private Rigidbody _rb;
        private MaterialPropertyBlock _ledBlock;
        private Material _litRingMaterial;
        private ParticleSystem _brushDust;
        private float _dustDistance;
        private float _clearRunTime;
        private bool TurboActive => _clearRunTime >= 4f;
        private PhysicsMaterial _glideMaterial;
        private float _hullBottomOffset;

        private float _targetYaw;
        private int _passDirection;
        private float _avoidTurnCooldown;
        private float _nextScrapeSparkTime;
        private float _backupTimer;
        private Vector3 _backupDirection;
        private Vector3 _progressAnchor;
        private float _stallTime;
        private float _kickRecoverTimer;
        private float _bumpChirpTimer;
        private float _ledAlertTimer;
        private Vector3 _bumperRestLocalPos;
        private bool _hasBumperRest;
        private float _bumperRecoil;
        private VacuumHousing _fittedChassis;

        private RaycastHit[] _rayHits = new RaycastHit[16];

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
            if (ledRingRenderer != null && ledRingRenderer.sharedMaterial != null &&
                !ledRingRenderer.sharedMaterial.IsKeywordEnabled("_EMISSION"))
            {
                _litRingMaterial = ledRingRenderer.material;
                _litRingMaterial.EnableKeyword("_EMISSION");
            }
            if (sideBrushes == null || sideBrushes.Length < 2) Array.Resize(ref sideBrushes, 2);
            _fittedChassis = VacuumHousing.Fit(transform, ledRingRenderer, bumperVisual, sideBrushes);
            for (int i = 0; i < 2; i++)
            {
                if (sideBrushes[i] != null) continue;
                string brushName = i == 0 ? "SideBrush_L" : "SideBrush_R";
                sideBrushes[i] = transform.Find(brushName) ?? CreateSideBrush(brushName, i == 0 ? -1f : 1f);
            }
            CreateBrushDust();
            if (driveWheels == null || driveWheels.Length == 0)
            {
                var wL = transform.Find("DriveWheel_L");
                var wR = transform.Find("DriveWheel_R");
                driveWheels = new[] { wL, wR };
            }
            if (bumperVisual != null)
            {
                _bumperRestLocalPos = bumperVisual.localPosition;
                _hasBumperRest = true;
            }

            _targetYaw = transform.eulerAngles.y;
            _passDirection = transform.forward.z >= 0f ? 1 : -1;
            _progressAnchor = _rb.position;
            ApplyLedVisual(PatrolLedColor, 1.35f);
        }

        private Transform CreateSideBrush(string brushName, float side)
        {
            // The corridor baker supplies the hull but not its brushes. Reuse its dark trim.
            var pivot = new GameObject(brushName).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(side * 0.17f, -0.053f, 0.115f);
            var trim = bumperVisual != null ? bumperVisual.GetComponent<Renderer>() : null;
            for (int i = 0; i < 3; i++)
            {
                var tuft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var collider = tuft.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                tuft.name = "Bristles";
                tuft.transform.SetParent(pivot, false);
                var sweep = Quaternion.Euler(0f, i * 120f, 0f);
                tuft.transform.localPosition = sweep * Vector3.forward * 0.059f;
                tuft.transform.localRotation = sweep * Quaternion.Euler(0f, side * 16f, 0f);
                tuft.transform.localScale = new Vector3(0.019f, 0.008f, 0.12f);
                if (trim != null) tuft.GetComponent<Renderer>().sharedMaterial = trim.sharedMaterial;
            }
            return pivot;
        }

        private void CreateBrushDust()
        {
            var outlet = new GameObject("BrushDust").transform;
            outlet.SetParent(transform, false);
            outlet.localPosition = new Vector3(0f, _fittedChassis != null ? VacuumHousing.Ground + .014f : -.048f, -.22f);
            outlet.localRotation = Quaternion.LookRotation(Vector3.back + Vector3.up * 0.45f);
            _brushDust = outlet.gameObject.AddComponent<ParticleSystem>();
            var main = _brushDust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 18;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.09f, 0.23f);
            main.startColor = new Color(0.72f, 0.68f, 0.60f, 0.48f);
            var emission = _brushDust.emission;
            emission.rateOverTime = 0f;
            var shape = _brushDust.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.055f;
            shape.angle = 22f;
            var size = _brushDust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            _brushDust.GetComponent<ParticleSystemRenderer>().sharedMaterial = BossOrdnance.Profile(0);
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
                if (col == null) continue;
                col.sharedMaterial = _glideMaterial;
                if (col.enabled && col.gameObject.activeInHierarchy && !col.isTrigger)
                    _hullBottomOffset = Mathf.Min(_hullBottomOffset, col.bounds.min.y - _rb.position.y);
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
            _bumpChirpTimer = Mathf.Max(0f, _bumpChirpTimer - dt);
            _ledAlertTimer = Mathf.Max(0f, _ledAlertTimer - dt);

            float speed = _rb != null ? new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.z).magnitude : 0f;
            if (_kickRecoverTimer <= 0f && speed > 0.1f)
            {
                _dustDistance += speed * dt;
                if (_dustDistance >= 0.32f)
                {
                    _dustDistance = 0f;
                    _brushDust.Emit(TurboActive ? 4 : 2);
                }
            }
            for (int i = 0; i < sideBrushes.Length; i++)
            {
                if (sideBrushes[i] == null) continue;
                float dir = (i & 1) == 0 ? 1f : -1f;
                float sweepSpeed = (TurboActive ? 440f : 220f) + speed * 260f;
                sideBrushes[i].Rotate(Vector3.up, dir * sweepSpeed * dt, Space.Self);
            }

            if (_fittedChassis != null)
                _fittedChassis.Roll(driveWheels);
            else
                foreach (var wheel in driveWheels)
                    if (wheel) wheel.Rotate(Vector3.right, speed * 520f * dt, Space.Self);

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
            _avoidTurnCooldown = Mathf.Max(0f, _avoidTurnCooldown - dt);

            if (_kickRecoverTimer > 0f)
            {
                _kickRecoverTimer = Mathf.Max(0f, _kickRecoverTimer - dt);
                _progressAnchor = _rb.position;
                _stallTime = 0f;
                if (_avoidTurnCooldown <= 0f)
                {
                    // Let the shove land, then catch the skid without cancelling the little hop.
                    if (_kickRecoverTimer < kickRecoverySeconds * 0.4f)
                    {
                        SteerHorizontalVelocity(Vector3.zero, dt, 14f);
                        RotateTowardTargetYaw(dt, escapeTurnMultiplier);
                    }
                    return;
                }
            }

            RecoverIfStalled(dt);
            float clearThrottle = _backupTimer > 0f ? 0f : EvaluateCorridorBoundsAndSensors();
            if (_backupTimer > 0f)
            {
                _backupTimer = Mathf.Max(0f, _backupTimer - dt);
                bool retreatBlocked = CastObstacle(_backupDirection, 0.35f, out _);
                SteerHorizontalVelocity(retreatBlocked ? Vector3.zero : _backupDirection * cruiseSpeed, dt, 18f);
                RotateTowardTargetYaw(dt, escapeTurnMultiplier);
                return;
            }

            float headingError = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, _targetYaw));
            float turnThrottle = Mathf.InverseLerp(85f, 20f, headingError);
            RotateTowardTargetYaw(dt, _avoidTurnCooldown > 0f ? escapeTurnMultiplier : 1f);
            _rb.WakeUp();
            // Short turbo sweeps only on straight, unobstructed stretches of the runner.
            bool clearRun = cruiseSpeed > 0f && clearThrottle >= 1f && headingError < 12f && _avoidTurnCooldown <= 0f && _ledAlertTimer <= 0f;
            _clearRunTime = clearRun ? Mathf.Repeat(_clearRunTime + dt, 6f) : 0f;
            float sweepSpeed = TurboActive ? cruiseSpeed * 1.5f : cruiseSpeed;
            SteerHorizontalVelocity(transform.forward * (sweepSpeed * clearThrottle * turnThrottle), dt, 6.5f);
        }

        private void RecoverIfStalled(float dt)
        {
            // A low obstacle can hold the hull below the probes without another collision-enter event.
            Vector3 travel = _rb.position - _progressAnchor;
            travel.y = 0f;
            float minTravel = Mathf.Min(0.1f, cruiseSpeed * 0.25f);
            if (cruiseSpeed <= 0f || travel.sqrMagnitude >= minTravel * minTravel)
            {
                _progressAnchor = _rb.position;
                _stallTime = 0f;
                return;
            }

            _stallTime += dt;
            float turnTime = EscapeTurnTime(180f);
            if (_stallTime < turnTime + 1f) return;

            _stallTime = 0f;
            _passDirection = -_passDirection;
            _targetYaw = _rb.rotation.eulerAngles.y + 180f;
            _avoidTurnCooldown = turnTime + 0.8f;
            BeginRetreat(-transform.forward);
            TriggerBumpAlert(0.5f);
        }

        private float EscapeTurnTime(float degrees)
        {
            return degrees / Mathf.Max(1f, turnSpeedDeg * escapeTurnMultiplier);
        }

        private void BeginRetreat(Vector3 direction)
        {
            // Hold the original clearance direction while the chassis pivots.
            _backupDirection = direction;
            _backupTimer = 0.22f;
        }

        private float EvaluateCorridorBoundsAndSensors()
        {
            // Return along the other side of the runner instead of retracing the same strip.
            Vector3 pos = _rb.position;
            float endZ = Mathf.Max(0.35f, patrolHalfExtents.y - sensorDistance);
            if (_passDirection * (pos.z - patrolCenter.z) >= endZ)
                _passDirection = -_passDirection;
            float laneX = patrolCenter.x + _passDirection * patrolHalfExtents.x * 0.52f;
            Vector3 course = new Vector3(laneX - pos.x, 0f, Mathf.Clamp(
                patrolCenter.z + _passDirection * endZ - pos.z, -1.5f, 1.5f));
            bool frontBlocked = CastObstacle(transform.forward, sensorDistance, out float frontDist);
            if (_avoidTurnCooldown <= 0f && frontBlocked)
            {
                bool leftBlocked = CastObstacle(Quaternion.Euler(0f, -55f, 0f) * transform.forward, sensorDistance, out float leftDist);
                bool rightBlocked = CastObstacle(Quaternion.Euler(0f, 55f, 0f) * transform.forward, sensorDistance, out float rightDist);
                float preferredSide = Vector3.Dot(transform.right, patrolCenter - pos);
                float side = Mathf.Abs(rightDist - leftDist) > 0.05f ? Mathf.Sign(rightDist - leftDist) : Mathf.Sign(preferredSide);
                bool boxedIn = leftBlocked && rightBlocked;
                if (boxedIn && _passDirection * transform.forward.z > 0.5f)
                    _passDirection = -_passDirection;
                float turn = boxedIn ? 125f : 68f;
                _targetYaw = transform.eulerAngles.y + side * turn;
                // Finish turning and gain side clearance before reacquiring the cleaning lane.
                _avoidTurnCooldown = EscapeTurnTime(turn) + 0.8f;
                TriggerBumpAlert(0.5f);

                if (frontDist < 0.34f)
                {
                    BeginRetreat(-transform.forward);
                    _bumperRecoil = 0.012f;
                    PlayChirp("land_thud", 0.32f, 1.15f);
                }
            }
            else if (_avoidTurnCooldown <= 0f && course.sqrMagnitude > 0.0001f)
            {
                _targetYaw = Quaternion.LookRotation(course).eulerAngles.y;
            }
            return frontBlocked ? Mathf.InverseLerp(0.28f, sensorDistance, frontDist) : 1f;
        }

        private bool CastObstacle(Vector3 dir, float distance, out float closestDist)
        {
            closestDist = distance;
            // Measure from the collision hull, not the floating visual pivot.
            Vector3 origin = _rb.position + Vector3.up * (_hullBottomOffset + sensorHeight);
            // Sweep across the bumper rather than letting a chair leg miss a centre-line probe.
            Vector3 halfBumper = Vector3.Cross(Vector3.up, dir.normalized) * 0.15f;
            int count;
            while (true)
            {
                count = Physics.CapsuleCastNonAlloc(origin - halfBumper, origin + halfBumper,
                    bumperCheckRadius, dir, _rayHits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
                if (count < _rayHits.Length) break;
                // A full buffer can contain only floor/self hits or omit the nearest obstacle.
                _rayHits = new RaycastHit[_rayHits.Length * 2];
            }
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
            float currentYaw = _rb.rotation.eulerAngles.y;
            float nextYaw = Mathf.MoveTowardsAngle(currentYaw, _targetYaw, turnSpeedDeg * speedMultiplier * dt);
            _rb.MoveRotation(Quaternion.Euler(0f, nextYaw, 0f));
        }

        /// <summary>
        /// Called by PlayerFPSController.OnControllerColliderHit when the player walks or sprints into the vacuum.
        /// </summary>
        public void OnPlayerBumped(Vector3 pushDir, float playerSpeed)
        {
            // The controller can report a contact every frame; one impact must not stack impulses.
            if (!isActiveAndEnabled || _kickRecoverTimer > 0f) return;
            Vector3 flatDir = new Vector3(pushDir.x, 0f, pushDir.z);
            if (flatDir.sqrMagnitude < 0.001f) flatDir = transform.forward;
            flatDir.Normalize();

            bool hardKick = playerSpeed >= hardKickThresholdSpeed;
            _kickRecoverTimer = Mathf.Max(_kickRecoverTimer, hardKick ? kickRecoverySeconds : kickRecoverySeconds * 0.65f);
            _bumperRecoil = 0.016f;

            _backupTimer = 0f;
            _avoidTurnCooldown = 0f;

            if (_rb != null)
            {
                _rb.WakeUp();
                _rb.AddForce(flatDir * (Mathf.Clamp(playerSpeed, 1.35f, 5.4f) * 0.45f), ForceMode.VelocityChange);
                if (hardKick && _bumpChirpTimer <= 0f && _rb.linearVelocity.y < 0.4f)
                {
                    _rb.AddForce(Vector3.up * 0.55f, ForceMode.VelocityChange);
                }
            }

            TriggerBumpAlert(0.75f);
            if (hardKick)
            {
                var contact = transform.position - flatDir * .22f;
                if (_fittedChassis != null) contact.y += VacuumHousing.Ground + .064f;
                ShowScrapeSparks(contact, -flatDir, playerSpeed);
            }
            PlayBumpChirp(hardKick);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!isActiveAndEnabled || collision == null || collision.collider == null) return;

            var player = collision.collider.GetComponentInParent<PlayerFPSController>();
            if (player != null)
            {
                Vector3 pushDir = transform.position - player.transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = transform.forward;
                pushDir.Normalize();

                OnPlayerBumped(pushDir, player.HorizontalSpeed);
                return;
            }

            // A furniture collider can report a floor-like contact before its side contact.
            ContactPoint sideContact = default;
            float impactSpeed = -1f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                if (Mathf.Abs(contact.normal.y) >= 0.55f) continue;
                float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
                if (speed <= impactSpeed) continue;
                impactSpeed = speed;
                sideContact = contact;
            }
            if (impactSpeed < 0f) return;
            TriggerBumpAlert(0.45f);
            if (impactSpeed >= 0.9f)
                ShowScrapeSparks(sideContact.point, sideContact.normal, impactSpeed);

            Vector3 away = Vector3.ProjectOnPlane(sideContact.normal, Vector3.up).normalized;
            // A real contact takes precedence over a sensor turn, including a wall hit mid-kick.
            if (_backupTimer > 0f && Vector3.Dot(_backupDirection, away) > 0.5f) return;
            Vector3 forward = transform.forward;
            float approach = Vector3.Dot(forward, away);
            if (_kickRecoverTimer <= 0f && _backupTimer <= 0f && approach >= 0f) return;
            Vector3 exit = (approach < 0f ? Vector3.Reflect(forward, away) : forward) + away * 0.35f;
            _targetYaw = Quaternion.LookRotation(exit).eulerAngles.y;
            float turn = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, _targetYaw));
            _avoidTurnCooldown = EscapeTurnTime(turn) + 0.35f;
            BeginRetreat(away);
            _bumperRecoil = 0.014f;
            PlayChirp("land_thud", 0.28f, 1.15f);
        }

        private void ShowScrapeSparks(Vector3 point, Vector3 normal, float impactSpeed)
        {
            if (Time.time < _nextScrapeSparkTime) return;
            _nextScrapeSparkTime = Time.time + 0.55f;
            int count = Mathf.RoundToInt(Mathf.Lerp(6f, 10f, Mathf.InverseLerp(0.9f, 4.8f, impactSpeed)));
            CombatJuiceVFX.Instance?.SpawnImpactSparks(point, normal + Vector3.up * 0.45f, count, BumpLedColor);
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

        private void TriggerBumpAlert(float duration)
        {
            _clearRunTime = 0f;
            _ledAlertTimer = Mathf.Max(_ledAlertTimer, duration);
        }

        private void UpdateStatusLed()
        {
            if (ledRingRenderer == null || _ledBlock == null) return;
            if (_ledAlertTimer > 0f)
            {
                float pulse = 1.4f + 0.8f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
                ApplyLedVisual(BumpLedColor, pulse);
            }
            else
            {
                float breathe = 1.0f + 0.35f * Mathf.Sin(Time.time * 2.6f);
                ApplyLedVisual(TurboActive ? TurboLedColor : PatrolLedColor, breathe);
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
            if (_litRingMaterial != null) Destroy(_litRingMaterial);
            if (_glideMaterial != null)
            {
                Destroy(_glideMaterial);
                _glideMaterial = null;
            }
        }
    }
}
