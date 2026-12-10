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

        // Sweep mirrored pairs inside the four authored balcony sightlines. Move the
        // camera and its hitbox together; the marked shooter holds still until release.
        internal void FlyPatrol(float elapsed, float dt)
        {
            float sweep = .5f + .5f * Mathf.Sin(elapsed * 1.7f + (Index / 2) * Mathf.PI);
            float inward = Index % 2 == 0 ? 1f : -1f;
            Vector3 offset = new Vector3(inward * .7f * sweep, .22f * sweep, .25f * (1f - sweep));
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, _station + offset, dt * 1.25f);
        }

        internal void ReturnToStation() => transform.localPosition = _station;
        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageDrone(Index, info);
    }
}
