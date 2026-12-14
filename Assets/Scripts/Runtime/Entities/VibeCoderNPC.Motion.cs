using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class VibeCoderNPC
    {
        // The player moves in Update. Its LateUpdate is the sole writer of the local
        // shoulder pose. Remote replicas and cargo owned by a drone have other anchors.
        internal bool LocalHirePose => !IsEnforcer && !IsGuru && _aaaAnimation && VisualRoot &&
            GameStateManager.Instance && GameStateManager.Instance.CurrentFloor == 1 &&
            (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive);

        // Keep the last clear approach, not a reservation: another hire or the
        // player can still walk into it and invalidate the corridor.
        private Vector3 _lureSlot;
        private Vector3 _lureCentre;
        private Vector3 _lureVia;
        private float _nextLureSearch;
        private const float LureRadius = 1.75f;
        private const float LureInset = .08f;

        private bool TryLureApproach(Vector3 centre, out Vector3 slot)
        {
            Vector3 origin = transform.position;
            centre.y = origin.y;
            slot = default;
            if (_lureCentre == centre && _lureSlot != default)
            {
                if (ClearStride(origin, _lureSlot))
                {
                    _lureVia = default;
                    slot = _lureSlot;
                    return true;
                }
                if (_lureVia != default && (_lureVia - origin).sqrMagnitude > .09f &&
                    ClearStride(origin, _lureVia))
                {
                    slot = _lureVia;
                    return true;
                }
            }

            // Under a completely blocked desk, let ordinary avoidance take
            // a step before trying another sweep, not 17 probes every frame.
            if (Time.time < _nextLureSearch) return false;
            Vector3 outward = (origin - centre).normalized;
            // Sweep towards both sides of the incoming path. Check the full
            // body, but only to the stopping point, never through the crowd.
            for (int i = 0; i <= 16; ++i)
            {
                int angle = ((i + 1) / 2) * (i % 2 == 0 ? 10 : -10);
                Vector3 radial = Quaternion.AngleAxis(angle, Vector3.up) * outward;
                Vector3 end = centre + radial * (LureRadius - LureInset);
                slot = end;
                if (!ClearStride(origin, end))
                {
                    // When a neighbour blocks the diagonal, pass their
                    // shoulder before turning in. Cut the corner once clear.
                    slot = end + radial * 1.15f;
                    if ((slot - origin).sqrMagnitude < .09f || !ClearStride(origin, slot) ||
                        !ClearStride(slot, end)) continue;
                }
                _lureCentre = centre;
                _lureSlot = end;
                _lureVia = slot != end ? slot : default;
                return true;
            }
            _nextLureSearch = Time.time + .12f;
            return false;
        }

        // Along the walkable side of the west door, planter, coffee wall
        // and glass return. Cut across as soon as the whole body fits.
        private static readonly Vector3[] LandingAisle =
        {
            new Vector3(-12.4f, .01f, 3.12f), new Vector3(-10.74f, .01f, 6.14f),
            new Vector3(-8.57f, .01f, 6.22f), new Vector3(-7.58f, .01f, 7.36f),
            new Vector3(-.42f, .01f, 7.40f), new Vector3(-.35f, .01f, 4.35f),
        };

        // Northern entrance to the west aisle. Go past the tracker on
        // its open side, then between the shop counter and the divider.
        private static readonly Vector3[] ShopAisle =
        {
            new Vector3(3.9f, .01f, 12.06f), new Vector3(-6.48f, .01f, 12.12f),
            new Vector3(-8.95f, .01f, 13.20f), new Vector3(-10.56f, .01f, 13.20f)
        };

        // Don't turn back to a previous corner when somebody steps in
        // front of the hire. Slide still checks every step.
        private Vector3[] _aisle;
        private int _corner;
        private float _nextCornerCheck, _lastAisleStep, _blockedSince;
        private Vector3 _aisleVia;

        private bool TryLureAisle(Vector3 bait, out Vector3 corner, out float speedLimit)
        {
            speedLimit = float.MaxValue;
            Vector3 here = transform.position;
            corner = default;
            Vector3[] aisle;
            if (VibeCoderManager.BehindCoffeeWall(bait) && (here.z >= 5f || here.x < -3.2f))
                aisle = LandingAisle;
            else if (bait.x < -10f && here.z > 10f && here.x > -10.22f)
                aisle = ShopAisle;
            else return false;

            if (_aisle != aisle || Time.time - _lastAisleStep > .5f)
            {
                _aisle = aisle;
                _corner = 0;
                _nextCornerCheck = _blockedSince = 0f;
                _aisleVia = default;
            }
            _lastAisleStep = Time.time;
            // The beacon may sit on the landing itself. Only test the path
            // to the stopping distance, never into the stairwell.
            bait.y = here.y;
            corner = Vector3.MoveTowards(bait, here, LureRadius - LureInset);
            if (!OpenAisle(here, corner, out var bug))
            {
                if (Time.time >= _nextCornerCheck)
                {
                    _nextCornerCheck = Time.time + .12f;
                    for (int i = aisle.Length - 1; i > _corner; i--)
                    {
                        if (!OpenAisle(here, aisle[i], out _)) continue;
                        _corner = i;
                        break;
                    }
                }
                corner = aisle[_corner];
                if ((corner - here).sqrMagnitude <= .09f || !OpenAisle(here, corner, out bug)) return false;
            }

            if (!bug.collider || bug.distance > 1.15f)
            {
                _blockedSince = 0f;
                _aisleVia = default;
                return true;
            }
            if (_blockedSince == 0f) _blockedSince = Time.time;
            // Keep the side step until the direct path opens up. At the
            // counter the frog can stay put, so never queue indefinitely.
            if (_aisleVia == default || !ClearStride(here, _aisleVia))
            {
                Vector3 side = Vector3.Cross(Vector3.up, (corner - here).normalized);
                Vector3 centre = bug.collider.bounds.center;
                centre.y = here.y;
                _aisleVia = default;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 via = centre + side * (i % 2 == 0 ? 1f : -1f) * (i < 2 ? 1.08f : .87f);
                    if (!ClearStride(here, via)) continue;
                    if (!ClearStride(via, corner) && !(_corner > 0 && ClearStride(via, aisle[_corner - 1]))) continue;
                    _aisleVia = via;
                    break;
                }
            }
            if (_aisleVia == default || (_aisleVia - here).sqrMagnitude < .04f)
            {
                speedLimit = Mathf.Max(0f, bug.distance - .12f) * 3f;
                return Time.time - _blockedSince < 1.8f;
            }
            corner = _aisleVia;
            speedLimit = 1.65f;
            return true;
        }

        // A jumping bug can briefly cut across a good route. Brake for it
        // instead of treating it as a new wall and reversing through the shop.
        // Slide still tests the actual displacement against every collider.
        private bool OpenAisle(Vector3 start, Vector3 end, out RaycastHit bug)
        {
            bug = default;
            if (IsPointBlockedByBounds(end, GameStateManager.Instance)) return false;
            Vector3 path = end - start;
            int count = Physics.CapsuleCastNonAlloc(start + Vector3.up * .48f, start + Vector3.up * 1.38f,
                .41f, path.normalized, _sphereCastHits, path.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore);
            if (count == _sphereCastHits.Length) return false;
            for (int i = 0; i < count; ++i)
            {
                var hit = _sphereCastHits[i];
                if (hit.transform.IsChildOf(transform)) continue;
                if (!hit.collider.TryGetComponent<BugFrogNPC>(out _)) return false;
                // A zero-distance contact is already underneath us. Slide
                // separates along the tangent; don't start a second detour.
                if (hit.distance == 0f) continue;
                if (!bug.collider || hit.distance < bug.distance) bug = hit;
            }
            return true;
        }

        private static bool ClearStride(Vector3 start, Vector3 end)
        {
            Vector3 path = end - start;
            return !IsPointBlockedByBounds(end, GameStateManager.Instance) &&
                !Physics.CapsuleCast(start + Vector3.up * .48f, start + Vector3.up * 1.38f,
                    .41f, path.normalized, path.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore);
        }

        private Vector3 _handoffCentre;
        private Quaternion _handoffRotation;
        private float _handoffAge, _handoffDuration, _crouchAge;
        private bool _onShoulder;
        private Transform[] _handoffJoints;
        private Quaternion[] _handoffFrom;
        private Vector3 _handoffSide;
        private Vector3 _pickupOffset;
        private Quaternion _pickupLean;
        private float _pickupHeading;
        private const float BodyCentre = .94f;
        private const float ShoulderPitch = 106f, ShoulderYaw = 9f;

        private void RememberHandoffJoints()
        {
            if (_handoffJoints == null)
            {
                _deskLeftFoot = FindPart(VisualRoot, "foot_l");
                _deskRightFoot = FindPart(VisualRoot, "foot_r");
                _deskLeftHand = FindPart(VisualRoot, "hand_l");
                _deskRightHand = FindPart(VisualRoot, "hand_r");
                _handoffJoints = new Transform[8];
                _handoffFrom = new Quaternion[_handoffJoints.Length];
                int index = 0;
                foreach (var end in new[] { _deskLeftFoot, _deskRightFoot, _deskLeftHand, _deskRightHand })
                {
                    _handoffJoints[index++] = end ? end.parent : null;
                    _handoffJoints[index++] = end && end.parent ? end.parent.parent : null;
                }
            }
            for (int i = 0; i < _handoffJoints.Length; i++)
                if (_handoffJoints[i]) _handoffFrom[i] = _handoffJoints[i].localRotation;
        }

        private void BeginHandoff(float seconds)
        {
            RememberHandoffJoints();
            var player = Player.PlayerFPSController.Instance;
            _handoffSide = player ? player.transform.right : Vector3.zero;
            _handoffCentre = VisualRoot.position + VisualRoot.up * BodyCentre;
            _handoffRotation = VisualRoot.rotation;
            if (!_onShoulder && player)
            {
                // Capture before the player can turn. Keep the world pose above for
                // a release in this very frame, before the first shoulder update.
                var inverseYaw = Quaternion.AngleAxis(-player.CurrentYaw, Vector3.up);
                _pickupOffset = inverseYaw * (_handoffCentre - player.transform.position);
                var facing = inverseYaw * _handoffRotation;
                var forward = facing * Vector3.forward;
                float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                // Unwrap once towards the inside shoulder; turning the view
                // mid-lift must not reverse a half-finished pivot.
                _pickupHeading = -60f + Mathf.DeltaAngle(-60f, heading);
                _pickupLean = Quaternion.AngleAxis(-heading, Vector3.up) * facing;
            }
            _handoffAge = 0f;
            _handoffDuration = seconds;
        }

        // Blend about the body, not the feet: rotating an upright person around the
        // floor anchor sweeps the head through the camera. Never delay logical ownership.
        private float BlendHandoff(float lift, Quaternion yaw = default, float roll = 0f)
        {
            if (_handoffDuration <= 0f) return 1f;
            _handoffAge += Time.deltaTime;
            if (_handoffAge >= _handoffDuration)
            {
                _handoffDuration = 0f;
                return 1f;
            }
            float t = Mathf.SmoothStep(0f, 1f, _handoffAge / _handoffDuration);
            Vector3 end = VisualRoot.position + VisualRoot.up * BodyCentre;
            float arc = 4f * t * (1f - t);
            Vector3 center;
            Quaternion rotation;
            if (_onShoulder)
            {
                // Keep both ends of the lift in the same moving frame, not just
                // the shoulder. Give the elbows room before drawing the hire in.
                var start = Player.PlayerFPSController.Instance.transform.position + yaw * _pickupOffset;
                center = Vector3.Lerp(start, end, t) + arc * (Vector3.up * lift +
                    yaw * new Vector3(.35f, 0f, .14f));
                rotation = yaw * PickupRotation(t, roll);
            }
            else
            {
                // A workstation stays put even when the carrier turns away.
                center = Vector3.Lerp(_handoffCentre, end, t) + arc * (_handoffSide * .16f + Vector3.up * lift);
                rotation = Quaternion.Slerp(_handoffRotation, VisualRoot.rotation, t);
            }
            BlendHandoffJoints(t, 0, _onShoulder ? FirstArmJoint : _handoffJoints.Length);
            VisualRoot.SetPositionAndRotation(center - rotation * Vector3.up * BodyCentre, rotation);
            return t;
        }

        private Quaternion PickupRotation(float t, float roll)
        {
            // Lead with one shoulder in profile. A single slerp can swing the
            // feet across the camera or fold the head behind the collar.
            const float lead = -162f;
            float facing = (1f - t) * (_pickupHeading * (1f - t) + 2f * lead * t);
            var tilt = Quaternion.Euler(ShoulderPitch * t * t, ShoulderYaw * t * t, 0f);
            // The outside hip leads the final roll onto the shoulder.
            float bank = 16f * (6.75f * t * t * (1f - t));
            var pivot = Quaternion.AngleAxis(bank, Vector3.forward) * Quaternion.AngleAxis(facing, Vector3.up);
            var lean = Quaternion.Slerp(_pickupLean, Quaternion.identity, t);
            return tilt * pivot * lean * Quaternion.AngleAxis((roll - 5f) * t, Vector3.forward);
        }

        private const int FirstArmJoint = 4;

        private void BlendHandoffJoints(float t, int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                var joint = _handoffJoints[i];
                if (joint) joint.localRotation = Quaternion.Slerp(_handoffFrom[i], joint.localRotation, t);
            }
        }

        internal void PlaceOnShoulder(Vector3 shoulder, Quaternion yaw, float roll)
        {
            _onShoulder = true;
            Quaternion pose = yaw * Quaternion.Euler(ShoulderPitch, ShoulderYaw, roll - 5f);
            transform.SetPositionAndRotation(shoulder - pose * Vector3.up * 1.01f, pose);
            VisualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            VisualRoot.localScale = Vector3.one;
            if (_handoffJoints == null) RememberHandoffJoints(); // Restored directly on the shoulder.
            DrapeLimbs(yaw, roll, shoulder.y - Player.PlayerFPSController.Instance.transform.position.y);
        }

        // The idle take straightens the legs and pins the hands to the hips.
        // Bend the thighs over the shoulder, letting the shins trail behind.
        // Gravity keeps the forearms down as the carrier's weight shifts.
        private void DrapeLimbs(Quaternion yaw, float roll, float height)
        {
            var forward = yaw * Vector3.forward;
            var right = yaw * Vector3.right;
            float sway = .028f * Mathf.Sin(Time.time * 2.1f + NetId) + .023f * roll;
            var down = Vector3.down;
            AimDeskLimb(_deskLeftFoot, down - forward * (.76f + sway) - right * .15f,
                down * (.34f + sway) - forward);
            AimDeskLimb(_deskRightFoot, down - forward * (.88f + sway) + right * .14f,
                down * (.41f + sway) - forward);
            // Pose the arms after the torso turns, not in the destination
            // frame: they hang under their sockets throughout the lift.
            float t = BlendHandoff(.11f, yaw, roll);
            // Tuck the elbows when the carrier crouches. Use the actual
            // shoulder height so hands never snap at the change of stance.
            float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.14f, .86f, height));
            AimDeskLimb(_deskLeftHand, down - forward * (.55f - sway) - right * .14f,
                down + forward * (.28f + sway + 1.48f * fold) - right * .08f);
            AimDeskLimb(_deskRightHand, down - forward * (.61f - sway) + right * .15f,
                down + forward * (.46f + sway + 1.62f * fold) + right * .07f);
            if (t < 1f)
                BlendHandoffJoints(Mathf.SmoothStep(0f, 1f, t * 1.6f), FirstArmJoint, _handoffJoints.Length);
        }

        private bool _shoulderFlight;
        private Vector3 _releaseStart, _landing;
        private Quaternion _releaseTurn;
        private float _releaseTime, _arcHeight;

        // A save has no velocity. Use the same clear spot that the player will see
        // at touchdown, never a point inside the thrower during the first few frames.
        internal Vector3 SavePosition => IsThrown && _shoulderFlight ? _landing : transform.position;

        internal bool TryReleaseFromShoulder(Player.PlayerFPSController carrier, Vector3 aim)
        {
            var player = carrier.transform;
            if (State != CoderAIState.Carried || !LocalHirePose || Mathf.Abs(player.position.y) > .3f ||
                VibeCoderManager.OverStairwell(player.position)) return false;

            // Sweep from the player, not from beyond the camera near plane. Keep a
            // walkable corridor underneath, including at a desk or a closed door.
            var start = player.position;
            start.y = .01f;
            var forward = player.forward;
            float vertical = aim.y * 10.5f + 4.2f;
            float gravity = -ThrownGravity;
            float flight = (vertical + Mathf.Sqrt(vertical * vertical + 2f * gravity * 1.45f)) / gravity;
            // A downward pass inherits the forward stride. Otherwise walking
            // under the release puts the camera inside the hire before touchdown.
            float stride = carrier.HorizontalSpeed * Mathf.Clamp01(GameInput.MoveAxis.y);
            float reach = Mathf.Clamp(Vector3.ProjectOnPlane(aim, Vector3.up).magnitude *
                (.85f + 10.5f * flight), 1.35f + .48f * stride, 10f);
            if (!TryLanding(player, start, forward, reach, out _landing))
            {
                // In a narrow bay set down on the nearest free side, still in front.
                if (!TryLanding(player, start, Quaternion.Euler(0, 52f, 0) * forward, 1.38f, out _landing) &&
                    !TryLanding(player, start, Quaternion.Euler(0, -52f, 0) * forward, 1.38f, out _landing))
                    return false;
            }

            _releaseStart = start;
            // F can interrupt E even in the same frame. Keep the visible
            // crouch instead of snapping the legs to a standing animation.
            if (_handoffDuration <= 0f || _handoffAge > 0f)
            {
                RememberHandoffJoints();
                _handoffCentre = VisualRoot.position + VisualRoot.up * BodyCentre;
                _releaseTurn = VisualRoot.rotation;
            }
            else _releaseTurn = _handoffRotation;
            float distance = Vector3.Distance(start, _landing);
            _releaseTime = Mathf.Max(.48f, distance / 10.5f + .11f);
            _arcHeight = Mathf.Lerp(.11f, .85f, Mathf.InverseLerp(1.35f, 8f, distance));
            transform.rotation = Quaternion.LookRotation(forward);
            BeginThrown(start, Vector3.zero, true);
            return true;
        }

        // The airborne solo rig has no solid collider. Ease only the component
        // heading into its landing footprint. Strafing and retreat remain free.
        internal Vector3 ClearLanding(Vector3 player, Vector3 step, float dt)
        {
            if (!_shoulderFlight) return step;
            Vector3 toHire = Vector3.ProjectOnPlane(_landing - player, Vector3.up);
            float distance = toHire.magnitude;
            if (distance < .001f) return step;
            Vector3 normal = toHire / distance;
            float room = Mathf.Max(0f, distance - .94f);
            float closing = Vector3.Dot(step, normal);
            // Shift can start sprinting the frame the hands are free. Keep the
            // first stride behind the arc, even before we start braking.
            float passSpeed = Vector3.Distance(_releaseStart, _landing) / _releaseTime;
            float limit = Mathf.Min(.66f * passSpeed * dt, room * Mathf.Min(1f, 5f * dt));
            return step - normal * Mathf.Max(0f, closing - limit);
        }

        private static bool TryLanding(Transform player, Vector3 start, Vector3 direction, float distance, out Vector3 end)
        {
            end = start;
            const float radius = .42f;
            const float minRange = 1.06f;
            const QueryTriggerInteraction solid = QueryTriggerInteraction.Ignore;
            Vector3 bottom = start + Vector3.up * .48f;
            Vector3 top = start + Vector3.up * 2.45f;
            // CastAll can omit existing overlaps. Don't skip a wall when squeezed
            // against it, or let the player's own controller hide the next hit.
            foreach (var col in Physics.OverlapCapsule(bottom, top, radius, ~0, solid))
                if (!col.transform.IsChildOf(player)) return false;
            foreach (var hit in Physics.CapsuleCastAll(bottom, top, radius, direction, distance + .1f, ~0, solid))
                if (!hit.collider.transform.IsChildOf(player)) distance = Mathf.Min(distance, hit.distance - .09f);

            for (; distance >= minRange; distance -= .22f)
            {
                end = start + direction * distance;
                if (VibeCoderManager.OverStairwell(end) || Mathf.Abs(end.x) > 34f || end.z < -34f || end.z > 18f)
                    continue;
                if (Physics.CheckCapsule(end + Vector3.up * .48f, end + Vector3.up * 1.42f, radius, ~0, solid))
                    continue;
                if (Physics.Raycast(end + Vector3.up * .1f, Vector3.down, out var floor, .16f, ~0, solid) &&
                    floor.normal.y > .97f && Mathf.Abs(floor.point.y) < .05f) return true;
            }
            return false;
        }

        private void PoseShoulderFlight()
        {
            float t = Mathf.Clamp01(_thrownAge / _releaseTime);
            // Move past the camera before crossing the reticle. Both horizontal
            // offsets and the turn end at the actual landing, even on a short pass.
            var offset = _handoffCentre - _releaseStart;
            var side = Vector3.Project(offset, transform.right);
            var forward = Vector3.Project(offset, transform.forward);
            float across = Mathf.SmoothStep(0f, 1f, (t - .12f) / .64f);
            // An interrupted lift may still be metres in front of the player.
            // Interpolate from there to the landing, never pull it back first.
            float advance = Vector3.Dot(offset, transform.forward) > 0f
                ? ReleaseProgress(t) : Mathf.SmoothStep(0f, 1f, t / .4f);
            Vector3 centre = transform.position + forward * (1f - advance) + side * (1f - across);
            if (t < .65f)
            {
                float release = Mathf.SmoothStep(0f, 1f, t / .65f);
                BlendHandoffJoints(release, 0, _handoffJoints.Length);
            }
            centre.y += Mathf.SmoothStep(offset.y, BodyCentre, t);
            var turn = Quaternion.Slerp(_releaseTurn, transform.rotation, Mathf.SmoothStep(0f, 1f, t / .95f));
            VisualRoot.SetPositionAndRotation(centre - turn * Vector3.up * BodyCentre, turn);
        }

        private static float ReleaseProgress(float t) => t + .22f * t * (1f - t);

        private void TickShoulderFlight()
        {
            float t = _thrownAge / _releaseTime;
            if (t >= 1f)
            {
                LandFromThrown(_landing);
                return;
            }
            transform.position = Vector3.Lerp(_releaseStart, _landing, ReleaseProgress(t)) +
                Vector3.up * (4f * _arcHeight * t * (1f - t));
        }

        // The imported sprint has a long airborne split (both shoes up to
        // 27 cm clear of the floor). Keep the authored arm swing, but
        // fit the legs to a short office jog at the actual travel speed.
        private AnimationState _officeJog;
        private Transform _jogPelvis;
        private Quaternion _leftSole, _rightSole;

        private void BindOfficeJog()
        {
            _officeJog = _aaaAnimation["jog_fwd_loop_fit"];
            _jogPelvis = FindPart(VisualRoot, "pelvis");
            _deskLeftFoot = FindPart(VisualRoot, "foot_l");
            _deskRightFoot = FindPart(VisualRoot, "foot_r");
            if (!_deskLeftFoot || !_deskRightFoot) return;
            _leftToe = FindPart(_deskLeftFoot, "ball_leaf_l");
            _rightToe = FindPart(_deskRightFoot, "ball_leaf_r");
            if (!_floorContact)
            {
                var contact = GameObject.Find("ContactShadowAO");
                if (contact) _floorContact = contact.GetComponent<MeshRenderer>()?.sharedMaterial;
                _contactQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                _contactTint ??= new MaterialPropertyBlock();
            }
            _leftSole = Quaternion.Inverse(transform.rotation) * _deskLeftFoot.rotation;
            _rightSole = Quaternion.Inverse(transform.rotation) * _deskRightFoot.rotation;
        }

        private Transform _leftToe, _rightToe;
        private static Material _floorContact;
        private static Mesh _contactQuad;
        private static MaterialPropertyBlock _contactTint;
        private static readonly int ContactColor = Shader.PropertyToID("_BaseColor");

        private void UpdateSoles()
        {
            if (!_leftToe || !_rightToe) return;
            bool blending = (_officeWalk != null && _officeWalk.enabled && _officeWalk.weight < .999f) ||
                (_officeJog != null && _officeJog.enabled && _officeJog.weight < .999f);
            var player = Player.PlayerFPSController.Instance;
            bool visible = _floorContact && _contactQuad && player &&
                (player.transform.position - transform.position).sqrMagnitude < 144f;
            Contact(_deskLeftFoot, _leftToe);
            Contact(_deskRightFoot, _rightToe);

            void Contact(Transform ankle, Transform toe)
            {
                // Cross-fading two planted poses can arc the toes below the
                // floor even when the incoming and outgoing clips both fit.
                float clearance = Mathf.Min(ankle.position.y - .135f, toe.position.y - .031f);
                if (blending && clearance < 0f && State != CoderAIState.Subdued)
                    SolveLeg(ankle, ankle.position - Vector3.up * clearance, ankle.rotation);
                if (!visible || clearance > .22f) return;
                Vector3 centre = Vector3.Lerp(ankle.position, toe.position, .34f);
                centre.y = .10f;
                if (!Physics.Raycast(centre, Vector3.down, out var hit, .16f, ~0,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < .98f) return;
                float alpha = Mathf.SmoothStep(.95f, 0f, clearance / .22f);
                _contactTint.SetColor(ContactColor, new Color(1f, 1f, 1f, alpha));
                var draw = new RenderParams(_floorContact) { matProps = _contactTint };
                var pose = Matrix4x4.TRS(hit.point + Vector3.up * .008f,
                    transform.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(.52f, .84f, 1f));
                Graphics.RenderMesh(draw, _contactQuad, 0, pose);
            }
        }

        private bool BlendOfficeStride(string keyword)
        {
            // Mid-stance is at 24% in the walk and 11% in the jog.
            // Keep the planted foot on the same side during a speed change.
            if (_officeWalk == null || _officeJog == null) return false;
            bool faster = keyword == "jog|run|walk";
            if (!faster && keyword != "walk|jog") return false;
            var from = faster ? _officeWalk : _officeJog;
            var to = faster ? _officeJog : _officeWalk;
            if (!from.enabled) return false;
            float phase = Mathf.Repeat(from.normalizedTime + (faster ? -.13f : .13f), 1f);
            to.wrapMode = WrapMode.Loop;
            _aaaAnimation.CrossFade(to.name, .14f, PlayMode.StopAll);
            to.normalizedTime = phase;
            return true;
        }

        private void GroundJog()
        {
            if (_officeJog == null || !_officeJog.enabled || _officeJog.speed <= 0f || !_jogPelvis || !_deskLeftFoot || !_deskRightFoot) return;
            float weight = _officeJog.weight;
            // Phase zero is mid-stance on the left. Both rigs share this take.
            float phase = _officeJog.normalizedTime - .11f;
            float stride = Mathf.Min(2.10f, _currentMoveSpeed * _officeJog.length / _officeJog.speed);
            float height = .87f - .035f * Mathf.Cos(4f * Mathf.PI * phase);
            var left = _deskLeftFoot.position;
            var right = _deskRightFoot.position;
            _jogPelvis.position += Vector3.up * ((transform.position.y + height - _jogPelvis.position.y) * weight);
            JogStep(_deskLeftFoot, left, _leftSole, phase, -.10f);
            JogStep(_deskRightFoot, right, _rightSole, phase + .5f, .10f);

            void JogStep(Transform foot, Vector3 from, Quaternion sole, float cycle, float side)
            {
                // In stance the shoe travels back at exactly the root's
                // forward velocity. SmoothStep returns it during the swing
                // with matching velocity at both ends of the contact.
                float t = Mathf.Repeat(cycle + .18f, 1f) - .18f;
                float swing = Mathf.Clamp01((t - .18f) / .64f);
                float forward = stride * (Mathf.SmoothStep(0f, 1f, swing) - t);
                float roll = Mathf.SmoothStep(0f, 1f, (t - .06f) / .26f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (t - .32f) / .36f));
                float lift = Mathf.Sin(Mathf.PI * swing);
                var ankle = new Vector3(side, .124f + .092f * roll + .14f * lift * lift, forward);
                var rotation = transform.rotation * Quaternion.Euler(34f * roll, 0f, 0f) * sole;
                SolveLeg(foot, Vector3.Lerp(from, transform.TransformPoint(ankle), weight),
                    Quaternion.Slerp(foot.rotation, rotation, weight));
            }
        }

        private void LowerIntoCrouch()
        {
            // Recover each authored ankle in standing space before lowering the hips.
            // Legacy Animation writes the limb pose before this LateUpdate every frame.
            if (!_deskLeftFoot) _deskLeftFoot = FindPart(VisualRoot, "foot_l");
            if (!_deskRightFoot) _deskRightFoot = FindPart(VisualRoot, "foot_r");
            if (!_deskLeftFoot || !_deskRightFoot) return;
            _crouchAge += Time.deltaTime;
            float crouch = Mathf.SmoothStep(0f, 1f, _crouchAge / .32f);
            float sway = Mathf.Sin(Time.time * 2.8f + NetId);
            VisualRoot.SetLocalPositionAndRotation(
                new Vector3(0f, -.31f + sway * .009f, -.25f) * crouch,
                Quaternion.Euler((10f + 1.2f * sway) * crouch, 0f, 0f));
            PlantFoot(_deskLeftFoot);
            PlantFoot(_deskRightFoot);
        }

        private void PlantFoot(Transform foot, float seatReach = 0f)
        {
            Quaternion sole = transform.rotation * Quaternion.Inverse(VisualRoot.rotation) * foot.rotation;
            var ankle = VisualRoot.InverseTransformPoint(foot.position);
            if (seatReach > 0) ankle.z = seatReach;
            SolveLeg(foot, transform.TransformPoint(ankle), sole);
        }

        private void SolveLeg(Transform foot, Vector3 target, Quaternion sole)
        {
            var knee = foot.parent;
            var hip = knee.parent;
            Vector3 axis = target - hip.position;
            float upper = Vector3.Distance(knee.position, hip.position);
            float lower = Vector3.Distance(foot.position, knee.position);
            float reach = Mathf.Clamp(axis.magnitude, Mathf.Abs(upper - lower) + .0001f, upper + lower - .0001f);
            float along = (upper * upper + reach * reach - lower * lower) / (2f * reach);
            float outwards = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(transform.forward, axis).normalized;
            Vector3 joint = hip.position + axis.normalized * along + bend * outwards;
            AimDeskLimb(foot, joint - hip.position, target - joint);
            foot.rotation = sole;
        }
    }
}
