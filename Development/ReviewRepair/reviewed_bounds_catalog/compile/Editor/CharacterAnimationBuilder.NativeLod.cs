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
            if (!lowPrefab) return false;
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (!reference) return false;
            var highRenderers = model.GetComponentsInChildren<Renderer>(true);
            var referenceSkins = reference.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            GameObject low = null;
            LODGroup group = null;
            try
            {
                low = (GameObject)PrefabUtility.InstantiatePrefab(lowPrefab, model.transform);
                HowToVibeCoder.Core.ReviewedSkinBoundsCatalog.Apply(low,lowPrefab);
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
                var oldBones = new HashSet<Transform>();
                var plans = new List<(SkinnedMeshRenderer skin, Transform[] bones, Transform root)>();
                foreach (var skin in skins)
                {
                    ValidateNativeWeights(skin);
                    var sourceBones = skin.bones;
                    var mapped = new Transform[sourceBones.Length];
                    var referenceBones = new Transform[sourceBones.Length];
                    for (int i = 0; i < sourceBones.Length; i++)
                    {
                        if (!sourceBones[i]) throw new InvalidOperationException("Missing LOD bone.");
                        oldBones.Add(sourceBones[i]);
                        referenceBones[i] = FindNativeBone(sourceBones[i], low.transform, reference.transform);
                        string path = AnimationUtility.CalculateTransformPath(referenceBones[i], reference.transform);
                        mapped[i] = path.Length == 0 ? model.transform : model.transform.Find(path);
                        if (!mapped[i]) throw new InvalidOperationException("Live LOD0 bone missing: " + path);
                        // LOD0 is posed. Its untouched prefab supplies the REST frame for validation.
                        var a = reference.transform.worldToLocalMatrix * referenceBones[i].localToWorldMatrix;
                        var b = low.transform.worldToLocalMatrix * sourceBones[i].localToWorldMatrix;
                        if (!NativeMatricesMatch(a, b))
                            throw new InvalidOperationException("REST frame mismatch: " + path);
                    }
                    ValidateNativeBindposes(skin, low.transform, referenceSkins, reference.transform, referenceBones);
                    Transform root = null;
                    if (skin.rootBone)
                    {
                        var refRoot = FindNativeBone(skin.rootBone, low.transform, reference.transform);
                        string path = AnimationUtility.CalculateTransformPath(refRoot, reference.transform);
                        root = path.Length == 0 ? model.transform : model.transform.Find(path);
                        if (!root) throw new InvalidOperationException("Live rootBone missing: " + path);
                    }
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
                foreach (var bone in oldBones.Where(b => b && (!b.parent || !oldBones.Contains(b.parent))).ToArray())
                    if (bone.GetComponentsInChildren<Renderer>(true).Length == 0)
                        UnityEngine.Object.DestroyImmediate(bone.gameObject);
                group = model.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.None;
                group.animateCrossFading = false;
                // Avoid unsupported material crossfading and keep distant quest characters visible.
                group.SetLODs(new[] { new LOD(.18f, highRenderers), new LOD(0f, skins.Cast<Renderer>().ToArray()) });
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
            string path = AnimationUtility.CalculateTransformPath(bone, lowRoot);
            var exact = path.Length == 0 ? highRoot : highRoot.Find(path);
            if (exact) return exact;
            var names = highRoot.GetComponentsInChildren<Transform>(true).Where(t => t.name == bone.name).ToArray();
            if (names.Length == 1) return names[0];
            throw new InvalidOperationException("Missing or ambiguous bone: " + path);
        }

        static bool NativeMatricesMatch(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (float.IsNaN(a[i]) || float.IsInfinity(a[i]) || float.IsNaN(b[i]) || float.IsInfinity(b[i]) || Mathf.Abs(a[i] - b[i]) > .0002f)
                    return false;
            return true;
        }

        static void ValidateNativeWeights(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            if (!mesh || mesh.bindposes.Length != skin.bones.Length || skin.bones.Length == 0)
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
                        if (weight.boneIndex < 0 || weight.boneIndex >= skin.bones.Length ||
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
