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
        private Vector3 _releaseOffset;
        private Quaternion _releaseTurn;
        private float _releaseTime;

        private void BeginShoulderFlight(Vector3 origin, Vector3 velocity)
        {
            _shoulderFlight = State == CoderAIState.Carried && LocalHirePose;
            if (!_shoulderFlight) return;
            _handoffCentre = VisualRoot.position + VisualRoot.up * BodyCentre;
            _releaseTurn = VisualRoot.rotation;
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            transform.rotation = flat.sqrMagnitude > .001f
                ? Quaternion.LookRotation(flat) : Quaternion.identity;
            // Keep the normal sweep and wall bounce. Its reference point was a foot,
            // not a centre of mass: don't spin the whole rig around that point.
            _releaseOffset = _handoffCentre - origin;
            float gravity = -ThrownGravity;
            _releaseTime = Mathf.Max(.12f, (velocity.y + Mathf.Sqrt(velocity.y * velocity.y +
                2f * gravity * Mathf.Max(.01f, origin.y))) / gravity);
        }

        private void PoseShoulderFlight()
        {
            float t = Mathf.Clamp01(_thrownAge / _releaseTime);
            float release = Mathf.SmoothStep(0f, 1f, _thrownAge / .18f);
            // The outside shoulder clears the camera before moving into the aisle.
            var side = Vector3.Project(_releaseOffset, transform.right);
            var forward = Vector3.Project(_releaseOffset, transform.forward);
            float across = Mathf.SmoothStep(0f, 1f, (_thrownAge - .065f) / .24f);
            Vector3 centre = transform.position + forward * (1f - release) + side * (1f - across);
            centre.y += Mathf.Lerp(_releaseOffset.y, BodyCentre, t);
            // Unfold in the air so the shoes, not the head, arrive at floor level.
            float settle = Mathf.SmoothStep(0f, 1f, t / .95f);
            var turn = Quaternion.Slerp(_releaseTurn, transform.rotation, settle);
            VisualRoot.SetPositionAndRotation(centre - turn * Vector3.up * BodyCentre, turn);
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
