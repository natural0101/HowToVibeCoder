using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Validates imported model instances and applies the Floor1_AAA material calibration.
    /// </summary>
    public static class AaaGlbMeshFixer
    {
        private static readonly ShaderTagId LightMode = new ShaderTagId("LightMode");
        private static string _lastRejectReason = "unknown";

        internal static bool IsModelReady(GameObject root) => PrepareModel(root, false);
        internal static bool TryPrepareModel(GameObject root) => PrepareModel(root, true);

        private static bool Reject(string reason)
        {
            _lastRejectReason = reason;
            return false;
        }

        private static bool PrepareModel(GameObject root, bool repair)
        {
            _lastRejectReason = "unknown";
            if (!root) return Reject("null root");
            bool hasGeometry = false;
            Dictionary<Renderer, Material[]> changedSlots = null;
            Dictionary<Material, Material> repairs = null;
            Dictionary<Renderer, Mesh> shadingRepairs = null;
            Dictionary<Mesh, Mesh> meshCopies = null;
            bool committed = false;
            try
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                    var mesh = RenderedMesh(renderer);
                    // An explicitly disabled, unbound renderer can be a socket/helper. Empty bound LODs are defects.
                    if (!mesh && !renderer.enabled) continue;
                    if (!mesh || mesh.vertexCount == 0 || mesh.subMeshCount == 0)
                        return Reject($"empty/missing mesh on {renderer.name}");
                    var materials = renderer.sharedMaterials;
                    if (materials.Length < mesh.subMeshCount)
                        return Reject($"material count {materials.Length} < subMeshCount {mesh.subMeshCount} on {renderer.name}");
                    bool changed = false;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var source = materials[i];
                        if (!source) return Reject($"{renderer.name}[{i}] null material");
                        if (!source.shader) return Reject($"{renderer.name}[{i}] ({source.name}) null shader");
                        if (IsPlaceholder(source, mesh)) return Reject($"{renderer.name}[{i}] ({source.name}) IsPlaceholder shader={source.shader.name}");
                        if (MissingExpectedTexture(source, mesh)) return Reject($"{renderer.name}[{i}] ({source.name}) MissingExpectedTexture shader={source.shader.name}");
                        if (UsesSupportedShader(source)) continue;
                        if (!repair) return Reject($"{renderer.name}[{i}] ({source.name}) unsupported shader={source.shader.name} (no repair)");
                        if (mesh.HasVertexAttribute(VertexAttribute.Color) || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                            return Reject($"{renderer.name}[{i}] ({source.name}) unsupported shader={source.shader.name} vcolor={mesh.HasVertexAttribute(VertexAttribute.Color)} uv0={mesh.HasVertexAttribute(VertexAttribute.TexCoord0)}");
                        repairs ??= new Dictionary<Material, Material>();
                        if (!repairs.TryGetValue(source, out var replacement))
                        {
                            replacement = RecoverOpaqueMaterial(source);
                            if (!replacement)
                            {
                                var rp = GraphicsSettings.currentRenderPipeline;
                                var rpTag = source.GetTag("RenderPipeline", false);
                                var pNames = new System.Text.StringBuilder();
                                for (int pi = 0; pi < source.passCount; pi++)
                                    pNames.Append(pi > 0 ? "," : "").Append(source.GetPassName(pi)).Append(":").Append(source.shader.FindPassTagValue(pi, LightMode).name);
                                return Reject($"{renderer.name}[{i}] ({source.name}) RecoverOpaqueMaterial null shader={source.shader.name} sup={source.shader.isSupported} tag={rpTag} rp={rp?.renderPipelineShaderTag} srcPasses=[{pNames}]");
                            }
                            repairs.Add(source, replacement);
                        }
                        materials[i] = replacement;
                        changed = true;
                    }
                    if (changed) (changedSlots ??= new Dictionary<Renderer, Material[]>()).Add(renderer, materials);

                    bool needsNormals = false;
                    bool canRepairBasis = repair && mesh.isReadable && mesh.blendShapeCount == 0;
                    bool checkTangents = canRepairBasis && !mesh.HasVertexAttribute(VertexAttribute.Tangent) &&
                        mesh.HasVertexAttribute(VertexAttribute.TexCoord0);
                    bool needsTangents = false;
                    bool trianglesOnly = true;
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        if (mesh.GetIndexCount(sub) == 0) return Reject($"{renderer.name} sub={sub} zero indices");
                        bool triangles = mesh.GetTopology(sub) == MeshTopology.Triangles;
                        trianglesOnly &= triangles;
                        if (triangles && !mesh.HasVertexAttribute(VertexAttribute.Normal) &&
                            materials[sub].shader.name.IndexOf("unlit", System.StringComparison.OrdinalIgnoreCase) < 0)
                            needsNormals = true;
                        if (triangles && checkTangents && !needsTangents)
                            needsTangents = UsesUv0NormalMap(materials[sub]);
                    }
                    if (needsNormals && (!canRepairBasis || !trianglesOnly))
                        return Reject($"{renderer.name} needsNormals readable={mesh.isReadable} blend={mesh.blendShapeCount} tris={trianglesOnly}");
                    if (trianglesOnly && (needsNormals || needsTangents))
                        (shadingRepairs ??= new Dictionary<Renderer, Mesh>()).Add(renderer, mesh);
                    hasGeometry |= renderer.enabled;
                }
                if (!hasGeometry) return Reject("no enabled geometry");
                if (shadingRepairs != null)
                {
                    meshCopies = new Dictionary<Mesh, Mesh>();
                    foreach (var pair in shadingRepairs)
                    {
                        if (meshCopies.ContainsKey(pair.Value)) continue;
                        var clone = Object.Instantiate(pair.Value);
                        meshCopies.Add(pair.Value, clone);
                        if (!clone.HasVertexAttribute(VertexAttribute.Normal))
                            RecalculateSmoothNormals(clone, clone.vertices);
                        if (clone.HasVertexAttribute(VertexAttribute.TexCoord0)) clone.RecalculateTangents();
                    }
                    foreach (var pair in shadingRepairs)
                    {
                        var clone = meshCopies[pair.Value];
                        if (pair.Key is SkinnedMeshRenderer skinned) skinned.sharedMesh = clone;
                        else pair.Key.GetComponent<MeshFilter>().sharedMesh = clone;
                    }
                    foreach (var clone in meshCopies.Values) TrackInstanceAsset(root, clone);
                }
                if (changedSlots != null)
                {
                    foreach (var pair in changedSlots) pair.Key.sharedMaterials = pair.Value;
                    foreach (var replacement in repairs.Values) TrackInstanceAsset(root, replacement);
                }
                committed = true;
                return true;
            }
            finally
            {
                if (!committed && repairs != null)
                    foreach (var replacement in repairs.Values) DestroyCopy(replacement);
                if (!committed && meshCopies != null)
                    foreach (var clone in meshCopies.Values) DestroyCopy(clone);
            }
        }

        private static Mesh RenderedMesh(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            return renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
        }

        private static bool UsesUv0NormalMap(Material material)
        {
            // Unity generates tangents from UV0; do not invent that basis for a different normal-map UV set.
            if (material.HasProperty("normalTexture") && material.GetTexture("normalTexture"))
                return !material.HasProperty("normalTexture_texCoord") || material.GetFloat("normalTexture_texCoord") == 0f;
            return material.IsKeywordEnabled("_NORMALMAP") && material.HasProperty("_BumpMap") && material.GetTexture("_BumpMap");
        }

        private static bool MissingExpectedTexture(Material material, Mesh mesh)
        {
            // A plain glTF baseColorFactor is valid. Only reject absent maps when the material
            // explicitly requests one (for instance a texture transform or a normal-map keyword).
            if (material.HasProperty("baseColorTexture"))
            {
                var atlas = material.GetTexture("baseColorTexture");
                if (!atlas && (UsesAlternateBaseUv(material) || material.GetTextureScale("baseColorTexture") != Vector2.one ||
                    material.GetTextureOffset("baseColorTexture") != Vector2.zero)) return true;
                if (atlas && atlas != Texture2D.whiteTexture)
                {
                    int uv = material.HasProperty("baseColorTexture_texCoord") ? (int)material.GetFloat("baseColorTexture_texCoord") : 0;
                    if (uv < 0 || uv > 7 || !mesh.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0 + uv))) return true;
                }
            }
            else if (material.shader &&
                (material.shader.name == "Standard" || material.shader.name.StartsWith("Universal Render Pipeline/", System.StringComparison.Ordinal)))
            {
                string map = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                if (material.HasProperty(map))
                {
                    var atlas = material.GetTexture(map);
                    if (!atlas && (material.GetTextureScale(map) != Vector2.one || material.GetTextureOffset(map) != Vector2.zero))
                        return true;
                    if (atlas && atlas != Texture2D.whiteTexture && !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                        return true;
                }
            }
            return material.IsKeywordEnabled("_NORMALMAP") && (material.HasProperty("_BumpMap") || material.HasProperty("normalTexture"))
                && !(material.HasProperty("_BumpMap") && material.GetTexture("_BumpMap"))
                && !(material.HasProperty("normalTexture") && material.GetTexture("normalTexture"));
        }

        private static bool IsPlaceholder(Material source, Mesh mesh)
        {
            // glTF permits COLOR_0 as the entire surface appearance, without an authored material.
            if (source.name == "glTF-Default-Material")
                return !mesh.HasVertexAttribute(VertexAttribute.Color);
            var pipeline = GraphicsSettings.currentRenderPipeline;
            // URP's shipped grey material is named simply "Lit"; compare the asset, not the name.
            if (pipeline && source == pipeline.defaultMaterial) return true;
            return source.name == "Default-Material" || source.name == "Default-Diffuse"
                || source.name == "Default-Material (Instance)" || source.name == "Default-Diffuse (Instance)";
        }

        private static bool UsesSupportedShader(Material source)
        {
            var shader = source.shader;
            if (!shader || !shader.isSupported || shader.name.StartsWith("Hidden/Internal", System.StringComparison.Ordinal)
                || shader.name.EndsWith("/FallbackError", System.StringComparison.Ordinal)
                || shader.name.EndsWith("/FallbackLoading", System.StringComparison.Ordinal))
                return false;
            var pipeline = GraphicsSettings.currentRenderPipeline;
            var tag = source.GetTag("RenderPipeline", false);
            if (!string.IsNullOrEmpty(tag)) return pipeline && tag == pipeline.renderPipelineShaderTag;
            if (!pipeline) return true;
            if (pipeline.renderPipelineShaderTag == "UniversalPipeline" &&
                (shader.name == "Shader Graphs/glTF-pbrMetallicRoughness" ||
                 shader.name == "Shader Graphs/glTF-unlit" ||
                 shader.name == "Shader Graphs/glTF-pbrSpecularGlossiness"))
                return true;
            // Hardware support does not imply a drawable pass (e.g. built-in Mobile/Diffuse).
            for (int i = 0; i < shader.passCount; i++)
            {
                string pass = shader.FindPassTagValue(i, LightMode).name;
                if (string.IsNullOrEmpty(pass) || pass == "SRPDefaultUnlit" ||
                    (pipeline.renderPipelineShaderTag == "UniversalPipeline" &&
                     (pass == "UniversalForward" || pass == "UniversalForwardOnly"))) return true;
            }
            return false;
        }

        private static Material RecoverOpaqueMaterial(Material source)
        {
            // Only recover an opaque surface with an actual, transferable atlas.
            var lit = SupportedUrpLit();
            if (!lit || UsesAlternateBaseUv(source) ||
                source.renderQueue >= (int)RenderQueue.AlphaTest || source.IsKeywordEnabled("_ALPHATEST_ON") ||
                source.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) return null;
            string map = BaseMapProperty(source);
            bool gltfColorFactor = map == null &&
                source.shader.name.StartsWith("Shader Graphs/glTF-", System.StringComparison.Ordinal) &&
                source.HasProperty("baseColorFactor");
            if (!gltfColorFactor && (map == null || source.GetTexture(map) == Texture2D.whiteTexture)) return null;
            var material = new Material(lit) { name = source.name + "_Recovered" };
            if (map != null) CopyBaseMap(source, map, material);
            else material.SetColor("_BaseColor", source.GetColor("baseColorFactor"));
            if (source.HasProperty("_Metallic")) material.SetFloat("_Metallic", source.GetFloat("_Metallic"));
            else if (source.HasProperty("metallicFactor")) material.SetFloat("_Metallic", source.GetFloat("metallicFactor"));
            if (source.HasProperty("_Glossiness")) material.SetFloat("_Smoothness", source.GetFloat("_Glossiness"));
            else if (source.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));
            else if (source.HasProperty("roughnessFactor")) material.SetFloat("_Smoothness", 1f - source.GetFloat("roughnessFactor"));
            var emissiveTex = ExtractTexture(source, "emissiveTexture", "_EmissionMap");
            if (emissiveTex != null || (source.HasProperty("emissiveFactor") && source.GetColor("emissiveFactor").maxColorComponent > 0.001f))
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (emissiveTex != null) material.SetTexture("_EmissionMap", emissiveTex);
                if (source.HasProperty("emissiveFactor")) material.SetColor("_EmissionColor", source.GetColor("emissiveFactor"));
            }
            var normal = ExtractTexture(source, "normalTexture", "_BumpMap");
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
                if (source.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", source.GetFloat("_BumpScale"));
            }
            if (UsesSupportedShader(material)) return material;
            DestroyCopy(material);
            return null;
        }

        private static string BaseMapProperty(Material source)
        {
            if (source.HasProperty("baseColorTexture") && source.GetTexture("baseColorTexture")) return "baseColorTexture";
            if (source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap")) return "_BaseMap";
            if (source.HasProperty("_MainTex") && source.GetTexture("_MainTex")) return "_MainTex";
            return null;
        }

        private static Shader SupportedUrpLit()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (!pipeline || pipeline.renderPipelineShaderTag != "UniversalPipeline") return null;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            return lit && lit.isSupported ? lit : null;
        }

        private static void CopyBaseMap(Material source, string property, Material target)
        {
            target.SetTexture("_BaseMap", source.GetTexture(property));
            target.SetTextureScale("_BaseMap", source.GetTextureScale(property));
            target.SetTextureOffset("_BaseMap", source.GetTextureOffset(property));
            if (source.HasProperty("baseColorFactor")) target.SetColor("_BaseColor", source.GetColor("baseColorFactor"));
            else if (source.HasProperty("_BaseColor")) target.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            else if (source.HasProperty("_Color")) target.SetColor("_BaseColor", source.GetColor("_Color"));
        }

        private static void DestroyCopy(Object copy)
        {
            if (Application.isPlaying) Object.Destroy(copy);
            else Object.DestroyImmediate(copy);
        }

        private static void TrackInstanceAsset(GameObject root, Object asset)
        {
            if (!Application.isPlaying) return;
            if (!root.TryGetComponent<GlbInstanceAssets>(out var owner)) owner = root.AddComponent<GlbInstanceAssets>();
            owner.Track(asset);
        }

        public static void FixWindingAndMaterials(GameObject root, string label = null) =>
            CalibrateModel(root, label, immutableRig: false);

        internal static void CalibrateModel(GameObject root, string label, bool immutableRig)
        {
            if (!root) return;
            if (!TryPrepareModel(root))
            {
                string message = $"[AaaGlbFix] Rejected incomplete model {label ?? root.name}: {_lastRejectReason}.";
                if (root.scene.IsValid()) root.SetActive(false);
                // The editor ingestor has no result to check. Don't let it bake an empty replacement.
                if (!Application.isPlaying) throw new System.InvalidOperationException(message);
                Debug.LogWarning(message, root);
                return;
            }
            int flippedMeshes = 0;
            int totalMeshes = 0;
            int fixedMats = 0;

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                totalMeshes++;
                if (EnsureOutwardWinding(mf.sharedMesh, out Mesh fixedMesh, immutableRig))
                {
                    mf.sharedMesh = fixedMesh;
                    TrackInstanceAsset(root, fixedMesh);
                    flippedMeshes++;
                }
            }

            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Preserve the imported offscreen setting; bounds are checked by ModelReviewImportSettings.
                if (smr.sharedMesh == null) continue;
                totalMeshes++;
                if (EnsureOutwardWinding(smr.sharedMesh, out Mesh fixedMesh, immutableRig))
                {
                    smr.sharedMesh = fixedMesh;
                    TrackInstanceAsset(root, fixedMesh);
                    flippedMeshes++;
                }
            }

            string key = (label ?? root.name ?? string.Empty).ToLowerInvariant();
            bool isCharacterMatte = key.Contains("vibecoder") || key.Contains("veronika");
            bool isWatertightCharacter = isCharacterMatte || key.Contains("boss");
            bool isMonitor = key.Contains("monitor_");
            bool isSkyline = key.Contains("skyline_");
            bool isFurnitureMatte = key.Contains("desk_") || key.Contains("ergo_chair") || key.Contains("keyboard") || key.Contains("mouse") || key.Contains("reception");
            Shader urpLit = SupportedUrpLit();

            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;
                if (rend.name == "veronika_GoldChoker" || rend.name == "VibeCoder_CAD_Headphones")
                {
                    rend.gameObject.SetActive(false);
                    continue;
                }
                if (isSkyline)
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }

                var mesh = RenderedMesh(rend);
                if (!mesh) continue;
                bool hasVertexColors = mesh.HasVertexAttribute(VertexAttribute.Color);
                var mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                var newMats = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    Material src = mats[i];
                    if (src.name.EndsWith("_URPCalibrated", System.StringComparison.Ordinal))
                    {
                        newMats[i] = src;
                        continue;
                    }
                    string baseProperty = BaseMapProperty(src);
                    Texture baseTex = baseProperty != null ? src.GetTexture(baseProperty) : null;
                    Texture normTex = ExtractTexture(src, "normalTexture", "_BumpMap");

                    Material m;
                    string srcLower = (src.name ?? string.Empty).ToLowerInvariant();
                    bool isAlphaCard = src.IsKeywordEnabled("_ALPHATEST_ON")
                        || src.IsKeywordEnabled("_ALPHABLEND_ON")
                        || src.renderQueue >= (int)RenderQueue.AlphaTest
                        || srcLower.Contains("eyebrow")
                        || srcLower.Contains("eyelash")
                        || srcLower.Contains("groom")
                        || srcLower.Contains("underlayer")
                        || srcLower.Contains("feather")
                        || srcLower.Contains("flyaway");
                    bool isGlassOrCornea = srcLower.Contains("lens") || srcLower.Contains("cornea");

                    if (urpLit && !hasVertexColors &&
                        (isCharacterMatte || isMonitor || isSkyline) && baseTex != null && !isGlassOrCornea &&
                        src.renderQueue < (int)RenderQueue.Transparent && !UsesAlternateBaseUv(src))
                    {
                        m = new Material(urpLit);
                        CopyBaseMap(src, baseProperty, m);
                        if (normTex != null && !isCharacterMatte)
                        {
                            m.SetTexture("_BumpMap", normTex);
                            m.EnableKeyword("_NORMALMAP");
                            m.SetFloat("_BumpScale", 0.7f);
                        }
                        if (isAlphaCard)
                        {
                            // Preserve crisp alpha-cutout hair cards, brows & eyelashes in URP Lit (higher cutoff on groom ends kills needle pixels!)
                            float cutoff = (srcLower.Contains("groom") || srcLower.Contains("flyaway")) ? 0.40f : 0.26f;
                            m.SetFloat("_AlphaClip", 1f);
                            m.SetFloat("_Cutoff", cutoff);
                            m.EnableKeyword("_ALPHATEST_ON");
                            m.SetOverrideTag("RenderType", "TransparentCutout");
                            m.renderQueue = (int)RenderQueue.AlphaTest;
                            m.SetFloat("_Cull", (float)CullMode.Off);
                        }
                        else
                        {
                            // 0%-magenta watertight TRELLIS.2 characters stay single-sided (CullMode.Back) so no inner faces bleed through
                            m.SetFloat("_Cull", isWatertightCharacter || !src.HasProperty("_CullMode") ? (float)CullMode.Back : src.GetFloat("_CullMode"));
                        }

                        if (isCharacterMatte)
                        {
                            // Matte cloth & natural skin: soft ambient skin-fill prevents backlit eye-socket blackouts without wet gloss
                            bool isVeronika = key.Contains("veronika");
                            m.SetFloat("_Metallic", 0.02f);
                            m.SetFloat("_Smoothness", isVeronika ? 0.24f : 0.16f);
                            m.SetFloat("_EnvironmentReflections", 0.30f);
                            m.SetTexture("_EmissionMap", baseTex);
                            m.SetColor("_EmissionColor", new Color(0.14f, 0.13f, 0.12f));
                            m.EnableKeyword("_EMISSION");
                        }
                        else if (isMonitor)
                        {
                            // Crisp OLED screen readability with subtle self-illumination
                            m.SetFloat("_Metallic", 0.14f);
                            m.SetFloat("_Smoothness", 0.42f);
                            m.SetTexture("_EmissionMap", baseTex);
                            m.SetColor("_EmissionColor", new Color(0.34f, 0.38f, 0.44f));
                            m.EnableKeyword("_EMISSION");
                        }
                        else if (isSkyline)
                        {
                            // Twilight Moscow-City glass skyscrapers glowing warmly against the sunset sky
                            m.SetFloat("_Metallic", 0.25f);
                            m.SetFloat("_Smoothness", 0.62f);
                            m.SetTexture("_EmissionMap", baseTex);
                            m.SetColor("_EmissionColor", new Color(0.88f, 0.78f, 0.68f));
                            m.EnableKeyword("_EMISSION");
                        }
                    }
                    else
                    {
                        m = new Material(src);
                        if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 1f);

                        if (isFurnitureMatte)
                        {
                            if (m.HasProperty("roughnessFactor") && m.GetFloat("roughnessFactor") < 0.48f)
                                m.SetFloat("roughnessFactor", 0.56f);
                            if (m.HasProperty("metallicFactor") && m.GetFloat("metallicFactor") > 0.35f)
                                m.SetFloat("metallicFactor", 0.28f);
                        }
                        else
                        {
                            // Boss & tech hardware: crisp satin gunmetal without harsh mirror clipping
                            if (key != "f1_boss_ai_agent_v01" && m.HasProperty("roughnessFactor") && m.GetFloat("roughnessFactor") < 0.28f)
                                m.SetFloat("roughnessFactor", 0.32f);
                        }
                    }

                    m.name = src.name + "_URPCalibrated";
                    newMats[i] = m;
                    TrackInstanceAsset(root, m);
                    fixedMats++;
                }
                rend.sharedMaterials = newMats;
            }

            Debug.Log($"[AaaGlbFix] {label ?? root.name}: meshes={totalMeshes}, flippedWinding={flippedMeshes}, calibratedMats={fixedMats}");
        }

        /// <summary>
        /// Ensures an embedded Legacy AnimationClip (glTFast AnimationMethod.Legacy) is actively playing
        /// on a rigged ActionForge / Mixamo .glb character. Gracefully returns false for static unrigged models.
        /// Resolves the best available clip BEFORE deciding to transition so Idle-only exports never restart
        /// when AI state changes. In EditMode, delegates to deterministic SampleShowcaseState.
        /// </summary>
        public static bool EnsureAnimationPlaying(GameObject root, string clipKeyword = "idle", float sampleTime = 0.25f, WrapMode wrapMode = WrapMode.Loop)
        {
            if (root == null) return false;
            var anim = root.GetComponentInChildren<Animation>(true);
            if (anim == null || anim.GetClipCount() == 0) return false;

            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            anim.playAutomatically = true;

            AnimationState chosen = FindBestAnimationState(anim, clipKeyword);
            if (chosen == null) return false;

            chosen.wrapMode = wrapMode;
            if (chosen.clip != null) chosen.clip.wrapMode = wrapMode;

            if (Application.isPlaying)
            {
                if (!anim.isActiveAndEnabled) return false;
                if (!anim.IsPlaying(chosen.name))
                {
                    if (anim.isPlaying)
                    {
                        anim.CrossFade(chosen.name, 0.14f, PlayMode.StopAll);
                    }
                    else
                    {
                        anim.Play(chosen.name, PlayMode.StopAll);
                        if (sampleTime >= 0f)
                        {
                            float len = chosen.length > 0.001f ? chosen.length : 1f;
                            chosen.time = wrapMode == WrapMode.ClampForever
                                ? Mathf.Clamp(sampleTime, 0f, len)
                                : Mathf.Repeat(sampleTime, len);
                            anim.Sample();
                        }
                    }
                }
            }
            else
            {
                SampleShowcaseState(anim, chosen, sampleTime >= 0f ? sampleTime : 0.25f, wrapMode);
            }

            return true;
        }

        /// <summary>
        /// Synchronously evaluates the best matching embedded Legacy AnimationClip at sampleTime
        /// (deterministic single-state full-weight pose for EditMode batchmode screenshots and showcase captures)
        /// and optionally re-grounds skinned feet flush to the parent's local Y = 0.
        /// </summary>
        public static bool SampleAnimationForShowcase(GameObject root, string clipKeyword = "idle", float sampleTime = 0.35f, bool regroundY = false, WrapMode wrapMode = WrapMode.Loop)
        {
            if (root == null) return false;
            var anim = root.GetComponentInChildren<Animation>(true);
            if (anim == null || anim.GetClipCount() == 0) return false;

            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            anim.playAutomatically = true;

            AnimationState chosen = FindBestAnimationState(anim, clipKeyword);
            if (chosen == null) return false;

            if (!SampleShowcaseState(anim, chosen, Mathf.Max(0f, sampleTime), wrapMode))
            {
                return false;
            }

            if (regroundY)
            {
                GroundSkinnedRootIfNeeded(root);
            }
            return true;
        }

        /// <summary>
        /// Deterministic showcase sampler: stops any active blend/CrossFade, plays the single target state
        /// at full weight=1 at exact timestamp, and calls Animation.Sample() synchronously.
        /// Requires an active hierarchy; logs a warning and returns false if inactive.
        /// </summary>
        public static bool SampleShowcaseState(Animation anim, AnimationState chosen, float seconds, WrapMode wrapMode = WrapMode.Loop)
        {
            if (anim == null || chosen == null) return false;
            if (!anim.isActiveAndEnabled)
            {
                Debug.LogWarning($"[AaaGlbFix] SampleShowcaseState skipped on inactive rig '{anim.name}' — activate hierarchy first.");
                return false;
            }

            chosen.wrapMode = wrapMode;
            if (chosen.clip != null) chosen.clip.wrapMode = wrapMode;

            anim.Stop();
            foreach (AnimationState st in anim)
            {
                if (st == null) continue;
                st.enabled = false;
                st.weight = 0f;
            }

            float len = chosen.length > 0.001f ? chosen.length : 1f;
            anim.Play(chosen.name, PlayMode.StopAll);
            chosen.enabled = true;
            chosen.weight = 1f;
            chosen.normalizedSpeed = 1f;
            chosen.time = wrapMode == WrapMode.ClampForever
                ? Mathf.Clamp(Mathf.Max(0f, seconds), 0f, len)
                : Mathf.Repeat(Mathf.Max(0f, seconds), len);
            anim.Sample();
            return true;
        }

        /// <summary>
        /// Measures exact posed SkinnedMeshRenderer height via BakeMesh (after sampling Idle),
        /// scales root once to targetHeightMeters, rebakes, and grounds feet flush to parent Y=0.
        /// Returns false if root has no active SkinnedMeshRenderers (caller can fall back to static Renderer.bounds).
        /// </summary>
        public static bool NormalizeSkinnedHeightAndGround(GameObject root, float targetHeightMeters)
        {
            if (root == null || !float.IsFinite(targetHeightMeters)) return false;
            if (!TryMeasureBakedSkinnedBounds(root, out Vector3 minW, out Vector3 maxW))
            {
                return false;
            }

            float posedHeight = maxW.y - minW.y;
            if (!float.IsFinite(posedHeight)) return false;
            var originalScale = root.transform.localScale;
            if (targetHeightMeters > 0.001f)
            {
                if (posedHeight <= 0.01f) return false;
                var scaled = originalScale * (targetHeightMeters / posedHeight);
                if (!IsFinite(scaled)) return false;
                root.transform.localScale = scaled;
                if (!TryMeasureBakedSkinnedBounds(root, out minW, out maxW))
                {
                    root.transform.localScale = originalScale;
                    return false;
                }
            }

            Vector3 anchor = root.transform.parent != null ? root.transform.parent.position : Vector3.zero;
            float cx = minW.x * 0.5f + maxW.x * 0.5f;
            float cz = minW.z * 0.5f + maxW.z * 0.5f;
            var position = root.transform.position + new Vector3(anchor.x - cx, anchor.y - minW.y, anchor.z - cz);
            if (!IsFinite(position))
            {
                root.transform.localScale = originalScale;
                return false;
            }
            root.transform.position = position;
            return true;
        }

        private static bool IsFinite(Vector3 point) =>
            float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);

        /// <summary>
        /// Finds the real Head bone in a skinned character's bone list (accepting prefixes like mixamorig:Head,
        /// excluding terminal/accessory bones like HeadTop_End). Returns null if not found.
        /// </summary>
        public static Transform FindSkinnedHeadBone(GameObject root)
        {
            if (root == null) return null;
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Transform fallback = null;
            for (int r = 0; r < smrs.Length; r++)
            {
                var bones = smrs[r]?.bones;
                if (bones == null) continue;
                for (int b = 0; b < bones.Length; b++)
                {
                    var bone = bones[b];
                    if (bone == null) continue;
                    string n = bone.name;
                    int idx = n.IndexOf("head", System.StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) continue;
                    string lower = n.ToLowerInvariant();
                    if (lower.Contains("end") || lower.Contains("top") || lower.Contains("tip") || lower.Contains("nub") || lower.Contains("hair") || lower.Contains("hat"))
                        continue;
                    if (lower == "head" || lower.EndsWith(":head") || lower.EndsWith("_head") || lower.EndsWith(".head"))
                        return bone;
                    if (fallback == null) fallback = bone;
                }
            }
            return fallback;
        }

        private static AnimationState FindBestAnimationState(Animation anim, string clipKeyword)
        {
            if (anim == null) return null;

            if (!string.IsNullOrEmpty(clipKeyword))
            {
                string[] tokens = clipKeyword.Split('|');
                for (int t = 0; t < tokens.Length; t++)
                {
                    string tok = tokens[t].Trim();
                    if (string.IsNullOrEmpty(tok)) continue;
                    foreach (AnimationState st in anim)
                    {
                        if (st != null && !string.IsNullOrEmpty(st.name) &&
                            st.name.IndexOf(tok, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return st;
                        }
                    }
                }
            }

            foreach (AnimationState st in anim)
            {
                if (st != null && !string.IsNullOrEmpty(st.name) &&
                    st.name.IndexOf("idle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return st;
                }
            }

            if (anim.clip != null)
            {
                AnimationState defState = anim[anim.clip.name];
                if (defState != null) return defState;
            }

            foreach (AnimationState st in anim)
            {
                if (st != null) return st;
            }
            return null;
        }

        public static bool TryMeasureBakedSkinnedBounds(GameObject root, out Vector3 minWorld, out Vector3 maxWorld)
        {
            minWorld = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            maxWorld = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            if (root == null) return false;

            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs == null || smrs.Length == 0) return false;

            bool anyVerts = false;
            var tmpMesh = new Mesh();
            try
            {
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null || !smr.enabled || smr.sharedMesh == null || !smr.gameObject.activeInHierarchy) continue;
                    tmpMesh.Clear();
                    smr.BakeMesh(tmpMesh, true);
                    var verts = tmpMesh.vertices;
                    if (verts == null || verts.Length == 0) continue;

                    // BakeMesh(true) bakes world scale into vertices in smr's local space (apply world pos/rot with unit scale)
                    Matrix4x4 mat = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 wp = mat.MultiplyPoint3x4(verts[v]);
                        if (!IsFinite(wp)) return false;
                        if (wp.x < minWorld.x) minWorld.x = wp.x;
                        if (wp.y < minWorld.y) minWorld.y = wp.y;
                        if (wp.z < minWorld.z) minWorld.z = wp.z;
                        if (wp.x > maxWorld.x) maxWorld.x = wp.x;
                        if (wp.y > maxWorld.y) maxWorld.y = wp.y;
                        if (wp.z > maxWorld.z) maxWorld.z = wp.z;
                        anyVerts = true;
                    }
                }
            }
            finally
            {
                if (Application.isPlaying) Object.Destroy(tmpMesh);
                else Object.DestroyImmediate(tmpMesh);
            }

            return anyVerts;
        }

        private static void GroundSkinnedRootIfNeeded(GameObject root)
        {
            if (root == null) return;
            if (!TryMeasureBakedSkinnedBounds(root, out Vector3 minWorld, out _)) return;

            float anchorY = root.transform.parent != null ? root.transform.parent.position.y : 0f;
            float deltaY = anchorY - minWorld.y;
            if (float.IsNaN(deltaY) || float.IsInfinity(deltaY) || Mathf.Abs(deltaY) >= 0.45f)
            {
                Debug.LogWarning($"[AaaGlbFix] Grounding offset out of range ({deltaY:F3} m, minY={minWorld.y:F3}, anchorY={anchorY:F3}) on '{root.name}' — inspect rig pivot/scale!");
                return;
            }
            if (Mathf.Abs(deltaY) > 0.000001f)
            {
                root.transform.position += new Vector3(0f, deltaY, 0f);
            }
        }

        private static bool UsesAlternateBaseUv(Material source)
        {
            return (source.HasProperty("baseColorTexture_texCoord") && source.GetFloat("baseColorTexture_texCoord") != 0f)
                || (source.HasProperty("baseColorTexture_Rotation") && source.GetVector("baseColorTexture_Rotation") != Vector4.zero);
        }

        private static Texture ExtractTexture(Material mat, params string[] propNames)
        {
            if (mat == null) return null;
            foreach (string p in propNames)
            {
                if (mat.HasProperty(p))
                {
                    var t = mat.GetTexture(p);
                    if (t != null) return t;
                }
            }
            return null;
        }

        // Only a previously verified, unmodified hire prefab can reuse this
        // result. Corrected meshes and materials still belong to each instance.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, object>
            CleanWinding = new System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, object>();

        private static bool EnsureOutwardWinding(Mesh src, out Mesh outMesh, bool immutableRig)
        {
            outMesh = null;
            if (src == null || !src.isReadable) return false;
            if (immutableRig && CleanWinding.TryGetValue(src, out _)) return false;
            var verts = src.vertices;
            if (verts == null || verts.Length < 3) return false;

            double signedVol = 0.0;
            var normals = src.normals;
            bool missingNormals = normals.Length != verts.Length;
            if (!missingNormals)
            {
                foreach (var normal in normals)
                {
                    float length = normal.sqrMagnitude;
                    if (length > 1e-10f && !float.IsInfinity(length)) continue;
                    missingNormals = true;
                    break;
                }
            }
            double agreement = 0.0;
            double surfaceArea = 0.0;
            Vector3 center = src.bounds.center;

            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                if (src.GetTopology(sub) != MeshTopology.Triangles) return false;
                var tris = src.GetTriangles(sub);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    var face = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    signedVol += Vector3.Dot(verts[a] - center, face) / 6.0;
                    surfaceArea += face.magnitude;
                    if (!missingNormals) agreement += Vector3.Dot(face, (normals[a] + normals[b] + normals[c]).normalized);
                }
            }

            // Signed volume has no orientation meaning for open hair, clothing and disconnected shells.
            Vector3 size = src.bounds.size;
            bool flip = signedVol < -1e-6 * size.x * size.y * size.z && IsSingleClosedShell(src, verts);
            bool invertNormals = !missingNormals && (flip ? agreement > 0.5 * surfaceArea : agreement < -0.5 * surfaceArea);
            if (!flip && !missingNormals && !invertNormals)
            {
                if (immutableRig) CleanWinding.Add(src, new object());
                return false;
            }
            // Never replace a morph target's normal basis independently of its authored deltas.
            if ((missingNormals || invertNormals) && src.blendShapeCount != 0) return false;

            var clone = Object.Instantiate(src);
            clone.name = src.name + "_NormalsFixed";
            for (int sub = 0; flip && sub < clone.subMeshCount; sub++)
            {
                var tris = clone.GetTriangles(sub, false);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int tmp = tris[i + 1];
                    tris[i + 1] = tris[i + 2];
                    tris[i + 2] = tmp;
                }
                clone.SetTriangles(tris, sub, false, (int)src.GetBaseVertex(sub));
            }
            if (missingNormals) RecalculateSmoothNormals(clone, verts);
            else if (invertNormals)
            {
                for (int i = 0; i < normals.Length; i++) normals[i] = -normals[i];
                clone.normals = normals;
                var tangents = clone.tangents;
                for (int i = 0; i < tangents.Length; i++) tangents[i].w *= -1f;
                if (tangents.Length != 0) clone.tangents = tangents;
            }
            if ((missingNormals || !clone.HasVertexAttribute(VertexAttribute.Tangent)) && clone.HasVertexAttribute(VertexAttribute.TexCoord0))
                clone.RecalculateTangents();
            outMesh = clone;
            return true;
        }

        private static void RecalculateSmoothNormals(Mesh mesh, Vector3[] positions)
        {
            mesh.RecalculateNormals();
            // UV islands split indices. Blend compatible generated normals without welding UVs
            // or tangents: mirrored islands must retain their own tangent handedness.
            var heads = new Dictionary<Vector3, int>(positions.Length);
            var next = new int[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                next[i] = heads.TryGetValue(positions[i], out int head) ? head : -1;
                heads[positions[i]] = i;
            }
            if (heads.Count == positions.Length) return;

            const float minSmoothDot = 0.707107f; // 45 degrees; keep split hard corners sharp.
            var normals = mesh.normals;
            var sums = (Vector3[])normals.Clone();
            foreach (int head in heads.Values)
            {
                if (next[head] < 0) continue;
                for (int i = head; i >= 0; i = next[i])
                {
                    for (int j = next[i]; j >= 0; j = next[j])
                    {
                        if (Vector3.Dot(normals[i], normals[j]) < minSmoothDot) continue;
                        sums[i] += normals[j];
                        sums[j] += normals[i];
                    }
                    sums[i].Normalize();
                }
            }
            mesh.normals = sums;
        }

        private static bool IsSingleClosedShell(Mesh mesh, Vector3[] vertices)
        {
            var edges = new Dictionary<ulong, int>();
            var parents = new int[mesh.vertexCount];
            // UV seams and hard shading split vertex indices without opening the actual surface.
            // Match exact positions for the inspection only; never weld the imported geometry.
            var positionIds = new Dictionary<Vector3, int>();
            int components = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    for (int e = 0; e < 3; e++)
                    {
                        int a = PositionId(tris[i + e]), b = PositionId(tris[i + (e + 1) % 3]);
                        if (a == b) return false;
                        int direction = a < b ? 1 : -1;
                        ulong key = ((ulong)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                        if (edges.TryGetValue(key, out int seen) && seen != -direction) return false;
                        edges[key] = seen + direction;
                        int first = FindRoot(a), second = FindRoot(b);
                        if (first == second) continue;
                        parents[first] = second;
                        components--;
                    }
                }
            }
            return components == 1 && !edges.ContainsValue(1) && !edges.ContainsValue(-1);

            int PositionId(int vertex)
            {
                var point = vertices[vertex];
                if (positionIds.TryGetValue(point, out int id)) return id;
                id = positionIds.Count;
                positionIds.Add(point, id);
                parents[id] = id;
                components++;
                return id;
            }

            int FindRoot(int index)
            {
                while (index != parents[index])
                {
                    parents[index] = parents[parents[index]];
                    index = parents[index];
                }
                return index;
            }
        }
    }

    // Imported assets are shared. Destroy only the copies created for this model instance.
    internal sealed class GlbInstanceAssets : MonoBehaviour
    {
        private readonly List<Object> _copies = new List<Object>();
        internal void Track(Object asset)
        {
            // Inactive viewmodel slots can unload without ever reaching Awake or OnDestroy.
            if (_copies.Count == 0 && !gameObject.activeInHierarchy)
                SceneManager.sceneUnloaded += ReleaseIfUnloaded;
            _copies.Add(asset);
        }

        private void Awake() => SceneManager.sceneUnloaded -= ReleaseIfUnloaded;

        private void ReleaseIfUnloaded(Scene unloaded)
        {
            if (!this || gameObject.scene == unloaded) Release();
        }

        private void OnDestroy() => Release();

        private void Release()
        {
            SceneManager.sceneUnloaded -= ReleaseIfUnloaded;
            foreach (var asset in _copies) if (asset) Destroy(asset);
            _copies.Clear();
        }
    }
}
