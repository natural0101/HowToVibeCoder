#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Auto-ingests verified atomic .glb models delivered by the sibling 3D-generation chat
    /// from 3D_Handoff_Floor1/04_out_glb_from_3d_chat into Assets/Models/Floor1_AAA,
    /// normalizes metric scale/pivot (Y=0 at bottom), and builds composite Floor 1 prefabs.
    /// </summary>
    public static class Floor1AAAUpgradeIngestor
    {
        public const string AaaModelsDir = "Assets/Models/Floor1_AAA";
        private static string HandoffOutDir => Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "3D_Handoff_Floor1", "04_out_glb_from_3d_chat"));

        [MenuItem("HowToVibeCoder/Sync & Apply Floor 1 AAA GLBs")]
        public static int SyncIncomingGlbs()
        {
            if (!Directory.Exists(HandoffOutDir))
            {
                Debug.Log($"[Floor1AAA] Handoff output dir not found yet: {HandoffOutDir}");
                return 0;
            }

            string targetFullDir = Path.Combine(Application.dataPath, "Models", "Floor1_AAA");
            Directory.CreateDirectory(targetFullDir);

            int copied = 0;
            foreach (string srcPath in Directory.GetFiles(HandoffOutDir, "*.glb", SearchOption.TopDirectoryOnly))
            {
                string fileName = Path.GetFileName(srcPath);
                string dstPath = Path.Combine(targetFullDir, fileName);
                bool needsCopy = !File.Exists(dstPath) ||
                                 File.GetLastWriteTimeUtc(srcPath) > File.GetLastWriteTimeUtc(dstPath) ||
                                 new FileInfo(srcPath).Length != new FileInfo(dstPath).Length;
                if (needsCopy)
                {
                    File.Copy(srcPath, dstPath, overwrite: true);
                    copied++;
                    Debug.Log($"[Floor1AAA] Synced {fileName} ({new FileInfo(srcPath).Length / 1024} KB)");
                }
            }

            if (copied > 0)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            EnsureLegacyAnimationOnCharacterGlbs();
            return copied;
        }

        private static bool IsAnimatedCharacterAsset(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            return fileName.StartsWith("f1_char_", StringComparison.OrdinalIgnoreCase) ||
                   fileName.StartsWith("f1_boss_", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Forces glTFast GltfImporter importSettings.animationMethod = 1 (AnimationMethod.Legacy)
        /// on all Floor1_AAA character/boss .glb assets so embedded ActionForge/Mixamo AnimationClips
        /// import with legacy=true, wrapMode=Loop and an attached Animation component instead of an
        /// empty Mecanim Animator with no RuntimeAnimatorController.
        /// </summary>
        public static int EnsureLegacyAnimationOnCharacterGlbs()
        {
            string targetFullDir = Path.Combine(Application.dataPath, "Models", "Floor1_AAA");
            if (!Directory.Exists(targetFullDir)) return 0;

            int updated = 0;
            foreach (string fullPath in Directory.GetFiles(targetFullDir, "*.glb", SearchOption.TopDirectoryOnly))
            {
                string fileName = Path.GetFileName(fullPath);
                if (!IsAnimatedCharacterAsset(fileName)) continue;

                string assetPath = $"{AaaModelsDir}/{fileName}";
                if (AssetImporter.GetAtPath(assetPath) == null)
                {
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                }
                var importer = AssetImporter.GetAtPath(assetPath);
                if (importer == null) continue;

                var so = new SerializedObject(importer);
                var animMethodProp = so.FindProperty("importSettings.animationMethod");
                bool dirty = false;
                if (animMethodProp != null && animMethodProp.intValue != 1) // 1 = GLTFast.AnimationMethod.Legacy
                {
                    animMethodProp.intValue = 1;
                    dirty = true;
                }
                if (dirty)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(importer);
                    importer.SaveAndReimport();
                    updated++;
                    Debug.Log($"[Floor1AAA] Configured AnimationMethod.Legacy (1); preserved validated skin culling settings on {assetPath}");
                }
            }
            return updated;
        }

        public static bool HasAaaAsset(string fileName)
        {
            return LoadAaaPrefab(fileName) != null;
        }

        internal static void FinishPlanterRim(GameObject instance, string assetPath)
        {
            string rimSlot;
            string finishPath;
            switch (assetPath)
            {
                case "Assets/Models/Environment/prop_concrete_plant.glb":
                    rimSlot = "PotInnerLip";
                    finishPath = "Assets/Materials/PBR_2026/PBR_SatinBrass.mat";
                    break;
                case "Assets/Models/Environment/prop_ficus_tree.glb":
                    rimSlot = "PlanterBrassCollar";
                    finishPath = Floor1SceneBuilder.MaterialsDir + "/EntropicPatinatedBronze.mat";
                    break;
                default:
                    return;
            }

            var finish = AssetDatabase.LoadAssetAtPath<Material>(finishPath);
            if (instance && finish) ReplaceFinish(instance, rimSlot, finish);
        }

        internal static void ReplaceFinish(GameObject instance, string slotName, Material finish)
        {
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                // Change only the named submesh on this instance, never the imported GLB.
                var slots = renderer.sharedMaterials;
                int index = Array.FindIndex(slots, slot => slot && slot.name == slotName);
                if (index < 0) continue;
                slots[index] = finish;
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        private static GameObject LoadAaaPrefab(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{AaaModelsDir}/{fileName}");
        }

        /// <summary>
        /// Instantiates a Floor1_AAA .glb and normalizes its vertical height (if targetHeight > 0)
        /// and grounds its lowest renderer vertex to local Y = 0.
        /// </summary>
        public static GameObject TryInstantiateNormalized(string fileName, Transform parent, float targetHeightMeters = 0f, float yawDeg = 0f)
        {
            var prefab = LoadAaaPrefab(fileName);
            if (prefab == null) return null;

            // Normalize in holder space, independent of the destination parent's rotation and scale.
            var holder = new GameObject(Path.GetFileNameWithoutExtension(fileName));

            try
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, holder.transform);
                if (inst == null || inst.GetComponentInChildren<Renderer>(true) == null)
                {
                    Debug.LogWarning($"[Floor1AAA] No renderable instance for {fileName}.");
                    UnityEngine.Object.DestroyImmediate(holder);
                    return null;
                }
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
                inst.transform.localScale = Vector3.one;

                if (fileName.IndexOf("reception_desk", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    AutoLevelHorizontalRoll(inst);
                }

                if (IsAnimatedCharacterAsset(fileName))
                {
                    // Activate -> Sample Idle -> BakeMesh posed height -> Scale once -> Rebake -> Ground Y=0
                    inst.SetActive(true);
                    HowToVibeCoder.Core.AaaGlbMeshFixer.SampleAnimationForShowcase(inst, "idle|stand|breath", 0.35f, regroundY: false);
                    if (!HowToVibeCoder.Core.AaaGlbMeshFixer.NormalizeSkinnedHeightAndGround(inst, targetHeightMeters))
                    {
                        NormalizeBounds(inst, targetHeightMeters);
                    }
                    HowToVibeCoder.Core.AaaGlbMeshFixer.FixWindingAndMaterials(inst, fileName);
                }
                else
                {
                    NormalizeBounds(inst, targetHeightMeters);
                    // These machined assemblies carry authored winding, culling and OLED emission.
                    if (fileName != "f1_monitor_38.glb" && fileName != "f1_monitor_27_vert.glb")
                        HowToVibeCoder.Core.AaaGlbMeshFixer.FixWindingAndMaterials(inst, fileName);
                }
                if (parent != null) holder.transform.SetParent(parent, false);
                return holder;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(holder);
                throw;
            }
        }

        /// <summary>
        /// Automatically levels any perspective roll tilt baked into a reception counter mesh so its base sits
        /// strictly flat on Y=0 (auto-skips if the mesh is already leveled within 0.5 deg).
        /// </summary>
        private static void AutoLevelHorizontalRoll(GameObject inst)
        {
            var mf = inst.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            var verts = mf.sharedMesh.vertices;
            if (verts == null || verts.Length < 100) return;

            // Transform vertices into holder-local space to measure bottom-edge slope along X
            Transform rootT = inst.transform.parent;
            float minX = float.MaxValue, maxX = float.MinValue;
            var pts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = mf.transform.TransformPoint(verts[i]);
                Vector3 p = rootT != null ? rootT.InverseTransformPoint(w) : w;
                pts[i] = p;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
            }
            float spanX = maxX - minX;
            if (spanX < 0.2f) return;

            const int bins = 20;
            float x0 = minX + spanX * 0.12f;
            float x1 = maxX - spanX * 0.12f;
            float step = (x1 - x0) / bins;
            double sumX = 0, sumY = 0, sumXX = 0, sumXY = 0;
            int count = 0;
            for (int b = 0; b < bins; b++)
            {
                float lo = x0 + b * step;
                float hi = lo + step;
                float bestY = float.MaxValue;
                int hits = 0;
                for (int i = 0; i < pts.Length; i++)
                {
                    if (pts[i].x >= lo && pts[i].x < hi)
                    {
                        if (pts[i].y < bestY) bestY = pts[i].y;
                        hits++;
                    }
                }
                if (hits > 10)
                {
                    double cx = 0.5 * (lo + hi);
                    sumX += cx;
                    sumY += bestY;
                    sumXX += cx * cx;
                    sumXY += cx * bestY;
                    count++;
                }
            }
            if (count < 5) return;
            double denom = count * sumXX - sumX * sumX;
            if (Math.Abs(denom) < 1e-8) return;
            double slope = (count * sumXY - sumX * sumY) / denom;
            float tiltDeg = (float)(Math.Atan(slope) * (180.0 / Math.PI));
            if (Mathf.Abs(tiltDeg) > 0.5f && Mathf.Abs(tiltDeg) < 20f)
            {
                inst.transform.localRotation = Quaternion.Euler(0f, 0f, -tiltDeg) * inst.transform.localRotation;
                Debug.Log($"[Floor1AAA] Auto-leveled reception desk roll by {-tiltDeg:F2} deg (measured slope={tiltDeg:F2} deg)");
            }
        }

        /// <summary>
        /// Assembles the atomic AAA Programmer Workstation (empty desk + 38" curved OLED + 27" vertical
        /// + 75% keyboard + mouse + PC tower + optional ergonomic chair) whenever f1_desk_empty.glb is available.
        /// Convention matches legacy prop_workstation_full: seated user is at local -Z looking toward +Z,
        /// partition/rear edge is at local +Z, user's right hand is at local +X.
        /// </summary>
        public static GameObject TryBuildAtomicWorkstation(Transform parent, bool includeChair = true, int variantSeed = 0, bool eastWing = false)
        {
            const float deskTopY = 0.75f; // Both normalization and prop placement use workstation-local metres.
            var desk = TryInstantiateNormalized("f1_desk_empty.glb", parent, targetHeightMeters: deskTopY, yawDeg: 180f);
            if (desk == null) return null;

            var root = new GameObject("Floor1_AAA_Workstation");
            if (parent != null) root.transform.SetParent(parent, false);
            desk.transform.SetParent(root.transform, false);

            try
            {
                FurnishWorkstation(root, deskTopY, includeChair, variantSeed);
                return root;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        private static void FurnishWorkstation(GameObject root, float deskTopY, bool includeChair, int variantSeed)
        {
            // Monitors solidly inside rear walnut desktop (+Z), screens facing seated user (-Z) with zero overhang & zero overlap!
            // Keep native baked 3D monitor screens — NEVER paste floating 2D lore quads over 3D curved/vertical monitors!
            PlaceOnDesk(root.transform, "f1_monitor_38.glb", new Vector3(.04f, deskTopY, .14f), .54f, 180f);
            PlaceOnDesk(root.transform, "f1_monitor_27_vert.glb", new Vector3(-.55f, deskTopY, .10f), .58f, 200f);

            // Peripherals near user (-Z edge): 75% mechanical keyboard centered, mouse on user's right (+X)
            PlaceOnDesk(root.transform, "f1_keyboard_75.glb", new Vector3(0.02f, deskTopY, -0.15f), targetHeightMeters: 0.044f, yawDeg: 180f);
            PlaceOnDesk(root.transform, "f1_mouse.glb", new Vector3(0.32f, deskTopY, -0.15f), targetHeightMeters: 0.038f, yawDeg: 0f);

            // SFF PC tower on user's far right (+X) once delivered
            PlaceOnDesk(root.transform, "f1_pc_tower.glb", new Vector3(0.62f, deskTopY, 0.06f), targetHeightMeters: 0.44f, yawDeg: 188f);

            // Lived-in micro-accessories (RFID pass / studio headphones resting strictly ON TOP of desk surface with zero wood clipping)
            if (variantSeed % 3 == 0 && HasAaaAsset("f1_acc_vibecoder_headphones.glb"))
            {
                var hp = PlaceOnDesk(root.transform, "f1_acc_vibecoder_headphones.glb", new Vector3(-0.48f, deskTopY, -0.18f), targetHeightMeters: 0.18f, yawDeg: 0f);
                if (hp != null)
                {
                    hp.transform.localRotation = Quaternion.Euler(90f, 128f, 0f);
                    float lowest = float.PositiveInfinity;
                    foreach (var filter in hp.GetComponentsInChildren<MeshFilter>())
                    {
                        var mesh = filter.sharedMesh;
                        if (mesh == null || mesh.vertexCount == 0) continue;
                        var toDesk = root.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                        if (!mesh.isReadable)
                        {
                            // Project the mesh bounding box onto the desk's local vertical.
                            Bounds bounds = mesh.bounds;
                            Vector3 extents = bounds.extents;
                            float halfHeight = Mathf.Abs(toDesk.m10) * extents.x
                                             + Mathf.Abs(toDesk.m11) * extents.y
                                             + Mathf.Abs(toDesk.m12) * extents.z;
                            lowest = Mathf.Min(lowest, toDesk.MultiplyPoint3x4(bounds.center).y - halfHeight);
                            continue;
                        }
                        foreach (var vertex in mesh.vertices)
                            lowest = Mathf.Min(lowest, toDesk.MultiplyPoint3x4(vertex).y);
                    }
                    if (!float.IsInfinity(lowest))
                        hp.transform.localPosition += Vector3.up * (deskTopY - lowest);
                }
            }
            if (variantSeed % 2 == 1 && HasAaaAsset("f1_acc_rfid_badge.glb"))
            {
                var badge = PlaceOnDesk(root.transform, "f1_acc_rfid_badge.glb", new Vector3(0.46f, deskTopY + 0.008f, -0.18f), targetHeightMeters: 0.095f, yawDeg: 22f);
                if (badge != null) badge.transform.localRotation = Quaternion.Euler(90f, 22f, 0f);
            }

            // Atomic ergonomic mesh chair tucked naturally on the seated user side (-Z facing +Z monitors)
            if (includeChair && HasAaaAsset("f1_ergo_chair.glb"))
            {
                float jitterYaw = ((variantSeed * 37) % 19) - 9f; // subtle -9..+9 deg organic office feel
                float jitterX = (((variantSeed * 17) % 9) - 4) * 0.015f;
                var chair = TryInstantiateNormalized("f1_ergo_chair.glb", root.transform, targetHeightMeters: 1.16f, yawDeg: jitterYaw);
                if (chair != null)
                {
                    chair.transform.localPosition = new Vector3(jitterX, 0f, -0.74f);
                }
            }

        }

        private static GameObject PlaceOnDesk(Transform root, string fileName, Vector3 localPos, float targetHeightMeters, float yawDeg)
        {
            var go = TryInstantiateNormalized(fileName, root, targetHeightMeters, yawDeg);
            if (go != null)
            {
                go.transform.localPosition = localPos;
            }
            return go;
        }

        private static void NormalizeBounds(GameObject inst, float targetHeightMeters)
        {
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            if (targetHeightMeters > 0.001f && b.size.y > 0.0001f)
            {
                float scale = targetHeightMeters / b.size.y;
                inst.transform.localScale = Vector3.one * scale;
                // Recompute bounds after scale
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            }

            Vector3 anchor = inst.transform.parent != null ? inst.transform.parent.position : Vector3.zero;
            Vector3 worldOffset = new Vector3(anchor.x - b.center.x, anchor.y - b.min.y, anchor.z - b.center.z);
            inst.transform.position += worldOffset;
        }

    }
}
#endif
