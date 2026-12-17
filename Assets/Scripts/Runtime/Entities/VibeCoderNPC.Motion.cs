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

        // Return from the lift lobby via the same gap. The straight line
        // to the Wi-Fi dock runs into the glass behind the coffee bar.
        private static readonly Vector3[] ReturnAisle =
        {
            LandingAisle[5], LandingAisle[4], LandingAisle[3],
            LandingAisle[2], LandingAisle[1]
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
            else if (bait.x < -10f && bait.z > 5f && here.x > -10.22f && here.x < 1.75f &&
                here.z > .6f && here.z <= 10f)
                aisle = ReturnAisle;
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
        private Vector3 _pelvisFrom;
        private float _startGather;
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
                static Transform Parent(Transform bone) => bone ? bone.parent : null;
                _handoffJoints = new[]
                {
                    Parent(_deskLeftFoot), Parent(Parent(_deskLeftFoot)),
                    Parent(_deskRightFoot), Parent(Parent(_deskRightFoot)),
                    _deskLeftFoot, _deskRightFoot, Parent(_leftToe), Parent(_rightToe), _jogPelvis,
                    Parent(_deskLeftHand), Parent(Parent(_deskLeftHand)),
                    Parent(_deskRightHand), Parent(Parent(_deskRightHand)),
                    _deskLeftHand, _deskRightHand
                };
                _handoffFrom = new Quaternion[_handoffJoints.Length];
            }
            if (_jogPelvis) _pelvisFrom = _jogPelvis.localPosition;
            for (int i = 0; i < _handoffJoints.Length; i++)
                if (_handoffJoints[i]) _handoffFrom[i] = _handoffJoints[i].localRotation;
        }

        private void BeginHandoff(float seconds)
        {
            RememberHandoffJoints();
            _rideBlend = false;
            var player = Player.PlayerFPSController.Instance;
            _handoffSide = player ? player.transform.right : Vector3.zero;
            _handoffCentre = VisualRoot.position + VisualRoot.up * BodyCentre;
            _handoffRotation = VisualRoot.rotation;
            if (!_onShoulder && player)
            {
                // Capture before the player can turn. Keep the world pose above for
                // a release in this very frame, before the first shoulder update.
                var inverseYaw = Quaternion.AngleAxis(-player.CurrentYaw, Vector3.up);
                _startGather = Mathf.SmoothStep(0f,1f,_crouchAge/.18f);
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
            if (_rideBlend && _lowerBack)
                _lowerBack.localRotation = Quaternion.Slerp(_rideBack, _lowerBack.localRotation, t);
            if (!_onShoulder && _feet != null && _rollingSeat)
                EaseIntoSeat(ref center,ref rotation,_handoffAge / _handoffDuration);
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

        // Calves, thighs, shoes, toes and pelvis must all start at the actual
        // crouch pose, not at the unmodified first frame of the idle take.
        private const int FirstArmJoint = 9;

        private void BlendHandoffJoints(float t, int start, int end)
        {
            if (start == 0 && _jogPelvis)
                _jogPelvis.localPosition = Vector3.Lerp(_pelvisFrom,_jogPelvis.localPosition,t);
            for (int i = start; i < end; i++)
            {
                var joint = _handoffJoints[i];
                if (joint) joint.localRotation = Quaternion.Slerp(_handoffFrom[i], joint.localRotation, t);
            }
        }

        // The cart owns the logical position. Pose only the office rig, at full
        // height, in the moving frame of the rubber-covered upper deck.
        private float _rideAge;
        private int _rideSample = -1;
        private bool _leavingRide;
        private Vector3 _rideHip, _rideArc;
        private Quaternion _rideBack;
        private bool _rideBlend;

        internal void MarkRideStart()
        {
            if (!_jogPelvis) return;
            _rideSample = Time.frameCount;
            if (!_lowerBack) _lowerBack = FindPart(VisualRoot, "spine_01");
            if (_lowerBack) _rideBack = _lowerBack.localRotation;
            _rideHip = _jogPelvis.position;
            _handoffRotation = VisualRoot.rotation;
            RememberHandoffJoints();
        }

        internal void BeginRide(bool restored)
        {
            if (!_jogPelvis) return;
            if (_rideSample != Time.frameCount) MarkRideStart();
            _rideAge = restored ? 1f : 0f;
            _rideArc = Vector3.zero;
            _onShoulder = false;
            _handoffDuration = 0f;
            _rideBlend = false;
            if (!_deskLeftTip) _deskLeftTip = FindPart(_deskLeftHand, "index_04_leaf_l");
            if (!_deskRightTip) _deskRightTip = FindPart(_deskRightHand, "index_04_leaf_r");
            if (!_leftPinky) _leftPinky = FindPart(_deskLeftHand, "pinky_01_l");
            if (!_rightPinky) _rightPinky = FindPart(_deskRightHand, "pinky_01_r");
        }

        internal void Ride(Transform deck, Vector3 goal, float dt)
        {
            if (!_jogPelvis || _handoffJoints == null) return;
            // The first rendered pose is the one captured at pickup. Only
            // advance elapsed time when the trolley itself has advanced.
            if (_rideSample != Time.frameCount) _rideAge += dt;
            float u = Mathf.Clamp01(_rideAge / .38f);
            float t = Mathf.SmoothStep(0f,1f,u);
            if (_rideAge == 0f)
            {
                var side = Vector3.Cross(Vector3.up, goal - deck.position).normalized;
                _rideArc = side * Mathf.Sign(Vector3.Dot(_rideHip - deck.position, side));
            }
            bool second = OfficeRig == 2;
            float roll = second ? 4f : 6f;
            float bump = 4f * t * (1f - t);
            Vector3 end = deck.TransformPoint(0f, second ? .75f : .7385f, .252f);
            float coast = (1f - Mathf.Pow(1f - u, 2.24f)) * Mathf.SmoothStep(.4f, 1f, u / .27f);
            Vector3 pivot = Vector3.Lerp(_rideHip, end, coast) + bump * _rideArc * .26f;
            pivot.y = Mathf.Lerp(_rideHip.y, end.y, t) + bump * .39f;
            if (u < 1f)
            {
                // Step around the sliding screen before crossing the side rail.
                float Ease(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, u));
                var p = deck.InverseTransformPoint(pivot);
                p.z += Ease(.24f,.92f) * Mathf.Max(0f, .252f + .025f * (1f - Ease(.72f,1f)) - p.z);
                p.y += .14f * Ease(.31f,.68f) * (1f - Ease(.77f,1f));
                p.x *= 1f - Ease(.60f,.99f);
                pivot = deck.TransformPoint(p);
            }
            Vector3 forward = deck.forward, right = deck.right, up = deck.up;
            var lean = Quaternion.AngleAxis(roll, forward);
            var tilt = Quaternion.AngleAxis(17f, right);
            VisualRoot.localScale = Vector3.one;
            VisualRoot.rotation = lean * tilt * deck.rotation;
            VisualRoot.position += end - _jogPelvis.position;
            if (_lowerBack)
            {
                float brace = Mathf.SmoothStep(0f,1f,(_rideAge-.28f)/.12f)
                    * (1f-Mathf.SmoothStep(0f,1f,(_rideAge-.40f)/.21f));
                _lowerBack.rotation = Quaternion.AngleAxis(-5f + 6.5f * brace, right)
                    * Quaternion.Inverse(lean) * _lowerBack.rotation;
            }

            SeatLeg(_deskLeftFoot, _leftSole, -1f);
            SeatLeg(_deskRightFoot, _rightSole, 1f);
            Brace(_deskLeftHand, _deskLeftTip, _leftPinky, -1f);
            Brace(_deskRightHand, _deskRightTip, _rightPinky, 1f);
            if (t < 1f)
            {
                BlendHandoffJoints(t, 0, _handoffJoints.Length);
                if (_lowerBack) _lowerBack.localRotation = Quaternion.Slerp(_rideBack, _lowerBack.localRotation, t);
                VisualRoot.rotation = Quaternion.Slerp(_handoffRotation, VisualRoot.rotation, t);
                VisualRoot.position += pivot - _jogPelvis.position;
            }

            void SeatLeg(Transform foot, Quaternion sole, float side)
            {
                AimDeskLimb(foot, forward + right * (.045f * side) - up * .025f,
                    -up + right * (.04f * side) - forward * .10f);
                foot.rotation = deck.rotation * sole;
            }
            void Brace(Transform hand, Transform tip, Transform little, float side)
            {
                if (!hand || !tip) return;
                float y = second ? (side < 0 ? .772f : .763f) : (side < 0 ? .783f : .759f);
                Vector3 point = deck.TransformPoint(side * .128f, y, .647f);
                DeskReach.Place(hand, tip, point, forward - right * (side * .32f), right, side, 1f, .45f, little, .82f);
            }
        }

        internal void LeaveRide(Transform deck)
        {
            if (!_jogPelvis || _handoffJoints == null) return;
            Ride(deck, deck.position + deck.forward, 0f);
            BeginHandoff(.52f);
            _handoffSide = deck.forward;
            if (_lowerBack) _rideBack = _lowerBack.localRotation;
            _rideBlend = _leavingRide = true;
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
            {
                BlendHandoffJoints(Mathf.SmoothStep(0f, 1f, t * 1.6f), FirstArmJoint, _handoffJoints.Length);
                float age = _handoffAge / _handoffDuration;
                float close = Mathf.Lerp(_startGather,1f,Mathf.SmoothStep(0f,1f,age/.28f));
                GatherArms(close * (1f - Mathf.SmoothStep(0f,1f,(age-.47f)/.39f)),
                    close * (1f - Mathf.SmoothStep(0f,1f,(age-.34f)/.47f)));
            }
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

        // Legacy Animation writes the source clip even at zero delta time.
        // Capture at the pause event, before Unity can wipe the last IK pass.
        // Do not write to the actor, its seat, or gameplay physics.
        private GameStateManager _poseClock;
        private Transform[] _holdBones;
        private UnityEngine.Pose[] _holdPose;
        private bool _frozen;

        private void WatchPoseClock()
        {
            var clock = GameStateManager.Instance;
            if (!_aaaAnimation || !clock || _poseClock == clock || !LocalHirePose) return;
            UnwatchPoseClock();
            _poseClock = clock;
            _poseClock.OnScreenChanged += FreezeOfficeRig;
        }

        private void UnwatchPoseClock()
        {
            if (_poseClock) _poseClock.OnScreenChanged -= FreezeOfficeRig;
            _poseClock = null;
            _frozen = false;
        }

        private void FreezeOfficeRig(GameScreen screen)
        {
            if (Time.timeScale > 0f || screen == GameScreen.Playing || !LocalHirePose)
            {
                _frozen = false;
                return;
            }
            if (_frozen) return;
            if (_holdBones == null || !_holdBones[0] || _holdBones[0] != VisualRoot)
            {
                _holdBones = VisualRoot.GetComponentsInChildren<Transform>(true);
                _holdPose = new UnityEngine.Pose[_holdBones.Length];
            }
            for (int i = 0; i < _holdBones.Length; ++i)
            {
                var joint = _holdBones[i];
                if (joint) _holdPose[i] = new UnityEngine.Pose(joint.localPosition,joint.localRotation);
            }
            _frozen = true;
        }

        private void HoldOfficeRig()
        {
            for (int i = 0; i < _holdBones.Length; ++i)
            {
                var joint = _holdBones[i];
                if (joint) joint.SetLocalPositionAndRotation(_holdPose[i].position,_holdPose[i].rotation);
            }
        }

        private void BindOfficeJog()
        {
            WatchPoseClock();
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
            _deskLeftHand = FindPart(VisualRoot, "hand_l");
            _deskRightHand = FindPart(VisualRoot, "hand_r");
            BindFootwork();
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
                float clearance = _feet != null && _feet.Valid ? _feet.Clearance(ankle == _deskLeftFoot) :
                    Mathf.Min(ankle.position.y - .135f, toe.position.y - .031f);
                if (_feet == null && blending && clearance < 0f && State != CoderAIState.Subdued)
                    SolveLeg(ankle, ankle.position - Vector3.up * clearance, ankle.rotation);
                if (!visible || clearance > .22f) return;
                Vector3 centre = Vector3.Lerp(ankle.position, toe.position, .34f);
                centre.y = .10f;
                if (!Physics.Raycast(centre, Vector3.down, out var hit, .16f, ~0,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < .98f) return;
                float alpha = Mathf.SmoothStep(.95f, 0f, clearance / .22f);
                _contactTint.SetColor(ContactColor, new Color(1f, 1f, 1f, alpha));
                var draw = new RenderParams(_floorContact) { matProps = _contactTint };
                var point = hit.point;
                point.y = Mathf.Max(point.y, FinishAt(point.x,point.z));
                var pose = Matrix4x4.TRS(point + Vector3.up * .002f,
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

        // Keep the forearms outside the rib cage while the upper body
        // changes its frame of reference from world up to the carrier.
        private void GatherArms(float left, float right)
        {
            if (!_deskLeftHand || !_deskRightHand || !_jogPelvis) return;
            Vector3 l = _deskLeftHand.parent.parent.position;
            Vector3 r = _deskRightHand.parent.parent.position;
            Vector3 across = (r - l).normalized;
            Vector3 forward = Vector3.Cross(across, (l + r) * .5f - _jogPelvis.position).normalized;
            Vector3 up = Vector3.Cross(forward, across);
            if (up.sqrMagnitude < .9f) return;
            Gather(_deskLeftHand, -up - .59f*across + .20f*forward,
                -up - .32f*across + 1.20f*forward, left);
            Gather(_deskRightHand, -up + .54f*across + .12f*forward,
                -up + .18f*across + .58f*forward, right);
        }

        private static void Gather(Transform hand, Vector3 upper, Vector3 lower, float amount)
        {
            if (amount <= 0f) return;
            Transform elbow = hand.parent;
            var arm = (elbow.position - elbow.parent.position).normalized;
            var wrist = (hand.position - elbow.position).normalized;
            AimDeskLimb(hand, Vector3.Lerp(arm, upper.normalized, amount),
                Vector3.Lerp(wrist, lower.normalized, amount));
        }

        // Make room for the sleeves without damping the forward swing.
        // The running clip already carries the elbows wide. On a stop,
        // hand the correction over to the folding pose as the hips lower.
        private void FreeSleeves()
        {
            if (!_deskLeftHand || !_deskRightHand || !_jogPelvis) return;
            float jog = _officeJog != null && _officeJog.enabled ? _officeJog.weight : 0f;
            float weight = 1f - Mathf.SmoothStep(0f,1f,jog);
            if (State == CoderAIState.Subdued)
                weight *= 1f - Mathf.SmoothStep(0f,1f,_crouchAge/.18f);
            if (weight <= .001f) return;
            var left = _deskLeftHand.parent.parent;
            var right = _deskRightHand.parent.parent;
            Vector3 axis = Vector3.Cross(right.position-left.position,
                .5f*(left.position+right.position) - _jogPelvis.position);
            left.rotation = Quaternion.AngleAxis(-9.25f * weight,axis) * left.rotation;
            right.rotation = Quaternion.AngleAxis(9.5f * weight,axis) * right.rotation;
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
            float catchUp = Mathf.SmoothStep(0f,1f,_crouchAge/.18f);
            GatherArms(catchUp,catchUp);
            if (_feet != null) return;
            PlantFoot(_deskLeftFoot);
            PlantFoot(_deskRightFoot);
        }

        // Keep the seat anchor and all physics bodies fixed. Only the wheeled
        // chair's render child follows the weight coming off the carrier.
        private Transform _rollingSeat, _lowerBack;
        private Vector3 _parked;
        private bool _restoredDesk;
        private float _reachAge, _reachSpeed;
        private KeyHand _typingLeft, _typingRight;

        private void FindChair(Transform desk)
        {
            _restoredDesk = _handoffDuration <= 0f;
            _reachAge = _reachSpeed = 0f;
            if (!LocalHirePose) return;
            var seat = desk.Find(InteractableStation.WorkSeat);
            var mesh = seat ? seat.GetComponentInChildren<MeshFilter>(true) : null;
            if (!mesh || mesh.transform == seat || mesh.GetComponentInChildren<Collider>(true)) return;
            _rollingSeat = mesh.transform;
            _parked = _rollingSeat.localPosition;
        }

        private void ParkChair()
        {
            if (_rollingSeat) _rollingSeat.localPosition = _parked;
            _rollingSeat = null;
        }

        private void RollChair(float u)
        {
            if (!_rollingSeat || !_rollingSeat.parent) return;
            float travel = .269f * Mathf.SmoothStep(0f,1f,u/.695f)
                - .159f * Mathf.SmoothStep(0f,1f,(u-.747f)/.253f);
            _rollingSeat.localPosition = _parked - _rollingSeat.parent.InverseTransformVector(transform.forward * travel);
        }

        private float ReachForMouse()
        {
            float phase = Mathf.Repeat(Time.time + NetId * 1.73f, 6.4f);
            bool browsing = _handoffDuration <= 0f && (IsSlacking || phase >= 3.45f && phase < 5.63f);
            float want = browsing ? 1f : 0f;
            if (_restoredDesk)
            {
                _restoredDesk = false;
                _reachAge = want;
            }
            // Keep the tangential velocity on reversals (a reminder can land
            // while the hand is still moving). Don't start a second arc.
            _reachSpeed = Mathf.MoveTowards(_reachSpeed, (browsing ? 2.2f : -2.2f), 24f * Time.deltaTime);
            _reachAge = Mathf.Clamp01(_reachAge + _reachSpeed * Time.deltaTime);
            if (_reachAge == 0f || _reachAge == 1f) _reachSpeed = 0f;
            return _reachAge;
        }

        private float _alarmLean;

        private void SettleAtDesk(float breath)
        {
            bool second = OfficeRig == 2;
            if (_typingLeft == null)
            {
                _lowerBack = FindPart(VisualRoot, "spine_01");
                _typingLeft = new KeyHand(_deskLeftHand,_deskLeftTip,_leftPinky,-1,second);
                _typingRight = new KeyHand(_deskRightHand,_deskRightTip,_rightPinky,1,second);
            }
            float u = _handoffDuration > 0f ? Mathf.Clamp01((_handoffAge + Time.deltaTime) / _handoffDuration) : 1f;
            RollChair(u);
            bool alarm = GameStateManager.Instance && GameStateManager.Instance.InOutage;
            _alarmLean = Mathf.MoveTowards(_alarmLean, alarm ? 1f : 0f, Time.deltaTime * (alarm ? 3.8f : 1.75f));
            float reach = ReachForMouse() * (1f - _alarmLean);
            VisualRoot.localPosition = new Vector3(0f,second ? -.149f : -.156f,.101f);
            VisualRoot.localRotation = Quaternion.Euler(9.5f,2f,0f);
            var leftHip = _deskLeftFoot.parent.parent;
            var rightHip = _deskRightFoot.parent.parent;
            var centre = (leftHip.position + rightHip.position) * .5f;
            Quaternion straighten = _lowerBack ? _lowerBack.rotation : Quaternion.identity;
            // Tilt the pelvis about the two hip sockets, then remove the tilt
            // from the lumbar spine. The two jackets do not have the same hem.
            var lean = Quaternion.AngleAxis(second ? 5.5f : 8f, transform.forward);
            var offset = _jogPelvis.position-centre;
            centre.y = transform.position.y + (second ? .7153f : .7120f);
            _jogPelvis.SetPositionAndRotation(centre + lean * offset,lean * _jogPelvis.rotation);
            float read = Mathf.SmoothStep(0f,1f,reach);
            float reachLean = Mathf.SmoothStep(0f,1f,reach / .84f);
            if (_lowerBack)
                _lowerBack.rotation = Quaternion.AngleAxis(2.4f * read,transform.up)
                    * Quaternion.AngleAxis(.56f * breath + 12f * reachLean -
                        _alarmLean * (10.5f + 2.7f * Mathf.Sin(Time.time * 5.2f + NetId)), transform.right) * straighten;
            _feet.Sit(this,second);
            if (!_keyboard || !_keyboard.parent || !_keyboard.gameObject.activeInHierarchy) return;
            bool mouseReady = _mouse && _mouse.parent == _keyboard.parent && _mouse.gameObject.activeInHierarchy;
            float keys = (1f - read) * Mathf.SmoothStep(0f,1f,(u-.92f)/.08f);
            float t = Time.time + NetId * 1.73f;
            float phrase = t * 13f + Mathf.Sin(t * 2.1f);
            float silent = IsSlacking ? 0f : 1f - Mathf.SmoothStep(0f,1f,DeskReviewWeight() * 1.8f);
            silent *= 1f - _alarmLean;
            float leftTap = Pulse(phrase) * silent;
            float rightTap = Pulse(phrase * 1.17f + 2.2f) * silent;
            static float Pulse(float a)
            {
                float height = Mathf.SmoothStep(0f,1f,Mathf.Max(0f,Mathf.Sin(a)));
                return Mathf.FloorToInt(a/(2f*Mathf.PI)) % 2 == 0 ? height : -height;
            }
            _typingLeft.Play(this,leftTap * keys,0f);
            _typingRight.Play(this,rightTap * keys,mouseReady ? reach : 0f);
        }

        // Roll the palm about the index, rather than lowering the curled
        // outer fingers through the keyboard. Calibration is to the dressed
        // fingers, not the endpoints of the skeleton.
        private sealed class KeyHand
        {
            private readonly Transform _hand, _index, _little, _thumb;
            private readonly Quaternion _rest;
            private readonly float _side;
            private readonly bool _second;

            public KeyHand(Transform hand, Transform index, Transform little, float side, bool second)
            {
                BindKeys(hand,side < 0f);
                _hand = hand;
                _index = index;
                _little = little;
                _side = side;
                _second = second;
                _thumb = FindPart(hand,side < 0f ? "thumb_01_l" : "thumb_01_r");
                if (_thumb) _rest = _thumb.localRotation;
            }

            private readonly Transform[] _segments = new Transform[15];
            private readonly Quaternion[] _resting = new Quaternion[15];

            private void BindKeys(Transform hand, bool left)
            {
                string suffix = left ? "_l" : "_r";
                string[] fingers = { "index", "middle", "ring", "pinky", "thumb" };
                for (int d = 0; d < fingers.Length; d++)
                    for (int knuckle = 0; knuckle < 3; knuckle++)
                    {
                        Transform bone = FindPart(hand,fingers[d] + "_0" + (knuckle+1) + suffix);
                        int i = d*3+knuckle;
                        _segments[i] = bone;
                        if (bone) _resting[i] = bone.localRotation;
                    }
            }

            // Keep the keyboard strokes distal. The index leads on the near
            // keys, the next stroke rolls onto its neighbour. Thumb and pinky
            // follow without driving the wrist through the desk.
            private void Stroke(float tap)
            {
                bool left = _side < 0f;
                bool first = tap > 0;
                float force = Mathf.Abs(tap);
                if (force < .001f) return;
                Vector3 bends;
                if (_second)
                    bends = left
                        ? (first ? new Vector3(1.5f,2.4f,1.1f) : new Vector3(.6f,.6f,3.55f))
                        : (first ? new Vector3(5.4f,.8f,.4f) : new Vector3(1f,4.1f,.9f));
                else
                    bends = left
                        ? (first ? new Vector3(4.7f,.95f,.25f) : new Vector3(.85f,5.3f,.55f))
                        : (first ? new Vector3(5.4f,.9f,.3f) : new Vector3(1f,5.1f,.7f));
                float pinky = left && _second ? (first ? 1.3f : 2f) : (first ? 1f : left ? 1.5f : 1f);
                float thumb = first ? 1.45f : .9f;
                for (int j = 0; j < _segments.Length; ++j)
                {
                    if (!_segments[j]) continue;
                    int d = j / 3;
                    float angle = d < 3 ? bends[d] : d == 3 ? pinky : thumb;
                    float falloff = j%3 == 0 ? 1f : j%3 == 1 ? .25f : .12f;
                    _segments[j].localRotation *= Quaternion.AngleAxis(angle*falloff*force,Vector3.right);
                }
            }

            private bool _keyDown;

            public void Play(VibeCoderNPC owner, float tap, float t)
            {
                for (int j = 0; j < _segments.Length; j++)
                    if (_segments[j]) _segments[j].localRotation = _resting[j];
                var place = owner.transform;
                var forward = place.forward;
                var right = place.right;
                bool left = _side < 0f;
                float keyDepth = left ? (_second ? .004f : 0f) : (_second ? -.020f : -.015f);
                float above = _second ? (left ? .031f : .022f) : (left ? .0038f : .0035f);
                // A short sweep along the key row.
                float across = .069f * _side + .011f * Mathf.Sin(Time.time * 2.4f + owner.NetId);
                var target = owner._keyboard.position + right * across + forward * keyDepth
                    + Vector3.up * (.044f + above + (_second ? .002f : .004f));
                float slide = Mathf.InverseLerp(.15f,.90f,t);
                float w = slide * slide * slide * (10f + slide * (-15f + 6f * slide));
                if (t > 0f)
                {
                    // The mesh sits on a 6.5 mm leather pad above its anchor.
                    var grasp = owner._mouse.position + right * (_second ? -.023f : -.017f)
                        + Vector3.up * (.0065f + (_second ? .0561f : .0307f)) + forward * (_second ? .036f : .025f);
                    float arc = 4f * t * (1f - t);
                    target = Vector3.Lerp(target,grasp,w) + Vector3.up * (.050f * arc * arc);
                }

                // Break contact before recoil. One hand stays close to the desk;
                // the other shields the eyes. Mirror the leading arm across hires.
                float slope = .35f;
                if (owner._alarmLean > 0f)
                {
                    bool leads = left == ((owner.NetId & 1) == 0);
                    float step = Mathf.SmoothStep(0f, 1f, owner._alarmLean);
                    float flinch = Mathf.Sin(4.5f * Time.time + owner.NetId * 2.71f + _side);
                    float up = leads ? .43f + .065f * flinch : .105f - .024f * flinch;
                    float pull = leads ? .235f : .092f;
                    target += step * (Vector3.up * up - forward * pull + right * (_side * (leads ? .125f : .086f)));
                    slope -= step * (leads ? 1.64f : .41f);
                }

                // The boxier jacket needs a wider elbow path, not a wider hand span.
                DeskReach.Place(_hand,_index,target,forward,right,_side,1f,slope,_little,_second ? .32f : left ? .65f : Mathf.Lerp(1.63f,.65f,w));
                float roll = left ? (_second ? -21f : -16f) : Mathf.Lerp(19f,16f,w);
                _hand.rotation = Quaternion.AngleAxis(roll, _index.position - _hand.position) * _hand.rotation;
                if (_thumb)
                {
                    float lift = left ? (_second ? -6f : -29f) : Mathf.Lerp(_second ? -5f : -28f, _second ? -1f : -8f,w);
                    _thumb.localRotation = _rest;
                    _thumb.rotation = Quaternion.AngleAxis(lift, right) * _thumb.rotation;
                }
                Stroke(tap * (1f-w));
                Audio.StudioAudioSystem.Contact(ref _keyDown, target, Mathf.Abs(tap) * (1f - w), false);
            }
        }

        // Tuck the knees over the armrest, reach forward, then give back the
        // last few centimetres as the chair rolls under the hire.
        private void EaseIntoSeat(ref Vector3 centre, ref Quaternion rotation, float u)
        {
            Vector3 axis = transform.right;
            float arrive = Mathf.SmoothStep(0f,1f,(u-.43f)/.279f);
            float settle = Mathf.SmoothStep(0f,1f,(u-.746f)/.254f);
            float tuck = arrive * (1f - settle);
            float coast = Mathf.SmoothStep(0f,1f,(u-.735f)/.265f);
            centre += Vector3.up * (.097f * tuck) + transform.forward * (.009f * tuck - .057f * coast * (1f - coast) * 4f);
            float release = 2.8f * Mathf.SmoothStep(0f,1f,(u-.49f)/.26f)
                * (1f - Mathf.SmoothStep(0f,1f,(u-.748f)/.115f));
            float brace = 3.8f * tuck - release;
            rotation = Quaternion.AngleAxis(brace,axis) * rotation;
            float left = 22f * tuck;
            float right = 16f * Mathf.SmoothStep(0f,1f,(u-.53f)/.235f)
                * (1f - Mathf.SmoothStep(0f,1f,(u-.79f)/.197f));
            var localAxis = VisualRoot.rotation * Quaternion.Inverse(rotation) * axis;
            Fold(_deskLeftFoot, left + release, -12f * tuck + release);
            Fold(_deskRightFoot, right + release, -18f * tuck + release);

            void Fold(Transform foot, float hip, float shin)
            {
                Transform calf = foot.parent;
                var lower = calf.rotation;
                calf.parent.rotation = Quaternion.AngleAxis(hip,localAxis) * calf.parent.rotation;
                calf.rotation = Quaternion.AngleAxis(shin,localAxis) * lower;
            }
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
