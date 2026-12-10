using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class MinerLeviathanCore : MonoBehaviour, IDamageable
    {
        public MinerLeviathanBoss Owner;

        private const float HitPulseDuration = .18f;
        private static readonly Color FrozenBlue = new Color(.15f, .65f, 1f);
        private LineRenderer _frostRim;
        private float _hitPulse;

        public bool ApplyDamage(DamageInfo info)
        {
            if (!isActiveAndEnabled || !Owner || !Owner.DamageCore(info)) return false;
            _hitPulse = HitPulseDuration;
            return true;
        }

        private void LateUpdate()
        {
            if (!Owner || !Owner.isActiveAndEnabled || !Owner.Active || !Owner.CoreExposed || Owner.IntroRemaining > 0f)
            {
                HideRim();
                return;
            }

            if (!_frostRim) CreateFrostRim();
            _frostRim.enabled = true;
            float pulse = _hitPulse / HitPulseDuration;
            _frostRim.widthMultiplier = Mathf.Lerp(.045f, .085f, pulse);
            _frostRim.startColor = _frostRim.endColor = Color.Lerp(FrozenBlue, Color.white, pulse);
            _hitPulse = Mathf.Max(0f, _hitPulse - Time.deltaTime);
        }

        private void CreateFrostRim()
        {
            // Trace the front coolant manifold. The boss still owns the ceramic rods'
            // heat, wind-up and thaw colours; neither the cage nor its hitbox moves.
            var rim = new GameObject("Frozen coolant rim");
            rim.transform.SetParent(transform, false);
            rim.layer = gameObject.layer;
            _frostRim = rim.AddComponent<LineRenderer>();
            _frostRim.sharedMaterial = AttackWindupCue.Material;
            _frostRim.useWorldSpace = false;
            _frostRim.loop = true;
            _frostRim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _frostRim.receiveShadows = false;
            const int segments = 32;
            _frostRim.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                _frostRim.SetPosition(i, new Vector3(.36f * Mathf.Cos(angle), .36f * Mathf.Sin(angle), .16f));
            }
        }

        private void OnDisable() => HideRim();

        private void HideRim()
        {
            if (_frostRim) _frostRim.enabled = false;
            _hitPulse = 0f;
        }
    }
}
