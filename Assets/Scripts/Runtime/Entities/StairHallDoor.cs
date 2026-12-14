using HowToVibeCoder.Coop;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // A local automatic operator, not an interactable or a quest gate. It owns
    // neither the route nor actor state. The leaf never blocks the nav query,
    // a carried colleague or an older save taken directly on the threshold.
    [DefaultExecutionOrder(510)]
    public sealed class StairHallDoor : MonoBehaviour
    {
        private const float Stroke = 1.155f;
        private Vector3 _closed;
        private float _travel, _hold;

        private void Awake() => _closed = transform.localPosition;

        private void LateUpdate()
        {
            float safe = 0f;
            float opening = .724f;
            bool approach = false;
            void Observe(Transform actor)
            {
                if (!actor || !actor.gameObject.activeInHierarchy) return;
                Vector3 p = actor.position;
                if (p.y < -1.02f || p.y > 2.1f || p.z < .46f) return;
                float dx = Mathf.Abs(p.x - StairHall.DoorX);
                float dz = Mathf.Max(0, Mathf.Abs(p.z - StairHall.DoorZ) - .56f);
                // The inside sensor covers the level apron, not the flight.
                // Outside, a wider field lets people walk in from the lobby.
                bool inside = p.x < StairHall.DoorX;
                if (inside && p.x < -4.92f) return;
                // Taper the approach across the jambs. From outside, use
                // the entire approach for a fast runner, not the last 50 cm.
                float range = inside ? .952f : 2.23f;
                float lateral = inside ? dz : dz * 1.24f;
                float distance = Mathf.Sqrt(dx * dx + lateral * lateral);
                safe = Mathf.Max(safe, 1f - Mathf.InverseLerp(.425f, range, distance));
                if (inside ? p.z < 1.97f || distance < .863f : distance < range)
                {
                    approach = true;
                    if (!inside) opening = .535f;
                }
            }
            if (PlayerFPSController.Instance) Observe(PlayerFPSController.Instance.transform);
            var intern = Soul.InternDroneCompanion.Instance;
            if (intern && intern.IsActiveInSolo && intern.Cabinet)
            {
                Vector3 p = intern.Cabinet.position;
                if (p.y > -.32f && Mathf.Abs(p.x - StairHall.DoorX) < .83f &&
                    Mathf.Abs(p.z - StairHall.DoorZ) < .67f) approach = true;
            }
            var lan = LanCoopSession.Instance;
            if (lan && lan.IsCoopActive)
                foreach (var other in lan.RemoteAvatars)
                    if (other) Observe(other.transform);
            var coders = VibeCoderManager.Instance;
            if (coders)
                for (int i = 0; i < coders.ActiveCoders.Count; i++)
                    if (coders.ActiveCoders[i]) Observe(coders.ActiveCoders[i].transform);

            float dt = Time.deltaTime;
            if (approach) _hold = .84f;
            else _hold = Mathf.Max(0, _hold - dt);
            float next = Mathf.MoveTowards(_travel, _hold > 0 ? 1 : 0, dt / (_hold > 0 ? opening : .94f));
            // Safety curtain wins over easing on a sprint, a sudden reversal,
            // or when a checkpoint is loaded with the camera inside the slot.
            next = Mathf.Max(next, safe);
            if (next == _travel) return;
            _travel = next;
            transform.localPosition = _closed + Vector3.forward * (Stroke * Mathf.SmoothStep(0, 1, _travel));
        }
    }
}
