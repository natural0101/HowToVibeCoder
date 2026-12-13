#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    // Attach the acoustic island to the slab above the three existing audit desks.
    // No floor-plan changes: the two approach lanes and both sightlines stay open.
    internal static class SecurityAuditIsland
    {
        const string Group = "AuditIsland";
        const string Path = UpperFloorSceneBuilder.Floor4Path;
        static readonly string[] Choices = { "F4_PersonalKeys", "F4_ServiceReplay" };

        static void Check(bool ok, string issue)
        {
            if (!ok) throw new InvalidDataException("Audit island: " + issue);
        }

        static Transform Root(Scene scene, string name) =>
            scene.GetRootGameObjects().Single(go => go.name == name).transform;

        static void RemoveTrim(Transform node)
        {
            Check(node && !node.GetComponentInChildren<Collider>(true), "missing or interactive trim");
            Object.DestroyImmediate(node.gameObject);
        }

        internal static void Apply(Transform architecture)
        {
            Check(!Application.isPlaying && architecture.name == "Floor4_Architecture", "unexpected root");
            var old = architecture.Find(Group);
            if (old) RemoveTrim(old);
            var parent = new GameObject(Group).transform;
            parent.SetParent(architecture, false);
            var centre = new Vector3(-13, 0, 13.72f);

            Transform Fit(string asset, Vector3 position, Vector3 scale)
            {
                string path = "Assets/Models/Floor4_CAD/f4_" + asset + ".glb";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Check(prefab && !prefab.GetComponentInChildren<Collider>(true), path);
                var part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
                part.position = position;
                part.localScale = scale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                var body = part.GetComponentsInChildren<MeshRenderer>().Single();
                body.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
                return part;
            }

            Fit("audit_cloud", centre + Vector3.up * 3.80f, Vector3.one);
            Fit("audit_weave", centre, new Vector3(6.15f / 3.96f, 1, 4.45f / 4));
            Fit("audit_weave", new Vector3(-20.5f, 0, 19.85f), new Vector3(6.38f / 3.96f, 1, 3.56f / 4));
            Fit("waiting_pendants", new Vector3(-20.5f, 0, 18.9f), Vector3.one);

            // The low table has a 430 mm top. Seat each item by the actual underside of the import.
            void OnTable(string asset, float dx, float dz, float yaw)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Models/Floor1_AAA/Arch_Detail/" + asset + ".glb");
                Check(prefab && !prefab.GetComponentInChildren<Collider>(true), asset);
                var part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
                part.SetPositionAndRotation(new Vector3(-20.5f + dx, 0, 18.9f + dz), Quaternion.Euler(0, yaw, 0));
                var meshes = part.GetComponentsInChildren<MeshRenderer>();
                part.position += Vector3.up * (.43f - meshes.Min(m => m.bounds.min.y));
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
            OnTable("intake_folders", -.24f, .036f, 15);
            OnTable("porcelain_cup", .35f, -.06f, 42);
            // Soft local spill. Keep the existing shadow-casting portrait light on Viktoria.
            void Pool(string name, Vector3 from, Vector3 to, Color tint, float intensity, float range, float degrees)
            {
                var socket = new GameObject(name).transform;
                socket.SetParent(parent, false);
                socket.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                var light = socket.gameObject.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = degrees;
                light.innerSpotAngle = .55f * degrees;
                light.intensity = intensity;
                light.range = range;
                light.color = tint;
                light.shadows = LightShadows.None;
            }
            foreach (float x in new[] { -14.4f, -11.6f })
                Pool("ReadingLight", new Vector3(x, 3.73f, 12.15f), new Vector3(x, .92f, 12.7f),
                    new Color(1f, .93f, .84f), 18f, 5.2f, 78);
            Pool("CounterRim", new Vector3(-14.32f, 3.73f, 15.26f), new Vector3(-13f, 1.4f, 14.8f),
                new Color(.93f, .96f, 1f), 12f, 4.8f, 90);
            Pool("ReflectedLight", new Vector3(-13, 2.45f, 13.72f), new Vector3(-13, 4f, 13.72f),
                new Color(1f, .88f, .74f), 3.6f, 4.1f, 148);
            Pool("WaitingWall", new Vector3(-17.85f, 4.4f, 21.3f), new Vector3(-18.4f, 1.25f, 23.1f),
                new Color(1f, .86f, .68f), 24, 7.4f, 108);
            Pool("WaitingTable", new Vector3(-20.5f, 2.15f, 18.9f), new Vector3(-20.5f, .42f, 19.7f),
                new Color(1f, .86f, .68f), 8f, 4.8f, 116);
            FitRelief(parent);
            SecurityCameraSupports.Apply(architecture);
            OfficeGrounding.Bake(architecture.gameObject.scene, 4);
        }

        // Keep the artwork independent of the interactive desks. Its folded edges
        // overlap the structural panel face without penetrating the metal dado.
        static void FitRelief(Transform island)
        {
            const string id = "WestAcousticRelief";
            var old = island.Find(id);
            if (old) RemoveTrim(old);
            var wall = new GameObject(id).transform;
            wall.SetParent(island, false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor4_CAD/f4_wave_relief.glb");
            Check(prefab && !prefab.GetComponentInChildren<Collider>(true), "relief CAD");
            var part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, wall)).transform;
            part.SetPositionAndRotation(new Vector3(-25.836f, 2.88f, 11.6f), Quaternion.Euler(0, 90, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            var mesh = part.GetComponentsInChildren<MeshRenderer>().Single();
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
            foreach (float z in new[] { 7.48f, 11.6f, 15.72f })
            {
                var socket = new GameObject("Relief grazer").transform;
                socket.SetParent(wall, false);
                socket.SetPositionAndRotation(new Vector3(-24.68f, 4.62f, z),
                    Quaternion.LookRotation(new Vector3(-1.04f, -1.83f, -.34f)));
                var light = socket.gameObject.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 110;
                light.innerSpotAngle = 60;
                light.color = new Color(1f, .84f, .68f);
                light.shadows = LightShadows.None;
                light.range = 4.4f;
                light.intensity = 11;
            }
        }

        static string[] Volumes(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Collider>(true))
            .Select(c => FormattableString.Invariant($"{c.name}:{c.GetType().Name}:{c.enabled}:{c.isTrigger}:{c.transform.position:F4}:{c.bounds.center:F4}:{c.bounds.size:F4}"))
            .OrderBy(v => v, StringComparer.Ordinal).ToArray();

        static void Verify(Scene scene, string[] volumes)
        {
            var island = Root(scene, "Floor4_Architecture").Find(Group);
            Check(island && !island.GetComponentInChildren<Collider>(true) &&
                island.GetComponentsInChildren<Light>().All(l => l.shadows == LightShadows.None), "clearance");
            var bodies = island.GetComponentsInChildren<MeshRenderer>();
            var relief = bodies.Single(b => b.name == "f4_wave_relief").bounds;
            Check(Mathf.Abs(relief.min.x + 25.84f) < .02f && relief.max.x > -25.62f &&
                  relief.max.x < -25.55f && relief.min.y > 1.25f && relief.max.y < 4.50f, "relief wall clearance");
            var canopy = bodies.Single(b => b.name == "f4_audit_cloud").bounds;
            var pendants = bodies.Single(b => b.name == "f4_waiting_pendants").bounds;
            Check(Mathf.Abs(pendants.max.y - 7.14f) < .002f && pendants.min.y > 2.12f, "pendants");
            var textile = bodies.Single(b => b.name == "f4_audit_weave" && b.bounds.center.z < 16).bounds;
            Check(Mathf.Abs(canopy.max.y - 7.14f) < .002f && canopy.min.y > 3.75f, "suspension height");
            Check(Mathf.Abs(textile.max.y - .008f) < .001f && Mathf.Abs(textile.size.x - 6.15f) < .001f, "carpet");
            foreach (var name in Choices)
            {
                var stand = Root(scene, "Floor4_Props").Find(name);
                var faces = stand.GetComponentsInChildren<TextMeshPro>();
                Check(faces.Length == 2 && faces[0].text == faces[1].text &&
                    Vector3.Dot(faces[0].transform.forward, faces[1].transform.forward) < -.93f, name);
            }
            Check(Volumes(scene).SequenceEqual(volumes), "gameplay volumes changed");
        }

        public static void Refresh() => Refresh(false);
        public static void RefreshRelief() => Refresh(true);

        static void Refresh(bool reliefOnly)
        {
            Check(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch session required");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Check(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor scene");
            var scene = EditorSceneManager.OpenScene(Path);
            var volumes = Volumes(scene);
            var architecture = Root(scene, "Floor4_Architecture");
            if (reliefOnly) FitRelief(architecture.Find(Group));
            else
            {
                var props = Root(scene, "Floor4_Props");
                foreach (string name in Choices) RemoveTrim(props.Find(name));
                UpperFloorSceneBuilder.AuditLabels(props);
                Apply(architecture);
            }
            Verify(scene, volumes);
            EditorSceneManager.MarkSceneDirty(scene);
            Check(EditorSceneManager.SaveScene(scene), "could not save");
            Verify(EditorSceneManager.OpenScene(Path), volumes);
            Debug.Log($"AUDIT_ISLAND_OK: retained {volumes.Length} volumes, two double-sided labels");
        }
    }
}
#endif
