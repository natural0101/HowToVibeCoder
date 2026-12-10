#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Idempotent, zero-rebake in-place fixes for Assets/Scenes/Floor1_Entropic.unity:
    ///   1. Fixes all backwards LeatherSofa orientations (prop_leather_sofa.glb backrest is +Z, seat front is -Z)
    ///      plus keeps SeatingPool / SeatToeLight aligned on the room-facing front (-Z).
    ///   2. Frames every AtriumGlazing glass partition with dark-bronze mullions, floor track, ceiling header,
    ///      mid-height transom bar (y = 1.15m), and translucent frosted-gold/amber caution strip (h = 0.14m).
    ///   3. Nudges any PottedFicus / floor Plant clipping into a LeatherSofa cleanly outward (>= 1.95m).
    ///   4. Re-enables crisp skyscraper specular reflections on architectural glass materials (CurtainGlass etc.).
    ///   5. Seats furniture contact shadows above the finished floor, including raised carpeting.
    ///   6. Cycles 4 distinct 2026 tech monitor screen variations across DualMonitorDesk / Workstation screens.
    ///   7. Ensures a CitySkylineLife GameObject exists in the scene.
    /// Safe to run repeatedly — never double-flips sofas or duplicates mullions/shadows/components.
    /// </summary>
    public static class SceneFixesUtility
    {
        [MenuItem("HowToVibeCoder/Apply Floor 1 Scene Fixes (No Rebake)")]
        public static void ApplyAllSceneFixes()
        {
            string summary = null;
            using (BatchPlayModeLoop.BeginSilentAudioScope())
                SilentEditorAudit.Run(() => summary = ApplyFloor1SceneFixes(), restorePause: true);
            Debug.Log(summary);
        }

        [MenuItem("HowToVibeCoder/Validate Campaign Floor Environments")]
        public static void ValidateFloorEnvironments()
        {
            Debug.Log(string.Join("\n", ValidateCampaignFloors()));
        }

        internal static string[] ValidateCampaignFloors()
        {
            var summaries = new List<string>();
            var failures = new List<string>();
            using (BatchPlayModeLoop.BeginSilentAudioScope())
            {
                SilentEditorAudit.Run(() =>
                {
                    Inspect(Floor1SceneBuilder.ScenePath, "Floor1_Props_And_Stations", "", "Floor1_BrightOfficeLightRig",
                        new[] { "GalleyDesk_0", "GalleyDesk_1", "GalleyDesk_2", "GalleyDesk_3" },
                        "Floor1_GroundHallAndTechStairs/GroundHall_Subfloor", "Floor1_SplitFloorWithStairwell/FloorSlab_North",
                        "Floor1_SplitFloorWithStairwell/FloorSlab_South", "Floor1_SplitFloorWithStairwell/FloorSlab_West",
                        "Floor1_SplitFloorWithStairwell/FloorSlab_East");
                    Inspect(Floor2SceneBuilder.ScenePath, "Floor2_HR_Props", "DepartmentFunctionalFitout", "F2_Stanley_BakedLighting",
                        new[] { "f2_lounge_sofa" }, "ContinuousWalkableFloor");
                    Inspect(UpperFloorSceneBuilder.Floor3Path, "Floor3_Props", "DepartmentFunctionalFitout", "Floor3_LocalTaskLighting",
                        new[] { "f3_trading_terminal_0", "f3_trading_terminal_1" }, "NorthFloor", "SouthFloor", "WestFloor", "EastFloor");
                    Inspect(UpperFloorSceneBuilder.Floor4Path, "Floor4_Props", "DepartmentFunctionalFitout", "Floor4_LocalTaskLighting",
                        new[] { "f4_archive_cabinet" }, "ContinuousSecurityFloor");
                }, restorePause: true);
            }
            if (failures.Count != 0)
                throw new InvalidOperationException("Campaign floor validation failed:\n" + string.Join("\n", failures));
            return summaries.ToArray();

            void Inspect(string path, string propsRootName, string group, string lightRig, string[] propNames, params string[] supports)
            {
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                {
                    failures.Add(path + ": scene asset missing.");
                    return;
                }

                // Inspect the saved scene, even when the editor has a dirty copy of that floor open.
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    var props = Array.Find(roots, root => root.name == propsRootName);
                    var furniture = props ? props.transform : null;
                    if (furniture && group.Length != 0) furniture = furniture.Find(group);
                    var activeProps = new List<string>();
                    if (furniture)
                    {
                        foreach (Transform prop in furniture)
                        {
                            // Replaced furniture may be deliberately parked inactive in the authored fitout.
                            if (!prop.gameObject.activeInHierarchy || !propNames.Contains(prop.name)) continue;
                            activeProps.Add(prop.name);
                            if (!prop.GetComponentsInChildren<MeshRenderer>().Any(IsVisiblePropMesh))
                                failures.Add($"{scene.name}: {prop.name} (sibling {prop.GetSiblingIndex()}) has no visible mesh and material.");
                            if (!prop.GetComponentsInChildren<BoxCollider>().Any(box => IsSolidBox(box)))
                                failures.Add($"{scene.name}: {prop.name} (sibling {prop.GetSiblingIndex()}) has no solid furniture collider.");
                        }
                    }
                    foreach (string missing in propNames.Except(activeProps))
                        failures.Add($"{scene.name}: missing active {missing} under {propsRootName}/{group}.");

                    var rig = Array.Find(roots, root => root.name == lightRig);
                    int lights = rig ? rig.GetComponentsInChildren<Light>().Count(light =>
                        light.isActiveAndEnabled && light.intensity > 0f && light.range > 0f &&
                        light.cullingMask != 0 && light.color.maxColorComponent > 0f) : 0;
                    if (lights == 0) failures.Add($"{scene.name}: {lightRig} has no contributing light.");

                    foreach (string support in supports)
                    {
                        var slab = props ? props.transform.Find(support) : null;
                        var box = slab ? slab.GetComponent<BoxCollider>() : null;
                        if (!IsSolidBox(box, minimumFootprint: .6f))
                            failures.Add($"{scene.name}: {support} has no active, solid walkable box.");
                    }
                    summaries.Add($"{scene.name}: {activeProps.Count} solid props, {lights} lights, {supports.Length} floor supports.");
                }
                finally
                {
                    if (!EditorSceneManager.ClosePreviewScene(scene))
                        throw new InvalidOperationException($"Could not close preview of {path}.");
                }
            }
        }

        private static bool IsVisiblePropMesh(MeshRenderer renderer)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff ||
                renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly ||
                !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || filter.sharedMesh.vertexCount == 0)
                return false;
            var materials = renderer.sharedMaterials;
            return materials.Length != 0 && Array.TrueForAll(materials, material => material && material.shader &&
                material.shader.name != "Hidden/InternalErrorShader");
        }

        private static bool IsSolidBox(BoxCollider box, float minimumFootprint = 0f)
        {
            if (!box || !box.enabled || box.isTrigger || !box.gameObject.activeInHierarchy) return false;
            // Preview scenes need not run PhysX. Measure the authored shape in world units.
            Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
            return box.size.x > 0f && box.size.y > 0f && box.size.z > 0f &&
                !float.IsInfinity(size.sqrMagnitude) && Mathf.Abs(size.x) > minimumFootprint &&
                Mathf.Abs(size.z) > minimumFootprint && Mathf.Abs(size.y) > 0f;
        }

        private static string ApplyFloor1SceneFixes()
        {
            Debug.Log("[SceneFixesUtility] Opening Floor1_Entropic.unity for idempotent scene fixes (no lightmap rebake)...");
            Scene scene = EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException($"Failed to open scene: {Floor1SceneBuilder.ScenePath}");
            }

            var allTransforms = CollectAllTransforms(scene);

            int sofasChecked, sofasRotated, seatLightsFixed;
            FixLeatherSofas(allTransforms, out sofasChecked, out sofasRotated, out seatLightsFixed);

            int glazingsFound, glazingsFramed;
            FixAtriumGlazings(allTransforms, out glazingsFound, out glazingsFramed);

            int plantsChecked, plantsMoved;
            FixFicusSofaClipping(allTransforms, out plantsChecked, out plantsMoved);

            int glassMatsFixed = FixArchitecturalGlassMaterials(allTransforms);

            int shadowsAdded = AddFurnitureContactShadows(allTransforms, out int shadowsRepositioned);

            int desksChecked, screensSwapped;
            ApplyMonitorScreenVariety(allTransforms, out desksChecked, out screensSwapped);

            int camsExtended = ExtendWorldCameraFarClip(allTransforms);

            bool existedBefore = UnityEngine.Object.FindFirstObjectByType<CitySkylineLife>() != null;
            var skylineLife = CitySkylineLife.EnsureInScene();
            if (skylineLife == null)
            {
                throw new InvalidOperationException("[SceneFixesUtility] Could not create CitySkylineLife.");
            }
            if (!existedBefore)
            {
                EditorUtility.SetDirty(skylineLife.gameObject);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Floor1SceneBuilder.ScenePath))
            {
                throw new IOException($"[SceneFixesUtility] Failed to save {Floor1SceneBuilder.ScenePath}");
            }

            return $"[SceneFixesUtility] DONE (no rebake) — Sofas checked={sofasChecked}, rotated={sofasRotated}, " +
                $"seatLightsAdjusted={seatLightsFixed}; AtriumGlazing found={glazingsFound}, framed={glazingsFramed}; " +
                $"FicusClipping checked={plantsChecked}, moved={plantsMoved}; GlassMatsFixed={glassMatsFixed}; " +
                $"ContactShadowsAdded={shadowsAdded}, repositioned={shadowsRepositioned}; MonitorDesks={desksChecked}, screensAssigned={screensSwapped}; " +
                $"WorldCamsFarClipExtended={camsExtended}; CitySkylineLife={(existedBefore ? "already present" : "created")}.";
        }

        private static int ExtendWorldCameraFarClip(List<Transform> allTransforms)
        {
            int count = 0;
            for (int i = 0; i < allTransforms.Count; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                var cam = tr.GetComponent<Camera>();
                if (cam == null || cam.orthographic) continue;
                // Only extend world perspective cameras (leave 40m wardrobe camera & 2m UI camera untouched)
                if (cam.farClipPlane >= 100f && cam.farClipPlane < 1150f)
                {
                    cam.farClipPlane = 1150f;
                    EditorUtility.SetDirty(cam);
                    count++;
                }
            }
            return count;
        }

        private static List<Transform> CollectAllTransforms(Scene scene)
        {
            var list = new List<Transform>(1024);
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null) CollectRecursive(roots[i].transform, list);
            }
            return list;
        }

        private static void CollectRecursive(Transform t, List<Transform> list)
        {
            if (t == null) return;
            list.Add(t);
            for (int i = 0; i < t.childCount; i++)
            {
                CollectRecursive(t.GetChild(i), list);
            }
        }

        private static void FixLeatherSofas(List<Transform> allTransforms, out int checkedCount, out int rotatedCount, out int seatLightsFixed)
        {
            checkedCount = 0;
            rotatedCount = 0;
            seatLightsFixed = 0;

            var layout = LoadLayout();
            var sofaLayouts = new List<IndexedSofaLayout>();
            if (layout?.officeProps != null)
            {
                for (int i = 0; i < layout.officeProps.Length; i++)
                {
                    var p = layout.officeProps[i];
                    if (p != null && string.Equals(p.kind, "LeatherSofa", StringComparison.OrdinalIgnoreCase) && p.position != null && p.position.Length >= 3)
                    {
                        sofaLayouts.Add(new IndexedSofaLayout
                        {
                            Index = i,
                            Position = new Vector3(p.position[0], p.position[1], p.position[2]),
                            JsonYaw = p.rotationYawDeg
                        });
                    }
                }
            }

            var toeLights = new List<Transform>();
            var sofas = new List<Transform>();
            for (int i = 0; i < allTransforms.Count; i++)
            {
                var tr = allTransforms[i];
                if (tr == null) continue;
                if (tr.name.IndexOf("LeatherSofa", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sofas.Add(tr);
                }
                else if (string.Equals(tr.name, "SeatToeLight", StringComparison.OrdinalIgnoreCase))
                {
                    toeLights.Add(tr);
                }
            }

            for (int i = 0; i < sofas.Count; i++)
            {
                Transform sofa = sofas[i];
                checkedCount++;

                float desiredYaw = ComputeIdempotentSofaYaw(sofa, sofaLayouts, layout?.interiorWallBays);
                float currentYaw = sofa.eulerAngles.y;

                if (Mathf.Abs(Mathf.DeltaAngle(currentYaw, desiredYaw)) > 0.5f)
                {
                    sofa.localRotation = Quaternion.Euler(0f, desiredYaw, 0f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(sofa);
                    EditorUtility.SetDirty(sofa);
                    rotatedCount++;
                }

                // Keep child SeatingPool on local -Z (seat front side of prop_leather_sofa.glb)
                Transform pool = sofa.Find("SeatingPool");
                if (pool != null)
                {
                    Vector3 targetLocal = new Vector3(0f, 0.23f, -0.49f);
                    if ((pool.localPosition - targetLocal).sqrMagnitude > 0.0001f)
                    {
                        pool.localPosition = targetLocal;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(pool);
                        EditorUtility.SetDirty(pool);
                        seatLightsFixed++;
                    }
                }

                // Keep sibling SeatToeLight aligned under the room-facing front toe kick (local -Z)
                if (Mathf.Abs(sofa.position.x) > 32f)
                {
                    Transform nearestToe = null;
                    float bestSq = 1.44f; // within 1.2m
                    Vector3 sp = sofa.position;
                    for (int k = 0; k < toeLights.Count; k++)
                    {
                        var tl = toeLights[k];
                        if (tl == null) continue;
                        float dx = tl.position.x - sp.x;
                        float dz = tl.position.z - sp.z;
                        float sq = dx * dx + dz * dz;
                        if (sq < bestSq)
                        {
                            bestSq = sq;
                            nearestToe = tl;
                        }
                    }
                    if (nearestToe != null)
                    {
                        Vector3 desiredStripPos = sofa.TransformPoint(new Vector3(0f, 0.03f, -0.47f));
                        bool moved = (nearestToe.position - desiredStripPos).sqrMagnitude > 0.0004f
                            || Quaternion.Angle(nearestToe.rotation, sofa.rotation) > 0.5f;
                        if (moved)
                        {
                            nearestToe.SetPositionAndRotation(desiredStripPos, sofa.rotation);
                            EditorUtility.SetDirty(nearestToe);
                            seatLightsFixed++;
                        }
                    }
                }
            }
        }

        public static float ResolveCorrectSofaYaw(Vector3 pos, float jsonYaw)
        {
            // prop_leather_sofa.glb has backrest at +Z and seat front at -Z (yaw=0 -> faces -Z, yaw=180 -> faces +Z).
            // North Lounge pairs (|x|<10, z<-25) sit across the rug at z=-30.5 -> face toward z=-30.5!
            if (Mathf.Abs(pos.x) < 10f && pos.z < -25f)
            {
                return pos.z > -30.5f ? 0f : 180f;
            }
            // South perimeter sofas (z>19) sit against the outer south wall z=+22 -> face -Z (yaw=0) into the room!
            if (pos.z > 19f)
            {
                return 0f;
            }
            // All remaining lobby/wing/perimeter sofas were authored expecting +Z front -> rotate +180°.
            return Mathf.Repeat(jsonYaw + 180f, 360f);
        }

        private static float ComputeIdempotentSofaYaw(Transform sofa, List<IndexedSofaLayout> sofaLayouts, WallBayDto[] walls)
        {
            // 1. Primary deterministic source: Floor1_Layout.json (rotationYawDeg assumed +Z front,
            //    while prop_leather_sofa.glb has backrest at +Z and seat front at -Z -> +180°).
            int parsedIdx = TryParsePropIndex(sofa.name);
            Vector3 pos = sofa.position;

            if (parsedIdx >= 0)
            {
                for (int i = 0; i < sofaLayouts.Count; i++)
                {
                    if (sofaLayouts[i].Index == parsedIdx)
                    {
                        return ResolveCorrectSofaYaw(sofaLayouts[i].Position, sofaLayouts[i].JsonYaw);
                    }
                }
            }

            float bestSq = 0.36f; // within 0.6m
            int bestIdx = -1;
            for (int i = 0; i < sofaLayouts.Count; i++)
            {
                Vector3 lp = sofaLayouts[i].Position;
                float dx = lp.x - pos.x;
                float dz = lp.z - pos.z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestIdx = i;
                }
            }
            if (bestIdx >= 0)
            {
                return ResolveCorrectSofaYaw(sofaLayouts[bestIdx].Position, sofaLayouts[bestIdx].JsonYaw);
            }

            // 2. Geometric fallback for any sofa not listed in Floor1_Layout.json:
            //    Point backrest (+Z) toward nearest wall/perimeter so seat (-Z) faces into the room.
            Vector3 toNearestWall = Vector3.zero;
            float nearestDist = float.MaxValue;

            if (walls != null)
            {
                for (int i = 0; i < walls.Length; i++)
                {
                    var w = walls[i];
                    if (w?.center == null || w.size == null || w.center.Length < 3 || w.size.Length < 3) continue;
                    float cx = Mathf.Clamp(pos.x, w.center[0] - w.size[0] * 0.5f, w.center[0] + w.size[0] * 0.5f);
                    float cz = Mathf.Clamp(pos.z, w.center[2] - w.size[2] * 0.5f, w.center[2] + w.size[2] * 0.5f);
                    Vector3 delta = new Vector3(cx - pos.x, 0f, cz - pos.z);
                    float d = delta.magnitude;
                    if (d > 0.01f && d < nearestDist)
                    {
                        nearestDist = d;
                        toNearestWall = delta / d;
                    }
                }
            }

            // Also test outer perimeter glass walls (±38m)
            CheckPerimeterWall(pos, new Vector3(-38f, 0f, pos.z), ref nearestDist, ref toNearestWall);
            CheckPerimeterWall(pos, new Vector3( 38f, 0f, pos.z), ref nearestDist, ref toNearestWall);
            CheckPerimeterWall(pos, new Vector3(pos.x, 0f, -38f), ref nearestDist, ref toNearestWall);
            CheckPerimeterWall(pos, new Vector3(pos.x, 0f,  38f), ref nearestDist, ref toNearestWall);

            if (toNearestWall.sqrMagnitude > 0.01f)
            {
                // Snap backrest (+Z) to cardinal axis pointing at the nearest wall
                if (Mathf.Abs(toNearestWall.x) >= Mathf.Abs(toNearestWall.z))
                {
                    return toNearestWall.x > 0f ? 90f : 270f;
                }
                return toNearestWall.z > 0f ? 0f : 180f;
            }

            return Mathf.Repeat(sofa.eulerAngles.y, 360f);
        }

        private static void CheckPerimeterWall(Vector3 pos, Vector3 wallPt, ref float nearestDist, ref Vector3 toNearestWall)
        {
            Vector3 delta = new Vector3(wallPt.x - pos.x, 0f, wallPt.z - pos.z);
            float d = delta.magnitude;
            if (d > 0.01f && d < nearestDist)
            {
                nearestDist = d;
                toNearestWall = delta / d;
            }
        }

        private static int TryParsePropIndex(string name)
        {
            // Matches "Prop_<index>_LeatherSofa"
            if (string.IsNullOrEmpty(name) || !name.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase)) return -1;
            int secondUnderscore = name.IndexOf('_', 5);
            if (secondUnderscore <= 5) return -1;
            string numStr = name.Substring(5, secondUnderscore - 5);
            return int.TryParse(numStr, out int idx) ? idx : -1;
        }

        private static void FixAtriumGlazings(List<Transform> allTransforms, out int foundCount, out int framedCount)
        {
            foundCount = 0;
            framedCount = 0;

            Material darkFrameMat = null;
            Material brassMat = null;
            Material frostedBandMat = null;

            for (int i = 0; i < allTransforms.Count; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || !string.Equals(tr.name, "AtriumGlazing", StringComparison.OrdinalIgnoreCase)) continue;
                foundCount++;

                if (tr.Find("GlazingMullions") != null) continue;

                if (darkFrameMat == null)
                {
                    darkFrameMat = LoadOrFallbackMat("EntropicPatinatedBronze", "BlackenedTransomSteel",
                        new Color32(49, 33, 25, 255), 0.65f, 0.40f);
                    brassMat = LoadOrFallbackMat("EntropicSatinBrass", "architectural_bronze",
                        new Color32(215, 162, 84, 255), 0.72f, 0.50f);
                    frostedBandMat = Floor1SceneBuilder.GetOrCreateAtriumFrostedBandMaterial();
                    if (frostedBandMat == null || !AssetDatabase.Contains(frostedBandMat))
                        throw new IOException("[SceneFixesUtility] Could not load or persist the atrium frosted band material.");
                }

                if (Floor1SceneBuilder.BuildAtriumGlazingFrame(tr, darkFrameMat, brassMat, frostedBandMat))
                {
                    EditorUtility.SetDirty(tr.gameObject);
                    framedCount++;
                }
            }
        }

        private static void FixFicusSofaClipping(List<Transform> allTransforms, out int plantsChecked, out int plantsMoved)
        {
            plantsChecked = 0;
            plantsMoved = 0;

            var sofas = new List<Transform>(32);
            var plants = new List<Transform>(64);

            for (int i = 0; i < allTransforms.Count; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                string nm = tr.name;

                if (nm.IndexOf("LeatherSofa", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sofas.Add(tr);
                    continue;
                }

                bool isPlantName = nm.IndexOf("PottedFicus", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("Ficus", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("concrete_plant", StringComparison.OrdinalIgnoreCase) >= 0
                    || (nm.IndexOf("Plant", StringComparison.OrdinalIgnoreCase) >= 0
                        && nm.IndexOf("Planter", StringComparison.OrdinalIgnoreCase) < 0
                        && nm.IndexOf("Stem", StringComparison.OrdinalIgnoreCase) < 0);

                if (isPlantName && tr.position.y < 0.35f)
                {
                    plants.Add(tr);
                }
            }

            // Filter out child transforms if an ancestor is already in the plant list
            var rootPlants = new List<Transform>(plants.Count);
            for (int i = 0; i < plants.Count; i++)
            {
                Transform p = plants[i];
                bool hasPlantAncestor = false;
                for (int j = 0; j < plants.Count; j++)
                {
                    if (i != j && p.IsChildOf(plants[j]))
                    {
                        hasPlantAncestor = true;
                        break;
                    }
                }
                if (!hasPlantAncestor) rootPlants.Add(p);
            }

            const float ClipThreshold = 1.86f; // catches < 1.85m and exact 1.85m armrest-grazing ficuses
            const float SafeClearance = 1.98f; // >= 1.95m center-to-center (sofa half-width 1.23m + ficus radius 0.68m = 1.91m)

            for (int i = 0; i < rootPlants.Count; i++)
            {
                Transform plant = rootPlants[i];
                plantsChecked++;

                Vector3 pos = plant.position;
                bool moved = false;

                // Up to 3 relaxation passes in case a plant sits near two sofas
                for (int iter = 0; iter < 3; iter++)
                {
                    bool adjustedThisPass = false;
                    for (int s = 0; s < sofas.Count; s++)
                    {
                        Transform sofa = sofas[s];
                        Vector3 sp = sofa.position;
                        Vector3 delta = new Vector3(pos.x - sp.x, 0f, pos.z - sp.z);
                        float dist = delta.magnitude;

                        if (dist < ClipThreshold)
                        {
                            Vector3 pushDir;
                            if (dist > 0.001f)
                            {
                                pushDir = delta / dist;
                            }
                            else
                            {
                                pushDir = sofa.right;
                                pushDir.y = 0f;
                                pushDir = pushDir.sqrMagnitude > 0.001f ? pushDir.normalized : Vector3.right;
                            }

                            pos.x = Mathf.Clamp(sp.x + pushDir.x * SafeClearance, -36.8f, 36.8f);
                            pos.z = Mathf.Clamp(sp.z + pushDir.z * SafeClearance, -36.8f, 36.8f);
                            adjustedThisPass = true;
                            moved = true;
                        }
                    }
                    if (!adjustedThisPass) break;
                }

                if (moved)
                {
                    plant.position = pos;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
                    EditorUtility.SetDirty(plant);
                    plantsMoved++;
                }
            }
        }

        private static int FixArchitecturalGlassMaterials(List<Transform> allTransforms)
        {
            var glassMats = new HashSet<Material>();

            // 1. Collect all generated *Glass*.mat assets in Assets/Materials/Generated
            string[] guids = AssetDatabase.FindAssets("Glass t:Material", new[] { Floor1SceneBuilder.MaterialsDir });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null) glassMats.Add(mat);
            }

            var directCurtain = AssetDatabase.LoadAssetAtPath<Material>($"{Floor1SceneBuilder.MaterialsDir}/CurtainGlass.mat");
            if (directCurtain != null) glassMats.Add(directCurtain);

            var directTransom = AssetDatabase.LoadAssetAtPath<Material>($"{Floor1SceneBuilder.MaterialsDir}/OfficeTransomGlass.mat");
            if (directTransom != null) glassMats.Add(directTransom);

            // 2. Also inspect scene renderers for any CurtainGlass / Glass partition material references
            for (int i = 0; i < allTransforms.Count; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                var mr = tr.GetComponent<Renderer>();
                if (mr == null) continue;
                var shared = mr.sharedMaterials;
                if (shared == null) continue;
                for (int m = 0; m < shared.Length; m++)
                {
                    Material mat = shared[m];
                    if (mat == null) continue;
                    string mn = mat.name;
                    if (mn.IndexOf("CurtainGlass", StringComparison.OrdinalIgnoreCase) >= 0
                        || mn.IndexOf("OfficeTransomGlass", StringComparison.OrdinalIgnoreCase) >= 0
                        || mn.IndexOf("MeetingGlass", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        glassMats.Add(mat);
                    }
                }
            }

            int fixedCount = 0;
            foreach (Material mat in glassMats)
            {
                if (mat == null) continue;
                // Skip decals or frosted-band caution strips
                if (mat.name.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0
                    || mat.name.IndexOf("FrostedAmber", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1f);
                if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);
                if (mat.HasProperty("_GlossyReflections")) mat.SetFloat("_GlossyReflections", 1f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.96f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.14f);

                bool isCurtain = mat.name.IndexOf("CurtainGlass", StringComparison.OrdinalIgnoreCase) >= 0;
                if (mat.HasProperty("_BaseColor"))
                {
                    Color col = mat.GetColor("_BaseColor");
                    if (isCurtain)
                    {
                        // Crisp 2026 Moscow-City sky-tinted panoramic glass that catches skyline highlights
                        col = new Color(0.18f, 0.29f, 0.44f, 0.13f);
                    }
                    else if (col.a < 0.13f)
                    {
                        col.a = 0.13f;
                    }
                    mat.SetColor("_BaseColor", col);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                }

                EditorUtility.SetDirty(mat);
                fixedCount++;
            }

            return fixedCount;
        }

        private static int AddFurnitureContactShadows(List<Transform> allTransforms, out int repositioned)
        {
            Material shadowMat = GetOrCreateContactShadowMaterial();
            int added = 0;
            repositioned = 0;
            var floorCoverings = new List<Bounds>();
            foreach (Transform surface in allTransforms)
            {
                if (!surface.parent || surface.parent.name != "Floor1_Architecture") continue;
                if (!surface.name.EndsWith("Carpet", StringComparison.Ordinal) &&
                    !surface.name.EndsWith("Runner", StringComparison.Ordinal)) continue;
                if (surface.gameObject.activeInHierarchy && surface.TryGetComponent<MeshRenderer>(out var cover) && cover.enabled)
                    floorCoverings.Add(cover.bounds);
            }

            for (int i = 0; i < allTransforms.Count; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                string nm = tr.name;

                Vector2 footprint;
                if (nm.IndexOf("LeatherSofa", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // prop_leather_sofa.glb is 2.46m (X) x 1.09m (Z)
                    footprint = new Vector2(2.78f, 1.38f);
                }
                else if (nm.IndexOf("Coffee_Machine", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("CoffeeMachine", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // prop_coffee_machine.glb is 0.88m (X) x 0.68m (Z)
                    footprint = new Vector2(1.18f, 0.96f);
                }
                else if (nm.IndexOf("WaterCooler", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // prop_water_cooler.glb is 0.54m (X) x 0.49m (Z)
                    footprint = new Vector2(0.86f, 0.82f);
                }
                else
                {
                    continue;
                }

                // Skip internal child meshes if parent is already the same prop
                if (tr.parent != null && (
                    tr.parent.name.IndexOf("LeatherSofa", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("Coffee_Machine", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("CoffeeMachine", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("WaterCooler", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                // These horizontal finish meshes have no collider; a floor ray would hit the slab underneath.
                Vector3 shadowPosition = tr.position;
                shadowPosition.y = .008f;
                foreach (Bounds cover in floorCoverings)
                {
                    if (cover.Contains(new Vector3(shadowPosition.x, cover.center.y, shadowPosition.z)))
                        shadowPosition.y = Mathf.Max(shadowPosition.y, cover.max.y + .002f);
                }
                Transform existing = tr.Find("ContactShadowAO");
                if (existing)
                {
                    if (Mathf.Abs(existing.position.y - shadowPosition.y) > .0001f)
                    {
                        existing.position = new Vector3(existing.position.x, shadowPosition.y, existing.position.z);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(existing);
                        EditorUtility.SetDirty(existing);
                        repositioned++;
                    }
                    continue;
                }

                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                if (quad == null)
                    throw new InvalidOperationException("[SceneFixesUtility] Could not create the contact shadow quad.");
                var mr = quad.GetComponent<MeshRenderer>();
                if (mr == null)
                {
                    UnityEngine.Object.DestroyImmediate(quad);
                    throw new InvalidOperationException("[SceneFixesUtility] Contact shadow quad has no MeshRenderer.");
                }
                quad.name = "ContactShadowAO";
                var col = quad.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);

                quad.transform.SetParent(tr, false);
                Vector3 ls = tr.lossyScale;
                float safeSx = Mathf.Max(0.05f, Mathf.Abs(ls.x));
                float safeSz = Mathf.Max(0.05f, Mathf.Abs(ls.z));

                quad.transform.position = shadowPosition;
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(footprint.x / safeSx, footprint.y / safeSz, 1f);

                mr.sharedMaterial = shadowMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                EditorUtility.SetDirty(tr.gameObject);
                EditorUtility.SetDirty(quad);
                added++;
            }

            return added;
        }

        private static Material GetOrCreateContactShadowMaterial()
        {
            string matPath = $"{Floor1SceneBuilder.MaterialsDir}/FurnitureContactShadowAO.mat";
            string texPath = $"{Floor1SceneBuilder.MaterialsDir}/FurnitureContactShadowAO_Tex.asset";

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                tex = GenerateContactShadowTexture(128);
                SaveNewAsset(tex, texPath);
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = RuntimeModelLoader.UrpUnlitShader;
                if (shader == null) throw new InvalidOperationException($"No supported unlit shader for {matPath}.");
                mat = new Material(shader) { name = "FurnitureContactShadowAO" };
                SaveNewAsset(mat, matPath);
            }

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            Color tint = new Color(1f, 1f, 1f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            mat.renderQueue = 2994;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D GenerateContactShadowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "FurnitureContactShadowAO_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    // Superellipse-blended radial AO blob so rectangular sofa/machine plinths feel naturally grounded
                    float r2 = nx * nx + ny * ny;
                    float r4 = nx * nx * nx * nx + ny * ny * ny * ny;
                    float shapeDist = Mathf.Sqrt(r2 * 0.72f + Mathf.Sqrt(r4) * 0.28f);

                    float core = Mathf.Clamp01(1f - shapeDist / 0.96f);
                    float ao = Mathf.SmoothStep(0f, 1f, core);
                    ao = ao * ao * 0.60f; // soft realistic marble contact AO (max ~0.60 alpha at center)

                    byte a = (byte)Mathf.RoundToInt(ao * 255f);
                    px[y * size + x] = new Color32(10, 12, 18, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private static void ApplyMonitorScreenVariety(List<Transform> allTransforms, out int desksChecked, out int screensSwapped)
        {
            desksChecked = 0;
            screensSwapped = 0;

            Material[] screenMats = GetOrCreateMonitorScreenMaterials();

            var deskRoots = new List<Transform>(128);
            for (int i = 0; i < allTransforms.Count; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                string nm = tr.name;

                bool isDesk = nm.IndexOf("DualMonitorDesk", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("Workstation", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("GalleyDesk", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("GalleyIntakeDesk", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isDesk) continue;

                // Keep only top-level desk transforms (avoid double-counting child meshes)
                if (tr.parent != null && (
                    tr.parent.name.IndexOf("DualMonitorDesk", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("Workstation", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("GalleyDesk", StringComparison.OrdinalIgnoreCase) >= 0
                    || tr.parent.name.IndexOf("GalleyIntakeDesk", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                deskRoots.Add(tr);
            }

            for (int d = 0; d < deskRoots.Count; d++)
            {
                Transform desk = deskRoots[d];
                var renderers = desk.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers == null || renderers.Length == 0) continue;

                int seed = TryParsePropIndex(desk.name);
                if (seed < 0) seed = d;

                // Deterministic non-repeating pair of distinct 2026 screens for left & right monitors
                int varLeft = Math.Abs(seed * 3 + d) % screenMats.Length;
                int varRight = (varLeft + 1 + (Math.Abs(seed) % (screenMats.Length - 1))) % screenMats.Length;

                bool deskHadMonitor = false;
                for (int r = 0; r < renderers.Length; r++)
                {
                    MeshRenderer mr = renderers[r];
                    if (mr == null) continue;
                    var mats = mr.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;

                    bool modified = false;
                    int monitorSlotCounter = 0;

                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material cur = mats[m];
                        if (cur == null) continue;
                        string mn = cur.name;

                        bool isMonitorScreen = mn.IndexOf("MonitorCode", StringComparison.OrdinalIgnoreCase) >= 0
                            || mn.IndexOf("MonitorScreen_Var", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!isMonitorScreen) continue;

                        deskHadMonitor = true;
                        bool isSecondMonitor = mn.IndexOf("MonitorCode2", StringComparison.OrdinalIgnoreCase) >= 0
                            || monitorSlotCounter % 2 == 1;
                        Material targetMat = isSecondMonitor ? screenMats[varRight] : screenMats[varLeft];
                        monitorSlotCounter++;

                        if (cur != targetMat)
                        {
                            mats[m] = targetMat;
                            modified = true;
                            screensSwapped++;
                        }
                    }

                    if (modified)
                    {
                        mr.sharedMaterials = mats;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
                        EditorUtility.SetDirty(mr);
                    }
                }

                if (deskHadMonitor) desksChecked++;
            }
        }

        private static Material[] GetOrCreateMonitorScreenMaterials()
        {
            string[] names =
            {
                "MonitorScreen_Var0_IDE",
                "MonitorScreen_Var1_SlackMeltdown",
                "MonitorScreen_Var2_GrafanaAlert",
                "MonitorScreen_Var3_AIPromptTerminal"
            };

            var mats = new Material[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string texPath = $"{Floor1SceneBuilder.MaterialsDir}/{names[i]}_Tex.asset";
                string matPath = $"{Floor1SceneBuilder.MaterialsDir}/{names[i]}.mat";

                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex == null)
                {
                    tex = GenerateMonitorScreenTexture(i, names[i] + "_Tex");
                    SaveNewAsset(tex, texPath);
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    if (RuntimeModelLoader.UrpLitShader == null)
                        throw new InvalidOperationException($"No supported lit shader for {matPath}.");
                    mat = RuntimeModelLoader.CreateUrpLitMaterial(Color.white, 0.08f, 0.88f, new Color(0.92f, 0.92f, 0.92f));
                    mat.name = names[i];
                    SaveNewAsset(mat, matPath);
                }

                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0.92f, 0.92f, 0.92f));
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
                EditorUtility.SetDirty(mat);
                mats[i] = mat;
            }

            return mats;
        }

        private static Texture2D GenerateMonitorScreenTexture(int variant, string texName)
        {
            const int W = 512;
            const int H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                name = texName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };

            var px = new Color32[W * H];
            switch (variant)
            {
                case 0: PaintIdeScreen(px, W, H); break;
                case 1: PaintSlackMeltdownScreen(px, W, H); break;
                case 2: PaintGrafanaAlertScreen(px, W, H); break;
                default: PaintAiPromptTerminalScreen(px, W, H); break;
            }

            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static void FillRect(Color32[] px, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            int ax0 = Mathf.Clamp(x0, 0, w);
            int ay0 = Mathf.Clamp(y0, 0, h);
            int ax1 = Mathf.Clamp(x0 + rw, 0, w);
            int ay1 = Mathf.Clamp(y0 + rh, 0, h);
            for (int y = ay0; y < ay1; y++)
            {
                int row = y * w;
                for (int x = ax0; x < ax1; x++)
                {
                    px[row + x] = c;
                }
            }
        }

        private static void DrawThickLine(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, int thickness, Color32 c)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps <= 0)
            {
                FillRect(px, w, h, x0, y0, thickness, thickness, c);
                return;
            }
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                int lx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int ly = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                FillRect(px, w, h, lx - thickness / 2, ly - thickness / 2, thickness, thickness, c);
            }
        }

        // Variant 0: Sleek 2026 Dark-Mode AI Code IDE (Unity V=0 bottom, V=H-1 top)
        private static void PaintIdeScreen(Color32[] px, int w, int h)
        {
            FillRect(px, w, h, 0, 0, w, h, new Color32(14, 19, 29, 255));
            // Top tab bar & bottom status bar
            FillRect(px, w, h, 0, h - 22, w, 22, new Color32(20, 26, 39, 255));
            FillRect(px, w, h, 92, h - 22, 95, 22, new Color32(28, 38, 58, 255));
            FillRect(px, w, h, 92, h - 2, 95, 2, new Color32(72, 196, 255, 255));
            FillRect(px, w, h, 0, 0, w, 14, new Color32(22, 74, 134, 255));

            // Left file-tree sidebar
            FillRect(px, w, h, 0, 14, 88, h - 36, new Color32(18, 23, 34, 255));
            FillRect(px, w, h, 88, 14, 1, h - 36, new Color32(34, 44, 62, 255));
            for (int i = 0; i < 11; i++)
            {
                int y = h - 40 - i * 16;
                int indent = (i % 3 == 0) ? 10 : 20;
                int len = 36 + ((i * 19) % 28);
                Color32 fc = (i == 3) ? new Color32(82, 206, 255, 255) : new Color32(95, 114, 142, 255);
                if (i == 3) FillRect(px, w, h, 4, y - 3, 80, 11, new Color32(30, 48, 72, 255));
                FillRect(px, w, h, indent, y, len, 5, fc);
            }

            // Right AI Copilot diff/chat pane
            FillRect(px, w, h, 358, 14, w - 358, h - 36, new Color32(17, 22, 34, 255));
            FillRect(px, w, h, 357, 14, 1, h - 36, new Color32(42, 56, 82, 255));
            FillRect(px, w, h, 368, h - 48, 128, 18, new Color32(32, 48, 78, 255));
            FillRect(px, w, h, 374, h - 41, 86, 5, new Color32(126, 224, 255, 255));
            for (int i = 0; i < 6; i++)
            {
                int y = h - 74 - i * 24;
                bool greenDiff = (i == 2 || i == 3);
                if (greenDiff) FillRect(px, w, h, 366, y - 3, 134, 14, new Color32(20, 62, 48, 255));
                FillRect(px, w, h, 372, y + 2, 74 + ((i * 23) % 44), 5, greenDiff ? new Color32(118, 245, 182, 255) : new Color32(146, 168, 198, 255));
            }

            // Center syntax-highlighted code lines
            Color32[] syntaxColors =
            {
                new Color32(92, 206, 255, 255),  // cyan keyword
                new Color32(198, 138, 255, 255), // violet type
                new Color32(255, 196, 102, 255), // amber string
                new Color32(110, 232, 168, 255), // emerald symbol
                new Color32(214, 224, 240, 255)  // crisp white-slate
            };
            var rng = new System.Random(1024);
            for (int row = 0; row < 15; row++)
            {
                int y = h - 38 - row * 13;
                // Line number gutter
                FillRect(px, w, h, 96, y, 10, 4, new Color32(62, 76, 98, 255));
                if (row == 5 || row == 11) continue; // blank line

                int indent = ((row % 5 == 0) ? 0 : (row % 3 == 0 ? 18 : 34));
                int cx = 116 + indent;
                int tokens = 2 + rng.Next(0, 4);
                for (int t = 0; t < tokens && cx < 342; t++)
                {
                    int tw = 16 + rng.Next(8, 52);
                    if (cx + tw > 346) tw = 346 - cx;
                    Color32 sc = syntaxColors[(row + t * 2) % syntaxColors.Length];
                    FillRect(px, w, h, cx, y, tw, 5, sc);
                    cx += tw + 7;
                }
            }
        }

        // Variant 1: Corporate Slack / Team Chat Meltdown
        private static void PaintSlackMeltdownScreen(Color32[] px, int w, int h)
        {
            FillRect(px, w, h, 0, 0, w, h, new Color32(22, 20, 28, 255));
            // Left workspace/channel sidebar
            FillRect(px, w, h, 0, 0, 118, h, new Color32(34, 21, 40, 255));
            FillRect(px, w, h, 0, h - 28, 118, 28, new Color32(48, 26, 56, 255));
            FillRect(px, w, h, 12, h - 17, 68, 6, new Color32(240, 236, 248, 255));

            // Channel rows with glowing crimson unread mention badges
            for (int i = 0; i < 8; i++)
            {
                int y = h - 50 - i * 22;
                bool active = (i == 1);
                if (active) FillRect(px, w, h, 6, y - 5, 106, 17, new Color32(72, 46, 104, 255));
                FillRect(px, w, h, 14, y, 52 + ((i * 13) % 24), 5, active ? new Color32(255, 255, 255, 255) : new Color32(174, 152, 186, 255));
                if (i == 0 || i == 1 || i == 3 || i == 5)
                {
                    // Crimson unread badge pill
                    FillRect(px, w, h, 92, y - 2, 16, 10, new Color32(236, 54, 72, 255));
                    FillRect(px, w, h, 96, y + 1, 8, 4, new Color32(255, 242, 242, 255));
                }
            }

            // Top channel header + red @channel PROD INCIDENT alert banner
            FillRect(px, w, h, 118, h - 28, w - 118, 28, new Color32(28, 26, 36, 255));
            FillRect(px, w, h, 132, h - 17, 94, 6, new Color32(238, 242, 252, 255));
            FillRect(px, w, h, 128, h - 54, w - 140, 20, new Color32(142, 26, 36, 255));
            FillRect(px, w, h, 136, h - 47, 180, 6, new Color32(255, 214, 152, 255));

            // Frantic chat message blocks with colored user avatars & reaction chips
            Color32[] avatars =
            {
                new Color32(255, 122, 74, 255),
                new Color32(76, 198, 255, 255),
                new Color32(246, 78, 114, 255),
                new Color32(126, 234, 148, 255)
            };
            for (int m = 0; m < 4; m++)
            {
                int baseY = h - 88 - m * 38;
                FillRect(px, w, h, 132, baseY + 6, 18, 18, avatars[m % avatars.Length]);
                FillRect(px, w, h, 158, baseY + 18, 56 + (m * 17) % 34, 5, new Color32(242, 246, 255, 255));
                FillRect(px, w, h, 158, baseY + 8, 220 + ((m * 47) % 105), 5,
                    m == 1 ? new Color32(255, 178, 96, 255) : new Color32(178, 188, 208, 255));
                // Frantic emoji reaction pills
                FillRect(px, w, h, 158, baseY - 4, 28, 8, new Color32(46, 40, 60, 255));
                FillRect(px, w, h, 192, baseY - 4, 32, 8, new Color32(82, 34, 42, 255));
            }

            // Bottom message input bar
            FillRect(px, w, h, 130, 10, w - 144, 24, new Color32(34, 32, 44, 255));
            FillRect(px, w, h, 140, 19, 132, 5, new Color32(120, 126, 144, 255));
            FillRect(px, w, h, w - 42, 14, 22, 16, new Color32(42, 166, 116, 255));
        }

        // Variant 2: Red Server / Grafana P0 Alert Chart
        private static void PaintGrafanaAlertScreen(Color32[] px, int w, int h)
        {
            FillRect(px, w, h, 0, 0, w, h, new Color32(15, 16, 22, 255));

            // Glowing crimson P0 Outage header bar
            FillRect(px, w, h, 0, h - 28, w, 28, new Color32(148, 22, 28, 255));
            FillRect(px, w, h, 14, h - 18, 145, 7, new Color32(255, 236, 232, 255));
            FillRect(px, w, h, w - 92, h - 20, 78, 12, new Color32(255, 72, 58, 255));

            // 3 Top KPI Telemetry Tiles (CPU 99%, ERR 502, LAT 4.8s)
            Color32[] kpiAccent =
            {
                new Color32(255, 64, 56, 255),
                new Color32(255, 154, 44, 255),
                new Color32(255, 64, 56, 255)
            };
            for (int k = 0; k < 3; k++)
            {
                int kx = 14 + k * 164;
                FillRect(px, w, h, kx, h - 86, 154, 48, new Color32(24, 26, 35, 255));
                FillRect(px, w, h, kx, h - 41, 154, 3, kpiAccent[k]);
                FillRect(px, w, h, kx + 10, h - 54, 62, 5, new Color32(138, 148, 166, 255));
                FillRect(px, w, h, kx + 10, h - 74, 88, 12, kpiAccent[k]);
            }

            // Main Time-Series Alert Chart Panel
            int gx0 = 14, gy0 = 16, gw = w - 28, gh = 142;
            FillRect(px, w, h, gx0, gy0, gw, gh, new Color32(20, 22, 30, 255));
            // Subtle horizontal & vertical telemetry gridlines
            for (int g = 1; g < 5; g++)
            {
                FillRect(px, w, h, gx0, gy0 + g * (gh / 5), gw, 1, new Color32(36, 40, 52, 255));
            }
            for (int g = 1; g < 8; g++)
            {
                FillRect(px, w, h, gx0 + g * (gw / 8), gy0, 1, gh, new Color32(32, 36, 48, 255));
            }
            // Threshold alert dashed line
            for (int dx = gx0 + 4; dx < gx0 + gw - 8; dx += 14)
            {
                FillRect(px, w, h, dx, gy0 + 102, 8, 2, new Color32(220, 54, 54, 255));
            }

            // Spiking crimson error-rate & amber latency line graphs
            float[] redVals = { 0.18f, 0.22f, 0.20f, 0.28f, 0.25f, 0.42f, 0.78f, 0.94f, 0.88f, 0.96f, 0.92f, 0.98f };
            float[] ambVals = { 0.14f, 0.16f, 0.19f, 0.17f, 0.23f, 0.34f, 0.56f, 0.68f, 0.62f, 0.74f, 0.70f, 0.79f };
            int segs = redVals.Length - 1;

            for (int s = 0; s < segs; s++)
            {
                int xA = gx0 + 10 + Mathf.RoundToInt((gw - 20) * (s / (float)segs));
                int xB = gx0 + 10 + Mathf.RoundToInt((gw - 20) * ((s + 1) / (float)segs));

                int ryA = gy0 + 10 + Mathf.RoundToInt((gh - 20) * redVals[s]);
                int ryB = gy0 + 10 + Mathf.RoundToInt((gh - 20) * redVals[s + 1]);
                DrawThickLine(px, w, h, xA, ryA, xB, ryB, 4, new Color32(255, 56, 52, 255));

                int ayA = gy0 + 10 + Mathf.RoundToInt((gh - 20) * ambVals[s]);
                int ayB = gy0 + 10 + Mathf.RoundToInt((gh - 20) * ambVals[s + 1]);
                DrawThickLine(px, w, h, xA, ayA, xB, ayB, 3, new Color32(255, 174, 52, 255));
            }
        }

        // Variant 3: Sleek 2026 AI Agent / LLM Prompt Terminal
        private static void PaintAiPromptTerminalScreen(Color32[] px, int w, int h)
        {
            FillRect(px, w, h, 0, 0, w, h, new Color32(11, 16, 28, 255));

            // Top sleek AI agent header bar with glowing cyan/violet model badge
            FillRect(px, w, h, 0, h - 26, w, 26, new Color32(16, 24, 42, 255));
            FillRect(px, w, h, 16, h - 19, 108, 12, new Color32(34, 88, 132, 255));
            FillRect(px, w, h, 24, h - 15, 72, 4, new Color32(120, 244, 255, 255));
            FillRect(px, w, h, w - 84, h - 19, 66, 12, new Color32(72, 42, 128, 255));

            // User prompt pill
            FillRect(px, w, h, 148, h - 64, w - 166, 26, new Color32(26, 38, 64, 255));
            FillRect(px, w, h, 160, h - 54, 210, 6, new Color32(220, 236, 255, 255));

            // AI Agent Tool-Call Trace Card (violet border + emerald check indicator)
            FillRect(px, w, h, 22, h - 120, 326, 44, new Color32(18, 26, 44, 255));
            FillRect(px, w, h, 22, h - 120, 4, 44, new Color32(162, 110, 255, 255));
            FillRect(px, w, h, 36, h - 92, 118, 6, new Color32(188, 150, 255, 255));
            FillRect(px, w, h, 36, h - 106, 246, 5, new Color32(106, 236, 198, 255));

            // Streaming cyan-teal LLM response lines with bright active cursor block
            for (int i = 0; i < 4; i++)
            {
                int y = h - 142 - i * 16;
                int lineW = (i == 3) ? 186 : (340 - (i % 2) * 42);
                FillRect(px, w, h, 24, y, lineW, 6, new Color32(114, 226, 248, 255));
                if (i == 3)
                {
                    FillRect(px, w, h, 24 + lineW + 6, y - 1, 8, 9, new Color32(180, 255, 255, 255));
                }
            }

            // Bottom glowing cyan-accent prompt input box
            FillRect(px, w, h, 20, 12, w - 40, 30, new Color32(18, 30, 50, 255));
            FillRect(px, w, h, 20, 41, w - 40, 2, new Color32(72, 214, 255, 255));
            FillRect(px, w, h, 34, 24, 196, 6, new Color32(150, 196, 228, 255));
            FillRect(px, w, h, w - 58, 17, 28, 18, new Color32(52, 196, 245, 255));
        }

        private static Material LoadOrFallbackMat(string primaryName, string secondaryName, Color fallbackColor, float metallic, float smoothness)
        {
            string primaryPath = $"{Floor1SceneBuilder.MaterialsDir}/{primaryName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(primaryPath);
            if (mat != null) return mat;

            string secondaryPath = $"{Floor1SceneBuilder.MaterialsDir}/{secondaryName}.mat";
            mat = AssetDatabase.LoadAssetAtPath<Material>(secondaryPath);
            if (mat != null) return mat;

            if (RuntimeModelLoader.UrpLitShader == null)
                throw new InvalidOperationException($"No supported lit shader for {primaryPath}.");
            mat = RuntimeModelLoader.CreateUrpLitMaterial(fallbackColor, metallic, smoothness);
            mat.name = primaryName;
            SaveNewAsset(mat, primaryPath);
            return mat;
        }

        private static void SaveNewAsset(UnityEngine.Object asset, string path)
        {
            try
            {
                // A failed typed load does not mean the path is safe to overwrite.
                if (File.Exists(path))
                    throw new IOException($"[SceneFixesUtility] Refusing to replace existing asset: {path}");
                AssetDatabase.CreateAsset(asset, path);
                if (!AssetDatabase.Contains(asset))
                    throw new IOException($"[SceneFixesUtility] Failed to create asset: {path}");
            }
            finally
            {
                if (asset != null && !AssetDatabase.Contains(asset))
                    UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private static LayoutDto LoadLayout()
        {
            string path = Path.Combine(Application.dataPath, "Config", "Floor1_Layout.json");
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            try
            {
                return JsonUtility.FromJson<LayoutDto>(json)
                    ?? throw new InvalidDataException($"[SceneFixesUtility] Empty layout: {path}");
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"[SceneFixesUtility] Invalid layout: {path}", ex);
            }
        }

        private struct IndexedSofaLayout
        {
            public int Index;
            public Vector3 Position;
            public float JsonYaw;
        }

#pragma warning disable 0649
        [Serializable]
        private sealed class LayoutDto
        {
            public WallBayDto[] interiorWallBays;
            public OfficePropDto[] officeProps;
        }

        [Serializable]
        private sealed class WallBayDto
        {
            public float[] center;
            public float[] size;
        }

        [Serializable]
        private sealed class OfficePropDto
        {
            public string kind;
            public float[] position;
            public float rotationYawDeg;
        }
#pragma warning restore 0649
    }
}
#endif
