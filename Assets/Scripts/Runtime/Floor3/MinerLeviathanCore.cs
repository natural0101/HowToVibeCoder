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
        private const int RimSegments = 32;
        private static readonly Color FrozenBlue = new Color(.12f, .55f, 1f);
        private static readonly Color IceGlint = new Color(.72f, .97f, 1f);
        private LineRenderer _rim;
        private float _hitPulse;

        public bool ApplyDamage(DamageInfo info)
        {
            if (!isActiveAndEnabled || !Owner || !Owner.DamageCore(info)) return false;
            _hitPulse = HitPulseDuration;
            return true;
        }

        private void LateUpdate()
        {
            if (!Owner || !Owner.isActiveAndEnabled || !Owner.Active || Owner.IntroRemaining > 0f)
            {
                HideRim();
                return;
            }

            bool exposed = Owner.CoreExposed;
            float warmth = Owner.RackWarmth;
            if (!exposed && warmth <= 0f) { HideRim(); return; }
            if (!_rim) CreateRim();
            _rim.enabled = true;

            // The warm arc fills clockwise with rack heat; it closes exactly when the valve is ready.
            int points = exposed ? RimSegments : Mathf.Clamp(1 + Mathf.CeilToInt(warmth * RimSegments), 2, RimSegments);
            int previous = _rim.positionCount;
            if (previous != points) _rim.positionCount = points;
            for (int i = previous; i < points; i++)
            {
                float angle = 2f * Mathf.PI * i / RimSegments;
                _rim.SetPosition(i, new Vector3(.36f * Mathf.Sin(angle), .36f * Mathf.Cos(angle), .16f));
            }
            _rim.loop = exposed || warmth >= 1f;
            if (!exposed)
            {
                _hitPulse = 0f;
                _rim.transform.localRotation = Quaternion.identity;
                _rim.startColor = new Color(.75f, .16f, .035f);
                _rim.endColor = Color.Lerp(new Color(1f, .42f, .08f), new Color(1f, .86f, .34f), warmth);
                _rim.widthMultiplier = Mathf.Lerp(.03f, .065f, warmth);
                return;
            }

            // Only the frozen ring sweeps; later phases quicken its icy leading edge.
            _rim.transform.Rotate(0f, 0f, -Time.deltaTime * (95f + 30f * Owner.Phase), Space.Self);
            float hit = _hitPulse / HitPulseDuration;
            _rim.startColor = Color.Lerp(FrozenBlue, Color.white, hit);
            _rim.endColor = Color.Lerp(IceGlint, Color.white, hit);
            _rim.widthMultiplier = Mathf.Lerp(.055f, .095f, hit);
            _hitPulse = Mathf.Max(0f, _hitPulse - Time.deltaTime);
        }

        private void CreateRim()
        {
            // Trace the front coolant manifold. The boss still owns the ceramic rods'
            // heat, wind-up and thaw colours; neither the cage nor its hitbox moves.
            var rim = new GameObject("Coolant manifold rim");
            rim.transform.SetParent(transform, false);
            rim.layer = gameObject.layer;
            _rim = rim.AddComponent<LineRenderer>();
            _rim.sharedMaterial = AttackWindupCue.Material;
            _rim.useWorldSpace = false;
            _rim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _rim.receiveShadows = false;
            _rim.positionCount = 0;
            _rim.widthCurve = new AnimationCurve(
                new Keyframe(0f, .8f), new Keyframe(.78f, .8f),
                new Keyframe(.93f, 1.45f), new Keyframe(1f, .8f));
        }

        private void OnDisable() => HideRim();

        private void HideRim()
        {
            if (_rim) _rim.enabled = false;
            _hitPulse = 0f;
        }
    }
}
