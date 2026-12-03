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
        float openness = 1f;
        public bool IsValid => Leaf && LeafCollider && LeafCollider.transform == Leaf && TravelSeconds > 0;
        public bool IsClosed => IsValid && openness <= .001f;
        public bool IsOpen => IsValid && openness >= .999f;

        public bool Occupied(CharacterController player)
        {
            if (!IsValid || !player) return false;
            // Swept volume of the whole closing path, including the player's capsule bounds.
            var current = LeafCollider.bounds;
            Vector3 closed = Leaf.parent ? Leaf.parent.TransformPoint(ClosedLocalPosition) : ClosedLocalPosition;
            var swept = new Bounds(current.center, current.size);
            swept.Encapsulate(new Bounds(current.center + closed - Leaf.position, current.size));
            swept.Expand(.12f);
            return swept.Intersects(player.bounds);
        }

        public void SetImmediate(bool open)
        {
            openness = open ? 1f : 0f;
            Apply();
        }

        public void Tick(bool open, float dt)
        {
            float next = Mathf.MoveTowards(openness, open ? 1f : 0f, dt / Mathf.Max(.1f, TravelSeconds));
            if (Mathf.Approximately(next, openness)) return;
            openness = next;
            Apply();
        }

        void Apply()
        {
            if (!IsValid) return;
            Leaf.localPosition = ClosedLocalPosition + OpenOffset * Mathf.SmoothStep(0, 1, openness);
            // It remains visible and solid in both positions, including throughout travel.
            Physics.SyncTransforms();
        }
    }
}
