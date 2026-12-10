using System;
using System.Collections.Generic;
using HowToVibeCoder.EnvironmentFX;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor1SceneBuilder
    {
        static void InstallGlass(Transform parent, string name, Vector3 center, float width, float height, float yaw, Dictionary<string, Material> mats)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            if (!(width > 0f) || float.IsInfinity(width)) throw new ArgumentOutOfRangeException(nameof(width));
            if (!(height > 0f) || float.IsInfinity(height)) throw new ArgumentOutOfRangeException(nameof(height));
            if (mats == null || !mats.TryGetValue("architectural_glass", out var face) || !face ||
                !mats.TryGetValue("glass_edge", out var edge) || !edge)
                throw new InvalidOperationException($"Missing glass materials for {name}.");

            var panel = new GameObject(name).AddComponent<BreakableGlassPanel>();
            try
            {
                GameObject Model(string state)
                {
                    string path = $"Assets/Models/Floor1_CAD/Glass/f1_glass_pane_{state}.glb";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (!prefab) throw new InvalidOperationException("Missing glass model " + path);
                    var model = Object.Instantiate(prefab, panel.transform, false);
                    foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                    {
                        var slots = renderer.sharedMaterials;
                        for (int i = 0; i < slots.Length; i++)
                            slots[i] = slots[i] && slots[i].name.StartsWith("GlassEdge", StringComparison.Ordinal) ? edge : face;
                        renderer.sharedMaterials = slots;
                    }
                    return model;
                }

                panel.Intact = Model("intact");
                panel.Fracture = Model("shattered");

                // Both CAD states share a root coordinate system. Measure before placing or
                // rotating the panel so the box stays tight even for a quarter-turned door.
                var intactRoot = panel.Intact.transform;
                intactRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                intactRoot.localScale = Vector3.one;
                var renderers = panel.Intact.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) throw new InvalidOperationException($"Missing intact glass geometry for {name}.");
                var bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (bounds.size.x <= 0f || bounds.size.y <= 0f || bounds.size.z <= 0f)
                    throw new InvalidOperationException($"Empty intact glass bounds for {name}.");
                var collider = panel.Intact.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = bounds.size;

                var scale = new Vector3(width / bounds.size.x, height / bounds.size.y, 1f);
                var offset = -Vector3.Scale(bounds.center, scale);
                intactRoot.localScale = scale;
                intactRoot.localPosition = offset;
                panel.Fracture.transform.localScale = scale;
                panel.Fracture.transform.SetLocalPositionAndRotation(offset, Quaternion.identity);
                bool hasDynamicShards = false;
                foreach (var mesh in panel.Fracture.GetComponentsInChildren<MeshFilter>())
                {
                    bool rim = mesh.name.StartsWith("Shard_Rim_", StringComparison.Ordinal);
                    bool dynamicShard = mesh.name.StartsWith("Shard_Dynamic_", StringComparison.Ordinal);
                    if (!rim && !dynamicShard) continue;
                    if (!mesh.sharedMesh) throw new InvalidOperationException($"Missing shard mesh for {name}/{mesh.name}.");
                    if (rim) mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                    hasDynamicShards |= dynamicShard;
                }
                if (!hasDynamicShards) throw new InvalidOperationException($"No breakable shards in {name}.");
                panel.Fracture.SetActive(false);
                panel.transform.SetPositionAndRotation(center, Quaternion.Euler(0, yaw, 0));
                panel.transform.SetParent(parent, true);
            }
            catch
            {
                Object.DestroyImmediate(panel.gameObject);
                throw;
            }
        }
    }
}
