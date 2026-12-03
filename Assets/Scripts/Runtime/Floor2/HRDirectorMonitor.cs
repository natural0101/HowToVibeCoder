using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class HRDirectorMonitor : MonoBehaviour, IDamageable
    {
        public HRDirectorBoss Owner;
        public int Index;
        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageMonitor(Index, info);
    }
}

