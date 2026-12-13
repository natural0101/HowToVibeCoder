#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // One static batch per floor. The penumbra is the same soft contact material
    // as the lobby, fitted to the plinths, not the overhanging monitor banks.
    internal static class OfficeGrounding
    {
        public static void Bake(Scene scene, int floor)
        {
            string label = "Floor" + floor + "FixtureContacts";
            string path = "Assets/Materials/Generated/" + label + ".asset";
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/FurnitureContactShadowAO.mat");
            if (!mat) throw new FileNotFoundException("Missing lobby contact material");
            var roots = scene.GetRootGameObjects();
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            void Patch(Transform t, float x, float width, float depth, float floorHeight = 0f, float z = 0f)
            {
                var origin = t.TransformPoint(x, 0, z);
                if (Mathf.Abs(origin.y) > .04f) return;
                origin.y = floorHeight + .005f;
                Vector3 side = t.right * (width * .5f), front = t.forward * (depth * .5f);
                int i = vertices.Count;
                vertices.Add(origin - side - front);
                vertices.Add(origin - side + front);
                vertices.Add(origin + side + front);
                vertices.Add(origin + side - front);
                uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
                indices.AddRange(new[] { i, i+1, i+2, i, i+2, i+3 });
            }
            foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>()))
            {
                switch (t.name)
                {
                    case "f4_contract_lectern" when floor == 4:
                        bool onIsland = Mathf.Abs(t.position.x + 13f) < 2 && Mathf.Abs(t.position.z - 13.72f) < 2;
                        Patch(t, 0, 1.14f, 1.05f, onIsland ? .008f : 0f);
                        break;
                    case "f2_lounge_sofa" when floor == 4 && t.position.x < -17:
                        Patch(t, 0, 3.58f, 1.65f, .008f);
                        break;
                    case "f2_low_table" when floor == 4 && t.position.x < -17:
                        Patch(t, -.59f, .67f, 1.06f, .008f);
                        Patch(t, .59f, .67f, 1.06f, .008f);
                        break;
                    case "f4_archive_cabinet" when floor == 4 && t.position.x < -17:
                        Patch(t, 0, 1.76f, 1.16f);
                        break;
                    case "f1_desk_empty" when floor == 3:
                        Patch(t, -.74f, .74f, 1.36f);
                        Patch(t, .74f, .74f, 1.36f); break;
                    case "f2_credenza" when floor == 3: Patch(t, 0, 3.34f, 1.36f); break;
                    case "prop_server_cart" when floor == 3: Patch(t, 0, 1.43f, 1.24f); break;
                    case "f1_ergo_chair" when floor == 3:
                        Patch(t, 0, 1.62f, 1.48f, 0, .1f); break;
                    case "pachira_aquatica_01" when floor == 3:
                    case "calathea_orbifolia_01" when floor == 3:
                        Patch(t, 0, 1.08f, 1.03f); break;
                    case "f3_hr_kristina" when floor == 3:
                        Patch(t, 0, .94f, .84f); break;
                    case "f3_gpu_rack": Patch(t, 0, 3.32f, 3.08f); break;
                    case "f3_power_cabinet": Patch(t, 0, 2.8f, 1.65f); break;
                    case "f3_trading_terminal_0":
                    case "f3_trading_terminal_1":
                        Patch(t, -1.2f, .86f, 2.1f);
                        Patch(t,  1.2f, .86f, 2.1f);
                        break;
                    case "f2_product_board" when floor == 2:
                        Patch(t, -.62f, .46f, .94f, 0, -.05f);
                        Patch(t,  .62f, .46f, .94f, 0, -.05f);
                        break;
                    case "f2_pitch_bench" when floor == 2:
                        // Five steel feet along the curved seat. The oak is 15 mm above the slab.
                        Patch(t, 0, .92f, .97f, .015f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Patch(t, side * 1.33f, .92f, .95f, .015f, -.17f);
                            Patch(t, side * 2.54f, .92f, .95f, .015f, -.715f);
                        }
                        break;
                    case "f1_desk_empty" when floor == 2 && Mathf.Abs(t.position.z + 20) < .02f && Mathf.Abs(t.position.x) < 3:
                        Patch(t, -.74f, .7f, 1.38f, .015f);
                        Patch(t,  .74f, .7f, 1.38f, .015f);
                        break;
                    case "f2_beanbag": Patch(t, 0, 1.94f, 1.65f, .02f); break;
                    case "f2_linen_console": Patch(t, 0, 2.45f, .94f, .02f); break;
                    case "f2_archive_cabinet": Patch(t, 0, 3.98f, 1.75f); break;
                    case "f2_taxelle_reception_counter": Patch(t, 0, 8.2f, 3.25f); break;
                    case "f2_matcha_bar": Patch(t, 0, 7.8f, 3.15f); break;
                }
            }
            if (indices.Count == 0) throw new InvalidDataException("No floor fixtures: " + scene.name);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh { name = label };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            var batch = roots.SingleOrDefault(r => r.name == label);
            if (!batch) batch = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            batch.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = batch.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Debug.Log($"[OfficeGrounding] {label}: {vertices.Count/4} contacts");
        }
    }
}
#endif
