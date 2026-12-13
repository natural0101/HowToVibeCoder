#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // One identity per action. The four filing fronts all feed the same ledger.
    public static class PersonnelStations
    {
        const string Kiosk = "f2_interview_kiosk", Case = "f2_filing_case";
        static readonly Vector3 Base = new(14.15f, 0, -4.10f);
        static readonly Quaternion Yaw = Quaternion.Euler(0, -42, 0);
        static readonly Quaternion Face = Yaw * Quaternion.Euler(-12, 0, 0);
        static readonly Vector3 Glass = Base + Vector3.up * 1.370f;
        static readonly Vector3 Bank = new(-15.6f, 0, -4);
        static readonly float[] Centres = { .8f, -.8f, 2.4f, -2.4f };

        static Transform Props(Scene scene) =>
            scene.GetRootGameObjects().Single(o => o.name == "Floor2_HR_Props").transform;

        static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidDataException("Personnel: " + message);
        }

        static Transform Mount(Transform props, string id, Vector3 position, Quaternion rotation)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Floor2_CAD/{id}.glb");
            Check(asset && !asset.GetComponentInChildren<Collider>(), id);
            var model = props.Find(id);
            if (!model) model = ((GameObject)PrefabUtility.InstantiatePrefab(asset, props)).transform;
            model.name = id;
            model.SetPositionAndRotation(position, rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.gameObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model);
            return model;
        }

        static Transform Station(Transform props, string id, Floor2StationKind kind, Vector3 position, Quaternion rotation)
        {
            string key = "F2_Station_" + id;
            var node = props.Find(key);
            if (!node)
            {
                node = new GameObject(key).transform;
                node.SetParent(props, false);
                var action = node.gameObject.AddComponent<Floor2InteractableStation>();
                action.Kind = kind;
                action.StationId = id;
            }
            var station = node.GetComponent<Floor2InteractableStation>();
            Check(station.Kind == kind && station.StationId == id, key);
            node.SetPositionAndRotation(position, rotation);
            return node;
        }

        static void Box(Transform node, Vector3 center, Vector3 size, bool trigger = false, int index = 0)
        {
            var boxes = node.GetComponents<BoxCollider>();
            var box = index < boxes.Length ? boxes[index] : node.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.isTrigger = trigger;
        }

        static Transform Fixture(Transform parent, string name, Vector3 local, Quaternion rotation)
        {
            var child = parent.Find(name);
            if (!child)
            {
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
            }
            child.SetLocalPositionAndRotation(local, rotation);
            return child;
        }

        static void Wash(Transform parent, string name, Vector3 at, Vector3 target, float power)
        {
            var node = Fixture(parent, name, at, Quaternion.LookRotation(target - at));
            if (!node.TryGetComponent<Light>(out var light)) light = node.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.range = 2.85f;
            light.spotAngle = 96;
            light.innerSpotAngle = 54;
            light.color = new Color(1f, .86f, .66f);
            light.intensity = power;
        }

        internal static void Fit(Scene scene)
        {
            Check(!Application.isPlaying && scene == SceneManager.GetActiveScene(), "editor scene only");
            var props = Props(scene);
            var kiosk = Mount(props, Kiosk, Base, Yaw);
            Box(kiosk, new(0, .597f, -.004f), new(.166f, 1.146f, .092f));
            Box(kiosk, new(0, .013f, -.004f), new(.338f, .026f, .262f), index: 1);
            var head = Fixture(kiosk, "Backplate", Vector3.up * 1.370f, Quaternion.Euler(-12, 0, 0));
            Box(head, new(0, -.030f, -.030f), new(.460f, .312f, .048f));
            var lcd = Station(props, "interview", Floor2StationKind.Interview, Glass, Face);
            Box(lcd, new(0, -.030f, .003f), new(.462f, .314f, .016f), true);
            Wash(kiosk, "Entry downlight", new(0, 2.64f, .60f), new(0, .85f, 0), 2f);

            var frame = Mount(props, Case, Bank, Quaternion.identity);
            ArchiveRug.Fit(frame);
            for (int i = 0; i < 2; i++)
            {
                int side = 2 * i - 1;
                Box(frame, new(side * 3.193f, 1.1f, .035f), new(.086f, 2.2f, .59f), index: i);
                Wash(frame, "Cove " + i, new(side * 2.25f, 2.218f, .55f), new(side * 2.4f, 1.05f, .21f), .85f);
            }
            var files = Station(props, "archive", Floor2StationKind.Archive,
                Bank + new Vector3(Centres[0], 0, .30f), Quaternion.identity);
            for (int i = 0; i < Centres.Length; i++)
                Box(files, new(Centres[i] - Centres[0], 1.12f, 0), new(1.48f, 2.06f, .028f), true, i);
        }

        static void Verify(Scene scene)
        {
            var props = Props(scene);
            Physics.SyncTransforms();
            var actions = props.GetComponentsInChildren<Floor2InteractableStation>(true);
            var terminal = actions.Single(a => a.Kind == Floor2StationKind.Interview);
            var archive = actions.Single(a => a.Kind == Floor2StationKind.Archive);
            Check(terminal.GetComponents<BoxCollider>().Length == 1 && archive.GetComponents<BoxCollider>().Length == 4,
                "interaction counts");
            Check(props.Find(Kiosk).GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials)
                .Count(m => m && m.name.StartsWith("Interview signal", StringComparison.Ordinal)) == 1, "reader LED");
            var eye = new Vector3(13, 1.74f, -2.7f);
            Check(Hit(eye, Glass) == terminal && Hit(eye, Glass + Face * new Vector3(-.16f, -.146f, .006f)) == terminal,
                "screen or key inaccessible");
            Check(Hit(Glass - Face * Vector3.forward, Glass) != terminal && Hit(eye, new(13, 1, -4.7f)) != terminal,
                "back or carpet");
            foreach (float x in Centres)
            {
                var cabinet = Bank + Vector3.right * x;
                Check(props.Cast<Transform>().Any(t => t.name == "f2_archive_cabinet" &&
                    Vector3.Distance(t.position, cabinet) < .01f), "missing cabinet " + x);
                Check(Hit(cabinet + new Vector3(0, 1.74f, 2.6f), cabinet + Vector3.up * 1.1f) == archive,
                    "filing front " + x);
            }
            for (int i = -1; i <= 1; i++)
            {
                var gap = Bank + Vector3.right * (i * 1.6f);
                Check(Hit(gap + new Vector3(0, 1.74f, 2.6f), gap + Vector3.up) != archive, "air gap");
            }

            static Floor2InteractableStation Hit(Vector3 from, Vector3 to) =>
                Physics.Raycast(from, to - from, out var hit, 3f, ~0, QueryTriggerInteraction.Collide)
                    ? hit.collider.GetComponentInParent<Floor2InteractableStation>() : null;
        }

        public static void Refresh()
        {
            Check(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch only");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Check(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor changes");
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            Fit(scene);
            Verify(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            Verify(EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath));
            Debug.Log("PERSONNEL_STATIONS_OK");
        }
    }
}
#endif
