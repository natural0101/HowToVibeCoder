using UnityEngine;
using UnityEngine.Rendering;
using HowToVibeCoder.Core;

namespace HowToVibeCoder.Player
{
    // Small rosin wisps from the authored copper tip. No lightning, beams, or primitive debris.
    public sealed class SolderContactVFX : MonoBehaviour
    {
        ParticleSystem _smoke;
        Material _material;
        public bool Emitting { get; private set; }
        public ParticleSystem Smoke => _smoke;

        void Awake()
        {
            var texture = RuntimeModelLoader.LoadTextureFromDiskOrResources("VFX", "vfx_smoke_wisp_4x4.png");
            if (!texture) return; // Do not replace missing authored smoke with opaque particles.
            _material = new Material(RuntimeModelLoader.UrpParticleShader) { name = "Solder_RosinSmoke", renderQueue = 3015 };
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            Set("_Surface", 1); Set("_Blend", 0); Set("_SrcBlend", (float)BlendMode.SrcAlpha);
            Set("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); Set("_ZWrite", 0); Set("_Cull", (float)CullMode.Off);
            if (_material.HasProperty("_BaseMap")) _material.SetTexture("_BaseMap", texture);
            if (_material.HasProperty("_MainTex")) _material.SetTexture("_MainTex", texture);
            if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", Color.white);
            var go = new GameObject("SolderTipRosinSmoke"); go.transform.SetParent(transform, false); go.layer = gameObject.layer;
            _smoke = go.AddComponent<ParticleSystem>(); _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _smoke.main; main.loop = true; main.playOnAwake = false; main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.55f, .85f); main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.025f, .045f); main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new Color(.63f, .60f, .55f, .20f);
            var shape = _smoke.shape; shape.enabled = false;
            var emission = _smoke.emission; emission.rateOverTime = 0;
            var velocity = _smoke.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(.065f, .10f); velocity.x = new ParticleSystem.MinMaxCurve(-.012f, .012f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.012f, .012f);
            var size = _smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .6f, 1, 2.2f));
            var color = _smoke.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) }); color.color = gradient;
            var sheet = _smoke.textureSheetAnimation; sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = sheet.numTilesY = 4; sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1)); sheet.cycleCount = 1;
            var renderer = _smoke.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = _material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }
        void Set(string property, float value) { if (_material.HasProperty(property)) _material.SetFloat(property, value); }
        public void SetHeating(bool heating, bool contact)
        {
            Emitting = heating && _smoke;
            if (!_smoke) return;
            var emission = _smoke.emission; emission.rateOverTime = heating ? (contact ? 16f : 7f) : 0f;
            if (heating && !_smoke.isPlaying) _smoke.Play();
            else if (!heating && _smoke.isPlaying) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        void OnDisable() { Emitting = false; if (_smoke) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        void OnDestroy() { if (_material) Destroy(_material); }
    }
}
