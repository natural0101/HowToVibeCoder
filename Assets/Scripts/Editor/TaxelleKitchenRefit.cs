#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // Visual refit of the existing kitchen, not a reconstruction of Floor 2.
    // The quartz and cabinet still own their original coarse movement colliders.
    public static class TaxelleKitchenRefit
    {
        const string ScenePath = "Assets/Scenes/Floor2_HR.unity";
        const string ModelPath = "Assets/Models/Floor2_CAD/f2_sink_insert.glb";
        const string Wash = "Espresso task wash";
        const string CupSupport = "Espresso cup rest";
        const float HalfWidth = .350f, HalfDepth = .210f;
        const float Deck = .863f;
        static readonly string[] Pieces = {
            "DropInFlange", "PressedBowl", "MixerFoot", "SwanNeck", "Aerator",
            "AmberPump", "EspressoBridge", "StonewareCup", "CondimentTray"
        };

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("Taxelle kitchen: " + detail);
        }

        static Transform Zone(Scene scene) => scene.GetRootGameObjects()
            .Single(o => o.name == "Floor2_ArchitecturalOverhaul").transform.Find("Zone_01_KitchenCoffeePoint");

        static Bounds Part(Transform zone, string name)
        {
            var node = zone.Find(name);
            Require(node, "missing " + name);
            var renderers = node.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            Require(renderers.Length > 0, "missing surface: " + name);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static Vector3 CutPosition(Bounds quartz) =>
            new(quartz.center.x - .15f, quartz.max.y, quartz.center.z - .020f);

        // A single continuous annulus, including the inside walls of the cut.
        // Generate in world metres but keep the component's original local frame
        // and material. Each UV plane is continuous across the mitred corners.
        static void Cut(Transform panel, Vector3 sink, float rear)
        {
            var box = panel.GetComponent<BoxCollider>();
            var filter = panel.GetComponent<MeshFilter>();
            Require(box && filter && !box.isTrigger, "unexpected worktop: " + panel.name);
            var b = box.bounds;
            Require(sink.x - HalfWidth > b.min.x && sink.x + HalfWidth < b.max.x &&
                sink.z - HalfDepth > b.min.z && sink.z + HalfDepth < b.max.z &&
                rear >= b.max.z - .001f && rear < b.max.z + .08f, "opening outside " + panel.name);

            Vector3[] Ring(float x0, float x1, float z0, float z1, float y) => new[] {
                new Vector3(x0,y,z0), new Vector3(x0,y,z1), new Vector3(x1,y,z1), new Vector3(x1,y,z0)
            };
            var outside = Ring(b.min.x, b.max.x, b.min.z, rear, b.max.y);
            var inside = Ring(sink.x - HalfWidth, sink.x + HalfWidth,
                sink.z - HalfDepth, sink.z + HalfDepth, b.max.y);
            var drop = Vector3.up * b.size.y;
            var vertices = new List<Vector3>(64);
            var uv = new List<Vector2>(64);
            var faces = new List<int>(96);
            void Quad(Vector3 a, Vector3 c, Vector3 d, Vector3 e)
            {
                var normal = Vector3.Cross(c - a, d - a).normalized;
                int start = vertices.Count;
                foreach (var p in new[] { a, c, d, e })
                {
                    vertices.Add(panel.InverseTransformPoint(p));
                    var v = p - b.min;
                    uv.Add(Mathf.Abs(normal.y) > .9f ? new Vector2(v.x,v.z) :
                        new Vector2(Mathf.Abs(normal.x) > .9f ? v.z : v.x, v.y));
                }
                faces.AddRange(new[] { start, start+1, start+2, start, start+2, start+3 });
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i+1)%4;
                var a = outside[i]; var b1 = outside[j];
                var c = inside[j]; var d = inside[i];
                Quad(a,b1,c,d);
                Quad(d-drop,c-drop,b1-drop,a-drop);
                Quad(b1,a,a-drop,b1-drop);
                Quad(d,c,c-drop,d-drop);
            }
            var mesh = new Mesh { name = panel.name + " / formed cutout" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            DynamicFinish(panel);
        }

        static void DynamicFinish(Transform t)
        {
            // LightingData rebinds a bake by renderer ID when the scene opens,
            // even after receiveGI is switched to probes. The old box atlas
            // cannot be sampled by the bowl, cut worktop or cup meshes.
            var renderer = t.GetComponent<MeshRenderer>();
            if (renderer.lightmapIndex >= 0)
            {
                var finishes = renderer.sharedMaterials;
                UnityEngine.Object.DestroyImmediate(renderer);
                renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = finishes;
            }
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.lightmapIndex = -1;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = true;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        static MeshFilter[] Source()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Require(prefab, ModelPath);
            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            Require(filters.Length == Pieces.Length && Pieces.All(id =>
                filters.Count(f => f.name == id && f.sharedMesh) == 1), "unexpected CAD node layout");
            return filters;
        }

        // Call after the original kitchen geometry has been placed, before saving.
        internal static void Apply(Transform zone)
        {
            Require(zone && zone.name == "Zone_01_KitchenCoffeePoint" && !Application.isPlaying, "wrong target");
            Physics.SyncTransforms();
            var parts = Source();
            var top = zone.Find("Kitchen_QuartzNorth");
            var cabinet = zone.Find("Kitchen_BaseNorth");
            var sink = CutPosition(top.GetComponent<BoxCollider>().bounds);
            var backsplash = Part(zone, "Kitchen_BacksplashNorth");
            Cut(top, sink, backsplash.min.z);
            Cut(cabinet, sink, cabinet.GetComponent<BoxCollider>().bounds.max.z);

            // QA and the in-game camera both use the original fixture anchors.
            // Every replacement is a real mesh; no hidden proxies or duplicate sinks.
            void Fit(string anchor, string name, Vector3 at, float yaw = 0)
            {
                var dest = zone.Find("Kitchen_" + anchor);
                var from = parts.Single(f => f.name == name);
                Require(dest && dest.GetComponent<MeshFilter>() && !dest.GetComponentInChildren<Collider>(true)
                    && dest.childCount == 0, "unexpected fixture: " + anchor);
                dest.localScale = Vector3.one;
                dest.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
                dest.GetComponent<MeshFilter>().sharedMesh = from.sharedMesh;
                dest.GetComponent<MeshRenderer>().sharedMaterials = from.GetComponent<MeshRenderer>().sharedMaterials;
                DynamicFinish(dest);
            }
            Fit("SinkRim", "DropInFlange", sink);
            Fit("SinkBasin", "PressedBowl", sink);
            var pivot = sink + Vector3.forward * .278f;
            Fit("FaucetBase", "MixerFoot", pivot);
            Fit("FaucetNeck", "SwanNeck", pivot);
            Fit("FaucetSpout", "Aerator", pivot);
            Fit("SoapDispenser", "AmberPump", sink + new Vector3(.515f, 0, .165f));

            var side = Part(zone, "Kitchen_QuartzEast");
            var espresso = Part(zone, "Kitchen_EspressoAuto");
            var origin = new Vector3(side.center.x, side.max.y, espresso.center.z);
            Fit("EastShelf1", "EspressoBridge", origin);
            var deck = origin + Vector3.up * Deck;
            Fit("EastShelf2", "CondimentTray", deck + Vector3.forward * .621f);
            for (int i = 0; i < 6; i++)
            {
                // Three pairs; handles face the staff side (-X), not the window.
                var offset = new Vector3(i%2 == 0 ? -.127f : .103f, 0, -.738f + (i/2)*.195f);
                Fit("Mug_" + i, "StonewareCup", deck + offset, 74f + 6f*(i%3));
            }
            BindCupShelf(zone, deck);
            var previous = zone.Find(Wash);
            var lamp = previous ? previous.GetComponent<Light>() : new GameObject(Wash).AddComponent<Light>();
            Require(lamp, "light name collision");
            lamp.transform.SetParent(zone, false);
            var lens = origin + new Vector3(-.398f, .803f, 0);
            var controls = new Vector3(espresso.min.x + .025f, espresso.center.y, espresso.center.z);
            lamp.transform.SetPositionAndRotation(lens, Quaternion.LookRotation(controls - lens, Vector3.forward));
            lamp.type = LightType.Spot;
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
            lamp.shadows = LightShadows.None;
            lamp.color = new Color(1f, .84f, .65f);
            lamp.range = 1.65f;
            lamp.intensity = 1.05f;
            lamp.spotAngle = 106;
            lamp.innerSpotAngle = 68;
        }

        static void Verify(Transform zone)
        {
            Physics.SyncTransforms();
            var top = zone.Find("Kitchen_QuartzNorth");
            var quartz = top.GetComponent<BoxCollider>().bounds;
            var sink = CutPosition(quartz);
            var rim = Part(zone, "Kitchen_SinkRim");
            var basin = Part(zone, "Kitchen_SinkBasin");
            var mixer = Part(zone, "Kitchen_FaucetBase");
            var neck = Part(zone, "Kitchen_FaucetNeck");
            var spout = Part(zone, "Kitchen_FaucetSpout");
            var surfaces = zone.Cast<Transform>().Select(t => t.GetComponent<MeshFilter>())
                .Where(f => f && f.sharedMesh && (f.sharedMesh.name.EndsWith(" / formed cutout", StringComparison.Ordinal)
                    || AssetDatabase.GetAssetPath(f.sharedMesh) == ModelPath))
                .Select(f => f.GetComponent<MeshRenderer>()).ToArray();
            Require(surfaces.Length == 16 && surfaces.All(r => r && r.lightmapIndex < 0 &&
                r.receiveGI == ReceiveGI.LightProbes && r.lightProbeUsage == LightProbeUsage.BlendProbes),
                "replaced kitchen meshes still use obsolete baked UVs");
            bool Near(float a, float b) => Mathf.Abs(a - b) < .001f;
            Require(Near(rim.min.y, quartz.max.y) && Near(basin.max.y, rim.min.y) &&
                Near(basin.min.y, sink.y - .188f) && rim.extents.x > HalfWidth &&
                rim.extents.z > HalfDepth && basin.extents.x < HalfWidth && basin.extents.z < HalfDepth,
                "flange or bowl not seated");
            // The lever rises above the central neck collar.
            Require(Near(mixer.min.y, sink.y) && Near(neck.min.y, sink.y + .142f) &&
                mixer.max.y > neck.min.y && Vector3.Distance(zone.Find("Kitchen_FaucetBase").position,
                zone.Find("Kitchen_FaucetNeck").position) < .001f &&
                Near(spout.max.y, neck.min.y + .120f) && mixer.min.z > rim.max.z &&
                mixer.max.z < quartz.max.z && Mathf.Abs(spout.center.z - sink.z) < .10f &&
                Near(spout.center.x, sink.x) && Near(Part(zone,"Kitchen_SoapDispenser").min.y, sink.y),
                "mixer, outlet or soap pump detached");

            foreach (var anchor in new[] { top, zone.Find("Kitchen_BaseNorth") })
            {
                var mesh = anchor.GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices.Select(v => anchor.TransformPoint(v)).ToArray();
                var triangles = mesh.triangles;
                Require(triangles.Length == 96, "incomplete cutout");
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var p = vertices[triangles[i]];
                    var q = vertices[triangles[i+1]];
                    var r = vertices[triangles[i+2]];
                    bool Clear(float a, float b, float c, float width) =>
                        Mathf.Min(a,b,c) >= width-.001f || Mathf.Max(a,b,c) <= -width+.001f;
                    Require(Clear(p.x-sink.x,q.x-sink.x,r.x-sink.x,HalfWidth) ||
                        Clear(p.z-sink.z,q.z-sink.z,r.z-sink.z,HalfDepth), "solid face through bowl");
                }
            }

            var side = Part(zone, "Kitchen_QuartzEast");
            var machine = Part(zone, "Kitchen_EspressoAuto");
            var bridge = Part(zone, "Kitchen_EastShelf1");
            Require(Near(bridge.min.y, side.max.y) && Near(bridge.max.y, side.max.y+Deck) &&
                machine.max.y + .20f < bridge.max.y - .054f &&
                bridge.max.x < Part(zone, "Kitchen_BacksplashEast").min.x &&
                bridge.min.z > Part(zone, "Kitchen_EastCounterMatcha").max.z &&
                bridge.max.z < side.max.z, "coffee bay clearance");
            foreach (var item in new[] { "Kitchen_EastShelf2", "Kitchen_Mug_0", "Kitchen_Mug_1",
                         "Kitchen_Mug_2", "Kitchen_Mug_3", "Kitchen_Mug_4", "Kitchen_Mug_5" })
            {
                var bounds = Part(zone, item);
                Require(Near(bounds.min.y, bridge.max.y) && bounds.min.x > bridge.min.x &&
                    bounds.max.x < bridge.max.x && bounds.min.z > bridge.min.z && bounds.max.z < bridge.max.z,
                    "floating serving ware: " + item);
                if (item.StartsWith("Kitchen_Mug_", StringComparison.Ordinal))
                    Require(!GameObjectUtility.AreStaticEditorFlagsSet(zone.Find(item).gameObject, StaticEditorFlags.BatchingStatic),
                        "moveable cup included in a static mesh");
            }
            var support = zone.Find(CupSupport).GetComponent<BoxCollider>();
            Require(support.enabled && !support.isTrigger && Near(support.bounds.max.y, bridge.max.y) &&
                Near(support.bounds.size.x, .715f) && Near(support.bounds.size.z, 2.30f), "cup rest");
            Require(zone.Cast<Transform>().Count(t => t.name == Wash) == 1 &&
                zone.Find(Wash).GetComponent<Light>().enabled, "task lighting");
        }

        // Cups are loose objects. Preserve each one's transform and local mesh bounds
        // so the office physics registry can fit their colliders independently.
        static void BindCupShelf(Transform zone, Vector3 deck)
        {
            for (int i = 0; i < 6; i++)
                GameObjectUtility.SetStaticEditorFlags(zone.Find("Kitchen_Mug_" + i).gameObject, 0);
            var existing = zone.Find(CupSupport);
            var support = existing ? existing.GetComponent<BoxCollider>() : new GameObject(CupSupport).AddComponent<BoxCollider>();
            support.transform.SetParent(zone, false);
            support.transform.position = deck + new Vector3(-.045f, -.019f, 0);
            support.size = new Vector3(.715f, .038f, 2.30f);
        }

        static string[] Volumes(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<Collider>(true))
            .Select(c => FormattableString.Invariant(
                $"{c.name}:{c.GetType().Name}:{c.enabled}:{c.isTrigger}:{c.transform.position:F4}:{c.bounds.center:F4}:{c.bounds.size:F4}"))
            .OrderBy(v => v, StringComparer.Ordinal).ToArray();

        public static void Refresh()
        {
            Require(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch only");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor changes");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            var before = Volumes(scene);
            var zone = Zone(scene);
            bool hadSupport = zone.Find(CupSupport);
            Apply(zone);
            Verify(zone);
            var fitted = Volumes(scene);
            Require(fitted.Length == before.Length + (hadSupport ? 0 : 1) &&
                (hadSupport ? fitted.AsEnumerable() : fitted.Where(v => !v.StartsWith(CupSupport + ":", StringComparison.Ordinal)))
                    .SequenceEqual(before), "an existing collider changed");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Verify(Zone(scene));
            Require(Volumes(scene).SequenceEqual(fitted), "collider changed after reload");
            Debug.Log("TAXELLE_KITCHEN_OK: sink, mixer, espresso station, six cups; original movement and interactions preserved");
        }
    }
}
#endif
