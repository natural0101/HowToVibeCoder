using UnityEngine;

namespace HowToVibeCoder.Core
{
    public enum DamageKind
    {
        Net,
        Belt,
        SolderingIron,
        Bullet,
        Shotgun,
        Explosion,
        Electric
    }

    public struct DamageInfo
    {
        public float Amount;
        public float EgoBreakMultiplier;
        public float ArmorPiercing;
        public DamageKind Kind;
        public Vector3 HitPoint;
        public Vector3 HitDirection;
        public GameObject Instigator;
    }

    public interface IDamageable
    {
        bool ApplyDamage(DamageInfo info);
    }

    public interface IParryable
    {
        bool TryParry(Vector3 newDirection, GameObject parrier);
    }

    public interface IElectrifiable
    {
        void Electrify(float duration);
    }
}
