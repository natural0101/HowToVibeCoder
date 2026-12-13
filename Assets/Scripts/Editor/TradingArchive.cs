#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // The drawer units are existing freestanding CAD. The joinery fits around them;
    // a single box around the mesh would seal the recesses and duplicate the drawers.
    public static class TradingArchive
    {
        const string Group = "TradeArchive";
        const string Model = "Assets/Models/Floor3_CAD/f3_trade_archive.glb";

        internal static void Fit(Transform architecture)
        {
            var scene = architecture.gameObject.scene;
            var root = architecture.Find(Group);
            if (!root)
            {
                root = new GameObject(Group).transform;
                root.SetParent(architecture, false);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
                if (!prefab || prefab.GetComponentInChildren<Collider>()) throw new InvalidDataException(Model);
                var millwork = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, root)).transform;
                millwork.SetPositionAndRotation(new Vector3(-16, 0, 23.8f), Quaternion.Euler(0, 180, 0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(millwork);
            }
            var boxes = root.GetComponents<BoxCollider>();
            int index = 0;
            void Panel(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                var col = index < boxes.Length ? boxes[index] : root.gameObject.AddComponent<BoxCollider>();
                var lower = new Vector3(x0, y0, z0);
                var upper = new Vector3(x1, y1, z1);
                col.center = (lower + upper) * .5f;
                col.size = upper - lower;
                index++;
            }
            Panel(-25.5f, -22.54f, 0, 2.968f, 22.69f, 23.8f);
            Panel(-13.46f, -12.676f, 0, 2.968f, 22.69f, 23.8f);
            Panel(-7.81f, -7, 0, 2.968f, 22.69f, 23.8f);
            Panel(-12.676f, -7.81f, 0, .919f, 22.6f, 23.28f);
            Panel(-12.676f, -7.81f, .919f, 2.968f, 23.178f, 23.28f);
            Panel(-25.435f, -7.065f, 0, 3.3f, 23.28f, 23.315f);
            Panel(-22.615f, -13.385f, 2.108f, 2.968f, 22.695f, 23.28f);
            Panel(-25.435f, -7.065f, 2.968f, 3.3f, 22.675f, 23.28f);
            foreach (float x in new[] { -20f, -16f })
            {
                Panel(x - 1.46f, x + 1.46f, 0, .919f, 22.6f, 23.28f);
                Panel(x - 1.385f, x + 1.385f, 1.482f, 1.52f, 22.745f, 23.246f);
                Panel(x - 1.46f, x - 1.385f, .919f, 2.108f, 22.64f, 23.28f);
                Panel(x + 1.385f, x + 1.46f, .919f, 2.108f, 22.64f, 23.28f);
            }
            // Re-aim the two existing rear downlights, not the keys on the staff.
            foreach (int x in new[] { -20, -10 })
            {
                var light = scene.GetRootGameObjects().Single(r => r.name == "CeilingLight" &&
                    (r.transform.position - new Vector3(x, 4.1f, 20)).sqrMagnitude < .01f).GetComponent<Light>();
                light.transform.LookAt(new Vector3(x == -20 ? -20 : -11.75f, 1.63f, 23));
                light.intensity = 12f;
                light.spotAngle = 108f;
                light.innerSpotAngle = 64f;
                light.range = 8f;
                light.color = new Color(1, .91f, .79f);
            }
            Physics.SyncTransforms();
            Verify(architecture);
        }

        static void Verify(Transform architecture)
        {
            var root = architecture.Find(Group);
            var col = root.GetComponents<BoxCollider>();
            var b = root.GetComponentsInChildren<MeshRenderer>().Single().bounds;
            if (root.childCount != 1 || col.Length != 16 || col.Any(c => !c.enabled || c.isTrigger) ||
                (b.min - new Vector3(-25.50f, .002f, 22.6f)).sqrMagnitude > .0001f ||
                (b.max - new Vector3(-7f, 3.30f, 23.8f)).sqrMagnitude > .0001f)
                throw new InvalidDataException($"Archive fit: {b.min} to {b.max}, {col.Length} boxes");
            var props = architecture.gameObject.scene.GetRootGameObjects().Single(r => r.name == "Floor3_Props");
            foreach (int x in new[] { -22, -18, -14 })
            {
                var drawer = props.transform.Cast<Transform>().Single(t => t.name == "f4_archive_cabinet" &&
                    (t.position - new Vector3(x, 0, 22.95f)).sqrMagnitude < .0001f).GetComponent<BoxCollider>();
                if (!drawer.enabled || col.Any(c => c.bounds.Intersects(drawer.bounds)))
                    throw new InvalidDataException("Archive opening at " + x);
            }
        }

        public static void Refresh()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Edit Mode only");
            AudioListener.volume = 0f;
            const string path = UpperFloorSceneBuilder.Floor3Path;
            Transform Open() => EditorSceneManager.OpenScene(path).GetRootGameObjects()
                .Single(x => x.name == "Floor3_Architecture").transform;
            var root = Open();
            Fit(root);
            Transform Props(Transform arch) => arch.gameObject.scene.GetRootGameObjects()
                .Single(x => x.name == "Floor3_Props").transform;
            TradingRackService.Fit(Props(root));
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            if (!EditorSceneManager.SaveScene(root.gameObject.scene)) throw new IOException(path);
            var saved = Open();
            Physics.SyncTransforms();
            Verify(saved);
            TradingRackService.Fit(Props(saved), true);
            Debug.Log("TRADING_ARCHIVE_OK");
        }
    }
}
#endif
