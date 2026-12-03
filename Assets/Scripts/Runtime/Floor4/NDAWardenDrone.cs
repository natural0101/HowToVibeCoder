using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed class NDAWardenDrone : MonoBehaviour, IDamageable
    {
        public NDAWardenBoss Owner;
        public int Index;
        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageDrone(Index, info);
    }
}
