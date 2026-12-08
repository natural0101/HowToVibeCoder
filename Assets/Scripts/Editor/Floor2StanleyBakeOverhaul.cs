using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// $0 "The Stanley Parable: Ultra Deluxe" visual quality overhaul for Floor 2 (Floor2_HR.unity):
    /// 1. Replaces pixelated 500mm mosaic corridor carpet (FittedCirculationCarpet) with a seamless 2K PBR woven runner + trim.
    /// 2. Refines broadloom PBR carpet & floor tile UV density so surfaces are crisp, never blocky.
    /// 3. Upgrades exterior Floor 2 skyline towers to 2K MoscowCitySkyline materials.
    /// 4. Replaces unshadowed ceiling PointLights (which caused round white ceiling blobs) with downward-facing Baked Area Lights,
    ///    Baked ReflectionProbes (including Restroom mirror probe), a full LightProbeGroup grid, and Progressive GPU Lightmap Baking.
    /// 5. Enables SMAA High anti-aliasing on Camera.main and captures 1920x1080 verification screenshots.
    /// </summary>
    public static class Floor2StanleyBakeOverhaul
    {
        private const string ScenePath = "Assets/Scenes/Floor2_HR.unity";
        private const string PbrMatDir = "Assets/Materials/PBR_2026";
        private const string ProfilePath = "Assets/Settings/Floor2_HR_PostProcess.asset";
        private const string LightingSettingsPath = "Assets/Settings/Floor2_Stanley_LightingSettings.lighting";
        private const string ShotDir = @"C:\Users\se-20\.gemini\antigravity\brain\fca70d60-4996-49ee-ad82-7bcc86980de1";

        private const string RunnerRootName = "F2_Stanley_CorridorRunner";
        private const string BakedRigName = "F2_Stanley_BakedLighting";

        [MenuItem("Tools/HowToVibeCoder/Floor 2 Stanley Parable GPU GI Bake")]
        public static void Run()
        {
            Debug.Log("[Floor2Stanley] Opening Floor2_HR.unity...");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 0. Ensure all scene-embedded GLB materials retain live textures after GLB reimports
            MultiFloorStanleyBakeOverhaul.RepairBrokenSceneEmbeddedGlbTextures();

            // 1. Replace pixelated mosaic corridor carpet with seamless 2K PBR runner & refine floor tiling
            ReplaceMosaicCorridorCarpet();

            // 2. Restore clean original GLB skyline facades (avoid UV-stretched overrides) and polish kitchen microwave
            UpgradeExteriorSkyline();
            PolishKitchenMicrowave();

            // 3. Configure static GI flags safely (Lightmap for primitives/UV2, LightProbes for GLBs without UV2)
            ConfigureStaticGI();

            // 4. Replace harsh ceiling PointLights with downward Baked Area Lights + Baked ReflectionProbes + LightProbeGroup
            BuildBakedArchitecturalLighting();

            // 5. Enable crisp SMAA High on Camera.main
            ConfigureCameraAntiAliasing();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 6. Bake real Global Illumination with Progressive GPU Lightmapper
            BakeProgressiveGpuLightmaps();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            // 7. Capture fresh 1920x1080 verification screenshots
            CaptureScreenshots();

            Debug.Log("[Floor2Stanley] Overhaul + GPU GI bake + screenshots complete!");
        }

        private static void ReplaceMosaicCorridorCarpet()
        {
            // Disable old pixelated 500mm mosaic carpet
            var oldMosaic = GameObject.Find("FittedCirculationCarpet");
            if (oldMosaic != null)
            {
                oldMosaic.SetActive(false);
                Debug.Log("[Floor2Stanley] Disabled old pixelated FittedCirculationCarpet.");
            }

            // Also disable any renderer still using WovenCarpet0..3
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null) continue;
                foreach (var m in mr.sharedMaterials)
                {
                    if (m != null && (m.name.Contains("WovenCarpet") || m.name.Contains("HR woven carpet")))
                    {
                        mr.gameObject.SetActive(false);
                        Debug.Log($"[Floor2Stanley] Disabled mosaic carpet object '{mr.name}'.");
                        break;
                    }
                }
            }

            // Refine surrounding broadloom PBR carpet & floor tile UV density so it never looks coarse/chunky
            var baseCarpet = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_OfficeCarpet.mat");
            if (baseCarpet != null)
            {
                baseCarpet.SetColor("_BaseColor", new Color(0.64f, 0.61f, 0.57f, 1f));
                baseCarpet.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
                if (baseCarpet.HasProperty("_BumpMap")) baseCarpet.SetTextureScale("_BumpMap", new Vector2(18f, 18f));
                if (baseCarpet.HasProperty("_BumpScale")) baseCarpet.SetFloat("_BumpScale", 0.55f);
                if (baseCarpet.HasProperty("_Smoothness")) baseCarpet.SetFloat("_Smoothness", 0.08f);
                EditorUtility.SetDirty(baseCarpet);
            }

            var ceilingMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_OfficeCeiling.mat");
            if (ceilingMat != null)
            {
                if (ceilingMat.HasProperty("_Smoothness")) ceilingMat.SetFloat("_Smoothness", 0.12f);
                EditorUtility.SetDirty(ceilingMat);
            }

            // Create dedicated seamless 2K PBR Corridor Runner material (architectural warm charcoal-taupe)
            string runnerMatPath = PbrMatDir + "/PBR_CorridorRunner.mat";
            var runnerMat = AssetDatabase.LoadAssetAtPath<Material>(runnerMatPath);
            if (runnerMat == null && baseCarpet != null)
            {
                runnerMat = new Material(baseCarpet);
                AssetDatabase.CreateAsset(runnerMat, runnerMatPath);
            }
            if (runnerMat != null)
            {
                runnerMat.SetColor("_BaseColor", new Color(0.68f, 0.65f, 0.60f, 1f));
                runnerMat.SetTextureScale("_BaseMap", new Vector2(8f, 34f));
                if (runnerMat.HasProperty("_BumpMap")) runnerMat.SetTextureScale("_BumpMap", new Vector2(8f, 34f));
                if (runnerMat.HasProperty("_BumpScale")) runnerMat.SetFloat("_BumpScale", 0.55f);
                if (runnerMat.HasProperty("_Smoothness")) runnerMat.SetFloat("_Smoothness", 0.08f);
                EditorUtility.SetDirty(runnerMat);
            }

            // Upgrade restroom mirror glass cleanly without touching frames/halos, and eliminate z-fighting/shadow dots
            var metalMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_BrushedMetal.mat");
            var brassMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_SatinBrass.mat");
            var haloMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_WarmMirrorHalo.mat");

            string mirrorAssetPath = PbrMatDir + "/PBR_RestroomMirror.mat";
            var mirrorMat = AssetDatabase.LoadAssetAtPath<Material>(mirrorAssetPath);
            if (mirrorMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mirrorMat = new Material(shader);
                AssetDatabase.CreateAsset(mirrorMat, mirrorAssetPath);
            }
            mirrorMat.SetColor("_BaseColor", new Color(0.92f, 0.95f, 0.98f, 1f));
            if (mirrorMat.HasProperty("_Metallic")) mirrorMat.SetFloat("_Metallic", 1.0f);
            if (mirrorMat.HasProperty("_Smoothness")) mirrorMat.SetFloat("_Smoothness", 0.97f);
            if (mirrorMat.HasProperty("_EnvironmentReflections")) mirrorMat.SetFloat("_EnvironmentReflections", 1.0f);
            EditorUtility.SetDirty(mirrorMat);

            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                string nm = mr.name.ToLowerInvariant();
                if (!nm.Contains("mirror")) continue;

                if (nm.Contains("mirrorhalo") || nm.Contains("halo"))
                {
                    if (haloMat != null) mr.sharedMaterial = haloMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    EditorUtility.SetDirty(mr);
                    continue;
                }

                if (nm.Contains("mirrorframe") || nm.Contains("frame"))
                {
                    if (metalMat != null) mr.sharedMaterial = metalMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    EditorUtility.SetDirty(mr);
                    continue;
                }

                // True mirror glass: disable shadows to prevent edge shadow-acne dots & nudge 0.015m proud of frame/backing
                mr.sharedMaterial = mirrorMat;
                mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var pos = mr.transform.position;
                if (nm.Contains("wc_mirrorglass") && pos.z > -6.164f)
                {
                    // Frame sits at z=-6.13 (depth 0.03 -> front at -6.145). Place glass at -6.165 (0.015m proud of original -6.15).
                    pos.z = -6.165f;
                    mr.transform.position = pos;
                    EditorUtility.SetDirty(mr.transform);
                }
                EditorUtility.SetDirty(mr);
            }

            // Destroy previous runner if re-running
            var existing = GameObject.Find(RunnerRootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            var root = new GameObject(RunnerRootName).transform;

            // Main seamless corridor runner: X in [-3.30, +3.30] (width 6.6m), Z in [-10.0, +18.0] (length 28.0m)
            var runner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runner.name = "CorridorRunner_PBR";
            runner.transform.SetParent(root, false);
            runner.transform.position = new Vector3(0f, 0.010f, 4.0f);
            runner.transform.localScale = new Vector3(6.60f, 0.012f, 28.0f);
            UnityEngine.Object.DestroyImmediate(runner.GetComponent<Collider>());
            var rr = runner.GetComponent<MeshRenderer>();
            if (runnerMat != null) rr.sharedMaterial = runnerMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = true;

            // Clean architectural dark-metal + thin brass reveal border strips on left and right edges
            foreach (float side in new[] { -1f, 1f })
            {
                var border = GameObject.CreatePrimitive(PrimitiveType.Cube);
                border.name = side < 0 ? "RunnerBorder_W" : "RunnerBorder_E";
                border.transform.SetParent(root, false);
                border.transform.position = new Vector3(side * 3.34f, 0.011f, 4.0f);
                border.transform.localScale = new Vector3(0.08f, 0.013f, 28.08f);
                UnityEngine.Object.DestroyImmediate(border.GetComponent<Collider>());
                var br = border.GetComponent<MeshRenderer>();
                if (metalMat != null) br.sharedMaterial = metalMat;
                br.shadowCastingMode = ShadowCastingMode.Off;

                var accent = GameObject.CreatePrimitive(PrimitiveType.Cube);
                accent.name = side < 0 ? "RunnerBrassInlay_W" : "RunnerBrassInlay_E";
                accent.transform.SetParent(root, false);
                accent.transform.position = new Vector3(side * 3.26f, 0.012f, 4.0f);
                accent.transform.localScale = new Vector3(0.025f, 0.013f, 28.0f);
                UnityEngine.Object.DestroyImmediate(accent.GetComponent<Collider>());
                var ar = accent.GetComponent<MeshRenderer>();
                if (brassMat != null) ar.sharedMaterial = brassMat;
                ar.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void UpgradeExteriorSkyline()
        {
            var skyWarm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/MoscowCitySkyline.mat");
            var skyCool = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/MoscowCitySkyline_Cool.mat");

            int restoredGlb = 0;
            int primitiveCount = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                string nm = mr.name.ToLowerInvariant();
                if (nm.Contains("sky") && nm.Contains("dome")) continue;
                if (nm.Contains("cloud") || nm.Contains("sun") || nm.Contains("moon")) continue;

                // Restore original GLB prefab materials on skyline GLBs (and any pc_tower accidentally overridden earlier)
                // so custom UV-unwrapped skyscrapers don't show stretched vertical bands from planar MoscowCitySkyline.mat.
                string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(mr.gameObject);
                bool isGlbTowerOrPc = !string.IsNullOrEmpty(prefabPath) &&
                    (nm.Contains("skyline") || nm.Contains("tower") || prefabPath.ToLowerInvariant().Contains("skyline") || prefabPath.ToLowerInvariant().Contains("pc_tower"));
                if (isGlbTowerOrPc)
                {
                    var srcRend = PrefabUtility.GetCorrespondingObjectFromSource(mr);
                    if (srcRend != null && srcRend.sharedMaterials != null && srcRend.sharedMaterials.Length > 0)
                    {
                        mr.sharedMaterials = srcRend.sharedMaterials;
                        EditorUtility.SetDirty(mr);
                        restoredGlb++;
                    }
                    else
                    {
                        var subMats = new List<Material>();
                        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(prefabPath))
                        {
                            if (sub is Material sm) subMats.Add(sm);
                        }
                        if (subMats.Count > 0)
                        {
                            var assigned = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                            for (int i = 0; i < assigned.Length; i++)
                                assigned[i] = subMats[Mathf.Min(i, subMats.Count - 1)];
                            mr.sharedMaterials = assigned;
                            EditorUtility.SetDirty(mr);
                            restoredGlb++;
                        }
                    }
                    continue;
                }

                // Never touch interior props like pc_tower
                if (nm.Contains("pc_tower") || nm.Contains("pc")) continue;

                var b = mr.bounds;
                bool isFarOutside = Mathf.Abs(b.center.x) > 27f || Mathf.Abs(b.center.z) > 27f;
                var mf = mr.GetComponent<MeshFilter>();
                bool isPrimitiveBox = mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube";
                if (isFarOutside && isPrimitiveBox && b.size.y > 12f && (skyWarm != null || skyCool != null))
                {
                    mr.sharedMaterial = (primitiveCount % 2 == 0 ? (skyWarm ?? skyCool) : (skyCool ?? skyWarm));
                    EditorUtility.SetDirty(mr);
                    primitiveCount++;
                }
            }
            Debug.Log($"[Floor2Stanley] Exterior skyline: restored original GLB facade materials on {restoredGlb} renderers, applied MoscowCitySkyline to {primitiveCount} primitive tower(s).");
        }

        private static void PolishKitchenMicrowave()
        {
            int touched = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                string nm = mr.name.ToLowerInvariant();
                string rootNm = mr.transform.parent != null ? mr.transform.parent.name.ToLowerInvariant() : "";
                if (!nm.Contains("microwave") && !rootNm.Contains("microwave")) continue;

                // Orient microwave so its front glass door & keypad face the camera/kitchen (-X/-Z) instead of the back
                var mwRoot = (mr.transform.parent != null && rootNm.Contains("microwave")) ? mr.transform.parent : mr.transform;
                mwRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);
                EditorUtility.SetDirty(mwRoot);

                // First restore original GLB prefab materials if slot 0 was previously overwritten by PBR_WallPlaster
                var srcRend = PrefabUtility.GetCorrespondingObjectFromSource(mr);
                var mats = (srcRend != null && srcRend.sharedMaterials != null && srcRend.sharedMaterials.Length > 0)
                    ? (Material[])srcRend.sharedMaterials.Clone()
                    : (Material[])mr.sharedMaterials.Clone();

                // Ensure slot 0 (outer microwave chassis) uses clean brushed stainless steel (never wall plaster!)
                if (mats.Length > 0)
                {
                    string bodyPath = $"{PbrMatDir}/PBR_F2_Microwave_0.mat";
                    var bodyMat = AssetDatabase.LoadAssetAtPath<Material>(bodyPath);
                    var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    if (bodyMat == null)
                    {
                        bodyMat = new Material(litShader);
                        AssetDatabase.CreateAsset(bodyMat, bodyPath);
                    }
                    else if (litShader != null && bodyMat.shader != litShader)
                    {
                        bodyMat.shader = litShader;
                    }
                    bodyMat.SetTexture("_BaseMap", null);
                    bodyMat.SetTexture("_BumpMap", null);
                    bodyMat.SetColor("_BaseColor", new Color(0.56f, 0.59f, 0.63f, 1f));
                    if (bodyMat.HasProperty("_Metallic")) bodyMat.SetFloat("_Metallic", 0.45f);
                    if (bodyMat.HasProperty("_Smoothness")) bodyMat.SetFloat("_Smoothness", 0.62f);
                    EditorUtility.SetDirty(bodyMat);
                    mats[0] = bodyMat;
                }

                bool changed = true;
                for (int i = 1; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string matPath = AssetDatabase.GetAssetPath(m);
                    // Clone read-only GLB sub-asset materials into writable assets so stainless/glass tuning persists
                    if (!string.IsNullOrEmpty(matPath) && (matPath.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || AssetDatabase.IsSubAsset(m)))
                    {
                        string dstPath = $"{PbrMatDir}/PBR_F2_Microwave_{i}.mat";
                        var cloned = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
                        if (cloned == null)
                        {
                            cloned = new Material(m);
                            AssetDatabase.CreateAsset(cloned, dstPath);
                        }
                        else
                        {
                            cloned.CopyPropertiesFromMaterial(m);
                        }
                        m = cloned;
                        mats[i] = m;
                        changed = true;
                    }
                    // Tune chassis vs glossy door glass: lift crushed-black body to brushed stainless silver, keep door glass readable dark tint
                    bool isGlossyGlass = m.HasProperty("roughnessFactor") && m.GetFloat("roughnessFactor") < 0.18f;
                    foreach (string colProp in new[] { "_BaseColor", "baseColorFactor" })
                    {
                        if (!m.HasProperty(colProp)) continue;
                        Color c = m.GetColor(colProp);
                        float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                        if (isGlossyGlass)
                        {
                            if (lum < 0.16f)
                            {
                                m.SetColor(colProp, new Color(0.18f, 0.20f, 0.24f, 1f));
                                changed = true;
                            }
                        }
                        else if (lum < 0.55f)
                        {
                            m.SetColor(colProp, new Color(0.58f, 0.61f, 0.65f, 1f));
                            changed = true;
                        }
                    }
                    if (!isGlossyGlass)
                    {
                        foreach (string metProp in new[] { "_Metallic", "metallicFactor" })
                        {
                            if (m.HasProperty(metProp))
                            {
                                m.SetFloat(metProp, 0.38f);
                                changed = true;
                            }
                        }
                        if (m.HasProperty("roughnessFactor"))
                        {
                            m.SetFloat("roughnessFactor", 0.34f);
                            changed = true;
                        }
                    }
                    if (changed) EditorUtility.SetDirty(m);
                }
                if (changed)
                {
                    mr.sharedMaterials = mats;
                    EditorUtility.SetDirty(mr);
                    touched++;
                }
            }
            Debug.Log($"[Floor2Stanley] Polished {touched} kitchen microwave renderer(s) with restored stainless/glass GLB materials & front orientation.");
        }

        private static void ConfigureStaticGI()
        {
            int lightmappedCount = 0;
            int probeLitCount = 0;

            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;

                // Skip characters, NPCs, player, UI, particles, glass, exterior skyline
                string nm = mr.name.ToLowerInvariant();
                string rootNm = mr.transform.root.name.ToLowerInvariant();
                if (nm.Contains("player") || nm.Contains("hero") || nm.Contains("npc") || nm.Contains("character") ||
                    rootNm.Contains("player") || rootNm.Contains("npc") || rootNm.Contains("character") ||
                    rootNm.Contains("manager") || rootNm.Contains("canvas") || rootNm.Contains("camera"))
                {
                    continue;
                }

                // Skip exterior skyline far away so it doesn't bloat lightmap atlas
                var b = mr.bounds;
                if (Mathf.Abs(b.center.x) > 27f || Mathf.Abs(b.center.z) > 27f)
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, 0);
                    continue;
                }

                // Skip transparent glass / frosted glass from baking lightmaps (keep them crisp & clean)
                bool isTransparent = nm.Contains("glass") || nm.Contains("frosted") || nm.Contains("window") || nm.Contains("mirror");
                if (isTransparent)
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.ReflectionProbeStatic);
                    continue;
                }

                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;

                // Mark static for ContributeGI + ReflectionProbeStatic so it casts baked shadows & bounces GI!
                GameObjectUtility.SetStaticEditorFlags(mr.gameObject,
                    StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

                // Built-in Unity primitives (Cube, Quad, Plane, Cylinder, Capsule, Sphere) and meshes with UV2 can safely receive Lightmaps.
                // Imported GLB meshes without UV2 (and GLB appliances like microwave whose glTFast UV2 bakes dark blotches) receive LightProbes.
                bool isUnityPrimitive = mesh.name == "Cube" || mesh.name == "Quad" || mesh.name == "Plane" ||
                                        mesh.name == "Cylinder" || mesh.name == "Sphere" || mesh.name == "Capsule";
                bool hasUv2 = mesh.uv2 != null && mesh.uv2.Length == mesh.vertexCount;
                bool forceProbeLit = nm.Contains("microwave") || (mr.transform.parent != null && mr.transform.parent.name.ToLowerInvariant().Contains("microwave"));

                if ((isUnityPrimitive || hasUv2) && !forceProbeLit)
                {
                    mr.receiveGI = ReceiveGI.Lightmaps;
                    // Keep scaleInLightmap reasonable for small trim/books so lightmap atlas stays sharp and fast
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    var so = new SerializedObject(mr);
                    var scaleProp = so.FindProperty("m_ScaleInLightmap");
                    if (scaleProp != null)
                    {
                        scaleProp.floatValue = maxDim < 0.45f ? 0.25f : (maxDim < 1.5f ? 0.6f : 1.0f);
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    lightmappedCount++;
                }
                else
                {
                    mr.receiveGI = ReceiveGI.LightProbes;
                    probeLitCount++;
                }
            }

            Debug.Log($"[Floor2Stanley] Static GI configured: {lightmappedCount} lightmapped architectural meshes, {probeLitCount} probe-lit GLB props (all casting baked GI shadows).");
        }

        private static void BuildBakedArchitecturalLighting()
        {
            // Remove old unshadowed point light rig (the cause of white circular ceiling blobs!)
            var oldRig = GameObject.Find("F2_ArchZoneLighting");
            if (oldRig != null) UnityEngine.Object.DestroyImmediate(oldRig);

            var oldStanleyRig = GameObject.Find(BakedRigName);
            if (oldStanleyRig != null) UnityEngine.Object.DestroyImmediate(oldStanleyRig);

            // Disable any leftover stray unshadowed interior PointLights on the ceiling
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l == null || l.type == LightType.Directional) continue;
                l.gameObject.SetActive(false);
            }

            // Also slightly calm any Directional sun light so interior GI owns the mood
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    l.lightmapBakeType = LightmapBakeType.Mixed;
                    l.shadows = LightShadows.Soft;
                    l.intensity = Mathf.Min(l.intensity, 0.45f);
                }
            }

            // Bright, architectural Stanley Parable ambient & reflection balance
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(128, 134, 144, 255);
            RenderSettings.ambientEquatorColor = new Color32(138, 132, 124, 255);
            RenderSettings.ambientGroundColor = new Color32(78, 74, 68, 255);
            RenderSettings.reflectionIntensity = 1.0f;

            // Tune Post-Processing Profile (ACES, crisp contrast, subtle bloom, clean exposure)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null)
            {
                if (profile.TryGet<Tonemapping>(out var tonemap))
                {
                    tonemap.mode.Override(TonemappingMode.ACES);
                    EditorUtility.SetDirty(tonemap);
                }
                if (profile.TryGet<ColorAdjustments>(out var colorAdj))
                {
                    colorAdj.postExposure.Override(0.45f);
                    colorAdj.contrast.Override(12f);
                    colorAdj.saturation.Override(8f);
                    EditorUtility.SetDirty(colorAdj);
                }
                if (profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.threshold.Override(1.30f);
                    bloom.intensity.Override(0.14f);
                    EditorUtility.SetDirty(bloom);
                }
                EditorUtility.SetDirty(profile);
            }

            var rig = new GameObject(BakedRigName).transform;

            Color neutral3700K = new Color(1.0f, 0.96f, 0.90f);
            Color warm3000K    = new Color(1.0f, 0.90f, 0.76f);
            Color crisp4100K   = new Color(0.95f, 0.98f, 1.0f);

            // --- 1. DOWNWARD-FACING BAKED RECTANGULAR AREA LIGHTS (ZERO CEILING BLOBS!) ---
            var areaLights = new (string name, Vector3 pos, Vector2 size, Color col, float intensity, float range)[]
            {
                // Central Corridor Spine (bright clean architectural wash, zero ceiling blobs!)
                ("BA_Corridor_S",   new Vector3(  0.0f, 4.22f, -7.5f), new Vector2(2.6f, 5.6f), neutral3700K, 6.8f, 13f),
                ("BA_Corridor_MS",  new Vector3(  0.0f, 4.22f, -0.5f), new Vector2(2.6f, 5.6f), neutral3700K, 7.0f, 13f),
                ("BA_Corridor_MN",  new Vector3(  0.0f, 4.22f,  6.5f), new Vector2(2.6f, 5.6f), neutral3700K, 7.0f, 13f),
                ("BA_Corridor_N",   new Vector3(  0.0f, 4.22f, 13.5f), new Vector2(2.6f, 5.6f), neutral3700K, 6.8f, 13f),

                // Kitchen / Coffee Point (warm hospitality 3000K)
                ("BA_Kitchen_Bar",  new Vector3( 17.8f, 3.85f, 11.4f), new Vector2(3.8f, 3.4f), warm3000K,    5.8f, 12f),
                ("BA_Kitchen_Din",  new Vector3( 18.8f, 4.20f, 15.6f), new Vector2(4.0f, 3.8f), warm3000K,    5.4f, 12f),

                // Executive Meeting Room (bright conference table key + north fill + back wall fill)
                ("BA_Meeting_Tbl",  new Vector3(  6.9f, 2.98f, -4.5f), new Vector2(1.6f, 4.2f), neutral3700K, 8.2f, 12f),
                ("BA_Meeting_N",    new Vector3(  6.9f, 4.20f,  0.2f), new Vector2(3.0f, 2.6f), neutral3700K, 5.8f, 11f),
                ("BA_Meeting_S",    new Vector3(  6.9f, 3.90f, -8.2f), new Vector2(2.8f, 2.0f), warm3000K,    5.2f, 10f),

                // Restroom / WC Block (crisp clean 4100K + warm vanity mirror halo)
                ("BA_WC_Main",      new Vector3( -8.5f, 4.18f, -10.4f), new Vector2(3.4f, 4.4f), crisp4100K,  5.6f, 11f),
                ("BA_WC_Vanity",    new Vector3( -8.6f, 2.55f,  -7.6f), new Vector2(3.2f, 0.8f), warm3000K,   4.4f,  8f),

                // East Open-Space Work Clusters (crisp 4100K workplane)
                ("BA_EastOS_NW",    new Vector3( 13.5f, 4.20f, -14.2f), new Vector2(4.4f, 4.0f), crisp4100K,  5.8f, 13f),
                ("BA_EastOS_SW",    new Vector3( 13.5f, 4.20f, -20.2f), new Vector2(4.4f, 4.0f), crisp4100K,  5.8f, 13f),
                ("BA_EastOS_E",     new Vector3( 20.6f, 4.20f, -17.2f), new Vector2(4.0f, 4.8f), crisp4100K,  5.8f, 13f),

                // West Open-Space Work Clusters
                ("BA_WestOS_W",     new Vector3(-21.0f, 4.20f, -10.0f), new Vector2(3.8f, 4.8f), crisp4100K,  5.8f, 13f),
                ("BA_WestOS_E",     new Vector3(-15.0f, 4.20f, -10.0f), new Vector2(3.8f, 4.8f), crisp4100K,  5.8f, 13f),

                // Break / Lounge Zone (warm 3000K cozy pools)
                ("BA_Lounge_S",     new Vector3(  7.8f, 4.20f,   5.0f), new Vector2(4.0f, 4.4f), warm3000K,   5.5f, 12f),
                ("BA_Lounge_N",     new Vector3(  8.5f, 4.20f,  13.8f), new Vector2(4.0f, 4.0f), warm3000K,   5.6f, 12f),

                // Archive & Print Nook
                ("BA_Archive_W",    new Vector3(-12.5f, 4.20f,  -1.0f), new Vector2(4.6f, 4.6f), neutral3700K, 5.6f, 13f),
                ("BA_Archive_Far",  new Vector3(-19.5f, 4.20f,  -1.0f), new Vector2(4.0f, 4.2f), neutral3700K, 5.2f, 13f),
            };

            foreach (var a in areaLights)
            {
                var go = new GameObject(a.name);
                go.transform.SetParent(rig, false);
                go.transform.position = a.pos;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // Straight DOWN -> zero ceiling blob!
                var light = go.AddComponent<Light>();
                light.type = LightType.Rectangle;
                light.areaSize = a.size;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.color = a.col;
                light.intensity = a.intensity;
                light.range = a.range;
                light.shadows = LightShadows.Soft;
                light.bounceIntensity = 1.35f;
            }

            // Warm cozy floor lamp baked point light in Lounge
            var lampGo = new GameObject("BA_Lounge_FloorLamp");
            lampGo.transform.SetParent(rig, false);
            lampGo.transform.position = new Vector3(5.35f, 1.72f, 4.75f);
            var lampL = lampGo.AddComponent<Light>();
            lampL.type = LightType.Point;
            lampL.lightmapBakeType = LightmapBakeType.Baked;
            lampL.color = warm3000K;
            lampL.intensity = 2.6f;
            lampL.range = 6.5f;
            lampL.shadows = LightShadows.Soft;

            // Subtle warm overhead pendant fill above the Kitchen bar island (keeps microwave, pendants & stools readable)
            var islandFillGo = new GameObject("BA_Kitchen_IslandFill");
            islandFillGo.transform.SetParent(rig, false);
            islandFillGo.transform.position = new Vector3(17.10f, 2.40f, 10.95f);
            islandFillGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var islandFill = islandFillGo.AddComponent<Light>();
            islandFill.type = LightType.Rectangle;
            islandFill.areaSize = new Vector2(2.6f, 1.2f);
            islandFill.lightmapBakeType = LightmapBakeType.Baked;
            islandFill.color = warm3000K;
            islandFill.intensity = 3.4f;
            islandFill.range = 5.5f;
            islandFill.shadows = LightShadows.Soft;
            islandFill.bounceIntensity = 1.2f;

            // Gentle warm front-side fill on the -X/-Z side of the Kitchen bar island so the microwave's camera-facing side is cleanly lit
            var islandFrontGo = new GameObject("BA_Kitchen_IslandFrontFill");
            islandFrontGo.transform.SetParent(rig, false);
            islandFrontGo.transform.position = new Vector3(16.05f, 1.80f, 10.10f);
            var islandFront = islandFrontGo.AddComponent<Light>();
            islandFront.type = LightType.Point;
            islandFront.lightmapBakeType = LightmapBakeType.Baked;
            islandFront.color = warm3000K;
            islandFront.intensity = 1.25f;
            islandFront.range = 4.2f;
            islandFront.shadows = LightShadows.Soft;
            islandFront.bounceIntensity = 1.0f;

            // --- 2. DOWNWARD-POINTING MIXED SPOT LIGHTS FOR DYNAMIC CHARACTERS (ZERO CEILING BLOBS!) ---
            var mixedKeys = new (string name, Vector3 pos, float intensity)[]
            {
                ("MX_Corridor_Mid", new Vector3(0.0f, 4.15f, 2.0f), 1.4f),
                ("MX_Kitchen_Key",  new Vector3(17.5f, 4.10f, 13.0f), 1.4f),
                ("MX_OpenSpace_Key",new Vector3(15.0f, 4.15f, -16.5f), 1.4f),
            };
            foreach (var mk in mixedKeys)
            {
                var go = new GameObject(mk.name);
                go.transform.SetParent(rig, false);
                go.transform.position = mk.pos;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // Straight DOWN -> zero ceiling spot!
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 125f;
                light.innerSpotAngle = 75f;
                light.lightmapBakeType = LightmapBakeType.Mixed;
                light.color = neutral3700K;
                light.intensity = mk.intensity;
                light.range = 16f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.45f;
            }

            // --- 3. BAKED REFLECTION PROBES (INCLUDING DEDICATED RESTROOM MIRROR PROBE!) ---
            var probeSpecs = new (string name, Vector3 pos, Vector3 size, int res)[]
            {
                ("RP_Corridor_S", new Vector3( 0.0f, 2.0f, -4.0f), new Vector3(26f, 5.0f, 20f), 256),
                ("RP_Corridor_N", new Vector3( 0.0f, 2.0f, 10.0f), new Vector3(26f, 5.0f, 18f), 256),
                ("RP_Kitchen",    new Vector3(18.0f, 2.0f, 13.5f), new Vector3(14f, 5.0f, 14f), 256),
                ("RP_Restroom",   new Vector3(-8.5f, 1.8f, -9.8f), new Vector3( 8f, 4.8f,  8f), 256),
            };
            foreach (var p in probeSpecs)
            {
                var pgo = new GameObject(p.name);
                pgo.transform.SetParent(rig, false);
                pgo.transform.position = p.pos;
                var rp = pgo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked;
                rp.boxProjection = true;
                rp.size = p.size;
                rp.resolution = p.res;
                rp.intensity = 0.80f;
            }

            // --- 4. LIGHT PROBE GROUP GRID (SO ALL GLB PROPS & CHARACTERS RECEIVE BAKED GI!) ---
            var lpgGo = new GameObject("F2_LightProbeGroup");
            lpgGo.transform.SetParent(rig, false);
            var lpg = lpgGo.AddComponent<LightProbeGroup>();
            var probePositions = new List<Vector3>();
            float[] ys = { 0.55f, 1.85f, 3.25f };
            for (float x = -22f; x <= 22f; x += 4.4f)
            {
                for (float z = -22f; z <= 17f; z += 4.3f)
                {
                    foreach (float y in ys)
                        probePositions.Add(new Vector3(x, y, z));
                }
            }
            // Local kitchen bar island probes so the probe-lit microwave & stools sample crisp warm island lighting
            probePositions.Add(new Vector3(16.4f, 1.35f, 10.4f));
            probePositions.Add(new Vector3(17.0f, 1.45f, 10.9f));
            probePositions.Add(new Vector3(17.6f, 1.45f, 11.4f));
            lpg.probePositions = probePositions.ToArray();
            Debug.Log($"[Floor2Stanley] Built {areaLights.Length} baked Area lights, {probeSpecs.Length} baked ReflectionProbes, and {probePositions.Count} LightProbes.");
        }

        private static void ConfigureCameraAntiAliasing()
        {
            var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null) return;
            var urp = cam.GetUniversalAdditionalCameraData();
            if (urp != null)
            {
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                urp.antialiasingQuality = AntialiasingQuality.High;
                urp.renderPostProcessing = true;
                EditorUtility.SetDirty(urp);
            }
        }

        private static void BakeProgressiveGpuLightmaps()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, LightingSettingsPath);
            }

            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.lightmapResolution = 16f;
            settings.lightmapMaxSize = 2048;
            settings.lightmapPadding = 4;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 128;
            settings.environmentSampleCount = 64;
            settings.maxBounces = 2;
            settings.ao = true;
            settings.aoMaxDistance = 1.15f;
            settings.aoExponentIndirect = 1.25f;
            settings.aoExponentDirect = 0.55f;
            settings.denoiserTypeDirect = LightingSettings.DenoiserType.Optix;
            settings.denoiserTypeIndirect = LightingSettings.DenoiserType.Optix;
            settings.denoiserTypeAO = LightingSettings.DenoiserType.Optix;
            settings.filteringMode = LightingSettings.FilterMode.Auto;
            settings.mixedBakeMode = MixedLightingMode.Subtractive;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            Lightmapping.lightingSettings = settings;

            Debug.Log("[Floor2Stanley] Starting Progressive GPU Lightmap Bake...");
            double t0 = EditorApplication.timeSinceStartup;
            bool ok = Lightmapping.Bake();
            double dt = EditorApplication.timeSinceStartup - t0;
            Debug.Log($"[Floor2Stanley] Lightmapping.Bake() finished: ok={ok}, elapsed={dt:F1}s, lightmaps={LightmapSettings.lightmaps.Length}");
        }

        private static void CaptureScreenshots()
        {
            Directory.CreateDirectory(ShotDir);
            var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (camera == null) return;

            // Keep Baked ReflectionProbes enabled! Only temporarily disable any Realtime probes if any remain.
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var prevEnabled = new bool[probes.Length];
            for (int i = 0; i < probes.Length; i++)
            {
                prevEnabled[i] = probes[i].enabled;
                if (probes[i].mode == ReflectionProbeMode.Realtime) probes[i].enabled = false;
            }

            Vector3 origPos = camera.transform.position;
            Quaternion origRot = camera.transform.rotation;
            float origFov = camera.fieldOfView;

            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            void CompleteForwardPlusJobs()
            {
                var urpData = camera.GetUniversalAdditionalCameraData();
                var renderer = urpData != null ? urpData.scriptableRenderer : null;
                if (renderer == null) return;
                var flField = renderer.GetType().GetField("m_ForwardLights",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var fl = flField?.GetValue(renderer);
                if (fl == null) return;
                var chField = fl.GetType().GetField("m_CullingHandle",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (chField != null && chField.GetValue(fl) is Unity.Jobs.JobHandle jh)
                {
                    jh.Complete();
                    chField.SetValue(fl, jh);
                }
            }

            void Shot(string fileName, Vector3 pos, Vector3 aim, float fov)
            {
                CompleteForwardPlusJobs();
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                camera.targetTexture = rt;
                camera.aspect = 16f / 9f;
                camera.fieldOfView = fov;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                CompleteForwardPlusJobs();

                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, fileName), pixels.EncodeToPNG());
            }

            // 1. Exact same corridor angle as the user's "Before" screenshot!
            Shot("f2_stanley_corridor_after.png", new Vector3(0.0f, 2.20f, -9.2f),  new Vector3(0.0f, 1.40f,  8.0f), 66f);
            // 2. Kitchen / Coffee Point
            Shot("f2_stanley_kitchen_after.png",  new Vector3(14.3f, 2.05f, 9.9f),  new Vector3(20.2f, 1.15f, 15.8f), 68f);
            // 3. Executive Meeting Room
            Shot("f2_stanley_meeting_after.png",  new Vector3( 5.0f, 1.95f, 0.6f),  new Vector3( 7.3f, 1.10f, -7.2f), 68f);
            // 4. Restroom / WC with baked mirror reflections
            Shot("f2_stanley_restroom_after.png", new Vector3(-6.3f, 1.85f, -12.6f),new Vector3(-9.8f, 1.15f, -7.8f), 70f);

            camera.transform.SetPositionAndRotation(origPos, origRot);
            camera.fieldOfView = origFov;
            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
            for (int i = 0; i < probes.Length; i++) { if (probes[i] != null) probes[i].enabled = prevEnabled[i]; }
        }
    }
}
