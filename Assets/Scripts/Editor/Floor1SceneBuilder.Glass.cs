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
        static void AddGlassPrivacyBands(Transform owner, Vector3 paneCenter, Vector3 paneSize, float centerAboveFloor, Material film)
        {
            var scale = owner.lossyScale;
            float filmWidth = paneSize.x - Mathf.Min(.024f, paneSize.x * .1f);

            void Band(string name, float elevation, float height)
            {
                float y = elevation - centerAboveFloor;
                if (Mathf.Abs(y) + height * .5f > paneSize.y * .5f) return;

                // A millimetre clear of each glass face; keep film dimensions in metres on scaled CAD meshes.
                var band = CreateBoxMesh(owner, name, paneCenter + owner.up * y,
                    new Vector3(filmWidth / scale.x, height / scale.y, (paneSize.z + .002f) / scale.z), film, false);
                var renderer = band.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.sortingOrder = 1;
            }

            Band("FrostedAmberCautionBand", 1.47f, .20f);
            Band("FrostedAmberPinStripe", 1.62f, .022f);
        }

        static void InstallGlass(Transform parent, string name, Vector3 center, float width, float height, float yaw,
            Dictionary<string, Material> mats, Material film)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            if (!(width > 0f) || float.IsInfinity(width)) throw new ArgumentOutOfRangeException(nameof(width));
            if (!(height > 0f) || float.IsInfinity(height)) throw new ArgumentOutOfRangeException(nameof(height));
            if (!film || mats == null || !mats.TryGetValue("architectural_glass", out var face) || !face ||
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
                // All F1 openings share the finished-floor datum (world y = 0), not the same sill height.
                AddGlassPrivacyBands(intactRoot, center, new Vector3(width, height, bounds.size.z), center.y, film);
            }
            catch
            {
                Object.DestroyImmediate(panel.gameObject);
                throw;
            }
        }
    }
}
