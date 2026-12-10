using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.VFX
{
    /// <summary>
    /// AAA Unity 6 URP 17 Plasma Filament, Soldering Electric Arc &amp; Boss Shield VFX:
    /// - Uses custom HLSL shader HowToVibeCoder/VFX/ElectricArc + seamless vfx_lightning_noise.png:
    ///   razor-thin pure-white electrical filament core (0.008-0.018m effective width) framed by
    ///   controlled electric cyan-blue corona (#2EA8FF -> #38B6FF) with animated plasma crackle.
    /// - Immediate frame-0 geometry build so arcs render crisply in both PlayMode and batchmode captures.
    /// - Realistic needle-thin welding micro-sparks (vfx_spark_streak.png, 0.009-0.016m width,
    ///   deep incandescent orange #FF7822 -> ember red #CC2200 with floor bounce) + delicate curling
    ///   rosin smoke wisps (vfx_smoke_wisp_4x4.png) — zero cartoon yellow triangles.
    /// - Dome-hugging curved Boss Energy Shield perimeter arcs + crisp subtle hex ripple burst.
    /// </summary>
    public sealed class VolumetricLightningVFX : MonoBehaviour
    {
        [Header("Endpoints")]
        public Vector3 StartPoint;
        public Vector3 EndPoint;
        public Transform FollowStart;
        public Transform FollowEnd;
        public Vector3 StartOffset;
        public Vector3 EndOffset;

        [Header("Arc Geometry & Dynamics")]
        public int Segments = 14;
        public float JitterAmplitude = 0.16f;
        public float SnapHz = 26f;
        public float BaseWidth = 0.08f;
        public int ForkCount = 2;
        public float Lifetime = 0.22f;
        public bool LoopContinuous = false;
        public bool EnablePointLight = true;
        public float LightIntensity = 4.2f;
        public float LightRange = 5.5f;

        private bool _hugSphere;
        private Vector3 _hugCenter;
        private float _hugRadius;

        private LineRenderer _mainLine;
        private readonly List<LineRenderer> _forkLines = new List<LineRenderer>();
        private Transform _endContactStar;
        private Light _flashLight;

        private float _age;
        private int _lastSnapStep = -1;
        private Vector3[] _mainPoints;
        private readonly Vector3[] _forkPoints = new Vector3[5];
        private bool _built;

        // Scene builders use the same factories in edit mode; their baked renderers must not
        // lose their materials when a Play Mode session ends.
        private static readonly LightningMaterialCache EditorMaterials = new LightningMaterialCache();
        private static LightningMaterialCache SharedMaterials =>
            Application.isPlaying ? LightningResourceOwner.GetCache() : EditorMaterials;

        private static readonly int NoiseMapPropId = Shader.PropertyToID("_NoiseMap");
        private static readonly int CoreColorPropId = Shader.PropertyToID("_CoreColor");
        private static readonly int CoronaColorPropId = Shader.PropertyToID("_CoronaColor");
        private static readonly int CoreIntensityPropId = Shader.PropertyToID("_CoreIntensity");
        private static readonly int CoronaIntensityPropId = Shader.PropertyToID("_CoronaIntensity");
        private static readonly int CoreWidthPropId = Shader.PropertyToID("_CoreWidth");
        private static readonly int CoronaWidthPropId = Shader.PropertyToID("_CoronaWidth");
        private static readonly int NoiseScalePropId = Shader.PropertyToID("_NoiseScale");
        private static readonly int DisplacementPropId = Shader.PropertyToID("_DisplacementAmount");
        private static readonly int ScrollSpeedPropId = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int FlickerRatePropId = Shader.PropertyToID("_FlickerRate");
        private static readonly int EndTaperPropId = Shader.PropertyToID("_EndTaper");
        private static readonly int CrackleStrengthPropId = Shader.PropertyToID("_CrackleStrength");
        private static readonly int EndpointFlarePropId = Shader.PropertyToID("_EndpointFlare");
        private static readonly int SoftParticleFadePropId = Shader.PropertyToID("_SoftParticleFade");

        private static void EnsureMaterials()
        {
            var cache = SharedMaterials;
            if (cache.LightningNoiseTex == null)
            {
                cache.LightningNoiseTex = cache.LoadTexture("vfx_lightning_noise.png");
                if (cache.LightningNoiseTex != null)
                {
                    cache.LightningNoiseTex.wrapMode = TextureWrapMode.Repeat;
                    cache.LightningNoiseTex.filterMode = FilterMode.Bilinear;
                }
            }

            if (cache.SparkStreakTex == null)
            {
                cache.SparkStreakTex = cache.LoadTexture("vfx_spark_streak.png")
                    ?? cache.OwnTexture(CreateNeedleSparkFallback(128, 32));
            }

            if (cache.SmokeWispTex == null)
            {
                cache.SmokeWispTex = cache.LoadTexture("vfx_smoke_wisp_4x4.png");
                cache.RosinHasAtlas = cache.SmokeWispTex != null;
            }

            if (cache.ImpactStarTex == null)
            {
                cache.ImpactStarTex = cache.OwnTexture(CreateCrispCyanFlashTexture(128));
            }

            if (cache.BeamFallbackTex == null)
            {
                cache.BeamFallbackTex = cache.OwnTexture(CreateBeamFallbackTexture(64, 32));
            }

            if (cache.MainArcMat == null)
            {
                cache.MainArcMat = CreateElectricArcShaderMat(cache,
                    coreIntensity: 4.8f,
                    coronaIntensity: 1.65f,
                    coreWidth: 0.12f,
                    coronaWidth: 0.32f,
                    displacement: 0.24f,
                    endTaper: 0.09f,
                    endpointFlare: 0.65f,
                    renderQueue: 3085);
            }

            if (cache.ForkArcMat == null)
            {
                cache.ForkArcMat = CreateElectricArcShaderMat(cache,
                    coreIntensity: 3.4f,
                    coronaIntensity: 1.15f,
                    coreWidth: 0.09f,
                    coronaWidth: 0.30f,
                    displacement: 0.30f,
                    endTaper: 0.14f,
                    endpointFlare: 0.18f,
                    renderQueue: 3080);
            }

            if (cache.ImpactStarMat == null)
            {
                // Tight bright cyan-white contact flash star (matches reference beam impact star)
                cache.ImpactStarMat = CreateAdditiveMat(new Color(0.55f * 4.4f, 0.90f * 4.4f, 1.0f * 4.4f, 1.0f), cache.ImpactStarTex, 3092);
            }

            if (cache.WeldingSparkMat == null)
            {
                // ACES-calibrated fiery HDR incandescent welding needles (#FF8C2A -> #FF5410, zero acid-yellow)
                cache.WeldingSparkMat = CreateAdditiveMat(new Color(5.2f, 2.25f, 0.52f, 1.0f), cache.SparkStreakTex, 3088);
            }

            if (cache.CyanSparkMat == null)
            {
                // Crisp electric-cyan plasma micro-sparks for Boss shield & water arcs
                cache.CyanSparkMat = CreateAdditiveMat(new Color(0.32f * 4.2f, 0.84f * 4.2f, 1.0f * 4.2f, 1.0f), cache.SparkStreakTex, 3088);
            }

            if (cache.RosinWispMat == null)
            {
                cache.RosinWispMat = CreateAlphaSmokeMat(new Color(0.84f, 0.87f, 0.92f, 0.78f), cache.SmokeWispTex ?? cache.ImpactStarTex, 3025);
            }

            if (cache.RippleMat == null)
            {
                cache.RippleMat = CreateAdditiveMat(new Color(0.22f * 2.8f, 0.78f * 2.8f, 1.0f * 2.8f, 0.85f), cache.BeamFallbackTex, 3075);
            }
        }

        private static Material CreateElectricArcShaderMat(
            LightningMaterialCache cache,
            float coreIntensity,
            float coronaIntensity,
            float coreWidth,
            float coronaWidth,
            float displacement,
            float endTaper,
            float endpointFlare,
            int renderQueue)
        {
            Shader arcShader = Shader.Find("HowToVibeCoder/VFX/ElectricArc");
            if (arcShader != null && arcShader.isSupported)
            {
                var mat = new Material(arcShader);
                mat.name = "VFX_ElectricArc_Shared";
                if (cache.LightningNoiseTex != null && mat.HasProperty(NoiseMapPropId))
                {
                    mat.SetTexture(NoiseMapPropId, cache.LightningNoiseTex);
                }
                if (mat.HasProperty(CoreColorPropId)) mat.SetColor(CoreColorPropId, new Color(0.97f, 0.99f, 1.0f, 1f));
                if (mat.HasProperty(CoronaColorPropId)) mat.SetColor(CoronaColorPropId, new Color(0.14f, 0.68f, 1.0f, 1f));
                if (mat.HasProperty(CoreIntensityPropId)) mat.SetFloat(CoreIntensityPropId, coreIntensity);
                if (mat.HasProperty(CoronaIntensityPropId)) mat.SetFloat(CoronaIntensityPropId, coronaIntensity);
                if (mat.HasProperty(CoreWidthPropId)) mat.SetFloat(CoreWidthPropId, coreWidth);
                if (mat.HasProperty(CoronaWidthPropId)) mat.SetFloat(CoronaWidthPropId, coronaWidth);
                if (mat.HasProperty(NoiseScalePropId)) mat.SetFloat(NoiseScalePropId, 3.2f);
                if (mat.HasProperty(DisplacementPropId)) mat.SetFloat(DisplacementPropId, displacement);
                if (mat.HasProperty(ScrollSpeedPropId)) mat.SetFloat(ScrollSpeedPropId, 7.5f);
                if (mat.HasProperty(FlickerRatePropId)) mat.SetFloat(FlickerRatePropId, 26f);
                if (mat.HasProperty(EndTaperPropId)) mat.SetFloat(EndTaperPropId, endTaper);
                if (mat.HasProperty(CrackleStrengthPropId)) mat.SetFloat(CrackleStrengthPropId, 0.55f);
                if (mat.HasProperty(EndpointFlarePropId)) mat.SetFloat(EndpointFlarePropId, endpointFlare);
                if (mat.HasProperty(SoftParticleFadePropId)) mat.SetFloat(SoftParticleFadePropId, 0.12f);
                mat.renderQueue = renderQueue;
                return mat;
            }

            return CreateAdditiveMat(new Color(coreIntensity, coreIntensity, coreIntensity, 0.95f), cache.BeamFallbackTex, renderQueue);
        }

        private static Material CreateAdditiveMat(Color hdrColor, Texture2D tex, int renderQueue)
        {
            var mat = RuntimeModelLoader.CreateAdditiveHdrMaterial(hdrColor);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            AssignTex(mat, tex);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static Material CreateAlphaSmokeMat(Color baseColor, Texture2D tex, int renderQueue)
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
            AssignTex(mat, tex);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static void AssignTex(Material mat, Texture2D tex)
        {
            if (mat == null || tex == null) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }

        private static Texture2D CreateBeamFallbackTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float midY = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs(y - midY) / Mathf.Max(1f, midY);
                float core = Mathf.Exp(-Mathf.Pow(ny / 0.16f, 2.2f));
                float halo = Mathf.Exp(-Mathf.Pow(ny / 0.40f, 1.7f)) * 0.34f;
                float cross = Mathf.Clamp01(core + halo);
                Color filament = Color.Lerp(new Color(0.14f, 0.68f, 1f), Color.white, core);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float endTaper = Mathf.SmoothStep(0f, 1f, Mathf.Min(nx, 1f - nx) * 8f);
                    filament.a = cross * endTaper;
                    tex.SetPixel(x, y, filament);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateCrispCyanFlashTexture(int size)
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
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float inv = Mathf.Clamp01(1f - d);
                    float core = Mathf.Exp(-d * d * 24f);
                    float halo = Mathf.Pow(inv, 3.2f) * 0.55f;
                    float horizSpike = Mathf.Exp(-Mathf.Abs(dy) * 18f) * Mathf.Pow(inv, 1.35f) * 0.72f;
                    float diagSpike = Mathf.Exp(-Mathf.Abs(dx + dy) * 16f) * Mathf.Pow(inv, 2.2f) * 0.35f;
                    float a = Mathf.Clamp01(core + halo + horizSpike + diagSpike);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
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
            float midY = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs(y - midY) / Mathf.Max(1f, midY);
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

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            EnsureMaterials();
            BuildRenderers();
        }

        private void Start()
        {
            EnsureBuilt();
            if (_lastSnapStep < 0)
            {
                RefreshImmediate();
            }
        }

        /// <summary>
        /// Immediately constructs renderers and populates bolt vertices on frame 0
        /// (ensures crisp visibility in both PlayMode and headless batchmode captures).
        /// </summary>
        public void RefreshImmediate()
        {
            EnsureBuilt();
            Vector3 a = FollowStart != null ? FollowStart.TransformPoint(StartOffset) : StartPoint;
            Vector3 b = FollowEnd != null ? FollowEnd.TransformPoint(EndOffset) : EndPoint;
            _lastSnapStep = Mathf.FloorToInt(Time.time * Mathf.Max(1f, SnapHz));
            RebuildBoltGeometry(a, b, _lastSnapStep + 17);
            UpdateWidthAndLight(a, b, 1f);
        }

        private float GetEffectiveRibbonWidth()
        {
            // Keep the ribbon narrow; the material separates the white filament from its cyan corona.
            return Mathf.Clamp(BaseWidth * 0.52f, 0.026f, 0.048f);
        }

        private void BuildRenderers()
        {
            float ribbonW = GetEffectiveRibbonWidth();
            _mainLine = CreateArcLine("Arc_FilamentMain", SharedMaterials.MainArcMat, ribbonW, 2);

            _forkLines.Clear();
            int forks = Mathf.Clamp(ForkCount, 0, 4);
            for (int i = 0; i < forks; i++)
            {
                _forkLines.Add(CreateArcLine($"Arc_MicroFork_{i}", SharedMaterials.ForkArcMat, ribbonW * 0.52f, 1));
            }

            // Crisp pinpoint cyan-white impact star at the contact end (matches reference)
            if (!LoopContinuous && BaseWidth >= 0.04f && !_hugSphere)
            {
                _endContactStar = CreateImpactStarNode("Arc_ContactFlashStar", Mathf.Clamp(BaseWidth * 3.8f, 0.22f, 0.34f));
            }

            if (EnablePointLight)
            {
                _flashLight = GetOrCreateRendererNode<Light>("Arc_PointLight");
                _flashLight.type = LightType.Point;
                _flashLight.color = new Color(0.28f, 0.78f, 1.0f);
                _flashLight.range = LightRange;
                _flashLight.intensity = LightIntensity;
                _flashLight.shadows = LightShadows.None;
            }
        }

        // Scene builders can already have baked these children before the runtime fields are populated.
        private T GetOrCreateRendererNode<T>(string childName) where T : Component
        {
            var child = transform.Find(childName);
            if (child == null)
            {
                child = new GameObject(childName).transform;
                child.SetParent(transform, false);
            }
            return child.TryGetComponent<T>(out var component) ? component : child.gameObject.AddComponent<T>();
        }

        private Transform CreateImpactStarNode(string childName, float size)
        {
            var ps = GetOrCreateRendererNode<ParticleSystem>(childName);
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = SharedMaterials.ImpactStarMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            var m = ps.main;
            m.loop = true;
            m.prewarm = true;
            m.startLifetime = 0.08f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.80f, size * 1.18f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            m.startColor = new Color(0.85f, 0.96f, 1f, 0.95f);
            m.maxParticles = 2;

            var em = ps.emission;
            em.rateOverTime = 20f;
            var sh = ps.shape;
            sh.enabled = false;
            ps.Play(false);
            return ps.transform;
        }

        private LineRenderer CreateArcLine(string childName, Material mat, float width, int sortingOrder)
        {
            var lr = GetOrCreateRendererNode<LineRenderer>(childName);
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.startWidth = width;
            lr.endWidth = width * 0.75f;
            lr.sortingOrder = sortingOrder;
            lr.alignment = LineAlignment.View;
            return lr;
        }

        private void Update()
        {
            EnsureBuilt();

            _age += Time.deltaTime;
            if (!LoopContinuous && (!float.IsFinite(Lifetime) || _age >= Lifetime))
            {
                Destroy(gameObject);
                return;
            }

            Vector3 a = FollowStart != null ? FollowStart.TransformPoint(StartOffset) : StartPoint;
            Vector3 b = FollowEnd != null ? FollowEnd.TransformPoint(EndOffset) : EndPoint;

            int snapStep = Mathf.FloorToInt(Time.time * Mathf.Max(1f, SnapHz));
            if (snapStep != _lastSnapStep)
            {
                _lastSnapStep = snapStep;
                RebuildBoltGeometry(a, b, snapStep);
            }

            float crackle = 0.84f + 0.16f * Mathf.Sin(Time.time * 62f + GetInstanceID() * 0.13f);
            float fade = LoopContinuous
                ? crackle
                : Mathf.Pow(Mathf.Clamp01(1f - _age / Mathf.Max(0.01f, Lifetime)), 0.8f) * crackle;
            UpdateWidthAndLight(a, b, fade);
        }

        private void RebuildBoltGeometry(Vector3 a, Vector3 b, int seed)
        {
            EnsureBuilt();
            int count = Mathf.Clamp(Segments, 6, 48) + 1;
            if (_mainPoints == null || _mainPoints.Length != count)
            {
                _mainPoints = new Vector3[count];
            }

            Vector3 delta = b - a;
            float dist = Mathf.Max(0.02f, delta.magnitude);
            Vector3 dir = delta / dist;
            Vector3 orthoA = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 orthoB = Vector3.Cross(dir, orthoA).normalized;

            var rng = new System.Random(seed * 73856093 ^ GetInstanceID());

            float macroScale = JitterAmplitude * Mathf.Clamp(dist * 0.14f, 0.025f, 0.45f);
            float macroX = ((float)rng.NextDouble() * 2f - 1f) * macroScale;
            float macroY = ((float)rng.NextDouble() * 2f - 1f) * macroScale;
            float prevX = 0f;
            float prevY = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 p = Vector3.Lerp(a, b, t);

                // Project interior vertices onto the shield sphere perimeter so arcs hug the shell cleanly
                if (_hugSphere && _hugRadius > 0.25f)
                {
                    Vector3 fromCenter = p - _hugCenter;
                    if (fromCenter.sqrMagnitude > 0.0001f)
                    {
                        p = _hugCenter + fromCenter.normalized * _hugRadius;
                    }
                }

                if (i > 0 && i < count - 1)
                {
                    float envelope = Mathf.Sin(t * Mathf.PI);
                    float scale = JitterAmplitude * Mathf.Clamp(dist * 0.22f, 0.03f, 0.65f) * envelope;
                    float rx = Mathf.Lerp(prevX, ((float)rng.NextDouble() * 2f - 1f) * scale, 0.76f);
                    float ry = Mathf.Lerp(prevY, ((float)rng.NextDouble() * 2f - 1f) * scale, 0.76f);
                    prevX = rx;
                    prevY = ry;
                    p += orthoA * (rx + macroX * envelope) + orthoB * (ry + macroY * envelope);

                    if (_hugSphere && _hugRadius > 0.25f)
                    {
                        Vector3 outward = p - _hugCenter;
                        if (outward.sqrMagnitude > 0.0001f)
                        {
                            p = _hugCenter + outward.normalized * (_hugRadius + ((float)rng.NextDouble() - 0.5f) * 0.08f);
                        }
                    }
                }
                _mainPoints[i] = p;
            }

            ApplyPoints(_mainLine, _mainPoints);

            for (int f = 0; f < _forkLines.Count; f++)
            {
                var fork = _forkLines[f];
                int branchStartIdx = rng.Next(2, Mathf.Max(3, count - 2));
                Vector3 origin = _mainPoints[branchStartIdx];
                Vector3 forkDir = (dir * 0.72f
                    + orthoA * ((float)rng.NextDouble() * 1.45f - 0.725f)
                    + orthoB * ((float)rng.NextDouble() * 1.45f - 0.725f)).normalized;
                float forkLen = dist * (0.18f + (float)rng.NextDouble() * 0.22f);

                for (int k = 0; k < _forkPoints.Length; k++)
                {
                    float ft = k / (float)(_forkPoints.Length - 1);
                    Vector3 fp = origin + forkDir * (forkLen * ft);
                    if (k > 0)
                    {
                        float j = JitterAmplitude * 0.35f * Mathf.Clamp(dist * 0.32f, 0.03f, 0.55f) * ft;
                        fp += orthoA * (((float)rng.NextDouble() * 2f - 1f) * j)
                            + orthoB * (((float)rng.NextDouble() * 2f - 1f) * j);
                        if (_hugSphere && _hugRadius > 0.25f)
                        {
                            Vector3 outDir = fp - _hugCenter;
                            if (outDir.sqrMagnitude > 0.0001f) fp = _hugCenter + outDir.normalized * (_hugRadius + 0.03f);
                        }
                    }
                    _forkPoints[k] = fp;
                }
                ApplyPoints(fork, _forkPoints);
            }

            if (_endContactStar != null) _endContactStar.position = b;
        }

        private static void ApplyPoints(LineRenderer lr, Vector3[] pts)
        {
            if (lr == null) return;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
        }

        private void UpdateWidthAndLight(Vector3 a, Vector3 b, float fade)
        {
            float clampedFade = Mathf.Clamp01(fade);
            // Fade brightness before the main filament becomes thinner than a pixel.
            float ribbonW = GetEffectiveRibbonWidth() * Mathf.Lerp(0.65f, 1f, clampedFade);
            Color mainCol = new Color(1f, 1f, 1f, clampedFade);
            Color forkCol = new Color(0.82f, 0.96f, 1f, 0.85f * clampedFade);

            if (_mainLine != null)
            {
                _mainLine.startWidth = ribbonW;
                _mainLine.endWidth = ribbonW * 0.82f;
                _mainLine.startColor = mainCol;
                _mainLine.endColor = mainCol;
            }

            for (int i = 0; i < _forkLines.Count; i++)
            {
                var fork = _forkLines[i];
                if (fork == null) continue;
                fork.startWidth = ribbonW * 0.46f;
                fork.endWidth = ribbonW * 0.08f;
                fork.startColor = forkCol;
                fork.endColor = new Color(0.32f, 0.82f, 1f, 0.15f * clampedFade);
            }

            if (_endContactStar != null)
            {
                _endContactStar.position = b;
                _endContactStar.localScale = Vector3.one * Mathf.Max(0.05f, clampedFade);
            }

            if (_flashLight != null)
            {
                _flashLight.transform.position = Vector3.Lerp(a, b, 0.72f);
                _flashLight.intensity = LightIntensity * clampedFade;
            }
        }

        /// <summary>
        /// Spawns a razor-thin jagged cyan-white plasma filament (VFX_ElectricArc.shader)
        /// with delicate micro-forks, pinpoint cyan impact star, needle-thin incandescent welding sparks,
        /// and curling rosin smoke wisp.
        /// </summary>
        public static VolumetricLightningVFX SpawnArc(Vector3 start, Vector3 end, float lifetime = 0.22f, float width = 0.14f, int forks = 3)
        {
            return SpawnArcInternal(start, end, lifetime, width, forks, spawnWeldingSparks: width >= 0.04f, hugSphere: false, hugCenter: Vector3.zero, hugRadius: 0f);
        }

        private static VolumetricLightningVFX SpawnArcInternal(
            Vector3 start,
            Vector3 end,
            float lifetime,
            float width,
            int forks,
            bool spawnWeldingSparks,
            bool hugSphere,
            Vector3 hugCenter,
            float hugRadius,
            bool enableLight = true)
        {
            EnsureMaterials();
            var go = new GameObject("VolumetricLightningArc");
            var vfx = go.AddComponent<VolumetricLightningVFX>();
            vfx.StartPoint = start;
            vfx.EndPoint = end;
            vfx.Lifetime = lifetime;
            vfx.BaseWidth = width;
            vfx.ForkCount = Mathf.Clamp(forks, 0, 3);
            vfx.JitterAmplitude = hugSphere ? 0.13f : 0.088f;
            vfx.SnapHz = 26f;
            vfx.LoopContinuous = false;
            vfx.EnablePointLight = enableLight;
            vfx.LightIntensity = Mathf.Clamp(width * 36f, 2.8f, 5.5f);
            vfx.LightRange = Mathf.Clamp(width * 42f, 4.0f, 6.8f);
            vfx._hugSphere = hugSphere;
            vfx._hugCenter = hugCenter;
            vfx._hugRadius = hugRadius;
            vfx.RefreshImmediate();

            if (spawnWeldingSparks)
            {
                Vector3 backDir = (start - end).sqrMagnitude > 0.0001f ? (start - end).normalized : Vector3.up;
                SpawnWeldingMicroSparks(end, backDir, 32, cyanPlasma: false);
                SpawnRosinSmokeWisp(end, backDir);
            }
            return vfx;
        }

        // The hand tool needs a millimetre-scale fork, not a world arc with a flash and point light.
        internal static SolderArcSpark CreateSolderContactArc(Transform tip, Material sparkMaterial)
        {
            var go = new GameObject("SolderContactArc");
            go.SetActive(false);
            go.layer = tip.gameObject.layer;
            go.transform.SetParent(tip, false);
            var arc = go.AddComponent<SolderArcSpark>();
            arc.Initialize(sparkMaterial);
            return arc;
        }

        public static VolumetricLightningVFX AttachContinuousArc(
            Transform parent,
            Vector3 localStart,
            Vector3 localEnd,
            float width = 0.09f,
            int forks = 2,
            bool enableLight = true,
            float jitter = 0.22f)
        {
            if (parent == null) return null;
            EnsureMaterials();
            var go = new GameObject("ContinuousLightningArc");
            go.transform.SetParent(parent, false);
            var vfx = go.AddComponent<VolumetricLightningVFX>();
            vfx.FollowStart = parent;
            vfx.FollowEnd = parent;
            vfx.StartOffset = localStart;
            vfx.EndOffset = localEnd;
            vfx.BaseWidth = width;
            vfx.ForkCount = Mathf.Clamp(forks, 0, 2);
            vfx.JitterAmplitude = Mathf.Min(jitter, 0.22f);
            vfx.SnapHz = 24f;
            vfx.EnablePointLight = enableLight;
            vfx.LightIntensity = Mathf.Clamp(width * 32f, 1.4f, 4.2f);
            vfx.LightRange = Mathf.Clamp(width * 45f, 2.4f, 5.5f);
            vfx.LoopContinuous = true;
            vfx.RefreshImmediate();
            return vfx;
        }

        public static void SpawnElectrifiedPuddleBurst(Vector3 center, float radius = 1.85f, float duration = 0.45f)
        {
            EnsureMaterials();
            for (int i = 0; i < 5; i++)
            {
                float ang0 = i * (Mathf.PI * 2f / 5f) + UnityEngine.Random.Range(-0.25f, 0.25f);
                float ang1 = ang0 + UnityEngine.Random.Range(1.1f, 2.1f);
                Vector3 a = center + new Vector3(Mathf.Cos(ang0) * radius * 0.86f, 0.08f, Mathf.Sin(ang0) * radius * 0.86f);
                Vector3 b = center + new Vector3(Mathf.Cos(ang1) * radius * 0.86f, 0.14f, Mathf.Sin(ang1) * radius * 0.86f);
                SpawnArcInternal(a, b, duration, 0.068f, 2, spawnWeldingSparks: false, hugSphere: false, hugCenter: Vector3.zero, hugRadius: 0f, enableLight: i == 0);
            }
            SpawnShieldRippleRing(center + Vector3.up * 0.10f, radius * 1.05f, duration * 0.85f);
            SpawnWeldingMicroSparks(center + Vector3.up * 0.12f, Vector3.up, 20, cyanPlasma: true);
        }

        /// <summary>
        /// Boss Energy Shield perimeter crackle:
        /// thin crisp dome-hugging electric filaments around the shield perimeter (never blocking the Boss!)
        /// + subtle cyan hex-harmonic ripple ring + tiny sharp cyan plasma micro-sparks.
        /// </summary>
        public static void SpawnBossShieldArcs(Vector3 bossCenter, float radius = 1.65f)
        {
            EnsureMaterials();
            float shellR = Mathf.Max(radius, 1.95f);
            for (int i = 0; i < 5; i++)
            {
                float yawA = i * (Mathf.PI * 2f / 5f) + UnityEngine.Random.Range(-0.35f, 0.35f);
                float elevA = UnityEngine.Random.Range(-0.35f, 0.55f);
                Vector3 dirA = new Vector3(Mathf.Cos(yawA) * Mathf.Cos(elevA), Mathf.Sin(elevA), Mathf.Sin(yawA) * Mathf.Cos(elevA)).normalized;

                float yawB = yawA + UnityEngine.Random.Range(0.55f, 1.05f);
                float elevB = Mathf.Clamp(elevA + UnityEngine.Random.Range(-0.45f, 0.45f), -0.45f, 0.72f);
                Vector3 dirB = new Vector3(Mathf.Cos(yawB) * Mathf.Cos(elevB), Mathf.Sin(elevB), Mathf.Sin(yawB) * Mathf.Cos(elevB)).normalized;

                Vector3 a = bossCenter + dirA * shellR;
                Vector3 b = bossCenter + dirB * shellR;
                a.y = Mathf.Max(0.28f, a.y);
                b.y = Mathf.Max(0.28f, b.y);

                var arc = SpawnArcInternal(a, b, 0.26f, 0.058f, 2, spawnWeldingSparks: false, hugSphere: true, hugCenter: bossCenter, hugRadius: shellR, enableLight: i == 0);
                if (arc._flashLight != null)
                {
                    arc.LightIntensity = 4.8f;
                    arc._flashLight.intensity = arc.LightIntensity;
                    arc._flashLight.range = 7.2f;
                }
            }

            SpawnShieldRippleRing(bossCenter, shellR * 1.08f, 0.32f);
            SpawnWeldingMicroSparks(bossCenter + Vector3.up * 0.25f, Vector3.up, 16, cyanPlasma: true);
        }

        private static void SpawnShieldRippleRing(Vector3 center, float maxRadius, float duration)
        {
            var go = new GameObject("ShieldRippleBurst");
            go.transform.position = center;
            var ripple = go.AddComponent<ShieldRippleBurstEffect>();
            ripple.Initialize(SharedMaterials.RippleMat, SharedMaterials.MainArcMat, maxRadius, duration);
        }

        private static void SpawnWeldingMicroSparks(Vector3 pos, Vector3 normal, int count, bool cyanPlasma)
        {
            var go = new GameObject(cyanPlasma ? "PlasmaMicroSparks" : "WeldingMicroSparks");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = cyanPlasma ? SharedMaterials.CyanSparkMat : SharedMaterials.WeldingSparkMat;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.45f;
            rend.velocityScale = 0.038f;
            rend.maxParticleSize = 0.35f;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            var m = ps.main;
            m.duration = 0.55f;
            m.loop = false;
            m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            if (Application.isPlaying) m.stopAction = ParticleSystemStopAction.Destroy;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(4.6f, 12.2f);
            // Razor-thin 0.012-0.020m welding spark needles — crisp visible streaks, ZERO fat triangles!
            m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.020f);
            m.gravityModifier = cyanPlasma ? 0.95f : 1.75f;
            m.startColor = cyanPlasma
                ? new ParticleSystem.MinMaxGradient(new Color(0.90f, 0.98f, 1f, 1f), new Color(0.28f, 0.84f, 1f, 1f))
                : new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.66f, 1f), new Color(1f, 0.52f, 0.14f, 1f));

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 14, 42)) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = cyanPlasma ? 72f : 48f;
            sh.radius = 0.03f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                cyanPlasma
                    ? new[] { new GradientColorKey(new Color(0.95f, 0.99f, 1f), 0f), new GradientColorKey(new Color(0.22f, 0.78f, 1f), 0.55f), new GradientColorKey(new Color(0.08f, 0.34f, 0.88f), 1f) }
                    : new[] { new GradientColorKey(new Color(1f, 0.86f, 0.56f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.42f), new GradientColorKey(new Color(0.76f, 0.10f, 0.01f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.92f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var floorCol = ps.collision;
            floorCol.enabled = true;
            floorCol.type = ParticleSystemCollisionType.World;
            floorCol.mode = ParticleSystemCollisionMode.Collision3D;
            floorCol.quality = ParticleSystemCollisionQuality.Low;
            floorCol.bounce = 0.46f;
            floorCol.dampen = 0.24f;
            floorCol.lifetimeLoss = 0.12f;
            floorCol.radiusScale = 0.2f;

            ps.Play(false);
        }

        private static void SpawnRosinSmokeWisp(Vector3 pos, Vector3 normal)
        {
            var go = new GameObject("SolderingRosinSmokeWisp");
            go.transform.position = pos + normal * 0.03f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = SharedMaterials.RosinWispMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            var m = ps.main;
            m.duration = 1.05f;
            m.loop = false;
            m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            if (Application.isPlaying) m.stopAction = ParticleSystemStopAction.Destroy;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.08f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.78f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            m.gravityModifier = -0.24f;
            m.startColor = new Color(0.88f, 0.91f, 0.96f, 0.56f);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 22f;
            sh.radius = 0.03f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            if (SharedMaterials.RosinHasAtlas)
            {
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 4;
                sheet.numTilesY = 4;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.25f);
            }

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 1.4f;
            noise.scrollSpeed = 0.5f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(1f, 1.85f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.90f, 0.94f, 0.98f), 0f), new GradientColorKey(new Color(0.64f, 0.68f, 0.74f), 1f) },
                new[] { new GradientAlphaKey(0.18f, 0f), new GradientAlphaKey(0.56f, 0.14f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ps.Play(false);
        }
    }

    [DefaultExecutionOrder(1001)] // Read the final first-person wall-avoidance pose.
    internal sealed class SolderArcSpark : MonoBehaviour
    {
        private Camera _view;
        private LineRenderer _spine, _fork;
        private float _started;

        internal void Initialize(Material material)
        {
            _view = GetComponentInParent<Camera>(true);
            Vector3 joint = new Vector3(.012f, .004f, 0f);
            _spine = MakeFilament(gameObject, material, .0024f, new[] {
                Vector3.zero, joint, new Vector3(.019f, .001f, 0f), new Vector3(.034f, .009f, 0f)
            });
            var fork = new GameObject("Fork");
            fork.layer = gameObject.layer;
            fork.transform.SetParent(transform, false);
            _fork = MakeFilament(fork, material, .0016f, new[] {
                joint, new Vector3(.017f, -.004f, 0f), new Vector3(.026f, -.008f, 0f)
            });
            // The particle streak has transparent ends; keep the two filaments joined at the kink.
            var maps = new MaterialPropertyBlock();
            maps.SetTexture("_BaseMap", Texture2D.whiteTexture);
            maps.SetTexture("_MainTex", Texture2D.whiteTexture);
            _spine.SetPropertyBlock(maps);
            _fork.SetPropertyBlock(maps);
        }

        private static LineRenderer MakeFilament(GameObject node, Material material, float width, Vector3[] points)
        {
            var line = node.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.startWidth = width;
            line.endWidth = width * .18f;
            line.startColor = new Color(1f, .94f, .76f);
            line.endColor = new Color(1f, .46f, .16f, .75f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void OnEnable() => _started = Time.time;

        internal static bool ClearsReticle(Vector3 tip, float extent)
        {
            float radius = .045f * tip.z + extent;
            return tip.z > 0f && tip.x * tip.x + tip.y * tip.y > radius * radius;
        }

        private void LateUpdate()
        {
            float pulse = (Time.time - _started) * 8f;
            Vector3 tip = _view ? _view.transform.InverseTransformPoint(transform.position) : Vector3.zero;
            // Reserve a cone around the sight even when wall avoidance swings the tool inward.
            bool visible = ClearsReticle(tip, .002f) && pulse % 1f < .40f;
            _spine.enabled = _fork.enabled = visible;
            if (!visible) return;

            var view = _view.transform;
            Vector3 outward = (view.right * tip.x + view.up * tip.y).normalized;
            Quaternion facing = Quaternion.LookRotation(view.forward, Vector3.Cross(view.forward, outward));
            float beat = Mathf.Floor(pulse);
            transform.rotation = facing * Quaternion.Euler(0f, 0f, 28f * Mathf.Sin(beat * 2.4f));
            transform.localScale = Vector3.one * (.91f + .19f * Mathf.Cos(beat * 1.7f));
        }
    }

    [System.Serializable]
    internal sealed class LightningMaterialCache
    {
        public Material MainArcMat;
        public Material ForkArcMat;
        public Material ImpactStarMat;
        public Material WeldingSparkMat;
        public Material CyanSparkMat;
        public Material RosinWispMat;
        public Material RippleMat;
        public Texture2D LightningNoiseTex;
        public Texture2D SparkStreakTex;
        public Texture2D SmokeWispTex;
        public Texture2D ImpactStarTex;
        public Texture2D BeamFallbackTex;
        public bool RosinHasAtlas;

        [SerializeField] private List<Texture2D> _ownedTextures = new List<Texture2D>();

        internal Texture2D LoadTexture(string name)
        {
            var texture = CombatJuiceVFX.LoadVfxTexture(name, out bool owned);
            return owned ? OwnTexture(texture) : texture;
        }

        internal Texture2D OwnTexture(Texture2D texture)
        {
            _ownedTextures.Add(texture);
            return texture;
        }

        internal void Release()
        {
            CombatJuiceVFX.SafeDestroy(MainArcMat);
            CombatJuiceVFX.SafeDestroy(ForkArcMat);
            CombatJuiceVFX.SafeDestroy(ImpactStarMat);
            CombatJuiceVFX.SafeDestroy(WeldingSparkMat);
            CombatJuiceVFX.SafeDestroy(CyanSparkMat);
            CombatJuiceVFX.SafeDestroy(RosinWispMat);
            CombatJuiceVFX.SafeDestroy(RippleMat);
            foreach (var texture in _ownedTextures) CombatJuiceVFX.SafeDestroy(texture);
            _ownedTextures.Clear();
        }
    }

    // Sparks, smoke and ripples can outlive their arc. Keep their shared native resources
    // until the play session ends, not until any one effect or gameplay scene is destroyed.
    internal sealed class LightningResourceOwner : MonoBehaviour
    {
        private static LightningResourceOwner _instance;
        [SerializeField] private LightningMaterialCache _cache = new LightningMaterialCache();

        internal static LightningMaterialCache GetCache()
        {
            if (_instance != null) return _instance._cache;
            // A script reload resets statics but preserves the owner and its serialized cache.
            _instance = Object.FindFirstObjectByType<LightningResourceOwner>();
            if (_instance == null)
            {
                var root = new GameObject("Lightning VFX Resources");
                DontDestroyOnLoad(root);
                _instance = root.AddComponent<LightningResourceOwner>();
            }
            return _instance._cache;
        }

        private void OnDestroy()
        {
            _cache.Release();
            if (_instance == this) _instance = null;
        }
    }

    public sealed class ShieldRippleBurstEffect : MonoBehaviour
    {
        private LineRenderer _outerRing;
        private LineRenderer _innerCoreRing;
        private float _maxRadius;
        private float _duration;
        private float _age;
        private const int Segments = 30;

        public void Initialize(Material outerMat, Material coreMat, float maxRadius, float duration)
        {
            _maxRadius = Mathf.Max(0.5f, maxRadius);
            _duration = CombatJuiceVFX.FiniteDuration(duration, 0.12f);
            _age = 0f;

            transform.rotation = Quaternion.Euler(
                UnityEngine.Random.Range(-28f, 28f),
                UnityEngine.Random.Range(0f, 360f),
                UnityEngine.Random.Range(-28f, 28f));

            if (_outerRing == null) _outerRing = CreateRing("ShieldRipple_Outer", 1);
            if (_innerCoreRing == null) _innerCoreRing = CreateRing("ShieldRipple_Core", 2);
            _outerRing.sharedMaterial = outerMat;
            _innerCoreRing.sharedMaterial = coreMat;
            UpdateRings(0.15f);
        }

        private LineRenderer CreateRing(string label, int sortingOrder)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var lr = child.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.textureMode = LineTextureMode.Stretch;
            lr.loop = true;
            lr.positionCount = Segments;
            lr.numCornerVertices = 2;
            lr.sortingOrder = sortingOrder;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _duration)
            {
                Destroy(gameObject);
                return;
            }
            UpdateRings(Mathf.Clamp01(_age / _duration));
        }

        private void UpdateRings(float t)
        {
            float ease = 1f - Mathf.Pow(1f - t, 3.0f);
            float r = Mathf.Lerp(0.35f, _maxRadius, ease);
            float fade = Mathf.Pow(1f - t, 1.35f);

            float outerW = Mathf.Lerp(0.085f, 0.012f, t);
            float innerW = Mathf.Lerp(0.042f, 0.005f, t);

            if (_outerRing != null)
            {
                _outerRing.startWidth = outerW;
                _outerRing.endWidth = outerW;
                Color c = new Color(0.24f, 0.82f, 1f, 0.72f * fade);
                _outerRing.startColor = c;
                _outerRing.endColor = c;
            }
            if (_innerCoreRing != null)
            {
                _innerCoreRing.startWidth = innerW;
                _innerCoreRing.endWidth = innerW;
                Color c = new Color(0.92f, 0.99f, 1f, 0.85f * fade);
                _innerCoreRing.startColor = c;
                _innerCoreRing.endColor = c;
            }

            for (int i = 0; i < Segments; i++)
            {
                float ang = (i / (float)Segments) * Mathf.PI * 2f;
                float hexPulse = 1f + 0.038f * Mathf.Cos(ang * 6f);
                float pr = r * hexPulse;
                Vector3 p = new Vector3(Mathf.Cos(ang) * pr, 0f, Mathf.Sin(ang) * pr);
                if (_outerRing != null) _outerRing.SetPosition(i, p);
                if (_innerCoreRing != null) _innerCoreRing.SetPosition(i, p * 0.98f);
            }
        }
    }
}
