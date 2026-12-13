#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Narrative;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // One authored frame for both the production scene and Floor2SceneBuilder.
    // Local X runs along the worktop, local +Z points away from the visitor.
    public static class TaxelleIntake
    {
        const string Tray = "f2_intake_tray", Nameplate = "F2_AlisaName";
        const string Root = "F2_TaxelleReceptionPreview", Counter = "f2_taxelle_reception_counter";
        const string Call = "ReceptionCallStation";
        const float Top = 1.095f;
        internal static readonly Vector3 Pivot = new(-12, 0, 10);
        static readonly Quaternion Frame = Quaternion.Euler(0, -90, 0);
        static readonly Quaternion Facing = Quaternion.Euler(0, 90, 0);
        static Vector3 Point(float x, float y, float z) => Pivot + Frame * new Vector3(x,y,z);
        internal static readonly Vector3 Actor = Point(0, 0, .72f);
        internal static readonly Vector3 Plate = Point(0, 1.1492963f, -.47f);
        static readonly Vector3 Centre = Point(1.158f, Top, -.276f);

        static Transform RootOf(Scene scene, string name) =>
            scene.GetRootGameObjects().SingleOrDefault(o => o.name == name)?.transform;

        static void Check(bool valid, string cause)
        {
            if (!valid) throw new InvalidDataException("Taxelle intake: " + cause);
        }

        static void SaveOverride(UnityEngine.Object target)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(target))
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        static void Seat(Transform node, Vector3 at, Quaternion heading)
        {
            Check(node, "missing fixture at " + at);
            node.SetPositionAndRotation(at, heading);
            SaveOverride(node);
        }

        static Transform Asset(Transform parent, string folder, string id)
        {
            var existing = parent.Find(id);
            if (existing) return existing;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{folder}/{id}.glb");
            Check(asset && !asset.GetComponentInChildren<Collider>(), id + " CAD");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            model.name = id;
            return model.transform;
        }

        // Other folders belong to unrelated desks and must not be moved.
        static Transform Accessory(Transform props, string id) => props.Cast<Transform>().Single(t =>
            t.name == id && (t.position - Pivot).sqrMagnitude < 4f);

        static Transform CallStation(Scene scene) => scene.GetRootGameObjects()
            .Where(o => o.name == Root || o.name == "F2_ArrivalAndWaiting")
            .Select(o => o.transform.Find(Call)).SingleOrDefault(t => t);

        internal static void PlaceTerminal(Transform terminal)
        {
            Seat(terminal, Point(-1.25f,Top,-.18f), Facing);
            // The old baked UID points at texels from the opposite side of the
            // counter. Keep the unlit portrait; relight only this moved laptop.
            foreach (var r in terminal.GetComponentsInChildren<MeshRenderer>(true))
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~StaticEditorFlags.ContributeGI);
                r.lightmapIndex = -1;
                r.realtimeLightmapIndex = -1;
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                SaveOverride(r.gameObject);
                SaveOverride(r);
            }
        }

        internal static void Fit(Scene scene)
        {
            Check(!Application.isPlaying && scene == SceneManager.GetActiveScene(), "editor scene only");
            var props = RootOf(scene, "Floor2_HR_Props");
            Check(props && props.Find("F2_Intake"), "missing reception");
            var art = RootOf(scene, Root);
            if (!art) art = new GameObject(Root).transform;
            var counter = Asset(art, "Floor2_Taxelle", Counter);
            Seat(counter, Pivot, Facing);
            Seat(props.Find("F2_Intake"), Pivot, Frame);
            Floor2TaxelleReceptionPreview.LightIsland(art);

            var actor = props.Find("f2_hr_alisa");
            Seat(actor, Actor + Vector3.up * actor.position.y, Facing);
            var tray = Asset(props, "Floor2_CAD", Tray);
            Seat(tray, Centre, Facing);
            var plate = props.Find(Nameplate);
            Seat(plate, Plate, Frame * Quaternion.Euler(15, 0, 0));
            var text = plate.Find(Nameplate + "Inscription").GetComponent<TextMeshPro>();
            text.text = "АЛИСА / HR";
            text.ForceMeshUpdate();
            Seat(Accessory(props, "intake_folders"), Point(-.72f,Top,-.42f), Frame * Quaternion.Euler(0,20,0));
            Seat(Accessory(props, "f1_cad_desk_lamp"), Point(.75f,Top,-.15f), Frame);
            LunSceneBuilder.BuildReserveTerminal(props);
            // Generated floors carry a call station; the shipped layout does not.
            var phone = CallStation(scene);
            if (phone)
            {
                Seat(phone, Point(0,Top,0), Frame);
                phone.Find("f1_prop_desk_phone").localPosition = new Vector3(1.46f,0,.315f);
                phone.Find("spiral_ledger").localPosition = new Vector3(1.32f,0,.055f);
                SaveOverride(phone.Find("f1_prop_desk_phone"));
                SaveOverride(phone.Find("spiral_ledger"));
            }

            var desk = props.Find("f2_intake_desk");
            Seat(desk, Pivot, Facing);
            foreach (var r in desk.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
                SaveOverride(r);
            }
            var boxes = desk.GetComponents<BoxCollider>().OrderBy(c => c.center.x).ToArray();
            Check(boxes.Length == 3 && boxes.All(c => !c.isTrigger && c.enabled), "desk sections");
            for (int i = 0; i < 3; i++)
            {
                var box = boxes[i];
                box.center = new Vector3((i - 1) * 1.425f, .559f, i == 1 ? .269f : -.035f);
                box.size = new Vector3(i == 1 ? 2.344f : .506f, 1.072f, i == 1 ? .694f : 1.10f);
                SaveOverride(box);
            }

            Transform Station(string id, Floor2StationKind kind, Vector3 centre, Vector3 size)
            {
                var node = props.Find("F2_Station_" + id);
                var box = node.GetComponent<BoxCollider>();
                var station = node.GetComponent<Floor2InteractableStation>();
                Check(station.Kind == kind && station.StationId == id && box && box.isTrigger, id);
                Seat(node, new Vector3(centre.x, 0, centre.z), Frame);
                box.center = Vector3.up * centre.y;
                box.size = size;
                return node;
            }
            Station("briefing", Floor2StationKind.Briefing, Point(0,1.48f,.19f), new Vector3(.84f,.79f,1.58f));
            var intake = Station("intake", Floor2StationKind.Intake, Centre + Vector3.up*.127f, new Vector3(.58f,.288f,.48f));
            var badge = intake.Find("Onboarding front");
            if (!badge)
            {
                badge = new GameObject("Onboarding front", typeof(BoxCollider)).transform;
                badge.SetParent(intake, false);
            }
            badge.SetPositionAndRotation(tray.TransformPoint(IntakeDirectory.BadgeOffset), Frame);
            var hit = badge.GetComponent<BoxCollider>();
            hit.center = Vector3.zero;
            hit.enabled = true;
            hit.isTrigger = true;
            hit.size = IntakeDirectory.BadgeSize;
            // Recompute the shared contact mesh from actual transforms, never
            // rotate the whole floor or bake a second shadow on the old axis.
            // Validate gameplay before touching the contact asset shared with the saved scene.
            VerifyLayout(scene);
            OfficeGrounding.Bake(scene, 2);
            VerifyContacts(scene);
        }

        internal static void Verify(Scene scene)
        {
            VerifyLayout(scene);
            VerifyContacts(scene);
        }

        static void VerifyContacts(Scene scene)
        {
            var ground = RootOf(scene,"Floor2FixtureContacts").GetComponent<MeshFilter>();
            var contacts = ground.sharedMesh.vertices;
            foreach (float x in new[]{ -1.625f, 1.625f })
            foreach (float z in new[]{ -4.1f, 4.1f })
                Check(contacts.Count(v => Vector3.Distance(ground.transform.TransformPoint(v),
                    Pivot + new Vector3(x,.005f,z)) < .002f) == 1, "contact patch");
        }

        static void VerifyLayout(Scene scene)
        {
            Physics.SyncTransforms();
            var props = RootOf(scene, "Floor2_HR_Props");
            var art = RootOf(scene, Root);
            void Pose(Transform t, Vector3 point, float yaw)
            {
                Check(t && t.gameObject.activeInHierarchy && Vector3.Distance(t.position, point) < .002f &&
                    Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.y, yaw)) < .1f, "pose: " + (t ? t.name : "missing"));
            }
            Pose(art.Find(Counter), Pivot, 90);
            Pose(art.Find("f2_halo"), new Vector3(-12,2.71f,10), -90);
            Pose(props.Find("F2_Intake"), Pivot, -90);
            Pose(props.Find("f2_hr_alisa"), new Vector3(-12.72f,0,10), 90);
            Pose(props.Find(Nameplate), new Vector3(-11.53f,1.1492963f,10), -90);
            Pose(Accessory(props, "intake_folders"), new Vector3(-11.58f,Top,9.28f), -70);
            Pose(Accessory(props, "f1_cad_desk_lamp"), new Vector3(-11.85f,Top,10.75f), -90);
            var phone = CallStation(scene);
            if (phone)
            {
                Pose(phone, new Vector3(-12,Top,10), -90);
                Pose(phone.Find("f1_prop_desk_phone"), new Vector3(-12.315f,Top,11.46f), -174);
                Pose(phone.Find("spiral_ledger"), new Vector3(-12.055f,Top,11.32f), -99);
            }
            var desk = props.Find("f2_intake_desk");
            Pose(desk, Pivot, 90);
            var boxes = desk.GetComponents<BoxCollider>();
            Check(boxes.Length == 3 && boxes.All(b => b.enabled && !b.isTrigger && Mathf.Abs(b.bounds.max.y - Top) < .001f)
                && !desk.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "legacy desk");
            var surface = art.Find(Counter).GetComponentInChildren<MeshRenderer>();
            Check(surface.enabled && Mathf.Abs(surface.bounds.max.y-Top)<.001f &&
                Mathf.Abs(surface.bounds.size.z-3.44f)<.005f, "counter");
            var tray = props.Find(Tray);
            Pose(tray, new Vector3(-11.724f,Top,11.158f), 90);
            var b = tray.GetComponentInChildren<MeshRenderer>().bounds;
            Check(Mathf.Abs(b.min.y-Top)<.001f && b.min.x > -12.02f && b.max.x < -11.475f &&
                b.min.z > 10.85f && b.max.z < 11.48f, "tray support or lamp clearance");
            var terminal = props.Find("F2_LunTerminal");
            Pose(terminal, new Vector3(-11.82f,Top,8.75f), 90);
            Check(terminal.GetComponent<LunReserveTerminal>() && terminal.GetComponent<BoxCollider>().isTrigger &&
                terminal.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled), "reserve terminal");
            foreach (var r in terminal.GetComponentsInChildren<MeshRenderer>())
            {
                Debug.Log($"TAXELLE_TERMINAL map={r.lightmapIndex} probes={r.lightProbeUsage}");
                Check(r.lightmapIndex < 0, "terminal still samples the old desk atlas");
                Check(r.receiveGI == ReceiveGI.LightProbes && r.lightProbeUsage == LightProbeUsage.BlendProbes &&
                    (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) == 0,
                    "terminal lighting");
            }
            void Beam(string name, Vector3 position, Vector3 target)
            {
                var lamp = art.Find("Reception_" + name).GetComponent<Light>();
                Check(lamp.isActiveAndEnabled && Vector3.Distance(lamp.transform.position, position)<.002f &&
                    Vector3.Dot(lamp.transform.forward,(target-position).normalized) > .9999f, name);
            }
            Beam("Counter", new Vector3(-10.6f,4.1f,9.6f), new Vector3(-13.6f,1,9.3f));
            Beam("Front", new Vector3(-11.93f,2.64f,10), new Vector3(-13.8f,1.52f,10));
            Beam("SoftCeiling", new Vector3(-11.3f,2.87f,10.15f), new Vector3(-11.3f,4.3f,10.15f));
            var brief = props.Find("F2_Station_briefing");
            var intake = props.Find("F2_Station_intake");
            var front = intake.Find("Onboarding front");
            Pose(brief, new Vector3(-12.19f,0,10), -90);
            Pose(intake, new Vector3(-11.724f,0,11.158f), -90);
            Pose(front, new Vector3(-11.359f,.826f,10.66f), -90);
            void Target(Transform t, string id, Floor2StationKind kind, Vector3 centre, Vector3 size)
            {
                var station = t.GetComponentInParent<Floor2InteractableStation>();
                var box = t.GetComponents<BoxCollider>().Single();
                Check(station && station.isActiveAndEnabled && station.Kind == kind && station.StationId == id &&
                    box.enabled && box.isTrigger && box.center == centre && box.size == size, "interaction: " + t.name);
            }
            Target(brief, "briefing", Floor2StationKind.Briefing, Vector3.up*1.48f, new Vector3(.84f,.79f,1.58f));
            Target(intake, "intake", Floor2StationKind.Intake, Vector3.up*1.222f, new Vector3(.58f,.288f,.48f));
            Target(front, "intake", Floor2StationKind.Intake, Vector3.zero, IntakeDirectory.BadgeSize);
            Check(intake.childCount == 1 && front.parent == intake &&
                Vector3.Distance(front.position, tray.TransformPoint(IntakeDirectory.BadgeOffset)) < .001f,
                "one aligned front trigger");
            void Aim(Vector3 eye, Vector3 focus, Transform expected)
            {
                Check(Physics.Raycast(eye, (focus-eye).normalized, out var hit, 3.6f, ~0,
                    QueryTriggerInteraction.Collide) && hit.collider.transform == expected,
                    $"ray to {expected.name} from {eye} hit {hit.collider?.name}");
            }
            var face = new Vector3(-12.72f,1.56f,10);
            var slot = Centre + Vector3.up*.08f;
            foreach (float side in new[]{ -1.15f, 0, 1.15f })
            {
                Aim(new Vector3(-9.7f,1.65f,face.z+side), face, brief);
                Aim(new Vector3(-9.7f,1.65f,slot.z+side), slot, intake);
            }
            var hall = new Vector3(-9.7f,1.71f,10);
            Aim(hall, Plate, brief);
            Aim(hall, front.position, front);
            Aim(hall, terminal.position+Vector3.up*.14f, terminal);
            var liftApproach = new Vector3(-10.746f,1.74f,13.104f);
            Aim(liftApproach, face, brief);
            Aim(liftApproach, slot, intake);
            var empty = new Vector3(-10,1.65f,6.65f);
            Check(!Physics.Raycast(empty, new Vector3(0, -.49f, 1), out var old, 3.6f, ~0,
                QueryTriggerInteraction.Collide) || !old.collider.transform.IsChildOf(intake), "old carpet target");
        }

        static Scene OpenForReview()
        {
            Check(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch only");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Check(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor changes");
            return EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
        }

        // Read-only Edit Mode check for an existing scene, independent of Fit.
        public static void VerifySaved()
        {
            Verify(OpenForReview());
            Debug.Log("TAXELLE_INTAKE_VERIFIED");
        }

        public static void Refresh()
        {
            var scene = OpenForReview();
            Fit(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            Verify(EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath));
            Debug.Log("TAXELLE_INTAKE_OK");
        }
    }
}
#endif
