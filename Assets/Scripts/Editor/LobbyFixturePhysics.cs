#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // Floor 1 only. Fit the GLB meshes in local axes, not the old layout's
    // rotated world footprints. Preserve identities and interaction code.
    internal static class LobbyFixturePhysics
    {
        const string Path = "Assets/Scenes/Floor1_Entropic.unity";
        const string Desk = "MacBook_WiFi_BaitDesk";
        const string Sofa = "OfficeProps_347/Prop_0_LeatherSofa";
        const string Planter = "OfficeProps_347/Prop_1_PottedFicus";
        const string EastPlanter = "OfficeProps_347/Prop_69_PottedFicus";
        const string WestPlanter = "OfficeProps_347/Prop_66_PottedFicus";
        const string EastCabinet = "OfficeProps_347/Prop_82_FilingCabinet";
        const string Display = "YabloBook screen";
        const string Back = "Sofa backrest", Left = "Sofa left arm", Right = "Sofa right arm";

        static void Check(bool valid, string reason)
        {
            if (!valid) throw new InvalidDataException("Lobby fixtures: " + reason);
        }

        static Transform Fixture(Transform root, string path)
        {
            var t = root.Find(path);
            Check(t && t.GetComponents<BoxCollider>().Length == 1, "expected one root box: " + path);
            return t;
        }

        static void Box(BoxCollider box, Vector3 center, Vector3 size, bool trigger = false)
        {
            box.center = center;
            box.size = size;
            box.isTrigger = trigger;
            box.enabled = true;
            if (PrefabUtility.IsPartOfPrefabInstance(box))
                PrefabUtility.RecordPrefabInstancePropertyModifications(box);
        }

        static void Part(Transform parent, string name, Vector3 center, Vector3 size, bool screen = false)
        {
            var child = parent.Find(name);
            if (!child)
            {
                child = new GameObject(name, typeof(BoxCollider)).transform;
                child.SetParent(parent, false);
            }
            Check(child.GetComponents<Component>().Length == 2 && child.TryGetComponent<BoxCollider>(out _),
                "unexpected child " + name);
            child.gameObject.layer = parent.gameObject.layer;
            child.localPosition = center;
            child.localRotation = screen ? Quaternion.Euler(12.6f, 0, 0) : Quaternion.identity;
            child.localScale = Vector3.one;
            Box(child.GetComponent<BoxCollider>(), Vector3.zero, size, screen);
        }

        internal static void Fit(Transform root)
        {
            Check(!Application.isPlaying && root && root.name == "Floor1_Props_And_Stations", "wrong root");
            var desk = Fixture(root, Desk);
            var sofa = Fixture(root, Sofa);
            Check(desk.TryGetComponent<InteractableStation>(out var station) &&
                station.Kind == StationKind.MacBookBaitDesk, "lost Wi-Fi station");

            // InteractableStation reads the root box for ClosestPoint and its floor
            // ring. Keep the screen separate: an E ray includes triggers, while
            // movement, obstacle casts and the quiet proximity cue ignore them.
            Box(desk.GetComponent<BoxCollider>(), new Vector3(0, .47f, 0), new Vector3(2.49f, .94f, 1.45f));
            Part(desk, Display, new Vector3(.06f, 1.178f, -.1985f),
                new Vector3(.62f, .405f, .022f), true);

            // Spawning at y=0 overwrote the GLB plinth translation. Fit to the imported
            // mesh, not to the GLB node offset: the feet were sunk into the stone.
            var bounds = sofa.GetComponent<MeshFilter>().sharedMesh.bounds;
            Check(Mathf.Abs(bounds.size.y - .96f) < .003f &&
                  Mathf.Abs(bounds.size.x - 2.46f) < .003f, "unknown sofa profile");
            var origin = sofa.position;
            origin.y = -bounds.min.y * sofa.lossyScale.y;
            sofa.position = origin;
            var contactShadow = sofa.Find("ContactShadowAO");
            if (contactShadow) contactShadow.position = new Vector3(origin.x, .008f, origin.z);
            if (PrefabUtility.IsPartOfPrefabInstance(sofa))
                PrefabUtility.RecordPrefabInstancePropertyModifications(sofa);
            // Local -Z is the front. Preserve the open space above the cushions.
            Box(sofa.GetComponent<BoxCollider>(),
                new Vector3(bounds.center.x, (bounds.min.y + .355f) * .5f, bounds.center.z),
                new Vector3(bounds.size.x, .355f - bounds.min.y, bounds.size.z));
            Part(sofa, Back, new Vector3(0, .615f, .347f), new Vector3(2.38f, .52f, .378f));
            Part(sofa, Left, new Vector3(-1.09f, .4875f, -.187f), new Vector3(.28f, .265f, .69f));
            Part(sofa, Right, new Vector3(1.09f, .4875f, -.187f), new Vector3(.28f, .265f, .69f));

            // End the coffee run against the south wall. The old tree sat exactly on
            // the line of sight from reception to the west door, with no solid pot.
            var plant = root.Find(Planter);
            Check(plant && plant.GetComponent<MeshFilter>(), "missing coffee planter");
            plant.localScale = Vector3.one * .86f;
            plant.position = new Vector3(-6.48f, 0f, 6.01f);
            if (PrefabUtility.IsPartOfPrefabInstance(plant))
                PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
            if (!plant.TryGetComponent<BoxCollider>(out var pot)) pot = plant.gameObject.AddComponent<BoxCollider>();
            Box(pot, new Vector3(0, .2825f, 0), new Vector3(.69f, .565f, .69f));

            var east = root.Find(EastPlanter);
            Check(east && east.GetComponent<MeshFilter>(), "missing east planter");
            if (!east.TryGetComponent<BoxCollider>(out var container)) container = east.gameObject.AddComponent<BoxCollider>();
            Box(container, pot.center, pot.size);
            var cabinet = Fixture(root, EastCabinet);
            var cabinetMesh = cabinet.GetComponent<MeshFilter>().sharedMesh.bounds;
            Box(cabinet.GetComponent<BoxCollider>(), cabinetMesh.center, cabinetMesh.size);
        }

        static Transform Props(Scene scene) => scene.GetRootGameObjects()
            .Single(o => o.name == "Floor1_Props_And_Stations").transform;

        static void Verify(Scene scene)
        {
            Physics.SyncTransforms();
            var root = Props(scene);
            var desk = Fixture(root, Desk);
            var sofa = Fixture(root, Sofa);
            var station = desk.GetComponent<InteractableStation>();
            var screen = desk.Find(Display).GetComponent<BoxCollider>();
            var body = desk.GetComponent<BoxCollider>();
            var player = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<PlayerFPSController>(true)).Single();
            Check(desk.GetComponentsInChildren<Collider>(true).Length == 2 && screen.isTrigger && !body.isTrigger &&
                desk.GetComponentsInChildren<InteractableStation>(true).Length == 1 &&
                sofa.GetComponentsInChildren<Collider>(true).Length == 4, "unexpected compound collider");

            // Verify against the actual mesh bounds in the world, not just the
            // dimensions assigned above. Both fixtures are aligned to room axes.
            void Envelope(Transform model)
            {
                // The separate contact shadow extends beyond the feet and is not furniture.
                var mf = model.GetComponent<MeshFilter>();
                Check(mf && mf.sharedMesh, "missing GLB mesh: " + model.name);
                var local = mf.sharedMesh.bounds;
                var art = new Bounds(mf.transform.TransformPoint(local.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    art.Encapsulate(mf.transform.TransformPoint(new Vector3(
                        (i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y,
                        (i & 4) == 0 ? local.min.z : local.max.z)));
                var contact = model.GetComponent<BoxCollider>().bounds;
                foreach (var b in model.GetComponentsInChildren<BoxCollider>()) contact.Encapsulate(b.bounds);
                Check((art.min - contact.min).magnitude < .008f && (art.max - contact.max).magnitude < .008f,
                    $"collision disagrees with GLB: {model.name} mesh={art.ToString("F4")} contact={contact.ToString("F4")}");
            }
            Envelope(desk);
            Envelope(sofa);
            var terminal = root.Find("Bug_Tracker_Terminal");
            var bay = root.Find("f1_exchange_bay");
            var board = root.Find("Contract_Board");
            Check(terminal && bay && board && Vector3.Distance(terminal.position, LobbyFitout.Tracker) < .001f &&
                Vector3.Distance(terminal.position, bay.position) < .001f, "exchange anchor");
            Check(bay.GetComponent<MeshRenderer>().bounds.max.x < board.GetComponent<MeshRenderer>().bounds.min.x,
                "deposit bay overlaps the contracts");
            var sign = terminal.Find("Tracker sign");
            Check(sign && Physics.Raycast(sign.position + Vector3.back * 1.65f, Vector3.forward, out var labelHit,
                2f, ~0, QueryTriggerInteraction.Collide) && labelHit.transform == sign, "exchange sign is inaccessible");
            var labels = root.GetComponentsInChildren<TMPro.TextMeshPro>(true);
            Check(labels.Count(label => label.text == "ЗАПАДНОЕ КРЫЛО") == 2 &&
                  labels.Count(label => label.text == "ВОСТОЧНОЕ КРЫЛО") == 2, "wing names");

            void Aim(Vector3 eye, Vector3 target, Collider expected)
            {
                var origin = desk.TransformPoint(eye);
                var ray = new Ray(origin, desk.TransformPoint(target) - origin);
                Check(Physics.Raycast(ray, out var hit, player.InteractDistance, ~0, QueryTriggerInteraction.Collide)
                    && hit.collider == expected
                    && ReferenceEquals(hit.collider.GetComponentInParent<IInteractable>(), station),
                    $"interaction ray missed {expected.name} from {eye}, got {hit.collider?.name} at {hit.point}");
            }
            // Independent samples from the luminous LCD, not the hit box centre.
            foreach (var eye in new[] { new Vector3(.06f, 1.66f, 1.65f), new Vector3(.06f, 1.66f, -1.5f),
                                         new Vector3(2.04f, 1.66f, -1.45f) })
            {
                Aim(eye, new Vector3(.06f, 1.178f, -.191f), screen);
                Aim(eye, new Vector3(-.21f, 1.015f, -.227f), screen);
                Aim(eye, new Vector3(.33f, 1.342f, -.154f), screen);
            }
            foreach (int side in new[] { -1, 1 })
                Aim(new Vector3(side, 1.66f, 1.65f), new Vector3(side, .94f, .5f), body);

            void Seat(float x, float z, float height)
            {
                var origin = sofa.TransformPoint(x, 1.4f, z);
                Check(Physics.Raycast(origin, -sofa.up, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.transform.IsChildOf(sofa) &&
                    Mathf.Abs(sofa.InverseTransformPoint(hit.point).y - height) < .003f, "seat profile");
            }
            Seat(0, -.2f, .355f);
            Seat(-1.1f, -.2f, .62f);
            Seat(1.1f, -.2f, .62f);
            Seat(0, .31f, .875f);

            // Trace the controller through the coffee aisle and around both sides
            // of the desk. Exclude only the west leaves that retract on unlock.
            var capsule = player.GetComponent<CharacterController>();
            var low = Vector3.up * (.05f + capsule.radius);
            var high = Vector3.up * (.05f + capsule.height - capsule.radius);
            void Walk(params Vector2[] path)
            {
                for (int i = 1; i < path.Length; i++)
                {
                    var a = new Vector3(path[i-1].x, 0, path[i-1].y);
                    var step = new Vector3(path[i].x, 0, path[i].y) - a;
                    foreach (var hit in Physics.CapsuleCastAll(a + low, a + high, capsule.radius,
                             step.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var gate = hit.collider.GetComponentInParent<QuarantineGateController>();
                        if (gate && gate.Zone == QuarantineZone.West && gate.Leaves.Contains(hit.transform)) continue;
                        throw new InvalidDataException("Lobby path blocked by " + hit.collider.name + " near " + hit.point);
                    }
                }
            }
            var tree = Fixture(root, Planter);
            var foliage = tree.GetComponent<Renderer>().bounds;
            Check(foliage.min.z > 5.34f && foliage.max.z < 6.88f &&
                  Mathf.Abs(foliage.min.y) < .02f, "planter penetrates wall, floor or sightline: " + foliage);
            Walk(new(0, 7.05f), new(-3.3f, 6.94f), new(-5.65f, 7.15f), new(-8.2f, 7.15f),
                new(-10.36f, 6.24f), new(-12.34f, 6.20f));
            Walk(new(-4.47f, 8.13f), new(-5.83f, 7.66f), new(-7.36f, 7.65f),
                new(-8.67f, 7.05f), new(-8.8f, 6.38f), new(-10.36f, 6.24f));
            Walk(new(-10.36f, 6.24f), new(-10.36f, 9.35f), new(-12.34f, 9.35f));
            var west = Fixture(root, WestPlanter);
            var pot = west.GetComponent<BoxCollider>();
            Check(pot.enabled && !pot.isTrigger && Mathf.Abs(pot.bounds.min.y) < .02f &&
                  west.GetComponent<Renderer>().bounds.min.x > -12f, "planter obstructs the west work aisle");
            Walk(new(-18.65f, .4f), new(-18.65f, -3.4f));
            Walk(new(-18.65f, -3.4f), new(-18.65f, .4f));
            var east = Fixture(root, EastPlanter);
            var cabinet = Fixture(root, EastCabinet);
            var box = cabinet.GetComponent<BoxCollider>().bounds;
            Check((box.size - cabinet.GetComponent<Renderer>().bounds.size).magnitude < .015f &&
                  box.min.y > -.03f && box.max.z < 12.6f && east.GetComponent<Renderer>().bounds.min.z > 16.4f,
                  "east furniture profile or exit clearance: " + box);
            Walk(new(10.55f, 14.5f), new(13f, 14.5f), new(16.1f, 14.5f));
        }

        public static void Refresh()
        {
            Check(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch only");
            AudioListener.volume = 0f;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Check(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor changes");
            var scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Single);
            Fit(Props(scene));
            LobbyFitout.FitExchange(Props(scene));
            Verify(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Path)) throw new IOException(Path);
            Verify(EditorSceneManager.OpenScene(Path, OpenSceneMode.Single));
            Debug.Log("LOBBY_FIXTURES_OK: 9 LCD rays, 2 counter edges, 4 sofa contacts, both approaches; verified on reload.");
        }
    }
}
#endif
