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

    /// <summary>A single hit. Callers supply finite values; targets decide how to apply them.</summary>
    public struct DamageInfo
    {
        /// <summary>Nonnegative base damage before the target's modifiers.</summary>
        public float Amount;
        /// <summary>Multiplier for ego damage on targets that track ego.</summary>
        public float EgoBreakMultiplier;
        /// <summary>Armor penetration, from 0 (none) to 1 (full).</summary>
        public float ArmorPiercing;
        public DamageKind Kind;
        /// <summary>World-space point of impact.</summary>
        public Vector3 HitPoint;
        /// <summary>World-space direction of the incoming hit, not the surface normal.</summary>
        public Vector3 HitDirection;
        /// <summary>Source of the hit; may be null for environmental damage.</summary>
        public GameObject Instigator;
    }

    public interface IDamageable
    {
        /// <summary>Offers a hit to the target, which may react without losing health.</summary>
        /// <returns>True when the target accepts the hit; not a kill or health-loss indicator.</returns>
        bool ApplyDamage(DamageInfo info);
    }

    public interface IParryable
    {
        /// <summary>Attempts to redirect the incoming projectile.</summary>
        /// <param name="newDirection">Finite, nonzero world-space direction after the parry.</param>
        /// <param name="parrier">Object credited with the reflected hit.</param>
        /// <returns>True if the projectile accepted this parry.</returns>
        bool TryParry(Vector3 newDirection, GameObject parrier);
    }

    public interface IElectrifiable
    {
        /// <summary>Triggers the target's electrical response.</summary>
        /// <param name="duration">Finite, nonnegative seconds; instant reactions may ignore this value.</param>
        void Electrify(float duration);
    }
}
