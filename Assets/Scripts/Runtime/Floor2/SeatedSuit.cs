using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // The supplied animated asset stops at the waist joint. The trouser
    // pattern follows the seat, not the camera or the animated forearms.
    internal sealed class SeatedSuit
    {
        private const int Sides = 32;
        private readonly List<Vector3> vertices = new();
        private readonly List<Material> fabrics = new();
        private readonly List<List<int>> surfaces = new();

        private readonly struct Cut
        {
            internal readonly Vector3 Centre;
            internal readonly float Width, Depth, Pitch;
            internal Cut(float x, float y, float z, float w, float d, float pitch = 0)
            {
                Centre = new(x, y, z);
                Width = w;
                Depth = d;
                Pitch = pitch;
            }
        }

        // Tilted cross-sections rotate through the knee to keep the weave
        // continuous from the crease at the hip to the break above the shoe.
        private void Sew(Material cloth, float exponent, params Cut[] cuts)
        {
            int slot = fabrics.IndexOf(cloth);
            if (slot < 0)
            {
                slot = fabrics.Count;
                fabrics.Add(cloth);
                surfaces.Add(new());
            }
            var triangles = surfaces[slot];
            void Join(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }
            float Shape(float value) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), exponent);
            int start = vertices.Count;
            foreach (var cut in cuts)
            {
                int row = vertices.Count;
                var up = Quaternion.Euler(cut.Pitch, 0, 0) * Vector3.up;
                for (int i = 0; i < Sides; ++i)
                {
                    float angle = 2 * Mathf.PI * i / Sides;
                    vertices.Add(cut.Centre + new Vector3(cut.Width * Shape(Mathf.Cos(angle)), 0, 0)
                        + up * (cut.Depth * Shape(Mathf.Sin(angle))));
                    if (row == start) continue;
                    int a = row + i, b = row + (i + 1) % Sides;
                    Join(a - Sides, b - Sides, a);
                    Join(b - Sides, b, a);
                }
            }
            int end = vertices.Count - Sides;
            int pole = vertices.Count;
            vertices.Add(cuts[0].Centre);
            vertices.Add(cuts[cuts.Length - 1].Centre);
            for (int i = 0; i < Sides; ++i)
            {
                int next = (i + 1) % Sides;
                Join(pole, start + next, start + i);
                Join(pole + 1, end + i, end + next);
            }
        }

        internal void Tailor(Transform seat, ArchitecturalProfiles trim, Material wool,
            Material leather, Material sole, Material alloy, Material brass)
        {
            Sew(wool, .84f,
                new(0, .702f, -.024f, .156f, .118f, -90),
                new(0, .723f, -.023f, .183f, .142f, -90),
                new(0, .785f, -.023f, .211f, .156f, -90),
                new(0, .871f, -.023f, .213f, .155f, -90),
                new(0, .927f, -.018f, .197f, .152f, -90),
                new(0, .953f, -.016f, .192f, .148f, -90),
                new(0, .985f, -.014f, .183f, .142f, -90),
                new(0, 1.032f, -.012f, .177f, .137f, -90),
                new(0, 1.074f, -.01f, .151f, .12f, -90));
            Sew(leather, .84f,
                new(0, .957f, -.016f, .19f, .147f, -90),
                new(0, .962f, -.016f, .198f, .153f, -90),
                new(0, 1.001f, -.013f, .189f, .146f, -90),
                new(0, 1.005f, -.013f, .18f, .14f, -90));
            trim.Panel(brass, new(0, .982f, .138f), new(.077f, .043f, .012f), .009f, .003f);
            trim.Panel(sole, new(0, .982f, .144f), new(.057f, .026f, .005f), .005f, .001f);

            foreach (int side in new[] { -1, 1 })
            {
                Cut Leg(float x, float y, float z, float w, float d, float pitch = 0) =>
                    new(side * x, y, z, w, d, pitch);
                var pattern = new Cut[] {
                    Leg(.094f, .817f, -.132f, .078f, .076f),
                    Leg(.099f, .822f, -.096f, .105f, .114f),
                    Leg(.106f, .82f, .014f, .112f, .119f),
                    Leg(.114f, .82f, .112f, .111f, .115f),
                    Leg(.122f, .818f, .152f, .104f, .111f, -3),
                    Leg(.126f, .818f, .17f, .105f, .119f, -3),
                    Leg(.132f, .817f, .192f, .102f, .109f),
                    Leg(.14f, .812f, .285f, .096f, .105f),
                    Leg(.151f, .81f, .355f, .09f, .103f, 4),
                    Leg(.16f, .809f, .388f, .087f, .097f, 16),
                    Leg(.164f, .779f, .438f, .083f, .09f, 42),
                    Leg(.166f, .733f, .46f, .079f, .081f, 68),
                    Leg(.166f, .701f, .467f, .078f, .078f, 84),
                    Leg(.165f, .68f, .461f, .075f, .073f, 91),
                    Leg(.164f, .661f, .456f, .078f, .08f, 95),
                    Leg(.162f, .624f, .442f, .079f, .087f, 99),
                    Leg(.161f, .574f, .422f, .074f, .083f, 96),
                    Leg(.157f, .483f, .407f, .065f, .068f, 95),
                    Leg(.156f, .458f, .406f, .066f, .07f, 99),
                    Leg(.156f, .444f, .407f, .071f, .078f, 97),
                    Leg(.156f, .432f, .41f, .068f, .072f, 95),
                    Leg(.156f, .422f, .414f, .073f, .082f, 98),
                    Leg(.156f, .409f, .414f, .072f, .083f, 98),
                    Leg(.156f, .405f, .414f, .068f, .078f, 98)
                };
                Sew(wool, .92f, pattern);
                // The piping follows the outside seam, including the cuff.
                for (int i = 2; i < pattern.Length - 2; ++i)
                {
                    Vector3 Edge(Cut c) => c.Centre + side * c.Width * Vector3.right;
                    trim.Rod(leather, Edge(pattern[i]), Edge(pattern[i + 1]), .0023f, .0005f, 8, 1);
                }
                Sew(sole, .71f,
                    Leg(.16f, .306f, .462f, .065f, .132f, -90),
                    Leg(.16f, .31f, .462f, .072f, .138f, -90),
                    Leg(.16f, .326f, .462f, .072f, .138f, -90),
                    Leg(.16f, .33f, .462f, .07f, .136f, -90));
                Sew(leather, .82f,
                    Leg(.16f, .328f, .462f, .069f, .136f, -90),
                    Leg(.16f, .343f, .463f, .07f, .135f, -90),
                    Leg(.16f, .357f, .461f, .068f, .129f, -90),
                    Leg(.16f, .369f, .446f, .065f, .112f, -90),
                    Leg(.158f, .383f, .421f, .063f, .086f, -90),
                    Leg(.157f, .415f, .401f, .059f, .063f, -90),
                    Leg(.156f, .461f, .402f, .055f, .055f, -90));
                trim.Panel(alloy, new(side * .16f, .374f, .513f), new(.072f, .009f, .019f),
                    .003f, .002f, Quaternion.Euler(14, 0, 0));
            }
            const string label = "Tailored seat and shoes";
            var suit = new GameObject(label) { layer = seat.gameObject.layer };
            suit.transform.SetParent(seat, false);
            var mesh = suit.AddComponent<ProfileResources>().Own(new Mesh { name = label });
            mesh.SetVertices(vertices);
            mesh.subMeshCount = surfaces.Count;
            for (int slot = 0; slot < surfaces.Count; ++slot) mesh.SetTriangles(surfaces[slot], slot, false);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            suit.AddComponent<MeshFilter>().sharedMesh = mesh;
            suit.AddComponent<MeshRenderer>().sharedMaterials = fabrics.ToArray();
        }
    }
}
