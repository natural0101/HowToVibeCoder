using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class MinerLeviathanCore : MonoBehaviour, IDamageable
    {
        public MinerLeviathanBoss Owner;
        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageCore(info);
    }
}
