using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    // Edge tools for dimensioned, non-uniformly scaled millwork. These
    // are render meshes only: no primitive, material or collider substitution
    // for the imported CAD models (many of those are also named "Cube").
    internal sealed class Millwork
    {
        private readonly Mesh stock = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        private readonly Dictionary<(Vector3 size, float tool), Mesh> tools = new();
        private readonly Vector3[] source;
        private readonly Vector3[] faceNormals;
        private readonly Vector2[] surface;
        private readonly Vector2[] atlas;
        private readonly ProfileResources owner;

        private Millwork(ProfileResources owner)
        {
            this.owner = owner;
            source = stock.vertices;
            faceNormals = stock.normals;
            surface = stock.uv;
            atlas = stock.uv2;
        }

        internal static void FitOffice(Transform props)
        {
            var tool = new Millwork(props.gameObject.AddComponent<ProfileResources>());
            foreach (var root in props.gameObject.scene.GetRootGameObjects())
            {
                if (root.transform != props && root.name != "Floor1_Architecture" &&
                    root.name != "Floor1_CeilingFixturesGrid" && root.name != "HR_Veronika_SanctuaryArchitecture")
                    continue;
                tool.Finish(root);
            }
        }

        private void Finish(GameObject root)
        {
            var parts = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var filter in parts)
            {
                if (filter.sharedMesh != stock || !filter.TryGetComponent<MeshRenderer>(out var renderer)
                    || !renderer.enabled || renderer.isPartOfStaticBatch) continue;
                string name = filter.name;
                // The distant skyline has no millwork at player scale. Keep
                // its foreground balustrade, not 58 towers of subpixel bevels.
                if (filter.transform.parent && filter.transform.parent.name == "MoscowCity_Skyline"
                    && (name == "OfficeTower" || name == "Podium" || name == "Crown"
                        || name == "Mast" || name == "AviationBeacon")) continue;
                // Keep flush multi-slab floors and backed paper in contact.
                if (name.StartsWith("FloorSlab_", System.StringComparison.Ordinal)
                    || name == "HonedTerrazzoSlab" || name == "GroundHall_Subfloor") continue;
                Vector3 size = filter.transform.lossyScale;
                for (int i = 0; i < 3; i++)
                    size[i] = Mathf.Round(10000f * Mathf.Abs(size[i])) * .0001f;
                float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
                if (min < .003f) continue;
                // Thin brass extrusions, stone panels, glazing and solid timber
                // meet different cutters. Tool sizes are metres in the room.
                float radius = Mathf.Clamp(min * .22f, .001f, .021f);
                if (name.Contains("Wall") || name.Contains("Ceiling") ||
                    name.Contains("Panel") || name.Contains("Glass") || name.Contains("Tile"))
                    radius = Mathf.Min(radius, .0045f);
                else if (name.Contains("Post") || name.Contains("Rail") || name.Contains("Cable") ||
                    name.Contains("Grip") || name.Contains("Blade") || name.Contains("Fin"))
                    radius = Mathf.Min(.028f, min * .42f);
                radius = Mathf.Min(radius, min * .48f);
                var key = (size, radius);
                if (!tools.TryGetValue(key, out var mesh))
                {
                    mesh = Round(size, radius);
                    if (Application.isPlaying) mesh.UploadMeshData(true);
                    tools.Add(key, mesh);
                    if (owner) owner.Own(mesh);
                }
                filter.sharedMesh = mesh;
            }
        }

        private Mesh Round(Vector3 size, float r)
        {
            int steps = r > .015f ? 3 : r > .003f ? 2 : 1;
            int edge = 2 * (steps + 1), stride = edge * edge;
            var p = new Vector3[stride * 6];
            var normals = new Vector3[p.Length];
            var uv = new Vector2[p.Length];
            var uv2 = new Vector2[p.Length];
            var tris = new int[36 * (edge - 1) * (edge - 1)];
            Vector3 half = size * .5f;
            Vector3 inset = half - Vector3.one * r;
            Vector3 reciprocal = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
            int next = 0;
            float Sample(int i, int axis) => i <= steps ? -half[axis] + i * r / steps
                : half[axis] - (edge - 1 - i) * r / steps;
            for (int face = 0; face < 6; ++face)
            {
                int normal = face / 2, a = (normal + 1) % 3, b = (normal + 2) % 3;
                int sign = (face & 1) == 1 ? 1 : -1;
                int start = 0, right = 0, up = 0;
                for (int k = 0; k < source.Length; ++k)
                {
                    if (faceNormals[k][normal] * sign < .99f) continue;
                    if (source[k][a] < 0 && source[k][b] < 0) start = k;
                    if (source[k][a] > 0 && source[k][b] < 0) right = k;
                    if (source[k][a] < 0 && source[k][b] > 0) up = k;
                }
                Vector2 Chart(Vector2[] chart, float u, float v) =>
                    chart[start] + (chart[right] - chart[start]) * u + (chart[up] - chart[start]) * v;
                for (int j = 0; j < edge; ++j)
                for (int i = 0; i < edge; ++i)
                {
                    Vector3 point = Vector3.zero;
                    point[normal] = sign * half[normal];
                    point[a] = Sample(i, a);
                    point[b] = Sample(j, b);
                    var center = Vector3.Min(inset, Vector3.Max(-inset, point));
                    var direction = (point - center).normalized;
                    int index = face * stride + j * edge + i;
                    p[index] = Vector3.Scale(center + direction * r, reciprocal);
                    // Unity transforms normals by the inverse transpose. Undo
                    // that in object space so the round-over remains circular.
                    normals[index] = Vector3.Scale(direction, size).normalized;
                    float u = point[a] / size[a] + .5f, v = point[b] / size[b] + .5f;
                    uv[index] = Chart(surface, u, v);
                    uv2[index] = atlas.Length == source.Length ? Chart(atlas, u, v) : uv[index];
                    if (i == 0 || j == 0) continue;
                    int lo = index - edge - 1;
                    tris[next++] = lo;
                    tris[next++] = sign > 0 ? lo + 1 : lo + edge;
                    tris[next++] = index;
                    tris[next++] = lo;
                    tris[next++] = index;
                    tris[next++] = sign > 0 ? lo + edge : lo + 1;
                }
            }
            var mesh = new Mesh
            {
                name = "Millwork " + size.ToString("F4"),
                vertices = p, normals = normals, uv = uv, uv2 = uv2, triangles = tris
            };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
