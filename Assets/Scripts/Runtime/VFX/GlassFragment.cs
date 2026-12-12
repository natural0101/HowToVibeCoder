using UnityEngine;

namespace HowToVibeCoder.VFX
{
    // Only procedural fragments own their mesh. Authored CAD shards stay shared.
    internal sealed class GlassFragment : MonoBehaviour
    {
        private Mesh _mesh;

        internal Mesh Cut(Vector2[] outline, float thickness, out Vector2 centre)
        {
            centre = Vector2.zero;
            foreach (Vector2 p in outline) centre += p;
            centre /= outline.Length;
            for (int i = 0; i < outline.Length; i++)
                outline[i] = (outline[i] - centre) * .985f; // separate neighbouring convex hulls
            return _mesh = Extrude(outline, thickness, true);
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }

        internal static Mesh CreateChip()
        {
            return Extrude(new[] { new Vector2(-.42f, -.47f), new Vector2(.53f, -.21f),
                new Vector2(.13f, .52f), new Vector2(-.34f, .15f) }, .105f, false);
        }

        // Convex counterclockwise cut viewed along -Z. Independent front, back
        // and side vertices keep the broken edges crisp as each fragment tumbles.
        private static Mesh Extrude(Vector2[] path, float thickness, bool separateEdges)
        {
            int n = path.Length;
            var vertices = new Vector3[n * 6];
            var uv = new Vector2[vertices.Length];
            var faces = new int[(n - 2) * 6];
            var sides = new int[n * 6];
            var lift = Vector3.forward * (thickness * .5f);
            for (int i = 0; i < n; i++)
            {
                vertices[i] = (Vector3)path[i] + lift;
                vertices[i + n] = (Vector3)path[i] - lift;
                uv[i] = uv[i + n] = path[i] + Vector2.one * .5f;
                if (i < 2) continue;
                int k = (i - 2) * 6;
                faces[k] = 0; faces[k + 1] = i - 1; faces[k + 2] = i;
                faces[k + 3] = n; faces[k + 4] = n + i; faces[k + 5] = n + i - 1;
            }
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n, start = n * 2 + i * 4, k = i * 6;
                vertices[start] = vertices[i];
                vertices[start + 1] = vertices[n + i];
                vertices[start + 2] = vertices[n + next];
                vertices[start + 3] = vertices[next];
                uv[start] = Vector2.up; uv[start + 1] = Vector2.zero;
                uv[start + 2] = Vector2.right; uv[start + 3] = Vector2.one;
                sides[k] = start; sides[k + 1] = start + 1; sides[k + 2] = start + 2;
                sides[k + 3] = start; sides[k + 4] = start + 2; sides[k + 5] = start + 3;
            }
            var mesh = new Mesh { name = "Cut glass prism", vertices = vertices, uv = uv };
            if (separateEdges)
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(faces, 0);
                mesh.SetTriangles(sides, 1);
            }
            else
            {
                var indices = new int[faces.Length + sides.Length];
                faces.CopyTo(indices, 0);
                sides.CopyTo(indices, faces.Length);
                mesh.triangles = indices;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
