#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // One bound broadloom insert, not a collision surface or a new navigation layer.
    public static class ArchiveRug
    {
        const string Name = "Archive broadloom";
        const string Asset = "Assets/Materials/Floor2Arrival/ArchiveBroadloom.asset";
        const string Source = "Assets/Materials/PBR_2026/PBR_MeetingRug.mat";
        const float HalfWidth = 3.60f, HalfDepth = 1.60f, Radius = .065f;
        const int Steps = 6, Count = 4 * (Steps + 1);

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException(Name + ": " + detail);
        }

        static void Profile(Mesh mesh)
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var field = new List<int>();
            var binding = new List<int>();
            void Vertex(float x, float y, float z)
            {
                points.Add(new Vector3(x, y, z));
                uv.Add(new Vector2(x + HalfWidth, z + HalfDepth)); // one repeat per metre
            }
            void Ring(float inset, float y, List<int> band)
            {
                int start = points.Count;
                for (int i = 0; i < Count; ++i)
                {
                    int corner = i / (Steps + 1);
                    float angle = (corner + (i % (Steps + 1)) / (float)Steps) * Mathf.PI * .5f;
                    float x = (corner == 0 || corner == 3 ? 1 : -1) * (HalfWidth - Radius);
                    float z = (corner < 2 ? 1 : -1) * (HalfDepth - Radius);
                    Vertex(x + Mathf.Cos(angle) * (Radius - inset), y, z + Mathf.Sin(angle) * (Radius - inset));
                    if (start == 0) continue;
                    int a = start + i, b = start + (i + 1) % Count;
                    band.AddRange(new[] { a - Count, a, b - Count, b - Count, a, b });
                }
            }

            // Rounded binding, a shallow compression seam, then an uninterrupted pile.
            Ring(0, .0005f, binding);
            Ring(.004f, .006f, binding);
            Ring(.010f, .0075f, binding);
            Ring(.036f, .0075f, binding);
            Ring(.040f, .0055f, binding);
            Ring(.044f, .008f, field);
            Ring(.055f, .008f, field);
            int hub = points.Count;
            Vertex(0, .008f, 0);
            for (int i = 0; i < Count; i++)
                field.AddRange(new[] { hub, hub - Count + (i + 1) % Count, hub - Count + i });
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(field, 0);
            mesh.SetTriangles(binding, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }

        static Mesh Finish(out Material[] slots)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(Source);
            Require(source && source.GetTexture("_BaseMap") && source.GetTexture("_BumpMap") &&
                source.GetTexture("_OcclusionMap"), "missing broadloom maps");
            var contents = File.Exists(Asset) ? AssetDatabase.LoadAllAssetsAtPath(Asset) : Array.Empty<UnityEngine.Object>();
            var mesh = contents.OfType<Mesh>().SingleOrDefault();
            string meshName = Path.GetFileNameWithoutExtension(Asset);
            Require(!File.Exists(Asset) || (mesh && mesh.name == meshName), "unexpected existing asset");
            if (!mesh)
            {
                mesh = new Mesh { name = meshName };
                AssetDatabase.CreateAsset(mesh, Asset);
            }
            Material Weave(string id, Color tint)
            {
                var mat = contents.OfType<Material>().SingleOrDefault(m => m.name == id);
                if (!mat)
                {
                    mat = new Material(source) { name = id };
                    AssetDatabase.AddObjectToAsset(mat, mesh);
                }
                else
                {
                    mat.shader = source.shader;
                    mat.CopyPropertiesFromMaterial(source);
                }
                foreach (string map in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_OcclusionMap" })
                {
                    mat.SetTextureScale(map, Vector2.one);
                    mat.SetTextureOffset(map, Vector2.zero);
                }
                mat.SetColor("_BaseColor", tint);
                mat.SetColor("_Color", tint);
                mat.SetFloat("_OcclusionStrength", .42f);
                mat.SetFloat("_Smoothness", .07f);
                EditorUtility.SetDirty(mat);
                return mat;
            }
            Profile(mesh);
            slots = new[] { Weave("Sage wool", new Color32(124, 160, 169, 255)),
                Weave("Bound edge", new Color32(91, 118, 125, 255)) };
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            return mesh;
        }

        internal static void Fit(Transform frame)
        {
            Require(!Application.isPlaying && frame && frame.name == "f2_filing_case" &&
                frame.gameObject.scene == SceneManager.GetActiveScene(), "expected filing case in active editor scene");
            var parent = frame.parent;
            var rug = parent.Cast<Transform>().SingleOrDefault(t => t.name == Name);
            var mesh = Finish(out var slots);
            if (!rug)
            {
                rug = new GameObject(Name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                rug.SetParent(parent, false);
            }
            rug.SetPositionAndRotation(frame.position + frame.forward * 1.25f, frame.rotation);
            rug.localScale = Vector3.one;
            rug.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = rug.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = slots;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(rug.gameObject, 0);
            Floor2StanleyBakeOverhaul.UseBakedProbes(renderer);
            Verify(parent);
        }

        static void Verify(Transform parent)
        {
            var rug = parent.Cast<Transform>().Single(t => t.name == Name);
            var renderer = rug.GetComponent<MeshRenderer>();
            var b = renderer.bounds;
            Require(rug.gameObject.activeInHierarchy && renderer.enabled &&
                !rug.GetComponentInChildren<Collider>(true) && !rug.GetComponentInChildren<Rigidbody>(true), "non-physical fit");
            Require(Vector3.Distance(b.min, new Vector3(-19.20f, .0005f, -4.35f)) < .001f &&
                Vector3.Distance(b.max, new Vector3(-12f, .008f, -1.15f)) < .001f, "aisle or floor clearance");
            Require(AssetDatabase.GetAssetPath(rug.GetComponent<MeshFilter>().sharedMesh) == Asset &&
                renderer.sharedMaterials.Length == 2 && renderer.sharedMaterials.All(m =>
                m && AssetDatabase.GetAssetPath(m) == Asset && m.GetTexture("_BaseMap") &&
                m.GetTextureScale("_BaseMap") == Vector2.one), "material binding");
        }

        public static void Refresh()
        {
            Require(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch only");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor changes");
            Transform Props(Scene scene) => scene.GetRootGameObjects().Single(o => o.name == "Floor2_HR_Props").transform;
            var active = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            Fit(Props(active).Find("f2_filing_case"));
            EditorSceneManager.MarkSceneDirty(active);
            if (!EditorSceneManager.SaveScene(active)) throw new IOException(active.path);
            Verify(Props(EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath)));
            Debug.Log("ARCHIVE_BROADLOOM_OK");
        }
    }
}
#endif
