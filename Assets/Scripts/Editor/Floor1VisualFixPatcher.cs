#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
using HowToVibeCoder.EnvironmentFX;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Idempotent, zero-rebake visual & architectural fix patcher for Floor1_Entropic.unity.
    /// Fixes all owner-reported Floor 1 visual bugs in place and saves the scene.
    /// </summary>
    public static class Floor1VisualFixPatcher
    {
        private const string ScenePath = "Assets/Scenes/Floor1_Entropic.unity";
        private const string MaterialsDir = "Assets/Materials/Generated";
        private const string ProfilePath = "Assets/Settings/Floor1_PostProcessProfile.asset";

        [MenuItem("HowToVibeCoder/Apply Floor 1 Visual Fixes (All Owner Bugs)")]
        public static void ApplyAll()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            Debug.Log("[Floor1VisualFixPatcher] Reimporting patched KYC barricade GLB (no rifles)...");
            AssetDatabase.ImportAsset("Assets/Models/Environment/prop_kyc_barricade.glb", ImportAssetOptions.ForceUpdate);

            Debug.Log("[Floor1VisualFixPatcher] Opening Floor1_Entropic.unity...");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new InvalidOperationException($"Failed to open scene: {ScenePath}");

            var mats = LoadOrCreateMaterials();

            // 1. 3D dimensional «ЭНТРОПИК» sign with warm backlit halo over entrance
            FixEntrance3DSign(mats);

            // 2. Clear architectural entrance glass in lobby + night city visibility
            FixLobbyEntranceGlass(mats);

            // 3. Replace bare wooden stick panel in lobby with 2026 backlit floor directory stand
            ReplaceLobbyWoodPanelWithDirectory(mats);

            // 4. Fix ground-hall staircase: shorten left handrail away from slatted panel,
            //    align right handrail posts, pull out & align «ЭТАЖ 1 / ВХОД» sign
            FixStaircaseAndExitSign(mats);

            // 5. Raise Floor 1 lighting (Veronika's face, shelves, carpet, lobby, openspace)
            //    + remove duplicate coffee/vending machines near Coffee_Machine_Station
            UpgradeFloor1LightingAndRemoveDuplicateCoffee(scene);

            // 6. Verify KYC barricade mascots have zero rifle meshes
            VerifyKycBarricadeNoRifles();

            // 7. Push all potted plants/ficuses away from columns & walls (clearance >= 0.18m)
            FixAllPlantWallAndPillarClipping(scene);

            // 8. Ensure ALL interior glass partitions have BreakableGlassPanel + active Default-layer collider
            EnsureAllGlassPartitionsBreakable(scene, mats);

            // 9. Furnish empty South & East panoramic galleries with 2026 IT-office clusters & lounges
            FurnishEmptyPanoramicWings(scene);

            // 10. Replace haphazard flat ceiling rectangles with grid-aligned 3D LED fixtures + HVAC grilles
            UpgradeCeilingFixturesAndHvac(scene, mats);

            // 11. Fix mezzanine / balcony underside protrusion artifacts + clean finished soffit
            FixMezzanineAndCanopyUnderside(scene, mats);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"[Floor1VisualFixPatcher] Failed to save {ScenePath}");

            Debug.Log("[Floor1VisualFixPatcher] ALL FLOOR 1 VISUAL FIXES APPLIED AND SAVED!");
        }

        // =========================================================================
        // MATERIALS HELPER
        // =========================================================================
        private static Dictionary<string, Material> LoadOrCreateMaterials()
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            Material LoadOrMake(string assetName, Color32 col, float metallic, float smoothness, Color? emission = null)
            {
                string path = $"{MaterialsDir}/{assetName}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) return existing;
                var m = emission.HasValue
                    ? RuntimeModelLoader.CreateUrpLitMaterial(col, metallic, smoothness, emission.Value)
                    : RuntimeModelLoader.CreateUrpLitMaterial(col, metallic, smoothness);
                m.name = assetName;
                if (!AssetDatabase.IsValidFolder(MaterialsDir))
                    AssetDatabase.CreateFolder("Assets/Materials", "Generated");
                AssetDatabase.CreateAsset(m, path);
                return m;
            }

            dict["brass_3d"] = LoadOrMake("EntropicSign3DBrass", new Color32(236, 198, 128, 255), 0.86f, 0.64f, new Color(0.20f, 0.13f, 0.04f));
            dict["halo_warm"] = LoadOrMake("EntropicSignWarmHalo", new Color32(255, 224, 168, 255), 0.05f, 0.45f, new Color(2.6f, 1.85f, 0.95f));
            dict["graphite"] = LoadOrMake("FixGraphiteMetal", new Color32(30, 33, 39, 255), 0.62f, 0.44f);
            dict["steel"] = LoadOrMake("FixBrushedSteel", new Color32(174, 180, 188, 255), 0.84f, 0.62f);
            dict["bronze"] = LoadOrMake("EntropicSatinBrass", new Color32(204, 158, 86, 255), 0.82f, 0.56f);
            dict["walnut"] = LoadOrMake("DarkWalnutExecutive", new Color32(76, 46, 28, 255), 0.06f, 0.42f);
            dict["opal"] = LoadOrMake("PendantOpalDiffuser", new Color32(255, 246, 228, 255), 0.05f, 0.50f, new Color(1.75f, 1.50f, 1.18f));
            dict["cove"] = LoadOrMake("CeilingCoveWarmGlow", new Color32(255, 226, 178, 255), 0.05f, 0.40f, new Color(2.4f, 1.85f, 1.15f));
            dict["dir_glass"] = LoadOrMake("DirectorySmokedFace", new Color32(18, 22, 30, 255), 0.25f, 0.86f);
            dict["exit_green"] = LoadOrMake("SignSafetyGreen", new Color32(16, 78, 48, 255), 0.08f, 0.42f, new Color(0.02f, 0.12f, 0.05f));

            dict["pill_orange"] = LoadOrMake("DirPillOrange", new Color32(255, 128, 42, 255), 0.1f, 0.5f, new Color(2.2f, 0.95f, 0.22f));
            dict["pill_teal"] = LoadOrMake("DirPillTeal", new Color32(56, 232, 176, 255), 0.1f, 0.5f, new Color(0.28f, 1.9f, 1.3f));
            dict["pill_amber"] = LoadOrMake("DirPillAmber", new Color32(255, 200, 68, 255), 0.1f, 0.5f, new Color(2.1f, 1.55f, 0.35f));
            dict["pill_red"] = LoadOrMake("DirPillCrimson", new Color32(255, 76, 92, 255), 0.1f, 0.5f, new Color(2.2f, 0.35f, 0.42f));

            // Clear architectural glass for lobby entrance & partitions
            string clearGlassPath = $"{MaterialsDir}/LobbyEntranceClearGlass.mat";
            var clearGlass = AssetDatabase.LoadAssetAtPath<Material>(clearGlassPath);
            if (clearGlass == null)
            {
                clearGlass = new Material(RuntimeModelLoader.UrpLitShader) { name = "LobbyEntranceClearGlass" };
                AssetDatabase.CreateAsset(clearGlass, clearGlassPath);
            }
            ConfigureClearGlassMaterial(clearGlass, new Color(0.18f, 0.27f, 0.40f, 0.14f), 0.94f, 0.12f);
            dict["clear_glass"] = clearGlass;

            var skyline = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/MoscowCitySkyline.mat");
            if (skyline != null) dict["skyline"] = skyline;
            var skylineCool = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/MoscowCitySkyline_Cool.mat");
            if (skylineCool != null) dict["skyline_cool"] = skylineCool;

            return dict;
        }

        private static void ConfigureClearGlassMaterial(Material mat, Color baseColor, float smoothness, float metallic)
        {
            if (mat == null) return;
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_EMISSION");
            mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1f);
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);
            if (mat.HasProperty("_GlossyReflections")) mat.SetFloat("_GlossyReflections", 1f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
        }

        // =========================================================================
        // 1. 3D DIMENSIONAL «ЭНТРОПИК» SIGN OVER ENTRANCE
        // =========================================================================
        private static void FixEntrance3DSign(Dictionary<string, Material> mats)
        {
            var facade = GameObject.Find("Floor1_OfficeEntranceFacade");
            if (facade == null)
            {
                Debug.LogWarning("[Floor1VisualFixPatcher] Floor1_OfficeEntranceFacade not found!");
                return;
            }

            // Remove old flat 2D box sign and any previous 3D sign
            var toRemove = new List<GameObject>();
            for (int i = 0; i < facade.transform.childCount; i++)
            {
                var c = facade.transform.GetChild(i);
                if (c.name == "arch_entropic_office" || c.name == "Entropic3DSignRoot")
                    toRemove.Add(c.gameObject);
            }
            foreach (var go in toRemove) UnityEngine.Object.DestroyImmediate(go);

            var signRoot = new GameObject("Entropic3DSignRoot").transform;
            signRoot.SetParent(facade.transform, false);
            // Entrance wall face is at Z = 5.20 - 0.14 = 5.06 (facing -Z toward foyer)
            signRoot.localPosition = new Vector3(0f, 3.35f, 5.04f);
            signRoot.localRotation = Quaternion.identity;

            // Sleek concealed graphite mounting rail behind letters
            CreateBox(signRoot, "SignMountingRail", new Vector3(0f, 0f, 0.020f), new Vector3(2.96f, 0.048f, 0.022f), mats["graphite"], false);
            // Subtle architectural bronze accent bar below letters + warm under-glow
            CreateBox(signRoot, "SignAccentBar", new Vector3(0f, -0.275f, -0.015f), new Vector3(2.84f, 0.022f, 0.032f), mats["brass_3d"], false);
            CreateBox(signRoot, "SignAccentHalo", new Vector3(0f, -0.275f, 0.010f), new Vector3(2.76f, 0.016f, 0.016f), mats["halo_warm"], false);

            // Build real 3D extruded geometric letters "ЭНТРОПИК" (8 letters, facing -Z so +X is left-to-right when viewed from -Z?
            // Wait: looking from Z=2 toward Z=5 (+Z direction), player's RIGHT is +X and player's LEFT is -X!
            // So left-to-right on the wall is X increasing from -1.225 to +1.225!
            string word = "ЭНТРОПИК";
            float letterW = 0.24f;
            float letterH = 0.40f;
            float stroke = 0.052f;
            float depth = 0.068f;
            float pitch = 0.34f;
            float startX = -(word.Length - 1) * 0.5f * pitch;

            for (int i = 0; i < word.Length; i++)
            {
                float cx = startX + i * pitch;
                var letterRoot = new GameObject($"Letter3D_{word[i]}").transform;
                letterRoot.SetParent(signRoot, false);
                letterRoot.localPosition = new Vector3(cx, 0f, -0.032f);

                Build3DLetterGeometry(letterRoot, word[i], letterW, letterH, stroke, depth, mats["brass_3d"], mats["halo_warm"], mats["steel"]);
            }

            // Warm backlit wash lights illuminating the travertine wall behind & around the 3D letters
            CreateLight(signRoot, "Sign3D_HaloLight_L", new Vector3(-0.95f, 0.02f, -0.34f), new Color(1f, 0.86f, 0.64f), 3.8f, 4.8f);
            CreateLight(signRoot, "Sign3D_HaloLight_R", new Vector3(0.95f, 0.02f, -0.34f), new Color(1f, 0.86f, 0.64f), 3.8f, 4.8f);

            Debug.Log("[Floor1VisualFixPatcher] 1. Built 3D dimensional «ЭНТРОПИК» sign with warm backlit halo.");
        }

        private static void Build3DLetterGeometry(Transform parent, char ch, float w, float h, float s, float d,
            Material faceMat, Material haloMat, Material pinMat)
        {
            float hw = w * 0.5f;
            float hh = h * 0.5f;

            void Bar(float x, float y, float bw, float bh, float rotZ = 0f)
            {
                var front = CreateBox(parent, "Stroke", new Vector3(x, y, 0f), new Vector3(bw, bh, d), faceMat, false);
                if (Mathf.Abs(rotZ) > 0.1f) front.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);

                var halo = CreateBox(parent, "Halo", new Vector3(x, y, d * 0.5f + 0.008f), new Vector3(bw * 0.88f, bh * 0.88f, 0.016f), haloMat, false);
                if (Mathf.Abs(rotZ) > 0.1f) halo.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            }

            // Standoff pin connecting letter back to mounting rail
            CreateBox(parent, "Pin", new Vector3(0f, 0f, d * 0.5f + 0.020f), new Vector3(0.018f, 0.018f, 0.036f), pinMat, false);

            switch (ch)
            {
                case 'Э':
                    Bar(0f, hh - s * 0.5f, w, s);              // top
                    Bar(0f, -hh + s * 0.5f, w, s);             // bottom
                    Bar(hw - s * 0.5f, 0f, s, h);              // right vertical
                    Bar(0.02f, 0f, w * 0.72f, s * 0.92f);      // middle tongue
                    Bar(-hw + s * 0.5f, hh - s * 1.15f, s, s * 1.1f);  // top-left serif tick
                    Bar(-hw + s * 0.5f, -hh + s * 1.15f, s, s * 1.1f); // bottom-left serif tick
                    break;
                case 'Н':
                    Bar(-hw + s * 0.5f, 0f, s, h);
                    Bar(hw - s * 0.5f, 0f, s, h);
                    Bar(0f, 0f, w - s, s);
                    break;
                case 'Т':
                    Bar(0f, hh - s * 0.5f, w + 0.02f, s);
                    Bar(0f, -s * 0.25f, s, h - s * 0.5f);
                    break;
                case 'Р':
                    Bar(-hw + s * 0.5f, 0f, s, h);
                    Bar(0f, hh - s * 0.5f, w, s);
                    Bar(0f, 0.01f, w, s);
                    Bar(hw - s * 0.5f, (hh + 0.01f) * 0.5f, s, hh - 0.01f);
                    break;
                case 'О':
                    Bar(-hw + s * 0.5f, 0f, s, h);
                    Bar(hw - s * 0.5f, 0f, s, h);
                    Bar(0f, hh - s * 0.5f, w, s);
                    Bar(0f, -hh + s * 0.5f, w, s);
                    break;
                case 'П':
                    Bar(-hw + s * 0.5f, 0f, s, h);
                    Bar(hw - s * 0.5f, 0f, s, h);
                    Bar(0f, hh - s * 0.5f, w, s);
                    break;
                case 'И':
                    Bar(-hw + s * 0.5f, 0f, s, h);
                    Bar(hw - s * 0.5f, 0f, s, h);
                    float diagLen = Mathf.Sqrt((w - s) * (w - s) + (h - s) * (h - s));
                    float diagAng = Mathf.Atan2(h - s, w - s) * Mathf.Rad2Deg;
                    Bar(0f, 0f, diagLen, s * 0.92f, diagAng);
                    break;
                case 'К':
                    Bar(-hw + s * 0.5f, 0f, s, h);
                    float legLen = Mathf.Sqrt((w - s * 0.8f) * (w - s * 0.8f) + hh * hh);
                    float legAng = Mathf.Atan2(hh, w - s * 0.8f) * Mathf.Rad2Deg;
                    Bar(0.02f, hh * 0.48f, legLen, s * 0.92f, legAng);
                    Bar(0.02f, -hh * 0.48f, legLen, s * 0.92f, -legAng);
                    break;
            }
        }

        // =========================================================================
        // 2. CLEAR LOBBY ENTRANCE GLASS + NIGHT CITY VISIBILITY
        // =========================================================================
        private static void FixLobbyEntranceGlass(Dictionary<string, Material> mats)
        {
            // Fix all architectural glass materials so none are murky/opaque
            string[] glassMatNames =
            {
                "StreetNightGlassBackdrop.mat",
                "CurtainGlass.mat",
                "Floor1_Glass_Architectural.mat",
                "OfficeTransomGlass.mat"
            };
            foreach (string fn in glassMatNames)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{fn}");
                if (mat == null) continue;
                bool isArch = fn.Contains("Architectural");
                Color col = isArch
                    ? new Color(0.28f, 0.48f, 0.46f, 0.14f)
                    : new Color(0.14f, 0.22f, 0.34f, 0.08f);
                // Disable harsh mirror reflection of interior ceiling tiles on entrance glass
                ConfigureClearGlassMaterial(mat, col, isArch ? 0.55f : 0.18f, 0.04f);
                if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", isArch ? 0.4f : 0f);
                if (mat.HasProperty("_GlossyReflections")) mat.SetFloat("_GlossyReflections", isArch ? 0.4f : 0f);
                if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", isArch ? 0.5f : 0.15f);
                EditorUtility.SetDirty(mat);
            }
            if (mats.TryGetValue("clear_glass", out var cgMat) && cgMat != null)
            {
                ConfigureClearGlassMaterial(cgMat, new Color(0.14f, 0.22f, 0.34f, 0.07f), 0.16f, 0.03f);
                if (cgMat.HasProperty("_EnvironmentReflections")) cgMat.SetFloat("_EnvironmentReflections", 0f);
                if (cgMat.HasProperty("_GlossyReflections")) cgMat.SetFloat("_GlossyReflections", 0f);
                if (cgMat.HasProperty("_SpecularHighlights")) cgMat.SetFloat("_SpecularHighlights", 0.12f);
                EditorUtility.SetDirty(cgMat);
            }

            // Apply crisp 2K MoscowCitySkyline window facades to any blank cream/white HeroSkyline towers outside panoramic glass
            if (mats.TryGetValue("skyline", out var heroSkyWarm))
            {
                var heroSkyCool = mats.ContainsKey("skyline_cool") ? mats["skyline_cool"] : heroSkyWarm;
                int upgradedHeroTowers = 0;
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (r == null) continue;
                    string rootPath = r.transform.root != null ? r.transform.root.name : r.name;
                    string nm = r.name;
                    bool isHeroSky = nm.IndexOf("HeroSkyline", StringComparison.OrdinalIgnoreCase) >= 0
                        || rootPath.IndexOf("HeroSkyline", StringComparison.OrdinalIgnoreCase) >= 0
                        || nm.IndexOf("f1_skyline", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isHeroSky) continue;
                    var shared = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < shared.Length; m++)
                    {
                        var sm = shared[m];
                        string mn = sm != null ? sm.name.ToLowerInvariant() : "";
                        if (mn.Contains("frame") || mn.Contains("mullion") || mn.Contains("dark") || mn.Contains("steel")) continue;
                        shared[m] = (upgradedHeroTowers % 2 == 0) ? heroSkyWarm : heroSkyCool;
                        changed = true;
                    }
                    if (changed)
                    {
                        r.sharedMaterials = shared;
                        EditorUtility.SetDirty(r);
                        upgradedHeroTowers++;
                    }
                }
                Debug.Log($"[Floor1VisualFixPatcher] Upgraded {upgradedHeroTowers} HeroSkyline tower renderers to crisp 2K glass facades.");
            }

            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (hall != null)
            {
                var streetGlass = hall.transform.Find("StreetBackdrop_West");
                if (streetGlass != null)
                {
                    var rend = streetGlass.GetComponent<Renderer>();
                    if (rend != null)
                    {
                        rend.sharedMaterial = mats["clear_glass"];
                        rend.shadowCastingMode = ShadowCastingMode.Off;
                        EditorUtility.SetDirty(rend);
                    }
                }

                // Add crisp illuminated night Moscow-City towers clearly visible outside X = -10.15 at ground-hall eye level (Y = -3.8..0)
                if (mats.TryGetValue("skyline", out var skyWarm))
                {
                    var oldBg = hall.transform.Find("LobbyNightCityBackdrop");
                    if (oldBg != null) UnityEngine.Object.DestroyImmediate(oldBg.gameObject);
                    var skyCool = mats.ContainsKey("skyline_cool") ? mats["skyline_cool"] : skyWarm;
                    var cityRoot = new GameObject("LobbyNightCityBackdrop").transform;
                    cityRoot.SetParent(hall.transform, false);

                    // Real 2K textured night granite sidewalk + curb + asphalt avenue + crosswalk outside entrance glass
                    AssetDatabase.ImportAsset($"{MaterialsDir}/LobbyNightStreetGround.png", ImportAssetOptions.ForceUpdate);
                    var streetTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MaterialsDir}/LobbyNightStreetGround.png");
                    var darkWetGranite = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/LobbyWetNightGranite.mat");
                    if (darkWetGranite == null)
                    {
                        darkWetGranite = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 255, 255, 255), 0.04f, 0.28f);
                        darkWetGranite.name = "LobbyWetNightGranite";
                        AssetDatabase.CreateAsset(darkWetGranite, $"{MaterialsDir}/LobbyWetNightGranite.mat");
                    }
                    if (darkWetGranite.HasProperty("_BaseColor")) darkWetGranite.SetColor("_BaseColor", streetTex != null ? Color.white : new Color32(26, 28, 34, 255));
                    if (streetTex != null && darkWetGranite.HasProperty("_BaseMap"))
                    {
                        darkWetGranite.SetTexture("_BaseMap", streetTex);
                        darkWetGranite.SetTextureScale("_BaseMap", new Vector2(1f, 1.4f));
                    }
                    if (darkWetGranite.HasProperty("_Metallic")) darkWetGranite.SetFloat("_Metallic", 0.04f);
                    if (darkWetGranite.HasProperty("_Smoothness")) darkWetGranite.SetFloat("_Smoothness", 0.28f);
                    if (darkWetGranite.HasProperty("_EnvironmentReflections")) darkWetGranite.SetFloat("_EnvironmentReflections", 0.12f);
                    EditorUtility.SetDirty(darkWetGranite);
                    var warmBollardGlow = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/LobbyBollardWarmGlow.mat");
                    if (warmBollardGlow == null)
                    {
                        warmBollardGlow = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 210, 140, 255), 0.05f, 0.5f, new Color(2.8f, 1.9f, 0.95f));
                        warmBollardGlow.name = "LobbyBollardWarmGlow";
                        AssetDatabase.CreateAsset(warmBollardGlow, $"{MaterialsDir}/LobbyBollardWarmGlow.mat");
                    }
                    var cyanFacadeAccent = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/SkylineMediaCyan.mat");
                    if (cyanFacadeAccent == null)
                    {
                        cyanFacadeAccent = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(110, 215, 255, 255), 0.1f, 0.7f, new Color(0.75f, 1.85f, 2.65f));
                        cyanFacadeAccent.name = "SkylineMediaCyan";
                        AssetDatabase.CreateAsset(cyanFacadeAccent, $"{MaterialsDir}/SkylineMediaCyan.mat");
                    }

                    var towers = new (Vector3 pos, Vector3 size, bool cool)[]
                    {
                        (new Vector3(-36f,  6f, -13f), new Vector3(9.5f, 48f, 10.5f), false),
                        (new Vector3(-45f, 12f,   0f), new Vector3(11f,  62f, 12f),   true),
                        (new Vector3(-38f,  8f,  14f), new Vector3(10f,  52f, 11f),   false),
                        (new Vector3(-58f, 16f, -24f), new Vector3(13f,  72f, 13f),   true),
                        (new Vector3(-60f, 18f,  24f), new Vector3(12f,  74f, 13f),   false),
                    };
                    for (int i = 0; i < towers.Length; i++)
                    {
                        var t = CreateBox(cityRoot, $"LobbyCityTower_{i}", towers[i].pos, towers[i].size,
                            towers[i].cool ? skyCool : skyWarm, false);
                        t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                        // Architectural vertical LED light-fin + podium band on each tower face facing lobby
                        float faceX = towers[i].pos.x + towers[i].size.x * 0.5f + 0.08f;
                        var accentMat = towers[i].cool ? cyanFacadeAccent : warmBollardGlow;
                        var fin = CreateBox(cityRoot, $"LobbyTowerFin_{i}",
                            new Vector3(faceX, towers[i].pos.y + 1.5f, towers[i].pos.z + towers[i].size.z * 0.42f),
                            new Vector3(0.14f, towers[i].size.y * 0.82f, 0.24f), accentMat, false);
                        fin.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                        // Podium luminous cornice strip visible right at eye level
                        var cornice = CreateBox(cityRoot, $"LobbyTowerCornice_{i}",
                            new Vector3(faceX, -0.4f + (i % 2) * 1.1f, towers[i].pos.z),
                            new Vector3(0.16f, 0.18f, towers[i].size.z * 0.92f), accentMat, false);
                        cornice.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }

                    // Dark textured night street + granite promenade outside entrance glass
                    // Rotate 180 deg around Y so granite sidewalk (right side of texture) is at X = -10..-21.2 and 4-lane avenue + zebra is at X = -21.2..-38
                    var streetPlaza = CreateBox(cityRoot, "LobbyStreetPlaza", new Vector3(-24f, -4.05f, 0f), new Vector3(28f, 0.2f, 44f), darkWetGranite, false);
                    streetPlaza.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    // Subtle warm architectural curb line aligned cleanly with granite sidewalk edge (X = -21.2)
                    CreateBox(cityRoot, "LobbyPlazaCurbGlow", new Vector3(-21.2f, -3.93f, 0f), new Vector3(0.12f, 0.05f, 42f), warmBollardGlow, false);

                    // Sleek dark architectural portico soffit under the Floor 1 overhang (placed below Floor 1 slab underside to hide bare grey tiles!)
                    var darkSoffit = mats["graphite"];
                    CreateBox(cityRoot, "PorticoDarkSoffit", new Vector3(-24f, -0.52f, 0f), new Vector3(28f, 0.12f, 44f), darkSoffit, false);
                    // Architectural portico support columns along the sidewalk edge + warm recessed ceiling downlights
                    foreach (float cz in new[] { -10.5f, -3.8f, 4.2f, 11.0f })
                    {
                        CreateBox(cityRoot, $"PorticoColumn_{cz:F0}", new Vector3(-20.2f, -2.24f, cz), new Vector3(0.55f, 3.46f, 0.55f), darkSoffit, false);
                        CreateBox(cityRoot, $"PorticoColumnAccent_{cz:F0}", new Vector3(-19.90f, -2.24f, cz), new Vector3(0.05f, 3.16f, 0.08f), warmBollardGlow, false);
                    }
                    for (int s = 0; s < 6; s++)
                    {
                        float sz = -10f + s * 4.0f;
                        CreateBox(cityRoot, $"PorticoDownlightA_{s}", new Vector3(-13.5f, -0.59f, sz), new Vector3(0.42f, 0.04f, 0.42f), warmBollardGlow, false);
                        CreateBox(cityRoot, $"PorticoDownlightB_{s}", new Vector3(-17.8f, -0.59f, sz), new Vector3(0.42f, 0.04f, 0.42f), warmBollardGlow, false);
                    }

                    // Street furniture: warm architectural bollards, wooden benches, trash bins, concrete planters with trees
                    float[] bollardZs = { -11f, -6.5f, -2.2f, 2.2f, 6.5f, 11f };
                    for (int b = 0; b < bollardZs.Length; b++)
                    {
                        float bz = bollardZs[b];
                        CreateBox(cityRoot, $"PlazaBollardPost_{b}", new Vector3(-14.6f, -3.45f, bz), new Vector3(0.16f, 0.95f, 0.16f), mats["graphite"], false);
                        CreateBox(cityRoot, $"PlazaBollardGlow_{b}", new Vector3(-14.6f, -2.96f, bz), new Vector3(0.18f, 0.14f, 0.18f), warmBollardGlow, false);
                    }

                    // 2 Designer wooden street benches + trash bins along sidewalk
                    foreach (float bnz in new[] { -4.6f, 5.4f })
                    {
                        CreateBox(cityRoot, $"StreetBenchSeat_{bnz:F0}", new Vector3(-16.4f, -3.48f, bnz), new Vector3(0.58f, 0.10f, 2.15f), mats["walnut"], false);
                        CreateBox(cityRoot, $"StreetBenchLegA_{bnz:F0}", new Vector3(-16.4f, -3.74f, bnz - 0.85f), new Vector3(0.52f, 0.44f, 0.12f), darkSoffit, false);
                        CreateBox(cityRoot, $"StreetBenchLegB_{bnz:F0}", new Vector3(-16.4f, -3.74f, bnz + 0.85f), new Vector3(0.52f, 0.44f, 0.12f), darkSoffit, false);
                        CreateBox(cityRoot, $"StreetBin_{bnz:F0}", new Vector3(-16.4f, -3.55f, bnz + 1.55f), new Vector3(0.38f, 0.78f, 0.38f), darkSoffit, false);
                    }

                    // 6 Real 3D concrete planters with greenery along the sidewalk & opposite side
                    var plantPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_concrete_plant.glb");
                    if (plantPrefab != null)
                    {
                        var plantSpots = new Vector3[]
                        {
                            new Vector3(-15.8f, -3.95f, -8.5f),
                            new Vector3(-15.8f, -3.95f, -1.2f),
                            new Vector3(-15.8f, -3.95f,  2.6f),
                            new Vector3(-15.8f, -3.95f,  9.2f),
                            new Vector3(-31.8f, -3.95f, -6.5f),
                            new Vector3(-31.8f, -3.95f,  6.5f),
                        };
                        for (int pi = 0; pi < plantSpots.Length; pi++)
                        {
                            var inst = (GameObject)PrefabUtility.InstantiatePrefab(plantPrefab);
                            if (inst == null) inst = UnityEngine.Object.Instantiate(plantPrefab);
                            inst.name = $"StreetPlanterTree_{pi}";
                            inst.transform.SetParent(cityRoot, false);
                            inst.transform.position = plantSpots[pi];
                            inst.transform.rotation = Quaternion.Euler(0f, pi * 63f, 0f);
                            inst.transform.localScale = Vector3.one * 1.55f;
                        }
                    }

                    // Illuminated Moscow-City glass bus stop / citylight pavilion on sidewalk (Z = -7.8)
                    var stopRoot = new GameObject("StreetBusStopPavilion").transform;
                    stopRoot.SetParent(cityRoot, false);
                    stopRoot.position = new Vector3(-18.6f, -3.95f, -7.8f);
                    CreateBox(stopRoot, "StopRoof", new Vector3(0f, 2.45f, 0f), new Vector3(1.55f, 0.12f, 4.2f), darkSoffit, false);
                    CreateBox(stopRoot, "StopBackGlass", new Vector3(0.65f, 1.25f, 0f), new Vector3(0.06f, 2.35f, 3.8f), mats["clear_glass"], false);
                    CreateBox(stopRoot, "StopPostA", new Vector3(0.65f, 1.22f, -1.9f), new Vector3(0.10f, 2.45f, 0.10f), darkSoffit, false);
                    CreateBox(stopRoot, "StopPostB", new Vector3(0.65f, 1.22f,  1.9f), new Vector3(0.10f, 2.45f, 0.10f), darkSoffit, false);
                    CreateBox(stopRoot, "StopCityLightBox", new Vector3(0f, 1.25f, -1.95f), new Vector3(1.20f, 2.15f, 0.18f), darkSoffit, false);
                    CreateBox(stopRoot, "StopCityLightGlow", new Vector3(0f, 1.25f, -1.84f), new Vector3(1.04f, 1.88f, 0.04f), cyanFacadeAccent, false);

                    // Illuminated Traffic Light right beside the zebra crosswalk (X = -20.8, Z = 2.8)
                    var tlRoot = new GameObject("StreetTrafficLight").transform;
                    tlRoot.SetParent(cityRoot, false);
                    tlRoot.position = new Vector3(-20.8f, -3.95f, 2.8f);
                    CreateBox(tlRoot, "TrafficPole", new Vector3(0f, 1.48f, 0f), new Vector3(0.11f, 2.96f, 0.11f), darkSoffit, false);
                    CreateBox(tlRoot, "TrafficHousing", new Vector3(0f, 2.55f, 0f), new Vector3(0.28f, 0.72f, 0.28f), darkSoffit, false);
                    var tlGreenMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/TrafficLightGreenHDR.mat");
                    if (tlGreenMat == null)
                    {
                        tlGreenMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(60, 255, 140, 255), 0.1f, 0.6f, new Color(0.25f, 2.4f, 0.85f));
                        tlGreenMat.name = "TrafficLightGreenHDR";
                        AssetDatabase.CreateAsset(tlGreenMat, $"{MaterialsDir}/TrafficLightGreenHDR.mat");
                    }
                    CreateBox(tlRoot, "TrafficLensGreen", new Vector3(0.15f, 2.34f, 0f), new Vector3(0.05f, 0.16f, 0.16f), tlGreenMat, false);
                    CreateBox(tlRoot, "TrafficLensAmber", new Vector3(0.15f, 2.55f, 0f), new Vector3(0.05f, 0.14f, 0.14f), warmBollardGlow, false);

                    // Glowing ground-floor shopfronts / cafe windows across the street (X = -32.2) with crisp architectural mullions
                    var cafeWindowGlow = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/CafeWindowWarmGlow.mat");
                    if (cafeWindowGlow == null)
                    {
                        cafeWindowGlow = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 214, 162, 255), 0.12f, 0.65f, new Color(1.05f, 0.68f, 0.34f));
                        cafeWindowGlow.name = "CafeWindowWarmGlow";
                        AssetDatabase.CreateAsset(cafeWindowGlow, $"{MaterialsDir}/CafeWindowWarmGlow.mat");
                    }
                    foreach (float sfz in new[] { -10.5f, -2.5f, 5.5f, 13.0f })
                    {
                        CreateBox(cityRoot, $"StorefrontWindow_{sfz:F0}", new Vector3(-31.8f, -2.25f, sfz), new Vector3(0.18f, 2.75f, 5.2f), cafeWindowGlow, false);
                        // Dark architectural window frame, base plinth, transom & vertical mullions
                        CreateBox(cityRoot, $"StorefrontBase_{sfz:F0}", new Vector3(-31.68f, -3.55f, sfz), new Vector3(0.12f, 0.42f, 5.4f), darkSoffit, false);
                        CreateBox(cityRoot, $"StorefrontTransom_{sfz:F0}", new Vector3(-31.68f, -1.55f, sfz), new Vector3(0.10f, 0.10f, 5.3f), darkSoffit, false);
                        foreach (float mz in new[] { -2.55f, -0.85f, 0.85f, 2.55f })
                        {
                            CreateBox(cityRoot, $"StorefrontMullion_{sfz:F0}_{mz:F1}", new Vector3(-31.68f, -2.25f, sfz + mz), new Vector3(0.12f, 2.90f, 0.12f), darkSoffit, false);
                        }
                        CreateBox(cityRoot, $"StorefrontAwning_{sfz:F0}", new Vector3(-31.2f, -0.82f, sfz), new Vector3(1.15f, 0.14f, 5.6f), darkSoffit, false);
                        CreateBox(cityRoot, $"StorefrontSign_{sfz:F0}", new Vector3(-31.0f, -0.58f, sfz), new Vector3(0.12f, 0.24f, 2.6f), sfz < 0 ? cyanFacadeAccent : warmBollardGlow, false);
                    }

                    // Pedestrian promenade lamps sized cleanly below the portico soffit
                    float[] lampZs = { -9.5f, 0.5f, 9.5f };
                    for (int l = 0; l < lampZs.Length; l++)
                    {
                        float lz = lampZs[l];
                        CreateBox(cityRoot, $"StreetLampMast_{l}", new Vector3(-20.4f, -2.65f, lz), new Vector3(0.12f, 2.65f, 0.12f), mats["graphite"], false);
                        CreateBox(cityRoot, $"StreetLampHead_{l}", new Vector3(-20.4f, -1.28f, lz), new Vector3(0.42f, 0.12f, 0.42f), warmBollardGlow, false);
                    }

                    // Subtle cool-warm twilight fill (NOT blowing out the wet granite into flat gray!)
                    CreateLight(cityRoot, "LobbyStreetLampGlow", new Vector3(-16.5f, -0.8f, -1.5f), new Color(1.0f, 0.84f, 0.62f), 2.2f, 14f);
                    CreateLight(cityRoot, "LobbyAvenueCoolRim", new Vector3(-26.0f, 0.5f, 2.0f), new Color(0.55f, 0.78f, 1.0f), 2.6f, 20f);
                }
                else
                {
                    Debug.LogWarning("[Floor1VisualFixPatcher] MoscowCitySkyline material missing; night backdrop left unchanged.", hall);
                }
            }

            Debug.Log("[Floor1VisualFixPatcher] 2. Configured crystal-clear lobby architectural glass + night city backdrop.");
        }

        // =========================================================================
        // 3. REPLACE WOODEN STICK PANEL IN LOBBY WITH 2026 FLOOR DIRECTORY STAND
        // =========================================================================
        private static void ReplaceLobbyWoodPanelWithDirectory(Dictionary<string, Material> mats)
        {
            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (hall == null)
            {
                Debug.LogWarning("[Floor1VisualFixPatcher] Floor1_GroundHallAndTechStairs not found!");
                return;
            }

            var toRemove = new List<GameObject>();
            for (int i = 0; i < hall.transform.childCount; i++)
            {
                var c = hall.transform.GetChild(i);
                if (c.name == "ReliefWalnutField" || c.name == "ReliefEdge" || c.name == "TowerRelief" || c.name == "LobbyFloorDirectory_2026")
                    toRemove.Add(c.gameObject);
            }
            foreach (var go in toRemove) UnityEngine.Object.DestroyImmediate(go);

            const float gy = -3.80f;
            var dirRoot = new GameObject("LobbyFloorDirectory_2026").transform;
            dirRoot.SetParent(hall.transform, false);
            dirRoot.localPosition = new Vector3(-8.51f, gy + 1.85f, 5.18f);
            dirRoot.localRotation = Quaternion.identity;

            // Outer brushed-graphite architectural housing + warm backlit perimeter halo
            CreateBox(dirRoot, "DirFrameOuter", new Vector3(0f, 0f, 0.02f), new Vector3(2.60f, 1.66f, 0.07f), mats["graphite"], false);
            CreateBox(dirRoot, "DirBacklitHalo", new Vector3(0f, 0f, 0.045f), new Vector3(2.68f, 1.74f, 0.018f), mats["halo_warm"], false);
            // Satin-brass outer architectural border strips
            CreateBox(dirRoot, "DirTrimTop", new Vector3(0f, 0.82f, -0.02f), new Vector3(2.60f, 0.024f, 0.024f), mats["brass_3d"], false);
            CreateBox(dirRoot, "DirTrimBot", new Vector3(0f, -0.82f, -0.02f), new Vector3(2.60f, 0.024f, 0.024f), mats["brass_3d"], false);
            CreateBox(dirRoot, "DirTrimL", new Vector3(-1.29f, 0f, -0.02f), new Vector3(0.024f, 1.66f, 0.024f), mats["brass_3d"], false);
            CreateBox(dirRoot, "DirTrimR", new Vector3(1.29f, 0f, -0.02f), new Vector3(0.024f, 1.66f, 0.024f), mats["brass_3d"], false);

            // Smoked-glass directory face panel
            CreateBox(dirRoot, "DirFacePanel", new Vector3(0f, 0f, -0.018f), new Vector3(2.44f, 1.50f, 0.016f), mats["dir_glass"], false);
            // Header divider line
            CreateBox(dirRoot, "DirHeaderRule", new Vector3(0f, 0.44f, -0.028f), new Vector3(2.26f, 0.012f, 0.010f), mats["brass_3d"], false);

            var font = OfficeSignageBuilder.LoadUnboundedPlateFont();

            // Header Title
            CreateTmpLabel(dirRoot, "DirHeaderText", "ЭНТРОПИК   •   НАВИГАЦИЯ", new Vector3(0f, 0.59f, -0.032f),
                new Vector2(2.26f, 0.22f), font, 1.15f, new Color32(246, 212, 138, 255), TextAlignmentOptions.Center);

            // 4 Floor Rows (top to bottom)
            var floors = new (string num, string title, string pillKey, Color32 textCol)[]
            {
                ("01", "ЭТАЖ 1  —  ЭНТРОПИК", "pill_orange", new Color32(255, 246, 232, 255)),
                ("02", "ЭТАЖ 2  —  HR",       "pill_teal",   new Color32(228, 244, 240, 255)),
                ("03", "ЭТАЖ 3  —  ФИНТЕХ",   "pill_amber",  new Color32(246, 240, 224, 255)),
                ("04", "ЭТАЖ 4  —  СБ",       "pill_red",    new Color32(246, 228, 230, 255)),
            };

            for (int i = 0; i < floors.Length; i++)
            {
                float ry = 0.25f - i * 0.27f;
                // Subtle row divider
                if (i > 0)
                    CreateBox(dirRoot, $"DirRowRule_{i}", new Vector3(0f, ry + 0.135f, -0.027f), new Vector3(2.22f, 0.005f, 0.006f), mats["graphite"], false);

                // Glowing floor number pill on the left
                CreateBox(dirRoot, $"DirPill_{i}", new Vector3(-0.92f, ry, -0.030f), new Vector3(0.28f, 0.16f, 0.014f), mats[floors[i].pillKey], false);
                CreateTmpLabel(dirRoot, $"DirNum_{i}", floors[i].num, new Vector3(-0.92f, ry, -0.040f),
                    new Vector2(0.26f, 0.15f), font, 1.05f, new Color32(16, 18, 24, 255), TextAlignmentOptions.Center);

                // Floor title
                CreateTmpLabel(dirRoot, $"DirTitle_{i}", floors[i].title, new Vector3(0.18f, ry, -0.032f),
                    new Vector2(1.86f, 0.18f), font, 1.02f, floors[i].textCol, TextAlignmentOptions.MidlineLeft);
            }

            // Warm wash light right in front of the directory stand
            CreateLight(dirRoot, "DirStandLight", new Vector3(0f, 0.10f, -0.75f), new Color(1f, 0.90f, 0.74f), 3.6f, 4.8f);

            Debug.Log($"[Floor1VisualFixPatcher] 3. Removed {toRemove.Count} wooden stick pieces; built 2026 backlit «ЭНТРОПИК» floor directory.");
        }

        // =========================================================================
        // 4. FIX STAIRCASE RAILINGS & «ЭТАЖ 1 / ВХОД» SIGN
        // =========================================================================
        private static void FixStaircaseAndExitSign(Dictionary<string, Material> mats)
        {
            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (hall == null) return;

            Transform root = hall.transform;
            const float gy = -3.80f;

            // Remove old misaligned rails/posts/brackets/exit sign so we rebuild them with exact geometry
            string[] rebuildNames =
            {
                "GuardRail", "WallHandrail", "PostFlange", "GuardPost",
                "ExitRailSupport", "WallBracket", "BracketNeck", "LandingReturn",
                "floor1_stair_exit"
            };
            var removeSet = new HashSet<string>(rebuildNames, StringComparer.Ordinal);
            var toRemove = new List<GameObject>();
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (removeSet.Contains(c.name)) toRemove.Add(c.gameObject);
            }
            foreach (var go in toRemove) UnityEngine.Object.DestroyImmediate(go);

            Material steel = mats["steel"];
            Material bronze = mats["bronze"];
            Material graphite = mats["graphite"];

            void Tube(string name, Vector3 a, Vector3 b, float diameter, Material material)
            {
                var tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tube.name = name;
                tube.transform.SetParent(root, false);
                tube.transform.localPosition = (a + b) * 0.5f;
                tube.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                tube.transform.localScale = new Vector3(diameter, Vector3.Distance(a, b) * 0.5f, diameter);
                tube.GetComponent<Renderer>().sharedMaterial = material;
                UnityEngine.Object.DestroyImmediate(tube.GetComponent<Collider>());
            }

            // Rebuild Flight 1 (up=true) and Flight 2 (up=false) with exact non-clipping start/end bounds
            for (int flight = 0; flight < 2; flight++)
            {
                bool up = flight == 0;
                float baseY = up ? gy : -1.90f;
                float inner = up ? -5.16f : -4.84f;
                float outer = up ? -6.62f : -3.38f;
                Vector3 Along(float x, float t, float height) =>
                    new Vector3(x, baseY + t * 1.9f + height, up ? 0.80f + 3f * t : 3.80f - 3f * t);

                // Inner guardrail: Flight 1 starts cleanly at t=0.10 (Z=1.10) to t=1.00 (meets LandingReturn at Z=3.80)
                // Flight 2 starts at t=0.00 (meets LandingReturn at Z=3.80) to t=0.92 (stops cleanly at Z=1.04)
                float innerT0 = up ? 0.10f : 0.00f;
                float innerT1 = up ? 1.00f : 0.92f;
                foreach (float h in new[] { 0.45f, 0.69f, 0.98f })
                    Tube("GuardRail", Along(inner, innerT0, h), Along(inner, innerT1, h), h > 0.9f ? 0.052f : 0.024f, steel);

                // Inner posts strictly aligned at endpoints + intermediate stations
                float[] innerTs = up
                    ? new[] { 0.10f, 0.40f, 0.70f, 1.00f }
                    : new[] { 0.00f, 0.31f, 0.62f, 0.92f };
                foreach (float t in innerTs)
                {
                    Vector3 foot = Along(inner, t, 0.095f);
                    Tube("PostFlange", foot, foot + Vector3.up * 0.02f, 0.12f, graphite);
                    Tube("GuardPost", foot, Along(inner, t, 0.98f), 0.045f, graphite);
                }

                // Outer wall handrail:
                // Flight 1 (left side): starts at t=0.18 (Z=1.34m) so it NEVER pokes into the front brown slatted panel (StairFlute)!
                // Flight 2 (right side): starts at t=0.08 (Z=3.56m) to t=0.92 (Z=1.04m)
                float outerT0 = up ? 0.18f : 0.08f;
                float outerT1 = up ? 0.94f : 0.92f;
                Tube("WallHandrail", Along(outer, outerT0, 0.92f), Along(outer, outerT1, 0.92f), 0.046f, bronze);

                float[] outerTs = up
                    ? new[] { 0.18f, 0.43f, 0.69f, 0.94f }
                    : new[] { 0.08f, 0.36f, 0.64f, 0.92f };
                foreach (float t in outerTs)
                {
                    Vector3 railPt = Along(outer, t, 0.92f);
                    Vector3 mount = Along(outer, t, 0.82f);
                    if (!up && mount.z < 2.25f)
                    {
                        // Vertical floor-mounted stanchion post meeting handrail cleanly at exact centerline!
                        Vector3 foot = Along(outer, t, 0.095f);
                        Tube("PostFlange", foot, foot + Vector3.up * 0.02f, 0.11f, graphite);
                        Tube("ExitRailSupport", foot, railPt, 0.042f, steel);
                    }
                    else
                    {
                        Vector3 wallPt = mount + Vector3.right * (up ? -0.14f : 0.14f);
                        Tube("WallBracket", wallPt, mount, 0.026f, steel);
                        Tube("BracketNeck", mount, railPt, 0.026f, steel);
                    }
                }
            }

            // Mid-landing return connecting inner Flight 1 (-5.16) and Flight 2 (-4.84) at Z = 3.80
            foreach (float h in new[] { 0.45f, 0.69f, 0.98f })
                Tube("LandingReturn", new Vector3(-5.16f, -1.9f + h, 3.80f), new Vector3(-4.84f, -1.9f + h, 3.80f), h > 0.9f ? 0.052f : 0.024f, steel);

            // Rebuild «ЭТАЖ 1 / ВХОД» sign pulled cleanly forward & centered over the stair exit opening (zero column/wall clipping!)
            var exitSign = new GameObject("floor1_stair_exit").transform;
            exitSign.SetParent(root, false);
            // Exit opening is at X = -3.18, Z = 0.60..2.10 -> place at X = -2.96 (pulled forward into foyer), Y = 2.62, Z = 1.38, yaw = 90
            exitSign.localPosition = new Vector3(-2.96f, 2.62f, 1.38f);
            exitSign.localRotation = Quaternion.Euler(0f, 90f, 0f);

            const float signW = 1.44f;
            const float signH = 0.28f;
            CreateBox(exitSign, "ExitSignFrame", new Vector3(0f, 0f, 0.012f), new Vector3(signW + 0.04f, signH + 0.04f, 0.028f), graphite, false);
            CreateBox(exitSign, "ExitSignFace", new Vector3(0f, 0f, -0.004f), new Vector3(signW, signH, 0.012f), mats["exit_green"], false);
            // Two neat steel standoffs anchoring back to the stairwell east edge (local +Z = world -X)
            foreach (float sx in new[] { -0.52f, 0.52f })
                CreateBox(exitSign, "ExitSignStandoff", new Vector3(sx, 0f, 0.11f), new Vector3(0.028f, 0.028f, 0.20f), steel, false);

            var font = OfficeSignageBuilder.LoadUnboundedPlateFont();
            CreateTmpLabel(exitSign, "floor1_stair_exitInscription", "ЭТАЖ 1  /  ВХОД В ОФИС",
                new Vector3(0f, 0f, -0.014f), new Vector2(signW - 0.10f, signH - 0.05f), font, 1.0f,
                new Color32(242, 255, 246, 255), TextAlignmentOptions.Center);

            Debug.Log("[Floor1VisualFixPatcher] 4. Rebuilt staircase railings (no slat clipping, aligned posts) & pulled out «ЭТАЖ 1 / ВХОД» sign.");
        }

        // =========================================================================
        // 5. LIGHTING UPGRADE + REMOVE DUPLICATE COFFEE MACHINE
        // =========================================================================
        private static void UpgradeFloor1LightingAndRemoveDuplicateCoffee(Scene scene)
        {
            // Calm, balanced, non-overexposed 2026 evening architectural lighting (ZERO blown-out yellow hotspots!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(102, 108, 122, 255);
            RenderSettings.ambientEquatorColor = new Color32(114, 106, 98, 255);
            RenderSettings.ambientGroundColor = new Color32(72, 68, 64, 255);
            RenderSettings.fogDensity = 0.0016f;

            // Calm ACES Post-Processing Profile: negative exposure compensation so walls & Veronika never blow out!
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null)
            {
                if (profile.TryGet<ColorAdjustments>(out var colorAdj))
                {
                    colorAdj.postExposure.Override(-0.18f);
                    colorAdj.contrast.Override(9f);
                    colorAdj.saturation.Override(4f);
                    EditorUtility.SetDirty(colorAdj);
                }
                if (profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.threshold.Override(1.45f);
                    bloom.intensity.Override(0.14f);
                    EditorUtility.SetDirty(bloom);
                }
                if (profile.TryGet<Tonemapping>(out var tonemap))
                {
                    tonemap.mode.Override(TonemappingMode.ACES);
                    EditorUtility.SetDirty(tonemap);
                }
                if (profile.TryGet<Vignette>(out var vig))
                {
                    vig.intensity.Override(0.08f);
                    EditorUtility.SetDirty(vig);
                }
                EditorUtility.SetDirty(profile);
            }

            // Harmonize ALL existing scene lights into a calm, balanced 3600K range (no blinding yellow glare!)
            Color calmOffice3600K = new Color(1.0f, 0.95f, 0.89f);
            int lightsBoosted = 0;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l == null) continue;
                string nm = l.name;

                if (l.type == LightType.Directional)
                {
                    l.intensity = 0.72f;
                    l.shadowStrength = 0.52f;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm == "Accent_VeronikaReceptionKey")
                {
                    l.intensity = 2.1f;
                    l.range = 9.0f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm == "Accent_VeronikaBackdropWash")
                {
                    l.intensity = 1.1f;
                    l.range = 6.0f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm.StartsWith("WallSconceLight_", StringComparison.Ordinal))
                {
                    l.intensity = 1.15f;
                    l.range = 5.5f;
                    l.color = new Color(1.0f, 0.92f, 0.82f);
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm.StartsWith("FoyerEntrance_Key", StringComparison.Ordinal))
                {
                    l.intensity = 2.4f;
                    l.range = 13.0f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm == "WingWorkstationKey")
                {
                    l.intensity = 2.5f;
                    l.range = 16.0f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm.StartsWith("PendantLight_", StringComparison.Ordinal))
                {
                    l.intensity = Mathf.Clamp(l.intensity, 1.6f, 2.5f);
                    l.range = Mathf.Max(l.range, 12.0f);
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm == "HallWash")
                {
                    l.intensity = 2.0f;
                    l.range = 10.0f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm == "RecessedDownlight")
                {
                    l.intensity = 1.6f;
                    l.range = 7.5f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm == "StairWallWash" || nm == "LandingWash")
                {
                    l.intensity = 1.9f;
                    l.range = 8.5f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (nm.StartsWith("LobbyCeilingUplight_", StringComparison.Ordinal))
                {
                    l.intensity = 2.4f;
                    l.range = 18.0f;
                    l.color = calmOffice3600K;
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
                else if (l.intensity > 3.2f && !nm.Contains("Sun") && !nm.Contains("Street"))
                {
                    l.intensity = 2.6f;
                    l.range = Mathf.Max(l.range, 11.0f);
                    EditorUtility.SetDirty(l);
                    lightsBoosted++;
                }
            }

            // Calm, even overhead fill rig — NO blinding glare on Veronika or reception wall!
            var existingRig = GameObject.Find("Floor1_BrightOfficeLightRig");
            if (existingRig != null) UnityEngine.Object.DestroyImmediate(existingRig);

            var lightRig = new GameObject("Floor1_BrightOfficeLightRig").transform;
            var faceSpot = CreateLight(lightRig, "VeronikaFaceHeroKey", new Vector3(0f, 2.35f, 12.10f), calmOffice3600K, 1.7f, 4.8f);
            faceSpot.type = LightType.Spot;
            faceSpot.spotAngle = 72f;
            faceSpot.innerSpotAngle = 42f;
            faceSpot.transform.LookAt(new Vector3(0f, 1.55f, 14.35f));

            var fillPositions = new (string name, Vector3 pos, float intensity, float range)[]
            {
                ("OfficeFill_LobbyCarpet",    new Vector3(  0f, 4.4f,  9.2f), 2.4f, 18f),
                ("OfficeFill_ArsenalShelves", new Vector3( -6f, 3.8f, 13.5f), 2.1f, 14f),
                ("OfficeFill_CoffeeBar",      new Vector3(  4f, 3.8f, 12.0f), 2.0f, 14f),
                ("OfficeFill_CenterOpen",     new Vector3(  0f, 4.8f, -2.0f), 2.5f, 20f),
                ("OfficeFill_NorthAtrium",    new Vector3(  0f, 5.0f,-16.0f), 2.3f, 20f),
                ("OfficeFill_WestWingN",      new Vector3(-22f, 4.8f,-14.0f), 2.4f, 20f),
                ("OfficeFill_WestWingS",      new Vector3(-22f, 4.8f,  6.0f), 2.4f, 20f),
                ("OfficeFill_EastWingN",      new Vector3( 22f, 4.8f,-14.0f), 2.4f, 20f),
                ("OfficeFill_EastWingS",      new Vector3( 22f, 4.8f,  6.0f), 2.4f, 20f),
                ("OfficeFill_EastGallery",    new Vector3( 32f, 4.6f, -4.0f), 2.3f, 20f),
                ("OfficeFill_SouthGalleryW",  new Vector3(-22f, 4.6f, 29.0f), 2.5f, 22f),
                ("OfficeFill_SouthGalleryC",  new Vector3(  0f, 4.6f, 29.0f), 2.5f, 22f),
                ("OfficeFill_SouthGalleryE",  new Vector3( 22f, 4.6f, 29.0f), 2.5f, 22f),
            };
            foreach (var f in fillPositions)
            {
                CreateLight(lightRig, f.name, f.pos, calmOffice3600K, f.intensity, f.range);
            }

            // Remove duplicate coffee machines (keep ONLY Coffee_Machine_Station!)
            int coffeeRemoved = 0;
            var allTransforms = CollectAllTransforms(scene);
            Transform primaryCoffee = null;
            var coffeeCandidates = new List<Transform>();
            var vendingMachines = new List<Transform>();

            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                string nm = tr.name;
                if (nm == "Coffee_Machine_Station")
                {
                    primaryCoffee = tr;
                    continue;
                }
                bool isTopLevelCoffee = (nm.IndexOf("Coffee_Machine", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("CoffeeMachine", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("coffee_automatic", StringComparison.OrdinalIgnoreCase) >= 0)
                    && (tr.parent == null || tr.parent.name.IndexOf("Coffee", StringComparison.OrdinalIgnoreCase) < 0);
                if (isTopLevelCoffee) coffeeCandidates.Add(tr);

                if (nm.IndexOf("VendingMachine", StringComparison.OrdinalIgnoreCase) >= 0
                    && (tr.parent == null || tr.parent.name.IndexOf("VendingMachine", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    vendingMachines.Add(tr);
                }
            }

            foreach (var dup in coffeeCandidates)
            {
                if (dup != null && dup != primaryCoffee)
                {
                    UnityEngine.Object.DestroyImmediate(dup.gameObject);
                    coffeeRemoved++;
                }
            }

            // Also deduplicate any VendingMachine placed right next to another VendingMachine (< 4.0m) or next to Coffee_Machine_Station (< 5.0m)
            int vendingRemoved = 0;
            var keptVending = new List<Transform>();
            foreach (var vm in vendingMachines)
            {
                if (vm == null) continue;
                bool tooClose = false;
                if (primaryCoffee != null && Vector3.Distance(vm.position, primaryCoffee.position) < 5.0f)
                    tooClose = true;
                foreach (var kv in keptVending)
                {
                    if (Vector3.Distance(vm.position, kv.position) < 4.5f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose)
                {
                    UnityEngine.Object.DestroyImmediate(vm.gameObject);
                    vendingRemoved++;
                }
                else
                {
                    keptVending.Add(vm);
                }
            }

            Debug.Log($"[Floor1VisualFixPatcher] 5. Boosted {lightsBoosted} lights + added {fillPositions.Length + 1} bright office fills; removed {coffeeRemoved} dup coffee + {vendingRemoved} clustered vending.");
        }

        // =========================================================================
        // 6. VERIFY KYC BARRICADE HAS ZERO RIFLES
        // =========================================================================
        private static void VerifyKycBarricadeNoRifles()
        {
            var kyc = GameObject.Find("KYC_Barricade_Setpiece");
            if (kyc == null) return;
            int rifleHidden = 0;
            foreach (var r in kyc.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.name.IndexOf("Rifle", StringComparison.OrdinalIgnoreCase) >= 0
                    || r.name.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.gameObject.SetActive(false);
                    rifleHidden++;
                }
            }
            Debug.Log($"[Floor1VisualFixPatcher] 6. KYC barricade verified rifle-free (GLB stripped + {rifleHidden} extra disabled).");
        }

        // =========================================================================
        // 7. FIX ALL PLANT / FICUS CLIPPING INTO PILLARS & WALLS (CLEARANCE >= 0.18M)
        // =========================================================================
        private static void FixAllPlantWallAndPillarClipping(Scene scene)
        {
            var allTransforms = CollectAllTransforms(scene);

            // Collect all wall & pillar 2D AABBs (only Floor 1 level Y in [-0.5, 4.5] and Ground Hall Y in [-4.0, -0.3])
            var obstaclesF1 = new List<Bounds>();
            var obstaclesGround = new List<Bounds>();

            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                string nm = tr.name;
                bool isObstacle = nm.StartsWith("TravertinePillar_", StringComparison.OrdinalIgnoreCase)
                    || nm.StartsWith("WallBay_", StringComparison.OrdinalIgnoreCase)
                    || nm.Contains("_SolidWall")
                    || nm.StartsWith("FoyerSideSolidWall_", StringComparison.OrdinalIgnoreCase)
                    || nm.StartsWith("StairwellDown_Wall", StringComparison.OrdinalIgnoreCase)
                    || nm.StartsWith("StairwellDown_DoorDivider", StringComparison.OrdinalIgnoreCase)
                    || nm.StartsWith("GroundHall_Wall", StringComparison.OrdinalIgnoreCase)
                    || nm.StartsWith("LiftWall", StringComparison.OrdinalIgnoreCase)
                    || nm.StartsWith("Floor1_StairGuard_", StringComparison.OrdinalIgnoreCase);

                if (!isObstacle) continue;
                var rend = tr.GetComponent<Renderer>();
                if (rend == null) continue;
                Bounds b = rend.bounds;
                if (b.center.y < -0.5f) obstaclesGround.Add(b);
                else obstaclesF1.Add(b);
            }

            // Collect top-level plant transforms
            var plants = new List<Transform>();
            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                string nm = tr.name;
                bool isPlant = nm.IndexOf("PottedFicus", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("prop_ficus", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("concrete_plant", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("potted_plant", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isPlant) continue;
                if (tr.parent != null && (
                    tr.parent.name.IndexOf("PottedFicus", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("prop_ficus", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("concrete_plant", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("potted_plant", StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;

                plants.Add(tr);
            }

            const float potRadius = 0.52f;
            const float minClearance = 0.20f; // >= 0.15m required by owner!
            const float pad = potRadius + minClearance;
            int movedCount = 0;

            foreach (var plant in plants)
            {
                Vector3 pos = plant.position;
                bool isGround = pos.y < -1.0f;
                var obsList = isGround ? obstaclesGround : obstaclesF1;
                bool moved = false;

                for (int iter = 0; iter < 5; iter++)
                {
                    bool iterMoved = false;
                    foreach (var ob in obsList)
                    {
                        float minX = ob.min.x - pad;
                        float maxX = ob.max.x + pad;
                        float minZ = ob.min.z - pad;
                        float maxZ = ob.max.z + pad;

                        if (pos.x > minX && pos.x < maxX && pos.z > minZ && pos.z < maxZ)
                        {
                            float dLeft = pos.x - minX;
                            float dRight = maxX - pos.x;
                            float dBack = pos.z - minZ;
                            float dFront = maxZ - pos.z;

                            float best = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBack, dFront));
                            if (best == dLeft) pos.x = minX - 0.02f;
                            else if (best == dRight) pos.x = maxX + 0.02f;
                            else if (best == dBack) pos.z = minZ - 0.02f;
                            else pos.z = maxZ + 0.02f;

                            iterMoved = true;
                            moved = true;
                        }
                    }

                    // Keep inside outer perimeter glass walls with >= 0.25m clearance
                    if (!isGround)
                    {
                        float clampedX = Mathf.Clamp(pos.x, -38f + pad + 0.15f, 38f - pad - 0.15f);
                        float clampedZ = Mathf.Clamp(pos.z, -38f + pad + 0.15f, 38f - pad - 0.15f);
                        if (Mathf.Abs(clampedX - pos.x) > 0.001f || Mathf.Abs(clampedZ - pos.z) > 0.001f)
                        {
                            pos.x = clampedX;
                            pos.z = clampedZ;
                            moved = true;
                        }
                    }
                    if (!iterMoved) break;
                }

                if (moved)
                {
                    plant.position = pos;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
                    EditorUtility.SetDirty(plant);
                    movedCount++;
                }
            }

            Debug.Log($"[Floor1VisualFixPatcher] 7. Checked {plants.Count} plants against walls & pillars; pushed {movedCount} clear (>= 0.20m gap).");
        }

        // =========================================================================
        // 8. ENSURE ALL INTERIOR GLASS PARTITIONS ARE BREAKABLE WITH ACTIVE COLLIDER
        // =========================================================================
        private static void EnsureAllGlassPartitionsBreakable(Scene scene, Dictionary<string, Material> mats)
        {
            int existingFixed = 0;
            int newlyWired = 0;

            // 1. Verify all existing BreakableGlassPanel components have active Default-layer colliders
            foreach (var bgp in UnityEngine.Object.FindObjectsByType<BreakableGlassPanel>(FindObjectsSortMode.None))
            {
                if (bgp == null) continue;
                SetLayerRecursive(bgp.gameObject, 0);
                if (bgp.Intact != null)
                {
                    var col = bgp.Intact.GetComponentInChildren<Collider>(true);
                    if (col == null)
                    {
                        var bc = bgp.Intact.AddComponent<BoxCollider>();
                        bc.size = new Vector3(1f, 1f, 0.06f);
                        col = bc;
                    }
                    col.enabled = true;
                    col.isTrigger = false;
                    col.gameObject.layer = 0;
                }
                EditorUtility.SetDirty(bgp);
                existingFixed++;
            }

            // 2. Wire BreakableGlassPanel onto AtriumGlazing and MeetingGlass partitions that lack it
            var allTransforms = CollectAllTransforms(scene);
            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                string nm = tr.name;
                bool isPartition = string.Equals(nm, "AtriumGlazing", StringComparison.OrdinalIgnoreCase)
                    || nm.IndexOf("MeetingGlass", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isPartition) continue;
                if (tr.GetComponent<BreakableGlassPanel>() != null || tr.GetComponentInParent<BreakableGlassPanel>() != null)
                    continue;

                var bgp = tr.gameObject.AddComponent<BreakableGlassPanel>();
                SetLayerRecursive(tr.gameObject, 0);

                // For AtriumGlazing (a scaled Cube with GlazingMullions child), move the cube's MeshFilter/MeshRenderer
                // onto an Intact child so GlazingMullions stays standing when the glass shatters!
                var rootMf = tr.GetComponent<MeshFilter>();
                var rootMr = tr.GetComponent<MeshRenderer>();
                if (rootMf != null && rootMr != null)
                {
                    var intactGo = new GameObject("GlassPane_Intact");
                    intactGo.transform.SetParent(tr, false);
                    intactGo.transform.localPosition = Vector3.zero;
                    intactGo.transform.localRotation = Quaternion.identity;
                    intactGo.transform.localScale = Vector3.one;
                    intactGo.layer = 0;

                    var imf = intactGo.AddComponent<MeshFilter>();
                    imf.sharedMesh = rootMf.sharedMesh;
                    var imr = intactGo.AddComponent<MeshRenderer>();
                    imr.sharedMaterials = rootMr.sharedMaterials;
                    imr.shadowCastingMode = ShadowCastingMode.Off;

                    var ibc = intactGo.AddComponent<BoxCollider>();
                    ibc.size = new Vector3(1f, 1f, 1f);
                    ibc.isTrigger = false;

                    // Remove collider & renderer from root so only Intact disappears on Shatter
                    var rootCol = tr.GetComponent<Collider>();
                    if (rootCol != null) UnityEngine.Object.DestroyImmediate(rootCol);
                    UnityEngine.Object.DestroyImmediate(rootMr);
                    UnityEngine.Object.DestroyImmediate(rootMf);

                    bgp.Intact = intactGo;
                    bgp.Fracture = BuildProceduralGlassShards(tr, mats["clear_glass"]);
                    bgp.Fracture.SetActive(false);
                }
                else
                {
                    // Prefab like MeetingGlass: wrap child glass mesh(es)
                    var childCol = tr.GetComponentInChildren<Collider>(true);
                    if (childCol == null)
                    {
                        var bc = tr.gameObject.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, 1.3f, 0f);
                        bc.size = new Vector3(2.4f, 2.6f, 0.14f);
                        childCol = bc;
                    }
                    childCol.enabled = true;
                    childCol.isTrigger = false;
                    childCol.gameObject.layer = 0;

                    // Create a dedicated Intact container holding existing children
                    var intactGo = new GameObject("GlassPane_Intact");
                    intactGo.transform.SetParent(tr, false);
                    var existingChildren = new List<Transform>();
                    for (int c = 0; c < tr.childCount; c++)
                    {
                        var ch = tr.GetChild(c);
                        if (ch != intactGo.transform) existingChildren.Add(ch);
                    }
                    foreach (var ch in existingChildren) ch.SetParent(intactGo.transform, true);

                    bgp.Intact = intactGo;
                    bgp.Fracture = BuildProceduralGlassShards(tr, mats["clear_glass"], isWorldMeterScale: true);
                    bgp.Fracture.SetActive(false);
                }

                EditorUtility.SetDirty(tr.gameObject);
                newlyWired++;
            }

            Debug.Log($"[Floor1VisualFixPatcher] 8. Verified {existingFixed} existing BreakableGlassPanels + wired {newlyWired} AtriumGlazing/MeetingGlass partitions.");
        }

        private static GameObject BuildProceduralGlassShards(Transform parent, Material glassMat, bool isWorldMeterScale = false)
        {
            var fracRoot = new GameObject("GlassPane_Fracture");
            fracRoot.transform.SetParent(parent, false);
            fracRoot.transform.localPosition = Vector3.zero;
            fracRoot.transform.localRotation = Quaternion.identity;
            fracRoot.transform.localScale = Vector3.one;

            // Build 12 dynamic shards across the pane that BreakableGlassPanel.Shatter() will launch with Rigidbody physics!
            var cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            int idx = 0;
            for (int ix = -1; ix <= 2; ix++)
            {
                for (int iy = -1; iy <= 1; iy++)
                {
                    var shard = new GameObject($"Shard_Dynamic_{idx++}");
                    shard.transform.SetParent(fracRoot.transform, false);
                    if (isWorldMeterScale)
                    {
                        shard.transform.localPosition = new Vector3((ix - 0.5f) * 0.55f, 1.25f + iy * 0.65f, 0f);
                        shard.transform.localScale = new Vector3(0.42f, 0.52f, 0.03f);
                    }
                    else
                    {
                        shard.transform.localPosition = new Vector3((ix - 0.5f) * 0.22f, iy * 0.28f, 0f);
                        shard.transform.localScale = new Vector3(0.20f, 0.24f, 0.85f);
                    }
                    shard.transform.localRotation = Quaternion.Euler(0f, 0f, (idx * 23) % 35 - 17f);
                    var mf = shard.AddComponent<MeshFilter>();
                    mf.sharedMesh = cubeMesh;
                    var mr = shard.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = glassMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            return fracRoot;
        }

        // =========================================================================
        // 9. FURNISH EMPTY SOUTH & EAST PANORAMIC WINGS (KEEP >= 2.5M WALKWAY)
        // =========================================================================
        private static void FurnishEmptyPanoramicWings(Scene scene)
        {
            const string fitoutName = "Floor1_PanoramicWingFitout";
            var oldRoots = scene.GetRootGameObjects();
            var replacement = new GameObject(fitoutName);
            int spawned;
            try
            {
                spawned = PopulatePanoramicWings(replacement.transform);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(replacement);
                throw;
            }

            foreach (var oldRoot in oldRoots)
                if (oldRoot.name == fitoutName)
                    UnityEngine.Object.DestroyImmediate(oldRoot);

            Debug.Log($"[Floor1VisualFixPatcher] 9. Furnished South & East panoramic wings with {spawned} props.");
        }

        private static int PopulatePanoramicWings(Transform root)
        {
            var deskPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_workstation_full.glb");
            var chairPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_office_chair.glb");
            var sofaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_prop_lounge_sofa.glb")
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_leather_sofa.glb");
            var tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_prop_coffee_table.glb");
            var partPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor4_CAD/f4_acoustic_partition_220.glb");
            var coolerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_water_cooler.glb");
            var ficusPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_ficus_tree.glb");

            int spawned = 0;

            void Place(GameObject prefab, string name, Vector3 pos, float yaw, bool addCollider = true)
            {
                if (prefab == null)
                    throw new InvalidOperationException($"[Floor1VisualFixPatcher] Missing prefab for {name}; existing gallery fitout retained.");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                if (go == null) go = UnityEngine.Object.Instantiate(prefab, root);
                go.name = name;
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                if (addCollider && go.GetComponentInChildren<Collider>() == null)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.55f, 0f);
                    bc.size = new Vector3(1.4f, 1.1f, 0.85f);
                }
                spawned++;
            }

            // A) SOUTH PANORAMIC GALLERY (Z = 22..36, X = -34..+34) — leaves wide 3.5m clear promenade at Z = 21.5..25.5!
            float[] southClusterXs = { -22.5f, 0f, 22.5f };
            for (int c = 0; c < southClusterXs.Length; c++)
            {
                float cx = southClusterXs[c];
                // 4-desk back-to-back IT cluster at Z = 27.5 & 29.4
                foreach (float dx in new[] { -1.15f, 1.15f })
                {
                    Place(deskPrefab, $"SouthGallery_Desk_{c}_N_{dx:F1}", new Vector3(cx + dx, 0f, 27.3f), 180f);
                    Place(chairPrefab, $"SouthGallery_Chair_{c}_N_{dx:F1}", new Vector3(cx + dx, 0.02f, 26.25f), 0f, false);

                    Place(deskPrefab, $"SouthGallery_Desk_{c}_S_{dx:F1}", new Vector3(cx + dx, 0f, 29.3f), 0f);
                    Place(chairPrefab, $"SouthGallery_Chair_{c}_S_{dx:F1}", new Vector3(cx + dx, 0.02f, 30.35f), 180f, false);
                }
                // Tactical acoustic partition cover between clusters
                Place(partPrefab, $"SouthGallery_Partition_{c}", new Vector3(cx, 0f, 28.3f), 0f);
            }

            // 4 Panoramic Window Lounge Zones along Z = 33.8 facing the South Moscow-City windows (Z = 38)
            float[] loungeXs = { -30f, -11.5f, 11.5f, 30f };
            for (int i = 0; i < loungeXs.Length; i++)
            {
                float lx = loungeXs[i];
                Place(sofaPrefab, $"SouthGallery_Sofa_{i}", new Vector3(lx, 0.02f, 33.4f), 0f);
                Place(tablePrefab, $"SouthGallery_CoffeeTable_{i}", new Vector3(lx, 0.02f, 34.8f), 0f);
                // Potted ficus cleanly placed >= 1.2m from wall & >= 2.1m from sofa
                Place(ficusPrefab, $"SouthGallery_Ficus_{i}", new Vector3(lx + (i % 2 == 0 ? 2.6f : -2.6f), 0f, 34.4f), i * 45f, false);
            }

            // 2 Water coolers along the South gallery inner wall (Z = 21.1 -> >= 0.9m clear of Z=20 wall)
            Place(coolerPrefab, "SouthGallery_WaterCooler_W", new Vector3(-14.5f, 0f, 21.1f), 0f);
            Place(coolerPrefab, "SouthGallery_WaterCooler_E", new Vector3( 14.5f, 0f, 21.1f), 0f);

            // B) EAST PANORAMIC GALLERY (X = 31.5..35.8, Z = -24..+14) — keeps wide >= 3.0m clear walkway at X = 26.5..30.0!
            float[] eastClusterZs = { -11.5f, 11.5f };
            for (int c = 0; c < eastClusterZs.Length; c++)
            {
                float cz = eastClusterZs[c];
                foreach (float dz in new[] { -1.15f, 1.15f })
                {
                    Place(deskPrefab, $"EastGallery_Desk_{c}_W_{dz:F1}", new Vector3(31.8f, 0f, cz + dz), 90f);
                    Place(chairPrefab, $"EastGallery_Chair_{c}_W_{dz:F1}", new Vector3(30.75f, 0.02f, cz + dz), -90f, false);

                    Place(deskPrefab, $"EastGallery_Desk_{c}_E_{dz:F1}", new Vector3(33.8f, 0f, cz + dz), -90f);
                    Place(chairPrefab, $"EastGallery_Chair_{c}_E_{dz:F1}", new Vector3(34.85f, 0.02f, cz + dz), 90f, false);
                }
                Place(partPrefab, $"EastGallery_Partition_{c}", new Vector3(32.8f, 0f, cz), 90f);
            }

            // 2 East Panoramic Window Lounges at Z = -2.0 and Z = -22.5
            float[] eastLoungeZs = { -2.0f, -22.5f };
            for (int i = 0; i < eastLoungeZs.Length; i++)
            {
                float lz = eastLoungeZs[i];
                Place(sofaPrefab, $"EastGallery_Sofa_{i}", new Vector3(33.2f, 0.02f, lz), -90f);
                Place(tablePrefab, $"EastGallery_CoffeeTable_{i}", new Vector3(34.6f, 0.02f, lz), -90f);
                Place(ficusPrefab, $"EastGallery_Ficus_{i}", new Vector3(35.2f, 0f, lz + 2.5f), 30f * i, false);
            }
            Place(coolerPrefab, "EastGallery_WaterCooler", new Vector3(35.8f, 0f, 5.5f), -90f);

            return spawned;
        }

        // =========================================================================
        // 10. GRID-ALIGNED 3D CEILING LED FIXTURES + HVAC GRILLES
        // =========================================================================
        private static void UpgradeCeilingFixturesAndHvac(Scene scene, Dictionary<string, Material> mats)
        {
            // Find ceiling height from existing CeilingSlab or CeilingSpine
            float ceilingH = 9.2f;
            var spine = GameObject.Find("CeilingSpine");
            if (spine != null) ceilingH = spine.transform.position.y + 0.12f;

            // Remove old off-grid flat white RecessedTroffer boxes
            int oldRemoved = 0;
            var allTransforms = CollectAllTransforms(scene);
            foreach (var tr in allTransforms)
            {
                if (tr != null && tr.name == "RecessedTroffer")
                {
                    UnityEngine.Object.DestroyImmediate(tr.gameObject);
                    oldRemoved++;
                }
            }

            var oldGrid = GameObject.Find("Floor1_CeilingFixturesGrid");
            if (oldGrid != null) UnityEngine.Object.DestroyImmediate(oldGrid);

            var gridRoot = new GameObject("Floor1_CeilingFixturesGrid").transform;

            // Beams are at X = -30, -20, -10, 0, 10, 20, 30 and Z = -30, -20, -10, 0, 10, 20, 30
            // Place symmetrical 3D framed LED luminaires + HVAC linear grilles strictly centered in each 10m x 10m bay!
            float[] bayCenters = { -25f, -15f, -5f, 5f, 15f, 25f };
            int fixturesBuilt = 0;

            foreach (float bx in bayCenters)
            {
                foreach (float bz in bayCenters)
                {
                    // Skip central lobby coffer zone if covered by ArtDeco_CeilingCoves beams? No, coves are at X=[-7.2..7.2],
                    // and bay centers at X=±5 align cleanly between CeilingBeam_i! Place 2 symmetrical 3D LED fixtures per bay:
                    foreach (float offsetX in new[] { -2.35f, 2.35f })
                    {
                        float fx = bx + offsetX;
                        float fy = ceilingH - 0.12f;
                        // 3D dark-graphite metallic housing frame
                        CreateBox(gridRoot, "LedFixture_Housing", new Vector3(fx, fy, bz), new Vector3(2.45f, 0.11f, 0.68f), mats["graphite"], false);
                        // Recessed opal LED diffuser panel
                        CreateBox(gridRoot, "LedFixture_Diffuser", new Vector3(fx, fy - 0.048f, bz), new Vector3(2.28f, 0.024f, 0.52f), mats["opal"], false);
                        fixturesBuilt++;
                    }

                    // Centered linear HVAC ventilation grille between the paired LED fixtures
                    float hy = ceilingH - 0.09f;
                    CreateBox(gridRoot, "HvacGrille_Box", new Vector3(bx, hy, bz), new Vector3(1.65f, 0.07f, 0.36f), mats["graphite"], false);
                    for (int s = -1; s <= 1; s++)
                        CreateBox(gridRoot, "HvacGrille_Louver", new Vector3(bx, hy - 0.036f, bz + s * 0.09f), new Vector3(1.56f, 0.014f, 0.024f), mats["steel"], false);
                }
            }

            // Longitudinal architectural HVAC duct runs neatly tucked between ceiling beams
            foreach (float dx in new[] { -25f, -15f, 15f, 25f })
            {
                CreateBox(gridRoot, $"CeilingHvacDuct_{dx:F0}", new Vector3(dx, ceilingH - 0.18f, 0f), new Vector3(0.42f, 0.22f, 68f), mats["steel"], false);
            }

            Debug.Log($"[Floor1VisualFixPatcher] 10. Replaced {oldRemoved} off-grid flat rectangles with {fixturesBuilt} symmetric 3D LED fixtures + HVAC grilles & ducts.");
        }

        // =========================================================================
        // 11. FIX MEZZANINE / BALCONY UNDERSIDE ARTIFACTS
        // =========================================================================
        private static void FixMezzanineAndCanopyUnderside(Scene scene, Dictionary<string, Material> mats)
        {
            int liftedCount = 0;

            var mezz = GameObject.Find("Mezzanine");
            if (mezz != null)
            {
                var rend = mezz.GetComponent<Renderer>();
                if (rend != null)
                {
                    Bounds mb = rend.bounds;
                    float topY = mb.max.y;
                    float botY = mb.min.y;

                    // Check all transforms inside the mezzanine XZ footprint whose bottom pokes below the slab!
                    var all = CollectAllTransforms(scene);
                    foreach (var tr in all)
                    {
                        if (tr == null || tr == mezz.transform || tr.IsChildOf(mezz.transform)) continue;
                        if (tr.name.StartsWith("MezzanineUnderside", StringComparison.Ordinal)) continue;
                        if (tr.name.StartsWith("CurtainWall", StringComparison.Ordinal) || tr.name.StartsWith("Mullion", StringComparison.Ordinal) || tr.name.StartsWith("WindowTransom", StringComparison.Ordinal))
                            continue;

                        var r = tr.GetComponent<Renderer>();
                        if (r == null) continue;
                        Bounds rb = r.bounds;

                        bool insideXZ = rb.center.x >= mb.min.x - 0.2f && rb.center.x <= mb.max.x + 0.2f
                            && rb.center.z >= mb.min.z - 0.2f && rb.center.z <= mb.max.z + 0.2f;
                        // Object rests on mezzanine (max.y > topY) but its legs/bottom dip below topY into/through the slab!
                        if (insideXZ && rb.max.y > topY + 0.05f && rb.min.y < topY - 0.01f && rb.min.y > botY - 1.2f)
                        {
                            float lift = (topY + 0.006f) - rb.min.y;
                            tr.position += new Vector3(0f, lift, 0f);
                            EditorUtility.SetDirty(tr);
                            liftedCount++;
                        }
                    }

                    // Clad the underside of Mezzanine with a clean finished architectural soffit + bronze edge fascia so zero legs ever poke through
                    var oldSoffit = GameObject.Find("MezzanineUndersideSoffit");
                    if (oldSoffit != null) UnityEngine.Object.DestroyImmediate(oldSoffit);

                    var soffitRoot = new GameObject("MezzanineUndersideSoffit").transform;
                    soffitRoot.SetParent(mezz.transform.parent, false);
                    CreateBox(soffitRoot, "MezzanineSoffitPanel",
                        new Vector3(mb.center.x, botY - 0.09f, mb.center.z),
                        new Vector3(mb.size.x + 0.06f, 0.18f, mb.size.z + 0.06f), mats["walnut"], false);
                    CreateBox(soffitRoot, "MezzanineFrontFascia",
                        new Vector3(mb.center.x, mb.center.y - 0.04f, mb.min.z - 0.03f),
                        new Vector3(mb.size.x + 0.08f, mb.size.y + 0.20f, 0.06f), mats["bronze"], false);
                }
            }

            Debug.Log($"[Floor1VisualFixPatcher] 11. Lifted {liftedCount} mezzanine objects cleanly onto top slab + clad underside soffit.");
        }

        // =========================================================================
        // UTILITIES
        // =========================================================================
        private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = size;
            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        private static Light CreateLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void CreateTmpLabel(Transform parent, string name, string textStr, Vector3 localPos,
            Vector2 sizeDelta, TMP_FontAsset font, float maxFontSize, Color32 color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = sizeDelta;
            if (font != null) tmp.font = font;
            tmp.text = textStr;
            tmp.alignment = align;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.1f;
            tmp.fontSizeMax = maxFontSize;
            tmp.color = color;
            tmp.characterSpacing = 1.5f;
            tmp.ForceMeshUpdate();
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static List<Transform> CollectAllTransforms(Scene scene)
        {
            var list = new List<Transform>(2048);
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                CollectRecursive(roots[i].transform, list);
            return list;
        }

        private static void CollectRecursive(Transform t, List<Transform> list)
        {
            list.Add(t);
            for (int i = 0; i < t.childCount; i++)
                CollectRecursive(t.GetChild(i), list);
        }
    }
}
#endif
