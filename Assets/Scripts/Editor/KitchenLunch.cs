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
    // The box is a gameplay item. Keep it outside the replaceable dressing layer.
    public static class KitchenLunch
    {
        const string Name = "HalfOpenPizzaBox";
        const string Asset = "Assets/Models/Floor2_CAD/f2_lunch_box.glb";
        static readonly Vector3 Centre = new(18.47f, 1.064f, 10.96f);

        internal static void Build(Transform parent)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Asset);
            if (!model || model.GetComponentInChildren<Collider>()) throw new InvalidDataException(Asset);
            var box = new GameObject(Name);
            box.transform.SetParent(parent, false);
            box.transform.SetPositionAndRotation(Centre, Quaternion.Euler(0, 24, 0));
            var body = box.AddComponent<Rigidbody>();
            body.mass = .3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var station = box.AddComponent<Floor2InteractableStation>();
            station.Kind = Floor2StationKind.FoodBait;
            station.StationId = "food";
            PrefabUtility.InstantiatePrefab(model, box.transform);

            // The same compound body handles impacts, selection and movement.
            Part("BoxBase", Vector3.zero, .026f, 0);
            Part("RaisedLid", new(0, .105f, .27f), .012f, -34);
            void Part(string id, Vector3 offset, float thickness, float tilt)
            {
                var node = new GameObject(id).transform;
                node.SetParent(box.transform, false);
                node.SetLocalPositionAndRotation(offset, Quaternion.Euler(tilt, 0, 0));
                node.gameObject.AddComponent<BoxCollider>().size = new Vector3(.38f, thickness, .38f);
            }
        }

        static void Verify(Scene scene)
        {
            Physics.SyncTransforms();
            var lunch = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<Floor2InteractableStation>(true)).Single(s => s.Kind == Floor2StationKind.FoodBait);
            var body = lunch.GetComponent<Rigidbody>();
            var parts = lunch.GetComponentsInChildren<BoxCollider>();
            if (!body || lunch.name != Name || lunch.StationId != "food" || parts.Length != 2 ||
                !lunch.GetComponentInChildren<MeshRenderer>() || body.isKinematic)
                throw new InvalidDataException("Lunch supply body or model missing");
            foreach (var part in parts)
            {
                var eye = Centre + new Vector3(0, .68f, part.name == "RaisedLid" ? 2.7f : -2.35f);
                if (!Physics.Raycast(eye, part.bounds.center - eye, out var hit, 3f, ~0, QueryTriggerInteraction.Collide) ||
                    part.attachedRigidbody != body || part.isTrigger || hit.collider != part || hit.collider.GetComponentInParent<Floor2InteractableStation>() != lunch)
                    throw new InvalidDataException("Cannot reach " + part.name + " through " + hit.collider?.name);
            }
        }

        public static void Refresh()
        {
            if (!Application.isBatchMode || Application.isPlaying ||
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1")
                throw new InvalidOperationException("Muted batch only");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Unsaved changes");
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            var props = scene.GetRootGameObjects().Single(r => r.name == "Floor2_HR_Props").transform;
            var old = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Rigidbody>(true))
                .Single(rb => rb.name == Name);
            var action = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Floor2InteractableStation>(true))
                .Single(s => s.Kind == Floor2StationKind.FoodBait && s.StationId == "food");
            if (action.gameObject != old.gameObject)
            {
                if (action.name != "F2_Station_food") throw new InvalidDataException(action.name);
                UnityEngine.Object.DestroyImmediate(action.gameObject);
            }
            UnityEngine.Object.DestroyImmediate(old.gameObject);
            Build(props);
            Verify(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            Verify(EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath));
            Debug.Log("KITCHEN_LUNCH_OK");
        }
    }
}
#endif
