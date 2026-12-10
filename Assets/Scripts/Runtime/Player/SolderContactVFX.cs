using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;

namespace HowToVibeCoder.Player
{
    // Effects originate on the copper chisel, never at the camera's aim point.
    [DefaultExecutionOrder(1001)] // Check reticle clearance after viewmodel wall avoidance.
    public sealed class SolderContactVFX : MonoBehaviour
    {
        ParticleSystem _smoke;
        ParticleSystem _sparks;
        Material _material;
        Material _sparkMaterial;
        Material _copperFallback;
        SolderArcSpark _contactArc;
        Camera _view;
        ParticleSystemRenderer _sparkRenderer;
        readonly List<(MeshRenderer renderer, int slot, bool bead, Material original)> _tipSlots = new();
        MaterialPropertyBlock _tipBlock;
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly Color Cherry = new Color(.82f, .022f, .009f);
        static readonly Color HotCopper = new Color(2.4f, .38f, .045f);
        static readonly Color HotBead = new Color(4.0f, 2.15f, 1.05f);
        float _heat, _nextEmber;
        bool _heating;
        Texture2D _ownedSmokeTexture;
        Texture2D _ownedSparkTexture;
        public bool Emitting { get; private set; }
        public ParticleSystem Smoke => _smoke;

        void Awake()
        {
            _tipBlock = new MaterialPropertyBlock();
            _view = GetComponentInParent<Camera>(true);
            BindTip();
            SetTipHeat(0f);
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

        void BindTip()
        {
            // The procedural fallback puts its bead under this anchor; the GLB is its parent.
            var root = GetComponentInChildren<MeshFilter>(true) ? transform : transform.parent;
            if (!root) return;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.TryGetComponent(out MeshRenderer renderer) || !filter.sharedMesh) continue;
                var mesh = filter.sharedMesh;
                var tip = filter.transform.InverseTransformPoint(transform.position);
                var materials = renderer.sharedMaterials;
                bool replaced = false;
                for (int i = 0; i < Mathf.Min(materials.Length, mesh.subMeshCount); i++)
                {
                    var mat = materials[i];
                    if (!mat) continue;
                    // The viewmodel normally assigns one emissive material to both submeshes.
                    // Resolve by physical distance: bead touches the anchor, chisel ends 13 mm back.
                    var nearest = filter.transform.TransformPoint(mesh.GetSubMesh(i).bounds.ClosestPoint(tip));
                    float distance = transform.InverseTransformPoint(nearest).magnitude;
                    if (distance > .017f) continue;
                    Material original = null;
                    if (!mat.HasProperty(EmissionColor) || !mat.IsKeywordEnabled("_EMISSION"))
                    {
                        if (mat.name != "Forged copper" && mat.name != "POS-61") continue;
                        if (!_copperFallback)
                            _copperFallback = RuntimeModelLoader.CreateUrpLitMaterial(new Color(.82f, .28f, .105f), .68f, .4f, Cherry);
                        if (!_copperFallback) continue;
                        original = mat;
                        materials[i] = _copperFallback;
                        replaced = true;
                    }
                    _tipSlots.Add((renderer, i, distance < .003f, original));
                }
                if (replaced) renderer.sharedMaterials = materials;
            }
        }

