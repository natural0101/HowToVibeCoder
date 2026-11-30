using UnityEditor;
using UnityEngine;
using HowToVibeCoder.EnvironmentFX;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor1SceneBuilder
    {
        static void InstallGlass(Transform parent, string name, Vector3 center, float width, float height, float yaw, System.Collections.Generic.Dictionary<string, Material> mats)
        {
            var panel = new GameObject(name).AddComponent<BreakableGlassPanel>();
            panel.transform.SetParent(parent, false);
            panel.transform.localPosition = center;
            panel.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            GameObject Model(string state)
            {
                string path = $"Assets/Models/Floor1_CAD/Glass/f1_glass_pane_{state}.glb";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new System.InvalidOperationException("Missing glass model " + path);
                var model = Object.Instantiate(prefab, panel.transform, false);
                model.transform.localScale = new Vector3(width, height, 1f);
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = mats[slots[i].name.StartsWith("GlassEdge", System.StringComparison.Ordinal) ? "glass_edge" : "architectural_glass"];
                    renderer.sharedMaterials = slots;
                }
                return model;
            }
            panel.Intact = Model("intact");
            panel.Intact.AddComponent<BoxCollider>().size = new Vector3(1, 1, .01f);
            panel.Fracture = Model("shattered");
            foreach (var mesh in panel.Fracture.GetComponentsInChildren<MeshFilter>())
                if (mesh.name.StartsWith("Shard_Rim_", System.StringComparison.Ordinal))
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
            panel.Fracture.SetActive(false);
        }
    }
}
