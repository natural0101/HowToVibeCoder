using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class HRDirectorMonitor : MonoBehaviour, IDamageable
    {
        public HRDirectorBoss Owner;
        public int Index;
        private Quaternion _restRotation;
        private float _recoil;

        internal void Bind(HRDirectorBoss owner, int index)
        {
            Owner = owner;
            Index = index;
            _restRotation = transform.localRotation;
        }

        internal void Recoil() => _recoil = 1f;

        internal void Pose(float integrity, float charge, bool overexposed, float dt)
        {
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 5f);
            float pitch = 11f * (1f - integrity) - 16f * charge + 13f * _recoil;
            if (overexposed) pitch += 16f;
            transform.localRotation = _restRotation * Quaternion.Euler(pitch, 0f, (1 - Index) * (1f - integrity) * 9f);
        }

        internal void ResetPose()
        {
            _recoil = 0f;
            transform.localRotation = _restRotation;
        }

        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageMonitor(Index, info);
    }
}

