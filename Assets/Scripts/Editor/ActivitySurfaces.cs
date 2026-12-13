#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // One gameplay identity per action. Keep the existing roots, cooldown origins
    // and fit trigger faces to the visible meshes, including the projecting handles.
    public static class ActivitySurfaces
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException("Activity surfaces: " + message);
        }

        static Transform Props(Scene scene) =>
            scene.GetRootGameObjects().Single(go => go.name == "Floor2_HR_Props").transform;

        static Floor2InteractableStation Station(Transform props, Floor2StationKind kind) =>
            props.GetComponentsInChildren<Floor2InteractableStation>(true).Single(s => s.Kind == kind);

        static Bounds VisibleBounds(Transform model)
        {
            var parts = model.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && !r.GetComponentInParent<TMPro.TMP_Text>()).ToArray();
            Check(parts.Length > 0, "missing mesh " + model.name);
            var b = parts[0].bounds;
            for (int i = 1; i < parts.Length; ++i) b.Encapsulate(parts[i].bounds);
            return b;
        }

        static void Touch(Floor2InteractableStation station, int index, Bounds bounds, Vector3 margin)
        {
            var t = station.transform;
            Check(t.rotation == Quaternion.identity && t.lossyScale == Vector3.one, t.name + " axes");
            var boxes = station.GetComponents<BoxCollider>();
            Check(index <= boxes.Length && boxes.All(b => b.isTrigger), t.name + " solid or missing trigger");
            var box = index == boxes.Length ? station.gameObject.AddComponent<BoxCollider>() : boxes[index];
            box.center = t.InverseTransformPoint(bounds.center);
            box.size = bounds.size + 2f * margin;
            box.isTrigger = true;
        }

        internal static void Fit(Scene scene)
        {
            Check(!Application.isPlaying && scene == SceneManager.GetActiveScene(), "editor scene only");
            var props = Props(scene);
            var table = props.Find("f2_foosball");
            var solid = table.GetComponent<BoxCollider>();
            Check(solid && !solid.isTrigger && table.lossyScale == Vector3.one, "missing foosball solid");
            // The old single AABB ran all the way to the handle tips, down to
            // the carpet. A ray aimed between the legs then hit invisible wood.
            solid.size = new Vector3(1.40f, 1f, .8f);
            solid.center = Vector3.up * .5f;
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(solid))
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(solid);
            var game = Station(props, Floor2StationKind.Foosball);
            var field = new Bounds(table.position + Vector3.up * .855f, new Vector3(1.4f, .36f, .80f));
            Touch(game, 0, field, Vector3.one * .009f);
            var handles = new Bounds(table.position + Vector3.up * .99f, new Vector3(1.12f, .09f, 1.16f));
            Touch(game, 1, handles, Vector3.one * .008f);

            var retro = Station(props, Floor2StationKind.BossStart);
            var monitor = props.Find("f2_retro_terminal");
            // Exclude the foot and pedestal. The actual display housing starts
            // 125 mm above the foot and spans local Z -75.5 to +38.5 mm.
            var screen = new Bounds(monitor.position + new Vector3(0, .305f, -.0185f),
                                    new Vector3(.60f, .36f, .114f));
            Touch(retro, 0, screen, Vector3.one * .012f);
            Touch(retro, 1, VisibleBounds(props.Find("F2_RetroPrompt")), Vector3.one * .008f);

            foreach (int side in new[] { -1, 1 })
            {
                var station = Station(props, side < 0 ? Floor2StationKind.VerdictContain : Floor2StationKind.VerdictRelease);
                var sign = props.Find("F2_Verdict" + side);
                var files = props.Cast<Transform>().Single(t => t.name == "intake_folders" &&
                    Vector3.Distance(t.position, station.transform.position + Vector3.up * .76f) < .02f);
                // The first box is the primary focus used by navigation probes.
                Touch(station, 0, VisibleBounds(sign), Vector3.one * .008f);
                Touch(station, 1, VisibleBounds(files), new Vector3(.014f, .008f, .014f));
            }
        }

        static void Verify(Scene scene)
        {
            Physics.SyncTransforms();
            var props = Props(scene);
            var table = Station(props, Floor2StationKind.Foosball);
            var retro = Station(props, Floor2StationKind.BossStart);
            var stand = props.Find("f2_retro_terminal").position;
            foreach (var target in new[] { table, retro, Station(props, Floor2StationKind.VerdictContain),
                                                        Station(props, Floor2StationKind.VerdictRelease) })
            {
                var boxes = target.GetComponentsInChildren<Collider>(true);
                Check(boxes.Length == 2 &&
                      boxes.All(b => b is BoxCollider && b.enabled && b.isTrigger), target.name + " collider set");
            }

            // Sight from the player, with the original solid furniture in place.
            Aim(table, new(10.7f, 1.74f, 6), new(12.30f, .90f, 6));
            Aim(table, new(15.3f, 1.74f, 6), new(13.70f, .90f, 6));
            Aim(table, new(13, 1.74f, 4.15f), new(13, .916f, 6));
            Aim(table, new(13.45f, 1.74f, 7.6f), new(13.45f, 1f, 6.46f), 1);
            Miss(table, new(13, 1.74f, 4.15f), new(13, .29f, 6));
            Miss(table, new(13.45f, 1.74f, 7.6f), new(13.45f, .42f, 6.8f));

            var z = stand.z;
            Aim(retro, new(-.64f, 1.74f, z + 1.2f), new(-.64f, 1.45f, z + .022f));
            Aim(retro, new(.43f, 1.74f, z + 1.2f), props.Find("F2_RetroPrompt").position, 1);
            foreach (int side in new[] { -1, 1 })
            {
                Aim(retro, new(side * 1.773f, 1.74f, z + .145f), stand + new Vector3(0, .305f, .022f));
                var desk = Station(props, side < 0 ? Floor2StationKind.VerdictContain : Floor2StationKind.VerdictRelease);
                var label = props.Find("F2_Verdict" + side).position;
                Aim(desk, new(side * .883f, 1.74f, -17.48f), label);
                Aim(desk, new(side * 2.79f, 1.74f, -18.7f), new(side * 2f, .785f, -20), 1);
                Miss(desk, new(side * 2f, 1.74f, -17.48f), new(side * 2f, .969f, -20));
                Miss(desk, new(side * 2.56f, 1.74f, -17.48f), new(side * 2.56f, .75f, -20));
            }
            Miss(retro, new(0, 1.74f, z + 1.2f), new(0, 1.20f, z));
        }

        static Collider FirstHit(Vector3 eye, Vector3 point) =>
            Physics.Raycast(eye, point - eye, out var hit, 3.6f, ~0, QueryTriggerInteraction.Collide)
                ? hit.collider : null;

        static void Aim(Floor2InteractableStation action, Vector3 eye, Vector3 point, int index = 0)
        {
            var hit = FirstHit(eye, point);
            Check(hit == action.GetComponents<BoxCollider>()[index],
                $"{action.name}[{index}] from {eye} toward {point}: hit {hit}");
        }

        static void Miss(Floor2InteractableStation action, Vector3 eye, Vector3 point)
        {
            var hit = FirstHit(eye, point);
            Check(!hit || hit.GetComponentInParent<Floor2InteractableStation>() != action,
                $"unexpected {action.name} from {eye} toward {point}");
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
            Debug.Log("ACTIVITY_SURFACES_OK");
        }
    }
}
#endif
