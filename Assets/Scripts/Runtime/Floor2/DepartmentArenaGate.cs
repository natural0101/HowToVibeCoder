using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // The collider travels with the visible leaf. There is no separate invisible blocker.
    public sealed class DepartmentArenaGate : MonoBehaviour
    {
        public Transform Leaf;
        public BoxCollider LeafCollider;
        public Vector3 ClosedLocalPosition;
        public Vector3 OpenOffset = new Vector3(0, 3.5f, 0);
        public float TravelSeconds = 1f;
        const float LatchStroke = .15f; // Fraction of the cycle spent bolting the stationary leaf.
        Transform boundLeaf, lockBar;
        float openness = 1f;
        public bool IsValid => Leaf && LeafCollider && LeafCollider.transform == Leaf && TravelSeconds > 0;
        public bool IsClosed => IsValid && openness == 0f;
        public bool IsOpen => IsValid && openness == 1f;

        public bool Occupied(CharacterController player) => player && Occupied(player.bounds);

        internal bool Occupied(Bounds capsule)
        {
            if (!IsValid) return false;
            // Swept volume of the whole closing path, including the player's capsule bounds.
            var swept = LeafCollider.bounds;
            Vector3 toClosed = WorldTravel(ClosedLocalPosition);
            swept.Encapsulate(new Bounds(swept.center + toClosed, swept.size));
            swept.Expand(.12f);
            return swept.Intersects(capsule);
        }

        public void SetImmediate(bool open)
        {
            if (SetPose(open ? 1f : 0f)) Physics.SyncTransforms();
        }

        public void Tick(bool open, float dt)
        {
            if (Advance(open, dt, null)) Physics.SyncTransforms();
        }

        internal bool Advance(bool open, float dt, List<Bounds> capsules)
        {
            if (!IsValid || dt <= 0f) return false;
            float next = Mathf.MoveTowards(openness, open ? 1f : 0f, dt / TravelSeconds);
            if (next == openness) return false;
            // A player can stand in a sliding leaf's pocket when the fight ends.
            if (open && capsules != null)
            {
                var leaf = LeafCollider.bounds;
                Vector3 travel = WorldTravel(LocalPosition(next));
                var swept = leaf;
                swept.Encapsulate(new Bounds(leaf.center + travel, leaf.size));
                foreach (var capsule in capsules)
                {
                    if (swept.Intersects(capsule) &&
                        (!leaf.Intersects(capsule) || Vector3.Dot(travel, capsule.center - leaf.center) > 0f))
                        return false;
                }
            }
            return SetPose(next);
        }

        Vector3 LocalPosition(float progress)
        {
            float slide = Mathf.InverseLerp(LatchStroke, 1f, progress);
            return ClosedLocalPosition + OpenOffset * Mathf.SmoothStep(0f, 1f, slide);
        }

        Vector3 WorldTravel(Vector3 localDestination) =>
            (Leaf.parent ? Leaf.parent.TransformPoint(localDestination) : localDestination) - Leaf.position;

        internal bool SetPose(float progress)
        {
            if (!IsValid) return false;
            openness = progress;
            if (boundLeaf != Leaf)
            {
                boundLeaf = Leaf;
                lockBar = Leaf.Find("SafetyBand");
            }
            if (lockBar)
            {
                // The accent bar telescopes to the edges once the leaf is seated.
                float span = LeafCollider.size.x;
                float stroke = Mathf.Min(.28f, span * .18f);
                var scale = lockBar.localScale;
                float width = Mathf.SmoothStep(span, span - 2f * stroke, progress / LatchStroke);
                if (scale.x != width) lockBar.localScale = new Vector3(width, scale.y, scale.z);
            }
            Vector3 position = LocalPosition(progress);
            if (Leaf.localPosition.Equals(position)) return false;
            Leaf.localPosition = position;
            return true;
        }
    }
}
