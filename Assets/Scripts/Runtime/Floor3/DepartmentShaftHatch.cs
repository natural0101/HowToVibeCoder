using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class DepartmentShaftHatch : MonoBehaviour
    {
        public Transform Left, Right;
        public Vector3 LeftClosed, RightClosed;
        public float DropDepth = .35f, SlideDistance = 4.15f;
        public float Openness { get; private set; }
        private LineRenderer _northStrip, _southStrip;
        private bool _unlocked;

        private void Start()
        {
            _northStrip = CreateRimStrip("ShaftRim1");
            _southStrip = CreateRimStrip("ShaftRim-1");
            RefreshStrips();
        }

        private LineRenderer CreateRimStrip(string rimName)
        {
            Transform rim = transform.Find(rimName);
            if (!rim) return null;
            // The metal rim is recessed just below the floor; keep its inset visible on the lip.
            Vector3 center = rim.localPosition + Vector3.up * (rim.localScale.y * .5f + .022f);
            Vector3 half = Vector3.right * (rim.localScale.x * .38f);
            return Floor3IndicatorStrip.Create(transform, rimName + " Indicator", center - half, center + half, .065f);
        }

        public void SetUnlocked(bool unlocked)
        {
            if (_unlocked == unlocked) return;
            _unlocked = unlocked;
            RefreshStrips();
        }

        private void RefreshStrips()
        {
            Color tint = Openness >= 1f ? new Color(1f, .22f, .045f)
                : Openness > 0f ? new Color(1f, .61f, .06f)
                : _unlocked ? new Color(.09f, .94f, .78f) : new Color(.46f, .22f, .08f);
            if (_northStrip) Floor3IndicatorStrip.SetColor(_northStrip, tint);
            if (_southStrip) Floor3IndicatorStrip.SetColor(_southStrip, tint);
        }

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
            float previous = Openness;
            Openness = Mathf.Clamp01(openness);
            if ((previous > 0f) != (Openness > 0f) || (previous >= 1f) != (Openness >= 1f))
                RefreshStrips();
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
