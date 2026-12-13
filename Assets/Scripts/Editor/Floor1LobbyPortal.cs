#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // Ground entrance only. The slide faces stay direct children of the hall:
    // LobbyLiftCall derives its two contact volumes from their renderer bounds.
    internal static class Floor1LobbyPortal
    {
        const float Floor = -3.8f, Axis = -2f, Wall = 1.86f;
        const float Half = 1.34f, Clear = 2.49f, Skin = 2.04f, Joint = .010f;
        const string Detail = "LobbyLiftMetalwork";
        const int Steel = 0, Champagne = 1, Oxide = 2;

        static Material Finish(string id) =>
            AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Generated/{id}.mat")
            ?? throw new InvalidDataException("Missing lobby finish: " + id);

        internal static void Fit(Transform hall)
        {
            var steel = Finish("LiftSatinStainless");
            var dark = Finish("BlackenedTransomSteel");
            var gold = Finish("SignSatinChampagne");
            // Centre the display just over the frame, under the objective
            // when the player looks straight at the call button.
            hall.Find("lift_indicator_err").localPosition = new Vector3(1.826f, Floor + 2.797f, Axis);
            var parts = hall.Cast<Transform>().ToArray();
            foreach (var t in parts.Where(t => t.name == "LiftReveal"))
                Object.DestroyImmediate(t.gameObject);

            // The profile sits inside the 3000 x 2650 stone cut-out. The closed
            // leaves run 12 mm behind each return, not through the jamb solids.
            void Box(Transform part, float x, float y, float z, float d, float h, float w, Material finish)
            {
                part.localPosition = new Vector3(x, Floor + y, Axis + z);
                part.localScale = new Vector3(d, h, w);
                part.GetComponent<MeshRenderer>().sharedMaterial = finish;
            }
            Box(hall.Find("LiftHead"), 1.975f, 2.57f, 0, .10f, .16f, 3f, dark);
            Box(hall.Find("LiftThreshold"), 2.007f, .003f, 0, .266f, .006f, Half * 2, dark);
            foreach (int side in new[] { -1, 1 })
            {
                Transform Part(string name) => hall.Cast<Transform>().Single(t =>
                    t.name == name && (t.localPosition.z - Axis) * side > 0);
                Box(Part("LiftJamb"), 1.975f, Clear / 2, side * 1.42f, .10f, Clear, .16f, dark);
                const float width = Half + .012f - Joint / 2;
                Box(Part("LiftLeaf"), Skin + .032f, 1.26f, side * (width + Joint) / 2,
                    .064f, 2.48f, width, steel);
            }

            var trim = hall.Find(Detail);
            if (!trim)
            {
                trim = new GameObject(Detail, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                trim.SetParent(hall, false);
            }
            trim.localPosition = new Vector3(0, Floor, Axis);
            var filter = trim.GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh;
            if (!mesh || AssetDatabase.Contains(mesh)) mesh = new Mesh { name = Detail };
            Cut(mesh);
            filter.sharedMesh = mesh;
            trim.GetComponent<MeshRenderer>().sharedMaterials = new[] { steel, gold, dark };

            // Move the existing spot back for a broad, soft rake across the satin.
            // No second hot spot above the button or emissive gold.
            var wash = hall.Find("LiftPortalFill").GetComponent<Light>();
            var source = new Vector3(.06f, Floor + 2.72f, Axis - .65f);
            var target = new Vector3(Skin, Floor + 1.20f, Axis + .26f);
            wash.transform.SetLocalPositionAndRotation(source, Quaternion.LookRotation(target - source));
            wash.type = LightType.Spot;
            wash.useColorTemperature = true;
            wash.colorTemperature = 4900f;
            wash.color = Color.white;
            wash.intensity = 2.85f;
            wash.range = 4.35f;
            wash.spotAngle = 74f;
            wash.innerSpotAngle = 36f;
            Verify(hall);
        }

        internal static void Verify(Transform hall)
        {
            var doors = hall.Cast<Transform>().Where(t => t.name == "LiftLeaf")
                .OrderBy(t => t.localPosition.z).ToArray();
            var trim = hall.Find(Detail);
            if (doors.Length != 2 || hall.Find("LiftReveal") || !trim ||
                !trim.GetComponent<MeshFilter>().sharedMesh ||
                trim.GetComponent<MeshFilter>().sharedMesh.subMeshCount != 3 ||
                Mathf.Abs(doors[1].GetComponent<Renderer>().bounds.min.z -
                    doors[0].GetComponent<Renderer>().bounds.max.z - Joint) > .0005f)
                throw new InvalidDataException("Ground lift portal: incomplete metalwork or incorrect meeting gap.");
        }

        // One scene-owned mesh, three finishes. Duplicate vertices keep the folds
        // crisp. Metre-scale UVs follow the long axis of each brushed extrusion.
        static void Cut(Mesh mesh)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            void Quad(int finish, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                var along = (b - a).normalized;
                var across = Vector3.Cross(Vector3.Cross(along, d - a), along).normalized;
                Vector2 Project(Vector3 p) => new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, across));
                uv.Add(Project(a)); uv.Add(Project(b)); uv.Add(Project(c)); uv.Add(Project(d));
                faces[finish].AddRange(new[] { i, i+1, i+2, i, i+2, i+3 });
            }

            // Sweep a mitred U from the stone edge to the dark door pocket.
            // Each pair gives a distance in from the cut and depth behind the wall.
            float inset = 0, depth = 0;
            void Fold(float next, float back, int finish)
            {
                Vector3 Corner(float u, float v, int side, bool high) =>
                    new Vector3(Wall + v, high ? 2.65f - u : 0f, side * (1.5f - u));
                Vector3 A(int side, bool top) => Corner(inset, depth, side, top);
                Vector3 B(int side, bool top) => Corner(next, back, side, top);
                Quad(finish, A(1,false), A(1,true), B(1,true), B(1,false));
                Quad(finish, A(1,true), A(-1,true), B(-1,true), B(1,true));
                Quad(finish, A(-1,true), A(-1,false), B(-1,false), B(-1,true));
                inset = next; depth = back;
            }
            Fold(.004f, .009f, Oxide);
            Fold(.014f, .009f, Oxide);
            Fold(.018f, .002f, Champagne);
            Fold(.038f, .002f, Champagne);
            Fold(.044f, .010f, Champagne);
            Fold(.047f, .018f, Oxide);
            Fold(.109f, .018f, Steel);
            Fold(.118f, .030f, Steel);
            Fold(.128f, .030f, Oxide);
            Fold(.132f, .025f, Champagne);
            Fold(.149f, .025f, Champagne);
            Fold(.154f, .032f, Champagne);
            Fold(.160f, .036f, Steel);
            Fold(.160f, .065f, Steel);

            // Ribbed sill and a recessed guide under the sliding shoes.
            float x = Wall, y = 0;
            void Sill(float end, float top, int finish)
            {
                Quad(finish, new Vector3(x,y,-Half), new Vector3(x,y,Half),
                    new Vector3(end,top,Half), new Vector3(end,top,-Half));
                x = end; y = top;
            }
            Sill(1.874f, .014f, Steel);
            for (int i = 0; i < 4; ++i)
            {
                Sill(x + .026f, .014f, Steel);
                Sill(x + .003f, .011f, Oxide);
                Sill(x + .003f, .014f, Steel);
            }
            Sill(2.059f, .014f, Steel);
            Sill(2.060f, .007f, Oxide);
            Sill(2.078f, .007f, Oxide);
            Sill(2.079f, .014f, Steel);
            Sill(2.140f, .014f, Steel);
            Quad(Oxide, new Vector3(2.07f,.007f, Joint / 2), new Vector3(2.07f,Clear, Joint / 2),
                new Vector3(2.07f,Clear, -Joint / 2), new Vector3(2.07f,.007f, -Joint / 2));

            // Echo the stepped tower in the waiting bay. Each ribbon stops
            // short of the joint so the two leaves remain independent.
            foreach (int side in new[] { -1, 1 })
            for (int band = 0; band < 2; ++band)
            {
                float crown = 2.17f - .09f * band;
                var path = new List<Vector2> { new Vector2(.052f, crown) };
                float span = .232f - .09f * band;
                for (int step = 0; step < 5; ++step)
                {
                    path.Add(new Vector2(span, crown));
                    crown -= .175f;
                    path.Add(new Vector2(span, step == 4 ? .145f : crown));
                    span += .128f;
                }

                // On an orthogonal path the sum of the adjacent normals is
                // the exact mitre, with no gaps or doubled corner triangles.
                Vector3 Edge(int i, float offset, float raised)
                {
                    Vector2 Normal(int j) => Vector2.Perpendicular((path[j+1] - path[j]).normalized);
                    var n = Vector2.zero;
                    if (i > 0) n += Normal(i-1);
                    if (i+1 < path.Count) n += Normal(i);
                    var p = path[i] + offset * n;
                    return new Vector3(Skin - raised, p.y, side * p.x);
                }
                for (int i = 1; i < path.Count; i++)
                {
                    void Strip(float a, float h, float b, float k, int mat)
                    {
                        var start = Edge(i-1, a * side, h);
                        var end = Edge(i, a * side, h);
                        Quad(mat, start, end, Edge(i, b * side, k), Edge(i-1, b * side, k));
                    }
                    Strip(-.017f, 0, -.010f, .002f, Oxide);
                    Strip(-.010f, .002f, .010f, .002f, Champagne);
                    Strip(.010f, .002f, .017f, 0, Oxide);
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; ++i) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }
    }
}
#endif
