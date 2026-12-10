using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // The Warden publishes the firing lane in LateUpdate; dress that lane before rendering.
    [DefaultExecutionOrder(100)]
    public sealed class NDAWardenDrone : MonoBehaviour, IDamageable
    {
        public NDAWardenBoss Owner;
        public int Index;
        private Vector3 _station;
        private readonly List<LineRenderer> _windupLines = new(2);
        private int _bossChildCount = -1;
        private Light _optic;
        private bool _returningToStation;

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

        // Both wind-up lines belong to the boss. The straight one, unlike the iris ring,
        // carries the exact muzzle and frozen aim point used by the projectile.
        private LineRenderer FindVolley()
        {
            Transform root = Owner.transform;
            if (_bossChildCount != root.childCount)
            {
                _bossChildCount = root.childCount;
                _windupLines.Clear();
                for (int i = 0; i < _bossChildCount; i++)
                {
                    if (root.GetChild(i).TryGetComponent(out LineRenderer line) &&
                        line.useWorldSpace && line.sharedMaterial == AttackWindupCue.Material)
                        _windupLines.Add(line);
                }
            }

            foreach (var line in _windupLines)
                if (line && line.enabled && !line.loop && line.positionCount == 2 &&
                    (line.GetPosition(0) - transform.position).sqrMagnitude < .0001f)
                    return line;
            return null;
        }

        private void LateUpdate()
        {
            _returningToStation = false;
            var line = Owner && Owner.isActiveAndEnabled && Owner.Active && Owner.Phase == 1 ? FindVolley() : null;
            if (!line)
            {
                if (_optic) _optic.enabled = false;
                return;
            }

            Vector3 origin = line.GetPosition(0);
            Vector3 aim = line.GetPosition(1) - origin;
            float distance = aim.magnitude;
            if (distance < .01f)
            {
                if (_optic) _optic.enabled = false;
                return;
            }

            // AttackWindupCue.Prepare maps the real wind-up to this width every frame,
            // even on pause. No independent volley clock or second targeting calculation.
            float progress = Mathf.InverseLerp(.055f, .14f, line.startWidth);
            float focus = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / .64f));
            Vector3 across = Vector3.Cross(Vector3.up, aim.normalized);
            across = across.sqrMagnitude > .0001f ? across.normalized : Vector3.right;
            float sweep = Mathf.Cos(progress * Mathf.PI * 4f) * ((Index & 1) == 0 ? 1f : -1f);
            aim += across * (sweep * (1f - focus) * Mathf.Min(2f, distance * .16f));
            Vector3 direction = aim.normalized;
            float reach = aim.magnitude;
            if (Physics.Raycast(origin, direction, out var hit, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(Owner.transform)) reach = hit.distance;
                else
                {
                    // The dart ignores its launcher; its sight must still stop at cover behind it.
                    foreach (var other in Physics.RaycastAll(origin, direction, reach, ~0, QueryTriggerInteraction.Ignore))
                        if (!other.collider.transform.IsChildOf(Owner.transform)) reach = Mathf.Min(reach, other.distance);
                }
            }

            Color signal = Color.Lerp(new Color(1f, .24f, .045f), new Color(1f, .84f, .46f), focus);
            line.SetPosition(1, origin + direction * reach);
            line.startWidth = Mathf.Lerp(.034f, .07f, focus);
            line.endWidth = line.startWidth * .65f;
            line.startColor = line.endColor = signal;
            if (!_optic)
            {
                var lens = new GameObject("Volley searchlight");
                lens.transform.SetParent(transform, false);
                _optic = lens.AddComponent<Light>();
                _optic.type = LightType.Spot;
                _optic.shadows = LightShadows.None;
            }
            _optic.transform.forward = direction;
            _optic.color = signal;
            _optic.range = reach * 1.35f + 1f;
            _optic.intensity = Mathf.Clamp(reach * reach * .45f, 5f, 200f);
            _optic.spotAngle = Mathf.Lerp(22f, 6f, focus);
            _optic.innerSpotAngle = _optic.spotAngle * .72f;
            _optic.enabled = true;
        }

        internal void ReturnToStation()
        {
            _returningToStation = true;
            transform.localPosition = _station;
            if (_optic) _optic.enabled = false;
            WardenDroneBreakup.ClearFor(Owner);
        }

        private void OnEnable() => _returningToStation = false;

        private void OnDisable()
        {
            if (_optic) _optic.enabled = false;
            if (!Owner) return;
            Owner.InterruptDrone(Index);
            // A lethal hit parks the anchor immediately. Entrance, save restore and
            // hierarchy deactivation also park it, but must never manufacture a kill.
            if (!_returningToStation && !gameObject.activeSelf && Owner.isActiveAndEnabled &&
                Owner.Active && !Owner.Defeated && gameObject.scene.isLoaded)
            {
                var health = Owner.CaptureState().DroneHealth;
                if ((uint)Index < (uint)health.Length && health[Index] <= 0f)
                    WardenDroneBreakup.Play(this);
            }
        }
        private void OnDestroy()
        {
            if (Owner) Owner.DetachDrone(this, Index);
        }
        public bool ApplyDamage(DamageInfo info)
        {
            _returningToStation = false;
            return Owner && Owner.DamageDrone(Index, info);
        }
    }
}
