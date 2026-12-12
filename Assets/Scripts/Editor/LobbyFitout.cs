#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    internal static class LobbyFitout
    {
        internal const float TrackerYaw = 155f;
        internal static readonly Vector3 Coffee = new(-4.42f, 0f, 5.75f);
        const string Alcove = "f1_coffee_alcove";

        internal static void Furnish(Transform root)
        {
            // The local +Z faces the customer on both kiosks. Keep the tracker on
            // the commission route and recess the coffee service in the west lounge.
            Transform One(string n) => root.GetComponentsInChildren<Transform>(true).Single(t => t.name == n);
            var machine = One("Coffee_Machine_Station");
            machine.SetPositionAndRotation(Coffee, Quaternion.identity);
            One("Bug_Tracker_Terminal").rotation = Quaternion.Euler(0, TrackerYaw, 0);
            var bin = One("Prop_9_TrashBin");
            bin.position = new Vector3(Coffee.x - .98f, bin.position.y, Coffee.z);
            var frame = root.Find(Alcove);
            if (!frame)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/" + Alcove + ".glb");
                if (!asset) throw new FileNotFoundException(Alcove);
                frame = ((GameObject)PrefabUtility.InstantiatePrefab(asset, root)).transform;
                frame.name = Alcove;
                var collision = frame.gameObject.AddComponent<BoxCollider>();
                collision.size = new Vector3(1.32f, 2.34f, .36f);
                collision.center = new Vector3(0, 1.17f, .18f);
            }
            frame.position = new Vector3(Coffee.x, 0, 5.342f);
            foreach (var t in new[] { machine, One("Bug_Tracker_Terminal"), bin, frame })
                if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            var strip = frame.GetComponentInChildren<Light>();
            if (!strip)
            {
                strip = new GameObject("Bar task light").AddComponent<Light>();
                strip.transform.SetParent(frame, false);
            }
            strip.transform.localPosition = new Vector3(0, 2.26f, .342f);
            strip.transform.localRotation = Quaternion.Euler(70, 0, 0);
            strip.type = LightType.Spot;
            strip.color = new Color(1f, .86f, .69f);
            strip.intensity = 2.4f;
            strip.range = 2.6f;
            strip.spotAngle = 104f;
            strip.innerSpotAngle = 58f;
            strip.shadows = LightShadows.None;
        }

        public static void Refresh()
        {
            if (!Application.isBatchMode || Application.isPlaying ||
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1")
                throw new InvalidOperationException("Run the lighting update in a muted review session.");
            AudioListener.volume = 0;
            const string path = "Assets/Scenes/Floor1_Entropic.unity";
            var scene = EditorSceneManager.OpenScene(path);
            Transform Props() => scene.GetRootGameObjects().Single(o => o.name == "Floor1_Props_And_Stations").transform;
            var obsolete = GameObject.Find("Accent_EspressoCoffeeBar");
            if (obsolete && obsolete.GetComponent<Light>()) UnityEngine.Object.DestroyImmediate(obsolete);
            Furnish(Props());
            Floor1VisualFixPatcher.RemoveObsoleteAtriumShells();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(path);
            scene = EditorSceneManager.OpenScene(path);
            if (Vector3.Distance(Props().Find("Coffee_Machine_Station").position, Coffee) > .005f ||
                !Props().Find(Alcove) || Vector3.Dot(Props().Find("Bug_Tracker_Terminal").forward, Vector3.back) < .85f)
                throw new InvalidDataException("Lobby placements were not persisted.");
            Floor2TaxelleReceptionPreview.RefreshReceptionLights();
            Debug.Log("[Lobby] Refreshed both floors");
        }
    }
}
#endif
