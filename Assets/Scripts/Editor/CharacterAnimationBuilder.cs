#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>Connects imported GLB Idle clips without changing source assets or scene placement.</summary>
    public static partial class CharacterAnimationBuilder
    {
        const string GeneratedRoot = "Assets/Generated/CharacterAnimation";

        public static bool AttachLoopingIdle(GameObject model, string sourcePath)
        {
            if (!model || string.IsNullOrEmpty(sourcePath)) return false;
            var clips = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)).ToArray();
            var source = clips.FirstOrDefault(c => string.Equals(c.name, "Idle", StringComparison.OrdinalIgnoreCase))
                ?? clips.FirstOrDefault(c => c.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!source)
            {
                Debug.LogWarning("[CharacterAnimation] Imported Idle clip missing; character kept static: " + sourcePath);
                return false;
            }
            var animator = model.GetComponent<Animator>() ?? model.GetComponentInChildren<Animator>(true);
            if (animator && animator.runtimeAnimatorController)
            {
                string existingPath = AssetDatabase.GetAssetPath(animator.runtimeAnimatorController);
                // Preserve independently authored controllers, including future locomotion graphs.
                if (!existingPath.StartsWith(GeneratedRoot + "/", StringComparison.Ordinal)) return true;
            }
            if (!animator) animator = model.AddComponent<Animator>();

            EnsureFolder(GeneratedRoot);
            string id = Path.GetFileNameWithoutExtension(sourcePath);
            string guid = AssetDatabase.AssetPathToGUID(sourcePath);
            string suffix = string.IsNullOrEmpty(guid) ? "" : "_" + guid.Substring(0, 8);
            string clipPath = GeneratedRoot + "/" + id + suffix + "_Idle.anim";
            string controllerPath = GeneratedRoot + "/" + id + suffix + "_Idle.controller";
            var loop = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (!loop)
            {
                loop = UnityEngine.Object.Instantiate(source);
                loop.hideFlags = HideFlags.None;
                AssetDatabase.CreateAsset(loop, clipPath);
            }
            else EditorUtility.CopySerialized(source, loop);
            loop.name = id + "_Idle";
            loop.hideFlags = HideFlags.None;
            loop.legacy = false;
            loop.wrapMode = WrapMode.Loop;
            // Scene builders own the model's normalized size, grounding and facing. A source
            // clip's root Transform channels must not reset those when the Animator starts.
            foreach (var binding in AnimationUtility.GetCurveBindings(loop))
                if (binding.path.Length == 0 && binding.type == typeof(Transform) &&
                    (binding.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal) ||
                     binding.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal) ||
                     binding.propertyName.StartsWith("m_LocalScale", StringComparison.Ordinal) ||
                     binding.propertyName.StartsWith("localEulerAngles", StringComparison.Ordinal)))
                    AnimationUtility.SetEditorCurve(loop, binding, null);
            var settings = AnimationUtility.GetAnimationClipSettings(loop);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(loop, settings);
            loop.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(loop);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle");
            if (!state) state = machine.AddState("Idle");
            state.motion = loop;
            state.speed = 1f;
            state.writeDefaultValues = false;
            machine.defaultState = state;
            EditorUtility.SetDirty(state); EditorUtility.SetDirty(machine); EditorUtility.SetDirty(controller);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            EditorUtility.SetDirty(animator);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            return true;
        }

        public static void FitActualGeometry(GameObject model, Vector3 foot, float height, bool grounded = true)
        {
            if (!model) throw new ArgumentNullException(nameof(model));
            if (!float.IsFinite(height) || height <= 0f) throw new ArgumentOutOfRangeException(nameof(height));
            if (grounded && !float.IsFinite(foot.y)) throw new ArgumentOutOfRangeException(nameof(foot));
            // Skinned renderer bounds include a conservative import margin. Fit the posed
            // vertices themselves so footwear stays on the floor and authored height is exact.
            var animator = model.GetComponentInChildren<Animator>(true);
            var clip = animator && animator.runtimeAnimatorController
                ? animator.runtimeAnimatorController.animationClips.FirstOrDefault() : null;
            if (clip) clip.SampleAnimation(animator.gameObject, 0);
            Bounds bounds = GeometryBounds(model);
            if (!float.IsFinite(bounds.size.y) || bounds.size.y <= 0f)
                throw new InvalidOperationException("Character has no measurable height: " + model.name);

            var pivot = model.transform.position;
            float factor = height / bounds.size.y;
            Vector3 scale = model.transform.localScale * factor;
            if (!FiniteVector(scale) || factor <= 0f)
                throw new InvalidOperationException("Character scale is out of range: " + model.name);
            if (grounded)
            {
                // Uniform scaling about the pivot multiplies the posed foot offset by the same factor.
                pivot.y = foot.y - (bounds.min.y - pivot.y) * factor;
                if (!FiniteVector(pivot))
                    throw new InvalidOperationException("Character grounding is out of range: " + model.name);
            }
            model.transform.localScale = scale;
            if (grounded) model.transform.position = pivot;
        }

        static bool FiniteVector(Vector3 value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

        static Bounds GeometryBounds(GameObject model)
        {
            // A prefab may already have authored LODs. A distant proxy must not determine
            // the height or foot position, but a renderer shared with LOD0 still counts.
            var farOnly = new HashSet<Renderer>();
            foreach (var group in model.GetComponentsInChildren<LODGroup>(true))
            {
                var levels = group.GetLODs();
                if (levels.Length < 2) continue;
                var levelZero = new HashSet<Renderer>(levels[0].renderers);
                foreach (var level in levels.Skip(1))
                    foreach (var renderer in level.renderers)
                        if (renderer && !levelZero.Contains(renderer)) farOnly.Add(renderer);
            }
            bool first = true;
            Bounds bounds = default;
            var vertices = new List<Vector3>();
            void Include(Transform frame, Mesh mesh)
            {
                mesh.GetVertices(vertices);
                foreach (var vertex in vertices)
                {
                    Vector3 world = frame.TransformPoint(vertex);
                    if (!FiniteVector(world))
                        throw new InvalidOperationException("Non-finite character geometry: " + frame.name);
                    if (first) { bounds = new Bounds(world, Vector3.zero); first = false; }
                    else bounds.Encapsulate(world);
                }
            }
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.sharedMesh || farOnly.Contains(renderer)) continue;
                var mesh = new Mesh();
                try { renderer.BakeMesh(mesh); Include(renderer.transform, mesh); }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
            }
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && filter.TryGetComponent<MeshRenderer>(out var renderer) && !farOnly.Contains(renderer))
                    Include(filter.transform, filter.sharedMesh);
            if (first) throw new InvalidOperationException("Character has no readable geometry: " + model.name);
            return bounds;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
