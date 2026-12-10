using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed class NDAWardenDrone : MonoBehaviour, IDamageable
    {
        public NDAWardenBoss Owner;
        public int Index;
        private Vector3 _station;

        internal void Bind(NDAWardenBoss owner, int index)
        {
            Owner = owner;
            Index = index;
            _station = transform.localPosition;
        }

        // Keep the rear pair above the front pair and each pair in its own depth lane.
        internal void FlyPatrol(float elapsed, float dt)
        {
            const float sweepPeriod = 6f;
            bool rearPair = Index >= 2;
            float phase = elapsed * (2f * Mathf.PI / sweepPeriod);
            float sweep = .5f + .5f * Mathf.Cos(phase + (rearPair ? Mathf.PI : 0f));
            float inward = Index % 2 == 0 ? 1f : -1f;
            float height = (rearPair ? .6f : 0f) + .12f * sweep;
            Vector3 offset = new Vector3(inward * .6f * sweep, height, 0f);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, _station + offset, dt * .9f);
        }

        internal void ReturnToStation() => transform.localPosition = _station;
        private void OnDisable()
        {
            if (Owner) Owner.InterruptDrone(Index);
        }
        private void OnDestroy()
        {
            if (Owner) Owner.DetachDrone(this, Index);
        }
        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageDrone(Index, info);
    }
}
