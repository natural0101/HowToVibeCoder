using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Fixes inverted triangle winding / inward normals and enables double-sided URP rendering
    /// on runtime- and editor-instantiated Floor1_AAA .glb assets from Pixal3D / TRELLIS.2.
    /// </summary>
    public static class AaaGlbMeshFixer
    {
        public static void FixWindingAndMaterials(GameObject root, string label = null)
        {
            if (root == null) return;
            int flippedMeshes = 0;
            int totalMeshes = 0;
            int fixedMats = 0;

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                totalMeshes++;
                if (EnsureOutwardWinding(mf.sharedMesh, out Mesh fixedMesh))
                {
                    mf.sharedMesh = fixedMesh;
                    flippedMeshes++;
                }
            }

            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (smr.sharedMesh == null) continue;
                totalMeshes++;
                if (EnsureOutwardWinding(smr.sharedMesh, out Mesh fixedMesh))
                {
                    smr.sharedMesh = fixedMesh;
                    flippedMeshes++;
                }
            }

            string key = (label ?? root.name ?? string.Empty).ToLowerInvariant();
            bool isCharacterMatte = key.Contains("vibecoder") || key.Contains("veronika");
            bool isWatertightCharacter = isCharacterMatte || key.Contains("boss");
            bool isMonitor = key.Contains("monitor_");
            bool isSkyline = key.Contains("skyline_");
            bool isFurnitureMatte = key.Contains("desk_") || key.Contains("ergo_chair") || key.Contains("keyboard") || key.Contains("mouse") || key.Contains("reception");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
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

                var mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                var newMats = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    Material src = mats[i];
                    Texture baseTex = ExtractTexture(src, "baseColorTexture", "_BaseMap", "_MainTex");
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

                    if (urpLit != null && (isCharacterMatte || isMonitor || isSkyline) && baseTex != null && !isGlassOrCornea)
                    {
                        m = new Material(urpLit);
                        m.name = src.name + "_URPCalibrated";
                        m.SetTexture("_BaseMap", baseTex);
                        if (normTex != null && !isCharacterMatte)
                        {
                            m.SetTexture("_BumpMap", normTex);
                            m.EnableKeyword("_NORMALMAP");
                            m.SetFloat("_BumpScale", 0.7f);
                        }
                        m.SetColor("_BaseColor", Color.white);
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
                            m.SetFloat("_Cull", isWatertightCharacter ? (float)CullMode.Back : (float)CullMode.Off);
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
                        CullMode desiredCull = isWatertightCharacter ? CullMode.Back : CullMode.Off;
                        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)desiredCull);
                        if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", (float)desiredCull);
                        if (m.HasProperty("_DoubleSidedEnable")) m.SetFloat("_DoubleSidedEnable", isWatertightCharacter ? 0f : 1f);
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

                    newMats[i] = m;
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
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr != null) smr.updateWhenOffscreen = true;
            }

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
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr != null) smr.updateWhenOffscreen = true;
            }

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
            if (root == null) return false;
            if (!TryMeasureBakedSkinnedBounds(root, out Vector3 minW, out Vector3 maxW))
            {
                return false;
            }

            float posedHeight = maxW.y - minW.y;
            if (targetHeightMeters > 0.001f && posedHeight > 0.01f)
            {
                float ratio = targetHeightMeters / posedHeight;
                root.transform.localScale *= ratio;
                if (!TryMeasureBakedSkinnedBounds(root, out minW, out maxW))
                {
                    return false;
                }
            }

            Vector3 anchor = root.transform.parent != null ? root.transform.parent.position : Vector3.zero;
            float cx = (minW.x + maxW.x) * 0.5f;
            float cz = (minW.z + maxW.z) * 0.5f;
            root.transform.position += new Vector3(anchor.x - cx, anchor.y - minW.y, anchor.z - cz);
            return true;
        }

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
                    if (smr == null || smr.sharedMesh == null || !smr.gameObject.activeInHierarchy) continue;
                    tmpMesh.Clear();
                    smr.BakeMesh(tmpMesh, true);
                    var verts = tmpMesh.vertices;
                    if (verts == null || verts.Length == 0) continue;

                    // BakeMesh(true) bakes world scale into vertices in smr's local space (apply world pos/rot with unit scale)
                    Matrix4x4 mat = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 wp = mat.MultiplyPoint3x4(verts[v]);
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

        private static bool EnsureOutwardWinding(Mesh src, out Mesh outMesh)
        {
            outMesh = null;
            if (src == null || !src.isReadable) return false;
            var verts = src.vertices;
            if (verts == null || verts.Length < 3) return false;

            double signedVol = 0.0;
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < verts.Length; i++) centroid += verts[i];
            centroid /= verts.Length;

            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                if (src.GetTopology(sub) != MeshTopology.Triangles) continue;
                var tris = src.GetTriangles(sub);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Vector3 v0 = verts[tris[i]] - centroid;
                    Vector3 v1 = verts[tris[i + 1]] - centroid;
                    Vector3 v2 = verts[tris[i + 2]] - centroid;
                    signedVol += Vector3.Dot(v0, Vector3.Cross(v1, v2)) / 6.0;
                }
            }

            // Also check outward normal alignment
            var norms = src.normals;
            double outwardDot = 0.0;
            if (norms != null && norms.Length == verts.Length)
            {
                for (int i = 0; i < verts.Length; i++)
                {
                    outwardDot += Vector3.Dot(norms[i], (verts[i] - centroid).normalized);
                }
            }

            bool needsFlip = signedVol < -1e-5 || (Mathf.Abs((float)signedVol) <= 1e-5f && outwardDot < 0.0);
            if (!needsFlip) return false;

            var clone = Object.Instantiate(src);
            clone.name = src.name + "_OutwardFixed";
            for (int sub = 0; sub < clone.subMeshCount; sub++)
            {
                if (clone.GetTopology(sub) != MeshTopology.Triangles) continue;
                var tris = clone.GetTriangles(sub);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int tmp = tris[i + 1];
                    tris[i + 1] = tris[i + 2];
                    tris[i + 2] = tmp;
                }
                clone.SetTriangles(tris, sub);
            }
            clone.RecalculateNormals();
            clone.RecalculateTangents();
            clone.RecalculateBounds();
            outMesh = clone;
            return true;
        }
    }
}
