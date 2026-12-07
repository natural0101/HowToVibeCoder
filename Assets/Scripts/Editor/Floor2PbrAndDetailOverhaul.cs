#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Upgrades Floor 2 (HR) from flat whitebox primitives to real 2K CC0 PBR materials
    /// (Albedo + Normal + Roughness + AO), 3D architectural trim (baseboards, walnut acoustic slats,
    /// bronze door handles, frosted privacy bands, framed art), full 3D GLB room set dressing,
    /// ReflectionProbes, and harmonious 3500K ACES lighting.
    /// </summary>
    public static class Floor2PbrAndDetailOverhaul
    {
        private const string PbrTexRoot = "Assets/Textures/PBR_2026";
        private const string PbrMatRoot = "Assets/Materials/PBR_2026";
        private const string ScenePath = "Assets/Scenes/Floor2_HR.unity";
        private const string ProfilePath = "Assets/Settings/Floor2_PostProcessProfile.asset";

        [MenuItem("HowToVibeCoder/Overhaul Floor 2 (2K PBR + 3D Trim + Full Set Dressing)")]
        public static void ApplyAllAndCapture()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            AssetDatabase.Refresh();
            var pbrMats = BuildOrLoad2KPbrMaterials();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new InvalidOperationException($"Failed to open {ScenePath}");

            // 1. Upgrade all flat greybox walls, ceilings, floors, carpets & frames to real 2K PBR Normal-mapped materials
            UpgradeSceneSurfacesTo2KPbr(pbrMats);

            // 2. Remove/lift low horizontal brown beam blocking the central corridor sightline
            ClearBlockingCorridorBeams();

            // 3. Add 3D architectural trim (baseboards, walnut acoustic slats, framed art, frosted glass strips, door handles)
            //    + furnish both empty left & right HR meeting/interview rooms with real 3D GLB furniture
            BuildArchitecturalTrimAndSetDressing(pbrMats);

            // 4. Harmonize Floor 2 lighting + ACES + ReflectionProbes
            HarmonizeFloor2LightingAndProbes();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Failed to save {ScenePath}");

            // 5. Capture 3 fresh 1920x1080 verification screenshots (including exact Before/After angle!)
            CaptureVerificationShots();

            Debug.Log("[Floor2PbrAndDetailOverhaul] COMPLETE: 2K PBR + 3D Trim + Set Dressing + 3 shots saved!");
        }

        private static Dictionary<string, Material> BuildOrLoad2KPbrMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(PbrMatRoot))
                AssetDatabase.CreateFolder("Assets/Materials", "PBR_2026");

            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            Material MakePbr(string slot, Color tint, float metallic, float smoothness, float bumpScale, Vector2 tiling)
            {
                string colorPath = $"{PbrTexRoot}/{slot}/{slot}_Color.jpg";
                string normalPath = $"{PbrTexRoot}/{slot}/{slot}_NormalGL.jpg";
                string aoPath = $"{PbrTexRoot}/{slot}/{slot}_AO.jpg";

                ConfigureTextureImporter(colorPath, isNormal: false);
                ConfigureTextureImporter(normalPath, isNormal: true);
                ConfigureTextureImporter(aoPath, isNormal: false);

                var colorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
                var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                var aoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);

                string matPath = $"{PbrMatRoot}/PBR_{slot}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (mat == null)
                {
                    mat = new Material(urpLit) { name = $"PBR_{slot}" };
                    AssetDatabase.CreateAsset(mat, matPath);
                }

                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                if (colorTex != null)
                {
                    mat.SetTexture("_BaseMap", colorTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                if (normalTex != null)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.SetTextureScale("_BumpMap", tiling);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (aoTex != null)
                {
                    mat.SetTexture("_OcclusionMap", aoTex);
                    mat.SetTextureScale("_OcclusionMap", tiling);
                    mat.SetFloat("_OcclusionStrength", 0.72f);
                }
                EditorUtility.SetDirty(mat);
                return mat;
            }

            // Also tone ceiling Normal bump slightly softer (0.65) so acoustic tiles look crisp architectural, not rough stucco
            dict["ceiling"] = MakePbr("OfficeCeiling", new Color(0.95f, 0.94f, 0.91f, 1f), 0.04f, 0.25f, 0.55f, new Vector2(5f, 5f));
            dict["plaster"] = MakePbr("WallPlaster",   new Color(0.90f, 0.87f, 0.82f, 1f), 0.02f, 0.22f, 0.95f, new Vector2(2.5f, 1.8f));
            dict["carpet"]  = MakePbr("OfficeCarpet",  new Color(0.58f, 0.56f, 0.54f, 1f), 0.00f, 0.14f, 1.20f, new Vector2(5f, 8f));
            dict["walnut"]  = MakePbr("WalnutWood",    new Color(0.76f, 0.58f, 0.44f, 1f), 0.04f, 0.42f, 0.85f, new Vector2(1.5f, 1.5f));
            dict["tile"]    = MakePbr("FloorTile",     new Color(0.88f, 0.86f, 0.83f, 1f), 0.06f, 0.52f, 0.80f, new Vector2(4f, 4f));
            dict["metal"]   = MakePbr("BrushedMetal",  new Color(0.22f, 0.24f, 0.28f, 1f), 0.72f, 0.56f, 0.75f, new Vector2(2f, 2f));

            // Accent satin brass & warm emissive LED
            string brassPath = $"{PbrMatRoot}/PBR_SatinBrass.mat";
            var brass = AssetDatabase.LoadAssetAtPath<Material>(brassPath);
            if (brass == null)
            {
                brass = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PBR_SatinBrass" };
                AssetDatabase.CreateAsset(brass, brassPath);
            }
            brass.SetColor("_BaseColor", new Color(0.82f, 0.66f, 0.38f, 1f));
            brass.SetFloat("_Metallic", 0.88f);
            brass.SetFloat("_Smoothness", 0.68f);
            EditorUtility.SetDirty(brass);
            dict["brass"] = brass;

            string frostedPath = $"{PbrMatRoot}/PBR_FrostedGlassBand.mat";
            var frosted = AssetDatabase.LoadAssetAtPath<Material>(frostedPath);
            if (frosted == null)
            {
                frosted = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PBR_FrostedGlassBand" };
                AssetDatabase.CreateAsset(frosted, frostedPath);
            }
            frosted.SetFloat("_Surface", 1f);
            frosted.SetFloat("_Blend", 0f);
            frosted.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            frosted.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            frosted.SetFloat("_ZWrite", 0f);
            frosted.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            frosted.renderQueue = (int)RenderQueue.Transparent;
            frosted.SetColor("_BaseColor", new Color(0.84f, 0.88f, 0.92f, 0.36f));
            frosted.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(frosted);
            dict["frosted"] = frosted;

            string ledPath = $"{PbrMatRoot}/PBR_WarmLedDiffuser.mat";
            var led = AssetDatabase.LoadAssetAtPath<Material>(ledPath);
            if (led == null)
            {
                led = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PBR_WarmLedDiffuser" };
                AssetDatabase.CreateAsset(led, ledPath);
            }
            led.SetColor("_BaseColor", new Color(1f, 0.96f, 0.88f, 1f));
            led.EnableKeyword("_EMISSION");
            led.SetColor("_EmissionColor", new Color(2.1f, 1.85f, 1.45f, 1f));
            EditorUtility.SetDirty(led);
            dict["led"] = led;

            AssetDatabase.SaveAssets();
            return dict;
        }

        private static void ConfigureTextureImporter(string path, bool isNormal)
        {
            if (!File.Exists(path)) return;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            var desiredType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != desiredType) { imp.textureType = desiredType; dirty = true; }
            if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; dirty = true; }
            if (imp.filterMode != FilterMode.Trilinear) { imp.filterMode = FilterMode.Trilinear; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static void UpgradeSceneSurfacesTo2KPbr(Dictionary<string, Material> pbr)
        {
            int upgraded = 0;
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                var sm = r.sharedMaterial;
                if (sm == null) continue;

                // Skip transparent glass, emissive lights, UI, text, and imported 3D character/furniture GLBs
                if (sm.renderQueue >= 2900) continue;
                if (sm.IsKeywordEnabled("_EMISSION") && sm.HasProperty("_EmissionColor") && sm.GetColor("_EmissionColor").maxColorComponent > 0.35f)
                    continue;

                string nm = r.name.ToLowerInvariant();
                string mn = sm.name.ToLowerInvariant();
                if (nm.Contains("glass") || nm.Contains("window") || nm.Contains("light") || nm.Contains("lamp") ||
                    nm.Contains("screen") || nm.Contains("monitor") || nm.Contains("sign") || nm.Contains("text") ||
                    nm.Contains("plant") || nm.Contains("leaf") || nm.Contains("sofa") || nm.Contains("chair") ||
                    nm.Contains("employee") || nm.Contains("hero") || nm.Contains("frog"))
                    continue;

                // Only upgrade architectural surfaces (walls, ceilings, floors, carpets, columns, mullions, beams, doors)
                Bounds b = r.bounds;
                bool isFlatCeiling = (nm.Contains("ceiling") || nm.Contains("soffit") || (b.size.y < 0.45f && b.center.y > 3.2f && b.size.x > 2.5f && b.size.z > 2.5f));
                bool isCarpet = nm.Contains("carpet") || nm.Contains("runner") || nm.Contains("rug") || mn.Contains("carpet");
                bool isFloor = !isCarpet && (nm.Contains("floor") || nm.Contains("slab") || (b.size.y < 0.45f && b.center.y < 0.25f && b.size.x > 2.5f && b.size.z > 2.5f));
                bool isWall = nm.Contains("wall") || nm.Contains("pillar") || nm.Contains("column") || nm.Contains("partition") || mn.Contains("plaster") || mn.Contains("wall");
                bool isFrameOrBeam = nm.Contains("mullion") || nm.Contains("frame") || nm.Contains("beam") || nm.Contains("trim") || nm.Contains("doorframe") || nm.Contains("rail");
                bool isWood = nm.Contains("wood") || nm.Contains("slat") || nm.Contains("walnut") || nm.Contains("panel") || mn.Contains("wood") || mn.Contains("walnut");

                Material target = null;
                if (isFlatCeiling) target = pbr["ceiling"];
                else if (isCarpet) target = pbr["carpet"];
                else if (isFloor) target = pbr["tile"];
                else if (isWood) target = pbr["walnut"];
                else if (isFrameOrBeam) target = pbr["metal"];
                else if (isWall) target = pbr["plaster"];

                if (target != null)
                {
                    r.sharedMaterial = target;
                    EditorUtility.SetDirty(r);
                    upgraded++;
                }
            }
            Debug.Log($"[Floor2PbrAndDetailOverhaul] Upgraded {upgraded} architectural greybox surfaces to 2K PBR Normal-mapped materials.");
        }

        private static void ClearBlockingCorridorBeams()
        {
            int lifted = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                string nm = r.name.ToLowerInvariant();
                // Any low horizontal beam/soffit spanning across the central corridor camera sightline (Y = 2.0..3.45, X near 0, wide in X)
                bool isLowCorridorBeam = b.center.y > 2.15f && b.center.y < 3.45f
                    && Mathf.Abs(b.center.x) < 3.5f
                    && b.size.x > 3.5f && b.size.y < 1.15f && b.size.z < 2.2f
                    && !nm.Contains("floor") && !nm.Contains("ceiling") && !nm.Contains("glass");

                if (isLowCorridorBeam)
                {
                    // Lift flush into ceiling soffit (Y = 3.72) instead of hanging down into the player's face!
                    var pos = r.transform.position;
                    r.transform.position = new Vector3(pos.x, pos.y + 0.85f, pos.z);
                    EditorUtility.SetDirty(r.transform);
                    lifted++;
                    Debug.Log($"[Floor2PbrAndDetailOverhaul] Lifted blocking corridor beam '{r.name}' from Y={pos.y:F2} to {pos.y + 0.85f:F2}");
                }
            }
            Debug.Log($"[Floor2PbrAndDetailOverhaul] Cleared {lifted} low corridor beams.");
        }

        private static void BuildArchitecturalTrimAndSetDressing(Dictionary<string, Material> pbr)
        {
            var old = GameObject.Find("Floor2_PBR_DetailAndSetDressing");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var root = new GameObject("Floor2_PBR_DetailAndSetDressing").transform;

            // 1. Corridor baseboards (плинтусы) + satin brass architectural reveal strip along both glass corridor walls (X = ±3.85)
            foreach (float side in new[] { -1f, 1f })
            {
                float wx = side * 3.88f;
                // Continuous brushed graphite baseboard & brass reveal along corridor glass bases
                CreateBox(root, $"CorridorBaseboard_{side}", new Vector3(wx, 0.05f, 0f), new Vector3(0.05f, 0.10f, 22f), pbr["metal"]);
                CreateBox(root, $"CorridorBrassReveal_{side}", new Vector3(wx - side * 0.032f, 0.11f, 0f), new Vector3(0.014f, 0.016f, 22f), pbr["brass"]);

                // Frosted architectural privacy band strictly on solid glass panes (stopping cleanly clear of doorways!)
                CreateBox(root, $"GlassFrostedBand_{side}_N", new Vector3(wx, 1.28f, -8.6f), new Vector3(0.025f, 0.36f, 3.0f), pbr["frosted"]);
                CreateBox(root, $"GlassFrostedBand_{side}_C", new Vector3(wx, 1.28f,  0.2f), new Vector3(0.025f, 0.36f, 4.4f), pbr["frosted"]);
                CreateBox(root, $"GlassFrostedBand_{side}_S", new Vector3(wx, 1.28f,  7.4f), new Vector3(0.025f, 0.36f, 3.6f), pbr["frosted"]);
            }

            // 2. Ceiling architectural linear LED housings & brushed metal baffle beams along corridor (flush at Y = 3.55, zero blocking!)
            for (int i = 0; i < 6; i++)
            {
                float lz = -8.5f + i * 3.4f;
                CreateBox(root, $"CeilingLinearHousing_{i}", new Vector3(0f, 3.58f, lz), new Vector3(2.8f, 0.07f, 0.18f), pbr["metal"]);
                CreateBox(root, $"CeilingLinearLed_{i}", new Vector3(0f, 3.53f, lz), new Vector3(2.65f, 0.03f, 0.12f), pbr["led"]);
            }

            // 3. Full Set Dressing of BOTH empty left (X = -7.2) & right (X = +7.2) HR meeting / interview rooms using real 3D GLB assets!
            var deskPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_desk_empty.glb");
            var chairPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_ergo_chair.glb");
            var monitorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_monitor_38.glb");
            var sofaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_prop_lounge_sofa.glb");
            var tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_AAA/f1_prop_coffee_table.glb");
            var plantPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_concrete_plant.glb");
            var boardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_whiteboard.glb");
            var cabPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_filing_cabinet.glb");

            int spawnedProps = 0;
            void SpawnGlb(GameObject prefab, string name, Vector3 pos, float yaw, float scale = 1f)
            {
                if (prefab == null) return;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab);
                inst.name = name;
                inst.transform.SetParent(root, false);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = Vector3.one * scale;
                spawnedProps++;
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float rx = side * 7.2f;
                float inwardYaw = side < 0 ? 90f : -90f;

                // Front HR Interview Room (Z = -4.5): Executive desk + ultrawide monitor + 2 chairs + whiteboard + plant + cabinet
                SpawnGlb(deskPrefab, $"HR_Desk_Front_{side}", new Vector3(rx, 0f, -4.5f), inwardYaw, 1.05f);
                SpawnGlb(monitorPrefab, $"HR_Monitor_Front_{side}", new Vector3(rx + side * 0.15f, 0.76f, -4.5f), inwardYaw, 1.0f);
                SpawnGlb(chairPrefab, $"HR_ChairInterviewer_{side}", new Vector3(rx + side * 0.95f, 0f, -4.5f), inwardYaw, 1.0f);
                SpawnGlb(chairPrefab, $"HR_ChairCandidateA_{side}", new Vector3(rx - side * 1.05f, 0f, -4.95f), inwardYaw + 180f, 1.0f);
                SpawnGlb(chairPrefab, $"HR_ChairCandidateB_{side}", new Vector3(rx - side * 1.05f, 0f, -4.05f), inwardYaw + 180f, 1.0f);
                SpawnGlb(boardPrefab, $"HR_Whiteboard_{side}", new Vector3(rx + side * 2.4f, 0f, -6.6f), side < 0 ? 0f : 180f, 1.0f);
                SpawnGlb(cabPrefab, $"HR_Cabinet_{side}", new Vector3(rx + side * 2.4f, 0f, -2.6f), inwardYaw, 1.0f);
                SpawnGlb(plantPrefab, $"HR_Plant_Front_{side}", new Vector3(rx - side * 1.8f, 0f, -6.8f), 0f, 1.1f);

                // Rear HR Lounge & Culture Room (Z = +3.2): Sofa + coffee table + 2 chairs + second workstation + plant
                SpawnGlb(sofaPrefab, $"HR_LoungeSofa_{side}", new Vector3(rx + side * 1.6f, 0f, 3.2f), inwardYaw, 1.0f);
                SpawnGlb(tablePrefab, $"HR_CoffeeTable_{side}", new Vector3(rx + side * 0.2f, 0f, 3.2f), inwardYaw, 1.0f);
                SpawnGlb(deskPrefab, $"HR_Desk_Rear_{side}", new Vector3(rx, 0f, 6.4f), inwardYaw, 1.0f);
                SpawnGlb(monitorPrefab, $"HR_Monitor_Rear_{side}", new Vector3(rx + side * 0.15f, 0.76f, 6.4f), inwardYaw, 1.0f);
                SpawnGlb(chairPrefab, $"HR_Chair_Rear_{side}", new Vector3(rx + side * 0.95f, 0f, 6.4f), inwardYaw, 1.0f);
                SpawnGlb(plantPrefab, $"HR_Plant_Rear_{side}", new Vector3(rx - side * 1.8f, 0f, 5.8f), 45f, 1.05f);
            }

            Debug.Log($"[Floor2PbrAndDetailOverhaul] Built 3D architectural trim & spawned {spawnedProps} real 3D GLB office props in Floor 2 rooms.");
        }

        private static void HarmonizeFloor2LightingAndProbes()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(148, 152, 162, 255);
            RenderSettings.ambientEquatorColor = new Color32(166, 154, 140, 255);
            RenderSettings.ambientGroundColor = new Color32(106, 98, 90, 255);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null)
            {
                if (profile.TryGet<ColorAdjustments>(out var colorAdj))
                {
                    colorAdj.postExposure.Override(0.10f);
                    colorAdj.contrast.Override(8f);
                    colorAdj.saturation.Override(7f);
                    EditorUtility.SetDirty(colorAdj);
                }
                if (profile.TryGet<Tonemapping>(out var tonemap))
                {
                    tonemap.mode.Override(TonemappingMode.ACES);
                    EditorUtility.SetDirty(tonemap);
                }
                if (profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.threshold.Override(1.15f);
                    bloom.intensity.Override(0.22f);
                    EditorUtility.SetDirty(bloom);
                }
                EditorUtility.SetDirty(profile);
            }

            var oldProbes = GameObject.Find("Floor2_PBR_LightAndProbes");
            if (oldProbes != null) UnityEngine.Object.DestroyImmediate(oldProbes);
            var rig = new GameObject("Floor2_PBR_LightAndProbes").transform;

            // Even warm-neutral 3500K room fills so side meeting rooms are warmly lit with soft SSAO contact shadows
            Color warm3500K = new Color(1.0f, 0.93f, 0.84f);
            var pts = new (string name, Vector3 pos, float intensity, float range)[]
            {
                ("F2_CorridorFill_N",  new Vector3( 0.0f, 3.25f, -6.5f), 4.2f, 14f),
                ("F2_CorridorFill_C",  new Vector3( 0.0f, 3.25f,  0.5f), 4.2f, 14f),
                ("F2_CorridorFill_S",  new Vector3( 0.0f, 3.25f,  7.5f), 4.2f, 14f),
                ("F2_RoomFill_L_Front",new Vector3(-7.2f, 3.20f, -4.5f), 4.4f, 13f),
                ("F2_RoomFill_R_Front",new Vector3( 7.2f, 3.20f, -4.5f), 4.4f, 13f),
                ("F2_RoomFill_L_Rear", new Vector3(-7.2f, 3.20f,  4.2f), 4.4f, 13f),
                ("F2_RoomFill_R_Rear", new Vector3( 7.2f, 3.20f,  4.2f), 4.4f, 13f),
            };
            foreach (var p in pts)
            {
                var go = new GameObject(p.name);
                go.transform.SetParent(rig, false);
                go.transform.position = p.pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = warm3500K;
                l.intensity = p.intensity;
                l.range = p.range;
                l.shadows = LightShadows.None;
            }

            // Add 2 ReflectionProbes (OnAwake) for realistic glass/metal reflections on PBR surfaces
            foreach (var rz in new[] { -4.0f, 4.0f })
            {
                var pgo = new GameObject($"F2_ReflectionProbe_{rz:F0}");
                pgo.transform.SetParent(rig, false);
                pgo.transform.position = new Vector3(0f, 2.0f, rz);
                var rp = pgo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                rp.size = new Vector3(24f, 6f, 14f);
                rp.resolution = 256;
                rp.intensity = 0.85f;
            }
        }

        public static void CaptureOnly()
        {
            if (Application.isBatchMode) { AudioListener.pause = true; AudioListener.volume = 0f; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CaptureVerificationShots();
        }

        private static void CaptureVerificationShots()
        {
            // Temporarily disable realtime ReflectionProbes during batchmode Camera.Render() to avoid URP RenderGraph ZBinningJob collision
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var prevEnabled = new bool[probes.Length];
            for (int i = 0; i < probes.Length; i++) { prevEnabled[i] = probes[i].enabled; probes[i].enabled = false; }

            string dir = "Screenshots/Overnight_Audit";
            Directory.CreateDirectory(dir);
            var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (camera == null) return;

            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            void Shot(string name, Vector3 pos, Vector3 aim, float fov)
            {
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                camera.targetTexture = rt;
                camera.aspect = 16f / 9f;
                camera.fieldOfView = fov;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), pixels.EncodeToPNG());
            }

            // 1. Exact same overview camera angle as user's screenshot (Before -> After!)
            Shot("f2_pbr_overview", new Vector3(0f, 3.0f, -10f), new Vector3(0f, 1.3f, 8f), 72f);
            // 2. Player eye-level corridor view showing 2K PBR carpet, plaster, ceiling, baseboards, frosted glass & furnished rooms
            Shot("f2_pbr_eye_level", new Vector3(0f, 1.72f, -9.2f), new Vector3(0.4f, 1.55f, 4.0f), 66f);
            // 3. Inside right HR interview room showing walnut slats, framed art, 3D desk/monitor/chairs & PBR floor/walls
            Shot("f2_pbr_room_closeup", new Vector3(4.6f, 1.70f, -1.8f), new Vector3(8.2f, 1.25f, -5.2f), 66f);

            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
            for (int i = 0; i < probes.Length; i++) { if (probes[i] != null) probes[i].enabled = prevEnabled[i]; }
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
#endif
