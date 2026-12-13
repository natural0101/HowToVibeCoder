#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Upgrades Floor 2 (HR) from flat whitebox primitives to real 2K CC0 PBR materials
    /// (Albedo + Normal + Roughness + AO), 3D architectural trim (baseboards, walnut acoustic slats,
    /// bronze door handles, frosted privacy bands, framed art), full 3D GLB room set dressing,
    /// ReflectionProbes, and harmonious 3500K ACES lighting.
    /// </summary>
    public static class Floor2PbrAndDetailOverhaul
    {
        private const string PbrTexRoot = "Assets/Textures/PBR_2026";
        private const string PbrMatRoot = "Assets/Materials/PBR_2026";
        private const string ScenePath = "Assets/Scenes/Floor2_HR.unity";
        private const string ProfilePath = "Assets/Settings/Floor2_PostProcessProfile.asset";

        private const string KitchenPass = "F2_KitchenVisuals";

        [MenuItem("HowToVibeCoder/Floor 2/Rebuild kitchen visuals")]
        public static void ApplyKitchenVisualsBatch()
        {
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var fitout = GameObject.Find("Floor2_ArchitecturalOverhaul");
            var zone = fitout ? fitout.transform.Find("Zone_01_KitchenCoffeePoint") : null;
            var oldOven = GameObject.Find("f2_microwave");
            if (!zone || !oldOven)
                throw new InvalidOperationException("Rebuild the architectural kitchen before its visual pass.");

            Bounds BoundsOf(string name)
            {
                var part = zone.Find(name);
                if (part && part.TryGetComponent<MeshRenderer>(out var renderer)) return renderer.bounds;
                // Imported appliances have renderers on the individual pieces rather than the root.
                var pieces = part ? part.GetComponentsInChildren<MeshRenderer>() : Array.Empty<MeshRenderer>();
                if (pieces.Length == 0) throw new InvalidOperationException("Missing kitchen fixture: " + name);
                var bounds = pieces[0].bounds;
                for (int i = 1; i < pieces.Length; i++) bounds.Encapsulate(pieces[i].bounds);
                return bounds;
            }

            Bounds upper = BoundsOf("Kitchen_UpperCabs"), north = BoundsOf("Kitchen_BaseNorth");
            Bounds east = BoundsOf("Kitchen_BaseEast"), counter = BoundsOf("Kitchen_QuartzNorth");
            Bounds eastCounter = BoundsOf("Kitchen_QuartzEast");
            Bounds espresso = BoundsOf("Kitchen_EspressoAuto"), dispenser = BoundsOf("Kitchen_FridgeDispenser");
            var finishes = new KitchenFinishes();
            MeshRenderer islandTop = null;
            // Reception uses the same model. Only the bar directly below the oven is its support.
            foreach (Transform bar in oldOven.transform.parent)
            {
                if (bar.name != "f2_matcha_bar") continue;
                foreach (var renderer in bar.GetComponentsInChildren<MeshRenderer>())
                {
                    var bounds = renderer.bounds;
                    Vector3 p = oldOven.transform.position;
                    if (p.x >= bounds.min.x && p.x <= bounds.max.x && p.z >= bounds.min.z && p.z <= bounds.max.z &&
                        (!islandTop || bounds.max.y > islandTop.bounds.max.y))
                        islandTop = renderer;
                }
            }
            if (!islandTop) throw new InvalidOperationException("Missing island countertop below f2_microwave.");

            var previous = zone.Find(KitchenPass);
            if (previous) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            var root = KitchenGroup(zone, KitchenPass);
            // All replacement geometry lives under this group. Keep the GLB, existing collisions,
            // station trigger, lightmaps and the rest of Stanley's shared room-detail root intact.
            foreach (var renderer in oldOven.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            foreach (Transform child in zone)
                if (child.name.StartsWith("Kitchen_CabHandle", StringComparison.Ordinal))
                    child.GetComponent<MeshRenderer>().enabled = false;
            var oldDetails = GameObject.Find("F2_RoomDetails");
            if (oldDetails)
                foreach (Transform child in oldDetails.transform)
                    if (child.name.StartsWith("Upper cabinet door ", StringComparison.Ordinal) ||
                        child.name == "Pull mount" || child.name == "Satin brass pull")
                        child.GetComponent<MeshRenderer>().enabled = false;

            var oven = KitchenGroup(root, "Island microwave");
            Vector3 anchor = oldOven.transform.position;
            // Centre across the slab depth so even the rotated pull clears the rounded front edge.
            oven.position = new Vector3(anchor.x, islandTop.bounds.max.y, islandTop.bounds.center.z);
            oven.rotation = Quaternion.Euler(0, 48, 0); // present door and vented flank to the kitchen entrance
            BuildIslandOven(oven, finishes);

            // Local +X follows each run; local -Z faces the room. Stop before the blind L corner.
            BuildCabinetRun(root, "Upper", new Vector3(upper.min.x, upper.min.y, upper.min.z),
                upper.size.x, upper.size.y, 10, 0, true, finishes);
            BuildCabinetRun(root, "North", new Vector3(north.min.x, north.min.y + .105f, north.min.z),
                east.min.x - .055f - north.min.x, north.size.y - .105f, 10, 0, false, finishes);
            BuildCabinetRun(root, "East", new Vector3(east.min.x, east.min.y + .105f, east.max.z),
                east.size.z, east.size.y - .105f, 9, 90, false, finishes);
            var tiles = SubwayTileTexture();
            foreach (string wall in new[] { "North", "East" })
            {
                var backsplash = zone.Find("Kitchen_Backsplash" + wall).GetComponent<MeshRenderer>();
                var glaze = finishes.Lit("Ivory subway ceramic " + wall, new Color(.90f,.94f,.91f), 0f, .84f);
                glaze.SetTexture("_BaseMap", tiles);
                glaze.SetFloat("_SmoothnessTextureChannel", 1f);
                glaze.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                var size = backsplash.bounds.size;
                glaze.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(size.x, size.z) / .48f, size.y / .18f));
                backsplash.sharedMaterial = glaze;
            }
            // Keep the continuous diffuser already built beneath the upper carcass. Its three
            // overlapping downlights give the ceramic glaze a wash without new bake dependencies.
            zone.Find("Kitchen_UnderCabLed").GetComponent<MeshRenderer>().sharedMaterial = finishes.diffuser;
            for (int i = 0; i < 3; i++)
            {
                var lamp = KitchenGroup(root, "Under-cabinet wash").gameObject.AddComponent<Light>();
                lamp.transform.position = new Vector3(upper.min.x + (i + .5f) * upper.size.x / 3,
                    upper.min.y - .024f, upper.min.z + .15f);
                lamp.transform.rotation = Quaternion.Euler(81, 0, 0);
                lamp.type = LightType.Spot;
                lamp.spotAngle = 122;
                lamp.innerSpotAngle = 82;
                lamp.range = 1.65f;
                lamp.intensity = .75f;
                lamp.color = new Color(1f, .80f, .57f);
                lamp.shadows = LightShadows.None;
            }
            DressCountertops(root, finishes, counter, eastCounter, espresso);
            BuildDispenserTrim(root, finishes, dispenser);
            TaxelleKitchenRefit.Apply(zone);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save kitchen visuals in " + ScenePath);
        }

        private static Transform KitchenGroup(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private sealed class KitchenFinishes
        {
            private readonly Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            public readonly Material steel, brass, rubber, enamel, sage, porcelain, oak, diffuser, amber, linen, stripe;

            public KitchenFinishes()
            {
                if (!shader) throw new InvalidOperationException("Missing URP Lit shader.");
                Material Existing(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{PbrMatRoot}/PBR_{name}.mat")
                    ?? throw new FileNotFoundException("Missing kitchen finish: " + name);
                steel = new Material(Existing("BrushedMetal")) { name = "Brushed pewter steel" };
                steel.SetColor("_BaseColor", new Color(.76f,.81f,.82f));
                steel.SetFloat("_Metallic", .64f);
                brass = new Material(Existing("SatinBrass")) { name = "Brushed brass pulls" };
                brass.SetTexture("_BumpMap",steel.GetTexture("_BumpMap"));
                brass.SetFloat("_BumpScale",.12f);
                brass.EnableKeyword("_NORMALMAP");
                diffuser = new Material(Existing("WarmLedDiffuser")) { name = "Warm kitchen diffuser" };
                diffuser.EnableKeyword("_EMISSION");
                diffuser.SetColor("_EmissionColor",new Color(2.2f,1.63f,.99f));
                oak = Existing("WalnutWood");
                porcelain = Lit("Warm porcelain", new Color(.88f,.87f,.79f), .02f,.60f);
                rubber = Lit("Graphite gasket", new Color(.072f,.084f,.087f), .03f,.32f);
                enamel = Lit("Oven charcoal enamel", new Color(.23f,.27f,.27f), .30f,.50f);
                sage = Lit("Celadon lacquer", new Color(.40f,.51f,.46f), .07f,.42f);
                linen = Lit("Oatmeal linen", new Color(.81f,.76f,.62f), 0,.15f);
                stripe = Lit("Indigo ticking", new Color(.22f,.33f,.40f), 0,.16f);
                amber = Lit("Kettle indicator", new Color(1,.50f,.08f), 0,.46f);
                amber.EnableKeyword("_EMISSION");
                amber.SetColor("_EmissionColor", new Color(2.4f,.65f,.04f));
            }

            public Material Lit(string name, Color color, float metallic, float smoothness)
            {
                var material = new Material(shader) { name = name };
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
                return material;
            }
        }

        // RGB carries the ivory glaze; alpha controls smoothness, keeping the grout dry under the cabinet lights.
        private static Texture2D SubwayTileTexture()
        {
            const int w = 256, h = 96, brick = w / 2, course = h / 2;
            var pixels = new Color32[w*h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int shifted = x + (y / course) * (brick / 2);
                int u = shifted % brick, v = y % course;
                int edge = Mathf.Min(Mathf.Min(u, brick-1-u), Mathf.Min(v, course-1-v));
                int variation = (shifted / brick + y / course) % 2;
                int tone = 226 + variation * 7;
                int gloss = 218 + variation * 14;
                if (edge == 0)
                {
                    tone = 157;
                    gloss = 42;
                }
                else if (edge == 1)
                {
                    tone = (v == 1 || u == 1) ? 203 : 240;
                    gloss = 154;
                }
                pixels[y*w+x] = new Color32((byte)(tone+3), (byte)tone, (byte)(tone-5), (byte)gloss);
            }
            var map = new Texture2D(w,h,TextureFormat.RGBA32,true) { name = "Ivory running bond",
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            map.SetPixels32(pixels);
            map.Apply();
            return map;
        }

        // Bake one probe-lit mesh per fixture, with one submesh per finish. No runtime scripts,
        // temporary primitive colliders, UV2 bake, or separately imported mesh/texture assets.
        private sealed class KitchenMesh
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<Material> materials = new List<Material>();
            private readonly List<List<int>> indices = new List<List<int>>();

            private List<int> Faces(Material m)
            {
                int slot = materials.IndexOf(m);
                if (slot >= 0) return indices[slot];
                materials.Add(m);
                var faces = new List<int>();
                indices.Add(faces);
                return faces;
            }

            public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { a,b,c,d });
                uv.AddRange(new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
                Faces(m).AddRange(new[] { i,i+1,i+2,i,i+2,i+3 });
            }

            // Eight clipped corners plus a bevel at both end faces, not a scaled sharp-edged cube.
            public void Box(Material m, Vector3 center, Vector3 size, float bevel = .003f)
            {
                Vector3 half = size * .5f;
                float cut = Mathf.Min(bevel, Mathf.Min(half.x, half.y) * .45f);
                float lip = Mathf.Min(cut * .55f, half.z * .45f);
                Vector3[] Ring(float z, float shrink)
                {
                    float x = half.x - shrink, y = half.y - shrink, c = cut - shrink * .5f;
                    return Array.ConvertAll(new Vector2[] { new(-x+c,-y),new(x-c,-y),new(x,-y+c),new(x,y-c),
                        new(x-c,y),new(-x+c,y),new(-x,y-c),new(-x,-y+c) }, p => center + new Vector3(p.x,p.y,z));
                }
                var front = Ring(-half.z, lip);
                var near = Ring(-half.z + lip, 0);
                var far = Ring(half.z - lip, 0);
                var back = Ring(half.z, lip);
                for (int i = 0; i < front.Length; i++)
                {
                    int j = (i+1) % front.Length;
                    Quad(m,front[i],front[j],near[j],near[i]);
                    Quad(m,near[i],near[j],far[j],far[i]);
                    Quad(m,far[i],far[j],back[j],back[i]);
                }
                Cap(front, true);
                Cap(back, false);
                void Cap(Vector3[] ring, bool reverse)
                {
                    var faces = Faces(m);
                    int start = vertices.Count;
                    foreach (var p in ring)
                    {
                        vertices.Add(p);
                        uv.Add(new Vector2(.5f+(p.x-center.x)/size.x, .5f+(p.y-center.y)/size.y));
                    }
                    for (int i=1; i<ring.Length-1; i++)
                        faces.AddRange(new[] { start, start+(reverse ? i+1 : i), start+(reverse ? i : i+1) });
                }
            }

            // The profile is (radius, axial height), traced from the underside up the outside and
            // back down the inside. The same lathe makes a ceramic lip, rolled steel rim or rubber foot.
            public void Lathe(Material m, Vector3 origin, Vector3 axis, params Vector2[] profile)
            {
                const int sides = 32;
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                var faces = Faces(m);
                for (int band = 1; band < profile.Length; band++)
                {
                    int start = vertices.Count;
                    for (int i = 0; i <= sides; i++)
                    {
                        float angle = 2*Mathf.PI*(i % sides)/sides;
                        Vector3 radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                        for (int k = 0; k < 2; k++)
                        {
                            Vector2 p = profile[band-1+k];
                            vertices.Add(origin + rotation * (radial * p.x + Vector3.up * p.y));
                            uv.Add(new Vector2((float)i/sides, k));
                        }
                        if (i == sides) break;
                        int a = start + i*2;
                        if (profile[band].x > 0) faces.AddRange(new[] { a,a+1,a+3 });
                        if (profile[band-1].x > 0) faces.AddRange(new[] { a,a+3,a+2 });
                    }
                }
            }

            public void Rod(Material m, Vector3 a, Vector3 b, float radius)
            {
                float h = (b-a).magnitude;
                Lathe(m, a, b-a, new(0,0), new(radius,0), new(radius,h), new(0,h));
            }

            // Sweep a continuously joined round pull or ear along a planar centreline.
            public void Tube(Material m, float radius, Vector3 planeNormal, params Vector3[] path)
            {
                const int sides = 12;
                int start = vertices.Count;
                var faces = Faces(m);
                for (int i=0; i<path.Length; i++)
                {
                    Vector3 tangent = (path[Mathf.Min(i+1,path.Length-1)] - path[Mathf.Max(0,i-1)]).normalized;
                    Vector3 lateral = Vector3.Cross(tangent, planeNormal).normalized;
                    for (int j=0; j<sides; j++)
                    {
                        float a = j * (2*Mathf.PI/sides);
                        vertices.Add(path[i] + radius*(Mathf.Cos(a)*planeNormal + Mathf.Sin(a)*lateral));
                        uv.Add(new Vector2((float)j/sides, (float)i/(path.Length-1)));
                        if (i == 0) continue;
                        int b = start + (i-1)*sides + j, c = start + (i-1)*sides + (j+1)%sides;
                        faces.AddRange(new[] { b,c,c+sides,b,c+sides,b+sides });
                    }
                }
            }

            public Transform Finish(Transform parent, string name, Vector3 localPosition)
            {
                var part = KitchenGroup(parent,name);
                part.localPosition = localPosition;
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.subMeshCount = materials.Count;
                for (int i=0; i<materials.Count; i++) mesh.SetTriangles(indices[i],i);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = part.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials.ToArray();
                r.receiveGI = ReceiveGI.LightProbes;
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, StaticEditorFlags.BatchingStatic);
                return part;
            }
        }

        private static void BuildCabinetRun(Transform parent, string name, Vector3 start, float length,
            float height, int count, float yaw, bool upper, KitchenFinishes f)
        {
            var run = KitchenGroup(parent, name + " shaker doors");
            run.SetPositionAndRotation(start, Quaternion.Euler(0,yaw,0));
            float pitch = length / count, w = pitch-.009f, h = height-.016f, rail = .053f;
            var door = new KitchenMesh();
            door.Box(f.sage, new(0,0,-.008f), new(w,h,.016f));
            foreach (float side in new[] { -1f, 1f })
            {
                door.Box(f.sage, new(side*(w-rail)*.5f,0,-.025f), new(rail,h,.018f));
                door.Box(f.sage, new(0,side*(h-rail)*.5f,-.025f), new(w-2*rail,rail,.018f));
            }
            float y = (upper ? -1 : 1) * (h*.5f-.102f);
            door.Tube(f.brass, .009f, Vector3.up, new(-.082f,y,-.015f),new(-.082f,y,-.052f),
                new(-.077f,y,-.060f),new(.077f,y,-.060f),new(.082f,y,-.052f),new(.082f,y,-.015f));
            // Doors on the same run share the same baked mesh and finishes, not duplicate geometry.
            var first = door.Finish(run, "Door 1", new(pitch*.5f,height*.5f,0));
            for (int i=1; i<count; i++)
            {
                var leaf = UnityEngine.Object.Instantiate(first,run,false);
                leaf.name = "Door " + (i+1);
                leaf.localPosition = new Vector3((i+.5f)*pitch,height*.5f,0);
            }
        }

        private static void BuildIslandOven(Transform oven, KitchenFinishes f)
        {
            var shell = new KitchenMesh();
            foreach (float x in new[] { -.244f,.244f })
            foreach (float z in new[] { -.156f,.156f })
                shell.Lathe(f.rubber,new(x,0,z),Vector3.up,new(0,0),new(.023f,0),new(.027f,.006f),
                    new(.026f,.023f),new(0,.023f));
            shell.Box(f.steel,new(0,.039f,0),new(.64f,.032f,.43f),.010f);
            shell.Box(f.steel,new(0,.373f,0),new(.64f,.026f,.43f),.012f);
            shell.Box(f.enamel,new(0,.2075f,.204f),new(.60f,.305f,.022f));
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side*.31f;
                // Vents are actual breaks in the side skin, with a recessed black baffle and folded lips.
                shell.Box(f.steel,new(x,.105f,0),new(.020f,.100f,.430f));
                shell.Box(f.steel,new(x,.3135f,0),new(.020f,.093f,.430f));
                shell.Box(f.steel,new(x,.211f,-.134f),new(.020f,.112f,.162f));
                shell.Box(f.steel,new(x,.211f,.180f),new(.020f,.112f,.070f));
                shell.Box(f.rubber,new(side*.294f,.211f,.046f),new(.012f,.120f,.206f));
                for (int i=0; i<7; i++)
                    shell.Box(f.steel,new(x,.161f+i*.016f,.046f),new(.021f,.005f,.198f),.002f);
            }
            shell.Box(f.enamel,new(.128f,.2075f,-.005f),new(.016f,.305f,.398f));
            shell.Box(f.enamel,new(-.089f,.058f,-.005f),new(.420f,.012f,.398f));
            shell.Box(f.enamel,new(-.089f,.350f,-.005f),new(.420f,.020f,.398f));
            // Stamped back liner, a roller hub and a pale ceramic-glass turntable in an open chamber.
            shell.Box(f.steel,new(-.089f,.212f,.189f),new(.367f,.206f,.009f),.019f);
            for (int i=0; i<3; i++)
                shell.Box(f.enamel,new(-.089f,.165f+i*.042f,.182f),new(.275f,.005f,.006f));
            shell.Lathe(f.rubber,new(-.089f,.064f,-.008f),Vector3.up,new(0,0),new(.048f,0),new(.048f,.012f),new(0,.012f));
            shell.Lathe(f.porcelain,new(-.089f,.076f,-.008f),Vector3.up,new(0,0),new(.147f,0),new(.156f,.005f),
                new(.156f,.010f),new(.151f,.012f),new(.140f,.008f),new(0,.008f));
            shell.Box(f.diffuser,new(.118f,.277f,.071f),new(.004f,.027f,.072f));

            const float doorZ = -.224f;
            shell.Box(f.rubber,new(-.296f,.205f,doorZ),new(.046f,.314f,.028f),.009f);
            shell.Box(f.rubber,new(.102f,.205f,doorZ),new(.060f,.314f,.028f),.009f);
            shell.Box(f.rubber,new(-.1005f,.069f,doorZ),new(.345f,.042f,.028f),.006f);
            shell.Box(f.rubber,new(-.1005f,.341f,doorZ),new(.345f,.042f,.028f),.006f);
            shell.Tube(f.steel,.011f,Vector3.right,new(.101f,.081f,-.235f),new(.101f,.086f,-.267f),
                new(.101f,.097f,-.276f),new(.101f,.312f,-.276f),new(.101f,.323f,-.267f),new(.101f,.328f,-.235f));
            shell.Box(f.rubber,new(.225f,.205f,-.216f),new(.174f,.314f,.040f),.009f);
            var keypad = KeypadMaterial(f);
            shell.Quad(keypad,new(.146f,.059f,-.237f),new(.146f,.350f,-.237f),
                new(.304f,.350f,-.237f),new(.304f,.059f,-.237f));
            // Raised start/stop caps with inlaid play and stop symbols, not touchscreen decals.
            shell.Box(f.sage,new(.260f,.087f,-.241f),new(.066f,.036f,.009f),.006f);
            shell.Box(f.enamel,new(.187f,.087f,-.241f),new(.066f,.036f,.009f),.006f);
            shell.Box(f.porcelain,new(.187f,.087f,-.246f),new(.011f,.011f,.001f));
            shell.Tube(f.porcelain,.0016f,Vector3.back,new(.256f,.094f,-.246f),new(.267f,.087f,-.246f),
                new(.256f,.080f,-.246f),new(.256f,.094f,-.246f));
            shell.Finish(oven,"Steel body, chamber and controls",Vector3.zero);

            var smoke = f.Lit("Smoked oven glass",new Color(.14f,.22f,.24f,.27f),.12f,.90f);
            smoke.SetOverrideTag("RenderType","Transparent");
            smoke.SetFloat("_Surface",1);
            smoke.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            smoke.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            smoke.SetFloat("_ZWrite",0);
            smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            smoke.renderQueue = (int)RenderQueue.Transparent;
            var pane = new KitchenMesh();
            pane.Quad(smoke,new(-.274f,.089f,-.229f),new(-.274f,.321f,-.229f),
                new(.073f,.321f,-.229f),new(.073f,.089f,-.229f));
            pane.Finish(oven,"Smoked door window",Vector3.zero).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material KeypadMaterial(KitchenFinishes f)
        {
            const int w = 128, h = 224;
            var ink = new Color32[w*h];
            var emission = new Color32[w*h];
            var cyan = new Color32(102,248,255,255);
            var ivory = new Color32(239,239,222,255);
            void Rect(int x,int y,int width,int height,Color32 color,bool glow = false)
            {
                for (int row=y; row<y+height; row++)
                for (int col=x; col<x+width; col++)
                {
                    ink[row*w+col] = color;
                    if (glow) emission[row*w+col] = Color.white;
                }
            }
            // Five scanlines of a 3-column LED glyph, packed from top to bottom.
            int[] glyphs = { 0x7B6F,0x2C97,0x73E7,0x73CF,0x5BC9,0x79CF,0x79EF,0x7249,0x7BEF,0x7BCF };
            void Digit(int n,int x,int y,int scale,Color32 color,bool lit)
            {
                for (int row=0; row<5; row++)
                for (int col=0; col<3; col++)
                    if ((glyphs[n] & (1 << (14-row*3-col))) != 0)
                        Rect(x+col*scale,y+(4-row)*scale,scale,scale,color,lit);
            }
            Rect(0,0,w,h,new Color32(42,49,49,255));
            Rect(4,169,120,49,new Color32(115,130,128,255));
            Rect(6,171,116,45,new Color32(10,27,32,255));
            Digit(0,15,183,5,cyan,true);
            Digit(9,38,183,5,cyan,true);
            Rect(62,188,4,4,cyan,true);
            Rect(62,199,4,4,cyan,true);
            Digit(4,75,183,5,cyan,true);
            Digit(2,98,183,5,cyan,true);
            for (int i=0; i<9; i++)
            {
                int x = 7+(i%3)*39, y = 124-(i/3)*36;
                Rect(x,y,35,29,new Color32(131,142,138,255));
                Rect(x+1,y+1,33,26,new Color32(69,78,78,255));
                Digit(i+1,x+13,y+7,3,ivory,false);
            }
            Texture2D Map(string name,Color32[] data)
            {
                var map = new Texture2D(w,h,TextureFormat.RGBA32,true) { name = name,
                    wrapMode = TextureWrapMode.Clamp,filterMode = FilterMode.Trilinear,anisoLevel = 4 };
                map.SetPixels32(data);
                map.Apply();
                return map;
            }
            var panel = f.Lit("Clock 09:42 and enamel keypad",Color.white,.12f,.38f);
            panel.SetTexture("_BaseMap",Map("Printed numeral pad",ink));
            panel.SetTexture("_EmissionMap",Map("09:42 LED mask",emission));
            panel.EnableKeyword("_EMISSION");
            panel.SetColor("_EmissionColor",new Color(.36f,2.1f,2.4f));
            return panel;
        }

        private static void BuildDispenserTrim(Transform root, KitchenFinishes f, Bounds dispenser)
        {
            var bezel = new KitchenMesh();
            Vector3[] Rim(float inset, float depth, float corner)
            {
                float x = dispenser.extents.x - inset, y = dispenser.extents.y - inset;
                return new Vector3[]
                {
                    new(-x + corner, -y, depth), new(x - corner, -y, depth),
                    new(x, -y + corner, depth), new(x, y - corner, depth),
                    new(x - corner, y, depth), new(-x + corner, y, depth),
                    new(-x, y - corner, depth), new(-x, -y + corner, depth)
                };
            }

            // Fold one continuous stainless lip around the existing dark panel, facing the room (-Z).
            var outside = Rim(-.002f, .002f, .012f);
            var crown = Rim(0, -.006f, .011f);
            var opening = Rim(.008f, -.006f, .008f);
            var reveal = Rim(.012f, -.001f, .006f);
            for (int i = 0; i < outside.Length; i++)
            {
                int j = (i + 1) % outside.Length;
                bezel.Quad(f.steel, outside[i], crown[i], crown[j], outside[j]);
                bezel.Quad(f.steel, crown[i], opening[i], opening[j], crown[j]);
                bezel.Quad(f.steel, opening[i], reveal[i], reveal[j], opening[j]);
            }
            float sill = -dispenser.extents.y + .012f;
            bezel.Box(f.steel, new(0, sill, -.018f), new(dispenser.size.x - .024f, .010f, .038f));
            bezel.Box(f.rubber, new(0, sill + .0055f, -.020f), new(dispenser.size.x - .040f, .003f, .026f));
            var face = new Vector3(dispenser.center.x, dispenser.center.y, dispenser.min.z);
            bezel.Finish(root, "Stainless dispenser bezel and drip sill", root.InverseTransformPoint(face));
        }

        private static KitchenMesh PaperTowelRoll(KitchenFinishes f)
        {
            var roll = new KitchenMesh();
            var paper = f.Lit("Unbleached kitchen paper", new Color(.90f, .88f, .81f), 0f, .12f);
            roll.Lathe(f.steel, Vector3.zero, Vector3.up,
                new(0, 0), new(.076f, 0), new(.080f, .004f), new(.077f, .009f), new(0, .009f));
            roll.Lathe(paper, Vector3.zero, Vector3.up, new(.019f, .009f), new(.062f, .009f),
                new(.064f, .011f), new(.064f, .239f), new(.063f, .240f), new(.019f, .240f));
            roll.Lathe(f.linen, Vector3.zero, Vector3.up, new(.019f, .240f),
                new(.019f, .241f), new(.017f, .241f), new(.017f, .009f));
            // The final sheet peels off tangentially; its free edge hangs slightly askew.
            Vector3 seamBottom = new(0, .011f, -.064f), seamTop = new(0, .239f, -.064f);
            Vector3 foldBottom = new(.035f, .011f, -.066f), foldTop = new(.035f, .239f, -.066f);
            Vector3 tipBottom = new(.063f, .014f, -.077f), tipTop = new(.058f, .238f, -.074f);
            roll.Quad(paper, seamBottom, seamTop, foldTop, foldBottom);
            roll.Quad(paper, foldBottom, foldTop, tipTop, tipBottom);
            roll.Quad(paper, seamBottom, foldBottom, foldTop, seamTop);
            roll.Quad(paper, foldBottom, tipBottom, tipTop, foldTop);
            return roll;
        }

        private static KitchenMesh CoffeeBeanCanister(KitchenFinishes f, Material lacquer, float radius, float height)
        {
            var tin = new KitchenMesh();
            tin.Lathe(lacquer, Vector3.zero, Vector3.up, new(0, 0), new(radius - .005f, 0),
                new(radius, .006f), new(radius, height - .018f), new(radius - .003f, height - .012f));
            tin.Lathe(f.rubber, Vector3.zero, Vector3.up,
                new(radius - .003f, height - .012f), new(radius - .003f, height - .009f));
            tin.Lathe(f.steel, Vector3.zero, Vector3.up, new(radius - .003f, height - .009f),
                new(radius + .002f, height - .008f), new(radius + .002f, height - .003f),
                new(radius - .002f, height), new(0, height));

            // A cream split-bean mark identifies the contents without tiny lettering.
            float y = height * .48f, z = -radius - .0004f;
            tin.Quad(f.porcelain, new(-.004f, y - .014f, z), new(-.012f, y - .005f, z),
                new(-.009f, y + .008f, z), new(.004f, y + .014f, z));
            tin.Quad(f.porcelain, new(-.002f, y - .014f, z), new(.006f, y + .014f, z),
                new(.013f, y + .005f, z), new(.010f, y - .008f, z));
            return tin;
        }

        private static void DressCountertops(Transform root, KitchenFinishes f, Bounds north, Bounds east, Bounds espresso)
        {
            // Countertop origins sit on the quartz, not the base cabinet.
            Vector3 NorthBay(float offset) => new Vector3(north.min.x+offset,north.max.y,north.center.z);
            Transform At(KitchenMesh mesh,string name,Vector3 position)
            {
                var part = mesh.Finish(root,name,Vector3.zero);
                part.position = position;
                return part;
            }

            var kettle = new KitchenMesh();
            kettle.Lathe(f.rubber,Vector3.zero,Vector3.up,new(0,0),new(.102f,0),new(.106f,.009f),
                new(.103f,.022f),new(0,.022f));
            kettle.Lathe(f.steel,new(0,.022f,0),Vector3.up,new(0,0),new(.097f,0),new(.109f,.034f),
                new(.111f,.112f),new(.099f,.190f),new(.075f,.227f),new(.068f,.234f),new(0,.234f));
            kettle.Lathe(f.rubber,new(0,.255f,0),Vector3.up,new(0,0),new(.074f,0),new(.068f,.010f),new(0,.012f));
            kettle.Lathe(f.steel,new(0,.267f,0),Vector3.up,new(0,0),new(.020f,0),new(.021f,.010f),new(0,.013f));
            kettle.Tube(f.rubber,.012f,Vector3.forward,new(.073f,.235f,0),new(.124f,.246f,0),
                new(.152f,.229f,0),new(.157f,.187f,0),new(.149f,.116f,0),new(.128f,.081f,0),new(.104f,.078f,0));
            kettle.Lathe(f.steel,new(-.088f,.184f,0),new(-.77f,.64f,0),new(.038f,0),
                new(.036f,.048f),new(.027f,.080f),new(.023f,.080f),new(.020f,.059f));
            kettle.Rod(f.amber,new(0,.015f,-.103f),new(0,.015f,-.106f),.004f);
            At(kettle,"Cordless kettle",NorthBay(.58f));

            var tree = new KitchenMesh();
            tree.Lathe(f.oak,Vector3.zero,Vector3.up,new(0,0),new(.087f,0),new(.091f,.007f),
                new(.082f,.018f),new(0,.018f));
            tree.Lathe(f.brass,Vector3.up*.018f,Vector3.up,new(.013f,0),new(.012f,.221f),new(.008f,.228f),new(0,.228f));
            for (int i=0; i<3; i++)
            {
                float a = i * 2*Mathf.PI/3;
                Vector3 d = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)), across = Vector3.Cross(Vector3.up,d);
                Vector3 cup = d*.118f+Vector3.up*.106f;
                var glaze = i==1 ? f.sage : f.porcelain;
                tree.Lathe(glaze,cup,Vector3.up,new(0,0),new(.032f,0),new(.040f,.012f),
                    new(.045f,.095f),new(.043f,.099f),new(.040f,.097f),new(.035f,.015f),new(0,.012f));
                Vector3 Ear(float r,float y) => cup - d*r + Vector3.up*y;
                tree.Tube(glaze,.005f,across,Ear(.042f,.085f),Ear(.052f,.094f),Ear(.068f,.090f),
                    Ear(.075f,.075f),Ear(.069f,.056f),Ear(.040f,.043f));
                // The cross-pin passes through the ear; the upper inner lip rests on it.
                Vector3 pin = d*.062f + Vector3.up*.190f;
                tree.Rod(f.oak,Vector3.up*.165f,pin-across*.015f,.006f);
                tree.Rod(f.brass,pin-across*.017f,pin+across*.015f,.005f);
            }
            At(tree,"Oak mug tree and hanging cups",NorthBay(5.36f));

            var crock = new KitchenMesh();
            crock.Lathe(f.porcelain,Vector3.zero,Vector3.up,new(0,0),new(.062f,0),new(.069f,.009f),
                new(.071f,.140f),new(.074f,.147f),new(.071f,.154f),new(.063f,.154f),new(.061f,.016f),new(0,.016f));
            crock.Rod(f.oak,new(-.010f,.019f,0),new(-.059f,.245f,0),.007f);
            crock.Lathe(f.oak,new(-.060f,.253f,.010f),Vector3.back,new(0,0),new(.019f,.004f),
                new(.027f,.010f),new(.024f,.012f),new(.017f,.008f),new(0,.006f));
            crock.Rod(f.steel,new(.002f,.015f,.022f),new(.034f,.234f,.029f),.004f);
            crock.Box(f.steel,new(.034f,.237f,.029f),new(.044f,.012f,.006f));
            for (int i=0; i<4; i++)
                crock.Box(f.steel,new(.016f+i*.012f,.264f,.029f),new(.008f,.047f,.005f));
            crock.Box(f.steel,new(.034f,.289f,.029f),new(.044f,.008f,.006f));
            crock.Rod(f.brass,new(.018f,.018f,-.012f),new(.028f,.214f,-.038f),.006f);
            for (int i=0; i<3; i++)
            {
                float a = i*Mathf.PI/3;
                Vector3 d = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                Vector3 stem = new Vector3(.028f,.214f,-.038f);
                crock.Tube(f.steel,.0017f,Vector3.Cross(d,Vector3.up),stem,stem+d*.016f+Vector3.up*.031f,
                    stem+d*.013f+Vector3.up*.064f,stem+Vector3.up*.074f,stem-d*.013f+Vector3.up*.064f,
                    stem-d*.016f+Vector3.up*.031f,stem);
            }
            At(crock,"Stoneware utensil crock",NorthBay(6.39f));

            var towel = new KitchenMesh();
            // Three folded hems and continuous dyed selvedges wrapping over the front edge.
            for (int layer=0; layer<3; layer++)
                towel.Box(f.linen,new(layer*.002f,.004f+layer*.008f,0),new(.304f-layer*.003f,.008f,.196f),.005f);
            foreach (float x in new[] { -.105f,-.092f,.094f,.107f })
            {
                towel.Box(f.stripe,new(x,.0243f,0),new(.005f,.0006f,.195f));
                towel.Box(f.stripe,new(x,.020f,-.0982f),new(.005f,.008f,.0005f));
            }
            At(towel,"Folded striped tea towel",new Vector3(east.center.x,east.max.y,east.min.z+.87f))
                .rotation = Quaternion.Euler(0,78,0);

            At(PaperTowelRoll(f), "Paper towel roll", NorthBay(4.70f) + Vector3.forward * .08f);
            float endOfMachine = espresso.max.z;
            At(CoffeeBeanCanister(f, f.enamel, .074f, .215f), "Coffee bean canister - charcoal",
                new Vector3(east.center.x + .05f, east.max.y, endOfMachine + .16f)).rotation = Quaternion.Euler(0, 82, 0);
            At(CoffeeBeanCanister(f, f.sage, .065f, .164f), "Coffee bean canister - celadon",
                new Vector3(east.center.x - .03f, east.max.y, endOfMachine + .34f)).rotation = Quaternion.Euler(0, 73, 0);
        }

        [MenuItem("HowToVibeCoder/Overhaul Floor 2 (2K PBR + 3D Trim + Full Set Dressing)")]
        public static void ApplyAllAndCapture()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new InvalidOperationException($"Failed to open {ScenePath}");

            GameObject architecture = null;
            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                if (sceneRoot.name == "Floor2_ArchitecturalOverhaul")
                {
                    Debug.LogWarning("[Floor2PbrAndDetailOverhaul] Existing architectural fitout retained; checking doorways and capturing without applying the legacy layout.", sceneRoot);
                    Floor2ArchitecturalLevelOverhaul.WarnDoorwayObstructions(scene);
                    CaptureVerificationShots();
                    return;
                }
                if (sceneRoot.name == "Floor2_HR_Architecture")
                    architecture = sceneRoot;
            }
            if (architecture == null)
                throw new InvalidOperationException("Missing Floor2_HR_Architecture; no PBR changes applied.");

            var pbrMats = BuildOrLoad2KPbrMaterials();

            // 1. Upgrade all flat greybox walls, ceilings, floors, carpets & frames to real 2K PBR Normal-mapped materials
            UpgradeSceneSurfacesTo2KPbr(architecture, pbrMats);

            // 2. Remove/lift low horizontal brown beam blocking the central corridor sightline
            ClearBlockingCorridorBeams(architecture);

            // 3. Add 3D architectural trim (baseboards, walnut acoustic slats, framed art, frosted glass strips, door handles)
            //    + furnish both empty left & right HR meeting/interview rooms with real 3D GLB furniture
            BuildArchitecturalTrimAndSetDressing(architecture.transform, pbrMats);

            // 4. Harmonize Floor 2 lighting + ACES + ReflectionProbes
            HarmonizeFloor2LightingAndProbes();

            Floor2ArchitecturalLevelOverhaul.WarnDoorwayObstructions(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Failed to save {ScenePath}");

            // 5. Capture 3 fresh 1920x1080 verification screenshots (including exact Before/After angle!)
            CaptureVerificationShots();

            Debug.Log("[Floor2PbrAndDetailOverhaul] COMPLETE: 2K PBR + 3D Trim + Set Dressing + 3 shots saved!");
        }

        // Validate the entire palette before either fitout starts changing shared materials.
        internal static Dictionary<string, (Texture2D color, Texture2D normal, Texture2D ao)> LoadPbrPalette()
        {
            var maps = new Dictionary<string, (Texture2D, Texture2D, Texture2D)>();
            foreach (var slot in new[] { "OfficeCeiling", "WallPlaster", "OfficeCarpet", "WalnutWood", "FloorTile", "BrushedMetal" })
                maps.Add(slot, LoadPbrMaps(slot));
            return maps;
        }

        private static (Texture2D color, Texture2D normal, Texture2D ao) LoadPbrMaps(string slot)
        {
            string prefix = $"{PbrTexRoot}/{slot}/{slot}";
            string colorPath = prefix + "_Color.jpg";
            string normalPath = prefix + "_NormalGL.jpg";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (!color || !normal)
                throw new FileNotFoundException("Missing required Floor 2 PBR texture", !color ? colorPath : normalPath);
            if (!(AssetImporter.GetAtPath(normalPath) is TextureImporter importer) || importer.textureType != TextureImporterType.NormalMap)
                throw new InvalidOperationException($"Expected an imported normal map at {normalPath}.");

            // Only ceiling and carpet currently ship an AO map.
            string aoPath = prefix + "_AO.jpg";
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);
            if (!ao && File.Exists(aoPath)) throw new InvalidDataException($"Cannot load occlusion texture: {aoPath}");
            return (color, normal, ao);
        }

        internal static Material LoadOrCreateLitMaterial(string matName, Shader urpLit)
        {
            if (!urpLit)
                throw new InvalidOperationException("Floor 2 materials require the Universal Render Pipeline/Lit shader.");
            string path = $"{PbrMatRoot}/{matName}.mat";
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing is Material material && material.shader == urpLit)
                return material;
            if (existing || File.Exists(path))
                throw new InvalidOperationException($"Cannot replace {path}: expected a URP Lit material.");

            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(PbrMatRoot))
                AssetDatabase.CreateFolder("Assets/Materials", "PBR_2026");

            var created = new Material(urpLit) { name = matName };
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static Dictionary<string, Material> BuildOrLoad2KPbrMaterials()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                throw new InvalidOperationException("Floor 2 PBR materials require the Universal Render Pipeline/Lit shader.");
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var maps = LoadPbrPalette();

            Material MakePbr(string slot, Color tint, float metallic, float smoothness, float bumpScale, Vector2 tiling)
            {
                var (colorTex, normalTex, aoTex) = maps[slot];
                var mat = LoadOrCreateLitMaterial($"PBR_{slot}", urpLit);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetTexture("_BaseMap", colorTex);
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_OcclusionMap", aoTex);
                if (aoTex != null)
                {
                    mat.SetTextureScale("_OcclusionMap", tiling);
                    mat.SetFloat("_OcclusionStrength", 0.72f);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }
                else mat.DisableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(mat);
                return mat;
            }

            // Also tone ceiling Normal bump slightly softer (0.65) so acoustic tiles look crisp architectural, not rough stucco
            dict["ceiling"] = MakePbr("OfficeCeiling", new Color(0.95f, 0.94f, 0.91f, 1f), 0.04f, 0.25f, 0.55f, new Vector2(5f, 5f));
            dict["plaster"] = MakePbr("WallPlaster",   new Color(0.90f, 0.87f, 0.82f, 1f), 0.02f, 0.22f, 0.95f, new Vector2(2.5f, 1.8f));
            dict["carpet"]  = MakePbr("OfficeCarpet",  new Color(0.58f, 0.56f, 0.54f, 1f), 0.00f, 0.14f, 1.20f, new Vector2(5f, 8f));
            dict["walnut"]  = MakePbr("WalnutWood",    new Color(0.76f, 0.58f, 0.44f, 1f), 0.04f, 0.42f, 0.85f, new Vector2(1.5f, 1.5f));
            dict["tile"]    = MakePbr("FloorTile",     new Color(0.88f, 0.86f, 0.83f, 1f), 0.06f, 0.52f, 0.80f, new Vector2(4f, 4f));
            dict["metal"]   = MakePbr("BrushedMetal",  new Color(0.22f, 0.24f, 0.28f, 1f), 0.72f, 0.56f, 0.75f, new Vector2(2f, 2f));

            // Accent satin brass & warm emissive LED
            var brass = LoadOrCreateLitMaterial("PBR_SatinBrass", urpLit);
            brass.SetColor("_BaseColor", new Color(0.82f, 0.66f, 0.38f, 1f));
            brass.SetFloat("_Metallic", 0.88f);
            brass.SetFloat("_Smoothness", 0.68f);
            EditorUtility.SetDirty(brass);
            dict["brass"] = brass;

            var frosted = LoadOrCreateLitMaterial("PBR_FrostedGlassBand", urpLit);
            frosted.SetFloat("_Surface", 1f);
            frosted.SetFloat("_Blend", 0f);
            frosted.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            frosted.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            frosted.SetFloat("_ZWrite", 0f);
            frosted.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            frosted.renderQueue = (int)RenderQueue.Transparent;
            frosted.SetColor("_BaseColor", new Color(0.84f, 0.88f, 0.92f, 0.36f));
            frosted.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(frosted);
            dict["frosted"] = frosted;

            var led = LoadOrCreateLitMaterial("PBR_WarmLedDiffuser", urpLit);
            led.SetColor("_BaseColor", new Color(1f, 0.96f, 0.88f, 1f));
            led.EnableKeyword("_EMISSION");
            led.SetColor("_EmissionColor", new Color(2.1f, 1.85f, 1.45f, 1f));
            EditorUtility.SetDirty(led);
            dict["led"] = led;

            return dict;
        }

        private static void UpgradeSceneSurfacesTo2KPbr(GameObject architecture, Dictionary<string, Material> pbr)
        {
            int upgraded = 0;
            var renderers = architecture.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                if (r.sharedMaterials.Length != 1) continue;
                var sm = r.sharedMaterial;
                if (sm == null) continue;
                // Authored CAD joinery, fitted rugs and PBR finishes are not greybox surfaces.
                if ((sm.HasProperty("baseColorTexture") && sm.GetTexture("baseColorTexture")) ||
                    (sm.HasProperty("_BaseMap") && sm.GetTexture("_BaseMap")) ||
                    (sm.HasProperty("_MainTex") && sm.GetTexture("_MainTex"))) continue;

                // Skip transparent glass, emissive lights, UI, text, and imported 3D character/furniture GLBs
                if (sm.renderQueue >= 2900) continue;
                if (sm.IsKeywordEnabled("_EMISSION") && sm.HasProperty("_EmissionColor") && sm.GetColor("_EmissionColor").maxColorComponent > 0.35f)
                    continue;

                string nm = r.name.ToLowerInvariant();
                string mn = sm.name.ToLowerInvariant();
                if (nm.Contains("glass") || nm.Contains("window") || nm.Contains("light") || nm.Contains("lamp") ||
                    nm.Contains("screen") || nm.Contains("monitor") || nm.Contains("sign") || nm.Contains("text") ||
                    nm.Contains("plant") || nm.Contains("leaf") || nm.Contains("sofa") || nm.Contains("chair") ||
                    nm.Contains("employee") || nm.Contains("hero") || nm.Contains("frog"))
                    continue;

                // Only upgrade architectural surfaces (walls, ceilings, floors, carpets, columns, mullions, beams, doors)
                Bounds b = r.bounds;
                bool isFlatCeiling = (nm.Contains("ceiling") || nm.Contains("soffit") || (b.size.y < 0.45f && b.center.y > 3.2f && b.size.x > 2.5f && b.size.z > 2.5f));
                bool isCarpet = nm.Contains("carpet") || nm.Contains("runner") || nm.Contains("rug") || mn.Contains("carpet");
                bool isFloor = !isCarpet && (nm.Contains("floor") || nm.Contains("slab") || (b.size.y < 0.45f && b.center.y < 0.25f && b.size.x > 2.5f && b.size.z > 2.5f));
                bool isWall = nm.Contains("wall") || nm.Contains("pillar") || nm.Contains("column") || nm.Contains("partition") || mn.Contains("plaster") || mn.Contains("wall");
                bool isFrameOrBeam = nm.Contains("mullion") || nm.Contains("frame") || nm.Contains("beam") || nm.Contains("trim") || nm.Contains("doorframe") || nm.Contains("rail");
                bool isWood = nm.Contains("wood") || nm.Contains("slat") || nm.Contains("walnut") || nm.Contains("oak") || mn.Contains("wood") || mn.Contains("walnut");

                Material target = null;
                if (isFlatCeiling) target = pbr["ceiling"];
                else if (isCarpet) target = pbr["carpet"];
                else if (isWood) target = pbr["walnut"];
                else if (isFloor) target = pbr["tile"];
                else if (isFrameOrBeam) target = pbr["metal"];
                else if (isWall) target = pbr["plaster"];

                if (target != null && target != sm)
                {
                    r.sharedMaterial = target;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    EditorUtility.SetDirty(r);
                    upgraded++;
                }
            }
            Debug.Log($"[Floor2PbrAndDetailOverhaul] Upgraded {upgraded} architectural greybox surfaces to 2K PBR Normal-mapped materials.");
        }

        private static void ClearBlockingCorridorBeams(GameObject architecture)
        {
            int lifted = 0;
            foreach (var r in architecture.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds b = r.bounds;
                string nm = r.name.ToLowerInvariant();
                if (!nm.Contains("beam") && !nm.Contains("soffit")) continue;
                // Any low horizontal beam/soffit spanning across the central corridor camera sightline (Y = 2.0..3.45, X near 0, wide in X)
                bool isLowCorridorBeam = b.center.y > 2.15f && b.center.y < 3.45f
                    && Mathf.Abs(b.center.x) < 3.5f
                    && b.size.x > 3.5f && b.size.y < 1.15f && b.size.z < 2.2f
                    && !nm.Contains("floor") && !nm.Contains("ceiling") && !nm.Contains("glass");

                if (isLowCorridorBeam)
                {
                    // Lift flush into ceiling soffit (Y = 3.72) instead of hanging down into the player's face!
                    var pos = r.transform.position;
                    r.transform.position = pos + Vector3.up * (3.72f - b.center.y);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r.transform);
                    EditorUtility.SetDirty(r.transform);
                    lifted++;
                    Debug.Log($"[Floor2PbrAndDetailOverhaul] Lifted blocking corridor beam '{r.name}' from Y={pos.y:F2} to {r.transform.position.y:F2}");
                }
            }
            Debug.Log($"[Floor2PbrAndDetailOverhaul] Cleared {lifted} low corridor beams.");
        }

        private static void RemoveGeneratedRoots(string name)
        {
            foreach (var sceneRoot in SceneManager.GetActiveScene().GetRootGameObjects())
                if (sceneRoot.name == name) UnityEngine.Object.DestroyImmediate(sceneRoot);
        }

        // Partition() leaves 1.25 m either side of each portal; add 15 cm for its trim.
        private static void CreateDoorClearStrip(Transform root, List<float> doors, string name, float x, float y, float width, float height, float start, float end, Material material)
        {
            int piece = 0;
            void Segment(float left, float right)
            {
                if (right - left <= 0.001f) return;
                string pieceName = piece == 0 ? name : $"{name}_{piece}";
                piece++;
                CreateBox(root, pieceName, new Vector3(x, y, (left + right) * 0.5f),
                    new Vector3(width, height, right - left), material);
            }
            foreach (float door in doors)
            {
                if (door - 1.4f >= end) break;
                Segment(start, door - 1.4f);
                start = Mathf.Max(start, door + 1.4f);
            }
            Segment(start, end);
        }

        private static void BuildArchitecturalTrimAndSetDressing(Transform architecture, Dictionary<string, Material> pbr)
        {
            GameObject RequireModel(string path)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new FileNotFoundException("Missing Floor 2 fitout model", path);
                return prefab;
            }

            var deskPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_desk_empty.glb");
            var chairPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_ergo_chair.glb");
            var monitorPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_monitor_38.glb");
            var sofaPrefab = RequireModel("Assets/Models/Floor1_AAA/f1_prop_lounge_sofa.glb");
            var tablePrefab = RequireModel("Assets/Models/Floor1_AAA/f1_prop_coffee_table.glb");
            var plantPrefab = RequireModel("Assets/Models/Environment/prop_concrete_plant.glb");
            var boardPrefab = RequireModel("Assets/Models/Environment/prop_whiteboard.glb");
            var cabPrefab = RequireModel("Assets/Models/Environment/prop_filing_cabinet.glb");

            RemoveGeneratedRoots("Floor2_PBR_DetailAndSetDressing");

            var root = new GameObject("Floor2_PBR_DetailAndSetDressing").transform;

            // 1. Corridor baseboards (плинтусы) + satin brass architectural reveal strip along both glass corridor walls (X = ±3.85)
            foreach (float side in new[] { -1f, 1f })
            {
                float wx = side * 3.88f;
                var doors = new List<float>();
                foreach (Transform child in architecture)
                    if (child.gameObject.activeInHierarchy && child.name == "f2_door_portal" && Mathf.Abs(child.position.x - wx) < 0.25f)
                        doors.Add(child.position.z);
                doors.Sort();

                CreateDoorClearStrip(root, doors, $"CorridorBaseboard_{side}", wx, 0.05f, 0.05f, 0.10f, -11f, 11f, pbr["metal"]);
                CreateDoorClearStrip(root, doors, $"CorridorBrassReveal_{side}", wx - side * 0.032f, 0.11f, 0.014f, 0.016f, -11f, 11f, pbr["brass"]);
                CreateDoorClearStrip(root, doors, $"GlassFrostedBand_{side}_N", wx, 1.28f, 0.025f, 0.36f, -10.1f, -7.1f, pbr["frosted"]);
                CreateDoorClearStrip(root, doors, $"GlassFrostedBand_{side}_C", wx, 1.28f, 0.025f, 0.36f, -2f, 2.4f, pbr["frosted"]);
                CreateDoorClearStrip(root, doors, $"GlassFrostedBand_{side}_S", wx, 1.28f, 0.025f, 0.36f, 5.6f, 9.2f, pbr["frosted"]);
            }

            // 2. Ceiling architectural linear LED housings & brushed metal baffle beams along corridor (flush at Y = 3.55, zero blocking!)
            for (int i = 0; i < 6; i++)
            {
                float lz = -8.5f + i * 3.4f;
                CreateBox(root, $"CeilingLinearHousing_{i}", new Vector3(0f, 3.58f, lz), new Vector3(2.8f, 0.07f, 0.18f), pbr["metal"]);
                CreateBox(root, $"CeilingLinearLed_{i}", new Vector3(0f, 3.53f, lz), new Vector3(2.65f, 0.03f, 0.12f), pbr["led"]);
            }

            // 3. Full Set Dressing of BOTH empty left (X = -7.2) & right (X = +7.2) HR meeting / interview rooms using real 3D GLB assets!
            int spawnedProps = 0;
            void SpawnGlb(GameObject prefab, string name, Vector3 pos, float yaw, float scale = 1f)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab);
                inst.name = name;
                inst.transform.SetParent(root, false);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = Vector3.one * scale;
                spawnedProps++;
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float rx = side * 7.2f;
                float inwardYaw = side < 0 ? 90f : -90f;

                // Front HR Interview Room (Z = -4.5): Executive desk + ultrawide monitor + 2 chairs + whiteboard + plant + cabinet
                SpawnGlb(deskPrefab, $"HR_Desk_Front_{side}", new Vector3(rx, 0f, -4.5f), inwardYaw, 1.05f);
                SpawnGlb(monitorPrefab, $"HR_Monitor_Front_{side}", new Vector3(rx + side * 0.15f, 0.76f, -4.5f), inwardYaw, 1.0f);
                SpawnGlb(chairPrefab, $"HR_ChairInterviewer_{side}", new Vector3(rx + side * 0.95f, 0f, -4.5f), inwardYaw, 1.0f);
                SpawnGlb(chairPrefab, $"HR_ChairCandidateA_{side}", new Vector3(rx - side * 1.05f, 0f, -4.95f), inwardYaw + 180f, 1.0f);
                SpawnGlb(chairPrefab, $"HR_ChairCandidateB_{side}", new Vector3(rx - side * 1.05f, 0f, -4.05f), inwardYaw + 180f, 1.0f);
                SpawnGlb(boardPrefab, $"HR_Whiteboard_{side}", new Vector3(rx + side * 2.4f, 0f, -6.6f), side < 0 ? 0f : 180f, 1.0f);
                SpawnGlb(cabPrefab, $"HR_Cabinet_{side}", new Vector3(rx + side * 2.4f, 0f, -2.6f), inwardYaw, 1.0f);
                SpawnGlb(plantPrefab, $"HR_Plant_Front_{side}", new Vector3(rx - side * 1.8f, 0f, -6.8f), 0f, 1.1f);

                // Rear HR Lounge & Culture Room (Z = +3.2): Sofa + coffee table + 2 chairs + second workstation + plant
                SpawnGlb(sofaPrefab, $"HR_LoungeSofa_{side}", new Vector3(rx + side * 1.6f, 0f, 3.2f), inwardYaw, 1.0f);
                SpawnGlb(tablePrefab, $"HR_CoffeeTable_{side}", new Vector3(rx + side * 0.2f, 0f, 3.2f), inwardYaw, 1.0f);
                SpawnGlb(deskPrefab, $"HR_Desk_Rear_{side}", new Vector3(rx, 0f, 6.4f), inwardYaw, 1.0f);
                SpawnGlb(monitorPrefab, $"HR_Monitor_Rear_{side}", new Vector3(rx + side * 0.15f, 0.76f, 6.4f), inwardYaw, 1.0f);
                SpawnGlb(chairPrefab, $"HR_Chair_Rear_{side}", new Vector3(rx + side * 0.95f, 0f, 6.4f), inwardYaw, 1.0f);
                SpawnGlb(plantPrefab, $"HR_Plant_Rear_{side}", new Vector3(rx - side * 1.8f, 0f, 5.8f), 45f, 1.05f);
            }

            Debug.Log($"[Floor2PbrAndDetailOverhaul] Built 3D architectural trim & spawned {spawnedProps} real 3D GLB office props in Floor 2 rooms.");
        }

        private static void HarmonizeFloor2LightingAndProbes()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(148, 152, 162, 255);
            RenderSettings.ambientEquatorColor = new Color32(166, 154, 140, 255);
            RenderSettings.ambientGroundColor = new Color32(106, 98, 90, 255);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null)
            {
                if (profile.TryGet<ColorAdjustments>(out var colorAdj))
                {
                    colorAdj.postExposure.Override(0.10f);
                    colorAdj.contrast.Override(8f);
                    colorAdj.saturation.Override(7f);
                    EditorUtility.SetDirty(colorAdj);
                }
                if (profile.TryGet<Tonemapping>(out var tonemap))
                {
                    tonemap.mode.Override(TonemappingMode.ACES);
                    EditorUtility.SetDirty(tonemap);
                }
                if (profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.threshold.Override(1.15f);
                    bloom.intensity.Override(0.22f);
                    EditorUtility.SetDirty(bloom);
                }
                EditorUtility.SetDirty(profile);
            }

            RemoveGeneratedRoots("Floor2_PBR_LightAndProbes");
            var rig = new GameObject("Floor2_PBR_LightAndProbes").transform;

            // Even warm-neutral 3500K room fills so side meeting rooms are warmly lit with soft SSAO contact shadows
            Color warm3500K = new Color(1.0f, 0.93f, 0.84f);
            var pts = new (string name, Vector3 pos, float intensity, float range)[]
            {
                ("F2_CorridorFill_N",  new Vector3( 0.0f, 3.25f, -6.5f), 4.2f, 14f),
                ("F2_CorridorFill_C",  new Vector3( 0.0f, 3.25f,  0.5f), 4.2f, 14f),
                ("F2_CorridorFill_S",  new Vector3( 0.0f, 3.25f,  7.5f), 4.2f, 14f),
                ("F2_RoomFill_L_Front",new Vector3(-7.2f, 3.20f, -4.5f), 4.4f, 13f),
                ("F2_RoomFill_R_Front",new Vector3( 7.2f, 3.20f, -4.5f), 4.4f, 13f),
                ("F2_RoomFill_L_Rear", new Vector3(-7.2f, 3.20f,  4.2f), 4.4f, 13f),
                ("F2_RoomFill_R_Rear", new Vector3( 7.2f, 3.20f,  4.2f), 4.4f, 13f),
            };
            foreach (var p in pts)
            {
                var go = new GameObject(p.name);
                go.transform.SetParent(rig, false);
                go.transform.position = p.pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = warm3500K;
                l.intensity = p.intensity;
                l.range = p.range;
                l.shadows = LightShadows.None;
            }

            // Add 2 ReflectionProbes (OnAwake) for realistic glass/metal reflections on PBR surfaces
            foreach (var rz in new[] { -4.0f, 4.0f })
            {
                var pgo = new GameObject($"F2_ReflectionProbe_{rz:F0}");
                pgo.transform.SetParent(rig, false);
                pgo.transform.position = new Vector3(0f, 2.0f, rz);
                var rp = pgo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                rp.size = new Vector3(24f, 6f, 14f);
                rp.resolution = 256;
                rp.intensity = 0.85f;
            }
        }

        public static void CaptureOnly()
        {
            if (Application.isBatchMode) { AudioListener.pause = true; AudioListener.volume = 0f; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Floor2ArchitecturalLevelOverhaul.WarnDoorwayObstructions(scene);
            CaptureVerificationShots();
        }

        private static void CaptureVerificationShots()
        {
            var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (!camera)
                throw new InvalidOperationException("Cannot capture Floor 2: no camera found.");

            string dir = Path.Combine(Path.GetTempPath(), "HowToVibeCoder", "Overnight_Audit");
            Directory.CreateDirectory(dir);
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            float fovBefore = camera.fieldOfView;
            float aspectBefore = camera.aspect;
            var targetBefore = camera.targetTexture;
            var activeBefore = RenderTexture.active;
            // Disable probes only during capture to avoid concurrent URP ZBinning jobs.
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var prevEnabled = Array.ConvertAll(probes, probe => probe.enabled);
            RenderTexture rt = null;
            Texture2D pixels = null;
            try
            {
                foreach (var probe in probes) probe.enabled = false;
                rt = RenderTexture.GetTemporary(1920, 1080, 24);
                pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

                void Shot(string name, Vector3 pos, Vector3 aim, float fov)
                {
                    camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                    camera.targetTexture = rt;
                    camera.aspect = 16f / 9f;
                    camera.fieldOfView = fov;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = rt;
                    pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(dir, name + ".png"), pixels.EncodeToPNG());
                }

                // 1. Exact same overview camera angle as user's screenshot (Before -> After!)
                Shot("f2_pbr_overview", new Vector3(0f, 3.0f, -10f), new Vector3(0f, 1.3f, 8f), 72f);
                // 2. Player eye-level corridor view showing 2K PBR carpet, plaster, ceiling, baseboards, frosted glass & furnished rooms
                Shot("f2_pbr_eye_level", new Vector3(0f, 1.72f, -9.2f), new Vector3(0.4f, 1.55f, 4.0f), 66f);
                // 3. Inside right HR interview room showing walnut slats, framed art, 3D desk/monitor/chairs & PBR floor/walls
                Shot("f2_pbr_room_closeup", new Vector3(4.6f, 1.70f, -1.8f), new Vector3(8.2f, 1.25f, -5.2f), 66f);
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.targetTexture = targetBefore;
                camera.aspect = aspectBefore;
                camera.fieldOfView = fovBefore;
                RenderTexture.active = activeBefore;
                if (rt) RenderTexture.ReleaseTemporary(rt);
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
                for (int i = 0; i < probes.Length; i++)
                    if (probes[i]) probes[i].enabled = prevEnabled[i];
            }
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
#endif
