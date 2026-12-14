using System.Collections;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace HowToVibeCoder.VFX
{
    /// <summary>
    /// AAA Unity 6 URP 17 Forward+ (ACES + Bloom) Combat VFX System:
    /// - Smoke-dominant physical explosions (VFX_BlackbodyExplosion.shader + vfx_explosion_smoke_4x4.png):
    ///   grounded 1.1-1.8m radius, tight white-orange ignition heart cooling into lush light-to-dark grey
    ///   volumetric billowing smoke with warm orange underglow and cool cyan rim light, razor-thin
    ///   incandescent needle sparks (vfx_spark_streak.png, 0.012-0.026m), tumbling debris chunks,
    ///   subtle thin heat-shockwave ring, warm bounce light (7f / 8m), and carbon scorch decal.
    /// - Realistic licking atrium fire pillars (VFX_RealisticFire.shader + vfx_fire_tongues_4x4.png)
    ///   with rising dark smoke plume, floor-hugging translucent wisps, and crisp drifting embers.
    /// - Tight directional muzzle flashes (vfx_muzzle_flash_2x2.png front + 3D axial gas-jet fins),
    ///   curling gunsmoke wisps, razor-thin brass-gold tracers (0.008m), needle impact sparks, chips,
    ///   dust wisps, and surface-aligned carbon scorch decals (vfx_scorch_decal.png).
    /// - Holographic Cyan Speech Bubbles (SpawnHologramBubble using VFX_HologramBubble.shader + crisp Cyrillic UI).
    /// </summary>
    public sealed class CombatJuiceVFX : MonoBehaviour
    {
        public static CombatJuiceVFX Instance { get; private set; }

        private static readonly List<ParticleSystemVertexStream> FlipbookBlendStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.UV2,
            ParticleSystemVertexStream.AnimBlend
        };

        private Texture2D _explosionSmokeTex;
        private Texture2D _fireTonguesTex;
        private Texture2D _sparkStreakTex;
        private Texture2D _fallbackSparkTex;
        private Texture2D _muzzleFlashTex;
        private Texture2D _smokeWispTex;
        private Texture2D _lightningNoiseTex;
        private Texture2D _scorchDecalTex;
        private Texture2D _waterPuddleTex;
        private List<Texture2D> _diskTextures = new List<Texture2D>();

        private Texture2D _softGlowTex;
        private Texture2D _ringTex;
        private Texture2D _whipSlashTex;

        private Material _blackbodyExplosionMat;
        private Material _darkSmokePlumeMat;
        private Material _realisticFireMat;
        private Material _smokeWispMat;
        private Material _sparkMat;
        private Material _tintedGlowMat;
        private Material _muzzleFlashMat;
        private Material _muzzleAxialMat;
        private Material _ignitionCoreMat;
        private Material _tracerCoreMat;
        private Material _tracerMat;
        private Material _beltCoreMat;
        private Material _beltTrailMat;
        private Material _shockwaveMat;
        private Material _shockwaveRingQuadMat;
        private Material _debrisMat;
        private Material _scorchDecalMat;
        private Material _brassShellMat;
        private Material _puddleMat;
        private Material _glassShardMat;

        private Mesh _debrisMesh;
        private Mesh _quadMesh;
        private Mesh _glassSliverMesh;
        private AnimationCurve _fragmentShrink;
        private bool _hasExplosionAtlas;
        private bool _hasFireAtlas;
        private bool _hasMuzzleAtlas;
        private bool _hasSmokeWispAtlas;
        private bool _explosionUsesBlackbodyShader;
        private bool _fireUsesRealisticShader;
        private bool _initialized;
        private ParticleSystem _steamWisps;
        private ParticleSystem _hitSparks;
        private ParticleSystem _catchGlints;
        private ParticleSystem _spray;
        private Texture2D _dropTexture;
        private Material _dropMaterial;
        private const int MaxSparkContactsPerFrame = 8;
        private readonly List<Vector3> _weakpointContacts = new List<Vector3>(MaxSparkContactsPerFrame);
        private readonly List<Vector3> _armorContacts = new List<Vector3>(MaxSparkContactsPerFrame);
        private int _sparkContactFrame = -1;
        private float _nextSteamPulse;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }
            Instance = this;
            InitializeMaterials();
        }

        private void Update()
        {
            if (Time.time < _nextSteamPulse) return;
            _nextSteamPulse = Time.time + 0.25f;
            var synergy = SynergyReactions.Instance;
            if (synergy == null) return;

            var zones = synergy.ActiveZones;
            for (int i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                if (zone.Kind != SynergyZoneKind.SteamCloudConcealment || zone.RemainingSeconds <= 0f) continue;
                if (_steamWisps == null) _steamWisps = CreateSteamWisps();

                // Trace the cover footprint without placing a dense billboard across the player's view.
                float phase = (zone.MaxDuration - zone.RemainingSeconds) * 4.8f + zone.ZoneId;
                Vector3 edge = new Vector3(Mathf.Cos(phase), 0f, Mathf.Sin(phase)) * (zone.Radius * 0.82f);
                var puff = new ParticleSystem.EmitParams
                {
                    position = zone.Position + edge + Vector3.up * 0.3f,
                    velocity = Vector3.up * 0.85f,
                    startLifetime = Mathf.Min(1.6f, zone.RemainingSeconds)
                };
                _steamWisps.Emit(puff, 1);
                puff.position = zone.Position - edge * 0.72f + Vector3.up * 0.15f;
                _steamWisps.Emit(puff, 1);
            }
        }

        private ParticleSystem CreateSteamWisps()
        {
            var ps = CreateParticleChild(transform, "SteamCloudWisps", _smokeWispMat);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 48; // Shared across all active concealment zones.
            main.startSize = new ParticleSystem.MinMaxCurve(1.05f, 1.75f);
            main.startColor = new Color(0.9f, 0.97f, 1f, 0.68f);
            var emission = ps.emission;
            emission.enabled = false;
            if (_hasSmokeWispAtlas) ConfigureGrid4x4Flipbook(ps, 1f, false);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.45f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.28f;
            ps.Play(false);
            return ps;
        }

        private void OnDestroy()
        {
            if (_steamWisps != null) SafeDestroy(_steamWisps.gameObject);
            if (_hitSparks != null) SafeDestroy(_hitSparks.gameObject);
            if (_catchGlints != null) SafeDestroy(_catchGlints.gameObject);
            SafeDestroy(_blackbodyExplosionMat);
            SafeDestroy(_darkSmokePlumeMat);
            SafeDestroy(_realisticFireMat);
            SafeDestroy(_smokeWispMat);
            if (_spray) SafeDestroy(_spray.gameObject);
            SafeDestroy(_dropMaterial);
            SafeDestroy(_dropTexture);
            SafeDestroy(_sparkMat);
            SafeDestroy(_tintedGlowMat);
            SafeDestroy(_muzzleFlashMat);
            SafeDestroy(_muzzleAxialMat);
            SafeDestroy(_ignitionCoreMat);
            SafeDestroy(_tracerCoreMat);
            SafeDestroy(_tracerMat);
            SafeDestroy(_beltCoreMat);
            SafeDestroy(_beltTrailMat);
            SafeDestroy(_shockwaveMat);
            SafeDestroy(_shockwaveRingQuadMat);
            SafeDestroy(_debrisMat);
            SafeDestroy(_scorchDecalMat);
            SafeDestroy(_brassShellMat);
            SafeDestroy(_puddleMat);
            SafeDestroy(_glassShardMat);
            SafeDestroy(_glassSliverMesh);
            SafeDestroy(_softGlowTex);
            SafeDestroy(_ringTex);
            SafeDestroy(_whipSlashTex);
            SafeDestroy(_fallbackSparkTex);
            foreach (var texture in _diskTextures) SafeDestroy(texture);
            if (Instance == this) Instance = null;
        }

        internal static Texture2D LoadVfxTexture(string fileName, out bool owned)
        {
            // Registry and Resources textures are borrowed. Only the loader's disk fallback
            // creates a private Texture2D that must die with the effect's materials.
            owned = false;
            var registry = GameAssetRegistry.Instance;
            var texture = registry != null ? registry.GetTexture("VFX", fileName) : null;
            if (texture != null) return texture;
            string key = System.IO.Path.GetFileNameWithoutExtension(fileName);
            texture = Resources.Load<Texture2D>("Art/VFX/" + key) ?? Resources.Load<Texture2D>("Textures/VFX/" + key);
            if (texture != null) return texture;
            texture = RuntimeModelLoader.LoadTextureFromDiskOrResources("VFX", fileName);
            owned = texture != null;
            return texture;
        }

        private Texture2D LoadVfxTexture(string fileName)
        {
            var texture = LoadVfxTexture(fileName, out bool owned);
            if (owned) _diskTextures.Add(texture);
            return texture;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                InitializeMaterials();
            }
        }

        private void InitializeMaterials()
        {
            if (_initialized) return;
            _initialized = true;

            _softGlowTex = CreateRadialSoftTexture(64);
            _ringTex = CreateThinShockwaveRingTexture(128);
            _whipSlashTex = CreateWhipSlashTexture(128, 64);

            // Load studio-grade VFX textures from Assets/Art/VFX/ via GameAssetRegistry / disk
            _explosionSmokeTex = LoadVfxTexture("vfx_explosion_smoke_4x4.png");
            _fireTonguesTex = LoadVfxTexture("vfx_fire_tongues_4x4.png");
            _sparkStreakTex = LoadVfxTexture("vfx_spark_streak.png");
            if (_sparkStreakTex == null)
            {
                _fallbackSparkTex = CreateNeedleSparkFallback(128, 32);
                _sparkStreakTex = _fallbackSparkTex;
            }
            _muzzleFlashTex = LoadVfxTexture("vfx_muzzle_flash_2x2.png");
            _smokeWispTex = LoadVfxTexture("vfx_smoke_wisp_4x4.png");
            _lightningNoiseTex = LoadVfxTexture("vfx_lightning_noise.png");
            _scorchDecalTex = LoadVfxTexture("vfx_scorch_decal.png");
            _waterPuddleTex = LoadVfxTexture("vfx_water_puddle.png");

            if (_lightningNoiseTex != null)
            {
                _lightningNoiseTex.wrapMode = TextureWrapMode.Repeat;
                _lightningNoiseTex.filterMode = FilterMode.Bilinear;
            }

            _hasExplosionAtlas = _explosionSmokeTex != null;
            _hasFireAtlas = _fireTonguesTex != null;
            _hasMuzzleAtlas = _muzzleFlashTex != null;
            _hasSmokeWispAtlas = _smokeWispTex != null;

            // Cache reusable meshes once (zero runtime primitive churn)
            _debrisMesh = GetBuiltinPrimitiveMesh(PrimitiveType.Cube);
            _quadMesh = GetBuiltinPrimitiveMesh(PrimitiveType.Quad);
            _glassSliverMesh = GlassFragment.CreateChip();
            _fragmentShrink = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

            // 1. Smoke-Dominant Blackbody Explosion Shader (VFX_BlackbodyExplosion.shader — uses Round 2 shader defaults!)
            Shader blackbodyShader = Shader.Find("HowToVibeCoder/VFX/BlackbodyExplosion");
            if (blackbodyShader != null && _hasExplosionAtlas)
            {
                _explosionUsesBlackbodyShader = true;
                _blackbodyExplosionMat = new Material(blackbodyShader) { name = "VFX_BlackbodyExplosion_Inst" };
                _blackbodyExplosionMat.SetTexture("_BaseMap", _explosionSmokeTex);
                _blackbodyExplosionMat.EnableKeyword("_FLIPBOOKBLENDING_ON");
                if (_blackbodyExplosionMat.HasProperty("_FlipbookBlending")) _blackbodyExplosionMat.SetFloat("_FlipbookBlending", 1f);
                _blackbodyExplosionMat.renderQueue = 3025;

                // Dedicated soft cumulus smoke plume variant (inherits Round 2 feathered smoke lighting, lowers fire heat)
                _darkSmokePlumeMat = new Material(blackbodyShader) { name = "VFX_DarkSmokePlume_Inst" };
                _darkSmokePlumeMat.SetTexture("_BaseMap", _explosionSmokeTex);
                _darkSmokePlumeMat.EnableKeyword("_FLIPBOOKBLENDING_ON");
                if (_darkSmokePlumeMat.HasProperty("_FlipbookBlending")) _darkSmokePlumeMat.SetFloat("_FlipbookBlending", 1f);
                if (_darkSmokePlumeMat.HasProperty("_HeatIntensity")) _darkSmokePlumeMat.SetFloat("_HeatIntensity", 0.22f);
                if (_darkSmokePlumeMat.HasProperty("_FireThreshold")) _darkSmokePlumeMat.SetFloat("_FireThreshold", 0.55f);
                if (_darkSmokePlumeMat.HasProperty("_EmissionStrength")) _darkSmokePlumeMat.SetFloat("_EmissionStrength", 0.50f);
                if (_darkSmokePlumeMat.HasProperty("_InternalGlow")) _darkSmokePlumeMat.SetFloat("_InternalGlow", 1.15f);
                if (_darkSmokePlumeMat.HasProperty("_SmokeOpacity")) _darkSmokePlumeMat.SetFloat("_SmokeOpacity", 0.72f);
                _darkSmokePlumeMat.renderQueue = 3015;
            }
            else
            {
                _explosionUsesBlackbodyShader = false;
                _blackbodyExplosionMat = CreateAlphaParticleMat(new Color(0.24f, 0.22f, 0.23f, 0.90f), _explosionSmokeTex ?? _softGlowTex, 3025);
                _darkSmokePlumeMat = CreateAlphaParticleMat(new Color(0.20f, 0.20f, 0.22f, 0.78f), _explosionSmokeTex ?? _softGlowTex, 3015);
            }

            // 2. Realistic Licking Flame Tongues Shader (VFX_RealisticFire.shader)
            Shader fireShader = Shader.Find("HowToVibeCoder/VFX/RealisticFire");
            if (fireShader != null && _hasFireAtlas)
            {
                _fireUsesRealisticShader = true;
                _realisticFireMat = new Material(fireShader) { name = "VFX_RealisticFire_Inst" };
                _realisticFireMat.SetTexture("_BaseMap", _fireTonguesTex);
                if (_lightningNoiseTex != null && _realisticFireMat.HasProperty("_NoiseMap"))
                {
                    _realisticFireMat.SetTexture("_NoiseMap", _lightningNoiseTex);
                }
                _realisticFireMat.EnableKeyword("_FLIPBOOKBLENDING_ON");
                if (_realisticFireMat.HasProperty("_FlipbookBlending")) _realisticFireMat.SetFloat("_FlipbookBlending", 1f);
                if (_realisticFireMat.HasProperty("_FlipbookGrid")) _realisticFireMat.SetVector("_FlipbookGrid", new Vector4(4f, 4f, 0f, 0f));
                if (_realisticFireMat.HasProperty("_CoreColor")) _realisticFireMat.SetColor("_CoreColor", new Color(1.0f, 0.86f, 0.62f, 1f));
                if (_realisticFireMat.HasProperty("_MidColor")) _realisticFireMat.SetColor("_MidColor", new Color(1.0f, 0.34f, 0.05f, 1f));
                if (_realisticFireMat.HasProperty("_TipColor")) _realisticFireMat.SetColor("_TipColor", new Color(0.65f, 0.07f, 0.02f, 1f));
                if (_realisticFireMat.HasProperty("_EmissionStrength")) _realisticFireMat.SetFloat("_EmissionStrength", 2.35f);
                if (_realisticFireMat.HasProperty("_CoreHeight")) _realisticFireMat.SetFloat("_CoreHeight", 0.62f);
                if (_realisticFireMat.HasProperty("_DistortStrength")) _realisticFireMat.SetFloat("_DistortStrength", 0.052f);
                if (_realisticFireMat.HasProperty("_AlphaContrast")) _realisticFireMat.SetFloat("_AlphaContrast", 0.54f);
                if (_realisticFireMat.HasProperty("_SoftParticleFade")) _realisticFireMat.SetFloat("_SoftParticleFade", 0.42f);
                _realisticFireMat.renderQueue = 3040;
            }
            else
            {
                _fireUsesRealisticShader = false;
                _realisticFireMat = CreateAdditiveParticleMat(new Color(2.4f, 0.88f, 0.22f, 0.92f), _fireTonguesTex ?? _softGlowTex, 3040);
            }

            // 3. Delicate Curling Gunsmoke / Rosin / Floor Smoke Wisps (vfx_smoke_wisp_4x4.png)
            _smokeWispMat = CreateAlphaParticleMat(new Color(0.76f, 0.78f, 0.82f, 0.62f), _smokeWispTex ?? _softGlowTex, 3020);

            // 4. Razor-Thin Incandescent Sparks (vfx_spark_streak.png — HDR fiery orange #FF8C2A under ACES, ZERO acid yellow!)
            _sparkMat = CreateAdditiveParticleMat(new Color(5.0f, 2.10f, 0.44f, 1.0f), _sparkStreakTex, 3075);
            _tintedGlowMat = CreateAdditiveParticleMat(new Color(2f, 2f, 2f, 1f), _softGlowTex, 3075);

            // 5. Realistic Asymmetrical Propellant Muzzle Flash (vfx_muzzle_flash_2x2.png)
            _muzzleFlashMat = CreateAdditiveParticleMat(new Color(3.2f, 1.65f, 0.56f, 0.98f), _muzzleFlashTex ?? _softGlowTex, 3080);
            _muzzleAxialMat = CreateAdditiveParticleMat(new Color(3.1f, 1.55f, 0.52f, 0.96f), _muzzleFlashTex ?? _softGlowTex, 3078);
            if (_hasMuzzleAtlas)
            {
                // Top-left tile (Tile 0) of vfx_muzzle_flash_2x2.png is the horizontal axial propellant jet
                SetTexScaleOffset(_muzzleAxialMat, new Vector2(0.5f, 0.5f), new Vector2(0.0f, 0.5f));
            }

            // 6. Tight Brief Ignition Heart Flash (warm peach-amber, NEVER blinding yellow blowout)
            _ignitionCoreMat = CreateAdditiveParticleMat(new Color(3.2f, 1.45f, 0.48f, 0.92f), _softGlowTex, 3060);

            // 7. Crisp Sleek Brass-Gold Bullet Tracer Materials
            _tracerCoreMat = CreateAdditiveParticleMat(new Color(5.8f, 3.65f, 1.45f, 1.0f), _sparkStreakTex, 3090);
            _tracerMat = CreateAdditiveParticleMat(new Color(3.4f, 1.45f, 0.30f, 0.94f), _sparkStreakTex, 3082);

            // 8. Belt Whip Leather-Gold Crescent Slash Materials
            _beltCoreMat = CreateAdditiveParticleMat(new Color(3.4f, 1.85f, 0.55f, 1.0f), _whipSlashTex, 3085);
            _beltTrailMat = CreateAdditiveParticleMat(new Color(2.0f, 0.78f, 0.18f, 0.85f), _whipSlashTex, 3072);

            // 9. Subtle Crisp Thin Heat-Shockwave Ring Materials
            _shockwaveMat = CreateAdditiveParticleMat(new Color(2.2f, 0.86f, 0.24f, 0.72f), _softGlowTex, 3055);
            _shockwaveRingQuadMat = CreateAdditiveParticleMat(new Color(2.25f, 0.88f, 0.26f, 0.72f), _ringTex, 3055);

            // 10. Tumbling Dark Concrete/Metal Debris Chunks
            _debrisMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color(0.14f, 0.13f, 0.135f), 0.25f, 0.28f);

            // 11. Impact Carbon Soot Scorch Decal (vfx_scorch_decal.png — pure dark carbon)
            _scorchDecalMat = CreateAlphaParticleMat(new Color(0.06f, 0.055f, 0.06f, 0.86f), _scorchDecalTex ?? _softGlowTex, 2990);

            // 12. Shared Metallic Brass Shell & Organic URP Transparent Water Puddle Material
            _brassShellMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color(0.94f, 0.74f, 0.26f), 0.94f, 0.82f);
            _puddleMat = new Material(RuntimeModelLoader.UrpLitShader) { name = "VFX_WaterPuddle_Mat" };
            _puddleMat.SetOverrideTag("RenderType", "Transparent");
            _puddleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (_puddleMat.HasProperty("_Surface")) _puddleMat.SetFloat("_Surface", 1f);
            if (_puddleMat.HasProperty("_Blend")) _puddleMat.SetFloat("_Blend", 0f);
            if (_puddleMat.HasProperty("_SrcBlend")) _puddleMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_puddleMat.HasProperty("_DstBlend")) _puddleMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (_puddleMat.HasProperty("_SrcBlendAlpha")) _puddleMat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (_puddleMat.HasProperty("_DstBlendAlpha")) _puddleMat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (_puddleMat.HasProperty("_ZWrite")) _puddleMat.SetFloat("_ZWrite", 0f);
            if (_puddleMat.HasProperty("_AlphaClip")) _puddleMat.SetFloat("_AlphaClip", 0f);
            _puddleMat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _puddleMat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (_puddleMat.HasProperty("_SpecularHighlights")) _puddleMat.SetFloat("_SpecularHighlights", 1f);
            if (_puddleMat.HasProperty("_EnvironmentReflections")) _puddleMat.SetFloat("_EnvironmentReflections", 1f);
            if (_puddleMat.HasProperty("_GlossyReflections")) _puddleMat.SetFloat("_GlossyReflections", 1f);
            if (_puddleMat.HasProperty("_Metallic")) _puddleMat.SetFloat("_Metallic", 0.25f);
            if (_puddleMat.HasProperty("_Smoothness")) _puddleMat.SetFloat("_Smoothness", 0.98f);
            Color puddleColor = new Color(0.92f, 0.97f, 1.0f, 0.85f);
            if (_puddleMat.HasProperty("_BaseColor")) _puddleMat.SetColor("_BaseColor", puddleColor);
            if (_puddleMat.HasProperty("_Color")) _puddleMat.SetColor("_Color", puddleColor);
            SetMainTex(_puddleMat, _waterPuddleTex ?? _softGlowTex);
            _puddleMat.renderQueue = 3000;

            // 13. Shared Translucent Crystalline Glass Shard Material
            _glassShardMat = CreateAlphaParticleMat(new Color(0.92f, 0.98f, 1f, 0.82f), Texture2D.whiteTexture, 3060);
            _glassShardMat.SetFloat("_Cull", (float)CullMode.Back);
        }

        private static Mesh GetBuiltinPrimitiveMesh(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mf = temp.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (Application.isPlaying) Destroy(temp);
            else DestroyImmediate(temp);
            return mesh;
        }

        private static Material CreateAdditiveParticleMat(Color hdrColor, Texture2D tex, int renderQueue)
        {
            var mat = RuntimeModelLoader.CreateAdditiveHdrMaterial(hdrColor);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            SetMainTex(mat, tex);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static Material CreateAlphaParticleMat(Color baseColor, Texture2D tex, int renderQueue)
        {
            var mat = new Material(RuntimeModelLoader.UrpParticleShader);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            SetMainTex(mat, tex);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static void SetMainTex(Material mat, Texture2D tex)
        {
            if (mat == null || tex == null) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }

        private static void SetTexScaleOffset(Material mat, Vector2 scale, Vector2 offset)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTextureScale("_BaseMap", scale);
                mat.SetTextureOffset("_BaseMap", offset);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTextureScale("_MainTex", scale);
                mat.SetTextureOffset("_MainTex", offset);
            }
        }

        private static Texture2D CreateRadialSoftTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float r = Mathf.Clamp01(1f - dist);
                    float a = Mathf.Pow(r, 2.35f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateThinShockwaveRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = Mathf.Exp(-Mathf.Pow((dist - 0.88f) / 0.045f, 2f));
                    float wake = dist < 0.88f ? Mathf.Pow(Mathf.Clamp01((dist - 0.66f) / 0.22f), 3.2f) * 0.28f : 0f;
                    float outerFade = Mathf.Clamp01((1f - dist) * 14f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((band + wake) * outerFade)));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateNeedleSparkFallback(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float halfH = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs(y - halfH) / Mathf.Max(1f, halfH);
                float cross = Mathf.Exp(-Mathf.Pow(ny / 0.24f, 2.2f));
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float along = nx < 0.14f
                        ? Mathf.Pow(Mathf.Clamp01(nx / 0.14f), 0.7f)
                        : Mathf.Pow(Mathf.Clamp01((1f - nx) / 0.86f), 1.65f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(cross * along)));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateWhipSlashTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float halfH = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs(y - halfH) / Mathf.Max(1f, halfH);
                float razorSpine = Mathf.Pow(Mathf.Clamp01(1f - ny), 2.8f);
                float glowWake = Mathf.Pow(Mathf.Clamp01(1f - ny), 1.35f) * 0.36f;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float arcEnvelope = Mathf.Pow(Mathf.Sin(nx * Mathf.PI), 0.7f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((razorSpine + glowWake) * arcEnvelope)));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Grounded realistic Atrium Fire Pillar:
        /// crisp licking flame tongues (VFX_RealisticFire.shader + vfx_fire_tongues_4x4.png),
        /// rising dark volumetric smoke plume, subtle floor-hugging wisps, drifting needle embers,
        /// and natural organic flickering firelight.
        /// </summary>
        public GameObject SpawnFirePillar(Vector3 worldPos, float scale = 1f, float duration = 0f)
        {
            if (!float.IsFinite(duration)) return null;
            EnsureInitialized();
            float s = Mathf.Clamp(scale, 0.35f, 1.55f);

            var root = new GameObject("FirePillar_VFX");
            root.transform.position = worldPos;

            // 1. Crisp Licking Flame Tongues (VFX_RealisticFire.shader + 4x4 vfx_fire_tongues_4x4.png)
            var flamePs = CreateParticleChild(root.transform, "Flames", _realisticFireMat);
            var flameRend = flamePs.GetComponent<ParticleSystemRenderer>();
            if (_fireUsesRealisticShader)
            {
                flameRend.SetActiveVertexStreams(FlipbookBlendStreams);
            }

            var main = flamePs.main;
            main.duration = 2f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.92f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.45f * s, 2.55f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.88f * s, 1.42f * s);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.90f, 1f),
                new Color(1f, 0.88f, 0.78f, 0.96f));

            var em = flamePs.emission;
            em.rateOverTime = 22f;

            var shape = flamePs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.36f * s;
            shape.angle = 9f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            if (_hasFireAtlas)
            {
                ConfigureGrid4x4Flipbook(flamePs, cycles: 1f, randomStartOffset: true);
            }

            var fNoise = flamePs.noise;
            fNoise.enabled = true;
            fNoise.strength = 0.28f * s;
            fNoise.frequency = 1.55f;
            fNoise.scrollSpeed = 1.25f;
            fNoise.octaveCount = 2;
            fNoise.damping = true;
            fNoise.quality = ParticleSystemNoiseQuality.Medium;

            var sizeOver = flamePs.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.62f),
                new Keyframe(0.24f, 1.12f),
                new Keyframe(0.72f, 0.82f),
                new Keyframe(1f, 0.24f)));

            var colOver = flamePs.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.97f, 0.92f), 0f),
                    new GradientColorKey(new Color(1f, 0.88f, 0.76f), 0.55f),
                    new GradientColorKey(new Color(0.85f, 0.45f, 0.26f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.16f),
                    new GradientAlphaKey(0.84f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOver.color = new ParticleSystem.MinMaxGradient(grad);

            // 2. Dark Rising Volumetric Smoke Plume (VFX_BlackbodyExplosion cool-smoke shader)
            var smokePs = CreateParticleChild(root.transform, "DarkSmokePlume", _darkSmokePlumeMat);
            smokePs.transform.localPosition = new Vector3(0f, 0.85f * s, 0f);
            var smRend = smokePs.GetComponent<ParticleSystemRenderer>();
            if (_explosionUsesBlackbodyShader)
            {
                smRend.SetActiveVertexStreams(FlipbookBlendStreams);
            }

            var smMain = smokePs.main;
            smMain.loop = true;
            smMain.prewarm = true;
            smMain.startLifetime = new ParticleSystem.MinMaxCurve(1.65f, 2.55f);
            smMain.startSpeed = new ParticleSystem.MinMaxCurve(1.1f * s, 2.0f * s);
            smMain.startSize = new ParticleSystem.MinMaxCurve(0.95f * s, 1.62f * s);
            smMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            smMain.startColor = new Color(0.32f, 0.24f, 0.20f, 0.78f);

            var smEm = smokePs.emission;
            smEm.rateOverTime = 8f;
            var smShape = smokePs.shape;
            smShape.enabled = true;
            smShape.shapeType = ParticleSystemShapeType.Cone;
            smShape.radius = 0.42f * s;
            smShape.angle = 16f;
            smShape.rotation = new Vector3(-90f, 0f, 0f);
            if (_hasExplosionAtlas)
            {
                ConfigureGrid4x4FlipbookRange(smokePs, 0.35f, 0.98f);
            }

            var smRot = smokePs.rotationOverLifetime;
            smRot.enabled = true;
            smRot.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            var smNoise = smokePs.noise;
            smNoise.enabled = true;
            smNoise.strength = 0.42f * s;
            smNoise.frequency = 0.75f;
            smNoise.scrollSpeed = 0.48f;
            smNoise.quality = ParticleSystemNoiseQuality.Low;

            var smSize = smokePs.sizeOverLifetime;
            smSize.enabled = true;
            smSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f), new Keyframe(0.45f, 1.22f), new Keyframe(1f, 1.75f)));

            var smCol = smokePs.colorOverLifetime;
            smCol.enabled = true;
            var smGrad = new Gradient();
            smGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.42f, 0.26f, 0.16f), 0f),
                    new GradientColorKey(new Color(0.16f, 0.15f, 0.16f), 0.38f),
                    new GradientColorKey(new Color(0.10f, 0.10f, 0.11f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.76f, 0.22f),
                    new GradientAlphaKey(0.50f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            smCol.color = new ParticleSystem.MinMaxGradient(smGrad);

            // 3. Subtle Floor-Hugging Translucent Grey Smoke Wisps (matches reference floor fires)
            if (_hasSmokeWispAtlas)
            {
                var wispPs = CreateParticleChild(root.transform, "FloorSmokeWisps", _smokeWispMat);
                wispPs.transform.localPosition = new Vector3(0f, 0.18f * s, 0f);
                var wm = wispPs.main;
                wm.loop = true;
                wm.prewarm = true;
                wm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.85f);
                wm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f * s, 1.05f * s);
                wm.startSize = new ParticleSystem.MinMaxCurve(0.55f * s, 0.95f * s);
                wm.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                wm.gravityModifier = -0.12f;
                wm.startColor = new Color(0.76f, 0.78f, 0.82f, 0.34f);

                var we = wispPs.emission;
                we.rateOverTime = 5f;
                var ws = wispPs.shape;
                ws.enabled = true;
                ws.shapeType = ParticleSystemShapeType.Circle;
                ws.radius = 0.55f * s;
                ws.rotation = new Vector3(-90f, 0f, 0f);
                ConfigureGrid4x4Flipbook(wispPs, cycles: 1f, randomStartOffset: true);

                var wCol = wispPs.colorOverLifetime;
                wCol.enabled = true;
                var wg = new Gradient();
                wg.SetKeys(
                    new[] { new GradientColorKey(new Color(0.84f, 0.82f, 0.80f), 0f), new GradientColorKey(new Color(0.56f, 0.58f, 0.62f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.36f, 0.25f), new GradientAlphaKey(0f, 1f) });
                wCol.color = new ParticleSystem.MinMaxGradient(wg);
            }

            // 4. Crisp Small Drifting Orange Embers (vfx_spark_streak.png — thin 0.012-0.024m streaks!)
            var emberPs = CreateParticleChild(root.transform, "Embers", _sparkMat);
            var emberRend = emberPs.GetComponent<ParticleSystemRenderer>();
            emberRend.renderMode = ParticleSystemRenderMode.Stretch;
            emberRend.velocityScale = 0.032f;
            emberRend.lengthScale = 1.95f;
            emberRend.maxParticleSize = 0.30f;

            var emMain = emberPs.main;
            emMain.loop = true;
            emMain.prewarm = true;
            emMain.startLifetime = new ParticleSystem.MinMaxCurve(1.25f, 2.35f);
            emMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * s, 4.2f * s);
            emMain.startSize = new ParticleSystem.MinMaxCurve(0.012f * s, 0.024f * s);
            emMain.gravityModifier = -0.25f;
            emMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.78f, 0.42f, 1f),
                new Color(1f, 0.42f, 0.08f, 1f));

            var emEm = emberPs.emission;
            emEm.rateOverTime = 24f;
            var emShape = emberPs.shape;
            emShape.enabled = true;
            emShape.shapeType = ParticleSystemShapeType.Cone;
            emShape.radius = 0.48f * s;
            emShape.angle = 24f;
            emShape.rotation = new Vector3(-90f, 0f, 0f);

            var emNoise = emberPs.noise;
            emNoise.enabled = true;
            emNoise.strength = 1.05f * s;
            emNoise.frequency = 0.95f;
            emNoise.scrollSpeed = 0.85f;
            emNoise.octaveCount = 2;
            emNoise.damping = true;
            emNoise.quality = ParticleSystemNoiseQuality.Medium;

            var emCol = emberPs.colorOverLifetime;
            emCol.enabled = true;
            var emGrad = new Gradient();
            emGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.84f, 0.50f), 0f),
                    new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.52f),
                    new GradientColorKey(new Color(0.75f, 0.10f, 0.01f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.14f),
                    new GradientAlphaKey(0.85f, 0.76f),
                    new GradientAlphaKey(0f, 1f)
                });
            emCol.color = new ParticleSystem.MinMaxGradient(emGrad);

            // 5. Natural Organic Warm Flickering Firelight (grounded intensity — no yellow washout)
            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.15f * s, 0f);
            var pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.42f, 0.10f);
            pl.range = 10.5f * s;
            pl.intensity = 7.2f * s;
            pl.shadows = LightShadows.None;

            var flicker = lightGo.AddComponent<FireLightFlicker>();
            flicker.BaseIntensity = 7.2f * s;

            foreach (var system in root.GetComponentsInChildren<ParticleSystem>()) system.Play(false);

            if (duration > 0f)
            {
                SafeDestroy(root, duration);
            }
            return root;
        }

        /// <summary>
        /// Convenience alias matching atrium fire naming.
        /// </summary>
        public GameObject SpawnAtriumFirePillar(Vector3 worldPos, float scale = 1f, float duration = 0f)
        {
            return SpawnFirePillar(worldPos, scale, duration);
        }

        /// <summary>
        /// Tight realistic directional propellant muzzle flash (vfx_muzzle_flash_2x2.png front + 3D axial fins),
        /// crisp 0.045s/0.068s pulse, razor-thin powder sparks, curling barrel gunsmoke wisp, and warm muzzle light.
        /// </summary>
        public void SpawnMuzzleFlash(Vector3 worldPos, Vector3 forward, float scale = 1f, bool heavy = false)
        {
            EnsureInitialized();
            float s = Mathf.Clamp(scale, 0.4f, 1.45f);
            Vector3 fwd = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;

            var root = new GameObject("MuzzleFlash_VFX");
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.LookRotation(fwd);

            float flashDur = heavy ? 0.068f : 0.045f;

            // 1. Tight Directional Asymmetrical Front Propellant Flash (bottom row Tiles 2 or 3 of vfx_muzzle_flash_2x2.png)
            // Anchored dead-center at muzzle (shape disabled by CreateParticleChild!)
            var frontPs = CreateParticleChild(root.transform, "MuzzleFrontBlast", _muzzleFlashMat);
            var fm = frontPs.main;
            fm.duration = flashDur;
            fm.loop = false;
            fm.startLifetime = flashDur;
            fm.startSpeed = 0f;
            fm.startSize = (heavy ? 0.21f : 0.14f) * s;
            fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            fm.startColor = heavy ? new Color(1f, 0.84f, 0.56f, 0.96f) : new Color(1f, 0.90f, 0.66f, 0.94f);
            var fe = frontPs.emission;
            fe.rateOverTime = 0f;
            fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            if (_hasMuzzleAtlas)
            {
                // Pick randomly between front-view variants Tile 2 and Tile 3
                ConfigureGrid2x2Tile(frontPs, UnityEngine.Random.value < 0.5f ? 2 : 3);
            }
            var fSize = frontPs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.78f), new Keyframe(0.28f, 1.08f), new Keyframe(1f, 0.15f)));

            // 2. Crossed 3D Axial Gas-Jet Quads (Tile 0 of vfx_muzzle_flash_2x2.png — anchored cleanly at barrel tip)
            var finEffect = root.AddComponent<MuzzleFlashFinsEffect>();
            finEffect.Initialize(_muzzleAxialMat, _muzzleAxialMat, heavy ? 0.28f * s : 0.19f * s, heavy ? 0.11f * s : 0.072f * s, flashDur);

            // 3. Tight Hot Gas Core Pinpoint (anchored dead-center at muzzle!)
            var corePs = CreateParticleChild(root.transform, "MuzzleCoreGlow", _ignitionCoreMat);
            var cm = corePs.main;
            cm.duration = flashDur;
            cm.loop = false;
            cm.startLifetime = flashDur * 0.88f;
            cm.startSpeed = 0f;
            cm.startSize = (heavy ? 0.15f : 0.095f) * s;
            cm.startColor = new Color(1f, 0.88f, 0.64f, 0.88f);
            var ce = corePs.emission;
            ce.rateOverTime = 0f;
            ce.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            // 4. Razor-Thin High-Velocity Powder Sparks (vfx_spark_streak.png)
            var spPs = CreateParticleChild(root.transform, "MuzzleSparks", _sparkMat);
            var spRend = spPs.GetComponent<ParticleSystemRenderer>();
            spRend.renderMode = ParticleSystemRenderMode.Stretch;
            spRend.lengthScale = 2.20f;
            spRend.velocityScale = 0.036f;
            spRend.maxParticleSize = 0.35f;

            var spm = spPs.main;
            spm.duration = 0.18f;
            spm.loop = false;
            spm.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, heavy ? 0.19f : 0.12f);
            spm.startSpeed = new ParticleSystem.MinMaxCurve(heavy ? 9f : 7f, heavy ? 19f : 14f);
            spm.startSize = new ParticleSystem.MinMaxCurve(0.008f, heavy ? 0.015f : 0.012f);
            spm.gravityModifier = 0.95f;
            spm.startColor = new Color(1f, 0.72f, 0.34f, 1f);
            var spe = spPs.emission;
            spe.rateOverTime = 0f;
            spe.SetBursts(new[] { new ParticleSystem.Burst(0f, heavy ? (short)16 : (short)7) });
            var sps = spPs.shape;
            sps.enabled = true;
            sps.shapeType = ParticleSystemShapeType.Cone;
            sps.angle = heavy ? 22f : 12f;
            sps.radius = 0.018f;

            // 5. Delicate Curling Barrel Gunsmoke Wisp (4x4 vfx_smoke_wisp_4x4.png)
            var gsPs = CreateParticleChild(root.transform, "GunsmokeWisp", _smokeWispMat);
            var gsm = gsPs.main;
            gsm.duration = 0.75f;
            gsm.loop = false;
            gsm.startLifetime = new ParticleSystem.MinMaxCurve(heavy ? 0.48f : 0.34f, heavy ? 0.82f : 0.56f);
            gsm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, heavy ? 1.85f : 1.05f);
            gsm.startSize = new ParticleSystem.MinMaxCurve((heavy ? 0.20f : 0.12f) * s, (heavy ? 0.38f : 0.22f) * s);
            gsm.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            gsm.gravityModifier = -0.24f;
            gsm.startColor = new Color(0.82f, 0.84f, 0.88f, heavy ? 0.42f : 0.28f);
            var gse = gsPs.emission;
            gse.rateOverTime = 0f;
            gse.SetBursts(new[] { new ParticleSystem.Burst(0.01f, heavy ? (short)4 : (short)2) });
            var gss = gsPs.shape;
            gss.enabled = true;
            gss.shapeType = ParticleSystemShapeType.Cone;
            gss.angle = heavy ? 24f : 14f;
            gss.radius = 0.025f;
            if (_hasSmokeWispAtlas)
            {
                ConfigureGrid4x4Flipbook(gsPs, cycles: 1f, randomStartOffset: false);
            }
            var gsNoise = gsPs.noise;
            gsNoise.enabled = true;
            gsNoise.strength = 0.16f;
            gsNoise.frequency = 1.4f;
            gsNoise.scrollSpeed = 0.5f;
            gsNoise.quality = ParticleSystemNoiseQuality.Low;
            var gsSize = gsPs.sizeOverLifetime;
            gsSize.enabled = true;
            gsSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 2.0f)));
            var gsCol = gsPs.colorOverLifetime;
            gsCol.enabled = true;
            var gsGrad = new Gradient();
            gsGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.90f, 0.86f, 0.82f), 0f), new GradientColorKey(new Color(0.62f, 0.64f, 0.68f), 1f) },
                new[] { new GradientAlphaKey(heavy ? 0.42f : 0.28f, 0f), new GradientAlphaKey(0f, 1f) });
            gsCol.color = new ParticleSystem.MinMaxGradient(gsGrad);

            // 6. Subtle Warm Muzzle Bounce Light (illuminates weapon & hands briefly without blowout)
            var flashLight = root.AddComponent<TransientLightFlash>();
            flashLight.Initialize(
                new Color(1f, 0.64f, 0.24f),
                heavy ? 8.5f * s : 4.5f * s,
                heavy ? 6.8f : 4.4f,
                heavy ? 0.085f : 0.050f);

            ParticleBurstLifetime.Play(root);
        }

        /// <summary>
        /// Smoke-dominant physically grounded AAA explosion (1.1-1.8m radius):
        /// (1) Lush billowing volumetric smoke lit from inside by tight white-orange/crimson blackbody fire heart
        ///     (VFX_BlackbodyExplosion.shader + 4x4 vfx_explosion_smoke_4x4.png) cooling into dark smoke (1.6-2.4s),
        /// (2) Tight brief ignition fire core (0.08-0.34s),
        /// (3) Rising cool-slate &amp; charcoal aftermath smoke plume,
        /// (4) 36-48 razor-thin high-speed incandescent needle sparks (vfx_spark_streak.png, 0.012-0.026m) bouncing with gravity,
        /// (5) 14-20 tumbling concrete/metal debris chips,
        /// (6) Subtle crisp thin horizontal heat-shockwave ring,
        /// (7) Warm bounce light (intensity 7f, range 8m) + ground carbon scorch decal.
        /// </summary>
        public void SpawnExplosionBurst(Vector3 worldPos, float scale = 1f)
        {
            EnsureInitialized();
            // Grounded physical scale (~1.1-1.8m visual radius; never 8m screen-filling yellow suns!)
            float s = Mathf.Clamp(scale, 0.45f, 1.80f);

            var root = new GameObject("ExplosionBurst_VFX");
            root.transform.position = worldPos;

            // 1. Unified Lush Outer Billowing Cumulus Smoke Cloud (18-22 overlapping soft puffs fusing into ONE volume!)
            var smokePs = CreateParticleChild(root.transform, "VolumetricCumulusSmoke", _darkSmokePlumeMat);
            var smRend = smokePs.GetComponent<ParticleSystemRenderer>();
            if (_explosionUsesBlackbodyShader)
            {
                smRend.SetActiveVertexStreams(FlipbookBlendStreams);
            }
            var smm = smokePs.main;
            smm.duration = 2.4f;
            smm.loop = false;
            smm.startLifetime = new ParticleSystem.MinMaxCurve(1.65f, 2.35f);
            smm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f * s, 1.25f * s);
            smm.startSize = new ParticleSystem.MinMaxCurve(1.00f * s, 1.58f * s);
            smm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            smm.gravityModifier = -0.07f;
            smm.startColor = Color.white;
            var sme = smokePs.emission;
            sme.rateOverTime = 0f;
            int outerPuffs = Mathf.Clamp(Mathf.RoundToInt(14 * s), 12, 16);
            sme.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.00f, (short)outerPuffs),
                new ParticleSystem.Burst(0.10f, 6)
            });
            var sms = smokePs.shape;
            sms.enabled = true;
            sms.shapeType = ParticleSystemShapeType.Sphere;
            sms.radius = 0.24f * s;
            if (_hasExplosionAtlas)
            {
                ConfigureGrid4x4FlipbookRange(smokePs, 0.18f, 0.98f);
            }
            var smDrag = smokePs.limitVelocityOverLifetime;
            smDrag.enabled = true;
            smDrag.dampen = 0.28f;
            smDrag.limit = 0.85f * s;
            var smRot = smokePs.rotationOverLifetime;
            smRot.enabled = true;
            smRot.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
            var smNoise = smokePs.noise;
            smNoise.enabled = true;
            smNoise.strength = 0.26f * s;
            smNoise.frequency = 0.72f;
            smNoise.scrollSpeed = 0.38f;
            smNoise.quality = ParticleSystemNoiseQuality.Low;
            var smSize = smokePs.sizeOverLifetime;
            smSize.enabled = true;
            smSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.44f),
                new Keyframe(0.16f, 0.96f),
                new Keyframe(0.55f, 1.24f),
                new Keyframe(1f, 1.48f)));
            var smCol = smokePs.colorOverLifetime;
            smCol.enabled = true;
            var smGrad = new Gradient();
            smGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.85f, 0.56f, 0.34f), 0.00f),
                    new GradientColorKey(new Color(0.45f, 0.30f, 0.22f), 0.22f),
                    new GradientColorKey(new Color(0.18f, 0.18f, 0.20f), 0.48f),
                    new GradientColorKey(new Color(0.10f, 0.10f, 0.12f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.62f, 0.00f),
                    new GradientAlphaKey(0.76f, 0.14f),
                    new GradientAlphaKey(0.66f, 0.58f),
                    new GradientAlphaKey(0.32f, 0.84f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            smCol.color = new ParticleSystem.MinMaxGradient(smGrad);

            // 2. ONE Unified Central Incandescent Fire Heart (4-5 tight central puffs cooling 0.06-0.42s inside the smoke!)
            var heartPs = CreateParticleChild(root.transform, "UnifiedFireHeart", _blackbodyExplosionMat);
            var heartRend = heartPs.GetComponent<ParticleSystemRenderer>();
            if (_explosionUsesBlackbodyShader)
            {
                heartRend.SetActiveVertexStreams(FlipbookBlendStreams);
            }
            var hm = heartPs.main;
            hm.duration = 0.50f;
            hm.loop = false;
            hm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.46f);
            hm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f * s, 0.52f * s);
            hm.startSize = new ParticleSystem.MinMaxCurve(0.78f * s, 1.15f * s);
            hm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            hm.gravityModifier = -0.05f;
            hm.startColor = Color.white;
            var he = heartPs.emission;
            he.rateOverTime = 0f;
            he.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });
            var hs = heartPs.shape;
            hs.enabled = true;
            hs.shapeType = ParticleSystemShapeType.Sphere;
            hs.radius = 0.11f * s;
            if (_hasExplosionAtlas)
            {
                ConfigureGrid4x4FlipbookRange(heartPs, 0.0f, 0.50f);
            }
            var hDrag = heartPs.limitVelocityOverLifetime;
            hDrag.enabled = true;
            hDrag.dampen = 0.32f;
            hDrag.limit = 0.42f * s;
            var hSize = heartPs.sizeOverLifetime;
            hSize.enabled = true;
            hSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.52f), new Keyframe(0.32f, 1.10f), new Keyframe(1f, 0.92f)));
            var hCol = heartPs.colorOverLifetime;
            hCol.enabled = true;
            var hGrad = new Gradient();
            hGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.92f, 0.80f), 0.00f),
                    new GradientColorKey(new Color(0.96f, 0.54f, 0.24f), 0.32f),
                    new GradientColorKey(new Color(0.42f, 0.14f, 0.06f), 0.70f),
                    new GradientColorKey(new Color(0.14f, 0.10f, 0.10f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(0.90f, 0.36f),
                    new GradientAlphaKey(0.48f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            hCol.color = new ParticleSystem.MinMaxGradient(hGrad);

            // 3. Tight Brief Optical Ignition Flash (dead-center, shape disabled, snaps out by 0.13s!)
            var flashPs = CreateParticleChild(root.transform, "IgnitionFlash", _ignitionCoreMat);
            var flm = flashPs.main;
            flm.duration = 0.15f;
            flm.loop = false;
            flm.startLifetime = 0.13f;
            flm.startSpeed = 0f;
            flm.startSize = 0.92f * s;
            flm.startColor = new Color(1f, 0.82f, 0.56f, 0.86f);
            var fle = flashPs.emission;
            fle.rateOverTime = 0f;
            fle.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var flSize = flashPs.sizeOverLifetime;
            flSize.enabled = true;
            flSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.50f), new Keyframe(0.28f, 1.12f), new Keyframe(1f, 0.08f)));
            var flCol = flashPs.colorOverLifetime;
            flCol.enabled = true;
            var flGrad = new Gradient();
            flGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.88f, 0.68f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.10f), 1f) },
                new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0f, 1f) });
            flCol.color = new ParticleSystem.MinMaxGradient(flGrad);

            // 4. High-Speed Visible Razor-Thin Incandescent Needle Sparks (shooting crisply OUT of the smoke!)
            var sparks = CreateParticleChild(root.transform, "DetonationSparks", _sparkMat);
            var spRend = sparks.GetComponent<ParticleSystemRenderer>();
            spRend.renderMode = ParticleSystemRenderMode.Stretch;
            spRend.velocityScale = 0.044f;
            spRend.lengthScale = 2.45f;
            spRend.maxParticleSize = 0.35f;

            int sparkCount = Mathf.Clamp(Mathf.RoundToInt(48 * Mathf.Clamp(s, 0.90f, 1.25f)), 44, 58);
            var spm = sparks.main;
            spm.duration = 1.0f;
            spm.loop = false;
            spm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.95f);
            spm.startSpeed = new ParticleSystem.MinMaxCurve(7.2f * Mathf.Clamp(s, 0.8f, 1.25f), 16.5f * Mathf.Clamp(s, 0.8f, 1.35f));
            spm.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.026f);
            spm.gravityModifier = 1.75f;
            spm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.88f, 0.60f, 1f),
                new Color(1f, 0.50f, 0.12f, 1f));
            var spe = sparks.emission;
            spe.rateOverTime = 0f;
            spe.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)sparkCount) });
            var sps = sparks.shape;
            sps.enabled = true;
            sps.shapeType = ParticleSystemShapeType.Sphere;
            sps.radius = 0.22f * s;

            var spCol = sparks.colorOverLifetime;
            spCol.enabled = true;
            var spGrad = new Gradient();
            spGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.90f, 0.64f), 0f),
                    new GradientColorKey(new Color(1f, 0.48f, 0.10f), 0.42f),
                    new GradientColorKey(new Color(0.76f, 0.10f, 0.01f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.95f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            spCol.color = new ParticleSystem.MinMaxGradient(spGrad);
            ConfigureFloorBounceCollision(sparks);

            // 5. Small Tumbling Dark Concrete / Metal Debris Chunks
            if (_debrisMesh != null)
            {
                var debris = CreateParticleChild(root.transform, "DebrisChunks", _debrisMat);
                var dRend = debris.GetComponent<ParticleSystemRenderer>();
                dRend.renderMode = ParticleSystemRenderMode.Mesh;
                dRend.mesh = _debrisMesh;

                var dm = debris.main;
                dm.duration = 1.5f;
                dm.loop = false;
                dm.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
                dm.startSpeed = new ParticleSystem.MinMaxCurve(4.2f * s, 10.8f * s);
                dm.startSize3D = true;
                dm.startSizeX = new ParticleSystem.MinMaxCurve(0.025f, 0.068f);
                dm.startSizeY = new ParticleSystem.MinMaxCurve(0.016f, 0.045f);
                dm.startSizeZ = new ParticleSystem.MinMaxCurve(0.022f, 0.060f);
                dm.startRotation3D = true;
                dm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                dm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                dm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                dm.gravityModifier = 2.0f;
                dm.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.24f, 0.22f, 0.21f, 1f),
                    new Color(0.10f, 0.09f, 0.10f, 1f));
                var de = debris.emission;
                de.rateOverTime = 0f;
                de.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(16 * s), 12, 22)) });
                var ds = debris.shape;
                ds.enabled = true;
                ds.shapeType = ParticleSystemShapeType.Hemisphere;
                ds.radius = 0.24f * s;
                ds.rotation = new Vector3(-90f, 0f, 0f);
                var dRot = debris.rotationOverLifetime;
                dRot.enabled = true;
                dRot.separateAxes = true;
                dRot.x = new ParticleSystem.MinMaxCurve(-9f, 9f);
                dRot.y = new ParticleSystem.MinMaxCurve(-9f, 9f);
                dRot.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
                ConfigureFloorBounceCollision(debris, bounce: 0.34f, dampen: 0.42f);
            }

            // 7. Subtle Crisp Thin Horizontal Heat-Shockwave Ring
            var horizRing = CreateParticleChild(root.transform, "HeatShockRing", _shockwaveRingQuadMat);
            var hrRend = horizRing.GetComponent<ParticleSystemRenderer>();
            hrRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            var hrm = horizRing.main;
            hrm.duration = 0.28f;
            hrm.loop = false;
            hrm.startLifetime = 0.26f;
            hrm.startSpeed = 0f;
            hrm.startSize = 2.2f * s;
            hrm.startColor = new Color(1f, 0.56f, 0.20f, 0.42f);
            var hre = horizRing.emission;
            hre.rateOverTime = 0f;
            hre.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var hrSize = horizRing.sizeOverLifetime;
            hrSize.enabled = true;
            hrSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.22f), new Keyframe(0.45f, 1.08f), new Keyframe(1f, 1.55f)));
            var hrCol = horizRing.colorOverLifetime;
            hrCol.enabled = true;
            var hrGrad = new Gradient();
            hrGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.78f, 0.44f), 0f), new GradientColorKey(new Color(0.85f, 0.26f, 0.06f), 1f) },
                new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0.24f, 0.45f), new GradientAlphaKey(0f, 1f) });
            hrCol.color = new ParticleSystem.MinMaxGradient(hrGrad);

            // 8. Subtle Brief Warm Bounce PointLight (intensity 7f, range 8m — grounded warm illumination)
            var lightFlash = root.AddComponent<TransientLightFlash>();
            lightFlash.Initialize(
                new Color(1f, 0.48f, 0.14f),
                7.0f * Mathf.Clamp(s, 0.75f, 1.35f),
                8.0f * Mathf.Clamp(s, 0.80f, 1.30f),
                0.32f,
                hotFlicker: true);

            // 9. Carbon Scorch Mark on Ground if near floor
            if (Physics.Raycast(worldPos + Vector3.up * 0.25f, Vector3.down, out RaycastHit floorHit, 2.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (floorHit.normal.y > .7f) SpawnScorchDecal(floorHit, 1.15f * s, 14f);
            }

            ParticleBurstLifetime.Play(root);
        }

        /// <summary>
        /// Convenience alias for full explosion detonation.
        /// </summary>
        public void SpawnExplosion(Vector3 worldPos, float scale = 1f)
        {
            SpawnExplosionBurst(worldPos, scale);
        }

        /// <summary>
        /// Breach blast combining smoke-dominant explosion, subtle shockwave ring, and directional micro-spark cone.
        /// </summary>
        public void SpawnWallBreach(Vector3 worldPos, Vector3 breachNormal, float scale = 1.65f)
        {
            SpawnExplosionBurst(worldPos, scale);
            SpawnShockwaveRing(worldPos, 7.5f * Mathf.Clamp(scale * 0.65f, 0.75f, 1.35f), 0.45f);
            SpawnImpactSparks(worldPos, breachNormal, 42, new Color(1f, 0.56f, 0.16f));
        }

        private static void ConfigureGrid4x4Flipbook(ParticleSystem ps, float cycles, bool randomStartOffset)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            sheet.startFrame = randomStartOffset
                ? new ParticleSystem.MinMaxCurve(0f, 0.99f)
                : new ParticleSystem.MinMaxCurve(0f);
            sheet.cycleCount = Mathf.Max(1, Mathf.RoundToInt(cycles));
        }

        private static void ConfigureGrid4x4FlipbookRange(ParticleSystem ps, float startNorm, float endNorm)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, startNorm, 1f, endNorm));
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f);
            sheet.cycleCount = 1;
        }

        private static void ConfigureGrid2x2Tile(ParticleSystem ps, int tileIndex)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve((tileIndex + 0.01f) / 4f);
        }

        // Native speed-proportional drag: no managed particle buffers or per-frame updates.
        private static void ApplyVelocityTaper(ParticleSystem ps, float drag)
        {
            var velocity = ps.limitVelocityOverLifetime;
            velocity.enabled = true;
            velocity.dampen = 0f;
            velocity.drag = drag;
            velocity.multiplyDragByParticleSize = false;
            velocity.multiplyDragByParticleVelocity = true;
        }

        private static void SetTwoPulseBurst(ParticleSystem ps, int total, int tail, float delay)
        {
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.burstCount = 2;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)(total - tail)));
            emission.SetBurst(1, new ParticleSystem.Burst(delay, (short)tail));
        }

        private static void ConfigureFloorBounceCollision(ParticleSystem ps, float bounce = 0.44f, float dampen = 0.25f)
        {
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.quality = ParticleSystemCollisionQuality.Low;
            col.bounce = bounce;
            col.dampen = dampen;
            col.lifetimeLoss = 0.10f;
            col.radiusScale = 0.22f;
        }

        /// <summary>
        /// Sleek razor-sharp brass-gold kinetic bullet tracer (~0.014m core + 0.034m warm brass halo).
        /// </summary>
        public void SpawnBulletTracer(Vector3 start, Vector3 end, float width = 0.032f, float lifetime = 0.07f)
        {
            EnsureInitialized();
            // Sleek visible brass-gold tracer scale (~0.014-0.018m core, ~0.034m outer halo)
            float crispCoreWidth = Mathf.Clamp(width * 0.45f, 0.014f, 0.018f);
            var go = new GameObject("BulletTracer");
            var tracer = go.AddComponent<BulletTracerEffect>();
            tracer.Initialize(_tracerCoreMat, _tracerMat, start, end, crispCoreWidth, FiniteDuration(lifetime, 0.065f));
        }

        /// <summary>
        /// Directional shower of razor-thin needle incandescent impact sparks (vfx_spark_streak.png, 0.009-0.017m),
        /// delicate travertine dust/smoke wisp and pinpoint contact flash. No persistent geometry.
        /// Green interaction cues (frog catches and pickups) use rising glints instead of ballistic debris.
        /// </summary>
        public void SpawnImpactSparks(Vector3 hitPos, Vector3 normal, int burstCount = 16, Color? tint = null)
        {
            if (HowToVibeCoder.Player.WeaponSystem.Instance is { } weapon && weapon.TryPresentReceiverImpact(hitPos)) return;
            EnsureInitialized();
            Vector3 nrm = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;

            // Default deep molten orange #FF7822 (zero acid yellow); softly preserve non-yellow custom tints (e.g. cyan/green)
            Color impactTint = tint.HasValue ? SanitizeImpactTint(tint.Value) : new Color(1f, 0.48f, 0.12f, 1f);
            int sparkTotal = Mathf.Clamp(burstCount, 6, 36);

            if (impactTint.g > impactTint.r * 1.4f && impactTint.g > impactTint.b * 1.4f)
            {
                SpawnInteractionGlints(hitPos, impactTint, Mathf.Min(sparkTotal, 12));
                return;
            }

            var root = new GameObject("ImpactSparks");
            root.transform.position = hitPos + nrm * 0.018f;
            root.transform.rotation = Quaternion.LookRotation(nrm);

            // 1. Compact Crisp Incandescent Sparks (shorter, cleaner streaks — zero giant fire-sticks)
            bool coolSpark = impactTint.b > impactTint.r;
            var ps = CreateParticleChild(root.transform, "Sparks", coolSpark ? _tintedGlowMat : _sparkMat);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.55f;
            renderer.velocityScale = 0.026f;
            renderer.maxParticleSize = 0.22f;

            var main = ps.main;
            main.duration = 0.42f;
            main.loop = false;
            main.maxParticles = sparkTotal;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.6f, 9.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.009f, 0.016f);
            main.gravityModifier = 1.85f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.Lerp(new Color(1f, 0.88f, 0.64f, 1f), impactTint, 0.35f),
                impactTint);

            SetTwoPulseBurst(ps, sparkTotal, sparkTotal / 4, 0.045f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.radius = 0.025f;

            var spCol = ps.colorOverLifetime;
            spCol.enabled = true;
            Color coolTail = coolSpark ? impactTint : Color.Lerp(impactTint, new Color(0.75f, 0.10f, 0.01f), 0.65f);
            var spGrad = new Gradient();
            spGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(new Color(1f, 0.88f, 0.64f), impactTint, 0.25f), 0f),
                    new GradientColorKey(impactTint, 0.42f),
                    new GradientColorKey(coolTail, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.90f, 0.60f),
                    new GradientAlphaKey(0f, 1f)
                });
            spCol.color = new ParticleSystem.MinMaxGradient(spGrad);
            ApplyVelocityTaper(ps, 1.6f);
            ConfigureFloorBounceCollision(ps);

            // 2. Pinpoint Contact Flash (tight 0.08-0.14m spark flash — zero black square cubes!)
            var flashPs = CreateParticleChild(root.transform, "ImpactFlash", coolSpark ? _tintedGlowMat : _ignitionCoreMat);
            var fm = flashPs.main;
            fm.duration = 0.06f;
            fm.loop = false;
            fm.startLifetime = 0.055f;
            fm.startSpeed = 0f;
            fm.startSize = Mathf.Lerp(0.08f, 0.14f, Mathf.Clamp01(burstCount / 36f));
            fm.startColor = Color.Lerp(new Color(1f, 0.90f, 0.72f, 0.85f), impactTint, 0.35f);
            var fe = flashPs.emission;
            fe.rateOverTime = 0f;
            fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var fSize = flashPs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f), new Keyframe(0.3f, 1.12f), new Keyframe(1f, 0.1f)));

            // 3. Delicate Travertine Dust / Rosin Smoke Wisp (vfx_smoke_wisp_4x4.png)
            var dustPs = CreateParticleChild(root.transform, "ImpactDustWisp", _smokeWispMat);
            var dm = dustPs.main;
            dm.duration = 0.65f;
            dm.loop = false;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.62f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.30f, 1.05f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            dm.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            dm.gravityModifier = -0.16f;
            dm.startColor = new Color(0.84f, 0.80f, 0.74f, 0.40f);
            var de = dustPs.emission;
            de.rateOverTime = 0f;
            de.SetBursts(new[] { new ParticleSystem.Burst(0f, burstCount >= 20 ? (short)3 : (short)2) });
            var ds = dustPs.shape;
            ds.enabled = true;
            ds.shapeType = ParticleSystemShapeType.Cone;
            ds.angle = 36f;
            ds.radius = 0.025f;
            if (_hasSmokeWispAtlas)
            {
                ConfigureGrid4x4Flipbook(dustPs, cycles: 1f, randomStartOffset: true);
            }
            var dSize = dustPs.sizeOverLifetime;
            dSize.enabled = true;
            dSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.85f)));
            var dCol = dustPs.colorOverLifetime;
            dCol.enabled = true;
            var dGrad = new Gradient();
            dGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.86f, 0.82f, 0.76f), 0f), new GradientColorKey(new Color(0.56f, 0.54f, 0.52f), 1f) },
                new[] { new GradientAlphaKey(0.42f, 0f), new GradientAlphaKey(0f, 1f) });
            dCol.color = new ParticleSystem.MinMaxGradient(dGrad);

            // 4. Subtle Brief Contact Light
            if (burstCount >= 14)
            {
                var lightFlash = root.AddComponent<TransientLightFlash>();
                lightFlash.Initialize(
                    Color.Lerp(new Color(1f, 0.56f, 0.18f), impactTint, 0.5f),
                    Mathf.Lerp(2.4f, 4.5f, Mathf.Clamp01(burstCount / 42f)),
                    Mathf.Lerp(3.0f, 4.8f, Mathf.Clamp01(burstCount / 42f)),
                    0.08f);
            }

            ParticleBurstLifetime.Play(root);
        }

        public void SpawnWeakpointSparks(Vector3 hitPos, Vector3 normal)
        {
            if (!ReserveSparkContact(hitPos, _weakpointContacts)) return;
            var sparks = GetHitSparks();
            Vector3 outward = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            Quaternion face = Quaternion.FromToRotation(Vector3.forward, outward);
            var spark = new ParticleSystem.EmitParams
            {
                position = hitPos + outward * 0.035f,
                velocity = Vector3.zero,
                startColor = new Color(0.82f, 1f, 1f),
                startSize = 0.16f,
                startLifetime = 0.065f
            };
            sparks.Emit(spark, 1);

            // Four long rays and four short ones read as a blue-white star even without bloom.
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 4f;
                bool longRay = (i & 1) == 0;
                Vector3 radial = face * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                spark.velocity = radial * (longRay ? 3.2f : 1.65f) + outward * 0.85f;
                spark.startColor = longRay ? new Color(0.42f, 0.95f, 1f) : new Color(0.78f, 1f, 1f);
                spark.startSize = longRay ? 0.038f : 0.027f;
                spark.startLifetime = longRay ? 0.19f : 0.12f;
                sparks.Emit(spark, 1);
            }
        }

        public void SpawnArmorClangSparks(Vector3 hitPos, Vector3 normal, Vector3 incomingDirection)
        {
            if (!ReserveSparkContact(hitPos, _armorContacts)) return;
            var sparks = GetHitSparks();
            Vector3 outward = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            Vector3 skid = Vector3.ProjectOnPlane(incomingDirection, outward);
            if (skid.sqrMagnitude < 0.0001f)
                skid = Quaternion.FromToRotation(Vector3.forward, outward) * Vector3.right;
            skid.Normalize();
            Vector3 across = Vector3.Cross(outward, skid);
            var spark = new ParticleSystem.EmitParams { position = hitPos + outward * 0.035f };

            // A glancing scrape stays to one side of the impact, unlike the radial weakpoint flash.
            for (int i = 0; i < 5; i++)
            {
                float spread = (i - 2) * 0.24f;
                bool hotChip = (i & 1) == 0;
                spark.velocity = (skid + across * spread) * (hotChip ? 4.1f : 2.8f) + outward * (0.65f + i * 0.13f);
                spark.startColor = hotChip ? new Color(1f, 0.80f, 0.53f) : new Color(1f, 0.43f, 0.16f);
                spark.startSize = hotChip ? 0.032f : 0.024f;
                spark.startLifetime = hotChip ? 0.14f : 0.10f;
                sparks.Emit(spark, 1);
            }
        }

        private bool ReserveSparkContact(Vector3 point, List<Vector3> contacts)
        {
            if (_sparkContactFrame != Time.frameCount)
            {
                _weakpointContacts.Clear();
                _armorContacts.Clear();
                _sparkContactFrame = Time.frameCount;
            }
            // Nearby pellets form one readable impact. A core and its neighboring plate keep separate budgets.
            if (contacts.Count >= MaxSparkContactsPerFrame) return false;
            foreach (Vector3 previous in contacts)
                if ((previous - point).sqrMagnitude < 0.3f * 0.3f) return false;
            contacts.Add(point);
            return true;
        }

        private ParticleSystem GetHitSparks()
        {
            if (_hitSparks != null) return _hitSparks;
            EnsureInitialized();
            _hitSparks = CreateParticleChild(transform, "WeakpointAndArmorSparks", _tintedGlowMat);
            var main = _hitSparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 192;
            main.gravityModifier = 0.55f;
            var emission = _hitSparks.emission;
            emission.enabled = false;
            var size = _hitSparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, _fragmentShrink);
            var renderer = _hitSparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.1f;
            renderer.velocityScale = 0.04f;
            _hitSparks.Play(false);
            return _hitSparks;
        }

        // A few motes shaken off the wind-up key, not an impact shower. One world
        // emitter survives rapid and simultaneous catches without allocating a trail.
        internal void EmitCatchGlints(Vector3 key, Color shell)
        {
            if (!_catchGlints)
            {
                _catchGlints = CreateParticleChild(transform, "Clockwork catch", _tintedGlowMat);
                var main = _catchGlints.main;
                main.maxParticles = 24;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                main.gravityModifier = .32f;
                var emission = _catchGlints.emission;
                emission.enabled = false;
                var size = _catchGlints.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, _fragmentShrink);
                _catchGlints.Play(false);
            }
            for (int i = 0; i < 6; i++)
            {
                float phase = i * 2.4f;
                var mote = new ParticleSystem.EmitParams
                {
                    position = key,
                    velocity = new Vector3(Mathf.Cos(phase) * .87f, .32f + i * .11f, Mathf.Sin(phase) * .87f),
                    startSize = i == 0 ? .086f : .042f + .008f * (i % 3),
                    startLifetime = .16f + .022f * i,
                    startColor = i % 2 == 0 ? new Color(1f, .74f, .31f) : Color.Lerp(shell, Color.white, .27f)
                };
                _catchGlints.Emit(mote, 1);
            }
        }

        private void SpawnInteractionGlints(Vector3 position, Color tint, int count)
        {
            var ps = CreateParticleChild(transform, "InteractionGlints", _tintedGlowMat);
            ps.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.forward, Vector3.up));
            var main = ps.main;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.loop = false;
            main.duration = 0.15f;
            main.maxParticles = count;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.34f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.105f);
            main.startColor = new ParticleSystem.MinMaxGradient(tint, Color.Lerp(tint, Color.white, 0.55f));
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.09f;
            // The cone points up along its local Z. Curl the two pulses around that axis.
            var curl = ps.velocityOverLifetime;
            curl.enabled = true;
            curl.space = ParticleSystemSimulationSpace.Local;
            curl.orbitalZ = 1.25f;
            ApplyVelocityTaper(ps, 2.4f);
            SetTwoPulseBurst(ps, count, count / 3, 0.10f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, _fragmentShrink);
            if (Application.isPlaying) main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Play(false);
        }

        /// <summary>
        /// Soft neutral-grey dust puff for leather belt / blunt melee surface contact.
        /// ZERO scorch decals, ZERO orange fire sparks, ZERO black square debris.
        /// </summary>
        public void SpawnBeltDustImpact(Vector3 hitPos, Vector3 normal)
        {
            EnsureInitialized();
            Vector3 nrm = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;

            var root = new GameObject("BeltDustImpact");
            root.transform.position = hitPos + nrm * 0.02f;
            root.transform.rotation = Quaternion.LookRotation(nrm);

            // 1. Soft light grey dust puffs (vfx_smoke_wisp_4x4.png)
            var dustPs = CreateParticleChild(root.transform, "SoftDustPuff", _smokeWispMat);
            var dm = dustPs.main;
            dm.duration = 0.55f;
            dm.loop = false;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.35f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            dm.gravityModifier = 0.08f;
            dm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.84f, 0.83f, 0.80f, 0.42f),
                new Color(0.68f, 0.68f, 0.66f, 0.34f));

            SetTwoPulseBurst(dustPs, 5, 2, 0.065f);
            ApplyVelocityTaper(dustPs, 3.2f);

            var ds = dustPs.shape;
            ds.enabled = true;
            ds.shapeType = ParticleSystemShapeType.Cone;
            ds.angle = 52f;
            ds.radius = 0.04f;
            if (_hasSmokeWispAtlas)
            {
                ConfigureGrid4x4Flipbook(dustPs, cycles: 1f, randomStartOffset: true);
            }

            var dSize = dustPs.sizeOverLifetime;
            dSize.enabled = true;
            dSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.50f), new Keyframe(0.45f, 1.25f), new Keyframe(1f, 1.75f)));

            var dCol = dustPs.colorOverLifetime;
            dCol.enabled = true;
            var dGrad = new Gradient();
            dGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.86f, 0.85f, 0.82f), 0f), new GradientColorKey(new Color(0.62f, 0.62f, 0.62f), 1f) },
                new[] { new GradientAlphaKey(0.44f, 0f), new GradientAlphaKey(0.26f, 0.55f), new GradientAlphaKey(0f, 1f) });
            dCol.color = new ParticleSystem.MinMaxGradient(dGrad);

            // 2. Fine light plaster/dust crumbs (soft round motes, NOT black cubes and NOT glowing fire sparks)
            var crumbPs = CreateParticleChild(root.transform, "DustCrumbs", _smokeWispMat);
            var cm = crumbPs.main;
            cm.duration = 0.45f;
            cm.loop = false;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.028f);
            cm.gravityModifier = 1.15f;
            cm.startColor = new Color(0.78f, 0.77f, 0.74f, 0.55f);
            ApplyVelocityTaper(crumbPs, 1.2f);
            var crumbSize = crumbPs.sizeOverLifetime;
            crumbSize.enabled = true;
            crumbSize.size = new ParticleSystem.MinMaxCurve(1f, _fragmentShrink);
            if (_hasSmokeWispAtlas)
            {
                var sheet = crumbPs.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 4;
                sheet.numTilesY = 4;
                sheet.frameOverTime = 0.25f;
            }

            var ce = crumbPs.emission;
            ce.rateOverTime = 0f;
            ce.SetBursts(new[] { new ParticleSystem.Burst(0f, 7) });

            var cs = crumbPs.shape;
            cs.enabled = true;
            cs.shapeType = ParticleSystemShapeType.Cone;
            cs.angle = 58f;
            cs.radius = 0.03f;

            ParticleBurstLifetime.Play(root);
        }

        internal void SpawnGlassChipBurst(Vector3 point, Vector3 outward)
        {
            SpawnGlassFragments(point, outward, false);
        }

        public void SpawnGlassShatterBurst(Vector3 hitPos, Vector3 hitNormal, Vector3 impactDir)
        {
            Vector3 direction = impactDir.sqrMagnitude > .0001f ? impactDir :
                hitNormal.sqrMagnitude > .0001f ? hitNormal : Vector3.forward;
            SpawnGlassFragments(hitPos, direction, true);
        }

        // Real, lit wedges on the panel carry the reflection. The finer debris
        // catches the light on its polished facets, not the unbroken pane's tint.
        private void SpawnGlassFragments(Vector3 hitPos, Vector3 direction, bool shattered)
        {
            EnsureInitialized();
            Vector3 dir = direction.normalized;
            var root = new GameObject(shattered ? "GlassShatterBurst_VFX" : "GlassChip_VFX");
            root.transform.SetPositionAndRotation(hitPos + dir * .012f, Quaternion.FromToRotation(Vector3.forward, dir));
            var shards = CreateParticleChild(root.transform, "GlassShards", _glassShardMat);
            var renderer = shards.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = _glassSliverMesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            var sm = shards.main;
            sm.duration = .08f;
            sm.loop = false;
            sm.startSize3D = true;
            sm.startRotation3D = true;
            sm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.gravityModifier = 1f;

            var rotation = shards.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-15f, 15f);
            rotation.y = new ParticleSystem.MinMaxCurve(-14f, 14f);
            rotation.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            ApplyVelocityTaper(shards, .29f);
            ConfigureFloorBounceCollision(shards, bounce: .33f, dampen: .42f);
            var shardSize = shards.sizeOverLifetime;
            shardSize.enabled = true;
            shardSize.size = new ParticleSystem.MinMaxCurve(1f, _fragmentShrink);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.52f, .8f, .86f, .72f), new Color(1f, 1f, 1f, 1f));
            sm.maxParticles = shattered ? 26 : 6;
            sm.startLifetime = shattered ? new ParticleSystem.MinMaxCurve(.48f, .94f)
                : new ParticleSystem.MinMaxCurve(.18f, .38f);
            sm.startSpeed = shattered ? new ParticleSystem.MinMaxCurve(2.2f, 6.4f)
                : new ParticleSystem.MinMaxCurve(.6f, 1.65f);
            float scale = shattered ? 1f : .52f;
            sm.startSizeX = new ParticleSystem.MinMaxCurve(.018f * scale, .076f * scale);
            sm.startSizeY = new ParticleSystem.MinMaxCurve(.032f * scale, .098f * scale);
            sm.startSizeZ = new ParticleSystem.MinMaxCurve(.042f * scale, .086f * scale);
            SetTwoPulseBurst(shards, sm.maxParticles, shattered ? 7 : 2, .045f);
            var ss = shards.shape;
            ss.enabled = true;
            ss.shapeType = ParticleSystemShapeType.Cone;
            ss.angle = shattered ? 65f : 38f;
            ss.radius = shattered ? .115f : .018f;

            if (shattered)
            {
                var dust = CreateParticleChild(root.transform, "GlassMist", _smokeWispMat);
                var dm = dust.main;
                dm.duration = .08f;
                dm.loop = false;
                dm.maxParticles = 4;
                dm.startLifetime = new ParticleSystem.MinMaxCurve(.19f, .38f);
                dm.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 1.8f);
                dm.startSize = new ParticleSystem.MinMaxCurve(.12f, .31f);
                dm.startColor = new Color(.87f, .95f, .98f, .21f);
                var de = dust.emission;
                de.rateOverTime = 0f;
                de.SetBursts(new[] { new ParticleSystem.Burst(0f, 4) });
                var ds = dust.shape;
                ds.enabled = true;
                ds.shapeType = ParticleSystemShapeType.Sphere;
                ds.radius = .094f;
                ApplyVelocityTaper(dust, 2.1f);
                if (_hasSmokeWispAtlas) ConfigureGrid4x4Flipbook(dust, cycles: 1f, randomStartOffset: true);
            }
            ParticleBurstLifetime.Play(root);
        }

        private static Color SanitizeImpactTint(Color raw)
        {
            // Prevent bright acid-yellow tints under ACES by warming high-R/high-G colors toward burnt orange
            if (raw.r > 0.75f && raw.g > 0.62f && raw.b < 0.45f)
            {
                return new Color(1.0f, Mathf.Min(raw.g * 0.64f, 0.50f), Mathf.Min(raw.b * 0.45f, 0.14f), 1f);
            }
            return new Color(raw.r, raw.g, raw.b, 1f);
        }

        // An arbitrary point (including an NPC's reaction point) cannot support a mark.
        // Only a physical surface hit may leave one, and it belongs to that surface.
        public void SpawnSurfaceImpact(in RaycastHit hit, int count, Color? tint = null)
        {
            SpawnImpactSparks(hit.point, hit.normal, count, tint);
            if (count >= 6)
                SpawnScorchDecal(hit, Mathf.Lerp(.14f, .26f, Mathf.Clamp01(count / 32f)), 10f);
        }

        private void SpawnScorchDecal(in RaycastHit hit, float size, float lifetime)
        {
            var surface = hit.collider;
            if (!_scorchDecalMat || !_quadMesh || !surface || !surface.enabled || surface.isTrigger ||
                surface.attachedRigidbody || surface is CharacterController ||
                surface.GetComponentInParent<IDamageable>() != null ||
                surface.GetComponentInParent<HowToVibeCoder.Player.PlayerFPSController>()) return;
            Vector3 pos = hit.point;
            Vector3 nrm = hit.normal;
            if (nrm.sqrMagnitude < .99f) return;

            var go = new GameObject("ImpactScorchDecal");
            go.transform.position = pos + nrm * 0.012f;
            go.transform.rotation = Quaternion.LookRotation(-nrm) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            go.transform.localScale = Vector3.one * Mathf.Clamp(size, 0.12f, 2.2f);
            go.transform.SetParent(surface.transform, true);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _scorchDecalMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            SafeDestroy(go, lifetime);
        }

        /// <summary>
        /// Spawns a signature Holographic Cyan Speech Bubble above bosses / security enforcers
        /// (VFX_HologramBubble.shader translucent dark-cyan glass + glowing #38D4FF double border &amp; pointer tail
        /// + razor-crisp backlit white Cyrillic text like "КУС НЕ ПРОЙДЕН", "ЛИМИТ ТОКЕНОВ", "ДОСТУП ЗАБЛОКИРОВАН").
        /// Billboards cleanly toward the active camera immediately on frame 0 and fades out smoothly.
        /// </summary>
        public GameObject SpawnHologramBubble(Vector3 worldPos, string text, float duration = 3.2f, float scaleMultiplier = 1f)
        {
            EnsureInitialized();
            var go = new GameObject("HologramSpeechBubble_VFX");
            go.transform.position = worldPos;
            var bubble = go.AddComponent<HologramSpeechBubbleEffect>();
            bubble.Initialize(_quadMesh, string.IsNullOrWhiteSpace(text) ? LocalizationDB.T("KYC НЕ ПРОЙДЕН", "KYC FAILED", "KYC 验证失败") : text, duration, scaleMultiplier);
            return go;
        }

        /// <summary>
        /// Ejects a spinning metallic brass shell casing using a shared URP Lit material (zero material leaks).
        /// </summary>
        public void SpawnShellCasing(Vector3 ejectPos, Vector3 ejectVel)
        {
            EnsureInitialized();
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "BrassShell";
            go.transform.position = ejectPos;
            go.transform.localScale = new Vector3(0.015f, 0.026f, 0.015f);
            go.transform.rotation = UnityEngine.Random.rotation;

            var rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = _brassShellMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.linearVelocity = ejectVel;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 22f;
            Destroy(go, 1.35f);
        }

        /// <summary>
        /// Clean leather-air sweeping Belt Whip crescent trail + subtle air dust wisp.
        /// ZERO mid-air orange needle sparks or fire flashes.
        /// </summary>
        public void SpawnBeltWhipTrail(Vector3 center, Vector3 forward, Vector3 right, float radius = 2.15f)
        {
            EnsureInitialized();
            Vector3 fwd = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            Vector3 rgt = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

            var root = new GameObject("BeltWhipSlash");
            root.transform.position = center;

            var slash = root.AddComponent<BeltWhipSlashEffect>();
            slash.Initialize(_beltCoreMat, _beltTrailMat, center, fwd, rgt, radius, 0.16f);

            Vector3 snapPos = center + fwd * (radius * 0.92f);
            var dust = CreateParticleChild(root.transform, "WhipDust", _smokeWispMat);
            dust.transform.position = snapPos;
            var dm = dust.main;
            dm.duration = 0.36f;
            dm.loop = false;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            dm.startColor = new Color(0.82f, 0.80f, 0.76f, 0.26f);
            var de = dust.emission;
            de.rateOverTime = 0f;
            de.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
            var ds = dust.shape;
            ds.enabled = true;
            ds.shapeType = ParticleSystemShapeType.Sphere;
            ds.radius = 0.10f;
            if (_hasSmokeWispAtlas) ConfigureGrid4x4Flipbook(dust, cycles: 1f, randomStartOffset: true);

            ParticleBurstLifetime.Play(root);
        }

        /// <summary>
        /// Subtle crisp thin expanding 3D heat-shockwave ring + ground micro-spark kick-up.
        /// </summary>
        public void SpawnShockwaveRing(Vector3 center, float maxRadius = 11f, float duration = 0.62f)
        {
            duration = FiniteDuration(duration, 0.1f);
            EnsureInitialized();
            var go = new GameObject("ShockwaveRing");
            go.transform.position = center + Vector3.up * 0.18f;
            var ring = go.AddComponent<ShockwaveRingEffect>();
            ring.Initialize(_shockwaveMat, Mathf.Clamp(maxRadius, 1.5f, 14f), duration);
            ring.AttachInnerCore(_tracerCoreMat);

            if (maxRadius >= 6f)
            {
                var rimSparks = CreateParticleChild(go.transform, "ShockwaveGroundEmbers", _sparkMat);
                var rend = rimSparks.GetComponent<ParticleSystemRenderer>();
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.lengthScale = 2.2f;
                rend.velocityScale = 0.036f;
                rend.maxParticleSize = 0.35f;
                var m = rimSparks.main;
                m.duration = duration;
                m.loop = false;
                m.startLifetime = new ParticleSystem.MinMaxCurve(duration * 0.50f, duration * 0.88f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(maxRadius * 0.75f, maxRadius * 1.25f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.011f, 0.022f);
                m.gravityModifier = 0.65f;
                m.startColor = new Color(1f, 0.54f, 0.14f, 0.92f);
                var e = rimSparks.emission;
                e.rateOverTime = 0f;
                e.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
                var sh = rimSparks.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = 0.42f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                rimSparks.Play(false);
            }
        }

        internal void AddOfficeTrail(GameObject shot, Color accent)
        {
            EnsureInitialized();
            var trail = shot.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _tintedGlowMat;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.textureMode = LineTextureMode.Stretch;
            trail.time = .13f;
            trail.startWidth = .036f;
            trail.endWidth = .003f;
            trail.startColor = Color.Lerp(accent, Color.white, .3f);
            trail.endColor = new Color(accent.r, accent.g, accent.b, 0f);
        }

        public GameObject SpawnWaterPuddle(Vector3 floorPos, float radius = 2.1f)
        {
            EnsureInitialized();
            var puddle = new GameObject("WaterCoolerPuddle");
            float diameter = radius * 2.35f;
            puddle.transform.position = new Vector3(floorPos.x, 0.018f, floorPos.z);
            puddle.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            puddle.transform.localScale = new Vector3(diameter, diameter, 1f);

            // The runner is 25 mm above the slab. Only the wet surface should
            // clear it and ripple. Keep the saved anchor and the hazard stationary.
            var surface = new GameObject("Wet surface");
            surface.transform.SetParent(puddle.transform, false);
            surface.transform.localPosition = Vector3.back * .013f;
            var mf = surface.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = surface.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _puddleMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // Local Z aligns with world -Y after Euler(90, yaw, 0), keeping world bounds.size.y == 0.05f (< 0.1f)
            var box = puddle.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(0.85f, 0.85f, 0.05f);

            surface.AddComponent<WaterPuddleShimmer>();
            return puddle;
        }

        // White porcelain needs a refracted dark edge, not the additive mist used by coolers.
        private static Texture2D CreateDropTexture()
        {
            const int side = 48;
            var tex = new Texture2D(side, side, TextureFormat.RGBA32, true)
            {
                name = "Water meniscus", wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                Vector2 uv = new Vector2(x + .5f, y + .5f) * (2f / side) - Vector2.one;
                float r = uv.magnitude;
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.46f, .9f, r));
                Color tint = Color.Lerp(new Color(.49f, .81f, .88f, .38f), new Color(.09f, .37f, .49f, .85f), rim);
                float glint = (uv - new Vector2(-.28f, .4f)).sqrMagnitude;
                float bounce = Mathf.Clamp01(-uv.y * 1.8f - .4f) * rim;
                tint = Color.Lerp(tint, Color.white, Mathf.Max(Mathf.Exp(-glint * 14f), bounce));
                tint.a *= Mathf.Clamp01((.96f - r) * 9f);
                tex.SetPixel(x, y, tint);
            }
            tex.Apply(true, true);
            return tex;
        }

        internal void SpawnBowlSpray(Vector3 origin, float strength)
        {
            EnsureInitialized();
            if (!_spray)
            {
                _dropTexture = CreateDropTexture();
                _dropMaterial = CreateAlphaParticleMat(Color.white, _dropTexture, 3030);
                _spray = CreateParticleChild(transform, "Porcelain splash", _dropMaterial);
                var main = _spray.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 160;
                main.gravityModifier = 1f;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var emission = _spray.emission;
                emission.enabled = false;
                var size = _spray.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 1f), new Keyframe(.58f, .78f), new Keyframe(1f, 0f)));
                var renderer = _spray.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1f;
                renderer.velocityScale = .014f;
                renderer.freeformStretching = true;
                _spray.Play(false);
            }

            // Crown breaks into uneven groups. Each bead completes its own ballistic arc.
            // No gameplay RNG is consumed when a second splash overlaps the first.
            float phase = Time.time * 2.4f;
            int jets = Mathf.RoundToInt(11f * strength);
            for (int i = 0; i < jets; i++)
            {
                float a = phase + 2.4f * i;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float outward = .72f + .29f * Mathf.Cos(a * 2.7f);
                float lift = strength * (2.65f + .76f * Mathf.Sin(a * 4.1f));
                for (int j = 0; j < 4; j++)
                {
                    float vy = lift * (.66f + j * .15f);
                    var bead = new ParticleSystem.EmitParams
                    {
                        position = origin + radial * (.09f + .014f * j),
                        velocity = radial * (outward + .08f * j) + Vector3.up * vy,
                        startSize = (.048f - .009f * j) * Mathf.Sqrt(strength),
                        startLifetime = 2f * vy / 9.81f,
                        startColor = Color.white
                    };
                    _spray.Emit(bead, 1);
                }
            }
        }

        public void SpawnWaterSplash(Vector3 worldPos, Vector3 forward)
        {
            EnsureInitialized();
            Vector3 dir = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            var ps = CreateParticleChild(null, "WaterCoolerSplash_VFX", _smokeWispMat);
            ps.transform.SetPositionAndRotation(worldPos, Quaternion.LookRotation(dir, Vector3.up));
            var main = ps.main;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.duration = 0.65f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = 1.65f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.82f, 0.95f, 1.0f, 0.85f),
                new Color(0.58f, 0.86f, 0.98f, 0.72f));

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.14f;

            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.88f, 0.97f, 1.0f), 0f), new GradientColorKey(new Color(0.65f, 0.88f, 0.98f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.65f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colOver.color = new ParticleSystem.MinMaxGradient(grad);

            if (Application.isPlaying) main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Play(false);
        }

        /// <summary>
        /// 1.85-second multi-stage Boss Reactor Meltdown sequence matching Floor 1 finale choreography.
        /// </summary>
        public void TriggerBossMeltdownSequence(Vector3 bossCenter)
        {
            EnsureInitialized();
            StartCoroutine(BossMeltdownCoroutine(bossCenter));
        }

        private IEnumerator BossMeltdownCoroutine(Vector3 center)
        {
            SpawnHologramBubble(center + Vector3.up * 3.55f, LocalizationDB.T("КРИТИЧЕСКИЙ СБОЙ", "CRITICAL FAILURE"), 1.8f);
            SpawnImpactSparks(center + Vector3.up * 1.6f, Vector3.up, 32, new Color(0.35f, 0.85f, 1f));
            SpawnExplosionBurst(center + Vector3.up * 1.6f, 0.90f);
            SpawnShockwaveRing(center + Vector3.up * 0.35f, 5.5f, 0.40f);
            VolumetricLightningVFX.SpawnBossShieldArcs(center + Vector3.up * 1.5f, 2.35f);
            yield return new WaitForSeconds(0.50f);

            SpawnImpactSparks(center + new Vector3(0.65f, 1.85f, -0.4f), Vector3.up, 38, new Color(1f, 0.48f, 0.12f));
            SpawnExplosionBurst(center + new Vector3(-0.55f, 1.8f, 0.42f), 1.25f);
            SpawnExplosionBurst(center + new Vector3(0.75f, 1.25f, -0.45f), 1.05f);
            SpawnShockwaveRing(center, 8.5f, 0.46f);
            VolumetricLightningVFX.SpawnBossShieldArcs(center + Vector3.up * 1.7f, 2.65f);
            yield return new WaitForSeconds(0.65f);

            SpawnImpactSparks(center + Vector3.up * 1.5f, Vector3.up, 44, new Color(1f, 0.56f, 0.16f));
            SpawnExplosionBurst(center + Vector3.up * 1.45f, 1.75f);
            SpawnShockwaveRing(center, 12.5f, 0.65f);
            SpawnShockwaveRing(center + Vector3.up * 0.55f, 8.2f, 0.48f);
            VolumetricLightningVFX.SpawnBossShieldArcs(center + Vector3.up * 1.6f, 2.95f);
            SpawnFirePillar(center, 1.28f, 14f);
            SpawnFirePillar(center + new Vector3(1.8f, 0f, 1.0f), 0.95f, 12f);
            SpawnFirePillar(center + new Vector3(-1.7f, 0f, -0.8f), 0.95f, 12f);
        }

        internal static float FiniteDuration(float duration, float minimum)
        {
            return float.IsFinite(duration) ? Mathf.Max(minimum, duration) : minimum;
        }

        internal static void SafeDestroy(Object obj, float delay = 0f)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                if (delay > 0f) Destroy(obj, delay);
                else Destroy(obj);
            }
            else if (delay <= 0f)
            {
                DestroyImmediate(obj);
            }
        }

        private static ParticleSystem CreateParticleChild(Transform parent, string label, Material mat)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Disable Unity's default 1m radius Cone shape so single-point bursts spawn dead-center at origin!
            var defaultShape = ps.shape;
            defaultShape.enabled = false;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }
    }

    // A burst can contain delayed emissions and several particle tails of different lengths.
    internal sealed class ParticleBurstLifetime : MonoBehaviour
    {
        private ParticleSystem[] _systems;

        internal static void Play(GameObject root)
        {
            var systems = root.GetComponentsInChildren<ParticleSystem>();
            foreach (var system in systems)
            {
                var main = system.main;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                system.Play(false);
            }
            if (Application.isPlaying) root.AddComponent<ParticleBurstLifetime>()._systems = systems;
        }

        private void LateUpdate()
        {
            foreach (var system in _systems)
            {
                if (system != null && system.IsAlive(false)) return;
            }
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// WorldSpace Holographic Cyan Speech Bubble VFX (VFX_HologramBubble.shader + bold crisp Cyrillic text).
    /// Auto-billboards toward the active camera immediately on frame 0 and drifts gently upward before fading.
    /// </summary>
    public sealed class HologramSpeechBubbleEffect : MonoBehaviour
    {
        private Material _bubbleMat;
        private CanvasGroup _textCanvasGroup;
        private Vector3 _basePos;
        private Vector3 _baseScale = Vector3.one;
        private Transform _followTarget;
        private Vector3 _followOffset;
        private bool _cameraPlaneBillboard;
        private Camera _officeView;
        internal Rect OfficeBounds { get; private set; }
        internal const float OfficeAnchor = 1.94f;
        private const float BubbleWidth = 2.10f, BubbleHeight = .94f;
        private float _duration;
        private float _age;
        private static readonly int GlobalAlphaPropId = Shader.PropertyToID("_GlobalAlpha");
        private static readonly int GlassColorPropId = Shader.PropertyToID("_GlassColor");
        private static readonly int AspectPropId = Shader.PropertyToID("_Aspect");
        private static readonly int UseBaseMapPropId = Shader.PropertyToID("_UseBaseMap");
        private static readonly int TailHeightPropId = Shader.PropertyToID("_TailHeight");
        private static readonly int TailXPropId = Shader.PropertyToID("_TailX");

        public void Initialize(Mesh quadMesh, string text, float duration, float scaleMultiplier = 1f)
        {
            _baseScale = Vector3.one * Mathf.Clamp(scaleMultiplier, 0.2f, 2f);
            _cameraPlaneBillboard = scaleMultiplier < 0.7f;
            // Anti-overlap: lift slightly if another active speech bubble is nearby
            var existingBubbles = FindObjectsByType<HologramSpeechBubbleEffect>(FindObjectsSortMode.None);
            float nearSq = _cameraPlaneBillboard ? 1.8f : 6.5f;
            float nearY = _cameraPlaneBillboard ? 0.45f : 0.95f;
            float liftY = _cameraPlaneBillboard ? 0.42f : 1.12f * _baseScale.y;
            for (int i = 0; i < existingBubbles.Length; i++)
            {
                var other = existingBubbles[i];
                if (other == null || other == this) continue;
                Vector3 d = transform.position - other.transform.position;
                if (new Vector2(d.x, d.z).sqrMagnitude < nearSq && Mathf.Abs(d.y) < nearY)
                {
                    transform.position += Vector3.up * liftY;
                }
            }
            _basePos = transform.position;
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.4f);
            _age = 0f;
            transform.localScale = _baseScale * 0.72f;

            const float width = BubbleWidth;
            const float height = BubbleHeight;
            const float aspect = width / height;

            // 1. Procedural SDF Glowing Cyan Glass Speech Bubble Quad (VFX_HologramBubble.shader)
            Shader holoShader = Shader.Find("HowToVibeCoder/VFX/HologramBubble");
            var frameGo = new GameObject("HologramFrame");
            frameGo.transform.SetParent(transform, false);
            frameGo.transform.localScale = new Vector3(width, height, 1f);

            var mf = frameGo.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            var mr = frameGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (holoShader != null)
            {
                _bubbleMat = new Material(holoShader) { name = "VFX_HologramBubble_Inst" };
                if (_bubbleMat.HasProperty(UseBaseMapPropId)) _bubbleMat.SetFloat(UseBaseMapPropId, 0f);
                if (_bubbleMat.HasProperty(AspectPropId)) _bubbleMat.SetFloat(AspectPropId, aspect);
                if (_bubbleMat.HasProperty(TailHeightPropId)) _bubbleMat.SetFloat(TailHeightPropId, 0.18f);
                if (_bubbleMat.HasProperty(TailXPropId)) _bubbleMat.SetFloat(TailXPropId, -0.14f);
                if (_bubbleMat.HasProperty(GlassColorPropId) && _cameraPlaneBillboard)
                    _bubbleMat.SetColor(GlassColorPropId, new Color(0.02f, 0.10f, 0.16f, 0.88f));
                if (_bubbleMat.HasProperty(GlobalAlphaPropId)) _bubbleMat.SetFloat(GlobalAlphaPropId, 1f);
            }
            else
            {
                _bubbleMat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(0.18f, 0.72f, 0.95f, 0.65f));
            }
            mr.sharedMaterial = _bubbleMat;

            // 2. Crisp Backlit White Cyrillic WorldSpace Text centered inside the glass box (above tail)
            var canvasGo = new GameObject("HologramTextCanvas");
            canvasGo.transform.SetParent(transform, false);
            // Offset slightly toward camera (-Z on standard Unity Quad front) and upward above tail space
            canvasGo.transform.localPosition = new Vector3(0f, height * 0.095f, -0.015f);
            canvasGo.transform.localScale = Vector3.one * 0.0042f;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 20;
            _textCanvasGroup = canvasGo.AddComponent<CanvasGroup>();
            _textCanvasGroup.alpha = 1f;

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(430f, 155f);

            var textGo = new GameObject("HologramLabel");
            textGo.transform.SetParent(canvasGo.transform, false);
            var textRt = textGo.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(38f, 24f);
            textRt.offsetMax = new Vector2(-38f, -24f);

            var uiText = textGo.AddComponent<Text>();
            uiText.text = text.ToUpperInvariant();
            uiText.font = LocalizationDB.GetGameplayFont();
            uiText.fontStyle = FontStyle.Normal;
            uiText.fontSize = 28;
            uiText.resizeTextForBestFit = true;
            uiText.resizeTextMinSize = 14;
            uiText.resizeTextMaxSize = 30;
            uiText.alignment = TextAnchor.MiddleCenter;
            uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
            uiText.verticalOverflow = VerticalWrapMode.Truncate;
            uiText.lineSpacing = 1.02f;
            uiText.color = new Color(0.96f, 0.995f, 1.0f, 1f);

            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.42f, 0.62f, 0.85f);
            outline.effectDistance = new Vector2(2.2f, -2.2f);

            Canvas.ForceUpdateCanvases();
            FaceActiveCamera();
        }

        // Opt in only for nearby F1 hires. Keep the whole panel in the
        // viewport as the player walks, not just its initial world anchor.
        public void TrackOfficeSpeaker(Transform target, Camera view)
        {
            _officeView = view;
            SetFollowTarget(target, Vector3.up * OfficeAnchor);
        }

        private float FitOfficeLine(float popScale)
        {
            OfficeBounds = default;
            if (!_followTarget) return 0f;
            Vector3 head = _officeView.WorldToViewportPoint(_basePos);
            if (head.z <= 1.4f || head.y >= .88f || head.y <= .06f || head.x <= 0f || head.x >= 1f)
                return 0f;

            float span = 2f * head.z * Mathf.Tan(_officeView.fieldOfView * Mathf.Deg2Rad * .5f);
            float height = Mathf.Min(.18f, .98f - head.y, BubbleHeight * 1.35f / span);
            float width = height * (BubbleWidth / BubbleHeight) / _officeView.aspect;
            float y = head.y + height * .5f;
            // Keep the objective and style counters legible near the top edge.
            float left = Mathf.Lerp(.02f, .255f, Mathf.InverseLerp(.80f, .86f, head.y + height));
            float right = Mathf.Lerp(.98f, .805f, Mathf.InverseLerp(.88f, .94f, head.y + height));
            float x = Mathf.Clamp(head.x + width * .10f, left + width * .5f, right - width * .5f);
            float shift = (head.x - x) / width;
            if (_bubbleMat && _bubbleMat.HasProperty(TailXPropId))
                _bubbleMat.SetFloat(TailXPropId, Mathf.Clamp(shift - .04f, -.4f, .4f));

            transform.SetPositionAndRotation(_officeView.ViewportToWorldPoint(new Vector3(x, y, head.z)),
                _officeView.transform.rotation);
            transform.localScale = Vector3.one * (height * span / BubbleHeight * popScale);
            float visibility = Mathf.InverseLerp(.48f, .34f, Mathf.Abs(shift)) *
                Mathf.InverseLerp(.10f, .14f, height) * Mathf.InverseLerp(1.4f, 1.9f, head.z);
            if (visibility > .1f) OfficeBounds = new Rect(x - width * .5f, head.y, width, height);
            return visibility;
        }

        public void SetFollowTarget(Transform target, Vector3 worldOffset)
        {
            _followTarget = target;
            _followOffset = worldOffset;
            if (_followTarget != null)
            {
                _basePos = _followTarget.position + _followOffset;
                transform.position = _basePos;
                FaceActiveCamera();
            }
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / _duration);

            float pop = Mathf.Clamp01(_age / 0.14f);
            float scale = Mathf.Lerp(0.72f, 1.0f, 1f - Mathf.Pow(1f - pop, 3f));
            float fadeOut = t > 0.78f ? Mathf.Clamp01((1f - t) / 0.22f) : 1f;
            float alpha = Mathf.Min(pop, fadeOut);

            if (_followTarget != null)
            {
                _basePos = _followTarget.position + _followOffset;
            }
            if (_officeView) alpha *= FitOfficeLine(scale);
            else
            {
                float rise = _followTarget != null ? 0.05f : 0.16f;
                transform.position = _basePos + Vector3.up * (Mathf.Sin(_age * 2.2f) * 0.03f * _baseScale.y + t * rise * _baseScale.y);
                transform.localScale = _baseScale * scale;
                FaceActiveCamera();
            }

            if (_bubbleMat != null && _bubbleMat.HasProperty(GlobalAlphaPropId))
            {
                _bubbleMat.SetFloat(GlobalAlphaPropId, alpha);
            }
            if (_textCanvasGroup != null)
            {
                _textCanvasGroup.alpha = alpha;
            }

            if (_age >= _duration)
            {
                Destroy(gameObject);
            }
        }

        private void FaceActiveCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                cam = FindFirstObjectByType<Camera>();
            }
            if (cam == null) return;

            if (_cameraPlaneBillboard)
            {
                // Keep close-up floor bubbles 100% horizontal relative to camera view even at sharp downward pitch
                transform.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
                return;
            }

            Vector3 toCam = cam.transform.position - transform.position;
            toCam.y *= 0.25f;
            if (toCam.sqrMagnitude > 0.0001f)
            {
                // Standard Unity Quad front faces -Z, so point +Z away from camera
                transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            }
        }

        private void OnDestroy()
        {
            CombatJuiceVFX.SafeDestroy(_bubbleMat);
        }
    }

    public sealed class FireLightFlicker : MonoBehaviour
    {
        public float BaseIntensity = 7.2f;
        private Light _light;
        private float _seed;
        private Vector3 _baseLocalPos;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _seed = UnityEngine.Random.Range(0f, 100f);
            _baseLocalPos = transform.localPosition;
        }

        private void Update()
        {
            if (_light == null) return;
            float t = Time.time;
            float slow = Mathf.PerlinNoise(_seed, t * 4.2f);
            float fast = Mathf.PerlinNoise(_seed + 37.3f, t * 14.5f);
            float combined = slow * 0.65f + fast * 0.35f;
            _light.intensity = BaseIntensity * Mathf.Lerp(0.72f, 1.32f, combined);

            float jx = (Mathf.PerlinNoise(_seed + 11.1f, t * 7.5f) - 0.5f) * 0.12f;
            float jy = (Mathf.PerlinNoise(_seed + 23.7f, t * 8.2f) - 0.5f) * 0.10f;
            float jz = (Mathf.PerlinNoise(_seed + 51.9f, t * 7.1f) - 0.5f) * 0.12f;
            transform.localPosition = _baseLocalPos + new Vector3(jx, jy, jz);
        }
    }

    public sealed class TransientLightFlash : MonoBehaviour
    {
        private Light _light;
        private float _startIntensity;
        private float _duration;
        private float _age;
        private bool _hotFlicker;

        public void Initialize(Color color, float intensity, float range, float duration, bool hotFlicker = false)
        {
            _light = GetComponent<Light>();
            if (_light == null) _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = color;
            _light.intensity = intensity;
            _light.range = range;
            _light.shadows = LightShadows.None;

            _startIntensity = intensity;
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.03f);
            _age = 0f;
            _hotFlicker = hotFlicker;
        }

        private void Update()
        {
            if (_light == null) return;
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / _duration);
            float decay = Mathf.Pow(1f - t, 2.2f);
            float flicker = _hotFlicker ? (0.86f + 0.14f * Mathf.Sin(Time.time * 95f)) : 1f;
            _light.intensity = _startIntensity * decay * flicker;
            if (_age >= _duration)
            {
                _light.intensity = 0f;
                enabled = false;
            }
        }
    }

    public sealed class BulletTracerEffect : MonoBehaviour
    {
        private LineRenderer _coreLr;
        private LineRenderer _glowLr;
        private Vector3 _start;
        private Vector3 _end;
        private float _baseWidth;
        private float _duration;
        private float _age;

        public void Initialize(Material coreMat, Material glowMat, Vector3 start, Vector3 end, float width, float duration)
        {
            _start = start;
            _end = end;
            _baseWidth = Mathf.Clamp(width, 0.012f, 0.020f);
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.05f);

            AnimationCurve taper = new AnimationCurve(
                new Keyframe(0f, 0.14f),
                new Keyframe(0.76f, 0.88f),
                new Keyframe(1f, 1.0f));

            _glowLr = CreateLine("TracerGlow", glowMat, _baseWidth * 2.45f, taper, 1);
            _coreLr = CreateLine("TracerCore", coreMat, _baseWidth, taper, 2);

            UpdateGeometry(0.26f);
        }

        private LineRenderer CreateLine(string label, Material mat, float widthMult, AnimationCurve taper, int sortingOrder)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var lr = child.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.positionCount = 2;
            lr.widthCurve = taper;
            lr.widthMultiplier = widthMult;
            lr.numCapVertices = 2;
            lr.sortingOrder = sortingOrder;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / _duration);
            UpdateGeometry(t);
            if (_age >= _duration)
            {
                Destroy(gameObject);
            }
        }

        private void UpdateGeometry(float t)
        {
            float headT = Mathf.Clamp01(0.32f + t * 2.25f);
            float tailT = Mathf.Clamp01(Mathf.Pow(t, 1.35f) * 0.90f);
            if (tailT > headT - 0.06f) tailT = Mathf.Max(0f, headT - 0.06f);

            Vector3 p0 = Vector3.Lerp(_start, _end, tailT);
            Vector3 p1 = Vector3.Lerp(_start, _end, headT);
            float fade = Mathf.Pow(1f - t, 1.25f);

            if (_glowLr != null)
            {
                _glowLr.SetPosition(0, p0);
                _glowLr.SetPosition(1, p1);
                _glowLr.widthMultiplier = _baseWidth * 2.4f * fade;
                _glowLr.startColor = new Color(1f, 0.56f, 0.14f, 0.10f * fade);
                _glowLr.endColor = new Color(1f, 0.72f, 0.28f, 0.82f * fade);
            }
            if (_coreLr != null)
            {
                _coreLr.SetPosition(0, p0);
                _coreLr.SetPosition(1, p1);
                _coreLr.widthMultiplier = _baseWidth * fade;
                _coreLr.startColor = new Color(1f, 0.88f, 0.58f, 0.22f * fade);
                _coreLr.endColor = new Color(1f, 0.96f, 0.82f, 1f * fade);
            }
        }
    }

    public sealed class MuzzleFlashFinsEffect : MonoBehaviour
    {
        private Mesh _axialMesh;
        private Transform _finH;
        private Transform _finV;
        private float _length;
        private float _width;
        private float _duration;
        private float _age;

        public void Initialize(Material coreMat, Material outerMat, float length, float width, float duration)
        {
            _length = length;
            _width = width;
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.035f);

            _axialMesh = CreateAxialQuadMesh();
            _finH = CreateFinQuad("MuzzleAxialJet_H", _axialMesh, coreMat, Quaternion.identity);
            _finV = CreateFinQuad("MuzzleAxialJet_V", _axialMesh, outerMat ?? coreMat, Quaternion.Euler(0f, 0f, 90f));
            UpdateFins(0.18f);
        }

        private void OnDestroy()
        {
            if (_axialMesh == null) return;
            if (Application.isPlaying) Destroy(_axialMesh);
            else DestroyImmediate(_axialMesh);
        }

        private static Mesh CreateAxialQuadMesh()
        {
            // Quad extending along local +Z (downrange): texture origin u=0.14 sits exactly at muzzle exit z=0!
            var m = new Mesh { name = "MuzzleAxialQuad" };
            m.vertices = new[]
            {
                new Vector3(0f, -0.5f, -0.14f),
                new Vector3(0f, -0.5f,  0.86f),
                new Vector3(0f,  0.5f,  0.86f),
                new Vector3(0f,  0.5f, -0.14f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        private Transform CreateFinQuad(string label, Mesh mesh, Material mat, Quaternion localRot)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = localRot;

            var mf = child.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = child.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return child.transform;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / _duration);
            UpdateFins(t);
            if (_age >= _duration)
            {
                if (_finH != null) _finH.gameObject.SetActive(false);
                if (_finV != null) _finV.gameObject.SetActive(false);
                enabled = false;
            }
        }

        private void UpdateFins(float t)
        {
            float punch = Mathf.Sin(Mathf.Clamp01(t * 2.5f) * Mathf.PI * 0.5f);
            float fade = Mathf.Clamp01(1f - t);
            float len = _length * Mathf.Lerp(0.55f, 1.12f, punch);
            float w = _width * Mathf.Lerp(0.35f, 1.0f, fade);

            if (_finH != null) _finH.localScale = new Vector3(1f, w, len);
            if (_finV != null) _finV.localScale = new Vector3(1f, w * 0.92f, len * 0.92f);
        }
    }

    public sealed class BeltWhipSlashEffect : MonoBehaviour
    {
        private LineRenderer _coreLr;
        private LineRenderer _wakeLr;
        private Vector3 _center;
        private Vector3 _forward;
        private Vector3 _right;
        private float _radius;
        private float _duration;
        private float _age;
        private const int Points = 24;

        public void Initialize(Material coreMat, Material wakeMat, Vector3 center, Vector3 forward, Vector3 right, float radius, float duration)
        {
            _center = center;
            _forward = forward;
            _right = right;
            _radius = radius;
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.12f);

            AnimationCurve crescentWidth = new AnimationCurve(
                new Keyframe(0f, 0.05f),
                new Keyframe(0.32f, 0.92f),
                new Keyframe(0.68f, 1.0f),
                new Keyframe(1f, 0.04f));

            _wakeLr = CreateArcLine("WhipWake", wakeMat, 0.22f, crescentWidth, 1);
            _coreLr = CreateArcLine("WhipCore", coreMat, 0.085f, crescentWidth, 2);
            UpdateArc(0.12f);
        }

        private LineRenderer CreateArcLine(string label, Material mat, float width, AnimationCurve curve, int sortingOrder)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var lr = child.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.positionCount = Points;
            lr.widthCurve = curve;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.sortingOrder = sortingOrder;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / _duration);
            UpdateArc(t);
            if (_age >= _duration)
            {
                if (_coreLr != null) _coreLr.enabled = false;
                if (_wakeLr != null) _wakeLr.enabled = false;
                enabled = false;
            }
        }

        private void UpdateArc(float t)
        {
            float sweepEnd = Mathf.Lerp(-45f, 78f, Mathf.Clamp01(t / 0.28f));
            float sweepStart = Mathf.Lerp(-78f, 24f, Mathf.Clamp01((t - 0.18f) / 0.82f));
            float r = _radius * Mathf.Lerp(0.92f, 1.12f, t);
            float fade = Mathf.Pow(1f - t, 1.2f);

            for (int i = 0; i < Points; i++)
            {
                float u = i / (float)(Points - 1);
                float ang = Mathf.Lerp(sweepStart, sweepEnd, u) * Mathf.Deg2Rad;
                Vector3 dir = (_forward * Mathf.Cos(ang) + _right * Mathf.Sin(ang)).normalized;
                Vector3 p = _center + dir * r + Vector3.up * Mathf.Lerp(-0.22f, 0.20f, u);
                if (_wakeLr != null) _wakeLr.SetPosition(i, p);
                if (_coreLr != null) _coreLr.SetPosition(i, p);
            }

            if (_wakeLr != null)
            {
                _wakeLr.widthMultiplier = 0.22f * fade;
                _wakeLr.startColor = new Color(1f, 0.48f, 0.10f, 0.22f * fade);
                _wakeLr.endColor = new Color(1f, 0.68f, 0.22f, 0.85f * fade);
            }
            if (_coreLr != null)
            {
                _coreLr.widthMultiplier = 0.085f * fade;
                _coreLr.startColor = new Color(1f, 0.84f, 0.52f, 0.35f * fade);
                _coreLr.endColor = new Color(1f, 0.94f, 0.78f, 0.96f * fade);
            }
        }
    }

    public sealed class ShockwaveRingEffect : MonoBehaviour
    {
        private LineRenderer _lr;
        private LineRenderer _coreLr;
        private float _maxRadius;
        private float _duration;
        private float _age;
        private const int Segments = 64;

        public void Initialize(Material mat, float maxRadius, float duration)
        {
            _maxRadius = maxRadius;
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.1f);
            _age = 0f;
            if (!_lr) _lr = gameObject.AddComponent<LineRenderer>();
            _lr.sharedMaterial = mat;
            _lr.useWorldSpace = false;
            _lr.loop = true;
            _lr.positionCount = Segments;
            _lr.numCornerVertices = 2;
            _lr.sortingOrder = 1;
            _lr.shadowCastingMode = ShadowCastingMode.Off;
            _lr.receiveShadows = false;
            UpdateRing(0.08f);
        }

        public void AttachInnerCore(Material coreMat)
        {
            if (!_lr || coreMat == null) return;
            if (!_coreLr)
            {
                var child = new GameObject("ShockwaveInnerCore");
                child.transform.SetParent(transform, false);
                _coreLr = child.AddComponent<LineRenderer>();
            }
            _coreLr.sharedMaterial = coreMat;
            _coreLr.useWorldSpace = false;
            _coreLr.loop = true;
            _coreLr.positionCount = Segments;
            _coreLr.numCornerVertices = 2;
            _coreLr.sortingOrder = 2;
            _coreLr.shadowCastingMode = ShadowCastingMode.Off;
            _coreLr.receiveShadows = false;
            UpdateRing(0.08f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (!_lr || _age >= _duration)
            {
                Destroy(gameObject);
                return;
            }
            UpdateRing(Mathf.Clamp01(_age / _duration));
        }

        private void UpdateRing(float t)
        {
            float ease = 1f - Mathf.Pow(1f - t, 3.2f);
            float r = Mathf.Lerp(0.35f, _maxRadius, ease);
            float fade = Mathf.Pow(1f - t, 1.45f);

            float outerW = Mathf.Lerp(0.22f, 0.02f, t);
            _lr.startWidth = outerW;
            _lr.endWidth = outerW;
            Color outerCol = new Color(1f, Mathf.Lerp(0.56f, 0.24f, t), 0.12f, 0.58f * fade);
            _lr.startColor = outerCol;
            _lr.endColor = outerCol;

            if (_coreLr != null)
            {
                float innerW = Mathf.Lerp(0.065f, 0.008f, t);
                _coreLr.startWidth = innerW;
                _coreLr.endWidth = innerW;
                Color innerCol = new Color(1f, 0.84f, 0.58f, 0.72f * fade);
                _coreLr.startColor = innerCol;
                _coreLr.endColor = innerCol;
            }

            float innerR = r * 0.97f;
            for (int i = 0; i < Segments; i++)
            {
                float ang = (i / (float)Segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                _lr.SetPosition(i, new Vector3(c * r, 0f, s * r));
                if (_coreLr != null)
                {
                    _coreLr.SetPosition(i, new Vector3(c * innerR, 0.02f, s * innerR));
                }
            }
        }
    }

    public sealed class WaterPuddleShimmer : MonoBehaviour
    {
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private Vector3 _baseScale;
        private float _phase;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            _baseScale = transform.localScale;
            _phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (_baseScale.sqrMagnitude < 0.0001f) _baseScale = transform.localScale;
            float t = Time.time;
            float waveA = Mathf.Sin(t * 1.9f + _phase);
            float waveB = Mathf.Cos(t * 2.7f + _phase * 1.3f);

            // Subtle breathing ripple in X/Y plane; keep Z=1f untouched so BoxCollider world Y stays constant
            float sx = _baseScale.x * (1f + waveA * 0.014f);
            float sy = _baseScale.y * (1f + waveB * 0.014f);
            transform.localScale = new Vector3(sx, sy, _baseScale.z);

            if (_renderer != null)
            {
                float shimmer = 0.5f + 0.5f * Mathf.Sin(t * 2.4f + _phase);
                Color c = new Color(
                    Mathf.Lerp(0.89f, 0.96f, shimmer),
                    Mathf.Lerp(0.95f, 0.99f, shimmer),
                    1.0f,
                    Mathf.Lerp(0.81f, 0.89f, shimmer));
                _renderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorPropId, c);
                _mpb.SetColor(ColorPropId, c);
                _renderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
