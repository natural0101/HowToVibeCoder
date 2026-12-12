#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor4;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Finish only the existing central security passage. All clearances are set by the source CAD.</summary>
    public static class SecurityPassageBuilder
    {
        const string ScenePath = UpperFloorSceneBuilder.Floor4Path;
        const string Cad = "Assets/Models/Floor4_CAD/";
        const string Marker = "SecurityPassageCoves";
        static Transform Architecture(Scene scene) =>
            scene.GetRootGameObjects().Single(r => r.name == "Floor4_Architecture").transform;
        static T[] Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        static void Require(bool ok, string issue)
        {
            if (!ok) throw new InvalidOperationException("Security passage: " + issue);
        }

        // Snapshot authored interaction and collision volumes in world space. Do not compare transient instance IDs.
        static string[] Volumes(Scene scene)
        {
            return Find<Collider>(scene).Select(c => FormattableString.Invariant(
                    $"{c.name}:{c.GetType().Name}:{c.enabled}:{c.isTrigger}:{c.transform.position:F4}:{c.bounds.center:F4}:{c.bounds.size:F4}"))
                .Concat(Find<Floor4Station>(scene).Select(s => FormattableString.Invariant(
                    $"{s.name}:{s.Kind}:{s.Index}:{s.transform.position:F4}:{s.transform.rotation:F4}")))
                .OrderBy(v => v, StringComparer.Ordinal).ToArray();
        }

        [MenuItem("HowToVibeCoder/Refresh Floor 4 Security Passage")]
        public static void Refresh()
        {
            Require(!Application.isPlaying, "edit mode required");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor scene");
            var original = File.ReadAllBytes(ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var before = Volumes(scene);
            try
            {
                Apply(Architecture(scene));
                Verify(scene, before);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "could not save scene");
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Verify(scene, before);
                Debug.Log($"SECURITY_PASSAGE_OK 4 framed portals, 10 coves, 6 relief signs, 4 ceiling keys, {before.Length} preserved volumes");
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!File.ReadAllBytes(ScenePath).SequenceEqual(original))
                {
                    File.WriteAllBytes(ScenePath, original);
                    AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceSynchronousImport);
                }
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                throw;
            }
        }

        static IEnumerable<Transform> Models(Transform root, string id) =>
            root.Cast<Transform>().Where(t => t.name == id);
        static IEnumerable<Transform> HallWalls(Transform root) =>
            Models(root, "f4_wall").Where(t => Mathf.Abs(t.position.x) == 7f);
        static IEnumerable<Transform> Deck(Transform root) =>
            Models(root, "f4_floor").Where(t => t.position.y == 0 && Mathf.Abs(t.position.x) <= 4 && t.position.z >= -10);
        static Material Finish(string id)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/UpperFloors/" + id + ".mat");
            Require(m && m.GetTexture("_BaseMap"), "missing finish or albedo: " + id);
            return m;
        }

        // Keep the folded edges, inner structure and handrail intact. Imported meshes have UVs
        // but no tangent stream: use colour and controlled satin response, not an invalid normal map.
        static MeshRenderer Slot(Transform t, string original, Material finish, bool apply)
        {
            foreach (var renderer in t.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                int index = Array.FindIndex(slots, m => m && (m.name == original || m == finish));
                if (index < 0) continue;
                if (apply && slots[index] != finish)
                {
                    slots[index] = finish;
                    renderer.sharedMaterials = slots;
                    if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                Require(renderer.sharedMaterials[index] == finish, "unbound finish " + finish.name);
                return renderer;
            }
            throw new InvalidOperationException("Missing surface " + original + " on " + t.name);
        }

        // Locate the actual luminous face, not the tile origin or the nearest gameplay object.
        static Vector3 Aperture(Transform t, string materialName)
        {
            foreach (var renderer in t.GetComponentsInChildren<MeshRenderer>())
            {
                int slot = Array.FindIndex(renderer.sharedMaterials, m => m && m.name == materialName);
                if (slot < 0) continue;
                var b = renderer.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(slot).bounds;
                Require(b.size.y < .06f && Mathf.Max(b.size.x, b.size.z) > 1, "invalid lens bounds");
                return renderer.transform.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            }
            throw new InvalidOperationException("Missing luminous aperture: " + materialName);
        }

        static void Finishes(Transform root, bool apply)
        {
            var resin = Finish("SecurityResin");
            var stone = Finish("SecurityStone");
            var enamel = Finish("SecurityPowdercoat");
            foreach (var wall in HallWalls(root))
                Slot(wall, "Security cassette powdercoat", enamel, apply);
            foreach (var slab in Deck(root))
                Slot(slab, "Graphite service deck 4", slab.position.x == 0 ? stone : resin, apply);
        }

        static void Ceiling(Transform root, bool apply)
        {
            var lights = Find<Light>(root.gameObject.scene).Where(l => l.name == "SecurityRoute")
                .OrderByDescending(l => l.transform.position.z).ToArray();
            Require(lights.Length == 4, "expected four passage lights");
            var lamps = Models(root, "f4_service_ceiling")
                .Where(t => t.position.y > 7 && Mathf.Abs(t.position.x) < .1f).ToArray();
            var portals = Models(root, "f4_portal_rib").OrderByDescending(t => t.position.z).ToArray();
            Require(portals.Length == 4, "expected four existing portal roots");
            for (int i = 0; i < lights.Length; i++)
            {
                var key = lights[i];
                var portal = portals[i];
                var panel = lamps.Single(t => Mathf.Abs(t.position.z - portal.position.z - 2) < .01f);
                var lens = Aperture(panel, "Recessed linear diffuser") - Vector3.up * .08f;
                Require(portal.GetComponentsInChildren<MeshRenderer>().Any(r =>
                    r.sharedMaterials.Any(m => m && m.name == "Opal guide diffuser")), "old portal mesh at " + portal.position);
                if (apply)
                {
                    // Cross-light the entry face, not the back of the casing.
                    var target = portal.position + new Vector3(-.25f, .85f, .36f);
                    key.transform.SetPositionAndRotation(lens, Quaternion.LookRotation(target - lens));
                    key.intensity = 58;
                    key.color = new Color(.93f, .97f, 1);
                    key.spotAngle = 78;
                    key.innerSpotAngle = 49;
                }
                Require(Vector3.Distance(key.transform.position, lens) < .002f, "detached ceiling key");
                Require((key.shadows != LightShadows.None) == (Mathf.Abs(portal.position.z) == 8f),
                    "unexpected change to passage shadow budget");
            }
        }

        static Transform Fit(Transform group, string id, Vector3 position, Quaternion rotation)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Cad + id + ".glb");
            Require(model && !model.GetComponentInChildren<Collider>(true), "invalid decorative model " + id);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(model, group);
            body.transform.SetPositionAndRotation(position, rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(body.transform);
            return body.transform;
        }

        static string Sign(Vector3 at)
        {
            // Facing the west wall, right points north; on the east wall right points south.
            // Biometric readers are at (-13, 10) and (13.65, -2.5), while the polygraph is west.
            if (at.z == 6) return at.x < 0 ? "f4_sign_bio" : "f4_sign_audit";
            if (at.z == 2) return at.x < 0 ? "f4_sign_pulse" : "f4_sign_bio";
            return at.z == -6 ? "f4_sign_camera" : null;
        }

        internal static void Apply(Transform root)
        {
            Require(!Application.isPlaying && root.name == "Floor4_Architecture", "invalid target");
            Require(HallWalls(root).Count() == 10 && Deck(root).Count() == 27, "unexpected corridor layout");
            var old = root.Find(Marker);
            if (old)
            {
                Require(!old.GetComponentInChildren<Collider>(true) && !old.GetComponentInChildren<Floor4Station>(true),
                    "unexpected gameplay component inside fixture group");
                Object.DestroyImmediate(old.gameObject);
            }
            var group = new GameObject(Marker).transform;
            group.SetParent(root, false);
            Finishes(root, true);
            Ceiling(root, true);
            foreach (var panel in Deck(root).Where(d => d.position.x == 0))
                Fit(group, "f4_passage_border", panel.position, Quaternion.identity);
            foreach (var wall in HallWalls(root))
            {
                var inward = wall.position.x < 0 ? Vector3.right : Vector3.left;
                // The folded partition is asymmetric: its front is 160 mm, its back 100 mm.
                float face = Vector3.Dot(wall.forward, inward) > 0 ? .16f : .10f;
                var plane = wall.position + inward * face;
                var rotation = Quaternion.LookRotation(inward);
                var id = Sign(wall.position);
                if (id != null) Fit(group, id, plane + Vector3.up * 2.21f, rotation);
                var cove = Fit(group, "f4_passage_cove", plane + Vector3.up * 4.8f, rotation);
                var lens = Aperture(cove, "Passage indirect diffuser");
                foreach (float along in new[] { -.86f, .86f })
                {
                    // Sample the continuous lens on either side of the panel seam so the
                    // grazing wash reads as a single luminous hood rather than a puck lamp.
                    var emitter = new GameObject("PassageWallWash");
                    emitter.transform.SetParent(group, false);
                    emitter.transform.SetPositionAndRotation(lens - Vector3.up * .07f + Vector3.forward * along,
                        Quaternion.LookRotation(Vector3.down + inward * .62f));
                    var light = emitter.AddComponent<Light>();
                    light.type = LightType.Spot;
                    light.color = new Color(1f, .91f, .78f);
                    light.shadows = LightShadows.None;
                    light.spotAngle = 118;
                    light.innerSpotAngle = 55;
                    light.range = 4.35f;
                    light.intensity = 6f;
                }
            }
        }

        static void Verify(Scene scene, string[] before)
        {
            var root = Architecture(scene);
            var group = root.Find(Marker);
            Require(group && Models(group, "f4_passage_cove").Count() == 10 &&
                Models(group, "f4_passage_border").Count() == 9, "missing trim");
            Require(group.GetComponentsInChildren<Light>().Count(l => l.enabled && l.shadows == LightShadows.None) == 20,
                "unexpected cove lighting");
            Require(HallWalls(root).Count() == 10 && Deck(root).Count() == 27, "incomplete corridor");
            foreach (var wall in HallWalls(root))
            {
                var id = Sign(wall.position);
                if (id == null) continue;
                var installed = Models(group, id).Single(t => Mathf.Sign(t.position.x) == Mathf.Sign(wall.position.x));
                Require(Vector3.Dot(installed.forward, Vector3.right) * wall.position.x < -6.99f &&
                    Mathf.Abs(installed.position.z - wall.position.z) < .001f, "misdirected sign: " + id);
            }
            Finishes(root, false);
            Ceiling(root, false);
            Require(Volumes(scene).SequenceEqual(before), "a collider or station changed");
        }
    }
}
#endif
