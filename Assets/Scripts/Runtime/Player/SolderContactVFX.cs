using UnityEngine;
using UnityEngine.Rendering;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;

namespace HowToVibeCoder.Player
{
    // Rosin wisps while heating; tiny incandescent flecks only on confirmed contact.
    public sealed class SolderContactVFX : MonoBehaviour
    {
        ParticleSystem _smoke;
        ParticleSystem _sparks;
        Material _material;
        Material _sparkMaterial;
        Texture2D _ownedSmokeTexture;
        Texture2D _ownedSparkTexture;
        public bool Emitting { get; private set; }
        public ParticleSystem Smoke => _smoke;

        void Awake()
        {
            var particleShader = RuntimeModelLoader.UrpParticleShader;
            if (!particleShader) return;
            CreateContactSparks();
            var texture = CombatJuiceVFX.LoadVfxTexture("vfx_smoke_wisp_4x4.png", out bool ownsTexture);
            if (ownsTexture) _ownedSmokeTexture = texture;
            if (!texture) return; // Do not replace missing authored smoke with opaque particles.
            _material = new Material(particleShader) { name = "Solder_RosinSmoke", renderQueue = 3015 };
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

        void CreateContactSparks()
        {
            var texture = CombatJuiceVFX.LoadVfxTexture("vfx_spark_streak.png", out bool ownsTexture);
            if (ownsTexture) _ownedSparkTexture = texture;
            if (!texture) return;

            var sparks = new GameObject("SolderTipContactSparks");
            sparks.transform.SetParent(transform, false);
            sparks.layer = gameObject.layer;
            _sparks = sparks.AddComponent<ParticleSystem>();
            _sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 12;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.08f, .16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.28f, .65f);
            main.startSize = new ParticleSystem.MinMaxCurve(.007f, .014f);
            main.gravityModifier = .22f;

            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .001f;
            var emission = _sparks.emission;
            emission.rateOverTime = 12f;
            var color = _sparks.colorOverLifetime;
            var cooling = new Gradient();
            cooling.SetKeys(new[] { new GradientColorKey(new Color(1f, .83f, .53f), 0f),
                                    new GradientColorKey(new Color(.96f, .32f, .08f), 1f) },
                            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.enabled = true;
            color.color = cooling;

            _sparkMaterial = RuntimeModelLoader.CreateAdditiveHdrMaterial(Color.white);
            _sparkMaterial.name = "Solder_ContactSparks";
            if (_sparkMaterial.HasProperty("_BaseMap")) _sparkMaterial.SetTexture("_BaseMap", texture);
            if (_sparkMaterial.HasProperty("_MainTex")) _sparkMaterial.SetTexture("_MainTex", texture);
            var renderer = _sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.4f;
            renderer.velocityScale = .025f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void Set(string property, float value) { if (_material.HasProperty(property)) _material.SetFloat(property, value); }
        public void SetHeating(bool heating, bool contact)
        {
            if (!isActiveAndEnabled) return;
            if (_sparks && heating && contact && !_sparks.isEmitting)
            {
                _sparks.Play(false);
                _sparks.Emit(3);
            }
            else if (_sparks && (!heating || !contact) && _sparks.isEmitting)
            {
                _sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            Emitting = heating && _smoke;
            if (!_smoke) return;
            var emission = _smoke.emission; emission.rateOverTime = heating ? (contact ? 16f : 7f) : 0f;
            if (heating && !_smoke.isEmitting) _smoke.Play(false);
            else if (!heating && _smoke.isEmitting) _smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
        void OnDisable()
        {
            Emitting = false;
            if (_smoke) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_sparks) _sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void OnDestroy()
        {
            if (_smoke) Destroy(_smoke.gameObject);
            if (_sparks) Destroy(_sparks.gameObject);
            if (_material) Destroy(_material);
            if (_sparkMaterial) Destroy(_sparkMaterial);
            if (_ownedSmokeTexture) Destroy(_ownedSmokeTexture);
            if (_ownedSparkTexture) Destroy(_ownedSparkTexture);
        }
    }
}
