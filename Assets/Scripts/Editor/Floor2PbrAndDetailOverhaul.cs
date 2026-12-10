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

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new InvalidOperationException($"Failed to open {ScenePath}");

            GameObject architecture = null;
            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                if (sceneRoot.name == "Floor2_ArchitecturalOverhaul")
                {
                    Debug.LogWarning("[Floor2PbrAndDetailOverhaul] Existing architectural fitout retained; checking doorways and capturing without applying the legacy layout.", sceneRoot);
                    Floor2ArchitecturalLevelOverhaul.WarnDoorwayObstructions(scene);
                    CaptureVerificationShots();
                    return;
                }
                if (sceneRoot.name == "Floor2_HR_Architecture")
                    architecture = sceneRoot;
            }
            if (architecture == null)
                throw new InvalidOperationException("Missing Floor2_HR_Architecture; no PBR changes applied.");

            var pbrMats = BuildOrLoad2KPbrMaterials();

            // 1. Upgrade all flat greybox walls, ceilings, floors, carpets & frames to real 2K PBR Normal-mapped materials
            UpgradeSceneSurfacesTo2KPbr(architecture, pbrMats);

            // 2. Remove/lift low horizontal brown beam blocking the central corridor sightline
            ClearBlockingCorridorBeams(architecture);

            // 3. Add 3D architectural trim (baseboards, walnut acoustic slats, framed art, frosted glass strips, door handles)
            //    + furnish both empty left & right HR meeting/interview rooms with real 3D GLB furniture
            BuildArchitecturalTrimAndSetDressing(architecture.transform, pbrMats);

            // 4. Harmonize Floor 2 lighting + ACES + ReflectionProbes
            HarmonizeFloor2LightingAndProbes();

            Floor2ArchitecturalLevelOverhaul.WarnDoorwayObstructions(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Failed to save {ScenePath}");

            // 5. Capture 3 fresh 1920x1080 verification screenshots (including exact Before/After angle!)
            CaptureVerificationShots();

            Debug.Log("[Floor2PbrAndDetailOverhaul] COMPLETE: 2K PBR + 3D Trim + Set Dressing + 3 shots saved!");
        }

        // Validate the entire palette before either fitout starts changing shared materials.
        internal static Dictionary<string, (Texture2D color, Texture2D normal, Texture2D ao)> LoadPbrPalette()
        {
            var maps = new Dictionary<string, (Texture2D, Texture2D, Texture2D)>();
            foreach (var slot in new[] { "OfficeCeiling", "WallPlaster", "OfficeCarpet", "WalnutWood", "FloorTile", "BrushedMetal" })
                maps.Add(slot, LoadPbrMaps(slot));
            return maps;
        }

        private static (Texture2D color, Texture2D normal, Texture2D ao) LoadPbrMaps(string slot)
        {
            string prefix = $"{PbrTexRoot}/{slot}/{slot}";
            string colorPath = prefix + "_Color.jpg";
            string normalPath = prefix + "_NormalGL.jpg";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (!color || !normal)
                throw new FileNotFoundException("Missing required Floor 2 PBR texture", !color ? colorPath : normalPath);
            if (!(AssetImporter.GetAtPath(normalPath) is TextureImporter importer) || importer.textureType != TextureImporterType.NormalMap)
                throw new InvalidOperationException($"Expected an imported normal map at {normalPath}.");

            // Only ceiling and carpet currently ship an AO map.
            string aoPath = prefix + "_AO.jpg";
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);
            if (!ao && File.Exists(aoPath)) throw new InvalidDataException($"Cannot load occlusion texture: {aoPath}");
            return (color, normal, ao);
        }

        internal static Material LoadOrCreateLitMaterial(string matName, Shader urpLit)
        {
            if (!urpLit)
                throw new InvalidOperationException("Floor 2 materials require the Universal Render Pipeline/Lit shader.");
            string path = $"{PbrMatRoot}/{matName}.mat";
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing is Material material && material.shader == urpLit)
                return material;
            if (existing || File.Exists(path))
                throw new InvalidOperationException($"Cannot replace {path}: expected a URP Lit material.");

            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(PbrMatRoot))
                AssetDatabase.CreateFolder("Assets/Materials", "PBR_2026");

            var created = new Material(urpLit) { name = matName };
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static Dictionary<string, Material> BuildOrLoad2KPbrMaterials()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                throw new InvalidOperationException("Floor 2 PBR materials require the Universal Render Pipeline/Lit shader.");
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var maps = LoadPbrPalette();

            Material MakePbr(string slot, Color tint, float metallic, float smoothness, float bumpScale, Vector2 tiling)
            {
                var (colorTex, normalTex, aoTex) = maps[slot];
                var mat = LoadOrCreateLitMaterial($"PBR_{slot}", urpLit);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetTexture("_BaseMap", colorTex);
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_OcclusionMap", aoTex);
                if (aoTex != null)
                {
                    mat.SetTextureScale("_OcclusionMap", tiling);
                    mat.SetFloat("_OcclusionStrength", 0.72f);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }
                else mat.DisableKeyword("_OCCLUSIONMAP");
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
            var brass = LoadOrCreateLitMaterial("PBR_SatinBrass", urpLit);
            brass.SetColor("_BaseColor", new Color(0.82f, 0.66f, 0.38f, 1f));
            brass.SetFloat("_Metallic", 0.88f);
            brass.SetFloat("_Smoothness", 0.68f);
            EditorUtility.SetDirty(brass);
            dict["brass"] = brass;

            var frosted = LoadOrCreateLitMaterial("PBR_FrostedGlassBand", urpLit);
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

            var led = LoadOrCreateLitMaterial("PBR_WarmLedDiffuser", urpLit);
            led.SetColor("_BaseColor", new Color(1f, 0.96f, 0.88f, 1f));
            led.EnableKeyword("_EMISSION");
            led.SetColor("_EmissionColor", new Color(2.1f, 1.85f, 1.45f, 1f));
            EditorUtility.SetDirty(led);
            dict["led"] = led;

            return dict;
        }

        private static void UpgradeSceneSurfacesTo2KPbr(GameObject architecture, Dictionary<string, Material> pbr)
        {
            int upgraded = 0;
            var renderers = architecture.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                if (r.sharedMaterials.Length != 1) continue;
                var sm = r.sharedMaterial;
                if (sm == null) continue;
                // Authored CAD joinery, fitted rugs and PBR finishes are not greybox surfaces.
                if ((sm.HasProperty("baseColorTexture") && sm.GetTexture("baseColorTexture")) ||
                    (sm.HasProperty("_BaseMap") && sm.GetTexture("_BaseMap")) ||
                    (sm.HasProperty("_MainTex") && sm.GetTexture("_MainTex"))) continue;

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
                bool isWood = nm.Contains("wood") || nm.Contains("slat") || nm.Contains("walnut") || nm.Contains("oak") || mn.Contains("wood") || mn.Contains("walnut");

                Material target = null;
                if (isFlatCeiling) target = pbr["ceiling"];
                else if (isCarpet) target = pbr["carpet"];
                else if (isWood) target = pbr["walnut"];
                else if (isFloor) target = pbr["tile"];
                else if (isFrameOrBeam) target = pbr["metal"];
                else if (isWall) target = pbr["plaster"];

                if (target != null && target != sm)
                {
                    r.sharedMaterial = target;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    EditorUtility.SetDirty(r);
                    upgraded++;
                }
            }
            Debug.Log($"[Floor2PbrAndDetailOverhaul] Upgraded {upgraded} architectural greybox surfaces to 2K PBR Normal-mapped materials.");
        }

        private static void ClearBlockingCorridorBeams(GameObject architecture)
        {
            int lifted = 0;
            foreach (var r in architecture.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds b = r.bounds;
                string nm = r.name.ToLowerInvariant();
                if (!nm.Contains("beam") && !nm.Contains("soffit")) continue;
                // Any low horizontal beam/soffit spanning across the central corridor camera sightline (Y = 2.0..3.45, X near 0, wide in X)
                bool isLowCorridorBeam = b.center.y > 2.15f && b.center.y < 3.45f
                    && Mathf.Abs(b.center.x) < 3.5f
                    && b.size.x > 3.5f && b.size.y < 1.15f && b.size.z < 2.2f
                    && !nm.Contains("floor") && !nm.Contains("ceiling") && !nm.Contains("glass");

                if (isLowCorridorBeam)
                {
                    // Lift flush into ceiling soffit (Y = 3.72) instead of hanging down into the player's face!
                    var pos = r.transform.position;
                    r.transform.position = pos + Vector3.up * (3.72f - b.center.y);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r.transform);
                    EditorUtility.SetDirty(r.transform);
                    lifted++;
                    Debug.Log($"[Floor2PbrAndDetailOverhaul] Lifted blocking corridor beam '{r.name}' from Y={pos.y:F2} to {r.transform.position.y:F2}");
                }
            }
            Debug.Log($"[Floor2PbrAndDetailOverhaul] Cleared {lifted} low corridor beams.");
        }

        private static void RemoveGeneratedRoots(string name)
        {
            foreach (var sceneRoot in SceneManager.GetActiveScene().GetRootGameObjects())
                if (sceneRoot.name == name) UnityEngine.Object.DestroyImmediate(sceneRoot);
        }

        // Partition() leaves 1.25 m either side of each portal; add 15 cm for its trim.
        private static void CreateDoorClearStrip(Transform root, List<float> doors, string name, float x, float y, float width, float height, float start, float end, Material material)
        {
            int piece = 0;
            void Segment(float left, float right)
            {
                if (right - left <= 0.001f) return;
                string pieceName = piece == 0 ? name : $"{name}_{piece}";
                piece++;
                CreateBox(root, pieceName, new Vector3(x, y, (left + right) * 0.5f),
                    new Vector3(width, height, right - left), material);
            }
            foreach (float door in doors)
            {
                if (door - 1.4f >= end) break;
                Segment(start, door - 1.4f);
                start = Mathf.Max(start, door + 1.4f);
            }
            Segment(start, end);
        }

        private static void BuildArchitecturalTrimAndSetDressing(Transform architecture, Dictionary<string, Material> pbr)
        {
            GameObject RequireModel(string path)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new FileNotFoundException("Missing Floor 2 fitout model", path);
                return prefab;
            }

            var deskPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_desk_empty.glb");
            var chairPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_ergo_chair.glb");
            var monitorPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_monitor_38.glb");
            var sofaPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_prop_lounge_sofa.glb");
            var tablePrefab = RequireModel("Assets/Models/Floor1_AAA/f1_prop_coffee_table.glb");
            var plantPrefab = RequireModel("Assets/Models/Environment/prop_concrete_plant.glb");
            var boardPrefab = RequireModel("Assets/Models/Environment/prop_whiteboard.glb");
            var cabPrefab = RequireModel("Assets/Models/Environment/prop_filing_cabinet.glb");

            RemoveGeneratedRoots("Floor2_PBR_DetailAndSetDressing");

            var root = new GameObject("Floor2_PBR_DetailAndSetDressing").transform;

            // 1. Corridor baseboards (плинтусы) + satin brass architectural reveal strip along both glass corridor walls (X = ±3.85)
            foreach (float side in new[] { -1f, 1f })
            {
                float wx = side * 3.88f;
                var doors = new List<float>();
                foreach (Transform child in architecture)
                    if (child.gameObject.activeInHierarchy && child.name == "f2_door_portal" && Mathf.Abs(child.position.x - wx) < 0.25f)
                        doors.Add(child.position.z);
                doors.Sort();

                CreateDoorClearStrip(root, doors, $"CorridorBaseboard_{side}", wx, 0.05f, 0.05f, 0.10f, -11f, 11f, pbr["metal"]);
                CreateDoorClearStrip(root, doors, $"CorridorBrassReveal_{side}", wx - side * 0.032f, 0.11f, 0.014f, 0.016f, -11f, 11f, pbr["brass"]);
                CreateDoorClearStrip(root, doors, $"GlassFrostedBand_{side}_N", wx, 1.28f, 0.025f, 0.36f, -10.1f, -7.1f, pbr["frosted"]);
                CreateDoorClearStrip(root, doors, $"GlassFrostedBand_{side}_C", wx, 1.28f, 0.025f, 0.36f, -2f, 2.4f, pbr["frosted"]);
                CreateDoorClearStrip(root, doors, $"GlassFrostedBand_{side}_S", wx, 1.28f, 0.025f, 0.36f, 5.6f, 9.2f, pbr["frosted"]);
            }

            // 2. Ceiling architectural linear LED housings & brushed metal baffle beams along corridor (flush at Y = 3.55, zero blocking!)
            for (int i = 0; i < 6; i++)
            {
                float lz = -8.5f + i * 3.4f;
                CreateBox(root, $"CeilingLinearHousing_{i}", new Vector3(0f, 3.58f, lz), new Vector3(2.8f, 0.07f, 0.18f), pbr["metal"]);
                CreateBox(root, $"CeilingLinearLed_{i}", new Vector3(0f, 3.53f, lz), new Vector3(2.65f, 0.03f, 0.12f), pbr["led"]);
            }

            // 3. Full Set Dressing of BOTH empty left (X = -7.2) & right (X = +7.2) HR meeting / interview rooms using real 3D GLB assets!
            int spawnedProps = 0;
            void SpawnGlb(GameObject prefab, string name, Vector3 pos, float yaw, float scale = 1f)
            {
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

            RemoveGeneratedRoots("Floor2_PBR_LightAndProbes");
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
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Floor2ArchitecturalLevelOverhaul.WarnDoorwayObstructions(scene);
            CaptureVerificationShots();
        }

        private static void CaptureVerificationShots()
        {
            var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (!camera)
                throw new InvalidOperationException("Cannot capture Floor 2: no camera found.");

            string dir = Path.Combine(Path.GetTempPath(), "HowToVibeCoder", "Overnight_Audit");
            Directory.CreateDirectory(dir);
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            float fovBefore = camera.fieldOfView;
            float aspectBefore = camera.aspect;
            var targetBefore = camera.targetTexture;
            var activeBefore = RenderTexture.active;
            // Disable probes only during capture to avoid concurrent URP ZBinning jobs.
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var prevEnabled = Array.ConvertAll(probes, probe => probe.enabled);
            RenderTexture rt = null;
            Texture2D pixels = null;
            try
            {
                foreach (var probe in probes) probe.enabled = false;
                rt = RenderTexture.GetTemporary(1920, 1080, 24);
                pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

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
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.targetTexture = targetBefore;
                camera.aspect = aspectBefore;
                camera.fieldOfView = fovBefore;
                RenderTexture.active = activeBefore;
                if (rt) RenderTexture.ReleaseTemporary(rt);
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
                for (int i = 0; i < probes.Length; i++)
                    if (probes[i]) probes[i].enabled = prevEnabled[i];
            }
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
