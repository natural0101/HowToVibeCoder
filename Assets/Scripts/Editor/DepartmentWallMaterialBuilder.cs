#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Editor
{
    /// <summary>Overrides only structural wall material slots on instantiated department architecture.</summary>
    public static class DepartmentWallMaterialBuilder
    {
        public static void Apply(GameObject wall, string id)
        {
            if (!wall) throw new ArgumentNullException(nameof(wall));
            if (EditorUtility.IsPersistent(wall)) throw new ArgumentException("Expected a wall instance, not a model asset", nameof(wall));
            bool security = id == "f4_wall";
            if (!security && id != "f3_wall") throw new ArgumentException("Unsupported wall asset", nameof(id));
            string expected = security ? "Gunmetal anodized" : "Graphite basalt";
            string path = "Assets/Materials/UpperFloors/" + (security ? "SecurityPartitionBacking" : "FintechBasaltWall") + ".asset";

            RequireAuthoredMesh(wall, id);
            var stored = AssetDatabase.LoadAssetAtPath<Material>(path);
            var renderers = wall.GetComponentsInChildren<Renderer>(true);
            Material source = null;
            foreach (var renderer in renderers)
            {
                foreach (var slot in renderer.sharedMaterials)
                {
                    // A wall that already uses the stored finish can be safely reapplied.
                    if (!slot || (slot.name != expected && slot != stored)) continue;
                    RequirePbr(slot, id);
                    source = slot;
                }
            }
            if (!source) throw new InvalidOperationException($"Expected structural wall material absent: {id} / {expected}");
            var finish = LoadOrCreatePbrCopy(source, path);
            bool gltf = UsesGltfPbr(finish);
            // Dark satin gunmetal reads through the cassette joints; matte basalt sets off the titanium trim.
            Color backing = security ? new Color(.055f, .075f, .09f) : new Color(.085f, .105f, .12f);
            float roughness = security ? .43f : .73f;
            finish.SetColor(gltf ? "baseColorFactor" : "_BaseColor", backing.gamma);
            finish.SetFloat(gltf ? "metallicFactor" : "_Metallic", security ? .62f : .04f);
            finish.SetFloat(gltf ? "roughnessFactor" : "_Smoothness", gltf ? roughness : 1f - roughness);
            EditorUtility.SetDirty(finish);
            foreach (var renderer in renderers)
            {
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!slots[i] || slots[i] == finish || slots[i].name != expected) continue;
                    slots[i] = finish;
                    changed = true;
                }
                if (!changed) continue;
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        internal static Material LoadOrCreatePbrCopy(Material source, string path)
        {
            RequirePbr(source, path);
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing)
            {
                var material = existing as Material;
                RequirePbr(material, path);
                return material;
            }

            if (File.Exists(path) || !AssetDatabase.IsValidFolder(Path.GetDirectoryName(path).Replace('\\', '/')))
                throw new InvalidOperationException("Cannot create material at " + path);
            var copy = new Material(source) { name = Path.GetFileNameWithoutExtension(path) };
            try
            {
                AssetDatabase.CreateAsset(copy, path);
                if (AssetDatabase.GetAssetPath(copy) != path) throw new InvalidOperationException("Material was not saved: " + path);
                return copy;
            }
            catch
            {
                if (!AssetDatabase.Contains(copy)) UnityEngine.Object.DestroyImmediate(copy);
                throw;
            }
        }

        internal static void RequireAuthoredMesh(GameObject model, string context, bool requirePbr = false)
        {
            if (!model) throw new InvalidOperationException("Missing model: " + context);
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            bool hasGeometry = false;
            foreach (var renderer in renderers)
            {
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
                else if (renderer is MeshRenderer) mesh = renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                else continue;

                var slots = renderer.sharedMaterials;
                if (!mesh || mesh.vertexCount == 0 || mesh.subMeshCount == 0 || slots.Length < mesh.subMeshCount)
                    throw new InvalidOperationException($"Missing mesh geometry or material slots: {context} / {renderer.name}");
                hasGeometry |= renderer.enabled;
                for (int i = 0; i < slots.Length; i++)
                {
                    string slot = $"{context} / {renderer.name}[{i}]";
                    if (requirePbr) RequirePbr(slots[i], slot);
                    else RequireAuthoredMaterial(slots[i], slot);
                }
            }
            if (!hasGeometry) throw new InvalidOperationException("No enabled mesh renderer: " + context);
        }

        internal static void RequirePbr(Material material, string context)
        {
            RequireAuthoredMaterial(material, context);
            if (UsesGltfPbr(material)) return;
            if (material.HasColor("_BaseColor") && material.HasFloat("_Metallic") && material.HasFloat("_Smoothness")) return;
            throw new InvalidOperationException($"Expected metallic/roughness PBR material: {context} / {material.name} ({material.shader.name})");
        }

        internal static bool UsesGltfPbr(Material material) =>
            material.HasColor("baseColorFactor") && material.HasFloat("metallicFactor") && material.HasFloat("roughnessFactor");

        static void RequireAuthoredMaterial(Material material, string context)
        {
            if (!material) throw new InvalidOperationException("Missing authored material: " + context);
            var shader = material.shader;
            if (!shader || !shader.isSupported || shader.name == "Hidden/InternalErrorShader" ||
                shader.name.EndsWith("/FallbackError", StringComparison.Ordinal) || shader.name.EndsWith("/MaterialError", StringComparison.Ordinal))
                throw new InvalidOperationException($"Invalid shader: {context} / {material.name}");

            var pipeline = GraphicsSettings.currentRenderPipeline;
            string path = AssetDatabase.GetAssetPath(material);
            if (material.name == "glTF-Default-Material" || material.name == "Default-Material" ||
                path == "Resources/unity_builtin_extra" || path == "Library/unity default resources" ||
                (pipeline && material == pipeline.defaultMaterial))
                throw new InvalidOperationException($"Default material is not an authored finish: {context} / {material.name}");
        }
    }
}
#endif
