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

            bool ClearStride(Vector3 start, Vector3 end)
            {
                Vector3 path = end - start;
                return !IsPointBlockedByBounds(end, GameStateManager.Instance) &&
                    !Physics.CapsuleCast(start + Vector3.up * .48f, start + Vector3.up * 1.38f,
                        .41f, path.normalized, path.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore);
            }
        }

        private Vector3 _handoffCentre;
        private Quaternion _handoffRotation;
        private float _handoffAge, _handoffDuration, _crouchAge;
        private bool _onShoulder;
        private Transform[] _handoffJoints;
        private Quaternion[] _handoffFrom;
        private Vector3 _handoffSide;
        private const float BodyCentre = .94f;

        private void BeginHandoff(float seconds)
        {
            if (_handoffJoints == null)
            {
                _handoffJoints = new Transform[8];
                _handoffFrom = new Quaternion[_handoffJoints.Length];
                int index = 0;
                foreach (string part in new[] { "foot_l", "foot_r", "hand_l", "hand_r" })
                {
                    var end = FindPart(VisualRoot, part);
                    _handoffJoints[index++] = end ? end.parent : null;
                    _handoffJoints[index++] = end && end.parent ? end.parent.parent : null;
                }
            }
            for (int i = 0; i < _handoffJoints.Length; i++)
                if (_handoffJoints[i]) _handoffFrom[i] = _handoffJoints[i].localRotation;
            var player = Player.PlayerFPSController.Instance;
            _handoffSide = player ? player.transform.right : Vector3.zero;
            _handoffCentre = VisualRoot.position + VisualRoot.up * BodyCentre;
            _handoffRotation = VisualRoot.rotation;
            _handoffAge = 0f;
            _handoffDuration = seconds;
        }

        // Blend about the body, not the feet: rotating an upright person around the
        // floor anchor sweeps the head through the camera. Never delay logical ownership.
        private void BlendHandoff(float lift)
        {
            if (_handoffDuration <= 0f) return;
            _handoffAge += Time.deltaTime;
            if (_handoffAge >= _handoffDuration)
            {
                _handoffDuration = 0f;
                return;
            }
            float t = Mathf.SmoothStep(0f, 1f, _handoffAge / _handoffDuration);
            Vector3 end = VisualRoot.position + VisualRoot.up * BodyCentre;
            // Lift to the outside of the shoulder instead of pulling through the reticle.
            Vector3 arc = _handoffSide * (_onShoulder ? .32f : .16f) + Vector3.up * lift;
            Vector3 center = Vector3.Lerp(_handoffCentre, end, t) + arc * (4f * t * (1f - t));
            for (int i = 0; i < _handoffJoints.Length; i++)
            {
                var joint = _handoffJoints[i];
                if (joint) joint.localRotation = Quaternion.Slerp(_handoffFrom[i], joint.localRotation, t);
            }
            Quaternion rotation = Quaternion.Slerp(_handoffRotation, VisualRoot.rotation, t);
            VisualRoot.SetPositionAndRotation(center - rotation * Vector3.up * BodyCentre, rotation);
        }

        internal void PlaceOnShoulder(Vector3 shoulder, Quaternion yaw, float roll)
        {
            _onShoulder = true;
            Quaternion pose = yaw * Quaternion.Euler(106f, 9f, roll - 5f);
            transform.SetPositionAndRotation(shoulder - pose * Vector3.up * 1.01f, pose);
            VisualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            VisualRoot.localScale = Vector3.one;
            BlendHandoff(.11f);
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
            _handoffCentre = VisualRoot.position + VisualRoot.up * BodyCentre;
            _releaseTurn = VisualRoot.rotation;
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
            Vector3 centre = transform.position + forward * (1f - Mathf.SmoothStep(0, 1, t / .4f)) +
                side * (1f - across);
            centre.y += Mathf.SmoothStep(offset.y, BodyCentre, t);
            var turn = Quaternion.Slerp(_releaseTurn, transform.rotation, Mathf.SmoothStep(0f, 1f, t / .95f));
            VisualRoot.SetPositionAndRotation(centre - turn * Vector3.up * BodyCentre, turn);
        }

        private void TickShoulderFlight()
        {
            float t = _thrownAge / _releaseTime;
            if (t >= 1f)
            {
                LandFromThrown(_landing);
                return;
            }
            float travel = t + .22f * t * (1f - t);
            transform.position = Vector3.Lerp(_releaseStart, _landing, travel) +
                Vector3.up * (4f * _arcHeight * t * (1f - t));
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
            var knee = foot.parent;
            var hip = knee.parent;
            Quaternion sole = transform.rotation * Quaternion.Inverse(VisualRoot.rotation) * foot.rotation;
            var ankle = VisualRoot.InverseTransformPoint(foot.position);
            if (seatReach > 0) ankle.z = seatReach;
            Vector3 target = transform.TransformPoint(ankle);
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
