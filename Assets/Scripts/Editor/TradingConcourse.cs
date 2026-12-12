#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // One four-metre cassette per existing service bay. No runtime decoration, new
    // gameplay colliders, or lightmapped walkable surfaces over the shaft cover.
    public static class TradingConcourse
    {
        const string Group = "ExchangeConcourse";
        const string Directory = "Assets/Models/Floor3_CAD/";
        const string ScenePath = UpperFloorSceneBuilder.Floor3Path;
        static readonly float[] Centres = { -2, 2, 6, 10, 14, 18 };

        internal static void Apply(Transform architecture)
        {
            if (architecture.name != "Floor3_Architecture") throw new ArgumentException(architecture.name);
            OfficeGrounding.Bake(architecture.gameObject.scene, 3);
            var ceiling = Load("f3_concourse_coffer");
            var textile = Load("f3_concourse_weave");
            var root = architecture.Find(Group);
            if (!root)
            {
                root = new GameObject(Group).transform;
                root.SetParent(architecture, false);
            }
            var panelKey = root.Find("PanelKey");
            if (!panelKey)
            {
                panelKey = new GameObject("PanelKey").transform;
                panelKey.SetParent(root, false);
                panelKey.gameObject.AddComponent<Light>();
            }
            panelKey.position = new Vector3(4.5f, 4.35f, 10.8f);
            panelKey.LookAt(new Vector3(5, 1.2f, 8));
            var key = panelKey.GetComponent<Light>();
            key.type = LightType.Spot;
            key.intensity = 24;
            key.range = 8;
            key.color = new Color(.94f, .97f, 1);
            key.spotAngle = 85;
            key.innerSpotAngle = 36;
            foreach (float z in Centres)
            {
                int bay = (int)(z + 2) / 4;
                var roof = architecture.Cast<Transform>().Single(t =>
                    (t.name == "f3_service_ceiling" || t.name == "f2_ceiling_plain") &&
                    Mathf.Abs(t.position.x) < .01f && Mathf.Abs(t.position.z - z) < .01f);
                var underside = roof.GetComponentInChildren<MeshRenderer>().bounds.min.y;
                float top = roof.position.y - .06f;
                if (underside < 4.50f || underside > 4.75f || Mathf.Abs(top - 4.665f) > .09f)
                    throw new InvalidDataException("Unexpected trading bay height: " + roof.position);
                Place(root, ceiling, "Coffer" + bay, new Vector3(0, 4.665f, z));
                Place(root, textile, "Twill" + bay, new Vector3(0, 0, z));
                // Alternating warm pools on the trading-bank side and neutral light
                // towards the racks. Existing desk and boss keys keep their shadow budget.
                int side = bay % 2 == 0 ? -1 : 1;
                Vector3 source = new Vector3(side * 2.76f, 4.36f, z + side);
                var lamp = root.Find("ConcourseWash" + bay);
                if (!lamp)
                {
                    lamp = new GameObject("ConcourseWash" + bay).transform;
                    lamp.SetParent(root, false);
                    lamp.gameObject.AddComponent<Light>();
                }
                lamp.SetPositionAndRotation(source, Quaternion.LookRotation(new Vector3(side * .52f, 0, z) - source));
                var light = lamp.GetComponent<Light>();
                light.type = LightType.Spot;
                light.shadows = LightShadows.None;
                light.range = 9.5f;
                light.intensity = 24f;
                light.innerSpotAngle = 43;
                light.spotAngle = 99;
                light.color = side < 0 ? new Color(1f, .877f, .736f) : new Color(.93f, .976f, 1);
            }
        }

        static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Directory + name + ".glb");
            if (!prefab || prefab.GetComponentInChildren<Collider>()) throw new InvalidDataException(name);
            return prefab;
        }

        static void Place(Transform parent, GameObject prefab, string name, Vector3 position)
        {
            var part = parent.Find(name);
            if (!part)
            {
                part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
                part.name = name;
            }
            part.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }

        public static void Refresh()
        {
            if (!Application.isBatchMode || Application.isPlaying ||
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1")
                throw new InvalidOperationException("Run the concourse refresh in a muted review session.");
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Transform Architecture() => scene.GetRootGameObjects().Single(o => o.name == "Floor3_Architecture").transform;
            foreach (var light in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>(true))
                         .Where(l => l.name == "TradingAisleCove"))
            {
                light.transform.LookAt(new Vector3(-5.1f, .7f, light.transform.position.z));
                light.color = new Color(1f, .93f, .82f);
                light.intensity = 16f;
                light.range = 8f;
                light.spotAngle = 106;
                light.innerSpotAngle = 106 * .62f;
            }
            Apply(Architecture());
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(ScenePath);
            scene = EditorSceneManager.OpenScene(ScenePath);
            Transform hall = Architecture().Find(Group);
            if (hall.childCount != Centres.Length * 3 + 1 || hall.GetComponentsInChildren<Collider>().Length != 0 ||
                hall.GetComponentsInChildren<MeshRenderer>().Length != Centres.Length * 2 ||
                hall.GetComponentsInChildren<Light>().Length != Centres.Length + 1)
                throw new InvalidDataException("Concourse verification failed.");
            Debug.Log("[Concourse] Six illuminated bays verified");
        }
    }
}
#endif
