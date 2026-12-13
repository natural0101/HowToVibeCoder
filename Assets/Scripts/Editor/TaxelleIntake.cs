#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // Fit only the rounded Taxelle reception. Keep the station identities in the
    // scene, so checkpoints and the quest index do not depend on visual props.
    public static class TaxelleIntake
    {
        const string Tray = "f2_intake_tray";
        const string Nameplate = "F2_AlisaName";
        const float Top = 1.095f;
        static readonly Vector3 Centre = new(-10.842f, Top, 9.724f);

        static Transform Props(Scene scene) =>
            scene.GetRootGameObjects().Single(o => o.name == "Floor2_HR_Props").transform;

        static void Check(bool valid, string cause)
        {
            if (!valid) throw new InvalidDataException("Taxelle intake: " + cause);
        }

        static void Fit(Transform props)
        {
            var counter = props.gameObject.scene.GetRootGameObjects()
                .Single(o => o.name == "F2_TaxelleReceptionPreview").transform.Find("f2_taxelle_reception_counter");
            Check(counter && Mathf.Abs(counter.GetComponentInChildren<MeshRenderer>().bounds.max.y - Top) < .001f,
                "unexpected counter surface");
            var tray = props.Find(Tray);
            if (!tray)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_CAD/" + Tray + ".glb");
                Check(asset && !asset.GetComponentInChildren<Collider>(), "tray CAD");
                tray = ((GameObject)PrefabUtility.InstantiatePrefab(asset, props)).transform;
            }
            tray.SetPositionAndRotation(Centre, Quaternion.Euler(0, 180, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(tray);

            var actor = props.Find("f2_hr_alisa");
            Check(actor && Mathf.Abs(actor.position.x+12)<.001f, "Alice anchor");
            actor.position = new Vector3(-12, actor.position.y, 10.72f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
            var text = props.Find(Nameplate + "/" + Nameplate + "Inscription").GetComponent<TextMeshPro>();
            text.text = "АЛИСА / HR";
            text.ForceMeshUpdate();

            // The old straight desk was missing half a metre of physical frontage.
            // Close the gaps without blocking the open staff side of the U.
            var desk = props.Find("f2_intake_desk");
            var boxes = desk.GetComponents<BoxCollider>().OrderBy(c => c.center.x).ToArray();
            Check(boxes.Length == 3 && boxes.All(c => !c.isTrigger), "desk sections");
            for (int i = 0; i < 3; i++)
            {
                var box = boxes[i];
                box.center = new Vector3((i - 1) * 1.425f, .559f, i == 1 ? .269f : -.035f);
                box.size = new Vector3(i == 1 ? 2.344f : .506f, 1.072f, i == 1 ? .694f : 1.10f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(box);
            }

            void Station(string id, Floor2StationKind kind, Vector3 centre, Vector3 size)
            {
                var node = props.Find("F2_Station_" + id);
                var box = node.GetComponent<BoxCollider>();
                var station = node.GetComponent<Floor2InteractableStation>();
                Check(station.Kind == kind && station.StationId == id && box && box.isTrigger, id);
                node.position = new Vector3(centre.x, 0, centre.z);
                box.center = Vector3.up * centre.y;
                box.size = size;
            }
            // One target from the nameplate to Alice, the other only over the tray.
            Station("briefing", Floor2StationKind.Briefing, new Vector3(-12,1.48f,10.19f), new Vector3(.84f,.79f,1.58f));
            Station("intake", Floor2StationKind.Intake, Centre + Vector3.up*.127f, new Vector3(.58f,.288f,.48f));
        }

        static void Verify(Transform props)
        {
            Physics.SyncTransforms();
            var tray = props.Find(Tray).GetComponentInChildren<MeshRenderer>().bounds;
            Check(Mathf.Abs(tray.min.y - Top) < .001f && tray.max.x < -10.52f && tray.min.x > -11.15f
                && tray.min.z > 9.475f && tray.max.z < 10.02f, "tray support or lamp clearance");
            foreach (var target in new[]{ "intake", "briefing" })
            {
                var station = props.Find("F2_Station_" + target);
                var focus = target == "intake" ? Centre + Vector3.up*.08f : new Vector3(-12, 1.56f, 10.72f);
                foreach (float dx in new[]{ -1.15f, 0, 1.15f })
                {
                    Vector3 eye = new Vector3(focus.x + dx, 1.65f, 7.7f);
                    Check(Physics.Raycast(eye, (focus-eye).normalized, out var hit, 3.6f, ~0,
                        QueryTriggerInteraction.Collide) && hit.transform == station, "obscured " + target + " at " + dx);
                }
            }
            var empty = new Vector3(-10,1.65f,6.65f);
            Check(!Physics.Raycast(empty, new Vector3(0, -.49f, 1), out var old, 3.6f, ~0,
                QueryTriggerInteraction.Collide) || old.transform != props.Find("F2_Station_intake"), "old carpet target");
        }

        public static void Refresh()
        {
            Check(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch only");
            AudioListener.volume = 0;
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            Fit(Props(scene));
            Verify(Props(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            Verify(Props(EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath)));
            Debug.Log("TAXELLE_INTAKE_OK");
        }
    }
}
#endif
