#if UNITY_EDITOR
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    internal static class LoungeFitout
    {
        const string Model = "f2_linen_console";
        static readonly Vector3 Centre = new(19.81f, .022f, 2.393f);

        internal static void Furnish(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var stations = roots.SelectMany(r => r.GetComponentsInChildren<Floor2InteractableStation>()).ToArray();
            var blanket = stations.Single(s => s.Kind == Floor2StationKind.Blanket);
            var microwave = stations.Single(s => s.Kind == Floor2StationKind.Microwave);
            var parent = blanket.transform.parent;
            foreach (var renderer in parent.GetComponentsInChildren<MeshRenderer>())
                if (renderer.name == "f2_beanbag") Floor2StanleyBakeOverhaul.UseBakedProbes(renderer);

            var console = parent.Find(Model);
            if (!console)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_Taxelle/" + Model + ".glb");
                if (!asset) throw new FileNotFoundException(Model);
                console = ((GameObject)PrefabUtility.InstantiatePrefab(asset, parent)).transform;
                console.name = Model;
                var carcass = console.gameObject.AddComponent<BoxCollider>();
                carcass.center = Vector3.up * .402f;
                carcass.size = new Vector3(1.47f, .802f, .527f);
            }
            console.SetPositionAndRotation(Centre, Quaternion.identity);
            PrefabUtility.RecordPrefabInstancePropertyModifications(console);

            // The folded edge drops over the front of the cabinet. Keep the action
            // volume in front of the solid doors, not in the walking lane.
            var cloth = blanket.GetComponent<BoxCollider>();
            cloth.center = blanket.transform.InverseTransformPoint(Centre + new Vector3(-.16f, .813f, .069f));
            cloth.size = new Vector3(.84f, .45f, .57f);
            var oven = roots.SelectMany(r => r.GetComponentsInChildren<Transform>())
                .FirstOrDefault(t => t.name == "Island microwave");
            var ovenZone = microwave.GetComponent<BoxCollider>();
            microwave.transform.rotation = oven ? oven.rotation : Quaternion.identity;
            var origin = oven ? oven.position : new Vector3(17, 1.06f, 10.9f);
            ovenZone.center = microwave.transform.InverseTransformPoint(origin + Vector3.up * .193f);
            ovenZone.size = new Vector3(.62f, .41f, .545f);

            void Lamp(string name, Vector3 position, Color color, float power, float radius, Vector3? aim = null)
            {
                var socket = parent.Find(name);
                if (!socket) { socket = new GameObject(name).transform; socket.SetParent(parent, false); }
                socket.position = position;
                if (!socket.TryGetComponent<Light>(out var source)) source = socket.gameObject.AddComponent<Light>();
                source.type = aim.HasValue ? LightType.Spot : LightType.Point;
                if (aim.HasValue)
                {
                    socket.rotation = Quaternion.LookRotation(aim.Value - position);
                    source.spotAngle = 100;
                    source.innerSpotAngle = 49;
                }
                source.color = color;
                source.intensity = power;
                source.range = radius;
                source.shadows = LightShadows.None;
            }
            Lamp("Linen reading lamp", Centre + new Vector3(.482f, 1.115f, .07f), new Color(1f, .805f, .56f), .74f, 1.9f);
            Lamp("Lounge seat wash", new Vector3(20.31f, 4.12f, 4.25f), new Color(1f, .941f, .872f),
                14.6f, 6f, new Vector3(20.71f, .4f, 5.3f));
            Lamp("Archive quiet table", new Vector3(-19f, 4.12f, -19.2f), new Color(1f, .904f, .805f),
                14.8f, 6.4f, new Vector3(-19f, .6f, -20.31f));
            Lamp("Interview key", new Vector3(12.32f, 3.06f, -3.64f), new Color(.92f, .958f, 1f),
                7.6f, 4.8f, new Vector3(13.06f, 1.45f, -6.21f));
            Lamp("Lounge wall wash", new Vector3(19.12f, 3.78f, 4.77f), new Color(1f, .915f, .816f),
                15.4f, 5.9f, new Vector3(20.37f, 1.1f, 2.48f));
        }

        public static void Refresh()
        {
            if (Application.isBatchMode) AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            Furnish(scene);
            OfficeGrounding.Bake(scene, 2);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save lounge");
            Debug.Log("[Lounge] Saved linen console and kitchen");
        }
    }
}
#endif
