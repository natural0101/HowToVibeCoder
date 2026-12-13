#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor4;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    // East archive: keep the clean coffee counter separate from the repair surface.
    // The existing desk, two interactions and kiosk remain independent scene objects.
    public static class SecurityServiceBench
    {
        const string Group = "East service recess";
        const string ScenePath = UpperFloorSceneBuilder.Floor4Path;
        const float WallX = 25.84f, BenchZ = -1.16f, CoffeeZ = 1.23f;
        static readonly Quaternion Inward = Quaternion.Euler(0, -90, 0);
        static readonly Vector3 OldDesk = new(20, 0, -3);
        static readonly Vector3 Bench = new(25.35f, 0, BenchZ);

        static Transform Root(Scene scene, string name) =>
            scene.GetRootGameObjects().Single(r => r.name == name).transform;

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("Security service: " + detail);
        }

        static Transform Desk(Transform props) => props.Cast<Transform>().Single(t =>
            t.name == "f1_desk_empty" && (Vector3.Distance(t.position, OldDesk) < .01f ||
                Vector3.Distance(t.position, Bench) < .01f));

        internal static void Apply(Transform architecture)
        {
            Require(!Application.isPlaying && architecture.name == "Floor4_Architecture", "unexpected root");
            var props = Root(architecture.gameObject.scene, "Floor4_Props");
            var desk = Desk(props);
            var prior = architecture.Find(Group);
            if (prior)
            {
                Require(!prior.GetComponentInChildren<Floor4Station>(true), "a gameplay station was parented to the trim");
                Object.DestroyImmediate(prior.gameObject);
            }
            var recess = new GameObject(Group).transform;
            recess.SetParent(architecture, false);
            recess.SetPositionAndRotation(new Vector3(WallX, 0, 0), Inward);

            // Local x runs along the wall (+world Z); depth is measured from the cassette face.
            Transform Fit(string asset, float along, float y, float depth, float yaw = 0)
            {
                string path = "Assets/Models/" + asset + ".glb";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(prefab && !prefab.GetComponentInChildren<Collider>(true), path);
                var part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, recess)).transform;
                part.SetLocalPositionAndRotation(new Vector3(along, y, depth), Quaternion.Euler(0, yaw, 0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                return part;
            }

            void Station(Floor4StationKind kind, float z, float width, string caption)
            {
                var station = props.Find("F4_" + kind);
                var box = station.GetComponent<BoxCollider>();
                Require(station.GetComponent<Floor4Station>().Kind == kind && box && box.isTrigger, kind.ToString());
                // Intercept the eye ray just in front of the solid top, not around the player's head.
                station.SetPositionAndRotation(new Vector3(25.16f, 0, z), Inward);
                box.size = new Vector3(width, 1.82f, .62f);
                box.center = Vector3.up * .91f;
                string name = "F4_Supply" + kind;
                var old = props.Find(name);
                Require(old && old.Find(name + "Inscription") && !old.GetComponentInChildren<Collider>(true), name);
                Object.DestroyImmediate(old.gameObject);
                // 52 mm splashback, 24 mm stainless barrels, 3 mm to plate centre.
                OfficeSignageBuilder.StandoffPlate(props, name, caption, new Vector3(WallX - .079f, 1.67f, z),
                    Quaternion.Euler(0, 90, 0), 1.04f, .213f,
                    new Color32(34, 42, 40, 255), new Color32(255, 246, 221, 255), .024f);
            }

            Fit("Floor4_CAD/f4_service_liner", 0, 0, 0);

            // 750 mm walnut top. The iron lies across the front of a heat-resistant pad,
            // clear of the laptop and the latches of the tool case.
            desk.SetPositionAndRotation(Bench, Inward);
            PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
            Station(Floor4StationKind.ToolSupply, BenchZ, 1.66f, "ПАЯЛЬНИК / СЕРВИС");
            Fit("Floor1_AAA/f1_prop_toolbox", BenchZ - .50f, .75f, .388f, 7);
            Fit("Floor2_CAD/f2_laptop", BenchZ + .38f, .75f, .398f, -13);
            Fit("Floor1_AAA/Arch_Detail/power_bar", BenchZ - .045f, .75f, .193f);
            var pad = Fit("Floor1_AAA/Arch_Detail/plaque_bezel", BenchZ, .753f, .69f);
            pad.localRotation = Quaternion.Euler(90, 0, 0);
            pad.localScale = new Vector3(.65f, .54f, .1875f);
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/StairAntiSlipBlack.mat");
            Require(mat, "missing repair surface");
            var padFace = pad.GetComponentInChildren<MeshRenderer>();
            padFace.sharedMaterial = mat;
            PrefabUtility.RecordPrefabInstancePropertyModifications(padFace);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pad);
            Fit("Weapons/weapon_solder_90s", BenchZ - .07f, .7755f, .70f, 98);

            // The archive drawer bank isolates the drinks from the tool bench.
            var filing = Fit("Floor4_CAD/f4_archive_cabinet", .225f, 0, .38f);
            var cabinet = filing.gameObject.AddComponent<BoxCollider>();
            cabinet.center = new Vector3(0, 1.05f, .013f);
            cabinet.size = new Vector3(1.015f, 2.1f, .596f);
            var machine = Fit("Environment/prop_coffee_machine", CoffeeZ, 0, .415f);
            var coffee = machine.gameObject.AddComponent<BoxCollider>();
            coffee.center = new Vector3(0, .445f, .02f);
            coffee.size = new Vector3(.88f, .89f, .68f);
            var bin = Fit("Environment/prop_trash_bin", 1.94f, 0, .445f, 17);
            var rim = bin.gameObject.AddComponent<CapsuleCollider>();
            rim.center = Vector3.up * .24f;
            rim.radius = .194f;
            rim.height = .48f;
            Station(Floor4StationKind.Coffee, CoffeeZ, .90f, "КОФЕ / ПЕРЕРЫВ");

            // The cabinet and desk feet rest on the slab, not the drawer fronts.
            var ao = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/FurnitureContactShadowAO.mat");
            Require(ao, "missing contact finish");
            void Contact(float along, float depth, float width, float length)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.name = "ContactShadowAO";
                quad.transform.SetParent(recess, false);
                quad.transform.SetLocalPositionAndRotation(new Vector3(along, .005f, depth), Quaternion.Euler(90, 0, 0));
                quad.transform.localScale = new Vector3(width, length, 1);
                var face = quad.GetComponent<MeshRenderer>();
                face.sharedMaterial = ao;
                face.shadowCastingMode = ShadowCastingMode.Off;
                face.receiveShadows = false;
                face.lightProbeUsage = LightProbeUsage.Off;
                face.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(quad, StaticEditorFlags.BatchingStatic);
            }
            Contact(BenchZ - .734f, .49f, .62f, 1.21f);
            Contact(BenchZ + .734f, .49f, .62f, 1.21f);
            Contact(.225f, .38f, 1.46f, .98f);
            Contact(CoffeeZ, .415f, 1.24f, 1.03f);
            Contact(1.94f, .445f, .62f, .62f);

            // Project the hood past the worktop. Its lower front channel carries a 3.6 m
            // diffuser, so light falls onto the controls rather than behind the machine.
            var hood = Fit("Floor4_CAD/f4_passage_cove", 0, 2.70f, 0);
            hood.localScale = new Vector3(1, 1, 2.45f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hood);
            Fit("Floor2_CAD/f2_ceiling_light", 0, 2.383f, .966f, 90);
            void LightBay(float z, Color tint)
            {
                var lamp = new GameObject("Service task wash").AddComponent<Light>();
                lamp.transform.SetParent(recess, false);
                lamp.transform.SetLocalPositionAndRotation(new Vector3(z, 2.335f, .966f), Quaternion.Euler(108, 0, 0));
                lamp.type = LightType.Spot;
                lamp.shadows = LightShadows.None;
                lamp.color = tint;
                lamp.range = 3.25f;
                lamp.intensity = 4.5f;
                lamp.spotAngle = 100;
                lamp.innerSpotAngle = 65;
            }
            LightBay(BenchZ, new Color(.80f, .92f, 1));
            LightBay(CoffeeZ, new Color(1, .84f, .65f));
        }

        static void Verify(Scene scene)
        {
            var props = Root(scene, "Floor4_Props");
            var recess = Root(scene, "Floor4_Architecture").Find(Group);
            Require(recess && recess.GetComponentsInChildren<Light>().Length == 2 &&
                recess.GetComponentsInChildren<Collider>().Length == 3 &&
                Vector3.Distance(Desk(props).position, Bench) < .001f, "incomplete wall fit");
            var surround = recess.Find("f4_service_liner").GetComponentInChildren<MeshRenderer>().bounds;
            Require(Mathf.Abs(surround.max.x - (WallX + .002f)) < .002f &&
                Mathf.Abs(surround.max.y - 2.359f) < .002f && Mathf.Abs(surround.center.z) < .001f,
                "service backing does not meet the wall or hood");
            Physics.SyncTransforms();
            foreach (var kind in new[] {Floor4StationKind.ToolSupply, Floor4StationKind.Coffee})
            {
                var target = props.Find("F4_" + kind);
                var plate = props.Find("F4_Supply" + kind);
                var mounts = plate.Cast<Transform>().Where(t => t.name.EndsWith("TurnedSpacer")).ToArray();
                Require(mounts.Length == 4 && mounts.All(t => Mathf.Abs(
                    t.GetComponent<Renderer>().bounds.max.x - (WallX - .052f)) < .001f), "floating label: " + kind);
                float z = kind == Floor4StationKind.Coffee ? CoffeeZ : BenchZ;
                var eye = new Vector3(22.8f, 1.65f, z);
                foreach (float height in new[] { .78f, 1.15f, 1.67f })
                {
                    var aim = new Vector3(25.34f, height, z) - eye;
                    Require(Physics.Raycast(eye, aim.normalized, out var hit, 3.2f, ~0,
                        QueryTriggerInteraction.Collide) && hit.transform == target, "blocked approach to " + kind);
                }
            }
        }

        public static void Refresh()
        {
            Require(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted editor batch required");
            AudioListener.volume = 0;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Apply(Root(scene, "Floor4_Architecture"));
            Verify(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(ScenePath);
            Verify(EditorSceneManager.OpenScene(ScenePath));
            Debug.Log("SECURITY_SERVICE_OK");
        }
    }
}
#endif
