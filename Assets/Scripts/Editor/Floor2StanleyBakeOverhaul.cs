using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Floor2;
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
    /// 3. Upgrades corridor glass partitions (brushed-anthracite double-profile frames, ajar glass doors with pull handles/pivots,
    ///    and subtle translucent etched privacy bands) and restroom marble porcelain, lighting, planar mirrors, & flushable toilets.
    /// 4. Upgrades exterior Floor 2 skyline towers to 2K MoscowCitySkyline materials.
    /// 5. Replaces unshadowed ceiling PointLights with downward-facing Baked Area Lights, Baked ReflectionProbes,
    ///    a full LightProbeGroup grid, and Progressive GPU Lightmap Baking.
    /// 6. Enables SMAA High anti-aliasing on Camera.main and captures 1920x1080 verification screenshots.
    /// </summary>
    public static class Floor2StanleyBakeOverhaul
    {
        private const string ScenePath = "Assets/Scenes/Floor2_HR.unity";
        private const string PbrMatDir = "Assets/Materials/PBR_2026";
        private const string PbrTexDir = "Assets/Textures/PBR_2026";
        private const string ProfilePath = "Assets/Settings/Floor2_HR_PostProcess.asset";
        private const string LightingSettingsPath = "Assets/Settings/Floor2_Stanley_LightingSettings.lighting";
        private const string ShotDir = @"C:\Users\se-20\.gemini\antigravity\brain\fca70d60-4996-49ee-ad82-7bcc86980de1";

        private const string RunnerRootName = "F2_Stanley_CorridorRunner";
        private const string GlazingRootName = "F2_ArchGlazing_Overhaul";
        private const string WcFixturesRootName = "F2_WC_ArchLightingFixtures";
        private const string BakedRigName = "F2_Stanley_BakedLighting";

        [MenuItem("Tools/HowToVibeCoder/Floor 2 Stanley Parable GPU GI Bake")]
        public static void Run()
        {
            AudioListener.volume = 0f;
            Debug.Log("[Floor2Stanley] Opening Floor2_HR.unity...");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 0. Ensure all scene-embedded GLB materials retain live textures after GLB reimports
            MultiFloorStanleyBakeOverhaul.RepairBrokenSceneEmbeddedGlbTextures();

            // 1. Replace pixelated mosaic corridor carpet with seamless 2K PBR runner & refine floor tiling
            ReplaceMosaicCorridorCarpet();

            // 1b. Upgrade corridor glass partitions (chamfered brushed-anthracite frames, ajar glass doors, subtle etched privacy band)
            UpgradeCorridorArchitecturalGlazing();

            // Includes the same in-place stall rebuild used by ApplyRestroomVisualsBatch.
            UpgradeRestroomMarbleAndFixtures();

            // 2. Restore clean original GLB skyline facades (avoid UV-stretched overrides), polish kitchen microwave & cafe chair physics
            UpgradeExteriorSkyline();
            PolishKitchenMicrowave();
            PolishKitchenCafeChairsAndPhysics();

            BuildLivingCorridorProps();
            PolishRoomDetails();

            // 3. Configure static GI flags safely (Lightmap for primitives/UV2, LightProbes for GLBs without UV2)
            ConfigureStaticGI();

            // 4. Replace harsh ceiling PointLights with downward Baked Area Lights + Baked ReflectionProbes + LightProbeGroup
            BuildBakedArchitecturalLighting();

            // 5. Enable crisp SMAA High on Camera.main
            ConfigureCameraAntiAliasing();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 6. Bake real Global Illumination with Progressive GPU Lightmapper
            StanleyBakeLighting.BakeGpuLightmaps(LightingSettingsPath, 2);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            // 7. Automated verification of toilets, planar mirrors, glazing, & marble assets
            VerifyFloor2Pass();

            // 8. Capture fresh 1920x1080 verification screenshots (including live planar mirror reflections!)
            CaptureScreenshots();

            Debug.Log("[Floor2Stanley] Overhaul + GPU GI bake + verification + screenshots complete!");
        }

        [MenuItem("Tools/HowToVibeCoder/Floor 2 Detail Pass (No Lighting Bake)")]
        public static void ApplyDetailPass()
        {
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PolishRoomDetails();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save Floor 2 detail pass.");
        }

        [MenuItem("Tools/HowToVibeCoder/Floor 2 Restroom Visuals (No Lighting Bake)")]
        public static void ApplyRestroomVisualsBatch()
        {
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ApplyRestroomAndSkirting();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save the Floor 2 restroom.");
        }

        [MenuItem("Tools/HowToVibeCoder/Floor 2 Restroom Visuals + GPU Lightmap Rebake")]
        public static void ApplyRestroomVisualsAndRebakeBatch()
        {
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ApplyRestroomAndSkirting();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save the Floor 2 restroom before lightmap bake.");
            StanleyBakeLighting.BakeGpuLightmaps(LightingSettingsPath, 2);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save the Floor 2 restroom after lightmap bake.");
        }

        private const string DetailRootName = "F2_RoomDetails";

        private static void PolishRoomDetails()
        {
            var old = GameObject.Find(DetailRootName);
            // Paper and appliance graphics follow the moving prop or prefab, not the room root.
            foreach (var transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (transform != null && transform.name == DetailRootName + "_Attached")
                    UnityEngine.Object.DestroyImmediate(transform.gameObject);
            }
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(DetailRootName).transform;

            Material dark = DetailMaterial("ArchAnthraciteFrame");
            Material metal = DetailMaterial("StainlessSteel");
            Material brass = DetailMaterial("SatinBrass");
            Material porcelain = DetailMaterial("PorcelainWhite");
            Material coffee = DetailMaterial("CoffeePuddle");

            var restSign = RequireDetailObject("Sign_Lounge_Zone").transform;
            restSign.SetPositionAndRotation(new Vector3(3.895f, 2.66f, 5.35f), Quaternion.Euler(0, 90, 0));
            // Both signs are on the corridor face, with the lounge plaque mounted to the glazing transom.
            RequireDetailObject("Sign_Corridor_Lounge").transform.position = new Vector3(3.895f, 3.35f, 9f);

            var cabinet = RequireDetailObject("Kitchen_UpperCabs").GetComponent<MeshRenderer>();
            Bounds carcass = cabinet.bounds;
            float doorWidth = carcass.size.x / 10f;
            for (int i = 0; i < 10; i++)
            {
                float x = carcass.min.x + (i + 0.5f) * doorWidth;
                float z = carcass.min.z;
                DetailBox(root, $"Upper cabinet door {i + 1}", new Vector3(x, carcass.center.y, z - 0.011f),
                    new Vector3(doorWidth - 0.008f, carcass.size.y - 0.022f, 0.022f), cabinet.sharedMaterial);
                float y = carcass.min.y + 0.105f;
                foreach (float end in new[] { -0.052f, 0.052f })
                    DetailBox(root, "Pull mount", new Vector3(x + end, y, z - 0.033f), new Vector3(0.012f, 0.012f, 0.024f), brass);
                DetailBox(root, "Satin brass pull", new Vector3(x, y, z - 0.047f), new Vector3(0.126f, 0.012f, 0.012f), brass);
            }

            var microwave = RequireDetailObject("f2_microwave").transform;
            BuildMicrowaveFace(microwave, dark, metal);

            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                // There is a second, identical bar in reception. Leave it untouched.
                var filter = r.GetComponent<MeshFilter>();
                if (r.bounds.center.x < 14f || filter == null ||
                    AssetDatabase.GetAssetPath(filter.sharedMesh) != "Assets/Models/Floor2_CAD/f2_matcha_bar.glb") continue;
                var slots = r.sharedMaterials;
                if (slots.Length != 4) continue;
                slots[3] = slots[0]; // integrate the old bright plaster insert into the oak front
                r.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            // The island GLB already includes a continuous countertop.
            cabinet.transform.parent.Find("Kitchen_BarOverhangTop").gameObject.SetActive(false);
            RequireDetailObject("HalfOpenPizzaBox").transform.position = new Vector3(18.47f, 1.064f, 10.96f);

            BuildRecessedVanity(root, porcelain, metal, dark);
            BuildDryerDetails(root, metal, dark);
            BuildCoffeeDetail(root, coffee);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        private static void BuildMicrowaveFace(Transform microwave, Material dark, Material metal)
        {
            var face = new GameObject(DetailRootName + "_Attached").transform;
            face.SetParent(microwave, false);
            var glass = new Material(dark) { name = "Microwave smoked glass" };
            glass.SetTexture("_BaseMap", null);
            glass.SetTexture("_BumpMap", null);
            glass.SetColor("_BaseColor", new Color(0.035f, 0.055f, 0.066f));
            glass.SetFloat("_Metallic", 0.04f);
            glass.SetFloat("_Smoothness", 0.96f);
            // glTFast mirrors X when importing; the original window is on local +X.
            DetailBox(face, "Door gasket", new Vector3(0.034f, 0.17f, 0.228f), new Vector3(0.376f, 0.24f, 0.023f), dark);
            DetailBox(face, "Smoked glass door", new Vector3(0.045f, 0.17f, 0.242f), new Vector3(0.323f, 0.193f, 0.008f), glass);
            DetailBox(face, "Keypad faceplate", new Vector3(-0.213f, 0.169f, 0.247f), new Vector3(0.121f, 0.237f, 0.034f), dark);
            DetailBox(face, "Display window", new Vector3(-0.213f, 0.250f, 0.266f), new Vector3(0.090f, 0.034f, 0.005f), glass);
            Material display = DetailMaterial("VacuumLedCyan");
            // Seven-segment clock: fixed standby display, independent of the interaction station.
            string[] digits = { "bc", "abdeg", "abcdef", "abcdefg" }; // 12:08
            Vector2[] segments =
            {
                new Vector2(0, 0.009f), new Vector2(0.004f, 0.0045f), new Vector2(0.004f, -0.0045f),
                new Vector2(0, -0.009f), new Vector2(-0.004f, -0.0045f), new Vector2(-0.004f, 0.0045f),
                Vector2.zero
            };
            for (int digit = 0; digit < digits.Length; digit++)
            {
                // Seen from local +Z, the viewer's right is local -X.
                float x = -0.182f - digit * 0.017f - (digit >= 2 ? 0.011f : 0f);
                foreach (char segment in digits[digit])
                {
                    Vector2 offset = segments[segment - 'a'];
                    bool horizontal = offset.x == 0;
                    DetailBox(face, "Clock segment", new Vector3(x - offset.x, 0.250f + offset.y, 0.269f),
                        new Vector3(horizontal ? 0.007f : 0.0015f, horizontal ? 0.0015f : 0.007f, 0.001f), display);
                }
            }
            foreach (float y in new[] { 0.246f, 0.254f })
                DetailBox(face, "Clock colon", new Vector3(-0.213f, y, 0.269f), Vector3.one * 0.0018f, display);
            for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
                DetailBox(face, "Key", new Vector3(-0.242f + column * 0.029f, 0.206f - row * 0.026f, 0.266f),
                    new Vector3(0.018f, 0.014f, 0.005f), metal);
            DetailBox(face, "Start button", new Vector3(-0.213f, 0.099f, 0.267f), new Vector3(0.080f, 0.023f, 0.007f), metal);
        }

        private static void BuildRecessedVanity(Transform root, Material porcelain, Material metal, Material dark)
        {
            var original = RequireDetailObject("WC_VanityCounter");
            var counterRenderer = original.GetComponent<MeshRenderer>();
            // The original box is retained as a dimension/material source for subsequent bakes.
            var oldCollider = original.GetComponent<BoxCollider>();
            var counter = new Bounds(original.transform.TransformPoint(oldCollider.center),
                Vector3.Scale(oldCollider.size, original.transform.lossyScale));
            counterRenderer.enabled = false;
            oldCollider.enabled = false;

            var vanity = new DetailSurface();
            var glaze = new Material(porcelain) { name = "Vanity glazed ceramic" };
            glaze.SetColor("_BaseColor", new Color(0.66f, 0.68f, 0.67f));
            foreach (float x in new[] { -9.75f, -7.65f })
            {
                const float z = -6.415f;
                const float rx = 0.258f;
                const float rz = 0.201f;
                float y = counter.max.y;
                float left = x < counter.center.x ? counter.min.x : counter.center.x;
                float right = x < counter.center.x ? counter.center.x : counter.max.x;
                // Include rays through each section's corners so the cutout mesh exactly fills the rectangular slab.
                var angles = new List<float>();
                for (int i = 0; i < 64; i++) angles.Add(i * Mathf.PI * 2f / 64f);
                foreach (float edgeX in new[] { left, right })
                foreach (float edgeZ in new[] { counter.min.z, counter.max.z })
                {
                    float a = Mathf.Atan2(edgeZ - z, edgeX - x);
                    angles.Add(a < 0f ? a + 2f * Mathf.PI : a);
                }
                angles.Sort();
                var bowl = new DetailSurface();
                int ringCount = angles.Count;
                int first = vanity.Vertices.Count;
                for (int i = 0; i < ringCount; i++)
                {
                    Vector2 d = Direction(angles[i]);
                    float exitX = ((d.x >= 0f ? right : left) - x) / d.x;
                    float exitZ = ((d.y >= 0f ? counter.max.z : counter.min.z) - z) / d.y;
                    Vector2 outer = d * Mathf.Min(exitX, exitZ);
                    // Ray/ellipse intersection shares the exact profile with the ceramic rim.
                    float inner = 1f / new Vector2(d.x / rx, d.y / rz).magnitude;
                    vanity.Add(new Vector3(x + outer.x, y, z + outer.y));
                    vanity.Add(new Vector3(x + d.x * inner, y, z + d.y * inner));
                    int next = (i + 1) % ringCount;
                    vanity.Quad(first + i * 2, first + i * 2 + 1, first + next * 2 + 1, first + next * 2);

                    // Gentle rolled lip, then a continuous curved descent to the waste.
                    bowl.Add(new Vector3(d.x * inner, 0, d.y * inner));
                    bowl.Add(new Vector3(d.x * inner * 0.953f, 0.003f, d.y * inner * 0.953f));
                    bowl.Add(new Vector3(d.x * inner * 0.895f, -0.008f, d.y * inner * 0.895f));
                    bowl.Add(new Vector3(d.x * inner * 0.79f, -0.044f, d.y * inner * 0.79f));
                    bowl.Add(new Vector3(d.x * inner * 0.60f, -0.080f, d.y * inner * 0.60f));
                    bowl.Add(new Vector3(d.x * inner * 0.32f, -0.096f, d.y * inner * 0.32f));
                    bowl.Add(new Vector3(d.x * inner * 0.085f, -0.101f, d.y * inner * 0.085f));
                    for (int r = 0; r < 6; r++)
                        bowl.Quad(i * 7 + r, i * 7 + r + 1, next * 7 + r + 1, next * 7 + r);
                }
                var basin = DetailMesh(root, "Undermount ceramic basin", new Vector3(x, y, z), bowl.Build("Recessed porcelain"), glaze);
                basin.AddComponent<MeshCollider>().sharedMesh = basin.GetComponent<MeshFilter>().sharedMesh;
                DetailCylinder(root, "Steel waste fitting", new Vector3(x, y - 0.1f, z), new Vector3(0.054f, 0.003f, 0.054f), metal);
                DetailCylinder(root, "Waste opening", new Vector3(x, y - 0.097f, z), new Vector3(0.025f, 0.001f, 0.025f), dark);
            }
            float minX = counter.min.x, maxX = counter.max.x, minZ = counter.min.z, maxZ = counter.max.z;
            float top = counter.max.y, bottom = counter.min.y;
            vanity.Face(new Vector3(minX, top, minZ), new Vector3(maxX, top, minZ),
                new Vector3(maxX, bottom, minZ), new Vector3(minX, bottom, minZ));
            vanity.Face(new Vector3(maxX, top, minZ), new Vector3(maxX, top, maxZ),
                new Vector3(maxX, bottom, maxZ), new Vector3(maxX, bottom, minZ));
            vanity.Face(new Vector3(maxX, top, maxZ), new Vector3(minX, top, maxZ),
                new Vector3(minX, bottom, maxZ), new Vector3(maxX, bottom, maxZ));
            vanity.Face(new Vector3(minX, top, maxZ), new Vector3(minX, top, minZ),
                new Vector3(minX, bottom, minZ), new Vector3(minX, bottom, maxZ));
            var slab = DetailMesh(root, "Quartz worktop with two cutouts", Vector3.zero, vanity.Build("Cut quartz"), counterRenderer.sharedMaterial);
            slab.AddComponent<MeshCollider>().sharedMesh = slab.GetComponent<MeshFilter>().sharedMesh;
            foreach (var transform in original.transform.parent)
            {
                var fixture = (Transform)transform;
                if (fixture.name.StartsWith("WC_SinkInner_", StringComparison.Ordinal) ||
                    fixture.name.StartsWith("WC_SinkBasin_", StringComparison.Ordinal))
                    fixture.gameObject.SetActive(false);
            }
        }

        private static void BuildDryerDetails(Transform root, Material metal, Material dark)
        {
            Bounds body = RequireDetailObject("WC_HandDryer").GetComponent<MeshRenderer>().bounds;
            float x = body.center.x;
            float face = body.min.z;
            DetailBox(root, "Dryer service panel", new Vector3(x, body.center.y - 0.063f, face - 0.003f),
                new Vector3(0.217f, 0.163f, 0.009f), dark);
            DetailBox(root, "Dryer brushed steel face", new Vector3(x, body.center.y - 0.063f, face - 0.009f),
                new Vector3(0.206f, 0.151f, 0.008f), metal);
            for (int i = 0; i < 6; i++)
                DetailBox(root, "Intake slot", new Vector3(x, body.center.y - 0.018f - i * 0.014f, face - 0.014f),
                    new Vector3(0.137f, 0.0045f, 0.002f), dark);
            DetailBox(root, "Infrared sensor window", new Vector3(x - 0.031f, body.min.y + 0.039f, face - 0.014f),
                new Vector3(0.022f, 0.010f, 0.002f), dark);
            DetailBox(root, "Dryer status LED", new Vector3(x + 0.027f, body.min.y + 0.039f, face - 0.014f),
                new Vector3(0.007f, 0.004f, 0.002f), DetailMaterial("VacuumLedCyan"));
            DetailBox(root, "Air outlet slit", new Vector3(x, body.min.y - 0.01f, face - 0.001f),
                new Vector3(0.155f, 0.015f, 0.029f), dark);
        }

        private static void BuildCoffeeDetail(Transform root, Material coffee)
        {
            var legacy = GameObject.Find("CoffeePuddle");
            if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
            // Curved edge normals give the connected wet surface a narrow, view-dependent meniscus.
            var wet = new DetailSurface();
            wet.Add(new Vector3(0, 0.0025f, 0));
            const int count = 80;
            for (int i = 0; i < count; i++)
            {
                float a = 2f * Mathf.PI * i / count;
                float outline = 1f + 0.14f * Mathf.Cos(3f * a + 0.4f) + 0.08f * Mathf.Sin(5f * a);
                Vector2 d = Direction(a);
                Vector3 p = new Vector3(d.x * 0.23f * outline, 0, d.y * 0.117f * outline + d.x * 0.036f);
                wet.Add(p * 0.89f + Vector3.up * 0.0025f);
                wet.Add(p * 0.97f + Vector3.up * 0.0016f);
                wet.Add(p);
                int inner = 1 + i * 3;
                int next = 1 + ((i + 1) % count) * 3;
                wet.Triangle(0, next, inner);
                wet.Quad(inner, next, next + 1, inner + 1);
                wet.Quad(inner + 1, next + 1, next + 2, inner + 2);
            }
            var liquid = new Material(coffee) { name = "Fresh coffee dielectric" };
            liquid.SetColor("_BaseColor", new Color(0.24f, 0.105f, 0.045f));
            liquid.SetFloat("_Metallic", 0f);
            liquid.SetFloat("_Smoothness", 0.92f);
            DetailMesh(root, "Coffee spill - continuous meniscus", new Vector3(7.20f, 0.024f, 12.45f),
                wet.Build("Wet coffee meniscus"), liquid, false);

            var paper = DetailMaterial("A4Paper");
            var ink = new Material(paper) { name = "Muted charcoal print" };
            ink.SetColor("_BaseColor", new Color(0.25f, 0.29f, 0.29f));
            var ring = new Material(paper) { name = "Dried coffee stain" };
            ring.SetColor("_BaseColor", new Color(0.52f, 0.32f, 0.18f));
            for (int i = 0; i < 4; i++)
            {
                var sheet = RequireDetailObject("CrumpledA4_" + i).transform;
                sheet.Find("Fold").gameObject.SetActive(false);
                var graphic = new GameObject(DetailRootName + "_Attached").transform;
                graphic.SetParent(sheet, false);
                BuildSheetPrint(graphic, ink, ring, i);
            }
        }

        private static void BuildSheetPrint(Transform parent, Material ink, Material coffee, int variant)
        {
            var print = new DetailSurface();
            const float y = 0.00135f;
            void Stroke(Vector2 a, Vector2 b, float width)
            {
                Vector2 d = Vector2.Perpendicular((b - a).normalized) * (width * 0.5f);
                Vector3 V(Vector2 p) => new Vector3(p.x, y, p.y);
                print.Face(V(a + d), V(b + d), V(b - d), V(a - d));
            }

            Stroke(new Vector2(-0.078f, 0.116f), new Vector2(0.033f, 0.116f), 0.004f);
            for (int row = 0; row < 8; row++)
            {
                float z = 0.097f - 0.011f * row;
                float x = -0.078f;
                for (int word = 0; word < 6 - row % 3; word++)
                {
                    float length = 0.012f + ((variant * 5 + row * 3 + word * 2) % 7) * 0.0018f;
                    Stroke(new Vector2(x, z), new Vector2(x + length, z), 0.0017f);
                    x += length + 0.005f;
                }
            }
            Stroke(new Vector2(-0.076f, -0.106f), new Vector2(0.067f, -0.106f), 0.0015f);
            Stroke(new Vector2(-0.076f, -0.106f), new Vector2(-0.076f, -0.014f), 0.0015f);
            for (int bar = 0; bar < 6; bar++)
            {
                float x = -0.062f + bar * 0.021f;
                float h = 0.025f + (bar * 7 + variant * 3) % 11 * 0.005f;
                Stroke(new Vector2(x, -0.105f), new Vector2(x, -0.105f + h), 0.009f);
            }
            DetailMesh(parent, "Report print and chart", Vector3.zero, print.Build("Report ink"), ink, false);

            var stain = new DetailSurface();
            Vector2 center = new Vector2(0.039f, variant % 2 == 0 ? 0.005f : -0.052f);
            const int arcSteps = 44;
            for (int i = 0; i <= arcSteps; i++)
            {
                float a = (0.32f + i * 0.125f) + variant;
                Vector2 d = Direction(a);
                float r = 0.033f + 0.001f * Mathf.Sin(5f * a + variant);
                float width = 0.0014f + 0.0014f * Mathf.Sin(a * 2f) * Mathf.Sin(a * 2f);
                Vector2 outer = center + d * r;
                Vector2 inner = center + d * (r - width);
                stain.Add(new Vector3(outer.x, y + 0.00015f, outer.y));
                stain.Add(new Vector3(inner.x, y + 0.00015f, inner.y));
                if (i > 0) stain.Quad(2 * i - 2, 2 * i - 1, 2 * i + 1, 2 * i);
            }
            DetailMesh(parent, "Broken coffee cup ring", Vector3.zero, stain.Build("Coffee ring"), coffee, false);
        }

        private static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private static GameObject RequireDetailObject(string name) =>
            GameObject.Find(name) ?? throw new InvalidOperationException("Missing Floor 2 detail object: " + name);

        private static Material DetailMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{PbrMatDir}/PBR_{name}.mat") ??
            throw new InvalidOperationException("Missing Floor 2 detail material: " + name);

        private static void DetailBox(Transform parent, string name, Vector3 position, Vector3 scale, Material mat) =>
            DetailPrimitive(parent, name, position, scale, mat, PrimitiveType.Cube);

        private static void DetailCylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material mat) =>
            DetailPrimitive(parent, name, position, scale, mat, PrimitiveType.Cylinder);

        private static void DetailPrimitive(Transform parent, string name, Vector3 position, Vector3 scale, Material mat, PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.receiveGI = ReceiveGI.LightProbes;
        }

        private static GameObject DetailMesh(Transform parent, string name, Vector3 position, Mesh mesh, Material material, bool shadow = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private sealed class DetailSurface
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public void Add(Vector3 position) => Vertices.Add(position);

            public void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = Vertices.Count;
                Add(a);
                Add(b);
                Add(c);
                Add(d);
                Quad(start, start + 1, start + 2, start + 3);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.SetUVs(0, Vertices.ConvertAll(p => new Vector2(p.x, p.z)));
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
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
                // Dedicated full-runner UV maps retain the central wear path without tiling it across the floor.
                runnerMat.SetColor("_BaseColor", Color.white);
                runnerMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PbrTexDir + "/CorridorRunner_Color.png"));
                runnerMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PbrTexDir + "/CorridorRunner_Normal.png"));
                runnerMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PbrTexDir + "/CorridorRunner_MetallicSmoothness.png"));
                runnerMat.SetTexture("_OcclusionMap", null);
                runnerMat.SetTextureScale("_BaseMap", Vector2.one);
                runnerMat.SetTextureScale("_BumpMap", Vector2.one);
                runnerMat.SetTextureScale("_MetallicGlossMap", Vector2.one);
                runnerMat.SetFloat("_BumpScale", 0.55f);
                runnerMat.SetFloat("_Smoothness", 1f);
                runnerMat.EnableKeyword("_NORMALMAP");
                runnerMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                runnerMat.DisableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(runnerMat);
            }

            var metalMat = DetailMaterial("BrushedMetal");
            var brassMat = DetailMaterial("SatinBrass");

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

        private static void UpgradeCorridorArchitecturalGlazing()
        {
            Directory.CreateDirectory(PbrTexDir);
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // 1. Brushed-Anthracite Architectural Aluminum Frame Material (replaces flat pitch-black boxes)
            string anthracitePath = PbrMatDir + "/PBR_ArchAnthraciteFrame.mat";
            var anthraciteMat = AssetDatabase.LoadAssetAtPath<Material>(anthracitePath);
            if (anthraciteMat == null)
            {
                anthraciteMat = new Material(litShader);
                AssetDatabase.CreateAsset(anthraciteMat, anthracitePath);
            }
            anthraciteMat.SetColor("_BaseColor", new Color(0.21f, 0.23f, 0.26f, 1f));
            if (anthraciteMat.HasProperty("_Metallic")) anthraciteMat.SetFloat("_Metallic", 0.78f);
            if (anthraciteMat.HasProperty("_Smoothness")) anthraciteMat.SetFloat("_Smoothness", 0.56f);
            EditorUtility.SetDirty(anthraciteMat);

            // Chamfered satin-nickel / stainless hardware material for pivot hinges & pull handles
            var stainlessMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_StainlessSteel.mat")
                            ?? AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_BrushedMetal.mat");
            var brassMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_SatinBrass.mat") ?? stainlessMat;
            var clearGlassMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_GlassClear.mat");
            if (clearGlassMat != null)
            {
                // Keep tempered architectural glass crisp, lightly tinted, and clearly readable
                clearGlassMat.SetColor("_BaseColor", new Color(0.84f, 0.91f, 0.95f, 0.16f));
                if (clearGlassMat.HasProperty("_Smoothness")) clearGlassMat.SetFloat("_Smoothness", 0.96f);
                if (clearGlassMat.HasProperty("_Metallic")) clearGlassMat.SetFloat("_Metallic", 0.05f);
                clearGlassMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                EditorUtility.SetDirty(clearGlassMat);
            }

            // 2. Generate delicate translucent horizontal etched privacy band texture (NOT a solid white bar!)
            Texture2D etchedTex = GenerateArchitecturalEtchedGlassTexture(PbrTexDir + "/Tex_ArchitecturalEtchedGlassBand.png");
            string frostedPath = PbrMatDir + "/PBR_FrostedGlassBand.mat";
            var frostedMat = AssetDatabase.LoadAssetAtPath<Material>(frostedPath);
            if (frostedMat == null)
            {
                frostedMat = new Material(litShader);
                AssetDatabase.CreateAsset(frostedMat, frostedPath);
            }
            frostedMat.SetFloat("_Surface", 1f);
            frostedMat.SetFloat("_Blend", 0f);
            frostedMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            frostedMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            frostedMat.SetFloat("_ZWrite", 0f);
            frostedMat.SetFloat("_AlphaClip", 0f);
            frostedMat.SetFloat("_Cull", 0f); // Double-sided so etched band reads cleanly from inside rooms too
            frostedMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            frostedMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            frostedMat.SetOverrideTag("RenderType", "Transparent");
            frostedMat.renderQueue = 3000;
            frostedMat.SetTexture("_BaseMap", etchedTex);
            frostedMat.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            frostedMat.SetColor("_BaseColor", new Color(0.93f, 0.96f, 0.99f, 0.92f));
            if (frostedMat.HasProperty("_Metallic")) frostedMat.SetFloat("_Metallic", 0.0f);
            if (frostedMat.HasProperty("_Smoothness")) frostedMat.SetFloat("_Smoothness", 0.72f);
            EditorUtility.SetDirty(frostedMat);

            // 3. Upgrade existing corridor window bay / door portal frame materials from pitch black to brushed anthracite
            int refinedBays = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                string nm = mr.name.ToLowerInvariant();
                string pnm = mr.transform.parent != null ? mr.transform.parent.name.ToLowerInvariant() : "";
                bool isCorridorGlazing = (nm.Contains("f2_window_bay") || nm.Contains("f2_door_portal") ||
                                          pnm.Contains("f2_window_bay") || pnm.Contains("f2_door_portal")) &&
                                         Mathf.Abs(mr.bounds.center.x) > 3.2f && Mathf.Abs(mr.bounds.center.x) < 4.9f &&
                                         mr.bounds.center.z > -10.5f && mr.bounds.center.z < 18.5f;
                if (!isCorridorGlazing) continue;

                var mats = (Material[])mr.sharedMaterials.Clone();
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mnm = m.name.ToLowerInvariant();
                    bool isGlass = mnm.Contains("glass") || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f);
                    if (isGlass) continue;

                    Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor")
                              : (m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : Color.gray);
                    float lum = col.r * 0.299f + col.g * 0.587f + col.b * 0.114f;
                    if (lum < 0.20f)
                    {
                        mats[i] = anthraciteMat;
                        changed = true;
                    }
                }
                if (changed)
                {
                    mr.sharedMaterials = mats;
                    EditorUtility.SetDirty(mr);
                    refinedBays++;
                }
            }

            // 4. Refine existing Frosted_* corridor privacy bands (taller graceful etched louver profile, no shadows)
            int refinedBands = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                if (!mr.name.StartsWith("Frosted_", StringComparison.OrdinalIgnoreCase)) continue;
                mr.sharedMaterial = frostedMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var pos = mr.transform.position;
                pos.y = 1.24f;
                mr.transform.position = pos;
                var sc = mr.transform.localScale;
                sc.y = 0.58f;
                mr.transform.localScale = sc;
                EditorUtility.SetDirty(mr.transform);
                EditorUtility.SetDirty(mr);
                refinedBands++;
            }

            // 5. Build bespoke 2026 architectural glazing double-profile frames, base plinths, & realistic ajar glass doors
            var existing = GameObject.Find(GlazingRootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var root = new GameObject(GlazingRootName).transform;

            GameObject MakePart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = rot ?? Quaternion.identity;
                go.transform.localScale = scale;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                var r = go.GetComponent<MeshRenderer>();
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = mat == frostedMat || mat == clearGlassMat ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = mat != frostedMat && mat != clearGlassMat;
                return go;
            }

            GameObject MakeCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = rot ?? Quaternion.identity;
                go.transform.localScale = scale;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                var r = go.GetComponent<MeshRenderer>();
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
                return go;
            }

            // Architectural base plinths + chamfered double-profile top/bottom channels along corridor glass spans
            var glassSpans = new (string id, float x, float side, float zMin, float zMax)[]
            {
                // East corridor glazing (X = +3.96, faces -X into corridor -> side = +1)
                ("E_Meet_S",   3.96f,  1f, -9.85f, -4.28f),
                ("E_Meet_N",   3.96f,  1f, -1.72f,  1.95f),
                ("E_Lounge_S", 3.96f,  1f,  2.15f,  7.72f),
                ("E_Lounge_N", 3.96f,  1f, 10.28f, 17.85f),
                // West corridor glazing (X = -3.96, faces +X into corridor -> side = -1)
                ("W_Arch_S",  -3.96f, -1f, -5.85f, -2.28f),
                ("W_Arch_N",  -3.96f, -1f,  0.28f,  3.95f),
                ("W_Recep_S", -3.96f, -1f,  4.15f,  8.72f),
                ("W_Recep_N", -3.96f, -1f, 11.28f, 17.85f),
            };

            foreach (var sp in glassSpans)
            {
                float len = sp.zMax - sp.zMin;
                float cz = (sp.zMin + sp.zMax) * 0.5f;
                float inward = -sp.side; // toward corridor centerline

                // Stepped architectural base plinth shoe (bottom channel + subtle recessed brass shadow bead)
                MakePart(root, $"Plinth_Base_{sp.id}", new Vector3(sp.x, 0.055f, cz), new Vector3(0.115f, 0.11f, len), anthraciteMat);
                MakePart(root, $"Plinth_Step_{sp.id}", new Vector3(sp.x + inward * 0.048f, 0.122f, cz), new Vector3(0.032f, 0.026f, len), anthraciteMat);
                MakePart(root, $"Plinth_Reveal_{sp.id}", new Vector3(sp.x + inward * 0.058f, 0.106f, cz), new Vector3(0.012f, 0.012f, len), brassMat);

                // Slim double-profile architectural head channel at ceiling line
                MakePart(root, $"Head_Outer_{sp.id}", new Vector3(sp.x, 4.30f, cz), new Vector3(0.11f, 0.09f, len), anthraciteMat);
                MakePart(root, $"Head_Inner_{sp.id}", new Vector3(sp.x + inward * 0.052f, 4.245f, cz), new Vector3(0.028f, 0.026f, len), anthraciteMat);

                // Slim intermediate horizontal transom reveal bar at door-head height (Y = 2.66m) for cohesive 2026 glazing rhythm
                MakePart(root, $"Transom_Main_{sp.id}", new Vector3(sp.x, 2.66f, cz), new Vector3(0.075f, 0.042f, len), anthraciteMat);
                MakePart(root, $"Transom_Bead_{sp.id}", new Vector3(sp.x + inward * 0.038f, 2.66f, cz), new Vector3(0.016f, 0.020f, len), stainlessMat);

                // Double-profile chamfered vertical mullion beads at architectural ~2.4m rhythm
                int divisions = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
                for (int d = 0; d <= divisions; d++)
                {
                    float mz = Mathf.Lerp(sp.zMin + 0.06f, sp.zMax - 0.06f, d / (float)divisions);
                    MakePart(root, $"Mullion_Core_{sp.id}_{d}", new Vector3(sp.x, 2.20f, mz), new Vector3(0.072f, 4.22f, 0.046f), anthraciteMat);
                    MakePart(root, $"Mullion_CapA_{sp.id}_{d}", new Vector3(sp.x + inward * 0.040f, 2.20f, mz - 0.014f), new Vector3(0.018f, 4.20f, 0.014f), anthraciteMat);
                    MakePart(root, $"Mullion_CapB_{sp.id}_{d}", new Vector3(sp.x + inward * 0.040f, 2.20f, mz + 0.014f), new Vector3(0.018f, 4.20f, 0.014f), anthraciteMat);
                    MakePart(root, $"Mullion_Trim_{sp.id}_{d}", new Vector3(sp.x + inward * 0.046f, 2.20f, mz), new Vector3(0.008f, 4.18f, 0.007f), stainlessMat);
                }
            }

            // Realistic ajar double-leaf frameless glass doors in all 4 glass corridor doorways
            var doorways = new (string name, float x, float zCenter, float roomDirX, float leafAngleS, float leafAngleN)[]
            {
                ("Door_Archive",   -4.00f, -1.0f, -1f, 52f, 38f), // АРХИВ КАНДИДАТОВ (opens into -X room)
                ("Door_Meeting",    4.00f, -3.0f,  1f, 48f, 36f), // ПЕРЕГОВОРНАЯ «ПРОД» (opens into +X room)
                ("Door_Reception", -4.00f, 10.0f, -1f, 56f, 44f), // РЕСЕПШЕН / HR-ИНТЕЙК
                ("Door_Lounge",     4.00f,  9.0f,  1f, 54f, 42f), // ЛАУНЖ И КУХНЯ
            };

            const float doorHalfSpan = 1.18f; // 2.36m clear opening -> two 1.06m ajar glass leaves leave ~1.9m walkable gap
            const float leafWidth = 1.04f;
            const float leafHeight = 2.58f;

            foreach (var dw in doorways)
            {
                var dRoot = new GameObject(dw.name).transform;
                dRoot.SetParent(root, false);
                dRoot.position = new Vector3(dw.x, 0f, dw.zCenter);

                // Chamfered brushed-anthracite portal jambs & transom head bar
                MakePart(dRoot, "Jamb_S", new Vector3(0f, 1.33f, -doorHalfSpan), new Vector3(0.11f, 2.66f, 0.065f), anthraciteMat);
                MakePart(dRoot, "Jamb_N", new Vector3(0f, 1.33f,  doorHalfSpan), new Vector3(0.11f, 2.66f, 0.065f), anthraciteMat);
                MakePart(dRoot, "Header_Transom", new Vector3(0f, 2.66f, 0f), new Vector3(0.115f, 0.07f, doorHalfSpan * 2f + 0.08f), anthraciteMat);
                MakePart(dRoot, "Header_Reveal", new Vector3(-dw.roomDirX * 0.055f, 2.625f, 0f), new Vector3(0.014f, 0.014f, doorHalfSpan * 2f), brassMat);

                // Transom glass pane above the doorway (Y = 2.70..4.25)
                if (clearGlassMat != null)
                {
                    MakePart(dRoot, "Transom_Glass", new Vector3(0f, 3.47f, 0f), new Vector3(0.016f, 1.52f, doorHalfSpan * 2f - 0.06f), clearGlassMat);
                }

                // South leaf (hinged at -doorHalfSpan, swings into roomDirX) and North leaf (hinged at +doorHalfSpan)
                for (int sideIdx = 0; sideIdx < 2; sideIdx++)
                {
                    bool isSouth = sideIdx == 0;
                    float hingeZ = isSouth ? -(doorHalfSpan - 0.05f) : (doorHalfSpan - 0.05f);
                    float zSign = isSouth ? 1f : -1f; // direction from hinge toward doorway center
                    float openDeg = isSouth ? dw.leafAngleS : dw.leafAngleN;

                    // Compute yaw so the leaf swings smoothly INTO the room (roomDirX)
                    // Local +Z of pivot points toward center when zSign=+1; rotating around Y by +theta moves +Z toward +X.
                    float yaw = dw.roomDirX * zSign * openDeg;

                    var pivot = new GameObject(isSouth ? "GlassLeafPivot_S" : "GlassLeafPivot_N").transform;
                    pivot.SetParent(dRoot, false);
                    pivot.localPosition = new Vector3(0f, 0f, hingeZ);
                    pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);

                    float midZ = zSign * (leafWidth * 0.5f);
                    float handleZ = zSign * (leafWidth - 0.14f);

                    // Tempered frameless glass door leaf (zero collider so player walks through freely!)
                    MakePart(pivot, "GlassPane", new Vector3(0f, leafHeight * 0.5f + 0.02f, midZ),
                        new Vector3(0.016f, leafHeight, leafWidth), clearGlassMat);

                    // Subtle matching etched privacy band across the glass door leaf
                    MakePart(pivot, "GlassDoor_EtchedBand", new Vector3(0f, 1.24f, midZ),
                        new Vector3(0.020f, 0.54f, leafWidth - 0.04f), frostedMat);

                    // Slim brushed-anthracite vertical edge profile on hinge & latch stiles
                    MakePart(pivot, "EdgeStile_Hinge", new Vector3(0f, leafHeight * 0.5f + 0.02f, zSign * 0.014f),
                        new Vector3(0.028f, leafHeight, 0.028f), anthraciteMat);
                    MakePart(pivot, "EdgeStile_Latch", new Vector3(0f, leafHeight * 0.5f + 0.02f, zSign * (leafWidth - 0.012f)),
                        new Vector3(0.024f, leafHeight, 0.022f), anthraciteMat);

                    // Top & bottom brushed-stainless architectural pivot patch hinges
                    MakePart(pivot, "PivotHinge_Bottom", new Vector3(0f, 0.055f, zSign * 0.085f),
                        new Vector3(0.044f, 0.085f, 0.16f), stainlessMat);
                    MakePart(pivot, "PivotHinge_Top", new Vector3(0f, leafHeight - 0.025f, zSign * 0.085f),
                        new Vector3(0.044f, 0.085f, 0.16f), stainlessMat);

                    // Vertical cylindrical satin-brass architectural ladder pull handles on BOTH faces of the glass
                    foreach (float face in new[] { -1f, 1f })
                    {
                        float hx = face * 0.052f;
                        MakeCylinder(pivot, face < 0 ? "PullHandle_Bar_A" : "PullHandle_Bar_B",
                            new Vector3(hx, 1.18f, handleZ), new Vector3(0.024f, 0.44f, 0.024f), brassMat);
                        // Top & bottom horizontal standoffs connecting handle bar to glass
                        MakeCylinder(pivot, face < 0 ? "PullHandle_MountTop_A" : "PullHandle_MountTop_B",
                            new Vector3(face * 0.028f, 1.48f, handleZ), new Vector3(0.018f, 0.028f, 0.018f), stainlessMat,
                            Quaternion.Euler(0f, 0f, 90f));
                        MakeCylinder(pivot, face < 0 ? "PullHandle_MountBot_A" : "PullHandle_MountBot_B",
                            new Vector3(face * 0.028f, 0.88f, handleZ), new Vector3(0.018f, 0.028f, 0.018f), stainlessMat,
                            Quaternion.Euler(0f, 0f, 90f));
                    }
                }
            }

            Debug.Log($"[Floor2Stanley] Corridor architectural glazing upgraded: {refinedBays} bay frames refined to brushed anthracite, {refinedBands} etched privacy bands upgraded, 4 doorways outfitted with ajar double-leaf glass doors & brass pull handles.");
        }

        private static void UpgradeRestroomMarbleAndFixtures()
        {
            Directory.CreateDirectory(PbrTexDir);
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // 1. Generate clean 2026 large-format light travertine/marble architectural porcelain textures
            GenerateLargeFormatMarblePorcelainTextures(
                PbrTexDir + "/Tex_WC_TravertineMarble_Albedo.png",
                PbrTexDir + "/Tex_WC_TravertineMarble_Normal.png",
                out Texture2D marbleAlbedo,
                out Texture2D marbleNormal);

            // Floor large-format porcelain material (updates PBR_CeramicTileWhite.mat)
            string floorMarblePath = PbrMatDir + "/PBR_CeramicTileWhite.mat";
            var floorMarbleMat = AssetDatabase.LoadAssetAtPath<Material>(floorMarblePath);
            if (floorMarbleMat == null)
            {
                floorMarbleMat = new Material(litShader);
                AssetDatabase.CreateAsset(floorMarbleMat, floorMarblePath);
            }
            floorMarbleMat.SetTexture("_BaseMap", marbleAlbedo);
            floorMarbleMat.SetTexture("_BumpMap", marbleNormal);
            floorMarbleMat.EnableKeyword("_NORMALMAP");
            floorMarbleMat.SetColor("_BaseColor", new Color(0.94f, 0.93f, 0.91f, 1f));
            floorMarbleMat.SetTextureScale("_BaseMap", new Vector2(3.2f, 3.2f));
            floorMarbleMat.SetTextureScale("_BumpMap", new Vector2(3.2f, 3.2f));
            if (floorMarbleMat.HasProperty("_BumpScale")) floorMarbleMat.SetFloat("_BumpScale", 0.34f);
            if (floorMarbleMat.HasProperty("_Metallic")) floorMarbleMat.SetFloat("_Metallic", 0.0f);
            if (floorMarbleMat.HasProperty("_Smoothness")) floorMarbleMat.SetFloat("_Smoothness", 0.58f);
            EditorUtility.SetDirty(floorMarbleMat);

            // Dedicated wall large-format porcelain material (sleek horizontal architectural slab aspect)
            string wallMarblePath = PbrMatDir + "/PBR_WC_WallMarble.mat";
            var wallMarbleMat = AssetDatabase.LoadAssetAtPath<Material>(wallMarblePath);
            if (wallMarbleMat == null)
            {
                wallMarbleMat = new Material(floorMarbleMat);
                AssetDatabase.CreateAsset(wallMarbleMat, wallMarblePath);
            }
            else
            {
                wallMarbleMat.CopyPropertiesFromMaterial(floorMarbleMat);
            }
            wallMarbleMat.SetColor("_BaseColor", new Color(0.97f, 0.96f, 0.94f, 1f));
            wallMarbleMat.SetTextureScale("_BaseMap", new Vector2(3.0f, 1.6f));
            wallMarbleMat.SetTextureScale("_BumpMap", new Vector2(3.0f, 1.6f));
            if (wallMarbleMat.HasProperty("_Smoothness")) wallMarbleMat.SetFloat("_Smoothness", 0.62f);
            EditorUtility.SetDirty(wallMarbleMat);

            // Build-safe serialized URP/Unlit template material for PlanarMirrorReflection (prevents shader stripping in Win64 builds!)
            string mirrorTemplatePath = PbrMatDir + "/PBR_PlanarMirrorTemplate.mat";
            var mirrorTemplateMat = AssetDatabase.LoadAssetAtPath<Material>(mirrorTemplatePath);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? litShader;
            if (mirrorTemplateMat == null)
            {
                mirrorTemplateMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(mirrorTemplateMat, mirrorTemplatePath);
            }
            else if (unlitShader != null && mirrorTemplateMat.shader != unlitShader)
            {
                mirrorTemplateMat.shader = unlitShader;
            }
            if (mirrorTemplateMat.HasProperty("_BaseColor")) mirrorTemplateMat.SetColor("_BaseColor", new Color(0.94f, 0.96f, 0.98f, 1f));
            EditorUtility.SetDirty(mirrorTemplateMat);

            // Clean architectural matte-white ceiling plaster for restroom soffit
            string wcCeilingPath = PbrMatDir + "/PBR_WC_CeilingPlaster.mat";
            var wcCeilingMat = AssetDatabase.LoadAssetAtPath<Material>(wcCeilingPath);
            if (wcCeilingMat == null)
            {
                wcCeilingMat = new Material(litShader);
                AssetDatabase.CreateAsset(wcCeilingMat, wcCeilingPath);
            }
            wcCeilingMat.SetColor("_BaseColor", new Color(0.88f, 0.89f, 0.90f, 1f));
            if (wcCeilingMat.HasProperty("_Metallic")) wcCeilingMat.SetFloat("_Metallic", 0.0f);
            if (wcCeilingMat.HasProperty("_Smoothness")) wcCeilingMat.SetFloat("_Smoothness", 0.14f);
            EditorUtility.SetDirty(wcCeilingMat);

            // Crisp 4000K recessed ceiling downlight emissive material (BakedEmissive)
            string downlightMatPath = PbrMatDir + "/PBR_WC_Downlight4000K.mat";
            var downlightMat = AssetDatabase.LoadAssetAtPath<Material>(downlightMatPath);
            if (downlightMat == null)
            {
                downlightMat = new Material(litShader);
                AssetDatabase.CreateAsset(downlightMat, downlightMatPath);
            }
            downlightMat.SetColor("_BaseColor", new Color(0.98f, 0.99f, 1.0f, 1f));
            downlightMat.EnableKeyword("_EMISSION");
            downlightMat.SetColor("_EmissionColor", new Color(0.96f, 0.98f, 1.0f) * 3.0f);
            downlightMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(downlightMat);

            // Subtle clear-blue toilet bowl water material
            string waterMatPath = PbrMatDir + "/PBR_ToiletWater.mat";
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(waterMatPath);
            if (waterMat == null)
            {
                waterMat = new Material(litShader);
                AssetDatabase.CreateAsset(waterMat, waterMatPath);
            }
            waterMat.SetFloat("_Surface", 1f);
            waterMat.SetFloat("_Blend", 0f);
            waterMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            waterMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            waterMat.SetFloat("_ZWrite", 0f);
            waterMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            waterMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            waterMat.SetOverrideTag("RenderType", "Transparent");
            waterMat.renderQueue = 3000;
            waterMat.SetColor("_BaseColor", new Color(0.58f, 0.84f, 0.96f, 0.72f));
            if (waterMat.HasProperty("_Smoothness")) waterMat.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(waterMat);

            // 3. Build clean architectural white restroom ceiling slab + 6 recessed 4000K LED downlight fixtures
            var existingFixtures = GameObject.Find(WcFixturesRootName);
            if (existingFixtures != null) UnityEngine.Object.DestroyImmediate(existingFixtures);
            var fixRoot = new GameObject(WcFixturesRootName).transform;
            var stainlessMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_StainlessSteel.mat")
                            ?? AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_BrushedMetal.mat");

            // Smooth matte-white restroom ceiling soffit (X in [-12, -4], Z in [-14, -6], Y = 4.35)
            var soffit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soffit.name = "WC_ArchitecturalCeiling";
            soffit.transform.SetParent(fixRoot, false);
            soffit.transform.position = new Vector3(-8.0f, 4.35f, -10.0f);
            soffit.transform.localScale = new Vector3(7.96f, 0.04f, 7.96f);
            UnityEngine.Object.DestroyImmediate(soffit.GetComponent<Collider>());
            var soffitMr = soffit.GetComponent<MeshRenderer>();
            soffitMr.sharedMaterial = wcCeilingMat;
            soffitMr.shadowCastingMode = ShadowCastingMode.Off;

            // 6 recessed 4000K LED architectural downlight discs in 2x3 grid covering all corners & vanity
            float[] dlXs = { -10.45f, -8.20f, -5.95f };
            float[] dlZs = { -7.35f, -11.45f };
            foreach (float dx in dlXs)
            {
                foreach (float dz in dlZs)
                {
                    var bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bezel.name = $"WC_DownlightBezel_{dx:F1}_{dz:F1}";
                    bezel.transform.SetParent(fixRoot, false);
                    bezel.transform.position = new Vector3(dx, 4.325f, dz);
                    bezel.transform.localScale = new Vector3(0.32f, 0.012f, 0.32f);
                    UnityEngine.Object.DestroyImmediate(bezel.GetComponent<Collider>());
                    var bmr = bezel.GetComponent<MeshRenderer>();
                    if (stainlessMat != null) bmr.sharedMaterial = stainlessMat;
                    bmr.shadowCastingMode = ShadowCastingMode.Off;

                    var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    disc.name = $"WC_DownlightGlow_{dx:F1}_{dz:F1}";
                    disc.transform.SetParent(fixRoot, false);
                    disc.transform.position = new Vector3(dx, 4.316f, dz);
                    disc.transform.localScale = new Vector3(0.26f, 0.008f, 0.26f);
                    UnityEngine.Object.DestroyImmediate(disc.GetComponent<Collider>());
                    var dmr = disc.GetComponent<MeshRenderer>();
                    dmr.sharedMaterial = downlightMat;
                    dmr.shadowCastingMode = ShadowCastingMode.Off;
                    dmr.receiveShadows = false;
                }
            }

            ApplyRestroomAndSkirting();
        }

        private static void ApplyRestroomAndSkirting()
        {
            ClearPitchArenaRestroomIntrusions();
            var zone = RequireDetailObject("Zone_02_RestroomWC").transform;
            var baffleTrim = zone.Find("WC_PrivacyBaffleTrim");
            if (baffleTrim != null) UnityEngine.Object.DestroyImmediate(baffleTrim.gameObject);
            ApplyVanityFinishes(zone);
            RebuildRestroomStalls(zone);
            Floor2ArchitecturalLevelOverhaul.ApplyCorridorSkirting(
                RequireDetailObject("Zone_00_CentralSpine").transform, DetailMaterial("BrushedMetal"), DetailMaterial("SatinBrass"));
        }

        private static void ClearPitchArenaRestroomIntrusions()
        {
            var wcBounds = new Bounds(new Vector3(-8.02f, 2.1f, -10.0f), new Vector3(7.90f, 4.6f, 7.80f));
            var toDestroy = new List<GameObject>();
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || EditorUtility.IsPersistent(t.gameObject) || t.gameObject.scene.name != "Floor2_HR") continue;
                string n = t.name;
                if (n.Contains("PitchGlazingCollision") || n.StartsWith("f2_arena_glass_arc", StringComparison.Ordinal))
                {
                    bool hits = wcBounds.Contains(t.position);
                    if (!hits)
                    {
                        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                            if (r != null && wcBounds.Intersects(r.bounds)) { hits = true; break; }
                        if (!hits)
                        {
                            foreach (var c in t.GetComponentsInChildren<Collider>(true))
                                if (c != null && wcBounds.Intersects(c.bounds)) { hits = true; break; }
                        }
                    }
                    if (hits) toDestroy.Add(t.gameObject);
                }
                else if (n.StartsWith("f2_pitch_bench", StringComparison.Ordinal) && t.position.x < -3.8f && t.position.z > -17.3f)
                {
                    t.position = new Vector3(-4.8f, 0f, -17.50f);
                    EditorUtility.SetDirty(t);
                }
            }
            foreach (var go in toDestroy)
            {
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // Keep scene finishes on the renderers, not in the project-wide kitchen/office palette.
        private static Material LocalFinish(MeshRenderer anchor, Material template, string name)
        {
            var old = anchor.sharedMaterial;
            return old && old.name == name && (!EditorUtility.IsPersistent(old) || AssetDatabase.GetAssetPath(old) == anchor.gameObject.scene.path)
                ? old : new Material(template) { name = name };
        }

        private static MeshRenderer VanityPart(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale)
        {
            var part = parent.Find(name);
            if (!part)
            {
                part = GameObject.CreatePrimitive(shape).transform;
                part.name = name;
                part.SetParent(parent, false);
                UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            }
            part.localPosition = position;
            part.localScale = scale;
            return part.GetComponent<MeshRenderer>();
        }

        internal static void ApplyVanityFinishes(Transform zone)
        {
            var wall = RequireStallPart(zone, "WC_WallNorth");
            ApplyPorcelainFinishes(zone, wall);
            var counter = RequireStallPart(zone, "WC_VanityCounter");
            float deckY = counter.localPosition.y + counter.localScale.y * 0.5f;
            float wallFace = wall.localPosition.z - wall.localScale.z * 0.5f;
            var brushed = DetailMaterial("BrushedMetal");
            var steel = DetailMaterial("StainlessSteel");
            var dark = DetailMaterial("ArchAnthraciteFrame");
            var led = DetailMaterial("WarmMirrorHalo");
            var template = DetailMaterial("PlanarMirrorTemplate");
            var backing = DetailMaterial("RestroomMirror");
            Material chrome = null, diffuser = null, spill = null;
            Mesh bend = null;

            const string glassPrefix = "WC_MirrorGlass_";
            int fixtureCount = zone.childCount;
            for (int i = 0; i < fixtureCount; i++)
            {
                var glass = zone.GetChild(i);
                if (!glass.name.StartsWith(glassPrefix, StringComparison.Ordinal)) continue;
                // Older saves used decimal commas. Match the original sibling suffix verbatim.
                string suffix = glass.name.Substring(glassPrefix.Length);
                var frame = RequireStallPart(zone, "WC_MirrorFrame_" + suffix);
                var halo = RequireStallPart(zone, "WC_MirrorHalo_" + suffix);
                var stem = RequireStallPart(zone, "WC_FaucetStem_" + suffix);
                var spout = RequireStallPart(zone, "WC_FaucetSpout_" + suffix);
                var soap = RequireStallPart(zone, "WC_Soap_" + suffix);
                string stationName = "WC_VanityFinish_" + suffix;
                var station = zone.Find(stationName);
                if (!station)
                {
                    station = new GameObject(stationName).transform;
                    station.SetParent(zone, false);
                }
                station.localPosition = new Vector3(stem.localPosition.x, deckY, stem.localPosition.z);

                if (!chrome)
                {
                    chrome = LocalFinish(stem.GetComponent<MeshRenderer>(), brushed, "Vanity brushed chrome");
                    chrome.SetColor("_BaseColor", new Color(0.82f, 0.85f, 0.87f));
                    chrome.SetFloat("_Metallic", 0.92f);
                    chrome.SetFloat("_Smoothness", 0.73f);
                    chrome.SetFloat("_BumpScale", 0.13f);
                    chrome.SetTextureScale("_BaseMap", new Vector2(1f, 2f));
                }
                if (!bend)
                {
                    bend = spout.GetComponent<MeshFilter>().sharedMesh;
                    if (!bend || bend.name != "Vanity swan neck") bend = FaucetBend();
                }
                FitVanityHardware(station, stem, spout, soap, bend, chrome, steel, dark);

                var haloSurface = halo.GetComponent<MeshRenderer>();
                if (!diffuser)
                {
                    diffuser = LocalFinish(haloSurface, led, "Vanity opal light guide");
                    diffuser.EnableKeyword("_EMISSION");
                    diffuser.SetColor("_EmissionColor", new Color(1.7f, 1.10f, 0.64f));
                    diffuser.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                }
                haloSurface.sharedMaterial = diffuser;
                haloSurface.shadowCastingMode = ShadowCastingMode.Off;
                haloSurface.receiveShadows = false;
                var center = frame.localPosition;
                var size = frame.localScale;
                halo.localPosition = new Vector3(center.x, center.y, wallFace - 0.015f);
                halo.localScale = new Vector3(size.x + 0.016f, size.y + 0.016f, 0.014f);
                frame.GetComponent<MeshRenderer>().sharedMaterial = chrome;

                // The wash lies on the stone, behind the thin opal return. No additional light or bake.
                var wash = VanityPart(station, "Mirror wall wash", PrimitiveType.Quad,
                    new Vector3(center.x, center.y, wallFace - 0.003f) - station.localPosition,
                    new Vector3(size.x + 0.30f, size.y + 0.30f, 1f));
                if (!spill) spill = MirrorWallWash(wash, template, size);
                wash.sharedMaterial = spill;
                wash.shadowCastingMode = ShadowCastingMode.Off;
                wash.receiveShadows = false;
                FitPlanarGlass(glass, frame, template, backing);
            }
        }

        private static void FitVanityHardware(Transform station, Transform stem, Transform spout, Transform soap,
            Mesh bend, Material chrome, Material steel, Material dark)
        {
            Vector3 deck = station.localPosition;
            stem.localPosition = deck + Vector3.up * 0.09f;
            stem.localScale = new Vector3(0.036f, 0.09f, 0.036f);
            stem.GetComponent<MeshRenderer>().sharedMaterial = chrome;
            spout.localPosition = deck + Vector3.up * 0.18f;
            spout.localScale = Vector3.one;
            spout.GetComponent<MeshFilter>().sharedMesh = bend;
            spout.GetComponent<MeshRenderer>().sharedMaterial = chrome;
            void Cylinder(string name, Vector3 at, float diameter, float height, Material mat) =>
                VanityPart(station, name, PrimitiveType.Cylinder, at, new Vector3(diameter, height * 0.5f, diameter)).sharedMaterial = mat;
            Cylinder("Deck flange", Vector3.up * 0.005f, 0.064f, 0.010f, steel);
            Cylinder("Aerator collar", new Vector3(0f, 0.17f, -2f * FaucetRadius), 0.038f, 0.020f, steel);
            Cylinder("Aerator insert", new Vector3(0f, 0.160f, -2f * FaucetRadius), 0.029f, 0.002f, dark);
            var lever = VanityPart(station, "Mixer paddle", PrimitiveType.Cube, new Vector3(0.037f, 0.086f, 0),
                new Vector3(0.070f, 0.012f, 0.024f));
            lever.transform.localRotation = Quaternion.Euler(0, 0, 18f);
            lever.sharedMaterial = steel;

            // Reuse the original deck-mounted reservoir. The pump head has a working stroke gap.
            Vector3 bottle = soap.localPosition - deck;
            bottle.y = 0f;
            soap.localPosition = deck + bottle + Vector3.up * 0.073f;
            soap.localScale = new Vector3(0.070f, 0.073f, 0.070f);
            soap.GetComponent<MeshRenderer>().sharedMaterial = chrome;
            Cylinder("Pump collar", bottle + Vector3.up * 0.151f, 0.045f, 0.012f, steel);
            Cylinder("Pump piston", bottle + Vector3.up * 0.171f, 0.016f, 0.032f, chrome);
            VanityPart(station, "Soap pump head", PrimitiveType.Cube, bottle + new Vector3(0, 0.190f, -0.035f),
                new Vector3(0.031f, 0.014f, 0.100f)).sharedMaterial = chrome;
            Cylinder("Soap outlet", bottle + new Vector3(0, 0.180f, -0.076f), 0.014f, 0.012f, steel);
        }

        private const float FaucetRadius = 0.108f;

        private static Mesh FaucetBend()
        {
            const int rings = 20, sides = 16, stride = sides + 1;
            var vertices = new Vector3[(rings + 1) * stride];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var indices = new int[rings * sides * 6];
            int t = 0;
            for (int r = 0; r <= rings; r++)
            {
                float a = Mathf.PI * r / rings;
                var radial = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                Vector3 center = FaucetRadius * (radial - Vector3.forward);
                for (int s = 0; s <= sides; s++)
                {
                    float phi = 2f * Mathf.PI * s / sides;
                    int v = r * stride + s;
                    normals[v] = Vector3.right * Mathf.Cos(phi) + radial * Mathf.Sin(phi);
                    vertices[v] = center + normals[v] * 0.018f;
                    uv[v] = new Vector2((float)s / sides, (float)r / rings);
                    if (r == rings || s == sides) continue;
                    indices[t++] = v; indices[t++] = v + stride; indices[t++] = v + 1;
                    indices[t++] = v + 1; indices[t++] = v + stride; indices[t++] = v + stride + 1;
                }
            }
            var mesh = new Mesh { name = "Vanity swan neck", vertices = vertices, normals = normals, uv = uv, triangles = indices };
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Material MirrorWallWash(MeshRenderer anchor, Material unlit, Vector3 frameSize)
        {
            var mat = LocalFinish(anchor, unlit, "Vanity warm wall spill");
            if (!mat.GetTexture("_BaseMap"))
            {
                // Distance in metres from the frame, including the corner arc. Fade to zero before
                // the quad ends; additive blending keeps the stone veins and joints visible.
                const int width = 96, height = 112;
                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / width - 0.5f) * (frameSize.x + 0.30f) - frameSize.x * 0.5f;
                    float dy = Mathf.Abs((y + 0.5f) / height - 0.5f) * (frameSize.y + 0.30f) - frameSize.y * 0.5f;
                    float distance = new Vector2(Mathf.Max(0, dx), Mathf.Max(0, dy)).magnitude;
                    float fade = Mathf.Clamp01(1f - distance / 0.145f);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(255f * fade * fade));
                }
                var mask = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "Vanity spill falloff", wrapMode = TextureWrapMode.Clamp };
                mask.SetPixels32(pixels);
                mask.Apply();
                mat.SetTexture("_BaseMap", mask);
            }
            mat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.51f, 0.42f));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        private static void FitPlanarGlass(Transform glass, Transform frame, Material template, Material backing)
        {
            // Keep the sampled plane within 1 mm of the visible face at grazing angles.
            Vector3 size = glass.localScale;
            glass.localScale = new Vector3(size.x, size.y, 0.002f);
            glass.localPosition = frame.localPosition - Vector3.forward * (frame.localScale.z * 0.5f + 0.003f);
            var renderer = glass.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = backing;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var planar = glass.GetComponent<PlanarMirrorReflection>();
            if (!planar) planar = glass.gameObject.AddComponent<PlanarMirrorReflection>();
            planar.SetTemplateMaterial(template);
            var settings = new SerializedObject(planar);
            settings.FindProperty("clipPlaneOffset").floatValue = 0.003f;
            settings.FindProperty("mirrorTint").colorValue = new Color(0.97f, 0.98f, 0.985f, 1f);
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ApplyPorcelainFinishes(Transform zone, Transform northWall)
        {
            var stone = DetailMaterial("WC_WallMarble");
            var wall = LocalFinish(northWall.GetComponent<MeshRenderer>(), stone, "WC glazed wall slabs");
            var floorRenderer = RequireStallPart(zone, "WC_FloorTile").GetComponent<MeshRenderer>();
            var floor = LocalFinish(floorRenderer, stone, "WC honed floor slabs");
            // Separate dielectric lobes: a narrow highlight on the wall glaze and a broad,
            // low-contrast one on the slip-resistant floor. Never override kitchen tile.
            wall.SetFloat("_Metallic", 0f);
            wall.SetFloat("_Smoothness", 0.70f);
            wall.SetFloat("_BumpScale", 0.22f);
            floor.SetFloat("_Metallic", 0f);
            floor.SetFloat("_Smoothness", 0.42f);
            floor.SetFloat("_BumpScale", 0.34f);
            floor.SetColor("_BaseColor", new Color(0.93f, 0.92f, 0.90f));
            floor.SetTextureScale("_BaseMap", new Vector2(3.2f, 3.2f));
            // URP/Lit samples the mask and normal with the same UVs as the stone.
            var mask = wall.GetTexture("_MetallicGlossMap");
            if (!mask) mask = TileJointMask();
            foreach (var finish in new[] { floor, wall })
            {
                finish.SetTexture("_MetallicGlossMap", mask);
                finish.EnableKeyword("_METALLICSPECGLOSSMAP");
                finish.SetTexture("_OcclusionMap", mask);
                finish.SetFloat("_OcclusionStrength", 0.38f);
                finish.EnableKeyword("_OCCLUSIONMAP");
            }
            floorRenderer.sharedMaterial = floor;
            foreach (string name in new[] { "WC_WallWest", "WC_WallNorth", "WC_WallSouth", "WC_WallEastTile_N", "WC_WallEastTile_S", "WC_PrivacyBaffle" })
                RequireStallPart(zone, name).GetComponent<MeshRenderer>().sharedMaterial = wall;
        }

        private static float GroutCoverage(float edgeDistance)
        {
            // edgeDistance is measured within one slab, not over the entire texture repeat.
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0022f, 0.0068f, edgeDistance));
        }

        private static Texture2D TileJointMask()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) * 2f / size;
                float row = Mathf.Repeat(v, 1f);
                float offset = v >= 1f ? 0.5f : 0f;
                for (int x = 0; x < size; x++)
                {
                    float col = Mathf.Repeat((x + 0.5f) * 2f / size + offset, 1f);
                    float edge = Mathf.Min(Mathf.Min(col, 1f - col), Mathf.Min(row, 1f - row));
                    float grout = GroutCoverage(edge);
                    // Red stays zero (dielectric); green darkens the recess; alpha breaks the glaze.
                    pixels[y * size + x] = new Color32(0, (byte)(255f - 115f * grout), 0, (byte)(255f - 187f * grout));
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "WC staggered grout finish", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        // Both freshly constructed architecture and already-baked scenes use the same local anchors.
        internal static void RebuildRestroomStalls(Transform zone)
        {
            var waterMaterial = DetailMaterial("ToiletWater");
            Floor2ArchitecturalLevelOverhaul.ApplyRestroomStallVisuals(zone);
            for (int s = 0; s < 3; s++)
            {
                Transform bowl = RequireStallPart(zone, $"WC_ToiletBowl_{s}");
                Transform button = RequireStallPart(zone, $"WC_FlushButton_{s}");
                Transform pivot = RequireStallPart(zone, $"WC_StallDoorPivot_{s}");
                Transform door = RequireStallPart(pivot, $"WC_StallDoor_{s}");

                // The sculpted bowl is authored in metres; the old collider used a scaled cylinder.
                var hitBox = bowl.GetComponent<BoxCollider>();
                if (!hitBox) hitBox = bowl.gameObject.AddComponent<BoxCollider>();
                hitBox.center = new Vector3(-0.075f, 0.045f, 0f);
                hitBox.size = new Vector3(0.84f, 0.87f, 0.48f);
                hitBox.isTrigger = false;
                hitBox.enabled = true;

                string waterName = $"WC_ToiletWater_{s}";
                var water = bowl.Find(waterName);
                if (water == null)
                {
                    water = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                    water.name = waterName;
                    water.SetParent(bowl, false);
                    UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
                }
                // Also migrate the old discs on saved bowls, not only newly created discs.
                // The ceramic cuts the waterline into an oval. Its hidden circular edge can rotate
                // through a full flush without exposing a gap or poking outside the bowl wall.
                water.localPosition = new Vector3(0f, -0.092f, 0f);
                water.localRotation = Quaternion.identity;
                water.localScale = new Vector3(0.366f, 0.002f, 0.366f);
                var surface = water.GetComponent<MeshRenderer>();
                surface.sharedMaterial = waterMaterial;
                surface.shadowCastingMode = ShadowCastingMode.Off;
                surface.receiveShadows = false;

                var flush = bowl.GetComponent<Floor2ToiletFlush>();
                if (!flush) flush = bowl.gameObject.AddComponent<Floor2ToiletFlush>();
                flush.ConfigureReferences(button, water);
                EditorUtility.SetDirty(flush);

                var doorCollider = door.GetComponent<BoxCollider>();
                if (!doorCollider) doorCollider = door.gameObject.AddComponent<BoxCollider>();
                doorCollider.enabled = true;
                doorCollider.isTrigger = false;
                var swing = door.GetComponent<Floor2StallDoor>();
                if (!swing) swing = door.gameObject.AddComponent<Floor2StallDoor>();
                swing.Configure(pivot, startOpen: s == 1);
                GameObjectUtility.SetStaticEditorFlags(pivot.gameObject, 0);
                GameObjectUtility.SetStaticEditorFlags(button.gameObject, 0);
                EditorUtility.SetDirty(swing);
            }
            ConfigureStaticGI(zone.GetComponentsInChildren<MeshRenderer>());
        }

        private static Transform RequireStallPart(Transform parent, string name) =>
            parent.Find(name) ?? throw new InvalidOperationException($"Missing {name} under {parent.name}.");

        private static Texture2D GenerateArchitecturalEtchedGlassTexture(string assetPath)
        {
            const int w = 512;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 = bottom, 1 = top
                float distFromCenter = Mathf.Abs(v - 0.5f) * 2f; // 0 at center, 1 at top/bottom edge

                // Soft architectural louver envelope: transparent at top & bottom borders, delicate frosted center
                float alpha = 0f;
                if (distFromCenter < 0.92f)
                {
                    // Base ultra-subtle frosted haze in center band (alpha ~0.08..0.14)
                    float softEnvelope = Mathf.SmoothStep(0.92f, 0.25f, distFromCenter);
                    alpha = 0.08f * softEnvelope;

                    // Delicate horizontal etched architectural pinstripes (18 crisp fine lines graduated from center)
                    float linePhase = Mathf.Sin(v * Mathf.PI * 36f);
                    float lineMask = Mathf.SmoothStep(0.62f, 0.92f, linePhase);
                    float lineWeight = Mathf.SmoothStep(0.92f, 0.12f, distFromCenter);
                    alpha += 0.12f * lineMask * lineWeight;

                    // Two crisp thin architectural border accent hairlines near top and bottom of the band
                    float borderA = Mathf.Exp(-Mathf.Pow((v - 0.12f) / 0.008f, 2f));
                    float borderB = Mathf.Exp(-Mathf.Pow((v - 0.88f) / 0.008f, 2f));
                    alpha += 0.14f * (borderA + borderB);
                }

                // Clamp strictly around subtle translucent ~0.18-0.22 peak (NEVER opaque white!)
                byte aByte = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(alpha, 0.23f) * 255f), 0, 255);
                for (int x = 0; x < w; x++)
                {
                    // Tiny micro-frosted sandblast grain so it feels like real acid-etched glass
                    int hash = ((x * 73856093) ^ (y * 19349663)) & 255;
                    byte grain = (byte)(238 + (hash % 14));
                    pixels[y * w + x] = new Color32(grain, (byte)Mathf.Min(255, grain + 4), (byte)Mathf.Min(255, grain + 8), aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 512;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void GenerateLargeFormatMarblePorcelainTextures(
            string albedoPath, string normalPath, out Texture2D albedoTex, out Texture2D normalTex)
        {
            const int size = 1024;
            var albedo = new Texture2D(size, size, TextureFormat.RGB24, true);
            var normal = new Texture2D(size, size, TextureFormat.RGB24, true);
            var aPix = new Color32[size * size];
            var nPix = new Color32[size * size];
            var heights = new float[size * size];

            // Tileable 2D harmonic noise helper (strictly periodic over [0,1] -> zero seam!)
            float TileNoise(float u, float v, float fx, float fy, float phase)
            {
                return Mathf.Sin((u * fx + v * fy) * Mathf.PI * 2f + phase);
            }

            float FbmPeriodic(float u, float v)
            {
                float n = 0f;
                n += 0.45f * TileNoise(u, v, 1f, 1f, 0.4f);
                n += 0.28f * TileNoise(u, v, 2f, -1f, 1.7f);
                n += 0.18f * TileNoise(u, v, -1f, 3f, 2.9f);
                n += 0.12f * TileNoise(u, v, 3f, 2f, 4.1f);
                n += 0.08f * TileNoise(u, v, 5f, -3f, 0.8f);
                n += 0.05f * TileNoise(u, v, -4f, 6f, 3.3f);
                return n;
            }

            // 2x2 large-format architectural porcelain slabs per 1024px tile (crisp rectified grout!)
            const int slabsX = 2;
            const int slabsY = 2;

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                int slabY = Mathf.FloorToInt(v * slabsY) % slabsY;
                float localV = (v * slabsY) - Mathf.Floor(v * slabsY);
                float distEdgeY = Mathf.Min(localV, 1f - localV);

                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Subtle running-bond offset on alternating rows for realistic architectural stone masonry
                    float uShifted = (u + (slabY == 1 ? 0.25f : 0f)) % 1f;
                    int slabX = Mathf.FloorToInt(uShifted * slabsX) % slabsX;
                    float localU = (uShifted * slabsX) - Mathf.Floor(uShifted * slabsX);
                    float distEdgeX = Mathf.Min(localU, 1f - localU);

                    // Subtle per-slab natural stone tonal variation (very clean, never blotchy)
                    float slabSeed = ((slabX * 3 + slabY * 7) % 5) * 0.0035f;

                    // Domain-warped fine travertine / Calacatta-style veining
                    float warp = FbmPeriodic(u + slabSeed * 12f, v + slabSeed * 8f);
                    float primaryVeinWave = Mathf.Abs(Mathf.Sin((u * 2f + v * 3f + warp * 0.42f) * Mathf.PI));
                    float fineVein = Mathf.Pow(1f - primaryVeinWave, 10f);

                    float secondaryWave = Mathf.Abs(Mathf.Sin((u * 4f - v * 2f + warp * 0.30f + 0.5f) * Mathf.PI));
                    float delicateVein = Mathf.Pow(1f - secondaryWave, 14f) * 0.55f;

                    // Bright, clean modern Class-A warm-white / alabaster marble stone base
                    float softCloud = 0.5f + 0.5f * Mathf.Clamp(warp * 0.60f, -1f, 1f);
                    float baseR = 0.915f + 0.038f * softCloud - slabSeed * 1.2f;
                    float baseG = 0.908f + 0.036f * softCloud - slabSeed * 1.2f;
                    float baseB = 0.892f + 0.032f * softCloud - slabSeed * 1.2f;

                    // Blend refined warm-grey / champagne architectural marble veining (crisp & modern)
                    float veinStrength = Mathf.Clamp01((fineVein * 0.72f + delicateVein * 0.52f) * 0.52f);
                    float r = Mathf.Lerp(baseR, 0.64f, veinStrength);
                    float g = Mathf.Lerp(baseG, 0.63f, veinStrength);
                    float b = Mathf.Lerp(baseB, 0.61f, veinStrength);

                    // Crisp rectified architectural grout joint (clean thin modern porcelain joint)
                    float edgeDist = Mathf.Min(distEdgeX, distEdgeY);
                    float groutMask = GroutCoverage(edgeDist);
                    r = Mathf.Lerp(r, 0.66f, groutMask * 0.92f);
                    g = Mathf.Lerp(g, 0.65f, groutMask * 0.92f);
                    b = Mathf.Lerp(b, 0.63f, groutMask * 0.92f);

                    int idx = y * size + x;
                    aPix[idx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        255);

                    // Height for subtle honed stone normal + crisp micro-chamfered grout joint
                    heights[idx] = 1.0f - groutMask * 0.65f - veinStrength * 0.04f;
                }
            }

            // Compute tangent-space normal map from height field
            const float normalStrength = 2.4f;
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (heights[y * size + xp] - heights[y * size + xm]) * normalStrength;
                    float dy = (heights[yp * size + x] - heights[ym * size + x]) * normalStrength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    nPix[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }

            albedo.SetPixels32(aPix);
            albedo.Apply();
            File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(albedo);

            normal.SetPixels32(nPix);
            normal.Apply();
            File.WriteAllBytes(normalPath, normal.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(normal);

            AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(albedoPath) is TextureImporter ati)
            {
                ati.textureType = TextureImporterType.Default;
                ati.sRGBTexture = true;
                ati.wrapMode = TextureWrapMode.Repeat;
                ati.anisoLevel = 8;
                ati.maxTextureSize = 1024;
                ati.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(normalPath) is TextureImporter nti)
            {
                nti.textureType = TextureImporterType.NormalMap;
                nti.wrapMode = TextureWrapMode.Repeat;
                nti.anisoLevel = 8;
                nti.maxTextureSize = 1024;
                nti.SaveAndReimport();
            }

            albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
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

        private static void PolishKitchenCafeChairsAndPhysics()
        {
            // 1. Place the 6 cafe chairs around the 2 round tables at natural, lived-in human clearances (1.06-1.14m radius, zero tabletop clipping!)
            var tableCenters = new[]
            {
                new Vector3(16.30f, 0f, 14.55f),
                new Vector3(20.40f, 0f, 14.55f),
            };

            // (chairName, tableIndex, angleDegFromEast, radiusMeters, casualYawTwistDeg)
            var chairLayouts = new (string name, int tableIdx, float angleDeg, float radius, float twistDeg)[]
            {
                ("Kitchen_Chair_0_W", 0, 214f, 1.08f,  14f),
                ("Kitchen_Chair_0_E", 0, 344f, 1.12f, -16f),
                ("Kitchen_Chair_0_N", 0, 102f, 1.06f,  12f),
                ("Kitchen_Chair_1_W", 1, 200f, 1.10f, -13f),
                ("Kitchen_Chair_1_E", 1, 336f, 1.08f,  17f),
                ("Kitchen_Chair_1_N", 1,  82f, 1.12f, -15f),
            };

            const float kitchenFloorTopY = 0.025f; // Kitchen_FloorTile top is at Y = 0.024f
            int repositioned = 0;
            int physicsWired = 0;

            void ConfigureDynamicChairPhysics(GameObject chairRoot, float massKg)
            {
                if (chairRoot == null) return;

                // Mark entire chair hierarchy non-static + probe-lit so GI never freezes physics chairs!
                foreach (var t in chairRoot.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                }
                var renderers = chairRoot.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    r.receiveGI = ReceiveGI.LightProbes;
                    EditorUtility.SetDirty(r);
                }

                // Remove any duplicate child colliders so the root BoxCollider owns clean physics contacts
                foreach (var childCol in chairRoot.GetComponentsInChildren<Collider>(true))
                {
                    if (childCol.gameObject != chairRoot)
                        UnityEngine.Object.DestroyImmediate(childCol);
                }

                // Ground chair cleanly on kitchen floor using renderer bounds, then compute TIGHT local-space BoxCollider
                // (avoids the ~41% AABB inflation bug caused by taking worldBounds.size on rotated chairs!)
                if (renderers.Length > 0)
                {
                    Bounds worldBounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                        worldBounds.Encapsulate(renderers[i].bounds);

                    float lift = kitchenFloorTopY - worldBounds.min.y;
                    if (Mathf.Abs(lift) > 0.001f)
                    {
                        chairRoot.transform.position += Vector3.up * lift;
                    }

                    bool hasLocalBounds = false;
                    Bounds localBounds = default;
                    foreach (var r in renderers)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) continue;
                        Bounds mb = mf.sharedMesh.bounds;
                        Vector3 mn = mb.min;
                        Vector3 mx = mb.max;
                        for (int ix = 0; ix < 2; ix++)
                        {
                            for (int iy = 0; iy < 2; iy++)
                            {
                                for (int iz = 0; iz < 2; iz++)
                                {
                                    Vector3 meshCorner = new Vector3(ix == 0 ? mn.x : mx.x, iy == 0 ? mn.y : mx.y, iz == 0 ? mn.z : mx.z);
                                    Vector3 worldCorner = mf.transform.TransformPoint(meshCorner);
                                    Vector3 localCorner = chairRoot.transform.InverseTransformPoint(worldCorner);
                                    if (!hasLocalBounds)
                                    {
                                        localBounds = new Bounds(localCorner, Vector3.zero);
                                        hasLocalBounds = true;
                                    }
                                    else
                                    {
                                        localBounds.Encapsulate(localCorner);
                                    }
                                }
                            }
                        }
                    }

                    if (hasLocalBounds)
                    {
                        var box = chairRoot.GetComponent<BoxCollider>();
                        if (box == null) box = chairRoot.AddComponent<BoxCollider>();
                        box.isTrigger = false;
                        // Slightly inset horizontal footprint by 6% so chairs glide cleanly without snagging
                        box.center = localBounds.center;
                        box.size = new Vector3(localBounds.size.x * 0.94f, localBounds.size.y, localBounds.size.z * 0.94f);
                        EditorUtility.SetDirty(box);
                    }
                }

                var rb = chairRoot.GetComponent<Rigidbody>();
                if (rb == null) rb = chairRoot.AddComponent<Rigidbody>();
                rb.mass = massKg;
                rb.linearDamping = 2.2f;
                rb.angularDamping = 3.2f;
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                EditorUtility.SetDirty(rb);
                EditorUtility.SetDirty(chairRoot);
                physicsWired++;
            }

            foreach (var cl in chairLayouts)
            {
                var chairGo = GameObject.Find(cl.name);
                if (chairGo == null) continue;

                Vector3 tc = tableCenters[cl.tableIdx];
                float rad = cl.angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(
                    tc.x + Mathf.Cos(rad) * cl.radius,
                    kitchenFloorTopY,
                    tc.z + Mathf.Sin(rad) * cl.radius);
                Vector3 dirToTable = new Vector3(tc.x - pos.x, 0f, tc.z - pos.z).normalized;
                Quaternion rot = Quaternion.LookRotation(dirToTable, Vector3.up) * Quaternion.Euler(0f, cl.twistDeg, 0f);

                chairGo.transform.SetPositionAndRotation(pos, rot);
                EditorUtility.SetDirty(chairGo.transform);
                repositioned++;

                ConfigureDynamicChairPhysics(chairGo, 7.5f);
            }

            // 2. Also wire dynamic Rigidbody physics onto the 4 kitchen bar stools!
            for (int i = 0; i < 4; i++)
            {
                var stoolGo = GameObject.Find($"Kitchen_BarStool_{i}");
                if (stoolGo == null) continue;
                ConfigureDynamicChairPhysics(stoolGo, 6.5f);
            }

            Debug.Log($"[Floor2Stanley] Kitchen cafe chairs polished: repositioned {repositioned} cafe chairs naturally around tables, wired dynamic Rigidbody + BoxCollider physics on {physicsWired} movable chairs/stools.");
        }

        // Recreated as a single named root so this operation is safe to repeat.
        private static void BuildLivingCorridorProps()
        {
            var old = GameObject.Find("F2_LivingCorridor");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("F2_LivingCorridor");

            Material Mat(string name)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_" + name + ".mat");
                if (mat == null) throw new InvalidOperationException("Missing living corridor material: " + name);
                return mat;
            }
            GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, bool collider = false)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.receiveGI = ReceiveGI.LightProbes;
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }
            GameObject Body(string name, Vector3 pos, float mass)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = pos;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                return go;
            }
            var paper = Mat("A4Paper");
            var kraft = Mat("KraftCardboard");
            var cupMat = Mat("TakeawayCupPaper");
            var yellow = Mat("SafetyYellowPlastic");
            // Ensure Lounge rugs show clear woven carpet texture instead of smooth matte beige
            var rugWeaveMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_MeetingRug.mat")
                           ?? AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_RugWeave.mat");
            if (rugWeaveMat != null)
            {
                foreach (var rugName in new[] { "Lounge_NorthRug", "Lounge_MainRug" })
                {
                    var rugGo = GameObject.Find(rugName);
                    var rmr = rugGo != null ? rugGo.GetComponent<MeshRenderer>() : null;
                    if (rmr != null)
                    {
                        rmr.sharedMaterial = rugWeaveMat;
                        EditorUtility.SetDirty(rmr);
                    }
                }
            }

            // Nudge loose Lounge office chairs clear of the round table & rear brown sofa if overlapping
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr == null) continue;
                if (tr.name.StartsWith("Chair_", StringComparison.OrdinalIgnoreCase) &&
                    tr.position.x > 6.8f && tr.position.x < 9.5f &&
                    tr.position.z > 12.6f && tr.position.z < 14.5f)
                {
                    tr.position = new Vector3(9.45f, tr.position.y, 12.85f);
                    EditorUtility.SetDirty(tr);
                }
            }
            var led = Mat("VacuumLedCyan");
            var dark = Mat("ArchAnthraciteFrame");
            var cheese = Mat("PizzaCheese");
            var pepperoni = Mat("PizzaPepperoni");

            var cup = Body("FallenTakeawayCup", new Vector3(7.4f, 0.075f, 12.5f), 0.12f);
            var cupBody = Part(cup.transform, "Cup", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.085f, 0.07f, 0.085f), cupMat, true);
            cupBody.transform.localRotation = Quaternion.Euler(0, 0, 78);
            Part(cup.transform, "CupLid", PrimitiveType.Cylinder, new Vector3(-0.068f, 0.014f, 0), new Vector3(0.091f, 0.006f, 0.091f), kraft).transform.localRotation = Quaternion.Euler(0, 0, 78);
            Vector3[] sheetPositions = { new Vector3(8.0f, 0.033f, 12.0f), new Vector3(8.35f, 0.034f, 11.8f), new Vector3(11.4f, 0.033f, -9.6f), new Vector3(11.1f, 0.033f, -9.9f) };
            for (int i = 0; i < sheetPositions.Length; i++)
            {
                var sheet = Body("CrumpledA4_" + i, sheetPositions[i], 0.025f);
                sheet.transform.rotation = Quaternion.Euler(0, i * 57f + 12f, i % 2 == 0 ? 1.2f : -1.2f);
                var p1 = Part(sheet.transform, "Paper", PrimitiveType.Cube, Vector3.zero, new Vector3(0.21f, 0.002f, 0.297f), paper, true);
                p1.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var p2 = Part(sheet.transform, "Fold", PrimitiveType.Cube, new Vector3(0.03f, 0.004f, 0.02f), new Vector3(0.11f, 0.002f, 0.14f), paper);
                p2.transform.localRotation = Quaternion.Euler(-4f, 14f, 3f);
                p2.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var box = Body("HalfOpenPizzaBox", new Vector3(14.5f, 0.045f, 14.4f), 0.3f);
            box.transform.rotation = Quaternion.Euler(0f, 24f, 0f);
            Part(box.transform, "BoxBase", PrimitiveType.Cube, Vector3.zero, new Vector3(0.38f, 0.026f, 0.38f), kraft, true);
            Part(box.transform, "BoxRimBack", PrimitiveType.Cube, new Vector3(0f, 0.022f, 0.18f), new Vector3(0.38f, 0.028f, 0.016f), kraft);
            Part(box.transform, "BoxRimLeft", PrimitiveType.Cube, new Vector3(-0.18f, 0.022f, 0f), new Vector3(0.016f, 0.028f, 0.36f), kraft);
            Part(box.transform, "BoxRimRight", PrimitiveType.Cube, new Vector3(0.18f, 0.022f, 0f), new Vector3(0.016f, 0.028f, 0.36f), kraft);
            var lid = Part(box.transform, "RaisedLid", PrimitiveType.Cube, new Vector3(0, 0.105f, 0.27f), new Vector3(0.38f, 0.012f, 0.38f), kraft, true);
            lid.transform.localRotation = Quaternion.Euler(-34f, 0, 0);
            for (int sl = 0; sl < 5; sl++)
            {
                float ang = sl * 52f + 18f;
                var slice = new GameObject("PizzaSlice_" + sl).transform;
                slice.SetParent(box.transform, false);
                slice.localRotation = Quaternion.Euler(0f, ang, 0f);
                Part(slice, "CheeseWedge", PrimitiveType.Cube, new Vector3(0f, 0.021f, 0.055f), new Vector3(0.068f, 0.007f, 0.115f), cheese).transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                Part(slice, "CrustRim", PrimitiveType.Cube, new Vector3(0f, 0.023f, 0.118f), new Vector3(0.088f, 0.014f, 0.026f), kraft);
                Part(slice, "PepA", PrimitiveType.Cylinder, new Vector3(-0.014f, 0.026f, 0.062f), new Vector3(0.026f, 0.002f, 0.026f), pepperoni);
                Part(slice, "PepB", PrimitiveType.Cylinder, new Vector3(0.016f, 0.026f, 0.088f), new Vector3(0.024f, 0.002f, 0.024f), pepperoni);
            }

            // Ensure all 4 brass floor outlets sit cleanly proud of the ribbed corridor carpet and are visible down the main corridor
            var brassMat = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_SatinBrass.mat");
            Vector3[] outletPositions =
            {
                new Vector3(-2.35f, 0f, -3.60f),
                new Vector3( 2.35f, 0f, -3.60f),
                new Vector3(-2.35f, 0f,  4.80f),
                new Vector3( 2.35f, 0f,  4.80f)
            };
            for (int o = 1; o <= 4; o++)
            {
                var outlet = GameObject.Find("OutletBox_" + o);
                if (outlet == null) continue;
                outlet.transform.position = outletPositions[o - 1];
                var bf = outlet.transform.Find("BrassFrame");
                if (bf != null)
                {
                    bf.localPosition = new Vector3(0f, 0.019f, 0f);
                    bf.localScale = new Vector3(0.34f, 0.010f, 0.28f);
                    var bmr = bf.GetComponent<MeshRenderer>();
                    if (bmr != null && brassMat != null)
                    {
                        bmr.sharedMaterial = brassMat;
                        bmr.shadowCastingMode = ShadowCastingMode.On;
                        bmr.receiveGI = ReceiveGI.LightProbes;
                    }
                    GameObjectUtility.SetStaticEditorFlags(bf.gameObject, 0);
                }
                for (int cIdx = 0; cIdx < outlet.transform.childCount; cIdx++)
                {
                    var child = outlet.transform.GetChild(cIdx);
                    if (child.name == "BrassFrame") continue;
                    var cp = child.localPosition;
                    if (cp.y < 0.024f) cp.y = 0.0245f;
                    child.localPosition = cp;
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
                }
                EditorUtility.SetDirty(outlet);
            }

            // Replace flat Meeting Room TV colored rectangles with crisp high-contrast code/observability display
            foreach (var holderName in new[] { "Meeting_SlideHeader", "Meeting_SlideChart1", "Meeting_SlideChart2", "Meeting_SlideChart3" })
            {
                var ph = GameObject.Find(holderName);
                if (ph != null) ph.SetActive(false);
            }
            var screenDisplay = GameObject.Find("Meeting_ScreenDisplay");
            if (screenDisplay != null)
            {
                string tvMatPath = PbrMatDir + "/PBR_MeetingScreenSlide.mat";
                var tvMat = AssetDatabase.LoadAssetAtPath<Material>(tvMatPath);
                if (tvMat == null)
                {
                    tvMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                    AssetDatabase.CreateAsset(tvMat, tvMatPath);
                }
                var slideTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Decals/cad_monitor_wide_ru.png")
                            ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/UI/MonitorScreens/screen_noc_server_telemetry.png");
                if (slideTex != null)
                {
                    tvMat.SetTexture("_BaseMap", slideTex);
                    tvMat.SetColor("_BaseColor", Color.white);
                    tvMat.EnableKeyword("_EMISSION");
                    tvMat.SetTexture("_EmissionMap", slideTex);
                    tvMat.SetColor("_EmissionColor", new Color(0.85f, 0.85f, 0.85f, 1f));
                    tvMat.SetFloat("_Smoothness", 0.25f);
                    EditorUtility.SetDirty(tvMat);
                }
                var tvQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                tvQuad.name = "Meeting_ScreenSlideQuad";
                tvQuad.transform.SetParent(root.transform, false);
                tvQuad.transform.position = screenDisplay.transform.position + new Vector3(0f, 0f, 0.015f);
                tvQuad.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                tvQuad.transform.localScale = new Vector3(1.68f, 0.90f, 1f);
                UnityEngine.Object.DestroyImmediate(tvQuad.GetComponent<Collider>());
                var tvMr = tvQuad.GetComponent<MeshRenderer>();
                tvMr.sharedMaterial = tvMat;
                tvMr.receiveGI = ReceiveGI.LightProbes;
                GameObjectUtility.SetStaticEditorFlags(tvQuad, 0);
            }

            // Apply crisp woven broadloom texture to Meeting_CarpetRug (visible 4x7 tile density)
            var meetingRug = GameObject.Find("Meeting_CarpetRug");
            var broadloomCarpet = AssetDatabase.LoadAssetAtPath<Material>(PbrMatDir + "/PBR_OfficeCarpet.mat");
            if (meetingRug != null && broadloomCarpet != null)
            {
                string rugMatPath = PbrMatDir + "/PBR_MeetingRug.mat";
                var rugMat = AssetDatabase.LoadAssetAtPath<Material>(rugMatPath);
                if (rugMat == null)
                {
                    rugMat = new Material(broadloomCarpet);
                    AssetDatabase.CreateAsset(rugMat, rugMatPath);
                }
                rugMat.SetTexture("_BaseMap", broadloomCarpet.GetTexture("_BaseMap"));
                if (broadloomCarpet.HasProperty("_BumpMap")) rugMat.SetTexture("_BumpMap", broadloomCarpet.GetTexture("_BumpMap"));
                rugMat.SetColor("_BaseColor", new Color(0.56f, 0.53f, 0.49f, 1f));
                rugMat.SetTextureScale("_BaseMap", new Vector2(4.5f, 7.5f));
                if (rugMat.HasProperty("_BumpMap")) rugMat.SetTextureScale("_BumpMap", new Vector2(4.5f, 7.5f));
                if (rugMat.HasProperty("_BumpScale")) rugMat.SetFloat("_BumpScale", 0.75f);
                EditorUtility.SetDirty(rugMat);

                var rugMr = meetingRug.GetComponent<MeshRenderer>();
                if (rugMr != null)
                {
                    rugMr.sharedMaterial = rugMat;
                    EditorUtility.SetDirty(rugMr);
                }
            }

            // Keep КУХНЯ / КОФЕ-ПОИНТ clear of the vertical window mullion
            var kitchenSign = GameObject.Find("Sign_Kitchen_Back");
            if (kitchenSign != null)
            {
                kitchenSign.transform.position = new Vector3(16.45f, 2.92f, 17.8f);
                EditorUtility.SetDirty(kitchenSign);
            }

            var sign = Body("MemoryLeakWarningSign", new Vector3(7.8f, 0.31f, 12.2f), 1.2f);
            for (int i = 0; i < 2; i++)
            {
                float direction = i == 0 ? 1f : -1f;
                var board = Part(sign.transform, "WarningPanel_" + i, PrimitiveType.Cube, new Vector3(0, 0, direction * 0.085f), new Vector3(0.36f, 0.61f, 0.018f), yellow, true);
                board.transform.localRotation = Quaternion.Euler(-direction * 15f, 0, 0);
                var label = new GameObject("WarningText");
                label.transform.SetParent(board.transform, false);
                label.transform.localPosition = new Vector3(0, 0.04f, direction * 0.78f);
                label.transform.localRotation = direction > 0 ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity;
                label.transform.localScale = new Vector3(1f / 0.36f, 1f / 0.61f, 1f / 0.018f);
                var text = label.AddComponent<TextMesh>();
                text.text = "ОСТОРОЖНО:\nУТЕЧКА\nПАМЯТИ";
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontSize = 48;
                text.fontStyle = FontStyle.Bold;
                text.characterSize = 0.0055f;
                text.color = Color.black;
                if (direction > 0f) label.SetActive(false); // Prevent GUI/Text Shader back-face bleed inside A-frame gap; keep front & side crisp
            }

            var robot = Body("Floor2RobotVacuum", new Vector3(0, 0.10f, -4f), 4.2f);
            Part(robot.transform, "VacuumBody", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.46f, 0.065f, 0.46f), dark, true);
            Part(robot.transform, "LedStatusRing", PrimitiveType.Cylinder, new Vector3(0, 0.066f, 0), new Vector3(0.22f, 0.002f, 0.22f), led);
            Part(robot.transform, "LedRingCenter", PrimitiveType.Cylinder, new Vector3(0, 0.069f, 0), new Vector3(0.195f, 0.002f, 0.195f), dark);
            Part(robot.transform, "FrontBumper", PrimitiveType.Cube, new Vector3(0, 0, 0.21f), new Vector3(0.31f, 0.09f, 0.045f), dark);
            robot.AddComponent<Floor2RobotVacuum>();
        }

        [MenuItem("Tools/HowToVibeCoder/Bake and Capture Living Corridor")]
        public static void BakeAndCaptureLivingCorridor()
        {
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var pivot1 = GameObject.Find("WC_StallDoorPivot_1");
            var door1 = GameObject.Find("WC_StallDoor_1")?.GetComponent<Floor2StallDoor>();
            if (pivot1 != null && door1 != null)
            {
                door1.Configure(pivot1.transform, startOpen: true);
                EditorUtility.SetDirty(door1);
                EditorUtility.SetDirty(pivot1.transform);
            }
            BuildLivingCorridorProps();
            BuildBakedArchitecturalLighting();
            ConfigureStaticGI();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            StanleyBakeLighting.BakeGpuLightmaps(LightingSettingsPath, 2);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            CaptureLivingCorridor();
            CaptureScreenshots();
        }

        [MenuItem("Tools/HowToVibeCoder/Capture Living Corridor and Main")]
        public static void CaptureLivingCorridorAndMain()
        {
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildLivingCorridorProps();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            CaptureLivingCorridor();
            CaptureScreenshots();
        }

        private static void CaptureLivingCorridor()
        {
            Directory.CreateDirectory(ShotDir);
            var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (camera == null) throw new InvalidOperationException("No camera available for living corridor capture.");
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            var fov = camera.fieldOfView;
            var aspect = camera.aspect;
            var originalTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            try
            {
                var pos = new Vector3(6.65f, 1.02f, 11.15f);
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(7.70f, 0.36f, 12.25f) - pos));
                camera.fieldOfView = 52f;
                camera.aspect = 16f / 9f;
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, "Floor2_LivingCorridor_After.png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.fieldOfView = fov;
                camera.aspect = aspect;
                camera.targetTexture = originalTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
            }
        }

        private static bool IsMovingRestroomPart(Transform part)
        {
            // Hardware is nested under the pivot, not necessarily under the interactive door leaf.
            for (; part != null; part = part.parent)
            {
                if (part.name.StartsWith("WC_StallDoorPivot_", StringComparison.Ordinal) ||
                    part.name.StartsWith("WC_FlushButton_", StringComparison.Ordinal) ||
                    part.name.StartsWith("WC_ToiletWater_", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        // Preserve the probe selection on imported prefab instances across save/reopen.
        internal static void UseBakedProbes(MeshRenderer renderer)
        {
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.lightmapIndex = -1;
            if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        internal static void RefreshWaitingSeats(GameObject props)
        {
            var fitout = props.transform.Find("DepartmentFunctionalFitout");
            if (!fitout) throw new InvalidOperationException("Missing HR corridor furniture.");
            int count = 0;
            foreach (var seat in fitout.GetComponentsInChildren<MeshRenderer>())
            {
                if (seat.name != "f2_lounge_sofa") continue;
                // The upholstery uses tiled UV0. It has no second set for a lightmap.
                UseBakedProbes(seat);
                count++;
            }
            if (count != 4) throw new InvalidOperationException($"Expected four HR waiting sofas, found {count}.");
        }

        private static void ConfigureStaticGI(IEnumerable<MeshRenderer> renderers = null)
        {
            int lightmappedCount = 0;
            int probeLitCount = 0;

            foreach (var mr in renderers ?? UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;

                // Skip characters, NPCs, player, UI, particles, glass, exterior skyline, interactive swinging stall doors, and ANY dynamic Rigidbody hierarchy (e.g. physics chairs!)
                bool movingStallPart = IsMovingRestroomPart(mr.transform);
                if (mr.GetComponentInParent<Rigidbody>() != null ||
                    mr.GetComponentInParent<Floor2StallDoor>() != null ||
                    movingStallPart)
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, 0);
                    mr.receiveGI = ReceiveGI.LightProbes;
                    if (movingStallPart)
                    {
                        mr.lightmapIndex = -1;
                        mr.realtimeLightmapIndex = -1;
                    }
                    probeLitCount++;
                    continue;
                }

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

                // Skip transparent glass / frosted glass / mirror glass from baking lightmaps.
                // Note: allow WC_MirrorHalo_* (emissive LED halo) to keep ContributeGI so it emits warm baked glow!
                bool isTransparent = nm.Contains("glass") || nm.Contains("frosted") || nm.Contains("etched") ||
                                     nm.Contains("window") ||
                                     (nm.Contains("mirror") && !nm.Contains("halo") && !nm.Contains("frame"));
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
                // glTF mesh names such as Sphere are not evidence of built-in UVs.
                bool isUnityPrimitive = AssetDatabase.GetAssetPath(mesh) == "Library/unity default resources" &&
                    mesh.name is "Cube" or "Quad" or "Plane" or "Cylinder" or "Sphere" or "Capsule";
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
                    UseBakedProbes(mr);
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

                // Restroom / WC Block (bright crisp 4000K full-corner downlights + warm vanity mirror halo — zero dark dirty corners!)
                ("BA_WC_Main",      new Vector3( -8.2f, 4.24f, -10.0f), new Vector2(5.4f, 5.4f), crisp4100K,  4.6f, 12f),
                ("BA_WC_Corner_NW", new Vector3(-10.8f, 4.22f,  -7.2f), new Vector2(2.4f, 2.4f), crisp4100K,  2.6f,  9f),
                ("BA_WC_Corner_NE", new Vector3( -5.5f, 4.22f,  -7.2f), new Vector2(2.4f, 2.4f), crisp4100K,  2.6f,  9f),
                ("BA_WC_Corner_SW", new Vector3(-10.8f, 4.22f, -12.7f), new Vector2(2.4f, 2.4f), crisp4100K,  2.5f,  9f),
                ("BA_WC_Corner_SE", new Vector3( -5.5f, 4.22f, -12.7f), new Vector2(2.4f, 2.4f), crisp4100K,  2.5f,  9f),
                ("BA_WC_Vanity",    new Vector3( -8.7f, 2.65f,  -7.1f), new Vector2(4.0f, 0.9f), warm3000K,   2.4f,  8f),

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

            // Soft upward ceiling bounce inside the Restroom so upper wall/ceiling corners are luminous & crisp (zero dark corners!)
            var wcCeilingBounceGo = new GameObject("BA_WC_CeilingBounce");
            wcCeilingBounceGo.transform.SetParent(rig, false);
            wcCeilingBounceGo.transform.position = new Vector3(-8.2f, 2.25f, -9.8f);
            wcCeilingBounceGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // Straight UP to brighten ceiling & upper corners
            var wcBounce = wcCeilingBounceGo.AddComponent<Light>();
            wcBounce.type = LightType.Rectangle;
            wcBounce.areaSize = new Vector2(6.2f, 6.2f);
            wcBounce.lightmapBakeType = LightmapBakeType.Baked;
            wcBounce.color = crisp4100K;
            wcBounce.intensity = 2.15f;
            wcBounce.range = 7.0f;
            wcBounce.shadows = LightShadows.None;
            wcBounce.bounceIntensity = 1.15f;

            // Warm mirror halo wash lights aimed softly onto the marble vanity wall behind both mirrors
            foreach (float mx in new[] { -9.75f, -7.65f })
            {
                var haloLightGo = new GameObject($"BA_WC_MirrorGlow_{mx:F1}");
                haloLightGo.transform.SetParent(rig, false);
                haloLightGo.transform.position = new Vector3(mx, 1.72f, -6.45f);
                haloLightGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // Faces +Z onto North marble wall around mirror
                var hl = haloLightGo.AddComponent<Light>();
                hl.type = LightType.Rectangle;
                hl.areaSize = new Vector2(1.25f, 1.45f);
                hl.lightmapBakeType = LightmapBakeType.Baked;
                hl.color = new Color(1.0f, 0.82f, 0.54f);
                hl.intensity = 2.25f;
                hl.range = 3.2f;
                hl.shadows = LightShadows.None;
                hl.bounceIntensity = 1.1f;
            }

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
            // Capture from the aisle; project onto the room envelope, not a box centred on the camera.
            // The two corridor volumes overlap only along the runner, between z=2 and z=4.
            var probeSpecs = new (string name, Vector3 capture, Vector3 min, Vector3 max)[]
            {
                ("RP_Corridor_S", new Vector3(0f, 2f, -4f), new Vector3(-4f, 0f, -10f), new Vector3(4f, 4.4f, 4f)),
                ("RP_Corridor_N", new Vector3(0f, 2f, 10f), new Vector3(-4f, 0f, 2f), new Vector3(4f, 4.4f, 18f)),
                ("RP_Kitchen", new Vector3(18f, 2f, 13.5f), new Vector3(14f, 0f, 9.5f), new Vector3(24f, 4.4f, 18f)),
                ("RP_Restroom", new Vector3(-8.5f, 1.8f, -9.8f), new Vector3(-12f, 0f, -14f), new Vector3(-4f, 4.33f, -6f)),
            };
            foreach (var p in probeSpecs)
                StanleyBakeLighting.AddBoxProbe(rig, p.name, p.capture, p.min, p.max, 0.80f);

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
            // Local kitchen bar island & dining probes so probe-lit microwave, stools & dynamic cafe chairs sample crisp lighting
            probePositions.Add(new Vector3(16.4f, 1.35f, 10.4f));
            probePositions.Add(new Vector3(17.0f, 1.45f, 10.9f));
            probePositions.Add(new Vector3(17.6f, 1.45f, 11.4f));
            probePositions.Add(new Vector3(16.3f, 0.85f, 14.55f));
            probePositions.Add(new Vector3(20.4f, 0.85f, 14.55f));
            // Local restroom probes for crisp 4000K interior lighting
            probePositions.Add(new Vector3(-8.5f, 1.45f, -8.5f));
            probePositions.Add(new Vector3(-8.5f, 1.45f, -11.5f));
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

        [MenuItem("Tools/HowToVibeCoder/Verify Floor 2 Pass")]
        public static void VerifyFloor2Pass()
        {
            AudioListener.volume = 0f;
            var errors = new List<string>();

            // 1. Verify all 3 interactive flushable toilets exist, have colliders, prompt text, & working Interact() + cooldown
            var toilets = UnityEngine.Object.FindObjectsByType<Floor2ToiletFlush>(FindObjectsSortMode.None);
            if (toilets.Length != 3)
            {
                errors.Add($"Expected 3 Floor2ToiletFlush components in Floor2_HR.unity, found {toilets.Length}.");
            }
            foreach (var t in toilets)
            {
                if (t == null) continue;
                var col = t.GetComponentInChildren<Collider>();
                if (col == null || !col.enabled)
                    errors.Add($"Toilet '{t.name}' is missing an enabled Collider for raycast interaction.");
                string prompt = t.GetPromptText();
                if (string.IsNullOrEmpty(prompt) || !prompt.StartsWith("[E]"))
                    errors.Add($"Toilet '{t.name}' prompt '{prompt}' does not start with '[E]'.");
                if (!t.CanInteract())
                    errors.Add($"Toilet '{t.name}' CanInteract() returned false before flush.");

                int before = t.FlushCount;
                t.Interact(null);
                if (t.FlushCount != before + 1)
                    errors.Add($"Toilet '{t.name}' Interact() did not increment FlushCount.");
                if (t.CanInteract())
                    errors.Add($"Toilet '{t.name}' CanInteract() stayed true after flush (3.5s cooldown not active).");
            }

            // 2. Verify both restroom mirrors have PlanarMirrorReflection attached with build-safe template material
            var mirrors = UnityEngine.Object.FindObjectsByType<PlanarMirrorReflection>(FindObjectsSortMode.None);
            if (mirrors.Length != 2)
            {
                errors.Add($"Expected 2 PlanarMirrorReflection components on restroom mirrors, found {mirrors.Length}.");
            }
            foreach (var m in mirrors)
            {
                if (m != null && !m.HasTemplateMaterial)
                    errors.Add($"Mirror '{m.name}' is missing serialized mirrorTemplateMaterial (risk of shader stripping in Win64 build).");
            }

            // 2b. Verify all 3 WC stall doors are interactive Floor2StallDoor (non-static) and stall #1 starts open
            var stallDoors = UnityEngine.Object.FindObjectsByType<Floor2StallDoor>(FindObjectsSortMode.None);
            if (stallDoors.Length != 3)
            {
                errors.Add($"Expected 3 Floor2StallDoor components on WC stalls, found {stallDoors.Length}.");
            }
            int openStalls = 0;
            foreach (var sd in stallDoors)
            {
                if (sd == null) continue;
                if (sd.IsOpen) openStalls++;
                if (GameObjectUtility.GetStaticEditorFlags(sd.gameObject) != 0)
                    errors.Add($"Stall door '{sd.name}' still has StaticEditorFlags != 0.");
                bool wasOpen = sd.IsOpen;
                sd.Interact(null);
                if (sd.IsOpen == wasOpen)
                    errors.Add($"Stall door '{sd.name}' Interact() failed to toggle open state.");
                sd.Interact(null); // restore original state
            }
            if (openStalls < 1)
                errors.Add("Expected at least 1 WC stall door to start wide open for immediate player access.");

            // 3. Verify corridor glazing overhaul root & ajar glass doors exist
            var glazingRoot = GameObject.Find(GlazingRootName);
            if (glazingRoot == null)
            {
                errors.Add($"Missing corridor glazing overhaul root '{GlazingRootName}'.");
            }
            else
            {
                foreach (string d in new[] { "Door_Archive", "Door_Meeting", "Door_Reception", "Door_Lounge" })
                {
                    if (glazingRoot.transform.Find(d) == null)
                        errors.Add($"Missing ajar glass doorway '{d}' under '{GlazingRootName}'.");
                }
            }

            // 4. Verify all 6 kitchen cafe chairs + 4 bar stools have non-static dynamic Rigidbody + BoxCollider
            var expectedPhysicsChairs = new[]
            {
                "Kitchen_Chair_0_W", "Kitchen_Chair_0_E", "Kitchen_Chair_0_N",
                "Kitchen_Chair_1_W", "Kitchen_Chair_1_E", "Kitchen_Chair_1_N",
                "Kitchen_BarStool_0", "Kitchen_BarStool_1", "Kitchen_BarStool_2", "Kitchen_BarStool_3"
            };
            foreach (string cname in expectedPhysicsChairs)
            {
                var cgo = GameObject.Find(cname);
                if (cgo == null)
                {
                    errors.Add($"Missing kitchen chair/stool '{cname}'.");
                    continue;
                }
                var rb = cgo.GetComponent<Rigidbody>();
                var col = cgo.GetComponent<BoxCollider>();
                if (rb == null || rb.isKinematic)
                    errors.Add($"Chair '{cname}' missing dynamic non-kinematic Rigidbody.");
                if (col == null || !col.enabled)
                    errors.Add($"Chair '{cname}' missing enabled BoxCollider.");
                if (GameObjectUtility.GetStaticEditorFlags(cgo) != 0)
                    errors.Add($"Chair '{cname}' still has StaticEditorFlags != 0.");
            }

            if (errors.Count > 0)
            {
                string msg = "[Floor2Verify] FAILED:\n - " + string.Join("\n - ", errors);
                Debug.LogError(msg);
                throw new Exception(msg);
            }

            Debug.Log($"[Floor2Verify] PASSED: {toilets.Length} flushable toilets verified (prompt + Interact() + 3.5s cooldown), {mirrors.Length} planar mirrors verified, 4 corridor ajar glass doorways verified, {expectedPhysicsChairs.Length} dynamic Rigidbody kitchen chairs/stools verified!");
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

            var planarMirrors = UnityEngine.Object.FindObjectsByType<PlanarMirrorReflection>(FindObjectsSortMode.None);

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

            void Shot(string fileName, Vector3 pos, Vector3 aim, float fov, bool renderPlanarMirrors = false)
            {
                CompleteForwardPlusJobs();
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                camera.aspect = 16f / 9f;
                camera.fieldOfView = fov;

                if (renderPlanarMirrors && planarMirrors != null)
                {
                    foreach (var mirror in planarMirrors)
                    {
                        if (mirror == null || !mirror.gameObject.activeInHierarchy) continue;
                        CompleteForwardPlusJobs();
                        mirror.RenderMirrorNow(camera);
                        CompleteForwardPlusJobs();
                    }
                }

                camera.targetTexture = rt;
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
            // 2. Kitchen / Coffee Point (natural cafe chairs + physics!)
            Shot("f2_stanley_kitchen_after.png",  new Vector3(14.3f, 2.05f, 9.9f),  new Vector3(20.2f, 1.15f, 15.8f), 68f);
            // 3. Executive Meeting Room
            Shot("f2_stanley_meeting_after.png",  new Vector3( 5.0f, 1.95f, 0.6f),  new Vector3( 7.3f, 1.10f, -7.2f), 68f);
            // 4. Restroom / WC with LIVE planar mirror reflections + marble porcelain + bright 4000K lighting!
            Shot("f2_stanley_restroom_after.png", new Vector3(-5.95f, 1.82f, -13.15f),new Vector3(-9.25f, 1.22f, -8.35f), 74f, renderPlanarMirrors: true);

            camera.transform.SetPositionAndRotation(origPos, origRot);
            camera.fieldOfView = origFov;
            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
            for (int i = 0; i < probes.Length; i++) { if (probes[i] != null) probes[i].enabled = prevEnabled[i]; }
        }
    }

    internal static class StanleyBakeLighting
    {
        internal static void AddBoxProbe(Transform rig, string name, Vector3 capture, Vector3 min, Vector3 max, float intensity)
        {
            var size = max - min;
            var bounds = new Bounds(min + size * 0.5f, size);
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f || !bounds.Contains(capture))
                throw new ArgumentException($"Reflection probe {name} needs a nonempty room containing its capture point.");

            var probeObject = new GameObject(name);
            probeObject.transform.SetParent(rig, false);
            probeObject.transform.position = capture;
            var probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.boxProjection = true;
            probe.size = bounds.size;
            probe.center = bounds.center - capture;
            probe.resolution = 256;
            probe.intensity = intensity;
        }

        internal static void BakeGpuLightmaps(string settingsPath, int floorNumber)
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, settingsPath);
            }

            // Match the sample budgets of the checked-in lighting profiles.
            bool isFloor2 = floorNumber == 2;
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.lightmapResolution = isFloor2 ? 18f : 14f;
            settings.lightmapMaxSize = 2048;
            settings.lightmapPadding = 4;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = isFloor2 ? 256 : 128;
            settings.environmentSampleCount = 64;
            settings.maxBounces = 2;
            settings.ao = !isFloor2;
            settings.aoMaxDistance = isFloor2 ? 0.25f : 1.1f;
            settings.aoExponentIndirect = isFloor2 ? 0f : 1.2f;
            settings.aoExponentDirect = isFloor2 ? 0f : 0.5f;
            settings.filteringMode = LightingSettings.FilterMode.Auto;
            settings.mixedBakeMode = MixedLightingMode.Subtractive;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            Lightmapping.lightingSettings = settings;

            double start = EditorApplication.timeSinceStartup;
            if (!Lightmapping.Bake())
                throw new InvalidOperationException($"Floor {floorNumber}: GPU lightmap bake failed or was cancelled.");
            var maps = LightmapSettings.lightmaps;
            if (maps == null || maps.Length == 0 || !Array.Exists(maps, map => map != null && map.lightmapColor != null))
                throw new InvalidOperationException($"Floor {floorNumber}: bake returned no colour lightmap.");
            Debug.Log($"[Stanley] Floor {floorNumber}: baked {maps.Length} lightmaps in {EditorApplication.timeSinceStartup - start:F1}s.");
        }
    }
}
