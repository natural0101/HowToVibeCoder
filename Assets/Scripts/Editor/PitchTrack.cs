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
        }

        public static void Refresh()
        {
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            int Count() => scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Collider>(true).Length);
            int before = Count();
            Floor2SceneBuilder.FitPitchBenches(scene);
            Fit(scene);
            if (before != Count() || !EditorSceneManager.SaveScene(scene)) throw new IOException("Pitch geometry");
            Debug.Log("PITCH_TRACK_OK " + before);
        }
    }
}
#endif
