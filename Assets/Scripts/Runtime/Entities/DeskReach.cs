using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // Solve the arm in world space without scaling bones or overriding the authored finger animation.
    internal static class DeskReach
    {
        public static void Place(Transform hand, Transform fingertip, Vector3 key, Vector3 forward,
            Vector3 right, float side, float weight, float slope = 1f, Transform pinky = null, float flare = .32f)
        {
            Vector3 wrist = key - (forward - Vector3.up * slope).normalized * Vector3.Distance(hand.position, fingertip.position);
            if (!PlaceWrist(hand, wrist, right, side, weight, flare)) return;
            Quaternion handTurn = Quaternion.FromToRotation(fingertip.position - hand.position, key - hand.position);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, handTurn, weight) * hand.rotation;
            if (pinky)
            {
                // Roll about the index finger, keeping its tip on the key and both thumbs inward.
                var finger = (fingertip.position - hand.position).normalized;
                var across = Vector3.ProjectOnPlane(fingertip.position - pinky.position, finger);
                var inward = Vector3.ProjectOnPlane(-side * right, finger);
                hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(across, inward, finger), finger) * hand.rotation;
            }
        }

        internal static bool PlaceWrist(Transform hand, Vector3 wrist, Vector3 right, float side, float weight, float flare = .32f)
        {
            Transform elbow = hand.parent;
            Transform shoulder = elbow.parent;
            Vector3 reach = wrist - shoulder.position;
            float upper = Vector3.Distance(shoulder.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, hand.position);
            if (upper < 0.01f || lower < 0.01f || reach.sqrMagnitude < 0.0001f) return false;

            // Keep a soft elbow when the far keys fall outside the arm span.
            float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.008f);
            Vector3 axis = reach.normalized;
            float along = (upper * upper - lower * lower + length * length) / (2f * length);
            Vector3 bend = Vector3.ProjectOnPlane(-Vector3.up + right * (side * flare), axis).normalized;
            Vector3 toElbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Quaternion shoulderTurn = Quaternion.FromToRotation(elbow.position - shoulder.position, toElbow);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, shoulderTurn, weight) * shoulder.rotation;
            Vector3 reachableWrist = shoulder.position + axis * length;
            Quaternion elbowTurn = Quaternion.FromToRotation(hand.position - elbow.position, reachableWrist - elbow.position);
            elbow.rotation = Quaternion.Slerp(Quaternion.identity, elbowTurn, weight) * elbow.rotation;
            return true;
        }
    }
}
