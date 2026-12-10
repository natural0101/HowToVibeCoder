#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static partial class CharacterAnimationBuilder
    {
        // Call after fitting LOD0. Both meshes inherit exactly the same scale and grounding.
        public static bool AttachNativeLod(GameObject model, string sourcePath)
        {
            if (!model || string.IsNullOrEmpty(sourcePath)) return false;
            if (model.GetComponentInChildren<LODGroup>(true)) return false;
            string lowPath = Path.ChangeExtension(sourcePath, null) + "_lod1.glb";
            var lowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(lowPath);
            if (!lowPrefab || lowPrefab.GetComponentInChildren<LODGroup>(true)) return false;
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (!reference) return false;
            // Particle systems, trails and other character effects must survive mesh LOD switches.
            var highRenderers = model.GetComponentsInChildren<Renderer>(true)
                .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            var referenceSkins = reference.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (highRenderers.Length == 0 || referenceSkins.Length == 0) return false;
            GameObject low = null;
            LODGroup group = null;
            try
            {
                low = (GameObject)PrefabUtility.InstantiatePrefab(lowPrefab, model.transform);
                PrefabUtility.UnpackPrefabInstance(low, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                low.name = "NativeLOD1";
                low.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                low.transform.localScale = Vector3.one;
                foreach (var animator in low.GetComponentsInChildren<Animator>(true))
                    UnityEngine.Object.DestroyImmediate(animator);
                foreach (var animation in low.GetComponentsInChildren<Animation>(true))
                    UnityEngine.Object.DestroyImmediate(animation);
                var skins = low.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skins.Length == 0 || low.GetComponentsInChildren<Renderer>(true).Length != skins.Length)
                    throw new InvalidOperationException("Native LOD must contain skinned renderers only.");
                var remap = new Dictionary<Transform, (Transform reference, Transform live)>();
                (Transform reference, Transform live) MapBone(Transform bone)
                {
                    if (!bone || !bone.IsChildOf(low.transform))
                        throw new InvalidOperationException("Missing bone or bone outside the LOD prefab.");
                    if (remap.TryGetValue(bone, out var cached)) return cached;

                    var master = FindNativeBone(bone, low.transform, reference.transform);
                    var live = FindUniqueNativePath(master, reference.transform, model.transform);
                    if (!live || live.IsChildOf(low.transform))
                        throw new InvalidOperationException("Live LOD0 bone missing: " + master.name);
                    // LOD0 may already be posed. Compare the two prefabs in their rest frames.
                    var a = reference.transform.worldToLocalMatrix * master.localToWorldMatrix;
                    var b = low.transform.worldToLocalMatrix * bone.localToWorldMatrix;
                    if (!NativeMatricesMatch(a, b))
                        throw new InvalidOperationException("REST frame mismatch: " + bone.name);
                    return remap[bone] = (master, live);
                }

                var plans = new List<(SkinnedMeshRenderer skin, Transform[] bones, Transform root)>();
                foreach (var skin in skins)
                {
                    var sourceBones = skin.bones;
                    ValidateNativeWeights(skin.sharedMesh, sourceBones.Length);
                    var mapped = new Transform[sourceBones.Length];
                    var referenceBones = new Transform[sourceBones.Length];
                    var usedBones = new HashSet<Transform>();
                    for (int i = 0; i < sourceBones.Length; i++)
                    {
                        var binding = MapBone(sourceBones[i]);
                        if (!usedBones.Add(binding.live))
                            throw new InvalidOperationException("Multiple LOD joints map to " + binding.live.name);
                        referenceBones[i] = binding.reference;
                        mapped[i] = binding.live;
                    }
                    ValidateNativeBindposes(skin, low.transform, referenceSkins, reference.transform, referenceBones);
                    Transform root = skin.rootBone ? MapBone(skin.rootBone).live : null;
                    plans.Add((skin, mapped, root));
                }
                // Commit only after every skin validates. Native bindposes and weights are not changed.
                foreach (var plan in plans)
                {
                    plan.skin.bones = plan.bones;
                    plan.skin.rootBone = plan.root;
                    // Preserve the imported bounds-audited policy. Native bone remap alone does not
                    // prove that localBounds contain every actual controller pose.
                }
                PreserveJointSkinning(low);
                foreach (var bone in remap.Keys.Where(b => b != low.transform && !remap.ContainsKey(b.parent)).ToArray())
                    if (bone && bone.GetComponentsInChildren<Renderer>(true).Length == 0)
                        UnityEngine.Object.DestroyImmediate(bone.gameObject);
                group = model.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.None;
                group.animateCrossFading = false;
                // Keep the full silhouette to about 119 px at 1080p (LOD bias 1).
                // Beyond that, use the authored far mesh without fading or culling the character.
                group.SetLODs(new[] { new LOD(.11f, highRenderers), new LOD(0f, skins.Cast<Renderer>().ToArray()) });
                group.RecalculateBounds();
                EditorUtility.SetDirty(model);
                return true;
            }
            catch (Exception exception)
            {
                if (group) UnityEngine.Object.DestroyImmediate(group);
                if (low) UnityEngine.Object.DestroyImmediate(low);
                Debug.LogWarning("[CharacterAnimation] Native LOD rejected; LOD0 preserved: " + lowPath + " — " + exception.Message);
                return false;
            }
        }

        static Transform FindNativeBone(Transform bone, Transform lowRoot, Transform highRoot)
        {
            var exact = FindUniqueNativePath(bone, lowRoot, highRoot);
            if (exact) return exact;
            var names = highRoot.GetComponentsInChildren<Transform>(true).Where(t => t.name == bone.name).ToArray();
            if (names.Length == 1) return names[0];
            throw new InvalidOperationException("Missing or ambiguous bone: " + bone.name);
        }

        // Transform.Find silently chooses the first sibling with the requested name.
        static Transform FindUniqueNativePath(Transform bone, Transform sourceRoot, Transform targetRoot)
        {
            if (bone == sourceRoot) return targetRoot;
            var parent = FindUniqueNativePath(bone.parent, sourceRoot, targetRoot);
            if (!parent) return null;
            Transform match = null;
            foreach (Transform child in parent)
            {
                if (child.name != bone.name) continue;
                if (match) throw new InvalidOperationException("Ambiguous bone path at " + child.name);
                match = child;
            }
            return match;
        }

        static bool NativeMatricesMatch(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (float.IsNaN(a[i]) || float.IsInfinity(a[i]) || float.IsNaN(b[i]) || float.IsInfinity(b[i]) || Mathf.Abs(a[i] - b[i]) > .0002f)
                    return false;
            return true;
        }

        static void ValidateNativeWeights(Mesh mesh, int boneCount)
        {
            if (!mesh || mesh.vertexCount == 0 || mesh.bindposeCount != boneCount || boneCount == 0)
                throw new InvalidOperationException("Bone/bindpose count mismatch.");
            // These are borrowed mesh-memory views, not owned NativeArrays; do not Dispose them.
            var counts = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            {
                if (counts.Length != mesh.vertexCount) throw new InvalidOperationException("Missing vertex weights.");
                int cursor = 0;
                foreach (byte count in counts)
                {
                    if (count == 0) throw new InvalidOperationException("Unweighted vertex.");
                    float sum = 0;
                    for (int i = 0; i < count; i++)
                    {
                        if (cursor >= weights.Length) throw new InvalidOperationException("Weight buffer truncated.");
                        var weight = weights[cursor++];
                        if (weight.boneIndex < 0 || weight.boneIndex >= boneCount ||
                            float.IsNaN(weight.weight) || float.IsInfinity(weight.weight) || weight.weight < 0)
                            throw new InvalidOperationException("Invalid bone weight.");
                        sum += weight.weight;
                    }
                    if (Mathf.Abs(sum - 1) > .002f) throw new InvalidOperationException("Non-normalized vertex weights.");
                }
                if (cursor != weights.Length) throw new InvalidOperationException("Weight buffer length mismatch.");
            }
        }

        static void ValidateNativeBindposes(SkinnedMeshRenderer lowSkin, Transform lowRoot,
            SkinnedMeshRenderer[] highSkins, Transform highRoot, Transform[] mappedReferenceBones)
        {
            var lowBind = lowSkin.sharedMesh.bindposes;
            var lowFrame = lowRoot.worldToLocalMatrix * lowSkin.transform.localToWorldMatrix;
            foreach (var high in highSkins)
            {
                if (!high.sharedMesh) continue;
                var highBones = high.bones;
                var highBind = high.sharedMesh.bindposes;
                if (highBind.Length != highBones.Length) continue;
                var highFrame = highRoot.worldToLocalMatrix * high.transform.localToWorldMatrix;
                var meshFrameChange = highFrame.inverse * lowFrame;
                bool compatible = true;
                for (int i = 0; i < mappedReferenceBones.Length; i++)
                {
                    int index = Array.IndexOf(highBones, mappedReferenceBones[i]);
                    if (index < 0 || !NativeMatricesMatch(lowBind[i], highBind[index] * meshFrameChange))
                    { compatible = false; break; }
                }
                if (compatible) return;
            }
            throw new InvalidOperationException("LOD bindposes differ from the master rig.");
        }
    }
}
#endif
