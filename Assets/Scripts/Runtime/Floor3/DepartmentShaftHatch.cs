using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class DepartmentShaftHatch : MonoBehaviour
    {
        public Transform Left, Right;
        public Vector3 LeftClosed, RightClosed;
        public float DropDepth = .35f, SlideDistance = 4.15f;
        public float Openness { get; private set; }

        public Vector3 LocalPose(bool right, float openness)
        {
            // Both frames clear the pocket mouths before the left runner takes the lead.
            // Sampling the same pose in reverse brings both frames home before they lift.
            float lowered = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .24f, openness));
            float runnerStart = right ? .38f : .26f;
            float runnerEnd = right ? 1f : .88f;
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(runnerStart, runnerEnd, openness));
            Vector3 closed = right ? RightClosed : LeftClosed;
            float signedTravel = (right ? SlideDistance : -SlideDistance) * travel;
            return closed + new Vector3(signedTravel, -DropDepth * lowered, 0f);
        }

        public void SetOpen(float openness)
        {
            Openness = Mathf.Clamp01(openness);
            bool leftMoved = MoveLeaf(Left, LocalPose(false, Openness));
            bool rightMoved = MoveLeaf(Right, LocalPose(true, Openness));
            if (leftMoved || rightMoved)
                Physics.SyncTransforms();
        }

        private static bool MoveLeaf(Transform leaf, Vector3 position)
        {
            if (!leaf || leaf.localPosition.Equals(position)) return false;
            leaf.localPosition = position;
            return true;
        }
    }
}
