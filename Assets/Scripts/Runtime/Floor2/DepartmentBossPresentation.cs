using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // Shared lifecycle for department bosses; no changes to damage, rewards or model assets.
    internal sealed class DepartmentBossPresentation
    {
        readonly Transform owner, visual;
        readonly Vector3 restPosition;
        readonly Quaternion restRotation, downRotation;
        readonly Dictionary<Collider, bool> colliders = new();
        readonly Dictionary<Animator, bool> animators = new();
        readonly Dictionary<Animation, bool> legacy = new();
        readonly Dictionary<Light, bool> lights = new();
        readonly Dictionary<Renderer, MaterialPropertyBlock> blocks = new();
        readonly Dictionary<Renderer, MaterialPropertyBlock[]> slotBlocks = new();
        Vector3 fallPosition;
        Quaternion fallRotation;
        float elapsed;
        bool down;
        public DepartmentBossPresentation(Transform owner, Transform visual, bool fallBack = false)
        {
            this.owner = owner; this.visual = visual;
            foreach (var c in owner.GetComponentsInChildren<Collider>(true)) colliders[c] = c.enabled;
            if (!visual) return;
            restPosition = visual.localPosition; restRotation = visual.localRotation;
            downRotation = restRotation * Quaternion.Euler(fallBack ? -76 : 76, 0, 0);
            foreach (var a in visual.GetComponentsInChildren<Animator>(true)) animators[a] = a.enabled;
            foreach (var a in visual.GetComponentsInChildren<Animation>(true)) legacy[a] = a.enabled;
            foreach (var l in owner.GetComponentsInChildren<Light>(true)) lights[l] = l.enabled;
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block); blocks[r] = block;
                var slots = new MaterialPropertyBlock[r.sharedMaterials.Length];
                for (int i = 0; i < slots.Length; i++) { slots[i] = new MaterialPropertyBlock(); r.GetPropertyBlock(slots[i], i); }
                slotBlocks[r] = slots;
            }
        }
        public void SetColliders(bool enabled)
        { foreach (var c in colliders) if (c.Key) c.Key.enabled = enabled && c.Value; }
        public void Restore()
        {
            down = false; elapsed = 0;
            if (visual) { visual.gameObject.SetActive(true); visual.localPosition = restPosition; visual.localRotation = restRotation; }
            foreach (var a in animators) if (a.Key) a.Key.enabled = a.Value;
            foreach (var a in legacy) if (a.Key) a.Key.enabled = a.Value;
            foreach (var l in lights) if (l.Key) l.Key.enabled = l.Value;
            foreach (var r in blocks) if (r.Key) r.Key.SetPropertyBlock(r.Value);
            foreach (var r in slotBlocks) if (r.Key)
                for (int i = 0; i < r.Value.Length; i++) r.Key.SetPropertyBlock(r.Value[i], i);
            SetColliders(true);
        }
        public void PowerDown(bool immediate = false)
        {
            down = true; elapsed = immediate ? 1.2f : 0;
            SetColliders(false);
            if (!visual) return;
            visual.gameObject.SetActive(true); fallPosition = visual.localPosition; fallRotation = visual.localRotation;
            foreach (var a in animators) if (a.Key) a.Key.enabled = false;
            foreach (var a in legacy) if (a.Key) a.Key.enabled = false;
            foreach (var l in lights) if (l.Key) l.Key.enabled = false;
            foreach (var p in owner.GetComponentsInChildren<ParticleSystem>(true)) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (var r in blocks)
            {
                if (!r.Key) continue;
                var block = new MaterialPropertyBlock(); r.Key.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", Color.black); block.SetColor("emissiveFactor", Color.black); r.Key.SetPropertyBlock(block);
            }
            foreach (var r in slotBlocks)
            {
                if (!r.Key) continue;
                for (int i = 0; i < r.Value.Length; i++)
                {
                    var block = new MaterialPropertyBlock(); r.Key.GetPropertyBlock(block, i);
                    block.SetColor("_EmissionColor", Color.black); block.SetColor("emissiveFactor", Color.black);
                    r.Key.SetPropertyBlock(block, i);
                }
            }
            if (immediate) ApplyPose();
        }
        public void Tick(float dt)
        {
            if (!down || !visual || elapsed >= 1.2f) return;
            elapsed = Mathf.Min(1.2f, elapsed + dt); ApplyPose();
        }
        void ApplyPose()
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / 1.2f);
            visual.localPosition = Vector3.Lerp(fallPosition, restPosition, t);
            visual.localRotation = Quaternion.Slerp(fallRotation, downRotation, t);
            // Ground the solid model, not transient trails or particle bounds.
            float lowest = float.PositiveInfinity;
            foreach (var renderer in blocks.Keys)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    lowest = Mathf.Min(lowest, renderer.bounds.min.y);
            }
            if (!float.IsInfinity(lowest))
            {
                float correction = owner.position.y + .025f - lowest;
                // A hovering boss descends over the shot, but must never sink below the floor.
                visual.position += Vector3.up * (correction < 0f ? correction * t : correction);
            }
        }
    }
}
