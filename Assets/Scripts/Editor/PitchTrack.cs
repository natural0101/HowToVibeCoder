#if UNITY_EDITOR
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    internal static class PitchTrack
    {
        // The tripod feet and the trigger must both clear the 6 m glass arc.
        internal static readonly Vector3 ArenaRing = new Vector3(4.62f, 0, -12.22f);
        const string Rig = "PitchTrack";
        const string Arc = "Assets/Models/Floor2_CAD/f2_pitch_arc_light.glb";

        internal static bool IsPractical(Light lamp)
        {
            var station = lamp.GetComponentInParent<Floor2InteractableStation>();
            return (station && station.Lamp == lamp) ||
                   (lamp.transform.parent && lamp.transform.parent.name == Rig);
        }

        // The glTF packs the 12.2 m top into one quadrant alongside the side
        // strips. Read the actual UV bounds rather than stretching one walnut knot.
        private static void FitOak(Transform room)
        {
            var platform = room.Find("f2_arena_oak_floor").GetComponentInChildren<MeshRenderer>();
            var mesh = platform.GetComponent<MeshFilter>().sharedMesh;
            var uv = mesh.uv;
            var vertices = mesh.vertices;
            var min = Vector2.one;
            var max = Vector2.zero;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (vertices[i].y < mesh.bounds.max.y - .0001f) continue;
                min = Vector2.Min(min, uv[i]);
                max = Vector2.Max(max, uv[i]);
            }
            Vector2 size = max - min;
            if (Mathf.Abs(size.x - .48f) > .001f || Mathf.Abs(size.y - .48f) > .001f)
                throw new InvalidDataException("Platform UV bounds: " + min + " / " + max);

            Texture2D Load(string name, bool normal)
            {
                string src = "Assets/Textures/Floor2/" + name + ".png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(src);
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != type || importer.anisoLevel != 8 || importer.wrapMode != TextureWrapMode.Clamp)
                {
                    importer.textureType = type;
                    importer.sRGBTexture = !normal;
                    importer.anisoLevel = 8;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(src);
            }
            var albedo = Load("PitchOak", false);
            var normalMap = Load("PitchOakNormal", true);
            const string asset = "Assets/Materials/Generated/PitchOak.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(asset);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PitchOak" };
                AssetDatabase.CreateAsset(mat, asset);
            }
            Vector2 scale = new Vector2(1f / size.x, 1f / size.y);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", scale);
            mat.SetTextureOffset("_BaseMap", -Vector2.Scale(min, scale));
            mat.SetTexture("_BumpMap", normalMap);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale", .76f);
            mat.SetFloat("_Smoothness", .34f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            platform.sharedMaterial = mat;
            PrefabUtility.RecordPrefabInstancePropertyModifications(platform);
        }

        internal static void Fit(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var room = roots.Single(o => o.name == "Floor2_HR_Architecture").transform;
            var old = room.Find(Rig);
            if (old)
            {
                if (old.GetComponentInChildren<Collider>(true)) throw new InvalidDataException("Interactive track");
                Object.DestroyImmediate(old.gameObject);
            }
            var lamps = roots.SelectMany(r => r.GetComponentsInChildren<Floor2InteractableStation>(true))
                .Where(s => s.Kind == Floor2StationKind.RingLight).ToArray();
            if (lamps.Length != 2) throw new InvalidDataException("Expected interview and pitch ring lights");
            foreach (var station in lamps)
            {
                if (station.StationId == "arena_light") station.transform.position = ArenaRing;
                station.Lamp.gameObject.SetActive(true);
                station.Lamp.lightmapBakeType = LightmapBakeType.Realtime;
                if (!station.Lamp.isActiveAndEnabled) throw new InvalidDataException(station.name);
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Arc);
            if (!prefab || prefab.GetComponentInChildren<Collider>(true)) throw new InvalidDataException(Arc);
            var centre = new Vector3(0, 0, -15);
            var track = new GameObject(Rig).transform;
            track.SetParent(room, false);
            var tungsten = new Color(1f, .88f, .71f);
            var pearl = new Color(1f, .96f, .90f);

            void Beam(string label, Vector3 socket, Vector3 aim, Color tint, float power, float range, float cone)
            {
                var light = new GameObject(label).AddComponent<Light>();
                light.transform.SetParent(track, false);
                light.transform.SetPositionAndRotation(socket, Quaternion.FromToRotation(Vector3.forward, (aim - socket).normalized));
                light.type = LightType.Spot;
                light.spotAngle = cone;
                light.innerSpotAngle = .48f * cone;
                light.range = range;
                light.intensity = power;
                light.color = tint;
                light.shadows = LightShadows.None;
            }

            // Curved extrusion centred on the hatch. Leave its full travel and the descending chair free.
            foreach (int side in new[] { -1, 1 })
            foreach (int end in new[] { -1, 1 })
            {
                var part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, track)).transform;
                part.position = centre;
                var mesh = part.GetComponentsInChildren<MeshRenderer>().Single();
                Vector3 radial = new Vector3(side * 2.65f, 0, end * 3.84f);
                part.rotation = Quaternion.FromToRotation(Vector3.ProjectOnPlane(mesh.bounds.center - centre, Vector3.up), radial);
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
                var b = mesh.bounds;
                if (b.min.y < 3.65f || Mathf.Abs(b.max.y - 4.34f) > .005f ||
                    (end < 0 ? b.max.z > -17.92f : b.min.z < -12.08f))
                    throw new InvalidDataException("Hatch clearance " + b);
                Vector3 socket = centre + radial + Vector3.up * 3.70f;
                Beam("Stage crosslight " + side + "/" + end, socket,
                    centre + new Vector3(side * 1.55f, .72f, end * 1.16f),
                    end > 0 ? pearl : tungsten, 26f, 7.65f, 96f);
                if (end < 0)
                    Beam("Act table " + side, socket, new Vector3(side * 2f, .81f, -19.8f),
                        pearl, 11.5f, 5.25f, 108f);
            }
            Beam("Hatch bounce", centre + Vector3.up * 2.8f, centre + Vector3.up * 4.32f,
                pearl, 1.45f, 6.6f, 158f);
            FitSurfaces(scene);
        }

        // Two wheeled boards sit in front of the planters, outside the sliding
        // door pockets. Their printed UVs overlap and are not lightmap UVs.
        internal static Vector3 BoardPosition(int side) => new Vector3(side * 5.79f, 0, -21.28f);

        private static void FitSurfaces(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var room = roots.Single(o => o.name == "Floor2_HR_Architecture").transform;
            FitOak(room);
            var track = room.Find(Rig);
            var boards = roots.Single(o => o.name == "Floor2_HR_Props")
                .GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "f2_product_board").ToArray();
            if (boards.Length != 2) throw new InvalidDataException("Expected two pitch workboards");
            var trim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DepartmentArenas/ArenaFrame_F2.mat");
            var lens = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/CeilingCoveWarmGlow.mat");
            if (!trim || !lens) throw new InvalidDataException("Missing downlight finish");
            foreach (int side in new[] { -1, 1 })
            {
                var board = boards.Single(r => r.transform.position.x * side > 0);
                board.transform.position = BoardPosition(side);
                PrefabUtility.RecordPrefabInstancePropertyModifications(board.transform);
                Floor2StanleyBakeOverhaul.UseBakedProbes(board);

                // Aiming across the glass from inside the ring leaves two bright discs on
                // the panes. Fit a recessed downlight outside the glazing on either side.
                string label = "Sprint wash " + side;
                var prior = track.Find(label);
                var light = prior ? prior.GetComponent<Light>() : new GameObject(label).AddComponent<Light>();
                light.transform.SetParent(track, false);
                light.transform.position = new Vector3(5.5f * side, 4.24f, -19.5f);
                light.transform.forward = board.bounds.center + Vector3.up * .46f - light.transform.position;
                light.type = LightType.Spot;
                light.spotAngle = 53f;
                light.innerSpotAngle = 23f;
                light.range = 5.75f;
                light.intensity = 18f;
                light.color = new Color(1f, .96f, .90f);
                light.shadows = LightShadows.None;
                void Disc(string suffix, float y, float diameter, float height, Material finish)
                {
                    var existing = track.Find(label + suffix);
                    var disc = existing ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    if (!existing)
                    {
                        disc.name = label + suffix;
                        Object.DestroyImmediate(disc.GetComponent<Collider>());
                        disc.transform.SetParent(track, false);
                    }
                    disc.transform.position = new Vector3(light.transform.position.x, y, light.transform.position.z);
                    disc.transform.localScale = new Vector3(diameter, height * .5f, diameter);
                    var renderer = disc.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = finish;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                Disc(" bezel", 4.278f, .19f, .034f, trim);
                Disc(" lens", 4.260f, .125f, .005f, lens);
            }
        }

        public static void RefreshSurfaces() => RefreshScene(false);
        public static void Refresh() => RefreshScene(true);

        private static void RefreshScene(bool rebuildTrack)
        {
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            int Count() => scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Collider>(true).Length);
            int before = Count();
            if (rebuildTrack)
            {
                Floor2SceneBuilder.FitPitchBenches(scene);
                Fit(scene);
            }
            else FitSurfaces(scene);
            var gates = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>())
                .Where(t => t.name == "PitchEntry" || t.name == "PitchExit").ToArray();
            if (gates.Length != 2) throw new InvalidDataException("Expected both pitch gates");
            foreach (var gate in gates) DepartmentArenaBuilder.FitPitchHeader(gate);
            OfficeGrounding.Bake(scene, 2);
            if (before != Count() || !EditorSceneManager.SaveScene(scene)) throw new IOException("Pitch geometry");
            Debug.Log("PITCH_TRACK_OK " + before);
        }
    }
}
#endif
