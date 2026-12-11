#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Idempotent architectural & gameplay level overhaul for Floor2_HR.unity.
    /// Transforms Floor 2 into a structured 2026 Class-A IT office with isolated functional zones:
    /// Full Kitchen / Coffee Point, Isolated Restroom / WC Block, Structured 4-Desk Open-Space Clusters,
    /// Executive Glass Meeting Room, Break / Lounge Zone, Archive/Print Nook, and Swiss-Cheese flanking loops.
    /// Never touches Floor 1 files or scenes.
    /// </summary>
    public static class Floor2ArchitecturalLevelOverhaul
    {
        private const string ScenePath = "Assets/Scenes/Floor2_HR.unity";
        private const string ProfilePath = "Assets/Settings/Floor2_PostProcessProfile.asset";
        private const string OverhaulRootName = "Floor2_ArchitecturalOverhaul";
        private const string LightingRootName = "Floor2_ArchitecturalLighting";
        private static readonly string ShotDir = Path.Combine(Path.GetTempPath(), "HowToVibeCoder", "Floor2_Architectural");

        private static readonly Color32 SignSurface = new Color32(220, 224, 214, 255);
        private static readonly Color32 SignInk = new Color32(26, 40, 36, 255);
        private static readonly Color32 DarkSignSurface = new Color32(34, 42, 40, 255);
        private static readonly Color32 DarkSignInk = new Color32(236, 238, 232, 255);

        [MenuItem("HowToVibeCoder/Overhaul Floor 2 (Architectural 2026 Office + Capture)")]
        public static void ApplyAllAndCapture()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sceneRoots = scene.GetRootGameObjects();
            var architecture = sceneRoots.SingleOrDefault(go => go.name == "Floor2_HR_Architecture");
            if (!architecture) throw new InvalidOperationException("Missing Floor2_HR_Architecture; no fitout changes applied.");
            // The later detail/bake pass attaches interactive fixtures to our generated geometry.
            // Replacing its parents would lose those components and invalidate baked references.
            if (sceneRoots.Any(go => go.name == "F2_Stanley_BakedLighting" || go.name == "F2_RoomDetails"))
            {
                Debug.LogWarning("[Floor2Arch] Existing final fitout retained; checking doorways and capturing without rebuilding.");
                WarnDoorwayObstructions(scene);
                CaptureZoneScreenshots();
                return;
            }
            var mats = BuildOrLoadMaterials();

            // Instantiate the full replacement before removing any earlier fitout.
            var root = new GameObject(OverhaulRootName).transform;
            var lighting = new GameObject(LightingRootName).transform;
            try
            {
                BuildCentralSpinePolish(root, mats);
                BuildKitchenZone(root, mats);
                BuildRestroomBlock(root, mats);
                BuildExecutiveMeetingRoom(root, mats);
                BuildOpenSpaceClusters(root, mats);
                BuildLoungeZone(root, mats);
                BuildArchiveAndPrintNook(root, mats);
                BuildCalmZoneLighting(lighting);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(lighting.gameObject);
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                throw;
            }

            CleanupLegacyAndDefects(sceneRoots, architecture, mats);
            FixArchitecturalSurfaces(architecture, mats);
            WarnDoorwayObstructions(scene);

            // 5. Save scene & assets
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Failed to save {ScenePath}");

            // 6. Capture all 6 zone verification screenshots at 1920x1080
            CaptureZoneScreenshots();

            Debug.Log("[Floor2ArchitecturalLevelOverhaul] COMPLETE: Floor 2 transformed into structured 2026 IT office + 6 zone shots captured.");
        }

        public static void CaptureOnly()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            WarnDoorwayObstructions(scene);
            CaptureZoneScreenshots();
        }

        // =====================================================================
        // 1. MATERIALS (2K PBR + Architectural Finishes)
        // =====================================================================
        private static Dictionary<string, Material> BuildOrLoadMaterials()
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (!urpLit) throw new InvalidOperationException("Floor 2 architectural finishes require URP/Lit.");
            var maps = Floor2PbrAndDetailOverhaul.LoadPbrPalette();

            Material MakePbr(string slot, string matName, Color tint, float metallic, float smoothness, float bumpScale, Vector2 tiling)
            {
                var (colorTex, normalTex, aoTex) = maps[slot];
                var mat = Floor2PbrAndDetailOverhaul.LoadOrCreateLitMaterial(matName, urpLit);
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
                    mat.EnableKeyword("_OCCLUSIONMAP");
                    mat.SetTextureScale("_OcclusionMap", tiling);
                    mat.SetFloat("_OcclusionStrength", 0.65f);
                }
                else mat.DisableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(mat);
                return mat;
            }

            Material MakeSolid(string matName, Color color, float metallic, float smoothness, Color? emission = null)
            {
                var mat = Floor2PbrAndDetailOverhaul.LoadOrCreateLitMaterial(matName, urpLit);
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                if (emission.HasValue)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.Value);
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(mat);
                return mat;
            }

            Material MakeTransparent(string matName, Color color, float smoothness)
            {
                var mat = Floor2PbrAndDetailOverhaul.LoadOrCreateLitMaterial(matName, urpLit);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Metallic", 0.05f);
                mat.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            // Core 2K PBR surfaces with crisp real-world tiling
            dict["ceiling"] = MakePbr("OfficeCeiling", "PBR_OfficeCeiling", new Color(0.94f, 0.93f, 0.90f, 1f), 0.02f, 0.16f, 0.35f, new Vector2(6f, 6f));
            dict["plaster"] = MakePbr("WallPlaster", "PBR_WallPlaster", new Color(0.91f, 0.89f, 0.85f, 1f), 0.01f, 0.18f, 0.55f, new Vector2(3f, 2f));
            dict["carpet"] = MakePbr("OfficeCarpet", "PBR_OfficeCarpet", new Color(0.58f, 0.57f, 0.55f, 1f), 0.00f, 0.12f, 0.95f, new Vector2(6f, 8f));
            // CRITICAL FIX: Crisp walnut wood grain (6x4 instead of blurry 1.5x1.5!)
            dict["walnut"] = MakePbr("WalnutWood", "PBR_WalnutWood", new Color(0.74f, 0.56f, 0.42f, 1f), 0.03f, 0.36f, 0.65f, new Vector2(6f, 4f));
            dict["walnut_table"] = MakePbr("WalnutWood", "PBR_ConferenceWalnut", new Color(0.68f, 0.50f, 0.36f, 1f), 0.04f, 0.44f, 0.55f, new Vector2(3f, 2f));
            dict["tile"] = MakePbr("FloorTile", "PBR_FloorTile", new Color(0.89f, 0.87f, 0.84f, 1f), 0.04f, 0.42f, 0.50f, new Vector2(6f, 6f));
            dict["ceramic_wc"] = MakePbr("FloorTile", "PBR_CeramicTileWhite", new Color(0.92f, 0.93f, 0.92f, 1f), 0.04f, 0.50f, 0.45f, new Vector2(7f, 7f));
            dict["kitchen_tile"] = MakePbr("FloorTile", "PBR_KitchenTile", new Color(0.84f, 0.81f, 0.76f, 1f), 0.04f, 0.44f, 0.48f, new Vector2(6f, 6f));
            dict["metal"] = MakePbr("BrushedMetal", "PBR_BrushedMetal", new Color(0.20f, 0.22f, 0.25f, 1f), 0.74f, 0.54f, 0.55f, new Vector2(3f, 3f));

            // Architectural specialty finishes
            dict["brass"] = MakeSolid("PBR_SatinBrass", new Color(0.80f, 0.64f, 0.38f, 1f), 0.86f, 0.65f);
            dict["stainless"] = MakeSolid("PBR_StainlessSteel", new Color(0.76f, 0.78f, 0.80f, 1f), 0.86f, 0.64f);
            dict["quartz"] = MakeSolid("PBR_KitchenCounterQuartz", new Color(0.93f, 0.91f, 0.87f, 1f), 0.04f, 0.48f);
            dict["cabinet"] = MakeSolid("PBR_KitchenCabinetMatte", new Color(0.22f, 0.27f, 0.25f, 1f), 0.06f, 0.26f);
            dict["hpl_stall"] = MakeSolid("PBR_RestroomStallHPL", new Color(0.26f, 0.31f, 0.30f, 1f), 0.05f, 0.28f);
            dict["porcelain"] = MakeSolid("PBR_PorcelainWhite", new Color(0.96f, 0.96f, 0.95f, 1f), 0.02f, 0.78f);
            dict["felt"] = MakeSolid("PBR_AcousticFelt", new Color(0.32f, 0.37f, 0.36f, 1f), 0.00f, 0.08f);
            dict["felt_dark"] = MakeSolid("PBR_AcousticFeltDark", new Color(0.16f, 0.18f, 0.19f, 1f), 0.00f, 0.08f);
            dict["rug"] = MakeSolid("PBR_RugWeave", new Color(0.55f, 0.51f, 0.45f, 1f), 0.00f, 0.08f);
            dict["leather_stool"] = MakeSolid("PBR_StoolLeather", new Color(0.34f, 0.22f, 0.15f, 1f), 0.02f, 0.35f);
            dict["mirror"] = MakeSolid("PBR_MirrorGlass", new Color(0.80f, 0.85f, 0.88f, 1f), 0.92f, 0.94f);
            dict["mirror_halo"] = MakeSolid("PBR_WarmMirrorHalo", new Color(1f, 0.95f, 0.86f, 1f), 0f, 0.2f, new Color(1.45f, 1.28f, 1.02f, 1f));
            dict["led"] = MakeSolid("PBR_WarmLedDiffuser", new Color(1f, 0.96f, 0.89f, 1f), 0f, 0.2f, new Color(1.65f, 1.48f, 1.22f, 1f));
            dict["pendant_glow"] = MakeSolid("PBR_WarmPendantGlow", new Color(1f, 0.90f, 0.72f, 1f), 0f, 0.2f, new Color(1.9f, 1.48f, 0.92f, 1f));
            dict["screen_slide"] = MakeSolid("PBR_ScreenSlide", new Color(0.09f, 0.14f, 0.20f, 1f), 0.1f, 0.65f, new Color(0.24f, 0.38f, 0.52f, 1f));
            dict["screen_accent"] = MakeSolid("PBR_ScreenAccent", new Color(0.16f, 0.55f, 0.48f, 1f), 0.05f, 0.4f, new Color(0.22f, 0.62f, 0.52f, 1f));
            dict["frosted"] = MakeTransparent("PBR_FrostedGlassBand", new Color(0.86f, 0.89f, 0.92f, 0.32f), 0.22f);
            dict["glass_clear"] = MakeTransparent("PBR_GlassClear", new Color(0.82f, 0.88f, 0.92f, 0.16f), 0.92f);

            // Book spine colors for bookshelf storytelling
            dict["book_sage"] = MakeSolid("PBR_BookSage", new Color(0.32f, 0.46f, 0.38f, 1f), 0f, 0.2f);
            dict["book_ochre"] = MakeSolid("PBR_BookOchre", new Color(0.72f, 0.52f, 0.24f, 1f), 0f, 0.2f);
            dict["book_navy"] = MakeSolid("PBR_BookNavy", new Color(0.20f, 0.28f, 0.42f, 1f), 0f, 0.2f);
            dict["book_cream"] = MakeSolid("PBR_BookCream", new Color(0.86f, 0.82f, 0.74f, 1f), 0f, 0.2f);
            dict["book_terra"] = MakeSolid("PBR_BookTerra", new Color(0.64f, 0.32f, 0.24f, 1f), 0f, 0.2f);

            return dict;
        }

        // =====================================================================
        // 2. CLEANUP LEGACY DEFECTS & CONFLICTING SCATTERED PROPS
        // =====================================================================
        private static void CleanupLegacyAndDefects(GameObject[] previousRoots, GameObject archRoot, Dictionary<string, Material> mats)
        {
            // Delete previous overhaul & our own previous run for 100% idempotency
            foreach (var existing in previousRoots)
            {
                if (existing.name == "Floor2_PBR_DetailAndSetDressing" || existing.name == "Floor2_PBR_LightAndProbes" ||
                    existing.name == OverhaulRootName || existing.name == LightingRootName)
                    UnityEngine.Object.DestroyImmediate(existing);
            }

            // Fix dark ceiling box & low lifted corridor boxes (e.g., F2_LiftVestibule_EndReturn or any dark ceiling block below Y=4.35 in central spine)
            int fixedCeiling = 0;
            foreach (var r in archRoot.GetComponentsInChildren<MeshRenderer>())
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                string nm = r.name;
                Bounds b = r.bounds;

                // Hide any low dark ceiling box hanging inside central corridor overview sightline (Y=2.8..4.35, X in [-3.5, 3.5])
                if (nm.Contains("LiftVestibule_EndReturn") || nm.Contains("LiftVestibule_SideReturn"))
                {
                    // Ensure vestibule returns sit above Y=4.42 (flush with ceiling) and have crisp ceiling plaster, not dark box
                    r.sharedMaterial = mats["plaster"];
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    EditorUtility.SetDirty(r);
                    fixedCeiling++;
                }
                else if ((nm.IndexOf("ceiling", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          nm.IndexOf("soffit", StringComparison.OrdinalIgnoreCase) >= 0) &&
                         b.center.y > 2.75f && b.center.y < 4.30f && Mathf.Abs(b.center.x) < 3.6f && b.size.x > 1.5f && b.size.y > 0.35f &&
                         !nm.ToLowerInvariant().Contains("door") && !nm.ToLowerInvariant().Contains("portal") &&
                         !nm.ToLowerInvariant().Contains("elevator") && !nm.ToLowerInvariant().Contains("sign") &&
                         !nm.ToLowerInvariant().Contains("label") && !nm.ToLowerInvariant().Contains("hatch"))
                {
                    r.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r.gameObject);
                    EditorUtility.SetDirty(r.gameObject);
                    fixedCeiling++;
                    Debug.Log($"[Floor2Arch] Hid obstructing corridor ceiling box '{nm}' at {b.center}");
                }
            }

            // Move interview_light (RingLight) from (9, 0, -6) inside Executive Meeting Room to (10.6, 0, -5.8) inside Glass Interview Pod
            var interviewLight = GameObject.Find("F2_Station_interview_light");
            if (interviewLight != null)
            {
                interviewLight.transform.position = new Vector3(10.65f, 0f, -5.85f);
                EditorUtility.SetDirty(interviewLight.transform);
            }

            // Disable scattered lone desks/props in zones where we place structured islands, L-kitchen, WC, and Meeting Room
            var propsRoot = GameObject.Find("Floor2_HR_Props");
            if (propsRoot != null)
            {
                foreach (Transform child in propsRoot.transform)
                {
                    if (child == null) continue;
                    string n = child.name;
                    Vector3 p = child.position;

                    // Preserve all gameplay stations, NPCs, Boss, Anchors, Labels, and UpgradeTerminal!
                    if (n.StartsWith("F2_Station_") || n.StartsWith("F2_Employee_") || n.StartsWith("F2_Director") ||
                        n.StartsWith("F2_") || n.Contains("upgrade_terminal") || n.Contains("f2_hr_alisa") ||
                        n.Contains("f2_intake") || n.Contains("f2_matcha_bar") || n.Contains("f2_microwave") ||
                        n.Contains("f2_foosball") || n.Contains("f2_beanbag") || n.Contains("f2_lounge_sofa") ||
                        n.Contains("f2_low_table") || n.Contains("f2_archive_cabinet"))
                        continue;

                    // Hide old scattered single workstations in East Open-Space (X in [8, 24], Z in [-24, -10])
                    if (p.x >= 8.5f && p.x <= 24.5f && p.z >= -23.5f && p.z <= -10.5f &&
                        (n.Contains("Workstation") || n.Contains("desk") || n.Contains("Desk") || n.Contains("chair")))
                    {
                        child.gameObject.SetActive(false);
                        EditorUtility.SetDirty(child.gameObject);
                    }
                    // Hide old scattered single workstations in West Open-Space & WC footprint (X in [-24, -4], Z in [-14, -6])
                    else if (p.x >= -24.5f && p.x <= -4.5f && p.z >= -13.8f && p.z <= -6.2f &&
                             (n.Contains("Workstation") || n.Contains("desk") || n.Contains("Desk") || n.Contains("chair")))
                    {
                        child.gameObject.SetActive(false);
                        EditorUtility.SetDirty(child.gameObject);
                    }
                    // Hide old Kitchen North wall credenzas/shelves & old cafe table at (21, 13.5) so L-counter & dining tables fit cleanly
                    else if (p.x >= 14.5f && p.x <= 23.8f && p.z >= 12.2f && p.z <= 18.0f &&
                             (n.Contains("f2_credenza") || n.Contains("f2_matcha_shelf") || n.Contains("f2_matcha_set") ||
                              n.Contains("f2_cafe_table") || n.Contains("f1_ergo_chair")))
                    {
                        child.gameObject.SetActive(false);
                        EditorUtility.SetDirty(child.gameObject);
                    }
                }
            }

            // Cut flanking doorways at X = -18 in the solid walls at Z = -6 and Z = -14 (and seal old doors at X = -10 for WC isolation)
            foreach (Transform child in archRoot.transform)
            {
                Vector3 p = child.position;
                string n = child.name.ToLowerInvariant();
                // Hide old wall panels / door portals along Z=-6 and Z=-14 within X in [-24, -4] so we can rebuild clean WC + flanking doors
                if ((Mathf.Abs(p.z - (-6f)) < 0.35f || Mathf.Abs(p.z - (-14f)) < 0.35f) &&
                    p.x >= -24.2f && p.x <= -4.0f &&
                    (n.Contains("f2_wall_panel") || n.Contains("f2_door_portal")))
                {
                    child.gameObject.SetActive(false);
                    EditorUtility.SetDirty(child.gameObject);
                }
                // Hide glass window_bay on West side of corridor X=-4, Z in [-14, -6] so WC corridor wall is 100% solid opaque!
                if (Mathf.Abs(p.x - (-4f)) < 0.35f && p.z >= -13.9f && p.z <= -6.1f && n.Contains("f2_window_bay"))
                {
                    child.gameObject.SetActive(false);
                    EditorUtility.SetDirty(child.gameObject);
                }
            }
            Debug.Log($"[Floor2Arch] Cleanup complete (ceiling fixes={fixedCeiling}).");
        }

        internal static void WarnDoorwayObstructions(Scene scene)
        {
            // Same standing width and height as the F2 controller. Start just above the floor finish.
            var halfExtents = new Vector3(0.40f, 0.91f, 0.65f);
            var checkedCenters = new HashSet<Vector2>();
            Physics.SyncTransforms();

            void Check(Transform marker, Quaternion facing)
            {
                var p = marker.position;
                if (!checkedCenters.Add(new Vector2(p.x, p.z))) return;
                var center = new Vector3(p.x, 0.04f + halfExtents.y, p.z);
                foreach (var hit in Physics.OverlapBox(center, halfExtents, facing, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.gameObject.scene != scene || hit.GetComponentInParent<CharacterController>()) continue;
                    Debug.LogWarning($"[Floor2Arch] Doorway '{marker.name}' at {center}: standing passage overlaps " +
                                     AnimationUtility.CalculateTransformPath(hit.transform, null), hit);
                }
            }

            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                if (sceneRoot.name == "Floor2_HR_Architecture")
                {
                    foreach (Transform portal in sceneRoot.transform)
                        if (portal.name == "f2_door_portal" && portal.gameObject.activeInHierarchy)
                            Check(portal, portal.rotation);
                }
                else if (sceneRoot.name == OverhaulRootName)
                {
                    // These replacement partitions have no CAD portal. The header's long axis spans the opening.
                    foreach (var header in sceneRoot.GetComponentsInChildren<Transform>())
                    {
                        switch (header.name)
                        {
                            case "WC_WallEast_Header":
                            case "Meeting_EastDoorHeader":
                                Check(header, header.rotation * Quaternion.Euler(0f, 90f, 0f));
                                break;
                            case "WestOS_WallNorth_Header":
                            case "WestOS_WallSouth_Header":
                                Check(header, header.rotation);
                                break;
                        }
                    }
                }
            }
        }

        // =====================================================================
        // 3. FIX ARCHITECTURAL PBR SURFACES (NO BLURRY WOOD ON PLASTER WALLS!)
        // =====================================================================
        private static void FixArchitecturalSurfaces(GameObject archRoot, Dictionary<string, Material> mats)
        {
            int fixedCount = 0;
            foreach (var r in archRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.gameObject.activeInHierarchy || r.sharedMaterials.Length != 1) continue;
                var sm = r.sharedMaterial;
                if (sm == null) continue;
                if (sm.renderQueue >= 2900) continue; // Keep glass transparent!
                if (sm.HasProperty("baseColorTexture") && sm.GetTexture("baseColorTexture")) continue; // Preserve textured CAD joinery.

                string nm = r.name.ToLowerInvariant();
                string pn = r.transform.parent != null ? r.transform.parent.name.ToLowerInvariant() : "";
                string combined = nm + " " + pn;

                if (combined.Contains("glass") || combined.Contains("window") || combined.Contains("light") ||
                    combined.Contains("elevator") || combined.Contains("skyline") || combined.Contains("moss") ||
                    combined.Contains("hatch_lid") || combined.Contains("sign") || combined.Contains("bench"))
                    continue;

                Material target = null;
                if (combined.Contains("ceiling")) target = mats["ceiling"];
                else if (combined.Contains("oak_slat")) target = mats["walnut"];
                else if (combined.Contains("wall_panel")) target = mats["plaster"]; // CRITICAL FIX: plaster, NOT giant walnut rings!
                else if (combined.Contains("floor_field") || combined.Contains("floor_tile")) target = mats["tile"];
                else if (combined.Contains("oak_floor") || combined.Contains("arena_oak")) target = mats["walnut"];
                else if (combined.Contains("door_portal") && sm.name.ToLowerInvariant().Contains("walnut")) target = mats["plaster"];

                if (target != null && r.sharedMaterial != target)
                {
                    r.sharedMaterial = target;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    EditorUtility.SetDirty(r);
                    fixedCount++;
                }
            }

            Debug.Log($"[Floor2Arch] Fixed {fixedCount} architectural surface materials (crisp plaster walls + 6x4 walnut grain).");
        }

        // =====================================================================
        // 4. CENTRAL SPINE POLISH (FLUSH LEDS + CLEAN BASEBOARDS, ZERO DOORWAY BLOCKS)
        // =====================================================================
        private static void BuildCentralSpinePolish(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_00_CentralSpine").transform;
            zone.SetParent(parent, false);

            // Flush recessed architectural linear LEDs at Y = 4.35 (flush with 4.40m ceiling — ZERO hanging box!)
            for (int i = 0; i < 6; i++)
            {
                float lz = -4.0f + i * 4.0f;
                CreateBox(zone, $"SpineFlushHousing_{i}", new Vector3(0f, 4.37f, lz), new Vector3(2.4f, 0.04f, 0.16f), mats["metal"], false);
                CreateBox(zone, $"SpineFlushLed_{i}", new Vector3(0f, 4.345f, lz), new Vector3(2.28f, 0.018f, 0.10f), mats["led"], false);
            }

            ApplyCorridorSkirting(zone, mats["metal"], mats["brass"]);

            // Frosted privacy bands STRICTLY on solid glass panes (NEVER crossing doorways!)
            // East Meeting Room corridor glass X = +3.94 (door at Z = -3.0, width 2.5m -> clear Z in [-4.4, -1.6])
            CreateBox(zone, "Frosted_EastMeeting_S", new Vector3(3.94f, 1.20f, -7.1f), new Vector3(0.02f, 0.36f, 4.6f), mats["frosted"], false);
            CreateBox(zone, "Frosted_EastMeeting_N", new Vector3(3.94f, 1.20f, 0.1f), new Vector3(0.02f, 0.36f, 2.8f), mats["frosted"], false);
            // East Lounge corridor glass X = +3.94 (door at Z = 9.0 -> clear Z in [7.6, 10.4])
            CreateBox(zone, "Frosted_EastLounge_S", new Vector3(3.94f, 1.20f, 4.8f), new Vector3(0.02f, 0.36f, 4.8f), mats["frosted"], false);
            CreateBox(zone, "Frosted_EastLounge_N", new Vector3(3.94f, 1.20f, 14.0f), new Vector3(0.02f, 0.36f, 6.4f), mats["frosted"], false);
            // West Reception & Archive corridor glass X = -3.94 (doors at Z = 10.0 and Z = -1.0)
            CreateBox(zone, "Frosted_WestRecep_N", new Vector3(-3.94f, 1.20f, 14.4f), new Vector3(0.02f, 0.36f, 5.4f), mats["frosted"], false);
            CreateBox(zone, "Frosted_WestRecep_S", new Vector3(-3.94f, 1.20f, 6.2f), new Vector3(0.02f, 0.36f, 4.2f), mats["frosted"], false);
            CreateBox(zone, "Frosted_WestArch_S", new Vector3(-3.94f, 1.20f, -4.1f), new Vector3(0.02f, 0.36f, 3.0f), mats["frosted"], false);

            // Clean corridor wayfinding signs
            AddSign(zone, "Sign_Corridor_Reception", "РЕСЕПШЕН / HR-ИНТЕЙК", new Vector3(-3.88f, 3.35f, 10.0f), 270f, 2.2f, 0.24f, SignSurface, SignInk);
            AddSign(zone, "Sign_Corridor_Lounge", "ЛАУНЖ И КУХНЯ", new Vector3(3.88f, 3.35f, 9.0f), 90f, 2.0f, 0.24f, SignSurface, SignInk);
            AddSign(zone, "Sign_Corridor_Meeting", "ПЕРЕГОВОРНАЯ «ПРОД»", new Vector3(3.88f, 3.35f, -3.0f), 90f, 2.5f, 0.24f, SignSurface, SignInk);
            AddSign(zone, "Sign_Corridor_WC", "WC / САНУЗЕЛ", new Vector3(-3.88f, 2.85f, -10.0f), 270f, 1.55f, 0.24f, DarkSignSurface, DarkSignInk);
        }

        internal static void ApplyCorridorSkirting(Transform zone, Material brushedMetal, Material satinBrass)
        {
            void FitPart(string name, Vector3 position, Vector3 scale, float roll, Material material)
            {
                var part = zone.Find(name);
                if (!part)
                    part = CreateBox(zone, name, position, scale, material, false).transform;
                part.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 0f, roll));
                part.localScale = scale;
                part.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            void FitRun(string name, float side, float start, float end)
            {
                // Folded sheet panels stand just proud of the glazing shoes. Leave a toe shadow
                // and 4 mm butt joints so the brushed grain reads at sheet scale, not wall scale.
                const float joint = 0.004f;
                float length = end - start;
                int count = Mathf.CeilToInt(length / (2.4f + joint));
                float pitch = length / count;
                for (int i = 0; i < count; i++)
                {
                    string panel = i == 0 ? name : $"{name}_Sheet_{i}";
                    FitPart(panel, new Vector3(side * 3.901f, 0.080f, start + (i + 0.5f) * pitch),
                        new Vector3(0.036f, 0.132f, pitch - joint), -side * 3f, brushedMetal);
                }

                // A folded satin cap catches overhead light on its return rather than
                // presenting a wide gold stripe to the player.
                FitPart(name + "_Brass", new Vector3(side * 3.906f, 0.148f, (start + end) * 0.5f),
                    new Vector3(0.042f, 0.005f, length), side * 8f, satinBrass);
            }

            // End each run before its door jamb; keep the glazing and WC thresholds clear.
            FitRun("SpineBase_W1", -1f, 11.4f, 17.8f);
            FitRun("SpineBase_W2", -1f, 0.4f, 8.6f);
            FitRun("SpineBase_W3", -1f, -8.6f, -2.4f);
            FitRun("SpineBase_W4", -1f, -13.8f, -11.4f);
            FitRun("SpineBase_E1", 1f, 10.4f, 17.8f);
            FitRun("SpineBase_E2", 1f, -1.6f, 7.6f);
            FitRun("SpineBase_E3", 1f, -9.8f, -4.4f);
        }

        // =====================================================================
        // 5. ZONE A: FULL KITCHEN / COFFEE POINT (X in [14, 24], Z in [9.5, 18])
        // =====================================================================
        private static void BuildKitchenZone(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_01_KitchenCoffeePoint").transform;
            zone.SetParent(parent, false);

            // Dedicated porcelain kitchen floor slab (visual zone boundary!)
            CreateBox(zone, "Kitchen_FloorTile", new Vector3(19.0f, 0.012f, 13.75f), new Vector3(10.0f, 0.024f, 8.5f), mats["kitchen_tile"], false);

            // Acoustic walnut slat half-divider at X = 14.0, Z in [12.8, 17.9] (leaving 3.2m pass-through at Z in [9.6, 12.8])
            CreateBox(zone, "Kitchen_DividerTopRail", new Vector3(14.0f, 3.25f, 15.35f), new Vector3(0.10f, 0.08f, 5.1f), mats["metal"], false);
            CreateBox(zone, "Kitchen_DividerBotRail", new Vector3(14.0f, 0.04f, 15.35f), new Vector3(0.10f, 0.08f, 5.1f), mats["metal"], true);
            for (float sz = 13.0f; sz <= 17.75f; sz += 0.18f)
            {
                CreateBox(zone, $"Kitchen_Slat_{sz:F2}", new Vector3(14.0f, 1.65f, sz), new Vector3(0.045f, 3.16f, 0.06f), mats["walnut"], false);
            }
            // Collider on slat wall
            CreateBox(zone, "Kitchen_SlatCollider", new Vector3(14.0f, 1.5f, 15.35f), new Vector3(0.12f, 3.0f, 5.0f), mats["metal"], true, visible: false);

            // Zone sign over Kitchen entry pass-through
            AddSign(zone, "Sign_Kitchen_Entry", "КУХНЯ / КОФЕ-ПОИНТ", new Vector3(14.02f, 3.45f, 11.2f), 90f, 2.3f, 0.25f, SignSurface, SignInk);
            AddSign(zone, "Sign_Kitchen_Back", "КУХНЯ / КОФЕ-ПОИНТ", new Vector3(19.2f, 3.05f, 17.80f), 0f, 2.4f, 0.24f, DarkSignSurface, DarkSignInk);

            // --- L-SHAPED KITCHEN COUNTER ---
            // 1) North Counter Run: X = 15.9..23.6, Z = 17.35 (depth 0.70m)
            CreateBox(zone, "Kitchen_BaseNorth", new Vector3(19.75f, 0.44f, 17.35f), new Vector3(7.7f, 0.88f, 0.68f), mats["cabinet"], true);
            CreateBox(zone, "Kitchen_KickNorth", new Vector3(19.75f, 0.05f, 17.04f), new Vector3(7.7f, 0.10f, 0.08f), mats["metal"], false);
            CreateBox(zone, "Kitchen_QuartzNorth", new Vector3(19.75f, 0.905f, 17.33f), new Vector3(7.76f, 0.05f, 0.74f), mats["quartz"], true);
            CreateBox(zone, "Kitchen_BacksplashNorth", new Vector3(19.75f, 1.32f, 17.76f), new Vector3(7.7f, 0.78f, 0.04f), mats["ceramic_wc"], false);
            // Cabinet door reveals (brass handles)
            for (int i = 0; i < 8; i++)
            {
                float hx = 16.35f + i * 0.95f;
                CreateBox(zone, $"Kitchen_CabHandleN_{i}", new Vector3(hx, 0.76f, 16.99f), new Vector3(0.18f, 0.018f, 0.025f), mats["brass"], false);
            }

            // 2) East Counter Run: X = 23.35, Z = 10.6..17.0 (depth 0.70m)
            CreateBox(zone, "Kitchen_BaseEast", new Vector3(23.35f, 0.44f, 13.8f), new Vector3(0.68f, 0.88f, 6.4f), mats["cabinet"], true);
            CreateBox(zone, "Kitchen_QuartzEast", new Vector3(23.33f, 0.905f, 13.8f), new Vector3(0.74f, 0.05f, 6.46f), mats["quartz"], true);
            CreateBox(zone, "Kitchen_BacksplashEast", new Vector3(23.72f, 1.32f, 13.8f), new Vector3(0.04f, 0.78f, 6.4f), mats["ceramic_wc"], false);
            for (int i = 0; i < 6; i++)
            {
                float hz = 11.2f + i * 1.0f;
                CreateBox(zone, $"Kitchen_CabHandleE_{i}", new Vector3(22.99f, 0.76f, hz), new Vector3(0.025f, 0.018f, 0.18f), mats["brass"], false);
            }

            // 3) Upper Cabinets along North Wall (Y = 1.72..2.50) + Warm Under-Cabinet LED Strip
            CreateBox(zone, "Kitchen_UpperCabs", new Vector3(19.8f, 2.12f, 17.56f), new Vector3(7.4f, 0.78f, 0.38f), mats["cabinet"], false);
            CreateBox(zone, "Kitchen_UpperTrim", new Vector3(19.8f, 1.74f, 17.36f), new Vector3(7.4f, 0.02f, 0.02f), mats["brass"], false);
            CreateBox(zone, "Kitchen_UnderCabLed", new Vector3(19.8f, 1.72f, 17.52f), new Vector3(7.0f, 0.015f, 0.06f), mats["led"], false);
            // Open walnut display shelf on East wall above espresso bar
            CreateBox(zone, "Kitchen_EastShelf1", new Vector3(23.54f, 1.75f, 13.8f), new Vector3(0.32f, 0.035f, 4.4f), mats["walnut"], false);
            CreateBox(zone, "Kitchen_EastShelf2", new Vector3(23.54f, 2.18f, 13.8f), new Vector3(0.32f, 0.035f, 4.4f), mats["walnut"], false);

            // 4) Undermount Stainless Sink & Gooseneck Faucet at (19.6, 0.93, 17.33)
            CreateBox(zone, "Kitchen_SinkRim", new Vector3(19.6f, 0.932f, 17.33f), new Vector3(0.76f, 0.012f, 0.48f), mats["stainless"], false);
            CreateBox(zone, "Kitchen_SinkBasin", new Vector3(19.6f, 0.922f, 17.33f), new Vector3(0.68f, 0.02f, 0.40f), mats["metal"], false);
            CreateCylinder(zone, "Kitchen_FaucetBase", new Vector3(19.6f, 1.06f, 17.60f), new Vector3(0.035f, 0.14f, 0.035f), mats["stainless"]);
            CreateBox(zone, "Kitchen_FaucetNeck", new Vector3(19.6f, 1.20f, 17.48f), new Vector3(0.024f, 0.024f, 0.24f), mats["stainless"], false);
            CreateCylinder(zone, "Kitchen_FaucetSpout", new Vector3(19.6f, 1.15f, 17.37f), new Vector3(0.022f, 0.05f, 0.022f), mats["stainless"]);
            CreateCylinder(zone, "Kitchen_SoapDispenser", new Vector3(20.12f, 0.99f, 17.52f), new Vector3(0.06f, 0.07f, 0.06f), mats["brass"]);

            // 5) Full-Size Stainless Double-Door Fridge at (15.1, 0, 17.32)
            CreateBox(zone, "Kitchen_FridgeBody", new Vector3(15.1f, 1.04f, 17.32f), new Vector3(0.96f, 2.08f, 0.78f), mats["stainless"], true);
            CreateBox(zone, "Kitchen_FridgeSplitV", new Vector3(15.1f, 1.36f, 16.925f), new Vector3(0.015f, 1.35f, 0.015f), mats["metal"], false);
            CreateBox(zone, "Kitchen_FridgeSplitH", new Vector3(15.1f, 0.68f, 16.925f), new Vector3(0.95f, 0.015f, 0.015f), mats["metal"], false);
            CreateBox(zone, "Kitchen_FridgeHandleL", new Vector3(15.02f, 1.38f, 16.89f), new Vector3(0.022f, 0.56f, 0.04f), mats["metal"], false);
            CreateBox(zone, "Kitchen_FridgeHandleR", new Vector3(15.18f, 1.38f, 16.89f), new Vector3(0.022f, 0.56f, 0.04f), mats["metal"], false);
            CreateBox(zone, "Kitchen_FridgeDispenser", new Vector3(14.82f, 1.35f, 16.92f), new Vector3(0.20f, 0.28f, 0.03f), mats["metal"], false);

            // 6) Coffee Machine, Water Cooler, Trash Bin on East Counter (clean countertop silhouette — no double-cabinet!)
            SpawnGlb(zone, "Assets/Models/Environment/prop_coffee_automatic_countertop.glb", "Kitchen_EspressoAuto", new Vector3(23.28f, 0.93f, 15.2f), -90f, 1.05f, groundY: 0.93f);
            SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_matcha_set.glb", "Kitchen_EastCounterMatcha", new Vector3(23.28f, 0.93f, 13.4f), -90f, 0.95f, groundY: 0.93f);
            SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_matcha_set.glb", "Kitchen_CounterMatcha", new Vector3(17.5f, 0.93f, 17.30f), 0f, 0.95f, groundY: 0.93f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_water_cooler.glb", "Kitchen_WaterCooler", new Vector3(23.25f, 0f, 9.9f), -90f, 1.0f, groundY: 0f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_trash_bin.glb", "Kitchen_TrashBin", new Vector3(15.85f, 0f, 17.15f), 0f, 1.0f, groundY: 0f);

            // Stacked ceramic mugs on East shelf
            for (int m = 0; m < 6; m++)
            {
                CreateCylinder(zone, $"Kitchen_Mug_{m}", new Vector3(23.48f, 1.82f, 12.2f + m * 0.22f), new Vector3(0.075f, 0.055f, 0.075f), m % 2 == 0 ? mats["porcelain"] : mats["cabinet"]);
            }

            // --- CENTRAL BAR ISLAND ENHANCEMENT + 4 BAR STOOLS + 3 WARM PENDANTS ---
            // Preserves existing f2_matcha_bar at (18, 0, 11) and f2_microwave at (17, 1.06, 10.9)!
            // Add sleek overhanging quartz breakfast ledge flush with bar length along North edge (Z = 11.42)
            CreateBox(zone, "Kitchen_BarOverhangTop", new Vector3(18.0f, 1.045f, 11.44f), new Vector3(3.18f, 0.045f, 0.36f), mats["quartz"], true);

            // 4 Modern Bar Stools along Z = 12.02
            float[] stoolXs = { 16.65f, 17.55f, 18.45f, 19.35f };
            float[] stoolYaws = { 12f, -8f, 6f, -15f };
            for (int i = 0; i < stoolXs.Length; i++)
            {
                BuildBarStool(zone, $"Kitchen_BarStool_{i}", new Vector3(stoolXs[i], 0f, 12.02f), stoolYaws[i], mats);
            }

            // 3 Warm 2800K Hanging Pendant Lights over bar island (ceiling Y = 4.40 -> shade Y = 2.68)
            foreach (float px in new[] { 16.8f, 18.0f, 19.2f })
            {
                BuildHangingPendant(zone, $"Kitchen_Pendant_{px:F1}", new Vector3(px, 2.68f, 11.2f), 4.40f, mats);
            }

            // --- 2 CAFÉ DINING TABLES + CHAIRS ---
            Vector3[] tablePos = { new Vector3(16.3f, 0f, 14.55f), new Vector3(20.4f, 0f, 14.55f) };
            for (int t = 0; t < tablePos.Length; t++)
            {
                Vector3 tp = tablePos[t];
                SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_cafe_table.glb", $"Kitchen_DiningTable_{t}", tp, 0f, 1.05f, groundY: 0f, addCollider: true);
                SpawnGlb(zone, "Assets/Models/Environment/prop_reception_chair.glb", $"Kitchen_Chair_{t}_W", tp + new Vector3(-0.82f, 0f, 0f), 90f, 0.92f, groundY: 0f, addCollider: true);
                SpawnGlb(zone, "Assets/Models/Environment/prop_reception_chair.glb", $"Kitchen_Chair_{t}_E", tp + new Vector3(0.82f, 0f, 0f), -90f, 0.92f, groundY: 0f, addCollider: true);
                SpawnGlb(zone, "Assets/Models/Environment/prop_reception_chair.glb", $"Kitchen_Chair_{t}_N", tp + new Vector3(0f, 0f, 0.82f), 180f, 0.92f, groundY: 0f);
                if (t == 0)
                    SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_matcha_set.glb", "Kitchen_TableMatcha", tp + new Vector3(0.08f, 0.76f, -0.05f), 25f, 0.8f, groundY: 0.76f);
                else
                    SpawnGlb(zone, "Assets/Models/Environment/prop_pizza_stack.glb", "Kitchen_TablePizza", tp + new Vector3(-0.05f, 0.76f, 0.04f), 18f, 0.85f, groundY: 0.76f);
            }
        }

        // =====================================================================
        // 6. ZONE B: ISOLATED RESTROOM / WC BLOCK (X in [-12, -4], Z in [-14, -6])
        // =====================================================================
        private static void BuildRestroomBlock(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_02_RestroomWC").transform;
            zone.SetParent(parent, false);

            // Ceramic porcelain tiled floor (8m x 8m)
            CreateBox(zone, "WC_FloorTile", new Vector3(-8.0f, 0.014f, -10.0f), new Vector3(8.0f, 0.028f, 8.0f), mats["ceramic_wc"], false);

            // 4 SOLID FULL-HEIGHT TILED WALLS (H = 4.40m)
            // West wall X = -12.0 (separating WC from West Open-Space)
            CreateBox(zone, "WC_WallWest", new Vector3(-12.0f, 2.20f, -10.0f), new Vector3(0.18f, 4.40f, 8.0f), mats["ceramic_wc"], true);
            // North wall Z = -6.0 (solid, sealing from Archive)
            CreateBox(zone, "WC_WallNorth", new Vector3(-8.0f, 2.20f, -6.0f), new Vector3(8.0f, 4.40f, 0.18f), mats["ceramic_wc"], true);
            // South wall Z = -14.0 (solid, sealing from VIP)
            CreateBox(zone, "WC_WallSouth", new Vector3(-8.0f, 2.20f, -14.0f), new Vector3(8.0f, 4.40f, 0.18f), mats["ceramic_wc"], true);

            // East Corridor Wall X = -4.0 with 1.4m doorway at Z = -10.0 (Z in [-10.7, -9.3] open)
            CreateBox(zone, "WC_WallEast_S", new Vector3(-4.0f, 2.20f, -12.35f), new Vector3(0.18f, 4.40f, 3.30f), mats["plaster"], true);
            CreateBox(zone, "WC_WallEast_N", new Vector3(-4.0f, 2.20f, -7.65f), new Vector3(0.18f, 4.40f, 3.30f), mats["plaster"], true);
            CreateBox(zone, "WC_WallEast_Header", new Vector3(-4.0f, 3.45f, -10.0f), new Vector3(0.18f, 1.90f, 1.45f), mats["plaster"], true);
            // Interior tile lining on East wall
            CreateBox(zone, "WC_WallEastTile_S", new Vector3(-4.10f, 2.20f, -12.35f), new Vector3(0.02f, 4.40f, 3.28f), mats["ceramic_wc"], false);
            CreateBox(zone, "WC_WallEastTile_N", new Vector3(-4.10f, 2.20f, -7.65f), new Vector3(0.02f, 4.40f, 3.28f), mats["ceramic_wc"], false);
            // Dark graphite doorframe around WC entrance
            CreateBox(zone, "WC_DoorFrame_L", new Vector3(-4.0f, 1.25f, -10.72f), new Vector3(0.22f, 2.50f, 0.08f), mats["metal"], false);
            CreateBox(zone, "WC_DoorFrame_R", new Vector3(-4.0f, 1.25f, -9.28f), new Vector3(0.22f, 2.50f, 0.08f), mats["metal"], false);
            CreateBox(zone, "WC_DoorFrame_Top", new Vector3(-4.0f, 2.52f, -10.0f), new Vector3(0.22f, 0.08f, 1.52f), mats["metal"], false);

            // Internal L-Shaped Privacy Vestibule Baffle Wall at X = -5.65, Z in [-11.8, -8.8]
            CreateBox(zone, "WC_PrivacyBaffle", new Vector3(-5.65f, 1.65f, -10.3f), new Vector3(0.14f, 3.30f, 2.90f), mats["ceramic_wc"], true);
            CreateBox(zone, "WC_PrivacyBaffleTrim", new Vector3(-5.65f, 3.31f, -10.3f), new Vector3(0.16f, 0.04f, 2.94f), mats["metal"], false);

            // Interior WC sign
            AddSign(zone, "Sign_WC_Inside", "САНУЗЕЛ / WC", new Vector3(-5.74f, 2.35f, -10.3f), 90f, 1.2f, 0.20f, DarkSignSurface, DarkSignInk);

            // --- 3 PARTITION STALLS WITH DOORS ALONG WEST WALL (X in [-11.9, -9.85]) ---
            float[] stallDivZ = { -13.65f, -12.15f, -10.65f, -9.15f };
            // Continuous brushed aluminum top headrail
            CreateBox(zone, "WC_StallHeadrail", new Vector3(-9.85f, 2.18f, -11.40f), new Vector3(0.06f, 0.06f, 4.56f), mats["stainless"], false);

            for (int i = 0; i < stallDivZ.Length; i++)
            {
                // Side partition panel (Y = 0.16..2.15, raised on stainless pedestals)
                CreateBox(zone, $"WC_StallDivider_{i}", new Vector3(-10.88f, 1.16f, stallDivZ[i]), new Vector3(2.04f, 1.98f, 0.045f), mats["hpl_stall"], true);
                CreateCylinder(zone, $"WC_StallLeg_{i}", new Vector3(-9.95f, 0.08f, stallDivZ[i]), new Vector3(0.04f, 0.08f, 0.04f), mats["stainless"]);
            }

            // 3 Stall front pilasters, doors (stall #1 slightly ajar for realism!), and porcelain toilets
            for (int s = 0; s < 3; s++)
            {
                // Front pilasters
                CreateBox(zone, $"WC_Pilaster_{s}_A", new Vector3(-9.85f, 1.16f, stallDivZ[s] + 0.14f), new Vector3(0.05f, 1.98f, 0.24f), mats["hpl_stall"], true);
                CreateBox(zone, $"WC_Pilaster_{s}_B", new Vector3(-9.85f, 1.16f, stallDivZ[s + 1] - 0.14f), new Vector3(0.05f, 1.98f, 0.24f), mats["hpl_stall"], true);

                // Hinged stall door
                var doorPivot = new GameObject($"WC_StallDoorPivot_{s}").transform;
                doorPivot.SetParent(zone, false);
                doorPivot.position = new Vector3(-9.85f, 0f, stallDivZ[s] + 0.26f);
                doorPivot.rotation = Quaternion.Euler(0f, s == 1 ? -22f : 0f, 0f); // Middle stall slightly ajar!
                CreateBox(doorPivot, $"WC_StallDoor_{s}", new Vector3(0f, 1.16f, 0.515f), new Vector3(0.04f, 1.94f, 0.99f), mats["hpl_stall"], true);
            }

            Floor2StanleyBakeOverhaul.RebuildRestroomStalls(zone);

            // --- STONE VANITY COUNTER + 2 SINKS + 2 GLOWING BACKLIT MIRRORS + HAND DRYER (North wall Z = -6.1) ---
            CreateBox(zone, "WC_VanityCounter", new Vector3(-8.7f, 0.84f, -6.42f), new Vector3(4.2f, 0.10f, 0.64f), mats["quartz"], true);
            CreateBox(zone, "WC_VanityApron", new Vector3(-8.7f, 0.68f, -6.38f), new Vector3(4.12f, 0.22f, 0.56f), mats["walnut"], false);

            foreach (float sx in new[] { -9.75f, -7.65f })
            {
                // Porcelain basin & brushed faucet
                CreateCylinder(zone, $"WC_SinkBasin_{sx:F1}", new Vector3(sx, 0.895f, -6.40f), new Vector3(0.52f, 0.04f, 0.42f), mats["porcelain"]);
                CreateCylinder(zone, $"WC_SinkInner_{sx:F1}", new Vector3(sx, 0.91f, -6.40f), new Vector3(0.44f, 0.02f, 0.34f), mats["metal"]);
                CreateCylinder(zone, $"WC_FaucetStem_{sx:F1}", new Vector3(sx, 0.97f, -6.18f), new Vector3(0.032f, 0.09f, 0.032f), mats["stainless"]);
                CreateBox(zone, $"WC_FaucetSpout_{sx:F1}", new Vector3(sx, 1.05f, -6.26f), new Vector3(0.024f, 0.022f, 0.16f), mats["stainless"], false);
                CreateCylinder(zone, $"WC_Soap_{sx:F1}", new Vector3(sx + 0.34f, 0.95f, -6.22f), new Vector3(0.06f, 0.06f, 0.06f), mats["brass"]);

                // Large Backlit Mirror with Warm 3200K LED Halo!
                CreateBox(zone, $"WC_MirrorHalo_{sx:F1}", new Vector3(sx, 1.72f, -6.11f), new Vector3(1.12f, 1.32f, 0.02f), mats["mirror_halo"], false);
                CreateBox(zone, $"WC_MirrorFrame_{sx:F1}", new Vector3(sx, 1.72f, -6.13f), new Vector3(1.04f, 1.24f, 0.03f), mats["metal"], false);
                CreateBox(zone, $"WC_MirrorGlass_{sx:F1}", new Vector3(sx, 1.72f, -6.15f), new Vector3(0.98f, 1.18f, 0.015f), mats["mirror"], false);
            }

            // Wall-mounted Brushed Steel Hand Dryer + Trash Bin
            CreateBox(zone, "WC_HandDryer", new Vector3(-6.18f, 1.24f, -6.18f), new Vector3(0.28f, 0.34f, 0.18f), mats["stainless"], false);
            CreateBox(zone, "WC_HandDryerNozzle", new Vector3(-6.18f, 1.08f, -6.20f), new Vector3(0.14f, 0.04f, 0.08f), mats["metal"], false);
            SpawnGlb(zone, "Assets/Models/Environment/prop_trash_bin.glb", "WC_TrashBin", new Vector3(-6.18f, 0f, -6.38f), 0f, 0.95f, groundY: 0f);
            Floor2StanleyBakeOverhaul.ApplyVanityFinishes(zone);
        }

        // =====================================================================
        // The lathe runs from the underside up the outside and back down the inside.
        // Each section is (X radius, Z radius, height); a closed profile has a real opening.
        private static Mesh CeramicProfile(string name, float power, bool closed,
            params (float x, float z, float y)[] profile)
        {
            const int sides = 64;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float Shape(float n) => Mathf.Abs(n) < 0.00001f ? 0f : Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), power);
            foreach (var ring in profile)
            {
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2f * Mathf.PI * i / sides;
                    vertices.Add(new Vector3(ring.x * Shape(Mathf.Cos(angle)), ring.y, ring.z * Shape(Mathf.Sin(angle))));
                }
            }
            void Triangle(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
            int rows = closed ? profile.Length : profile.Length - 1;
            for (int r = 0; r < rows; r++)
            {
                int next = (r + 1) % profile.Length;
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Triangle(r * sides + i, next * sides + i, r * sides + j);
                    Triangle(r * sides + j, next * sides + i, next * sides + j);
                }
            }
            if (!closed)
            {
                int bottom = vertices.Count, top = bottom + 1, last = (profile.Length - 1) * sides;
                vertices.Add(Vector3.up * profile[0].y);
                vertices.Add(Vector3.up * profile[profile.Length - 1].y);
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Triangle(bottom, i, j);
                    Triangle(top, last + j, last + i);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // Use the surface unwrap for the brushed finish too, including the flat escutcheon faces.
            if (!Unwrapping.GenerateSecondaryUVSet(mesh))
                throw new InvalidOperationException($"Could not unwrap restroom mesh: {name}");
            mesh.uv = mesh.uv2;
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Material StallTileMaterial(Shader lit)
        {
            // A 300 x 300 mm repeat contains two offset courses of glazed 300 x 150 mm tiles.
            const int n = 256;
            var texture = new Texture2D(n, n, TextureFormat.RGB24, true)
            {
                name = "WC kiln glaze and mortar", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int u = (x + (y < n / 2 ? 0 : n / 2)) % n, v = y % (n / 2);
                int edge = Mathf.Min(Mathf.Min(u, n - 1 - u), Mathf.Min(v, n / 2 - 1 - v));
                float glaze = 0.98f + 0.025f * Mathf.PerlinNoise(u * 0.045f, v * 0.05f);
                Color face = new Color(0.82f, 0.86f, 0.83f) * glaze;
                pixels[y * n + x] = Color.Lerp(new Color(0.55f, 0.59f, 0.56f), face, Mathf.Clamp01(edge * 0.55f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            var tile = new Material(lit) { name = "WC celadon glazed subway tile" };
            tile.SetTexture("_BaseMap", texture);
            tile.SetFloat("_Smoothness", 0.61f);
            tile.SetTextureScale("_BaseMap", new Vector2(2.04f / 0.30f, 1.98f / 0.30f));
            return tile;
        }

        internal static void ApplyRestroomStallVisuals(Transform zone)
        {
            // Own only our decorative children. Keep gameplay objects, colliders and references in place.
            Transform Group(Transform parent, string name)
            {
                var existing = parent.Find(name);
                if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);
                var group = new GameObject(name).transform;
                group.SetParent(parent, false);
                return group;
            }
            var details = Group(zone, "WC_StallFinish");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) throw new InvalidOperationException("Restroom fixtures require URP/Lit.");
            Material Finish(string name, Color color, float smoothness, float metallic = 0f)
            {
                var mat = new Material(lit) { name = name };
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", metallic);
                return mat;
            }
            var china = Finish("WC vitreous china", new Color(0.95f, 0.96f, 0.94f), 0.86f);
            var seat = Finish("WC warm white seat", new Color(0.88f, 0.90f, 0.87f), 0.65f);
            var stainless = Finish("WC satin stainless", new Color(0.77f, 0.79f, 0.80f), 0.56f, 0.88f);
            stainless.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Textures/PBR_2026/BrushedMetal/BrushedMetal_NormalGL.jpg"));
            stainless.SetFloat("_BumpScale", 0.12f);
            stainless.EnableKeyword("_NORMALMAP");
            var anodized = Finish("WC clear anodized aluminium", new Color(0.65f, 0.70f, 0.72f), 0.40f, 0.76f);
            var chrome = Finish("WC polished chrome", new Color(0.80f, 0.83f, 0.85f), 0.9f, 0.95f);
            var graphite = Finish("WC gasket", new Color(0.16f, 0.18f, 0.17f), 0.24f);
            var green = Finish("WC vacant enamel", new Color(0.14f, 0.56f, 0.38f), 0.59f);
            var red = Finish("WC occupied enamel", new Color(0.75f, 0.16f, 0.12f), 0.59f);
            var paper = Finish("WC soft paper", new Color(0.93f, 0.91f, 0.83f), 0.15f);
            var tile = StallTileMaterial(lit);

            var pedestal = CeramicProfile("WC tapered pedestal", 0.84f, false,
                (0.214f,0.139f,0f),(0.229f,0.151f,0.008f),(0.231f,0.152f,0.020f),
                (0.209f,0.14f,0.046f),(0.168f,0.106f,0.15f),(0.16f,0.107f,0.20f),(0.19f,0.13f,0.255f));
            var shroud = CeramicProfile("WC back-to-wall service shroud", 0.52f, false,
                (0.162f,0.118f,0f),(0.169f,0.124f,0.012f),(0.158f,0.112f,0.051f),
                (0.146f,0.108f,0.29f),(0.148f,0.147f,0.393f),(0.146f,0.169f,0.426f),(0.14f,0.165f,0.436f));
            var bowl = CeramicProfile("WC rolled rim and washdown basin", 0.91f, false,
                (0.15f,0.104f,-0.208f),(0.184f,0.128f,-0.192f),(0.220f,0.153f,-0.165f),
                (0.255f,0.18f,-0.122f),(0.28f,0.201f,-0.061f),(0.286f,0.207f,-0.014f),
                (0.285f,0.206f,0.003f),(0.279f,0.200f,0.013f),(0.261f,0.181f,0.017f),
                (0.243f,0.162f,0.013f),(0.235f,0.157f,0.002f),(0.222f,0.151f,-0.032f),
                (0.169f,0.117f,-0.084f),(0.138f,0.098f,-0.107f),(0.074f,0.056f,-0.14f),
                (0.041f,0.035f,-0.15f),(0.032f,0.026f,-0.162f));
            var seatRing = CeramicProfile("WC shaped seat ring", 0.90f, true,
                (0.267f,0.191f,0f),(0.280f,0.199f,0.006f),(0.280f,0.199f,0.018f),
                (0.269f,0.188f,0.028f),(0.242f,0.157f,0.032f),(0.216f,0.135f,0.026f),
                (0.211f,0.131f,0.017f),(0.213f,0.133f,0.006f),(0.226f,0.145f,0f));
            var lid = CeramicProfile("WC domed upright cover", 0.84f, false,
                (0.206f,0.167f,-0.008f),(0.246f,0.192f,-0.006f),(0.254f,0.197f,-0.001f),
                (0.255f,0.198f,0.009f),(0.248f,0.194f,0.016f),(0.220f,0.172f,0.022f),(0.15f,0.11f,0.026f));
            var tank = CeramicProfile("WC soft corner cistern", 0.37f, false,
                (0.087f,0.16f,0f),(0.103f,0.184f,0.012f),(0.112f,0.192f,0.044f),
                (0.123f,0.210f,0.355f),(0.122f,0.209f,0.386f),(0.117f,0.202f,0.397f));
            var tankCap = CeramicProfile("WC cistern lid with recessed socket", 0.37f, false,
                (0.118f,0.204f,0f),(0.124f,0.213f,0.005f),(0.126f,0.215f,0.014f),
                (0.123f,0.211f,0.026f),(0.114f,0.202f,0.031f),(0.032f,0.050f,0.033f),
                (0.027f,0.045f,0.030f),(0.026f,0.044f,0.012f));
            var collar = CeramicProfile("WC flush bezel", 0.37f, true,
                (0.030f,0.048f,-0.006f),(0.031f,0.049f,0.001f),(0.029f,0.047f,0.003f),
                (0.024f,0.041f,0.002f),(0.023f,0.040f,-0.006f));
            // Reusable unit forms for the hinge barrels, fittings and moulded button keys.
            var pin = CeramicProfile("WC turned metal fitting", 1f, false,
                (0.43f,0.43f,-0.5f),(0.485f,0.485f,-0.482f),(0.5f,0.5f,-0.45f),
                (0.5f,0.5f,0.45f),(0.485f,0.485f,0.482f),(0.43f,0.43f,0.5f));
            var key = CeramicProfile("WC radiused key", 0.44f, false,
                (0.44f,0.44f,-0.5f),(0.50f,0.50f,-0.32f),(0.50f,0.50f,0.24f),(0.46f,0.46f,0.5f));
            var roll = CeramicProfile("WC wound paper roll", 1f, true,
                (0.060f,0.060f,-0.063f),(0.063f,0.063f,-0.061f),(0.063f,0.063f,0.061f),
                (0.06f,0.06f,0.063f),(0.020f,0.020f,0.063f),(0.020f,0.020f,-0.063f));

            Transform At(Transform parent, string name, Vector3 position)
            {
                Transform part = parent.Find(name);
                if (!part)
                {
                    part = new GameObject(name).transform;
                    part.SetParent(parent, false);
                }
                part.localPosition = position;
                part.localRotation = Quaternion.identity;
                part.localScale = Vector3.one;
                return part;
            }
            Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position)
            {
                Transform part = At(parent, name, position);
                var filter = part.GetComponent<MeshFilter>();
                if (!filter) filter = part.gameObject.AddComponent<MeshFilter>();
                var renderer = part.GetComponent<MeshRenderer>();
                if (!renderer) renderer = part.gameObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = material;
                renderer.lightmapIndex = -1;
                renderer.realtimeLightmapIndex = -1;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                return part;
            }
            void Bar(Transform parent, string name, Vector3 a, Vector3 b, float diameter, Material mat)
            {
                Vector3 axis = b - a;
                Transform bar = Part(parent, name, pin, mat, (a + b) * 0.5f);
                bar.localRotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                bar.localScale = new Vector3(diameter, axis.magnitude, diameter);
            }
            var backTile = new Material(tile) { name = "WC back wall tile" };
            backTile.SetTextureScale("_BaseMap", new Vector2(4.55f / 0.30f, 2.16f / 0.30f));
            CreateBox(details, "StallBackTile", new Vector3(-11.903f, 1.108f, -11.40f),
                new Vector3(4.55f, 2.16f, 0.012f), backTile, false).transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < 4; i++)
            {
                Transform panel = zone.Find($"WC_StallDivider_{i}");
                panel.GetComponent<MeshRenderer>().sharedMaterial = tile;
                Vector3 top = panel.localPosition + Vector3.up * (panel.localScale.y * 0.5f);
                CreateBox(details, $"DividerChannelWeb_{i}", top + Vector3.up * 0.004f, new Vector3(2.05f,0.008f,0.058f), anodized, false);
                foreach (int side in new[] { -1, 1 })
                    CreateBox(details, $"DividerChannelLip_{i}_{side}", top + new Vector3(0f,-0.015f,side * 0.026f),
                        new Vector3(2.05f,0.032f,0.006f), anodized, false);
            }
            for (int s = 0; s < 3; s++)
            {
                Transform pivot = zone.Find($"WC_StallDoorPivot_{s}");
                float wallZ = zone.Find($"WC_StallDivider_{s}").localPosition.z;
                float cz = (wallZ + zone.Find($"WC_StallDivider_{s + 1}").localPosition.z) * 0.5f;
                Transform hardware = Group(pivot, "WC_DoorHardware");
                foreach (string legacy in new[] { $"WC_StallLock_{s}", $"WC_StallHandle_{s}" })
                {
                    var old = pivot.Find(legacy);
                    if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                }
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 face = new Vector3(side * 0.020f, 1.06f, 0.88f);
                    Vector3 outward = Vector3.right * side;
                    Bar(hardware, $"HandleRose_{side}", face, face + outward * 0.009f, 0.081f, stainless);
                    Bar(hardware, $"LeverNeck_{side}", face + outward * 0.008f, face + outward * 0.059f, 0.027f, chrome);
                    Vector3 grip = face + outward * 0.06f;
                    Bar(hardware, $"ReturnLever_{side}", grip, grip + new Vector3(0f,-0.006f,-0.121f), 0.023f, stainless);
                    var latch = face + Vector3.up * 0.13f;
                    Bar(hardware, $"DeadboltRose_{side}", latch, latch + outward * 0.009f, 0.057f, stainless);
                    if (side > 0)
                    {
                        Bar(hardware, "IndicatorLens", latch + outward * 0.009f, latch + outward * 0.012f, 0.031f, graphite);
                        Bar(hardware, "VacantWindow", latch + outward * 0.012f, latch + outward * 0.013f, 0.023f, green);
                    }
                    else
                    {
                        foreach (int mark in new[] { -1, 1 })
                        {
                            Vector3 p = latch + new Vector3(-0.009f,0.014f,mark * 0.014f);
                            Bar(hardware, $"LockMark_{mark}", p, p + outward * 0.002f, 0.008f, mark < 0 ? red : green);
                        }
                        Bar(hardware, "ThumbTurnSpindle", latch + outward * 0.009f, latch + outward * 0.022f, 0.023f, chrome);
                        Vector3 thumb = latch + outward * 0.022f;
                        Bar(hardware, "ThumbTurnPaddle", thumb - Vector3.forward * 0.021f, thumb + Vector3.forward * 0.021f, 0.016f, stainless);
                    }
                }
                foreach (float height in new[] { 0.44f, 1.84f })
                {
                    Vector3 axis = Vector3.up * height;
                    Vector3 jamb = pivot.localPosition + axis;
                    // Fixed centre knuckle and moving outer knuckles share the gameplay pivot axis.
                    Bar(details, $"FixedKnuckle_{s}_{height}", jamb - Vector3.up * 0.021f, jamb + Vector3.up * 0.021f, 0.032f, stainless);
                    CreateBox(details, $"HingeJambLeaf_{s}_{height}", jamb + new Vector3(-0.026f,0f,-0.030f),
                        new Vector3(0.006f,0.080f,0.060f), stainless, false);
                    foreach (int end in new[] { -1, 1 })
                        Bar(hardware, $"HingeKnuckle_{height}_{end}", axis + Vector3.up * (end * 0.023f),
                            axis + Vector3.up * (end * 0.060f), 0.032f, stainless);
                    CreateBox(hardware, $"HingeLeaf_{height}", axis + new Vector3(-0.021f,0f,0.030f),
                        new Vector3(0.008f,0.084f,0.060f), stainless, false);
                }
                Vector3 hook = new Vector3(-0.020f, 1.68f, 0.81f);
                Bar(hardware, "HookMount", hook, hook + Vector3.left * 0.009f, 0.051f, stainless);
                Bar(hardware, "HookArm", hook + Vector3.left * 0.008f, hook + Vector3.left * 0.064f, 0.016f, chrome);
                Bar(hardware, "HookReturn", hook + Vector3.left * 0.064f, hook + new Vector3(-0.071f,0.031f,0f), 0.018f, stainless);

                Part(zone, $"WC_ToiletBase_{s}", pedestal, china, new Vector3(-11.43f,0.028f,cz));
                Part(details, $"ServiceShroud_{s}", shroud, china, new Vector3(-11.76f,0.028f,cz));
                Part(zone, $"WC_ToiletBowl_{s}", bowl, china, new Vector3(-11.36f,0.42f,cz));
                Part(zone, $"WC_ToiletTank_{s}", tank, china, new Vector3(-11.76f,0.459f,cz));
                Part(details, $"CisternCap_{s}", tankCap, china, new Vector3(-11.76f,0.859f,cz));
                var seam = Part(details, $"LidSeal_{s}", key, graphite, new Vector3(-11.76f,0.857f,cz));
                seam.localScale = new Vector3(0.23f,0.006f,0.398f);
                Part(details, $"FlushCollar_{s}", collar, chrome, new Vector3(-11.76f,0.892f,cz));
                var button = At(zone, $"WC_FlushButton_{s}", new Vector3(-11.76f,0.890f,cz - 0.014f));
                // Both pads travel together. Mesh dimensions live on children, not the animated transform.
                if (button.TryGetComponent(out MeshFilter oldMesh)) UnityEngine.Object.DestroyImmediate(oldMesh);
                if (button.TryGetComponent(out MeshRenderer oldRenderer)) UnityEngine.Object.DestroyImmediate(oldRenderer);
                var full = Part(button, "FullFlush", key, stainless, Vector3.zero);
                full.localScale = new Vector3(0.044f,0.004f,0.049f);
                var eco = Part(button, "HalfFlush", key, chrome, Vector3.forward * 0.039f);
                eco.localScale = new Vector3(0.044f,0.004f,0.025f);
                Part(details, $"SeatRing_{s}", seatRing, seat, new Vector3(-11.36f,0.444f,cz));
                Vector3 axle = new Vector3(-11.585f,0.468f,cz);
                Quaternion open = Quaternion.AngleAxis(94f, Vector3.forward);
                Part(details, $"OpenLid_{s}", lid, seat, axle + open * (Vector3.right * 0.244f)).localRotation = open;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 post = axle + Vector3.forward * (side * 0.092f);
                    Bar(details, $"SeatPost_{s}_{side}", post - Vector3.up * 0.063f, post, 0.024f, chrome);
                    Bar(details, $"SeatHinge_{s}_{side}", post - Vector3.forward * 0.033f, post + Vector3.forward * 0.033f, 0.029f, stainless);
                }

                Vector3 rollPos = new Vector3(-11.06f,0.70f,wallZ + 0.103f);
                CreateBox(details, $"PaperHolderMount_{s}", rollPos + Vector3.back * 0.073f,
                    new Vector3(0.176f,0.126f,0.016f), stainless, false);
                foreach (int side in new[] { -1, 1 })
                    CreateBox(details, $"HolderCheek_{s}_{side}", rollPos + new Vector3(side * 0.080f,0.008f,-0.029f),
                        new Vector3(0.009f,0.082f,0.095f), stainless, false);
                Bar(details, $"PaperSpindle_{s}", rollPos - Vector3.right * 0.084f, rollPos + Vector3.right * 0.084f, 0.028f, graphite);
                Part(zone, $"WC_TP_{s}", roll, paper, rollPos).localRotation = Quaternion.AngleAxis(90f, Vector3.forward);
                CreateBox(details, $"PaperCover_{s}", rollPos + new Vector3(0f,0.07f,-0.002f),
                    new Vector3(0.170f,0.008f,0.140f), stainless, false).transform.localRotation = Quaternion.Euler(6f,0f,0f);
                CreateBox(details, $"PaperTail_{s}", rollPos + new Vector3(0f,-0.047f,0.065f),
                    new Vector3(0.121f,0.10f,0.0015f), paper, false).transform.localRotation = Quaternion.Euler(-3f,0f,0f);
            }
        }

        // =====================================================================
        // 7. ZONE C: EXECUTIVE GLASS MEETING ROOM (X in [4.0, 9.8], Z in [-10.0, 2.0])
        // =====================================================================
        private static void BuildExecutiveMeetingRoom(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_03_ExecutiveMeetingRoom").transform;
            zone.SetParent(parent, false);

            // Acoustic dark-warm carpet rug framing the conference table
            CreateBox(zone, "Meeting_CarpetRug", new Vector3(6.9f, 0.014f, -4.5f), new Vector3(4.6f, 0.016f, 7.6f), mats["carpet"], false);

            // --- EAST ACOUSTIC GLASS PARTITION WALL AT X = 9.8, Z in [-10.0, +2.0] ---
            // With secondary flanking doorway at Z = +0.2 (open Z in [-0.9, +1.3])!
            // South glass section: Z = -10.0..-0.9 (length 9.1m)
            CreateBox(zone, "Meeting_EastGlass_S", new Vector3(9.80f, 2.15f, -5.45f), new Vector3(0.04f, 4.30f, 9.10f), mats["glass_clear"], true);
            CreateBox(zone, "Meeting_EastFrosted_S", new Vector3(9.80f, 1.20f, -5.45f), new Vector3(0.05f, 0.36f, 8.90f), mats["frosted"], false);
            // Mullions along South glass
            foreach (float mz in new[] { -9.9f, -7.6f, -5.3f, -3.0f, -0.95f })
                CreateBox(zone, $"Meeting_Mullion_{mz:F1}", new Vector3(9.80f, 2.20f, mz), new Vector3(0.08f, 4.40f, 0.08f), mats["metal"], false);
            // North glass section: Z = +1.3..+2.0 (length 0.7m) + transom above flanking door
            CreateBox(zone, "Meeting_EastGlass_N", new Vector3(9.80f, 2.15f, 1.65f), new Vector3(0.04f, 4.30f, 0.70f), mats["glass_clear"], true);
            CreateBox(zone, "Meeting_EastDoorMullionN", new Vector3(9.80f, 2.20f, 1.30f), new Vector3(0.08f, 4.40f, 0.08f), mats["metal"], false);
            CreateBox(zone, "Meeting_EastDoorHeader", new Vector3(9.80f, 3.45f, 0.18f), new Vector3(0.08f, 1.90f, 2.25f), mats["glass_clear"], false);
            CreateBox(zone, "Meeting_EastTopRail", new Vector3(9.80f, 4.34f, -4.0f), new Vector3(0.10f, 0.12f, 12.0f), mats["metal"], false);
            CreateBox(zone, "Meeting_EastDoorTopBar", new Vector3(9.80f, 2.52f, 0.18f), new Vector3(0.10f, 0.08f, 2.30f), mats["metal"], false);

            // --- WALNUT ACOUSTIC SLAT ACCENT WALL ON SOUTH WALL (Z = -9.88) ---
            CreateBox(zone, "Meeting_AcousticBacking", new Vector3(6.9f, 2.15f, -9.90f), new Vector3(5.5f, 4.20f, 0.04f), mats["felt_dark"], false);
            for (float sx = 4.25f; sx <= 9.55f; sx += 0.13f)
            {
                CreateBox(zone, $"Meeting_Slat_{sx:F2}", new Vector3(sx, 2.15f, -9.85f), new Vector3(0.055f, 4.15f, 0.045f), mats["walnut"], false);
            }

            // --- WALL-MOUNTED 75" PRESENTATION SCREEN + CREDENZA ON SOUTH WALL ---
            CreateBox(zone, "Meeting_ScreenBezel", new Vector3(6.9f, 1.72f, -9.78f), new Vector3(1.86f, 1.08f, 0.06f), mats["metal"], false);
            CreateBox(zone, "Meeting_ScreenDisplay", new Vector3(6.9f, 1.72f, -9.745f), new Vector3(1.76f, 0.98f, 0.015f), mats["screen_slide"], false);
            // Architectural UI bars on the presentation screen (looks like a live 2026 KPI deck!)
            CreateBox(zone, "Meeting_SlideHeader", new Vector3(6.9f, 2.06f, -9.735f), new Vector3(1.52f, 0.12f, 0.01f), mats["screen_accent"], false);
            CreateBox(zone, "Meeting_SlideChart1", new Vector3(6.35f, 1.62f, -9.735f), new Vector3(0.42f, 0.50f, 0.01f), mats["screen_accent"], false);
            CreateBox(zone, "Meeting_SlideChart2", new Vector3(6.90f, 1.54f, -9.735f), new Vector3(0.42f, 0.34f, 0.01f), mats["brass"], false);
            CreateBox(zone, "Meeting_SlideChart3", new Vector3(7.45f, 1.68f, -9.735f), new Vector3(0.42f, 0.62f, 0.01f), mats["led"], false);
            // Sleek media credenza below screen
            CreateBox(zone, "Meeting_Credenza", new Vector3(6.9f, 0.36f, -9.50f), new Vector3(2.40f, 0.72f, 0.46f), mats["cabinet"], true);
            CreateBox(zone, "Meeting_CredenzaTop", new Vector3(6.9f, 0.735f, -9.50f), new Vector3(2.44f, 0.03f, 0.48f), mats["walnut_table"], false);

            // --- LARGE 8-SEAT EXECUTIVE CONFERENCE TABLE AT (6.9, 0, -4.5) ---
            CreateBox(zone, "Meeting_TableTop", new Vector3(6.9f, 0.75f, -4.5f), new Vector3(1.48f, 0.06f, 4.10f), mats["walnut_table"], true);
            CreateBox(zone, "Meeting_TableCableBox", new Vector3(6.9f, 0.782f, -4.5f), new Vector3(0.18f, 0.01f, 2.20f), mats["metal"], false);
            CreateBox(zone, "Meeting_TableLegN", new Vector3(6.9f, 0.36f, -3.15f), new Vector3(0.88f, 0.72f, 0.16f), mats["metal"], true);
            CreateBox(zone, "Meeting_TableLegS", new Vector3(6.9f, 0.36f, -5.85f), new Vector3(0.88f, 0.72f, 0.16f), mats["metal"], true);
            CreateBox(zone, "Meeting_TableFootBar", new Vector3(6.9f, 0.08f, -4.5f), new Vector3(0.10f, 0.06f, 2.70f), mats["metal"], false);

            // Storytelling items on conference table (laptops, folders, carafe)
            SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_laptop.glb", "Meeting_Laptop1", new Vector3(6.48f, 0.78f, -3.45f), 85f, 1.0f, groundY: 0.78f);
            SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_laptop.glb", "Meeting_Laptop2", new Vector3(7.32f, 0.78f, -4.55f), -95f, 1.0f, groundY: 0.78f);
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/Arch_Detail/intake_folders.glb", "Meeting_Folders", new Vector3(6.55f, 0.78f, -5.60f), 15f, 0.85f, groundY: 0.78f);
            CreateCylinder(zone, "Meeting_WaterCarafe", new Vector3(6.90f, 0.90f, -4.10f), new Vector3(0.09f, 0.12f, 0.09f), mats["glass_clear"]);

            // 8 Ergonomic Chairs cleanly around the table (zero clipping!)
            float[] chairZs = { -5.70f, -4.50f, -3.30f };
            for (int i = 0; i < chairZs.Length; i++)
            {
                SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_ergo_chair.glb", $"Meeting_Chair_W{i}", new Vector3(5.82f, 0f, chairZs[i]), 90f + (i - 1) * 5f, 0.94f, groundY: 0f, addCollider: true);
                SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_ergo_chair.glb", $"Meeting_Chair_E{i}", new Vector3(7.98f, 0f, chairZs[i]), -90f - (i - 1) * 5f, 0.94f, groundY: 0f, addCollider: true);
            }
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_ergo_chair.glb", "Meeting_Chair_HeadN", new Vector3(6.90f, 0f, -2.02f), 180f, 0.96f, groundY: 0f, addCollider: true);
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_ergo_chair.glb", "Meeting_Chair_HeadS", new Vector3(6.90f, 0f, -6.98f), 0f, 0.96f, groundY: 0f, addCollider: true);

            // --- WHITEBOARD CLEAR OF LIGHTS ON NORTH WALL (Z = +1.55) ---
            SpawnGlb(zone, "Assets/Models/Environment/prop_whiteboard.glb", "Meeting_Whiteboard", new Vector3(6.9f, 0f, 1.50f), 180f, 1.05f, groundY: 0f, addCollider: true);

            // --- LINEAR SUSPENDED CONFERENCE PENDANT OVER TABLE (Y = 3.08) ---
            CreateBox(zone, "Meeting_PendantHousing", new Vector3(6.9f, 3.10f, -4.5f), new Vector3(0.16f, 0.08f, 3.30f), mats["metal"], false);
            CreateBox(zone, "Meeting_PendantLed", new Vector3(6.9f, 3.055f, -4.5f), new Vector3(0.11f, 0.02f, 3.20f), mats["led"], false);
            foreach (float cz in new[] { -5.9f, -3.1f })
                CreateCylinder(zone, $"Meeting_PendantCable_{cz:F1}", new Vector3(6.9f, 3.75f, cz), new Vector3(0.012f, 0.65f, 0.012f), mats["metal"]);

            // Corner plants with >= 0.30m clearance from walls
            SpawnGlb(zone, "Assets/Models/Environment/prop_concrete_plant.glb", "Meeting_Plant_SW", new Vector3(4.65f, 0f, -9.15f), 30f, 1.05f, groundY: 0f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_concrete_plant.glb", "Meeting_Plant_SE", new Vector3(9.10f, 0f, -9.15f), -45f, 1.05f, groundY: 0f);
            AddSign(zone, "Sign_Meeting_Inside", "ПЕРЕГОВОРНАЯ «ПРОД»", new Vector3(6.9f, 2.75f, -9.78f), 180f, 2.4f, 0.22f, DarkSignSurface, DarkSignInk);
        }

        // =====================================================================
        // 8. ZONE D: STRUCTURED OPEN-SPACE WORK CLUSTERS (4-DESK ISLANDS!)
        // =====================================================================
        private static void BuildOpenSpaceClusters(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_04_OpenSpaceClusters").transform;
            zone.SetParent(parent, false);

            // --- EAST OPEN-SPACE (X in [8, 24], Z in [-24, -10]) ---
            // Three 4-desk back-to-back benching islands (12 workstations) + 2.4m FPS combat/stealth aisles!
            BuildFourDeskIsland(zone, "EastIsland_NW", new Vector3(13.5f, 0f, -14.2f), 0f, mats);
            BuildFourDeskIsland(zone, "EastIsland_SW", new Vector3(13.5f, 0f, -20.2f), 0f, mats);
            BuildFourDeskIsland(zone, "EastIsland_E",  new Vector3(20.6f, 0f, -17.2f), 90f, mats);

            // Supporting supply credenza, water cooler & plants along East Open-Space perimeter
            CreateBox(zone, "EastOS_SupplyCredenza", new Vector3(11.5f, 0.42f, -10.45f), new Vector3(2.8f, 0.84f, 0.55f), mats["cabinet"], true);
            CreateBox(zone, "EastOS_SupplyTop", new Vector3(11.5f, 0.855f, -10.45f), new Vector3(2.84f, 0.03f, 0.58f), mats["walnut_table"], false);
            SpawnGlb(zone, "Assets/Models/Environment/prop_xerox_printer.glb", "EastOS_Printer", new Vector3(11.5f, 0.87f, -10.45f), 0f, 0.85f, groundY: 0.87f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_water_cooler.glb", "EastOS_WaterCooler", new Vector3(9.4f, 0f, -10.55f), 0f, 1.0f, groundY: 0f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_concrete_plant.glb", "EastOS_Plant1", new Vector3(16.8f, 0f, -10.7f), 20f, 1.1f, groundY: 0f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_concrete_plant.glb", "EastOS_Plant2", new Vector3(23.1f, 0f, -22.8f), 60f, 1.15f, groundY: 0f);

            AddSign(zone, "Sign_EastOS_BossDoor", "OPEN-SPACE / РАЗРАБОТКА", new Vector3(8.12f, 3.35f, -16.0f), 270f, 2.5f, 0.24f, SignSurface, SignInk);
            AddSign(zone, "Sign_EastOS_NorthDoor", "OPEN-SPACE / РАЗРАБОТКА", new Vector3(19.0f, 3.35f, -10.12f), 0f, 2.5f, 0.24f, SignSurface, SignInk);

            // --- WEST OPEN-SPACE (X in [-24, -12.2], Z in [-14, -6]) ---
            // Rebuild Z = -6 and Z = -14 walls with clean flanking doorways at X = -18.0 (Swiss-cheese West loop!)
            BuildWallWithDoor(zone, "WestOS_WallNorth", -24.0f, -12.0f, -6.0f, -18.0f, 2.4f, mats);
            BuildWallWithDoor(zone, "WestOS_WallSouth", -24.0f, -12.0f, -14.0f, -18.0f, 2.4f, mats);

            // Two 4-desk back-to-back benching islands (8 workstations)
            BuildFourDeskIsland(zone, "WestIsland_W", new Vector3(-21.2f, 0f, -10.0f), 90f, mats);
            BuildFourDeskIsland(zone, "WestIsland_E", new Vector3(-14.8f, 0f, -10.0f), 90f, mats);

            AddSign(zone, "Sign_WestOS_North", "OPEN-SPACE / ПРОДУКТ", new Vector3(-18.0f, 3.35f, -6.15f), 0f, 2.3f, 0.24f, SignSurface, SignInk);
            AddSign(zone, "Sign_WestOS_South", "OPEN-SPACE / ПРОДУКТ", new Vector3(-18.0f, 3.35f, -13.85f), 180f, 2.3f, 0.24f, SignSurface, SignInk);
        }

        /// <summary>
        /// Builds a structured 4-desk back-to-back benching island (3.2m x 1.65m) with 1.20m acoustic felt dividers,
        /// dual monitors, ergonomic chairs, mobile filing pedestals, keyboards, mice, and desk lamps.
        /// </summary>
        private static void BuildFourDeskIsland(Transform parent, string name, Vector3 center, float yaw, Dictionary<string, Material> mats)
        {
            var island = new GameObject(name).transform;
            island.SetParent(parent, false);
            island.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));

            // Continuous twin benching desktop (2 rows back-to-back, 3.20m long x 1.64m deep)
            CreateBox(island, "Desktop_North", new Vector3(0f, 0.74f, 0.43f), new Vector3(3.20f, 0.045f, 0.78f), mats["walnut_table"], false);
            CreateBox(island, "Desktop_South", new Vector3(0f, 0.74f, -0.43f), new Vector3(3.20f, 0.045f, 0.78f), mats["walnut_table"], false);

            // Brushed graphite steel A-frame leg uprights (left, center, right)
            foreach (float lx in new[] { -1.52f, 0f, 1.52f })
            {
                CreateBox(island, $"LegFrame_{lx:F1}", new Vector3(lx, 0.36f, 0f), new Vector3(0.06f, 0.72f, 1.52f), mats["metal"], false);
            }

            // 1.20m Acoustic Felt Spine Divider (Y = 0.74..1.20 -> natural FPS crouch cover!)
            CreateBox(island, "AcousticSpine", new Vector3(0f, 0.98f, 0f), new Vector3(3.16f, 0.46f, 0.045f), mats["felt"], false);
            CreateBox(island, "AcousticSpineTopTrim", new Vector3(0f, 1.215f, 0f), new Vector3(3.18f, 0.02f, 0.055f), mats["metal"], false);
            // Cross divider separating left and right desks
            CreateBox(island, "AcousticCrossDivider", new Vector3(0f, 0.96f, 0f), new Vector3(0.04f, 0.42f, 1.54f), mats["felt"], false);

            // Single clean BoxCollider for the whole island cover volume
            CreateBox(island, "IslandCoverCollider", new Vector3(0f, 0.60f, 0f), new Vector3(3.22f, 1.20f, 1.66f), mats["metal"], true, visible: false);

            // Populate all 4 workstations (2 North facing -Z, 2 South facing +Z)
            int idx = 0;
            foreach (float sx in new[] { -0.80f, 0.80f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    float deskZ = sz * 0.43f;
                    float faceYaw = sz > 0 ? 180f : 0f; // Facing toward the central divider!

                    // Dual monitors (38" primary + 27" vertical secondary)
                    SpawnGlbLocal(island, "Assets/Models/Floor1_AAA/f1_monitor_38.glb", $"MonMain_{idx}",
                        new Vector3(sx - 0.14f * sz, 0.765f, sz * 0.22f), faceYaw, 0.85f);
                    SpawnGlbLocal(island, "Assets/Models/Floor1_AAA/f1_monitor_27_vert.glb", $"MonSide_{idx}",
                        new Vector3(sx + 0.44f * sz, 0.765f, sz * 0.26f), faceYaw - 22f, 0.82f);

                    // Keyboard & Mouse
                    SpawnGlbLocal(island, "Assets/Models/Floor1_AAA/f1_keyboard_75.glb", $"KB_{idx}",
                        new Vector3(sx - 0.08f * sz, 0.765f, sz * 0.56f), faceYaw, 0.92f);
                    SpawnGlbLocal(island, "Assets/Models/Floor1_AAA/f1_mouse.glb", $"Mouse_{idx}",
                        new Vector3(sx + 0.26f * sz, 0.765f, sz * 0.56f), faceYaw, 0.92f);

                    // Desk lamp on outer corner
                    if (idx % 2 == 0)
                        SpawnGlbLocal(island, "Assets/Models/Floor1_AAA/Arch_Detail/f1_cad_desk_lamp.glb", $"Lamp_{idx}",
                            new Vector3(sx - 0.56f * sz, 0.765f, sz * 0.20f), faceYaw + 35f, 0.90f);

                    // Under-desk 3-drawer mobile filing pedestal
                    CreateBox(island, $"Pedestal_{idx}", new Vector3(sx + 0.48f * sz, 0.30f, deskZ), new Vector3(0.42f, 0.58f, 0.54f), mats["cabinet"], false);
                    CreateBox(island, $"PedHandle_{idx}", new Vector3(sx + 0.48f * sz, 0.48f, deskZ + sz * 0.28f), new Vector3(0.16f, 0.015f, 0.02f), mats["brass"], false);

                    // Ergonomic task chair pulled back cleanly with subtle natural angle
                    float chairJitter = ((idx * 13) % 15) - 7f;
                    SpawnGlbLocal(island, "Assets/Models/Floor1_AAA/f1_ergo_chair.glb", $"Chair_{idx}",
                        new Vector3(sx, 0f, sz * 1.18f), faceYaw + chairJitter, 0.92f);

                    idx++;
                }
            }
        }

        private static void BuildWallWithDoor(Transform parent, string name, float xMin, float xMax, float z, float doorX, float doorWidth, Dictionary<string, Material> mats)
        {
            float halfDoor = doorWidth * 0.5f;
            float leftLen = (doorX - halfDoor) - xMin;
            float rightLen = xMax - (doorX + halfDoor);
            if (leftLen > 0.1f)
                CreateBox(parent, name + "_L", new Vector3(xMin + leftLen * 0.5f, 2.20f, z), new Vector3(leftLen, 4.40f, 0.18f), mats["plaster"], true);
            if (rightLen > 0.1f)
                CreateBox(parent, name + "_R", new Vector3(doorX + halfDoor + rightLen * 0.5f, 2.20f, z), new Vector3(rightLen, 4.40f, 0.18f), mats["plaster"], true);
            CreateBox(parent, name + "_Header", new Vector3(doorX, 3.45f, z), new Vector3(doorWidth + 0.08f, 1.90f, 0.18f), mats["plaster"], true);
            // Dark metal door jambs
            CreateBox(parent, name + "_JambL", new Vector3(doorX - halfDoor, 1.25f, z), new Vector3(0.08f, 2.50f, 0.22f), mats["metal"], false);
            CreateBox(parent, name + "_JambR", new Vector3(doorX + halfDoor, 1.25f, z), new Vector3(0.08f, 2.50f, 0.22f), mats["metal"], false);
            CreateBox(parent, name + "_JambTop", new Vector3(doorX, 2.52f, z), new Vector3(doorWidth + 0.12f, 0.08f, 0.22f), mats["metal"], false);
        }

        // =====================================================================
        // 9. ZONE E: BREAK / LOUNGE ZONE (X in [4, 14], Z in [2, 18])
        // =====================================================================
        private static void BuildLoungeZone(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_05_BreakLounge").transform;
            zone.SetParent(parent, false);

            // Large woven acoustic rug anchoring the existing sofas at (7, 3.0) & (7, 6.5) and low table (7, 4.75)
            CreateBox(zone, "Lounge_MainRug", new Vector3(7.1f, 0.015f, 4.75f), new Vector3(4.5f, 0.016f, 5.2f), mats["rug"], false);

            // Warm Architectural Floor Lamp at (5.15, 0, 4.75) beside the sofas
            CreateCylinder(zone, "Lounge_LampBase", new Vector3(5.15f, 0.02f, 4.75f), new Vector3(0.32f, 0.02f, 0.32f), mats["metal"]);
            CreateCylinder(zone, "Lounge_LampStem", new Vector3(5.15f, 0.84f, 4.75f), new Vector3(0.025f, 0.82f, 0.025f), mats["brass"]);
            CreateCylinder(zone, "Lounge_LampShade", new Vector3(5.15f, 1.72f, 4.75f), new Vector3(0.42f, 0.18f, 0.42f), mats["pendant_glow"]);

            // Full Architectural Open Bookshelf / Library Wall along X = 4.45, Z in [2.6, 6.9] (0.35m clear of glass!)
            CreateBox(zone, "Lounge_BookshelfBase", new Vector3(4.45f, 0.20f, 4.75f), new Vector3(0.38f, 0.40f, 4.20f), mats["cabinet"], true);
            foreach (float uz in new[] { 2.68f, 3.72f, 4.75f, 5.78f, 6.82f })
                CreateBox(zone, $"Lounge_ShelfPost_{uz:F2}", new Vector3(4.45f, 1.25f, uz), new Vector3(0.36f, 2.10f, 0.04f), mats["metal"], false);

            Material[] bookMats = { mats["book_sage"], mats["book_ochre"], mats["book_navy"], mats["book_cream"], mats["book_terra"] };
            int bookIdx = 0;
            for (int level = 0; level < 5; level++)
            {
                float sy = 0.42f + level * 0.44f;
                CreateBox(zone, $"Lounge_ShelfBoard_{level}", new Vector3(4.45f, sy, 4.75f), new Vector3(0.36f, 0.032f, 4.18f), mats["walnut"], false);
                if (level < 4)
                {
                    // Populated book clusters on each shelf bay
                    for (int bay = 0; bay < 4; bay++)
                    {
                        float bzStart = 2.84f + bay * 1.03f;
                        int count = 5 + ((level + bay) % 3);
                        for (int b = 0; b < count; b++)
                        {
                            float bh = 0.22f + ((bookIdx * 7) % 10) * 0.012f;
                            CreateBox(zone, $"Lounge_Book_{bookIdx}", new Vector3(4.46f, sy + 0.016f + bh * 0.5f, bzStart + b * 0.085f),
                                new Vector3(0.20f, bh, 0.055f), bookMats[bookIdx % bookMats.Length], false);
                            bookIdx++;
                        }
                    }
                }
            }

            // Secondary North Reading Lounge Nook at (8.5, 0, 13.8) — fills empty north-west half of Lounge cleanly!
            CreateBox(zone, "Lounge_NorthRug", new Vector3(8.5f, 0.015f, 13.8f), new Vector3(4.6f, 0.016f, 4.4f), mats["rug"], false);
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_prop_lounge_sofa.glb", "Lounge_NorthSofaA", new Vector3(6.8f, 0f, 13.8f), 90f, 1.0f, groundY: 0f, addCollider: true);
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_prop_lounge_sofa.glb", "Lounge_NorthSofaB", new Vector3(10.2f, 0f, 13.8f), -90f, 1.0f, groundY: 0f, addCollider: true);
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/f1_prop_coffee_table.glb", "Lounge_NorthCoffeeTable", new Vector3(8.5f, 0f, 13.8f), 0f, 1.0f, groundY: 0f, addCollider: true);
            SpawnGlb(zone, "Assets/Models/Floor2_CAD/f2_matcha_set.glb", "Lounge_NorthCoffeeSet", new Vector3(8.5f, 0.45f, 13.8f), 30f, 0.75f, groundY: 0.45f);

            // Biophilic plants with >= 0.30m wall clearance
            SpawnGlb(zone, "Assets/Models/Environment/prop_ficus_tree.glb", "Lounge_Ficus_SW", new Vector3(4.85f, 0f, 2.55f), 0f, 1.0f, groundY: 0f, targetHeight: 1.95f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_concrete_plant.glb", "Lounge_Plant_N", new Vector3(12.8f, 0f, 16.8f), 40f, 1.15f, groundY: 0f);
            SpawnGlb(zone, "Assets/Models/Environment/prop_concrete_plant.glb", "Lounge_Plant_Mid", new Vector3(10.8f, 0f, 3.0f), -25f, 1.10f, groundY: 0f);

            AddSign(zone, "Sign_Lounge_Zone", "ЛАУНЖ И ОТДЫХ", new Vector3(7.0f, 2.85f, 2.12f), 180f, 2.0f, 0.24f, SignSurface, SignInk);
        }

        // =====================================================================
        // 10. ZONE F: ARCHIVE & PRINT/SERVER NOOK (X in [-24, -4], Z in [-6, 4])
        // =====================================================================
        private static void BuildArchiveAndPrintNook(Transform parent, Dictionary<string, Material> mats)
        {
            var zone = new GameObject("Zone_06_ArchivePrintServer").transform;
            zone.SetParent(parent, false);

            // Print / Copy counter at (-8.0, 0, +1.5)
            CreateBox(zone, "Archive_PrintCounter", new Vector3(-8.0f, 0.44f, 2.8f), new Vector3(2.8f, 0.88f, 0.65f), mats["cabinet"], true);
            CreateBox(zone, "Archive_PrintTop", new Vector3(-8.0f, 0.895f, 2.8f), new Vector3(2.84f, 0.03f, 0.68f), mats["quartz"], false);
            SpawnGlb(zone, "Assets/Models/Environment/prop_xerox_printer.glb", "Archive_MFD", new Vector3(-8.0f, 0.91f, 2.8f), 180f, 0.95f, groundY: 0.91f);
            SpawnGlb(zone, "Assets/Models/Floor1_AAA/Arch_Detail/intake_folders.glb", "Archive_PaperStack", new Vector3(-6.9f, 0.91f, 2.8f), 10f, 0.90f, groundY: 0.91f);

            // Mini-server rack alcove along far west wall (-22.8, 0, -1.0)
            SpawnGlb(zone, "Assets/Models/Environment/prop_server_rack.glb", "Archive_ServerRack1", new Vector3(-22.8f, 0f, -1.6f), 90f, 1.0f, groundY: 0f, addCollider: true);
            SpawnGlb(zone, "Assets/Models/Environment/prop_server_rack.glb", "Archive_ServerRack2", new Vector3(-22.8f, 0f, -0.3f), 90f, 1.0f, groundY: 0f, addCollider: true);

            AddSign(zone, "Sign_Archive_Print", "АРХИВ И ПРИНТ-ЗОНА", new Vector3(-8.0f, 2.65f, 3.85f), 0f, 2.3f, 0.22f, SignSurface, SignInk);
        }

        // =====================================================================
        // 11. CALM, BALANCED 2026 URP + ACES LIGHTING & REFLECTION PROBES
        // =====================================================================
        private static void BuildCalmZoneLighting(Transform rig)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(138, 144, 154, 255);
            RenderSettings.ambientEquatorColor = new Color32(150, 142, 132, 255);
            RenderSettings.ambientGroundColor = new Color32(92, 86, 80, 255);

            // Tune Post-Processing Profile (ACES, zero glare, calm exposure)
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
                    colorAdj.postExposure.Override(0.05f);
                    colorAdj.contrast.Override(6f);
                    colorAdj.saturation.Override(5f);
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

            Color neutral3700K = new Color(1.0f, 0.96f, 0.91f);
            Color warm2900K = new Color(1.0f, 0.90f, 0.76f);
            Color crisp4000K = new Color(0.95f, 0.98f, 1.0f);

            var lights = new (string name, Vector3 pos, Color color, float intensity, float range)[]
            {
                // Central Spine (neutral architectural)
                ("L_Spine_N",      new Vector3(  0.0f, 3.85f,  12.0f), neutral3700K, 3.2f, 14f),
                ("L_Spine_C",      new Vector3(  0.0f, 3.85f,   2.0f), neutral3700K, 3.2f, 14f),
                ("L_Spine_S",      new Vector3(  0.0f, 3.85f,  -6.5f), neutral3700K, 3.0f, 13f),
                // Kitchen / Coffee Point (warm hospitality 2900K)
                ("L_Kitchen_Bar",  new Vector3( 18.0f, 2.55f,  11.2f), warm2900K,    4.2f, 10f),
                ("L_Kitchen_Din",  new Vector3( 18.5f, 3.65f,  15.2f), warm2900K,    4.4f, 12f),
                // Restroom / WC Block (crisp clean 4000K + warm vanity mirror fill)
                ("L_WC_Main",      new Vector3( -8.5f, 3.70f, -10.5f), crisp4000K,   4.6f, 11f),
                ("L_WC_Vanity",    new Vector3( -8.7f, 2.15f,  -7.2f), warm2900K,    2.6f,  7f),
                // Executive Meeting Room (balanced 3500K over conference table)
                ("L_Meeting_C",    new Vector3(  6.9f, 2.90f,  -4.5f), neutral3700K, 4.4f, 12f),
                ("L_Meeting_N",    new Vector3(  6.9f, 3.55f,   0.4f), neutral3700K, 2.6f,  9f),
                // East Open-Space Work Clusters (crisp 4000K workplane)
                ("L_EastOS_NW",    new Vector3( 13.5f, 3.75f, -14.5f), crisp4000K,   4.2f, 13f),
                ("L_EastOS_SW",    new Vector3( 13.5f, 3.75f, -20.0f), crisp4000K,   4.2f, 13f),
                ("L_EastOS_E",     new Vector3( 20.5f, 3.75f, -17.2f), crisp4000K,   4.2f, 13f),
                // West Open-Space Work Clusters
                ("L_WestOS_C",     new Vector3(-18.0f, 3.75f, -10.0f), crisp4000K,   4.5f, 14f),
                // Break / Lounge Zone (warm 2900K cozy pools)
                ("L_Lounge_Lamp",  new Vector3(  5.6f, 1.85f,   4.75f), warm2900K,   3.0f,  8f),
                ("L_Lounge_Main",  new Vector3(  8.8f, 3.65f,   6.0f), warm2900K,    3.6f, 13f),
                ("L_Lounge_North", new Vector3(  8.5f, 3.65f,  13.8f), warm2900K,    3.8f, 12f),
                // Archive & Print Nook
                ("L_Archive_C",    new Vector3(-12.5f, 3.75f,  -1.0f), neutral3700K, 3.6f, 13f),
            };

            foreach (var l in lights)
            {
                var go = new GameObject(l.name);
                go.transform.SetParent(rig, false);
                go.transform.position = l.pos;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = l.color;
                light.intensity = l.intensity;
                light.range = l.range;
                light.shadows = LightShadows.None;
            }

            // 2 Realtime ReflectionProbes (OnAwake) for realistic metallic/glass/mirror reflections
            foreach (var rz in new[] { -8.0f, 8.0f })
            {
                var pgo = new GameObject($"F2_ArchReflectionProbe_{rz:F0}");
                pgo.transform.SetParent(rig, false);
                pgo.transform.position = new Vector3(0f, 2.1f, rz);
                var rp = pgo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                rp.size = new Vector3(48f, 6f, 22f);
                rp.resolution = 256;
                rp.intensity = 0.78f;
            }
        }

        // =====================================================================
        // 12. VERIFICATION SCREENSHOT CAPTURE (ALL 6 ZONES AT 1920x1080)
        // =====================================================================
        private static void CaptureZoneScreenshots()
        {
            var camera = Camera.main;
            if (!camera) camera = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (!camera) throw new InvalidOperationException("No Floor 2 camera available for architectural capture.");
            Directory.CreateDirectory(ShotDir);

            Vector3 origPos = camera.transform.position;
            Quaternion origRot = camera.transform.rotation;
            float origFov = camera.fieldOfView;
            float origAspect = camera.aspect;
            var origTarget = camera.targetTexture;
            var origActive = RenderTexture.active;
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var prevEnabled = probes.Select(probe => probe.enabled).ToArray();
            RenderTexture rt = null;
            Texture2D pixels = null;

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

            try
            {
                foreach (var probe in probes) probe.enabled = false;
                rt = RenderTexture.GetTemporary(1920, 1080, 24);
                pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                Shot("f2_zone_kitchen.png",   new Vector3(14.3f, 2.05f,   9.9f), new Vector3(20.2f, 1.15f,  15.8f), 68f);
                Shot("f2_zone_restroom.png",  new Vector3(-6.3f, 1.85f, -12.6f), new Vector3(-9.8f, 1.15f,  -7.8f), 70f);
                Shot("f2_zone_openspace.png", new Vector3( 9.2f, 2.35f, -11.2f), new Vector3(17.5f, 0.95f, -18.5f), 68f);
                Shot("f2_zone_meeting.png",   new Vector3( 5.0f, 1.95f,   0.6f), new Vector3( 7.3f, 1.10f,  -7.2f), 68f);
                Shot("f2_zone_lounge.png",    new Vector3(11.6f, 2.05f,   9.2f), new Vector3( 6.4f, 1.05f,   4.2f), 68f);
                Shot("morning_f2_hr.png",     new Vector3( 0.0f, 2.35f,  -9.2f), new Vector3( 0.0f, 1.45f,   8.0f), 68f);
            }
            finally
            {
                camera.transform.SetPositionAndRotation(origPos, origRot);
                camera.targetTexture = origTarget;
                camera.aspect = origAspect;
                camera.fieldOfView = origFov;
                RenderTexture.active = origActive;
                if (rt) RenderTexture.ReleaseTemporary(rt);
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
                for (int i = 0; i < probes.Length; i++)
                    if (probes[i]) probes[i].enabled = prevEnabled[i];
            }
        }

        // =====================================================================
        // HELPER PRIMITIVES & GLB SPAWNERS
        // =====================================================================
        private static void BuildBarStool(Transform parent, string name, Vector3 pos, float yaw, Dictionary<string, Material> mats)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            CreateCylinder(root, "Seat", new Vector3(0f, 0.74f, 0f), new Vector3(0.36f, 0.04f, 0.36f), mats["leather_stool"]);
            CreateBox(root, "BackLip", new Vector3(0f, 0.84f, 0.16f), new Vector3(0.30f, 0.14f, 0.04f), mats["leather_stool"], false);
            foreach (float lx in new[] { -0.14f, 0.14f })
            foreach (float lz in new[] { -0.14f, 0.14f })
                CreateCylinder(root, $"Leg_{lx}_{lz}", new Vector3(lx, 0.36f, lz), new Vector3(0.024f, 0.36f, 0.024f), mats["metal"]);
            CreateBox(root, "FootrestF", new Vector3(0f, 0.24f, -0.14f), new Vector3(0.28f, 0.02f, 0.02f), mats["brass"], false);
            CreateBox(root, "FootrestB", new Vector3(0f, 0.24f, 0.14f), new Vector3(0.28f, 0.02f, 0.02f), mats["brass"], false);
            CreateBox(root, "FootrestL", new Vector3(-0.14f, 0.24f, 0f), new Vector3(0.02f, 0.02f, 0.28f), mats["brass"], false);
            CreateBox(root, "FootrestR", new Vector3(0.14f, 0.24f, 0f), new Vector3(0.02f, 0.02f, 0.28f), mats["brass"], false);
        }

        private static void BuildHangingPendant(Transform parent, string name, Vector3 shadeCenter, float ceilingY, Dictionary<string, Material> mats)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            float cordLen = Mathf.Max(0.2f, ceilingY - (shadeCenter.y + 0.14f));
            CreateCylinder(root, "Canopy", new Vector3(shadeCenter.x, ceilingY - 0.02f, shadeCenter.z), new Vector3(0.14f, 0.02f, 0.14f), mats["metal"]);
            CreateCylinder(root, "Cord", new Vector3(shadeCenter.x, shadeCenter.y + 0.14f + cordLen * 0.5f, shadeCenter.z), new Vector3(0.012f, cordLen * 0.5f, 0.012f), mats["metal"]);
            CreateCylinder(root, "ShadeOuter", shadeCenter + Vector3.up * 0.06f, new Vector3(0.32f, 0.10f, 0.32f), mats["brass"]);
            CreateCylinder(root, "BulbGlow", shadeCenter - Vector3.up * 0.03f, new Vector3(0.24f, 0.04f, 0.24f), mats["pendant_glow"]);
        }

        private static void AddSign(Transform parent, string name, string caption, Vector3 pos, float yaw, float w, float h, Color32 surface, Color32 ink)
        {
            OfficeSignageBuilder.Plate(parent, name, caption, pos, Quaternion.Euler(0f, yaw, 0f), w, h, surface, ink);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool collider, bool visible = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (visible)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(r);
            }
            if (!collider)
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject SpawnGlb(Transform parent, string assetPath, string name, Vector3 worldPos, float yaw, float scale = 1f, float? groundY = null, bool addCollider = false, float targetHeight = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!prefab) throw new FileNotFoundException($"Missing model for '{name}'", assetPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = UnityEngine.Object.Instantiate(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;

            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                if (targetHeight > 0f)
                {
                    var b0 = rs[0].bounds;
                    foreach (var r in rs) b0.Encapsulate(r.bounds);
                    if (b0.size.y > 0.01f)
                        go.transform.localScale *= targetHeight / b0.size.y;
                }
                if (groundY.HasValue)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    go.transform.position += Vector3.up * (groundY.Value - b.min.y);
                }
                if (addCollider)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    var colGo = new GameObject(name + "_Col");
                    colGo.transform.SetParent(parent, false);
                    colGo.transform.position = b.center;
                    colGo.AddComponent<BoxCollider>().size = b.size;
                }
            }
            return go;
        }

        private static GameObject SpawnGlbLocal(Transform parent, string assetPath, string name, Vector3 localPos, float localYaw, float scale = 1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!prefab) throw new FileNotFoundException($"Missing model for '{name}'", assetPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = UnityEngine.Object.Instantiate(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            go.transform.localScale = Vector3.one * scale;

            // Ground cleanly to localPos.y using world bounds
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float targetWorldY = parent.TransformPoint(localPos).y;
                go.transform.position += Vector3.up * (targetWorldY - b.min.y);
            }
            return go;
        }
    }
}
#endif