        void SetTipHeat(float heat)
        {
            _heat = heat;
            foreach (var part in _tipSlots)
            {
                if (!part.renderer) continue;
                part.renderer.GetPropertyBlock(_tipBlock, part.slot);
                _tipBlock.SetColor(EmissionColor, Color.Lerp(Cherry, part.bead ? HotBead : HotCopper, heat));
                part.renderer.SetPropertyBlock(_tipBlock, part.slot);
            }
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
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.08f, .16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .28f);
            main.startSize = new ParticleSystem.MinMaxCurve(.007f, .014f);
            main.gravityModifier = .025f;

            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .001f;
            var emission = _sparks.emission;
            emission.rateOverTime = 0f;
            var color = _sparks.colorOverLifetime;
            var cooling = new Gradient();
            cooling.SetKeys(new[] { new GradientColorKey(new Color(1f, .83f, .53f), 0f),
                                    new GradientColorKey(new Color(.96f, .32f, .08f), 1f) },
                            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.enabled = true;
            color.color = cooling;

            _sparkMaterial = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(2.4f, 1.9f, 1.4f));
            _sparkMaterial.name = "Solder_ContactSparks";
            if (_sparkMaterial.HasProperty("_BaseMap")) _sparkMaterial.SetTexture("_BaseMap", texture);
            if (_sparkMaterial.HasProperty("_MainTex")) _sparkMaterial.SetTexture("_MainTex", texture);
            _sparkRenderer = _sparks.GetComponent<ParticleSystemRenderer>();
            _sparkRenderer.sharedMaterial = _sparkMaterial;
            _sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            _sparkRenderer.lengthScale = 1.4f;
            _sparkRenderer.velocityScale = .025f;
            _sparkRenderer.maxParticleSize = .015f;
            _sparkRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _sparkRenderer.receiveShadows = false;
            _contactArc = VolumetricLightningVFX.CreateSolderContactArc(transform, _sparkMaterial);
        }

        void Set(string property, float value) { if (_material.HasProperty(property)) _material.SetFloat(property, value); }
        void SetContact(bool striking)
        {
            if (!_contactArc || _contactArc.gameObject.activeSelf == striking) return;
            _contactArc.gameObject.SetActive(striking);
            var emission = _sparks.emission;
            emission.rateOverTime = striking ? 12f : 0f;
            if (striking) _sparks.Emit(3);
        }

        public void SetHeating(bool heating, bool contact)
        {
            if (!isActiveAndEnabled) return;
            float heat = Mathf.MoveTowards(_heat, heating ? 1f : 0f, Time.deltaTime * (heating ? 3.8f : 2f));
            if (_heat != heat) SetTipHeat(heat);
            if (_sparks && heating != _heating)
            {
                if (heating) _sparks.Play(false);
                else _sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            _heating = heating;
            SetContact(heating && contact);
            if (_sparks && heating && Time.time >= _nextEmber)
            {
                // Slow, rising flecks use the same cooled streak texture as the fast contact sparks.
                var ember = new ParticleSystem.EmitParams {
                    velocity = new Vector3(Random.Range(.018f, .038f), Random.Range(.072f, .105f), 0f),
                    startLifetime = Random.Range(.28f, .42f),
                    startSize = Random.Range(.005f, .009f),
                    startColor = new Color(1f, .56f, .23f)
                };
                _sparks.Emit(ember, 1);
                _nextEmber = Time.time + Random.Range(.16f, .27f);
            }
            Emitting = heating && _smoke;
            if (!_smoke) return;
            var emission = _smoke.emission; emission.rateOverTime = heating ? (contact ? 9f : 4f) : 0f;
            if (heating && !_smoke.isEmitting) _smoke.Play(false);
            else if (!heating && _smoke.isEmitting) _smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
        void LateUpdate()
        {
            if (!_view || !_sparkRenderer || !_sparks.IsAlive(false)) return;
            var tip = _view.transform.InverseTransformPoint(transform.position);
            // Include the maximum travel of a live fleck, not just its emission point.
            _sparkRenderer.enabled = SolderArcSpark.ClearsReticle(tip, .07f);
        }

        void OnDisable()
        {
            Emitting = false;
            _heating = false;
            _nextEmber = 0f;
            if (_heat != 0f) SetTipHeat(0f);
            SetContact(false);
            if (_smoke) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_sparks) _sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void OnDestroy()
        {
            foreach (var part in _tipSlots)
            {
                if (!part.renderer) continue;
                part.renderer.SetPropertyBlock(null, part.slot);
                if (!part.original) continue;
                var materials = part.renderer.sharedMaterials;
                if (materials[part.slot] != _copperFallback) continue;
                materials[part.slot] = part.original;
                part.renderer.sharedMaterials = materials;
            }
            if (_copperFallback) Destroy(_copperFallback);
            if (_contactArc) Destroy(_contactArc.gameObject);
            if (_smoke) Destroy(_smoke.gameObject);
            if (_sparks) Destroy(_sparks.gameObject);
            if (_material) Destroy(_material);
            if (_sparkMaterial) Destroy(_sparkMaterial);
            if (_ownedSmokeTexture) Destroy(_ownedSmokeTexture);
            if (_ownedSparkTexture) Destroy(_ownedSparkTexture);
        }
    }
}
