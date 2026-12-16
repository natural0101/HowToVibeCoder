using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Core
{
    // Dimensioned profiles in metres, combined by finish for each stationary
    // assembly. Moving parts get a separate assembly in their own local frame.
    internal sealed class ArchitecturalProfiles
    {
        private readonly List<Vector3> p = new();
        private readonly List<Vector3> normals = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Material> finishes = new();
        private readonly List<List<int>> groups = new();
        private List<int> indices;

        private void Finish(Material material)
        {
            int i = finishes.IndexOf(material);
            if (i < 0)
            {
                i = finishes.Count;
                finishes.Add(material);
                groups.Add(new List<int>());
            }
            indices = groups[i];
        }

        private int Point(Vector3 v, Vector3 n, float u, float t)
        {
            p.Add(v);
            normals.Add(n);
            uv.Add(new Vector2(u, t));
            return p.Count - 1;
        }

        private void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        private void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        // Rounded rectangular section with an independent quarter-round edge.
        // Front/back are planar with no fan-shaped smoothing across the faces.
        public void Panel(Material mat, Vector3 at, Vector3 size, float radius, float bead,
            Quaternion rotation = default, int corners = 5, int steps = 3)
        {
            Finish(mat);
            if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
            float w = size.x * .5f, h = size.y * .5f, d = size.z * .5f;
            float r = Mathf.Min(radius, .998f * Mathf.Min(w, h));
            float b = Mathf.Min(bead, .98f * Mathf.Min(r, d));
            int count = 4 * (corners + 1);
            int start = p.Count;
            float across = 0f;
            Vector3 prev = default;
            for (int i = 0; i <= count; i++)
            {
                int k = i % count, corner = k / (corners + 1);
                float phi = (corner + k % (corners + 1) / (float)corners) * (Mathf.PI / 2);
                var dir = new Vector3(Mathf.Cos(phi), Mathf.Sin(phi), 0);
                var c = new Vector3((corner == 1 || corner == 2 ? -1 : 1) * (w - r),
                    (corner < 2 ? 1 : -1) * (h - r), 0);
                Vector3 edge = c + r * dir;
                if (i > 0) across += (edge - prev).magnitude;
                prev = edge;
                for (int j = 0; j <= steps * 2 + 1; j++)
                {
                    bool back = j <= steps;
                    float a = (back ? j - steps : j - steps - 1) * (Mathf.PI * .5f / steps);
                    float nz = Mathf.Sin(a);
                    Vector3 n = dir * Mathf.Cos(a) + Vector3.forward * nz;
                    Vector3 v = c + dir * (r - b) + Vector3.forward * ((back ? -1 : 1) * (d - b)) + b * n;
                    int id = Point(at + rotation * v, rotation * n, across, v.z + d);
                    int stride = steps * 2 + 2;
                    if (i > 0 && j > 0) Quad(id - stride - 1, id - 1, id, id - stride);
                }
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 n = rotation * Vector3.forward * sign;
                int mid = Point(at + n * d, n, w, h);
                int offset = start + (sign > 0 ? 2 * steps + 1 : 0);
                for (int i = 0; i < count; ++i)
                {
                    Vector3 v = p[offset + i * (2 * steps + 2)];
                    Vector3 local = Quaternion.Inverse(rotation) * (v - at);
                    int id = Point(v, n, local.x + w, local.y + h);
                    if (i > 0) Triangle(mid, sign > 0 ? id - 1 : id, sign > 0 ? id : id - 1);
                }
                Triangle(mid, mid + (sign > 0 ? count : 1), mid + (sign > 0 ? 1 : count));
            }
        }

        // Successive XY sections of a moulded housing or upholstered pad.
        // Radii and section sizes are independent; the normal is taken from
        // the actual meridian at each azimuth, not a smoothed box normal.
        public void Shell(Material mat, Vector3 at, Quaternion rotation,
            params (float z, float w, float h, float radius)[] rings)
        {
            Finish(mat);
            const int corners = 9, stride = (corners + 1) * 4 + 1;
            int first = p.Count;
            for (int j = 0; j < rings.Length; ++j)
            {
                var section = rings[j];
                float u = 0f;
                Vector3 old = default;
                for (int k = 0; k < stride; ++k)
                {
                    int s = k % (stride - 1), corner = s / (corners + 1);
                    float phi = (corner + s % (corners + 1) / (float)corners) * Mathf.PI * .5f;
                    Vector3 n = new Vector3(Mathf.Cos(phi), Mathf.Sin(phi), 0);
                    Vector3 Vertex(int index)
                    {
                        var ring = rings[index];
                        float x = (corner == 1 || corner == 2 ? -1 : 1) * (.5f * ring.w - ring.radius);
                        float y = (corner < 2 ? 1 : -1) * (.5f * ring.h - ring.radius);
                        return new Vector3(x, y, ring.z) + ring.radius * n;
                    }
                    Vector3 v = Vertex(j);
                    Vector3 normal = j == 0 ? Vector3.back : Vector3.forward;
                    if (j != 0 && j + 1 != rings.Length)
                    {
                        Vector3 meridian = (v - Vertex(j - 1)).normalized + (Vertex(j + 1) - v).normalized;
                        normal = Vector3.Cross(Vector3.Cross(Vector3.forward, n), meridian).normalized;
                    }
                    if (k > 0) u += (v - old).magnitude;
                    old = v;
                    int id = Point(at + rotation * v, rotation * normal, u, section.z);
                    if (k > 0 && j > 0) Quad(id - stride - 1, id - stride, id, id - 1);
                }
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int index = sign == 1 ? rings.Length - 1 : 0;
                var section = rings[index];
                Vector3 normal = rotation * Vector3.forward * sign;
                int mid = Point(at + rotation * Vector3.forward * section.z, normal, 0, 0);
                for (int k = 0; k < stride; ++k)
                {
                    var v = p[first + index * stride + k];
                    Vector3 local = Quaternion.Inverse(rotation) * (v - at);
                    int id = Point(v, normal, local.x, local.y);
                    if (k > 0) Triangle(mid, sign == 1 ? id - 1 : id, sign == 1 ? id : id - 1);
                }
            }
        }

        // Turned component. Staves and end caps meet on a rolled lip,
        // with radial UV on caps and a continuous wrap on the stem.
        public void Rod(Material mat, Vector3 from, Vector3 to, float radius, float lip = .002f,
            int sides = 16, int steps = 2)
        {
            Finish(mat);
            Vector3 axis = to - from;
            float length = axis.magnitude;
            if (length < .0001f) return;
            Vector3 y = axis / length;
            Vector3 x = Vector3.Cross(y, Mathf.Abs(y.z) > .9f ? Vector3.right : Vector3.forward).normalized;
            Vector3 z = Vector3.Cross(x, y);
            float b = Mathf.Min(lip, Mathf.Min(radius * .98f, length * .49f));
            int stride = 2 * steps + 2;
            int bot = Point(from, -y, radius, radius), top = Point(to, y, radius, radius);
            for (int i = 0; i <= sides; ++i)
            {
                float a = Mathf.PI * 2f * (i % sides) / sides;
                Vector3 dir = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                for (int j = 0; j < stride; ++j)
                {
                    bool low = j <= steps;
                    float angle = (low ? j - steps : j - steps - 1) * (Mathf.PI * .5f / steps);
                    Vector3 normal = dir * Mathf.Cos(angle) + y * Mathf.Sin(angle);
                    float level = low ? b : length - b;
                    Vector3 v = from + y * level + dir * (radius - b) + normal * b;
                    int id = Point(v, normal, Mathf.PI * 2 * i * radius / sides, level + Mathf.Sin(angle) * b);
                    if (j > 0 && i > 0) Quad(id - stride - 3, id - stride - 2, id, id - 1);
                }
                float u = radius + (radius - b) * Mathf.Cos(a), t = radius + (radius - b) * Mathf.Sin(a);
                int bottom = Point(from + dir * (radius - b), -y, u, t);
                int upper = Point(to + dir * (radius - b), y, u, t);
                if (i > 0)
                {
                    Triangle(bot, bottom - stride - 2, bottom);
                    Triangle(top, upper, upper - stride - 2);
                }
            }
        }

        // Surface of a fabric drop or profiled wall. Path is read left to right
        // looking along -Z. Derivative normals keep the pleats continuous.
        public void Drape(Material mat, Vector3[] hem, Vector3[] cornice)
        {
            Finish(mat);
            float width = 0;
            for (int i = 0; i < hem.Length; ++i)
            {
                if (i > 0) width += Vector3.Distance(hem[i], hem[i - 1]);
                int next = Mathf.Min(i + 1, hem.Length - 1), last = Mathf.Max(i - 1, 0);
                Vector3 up = cornice[i] - hem[i];
                Point(hem[i], Vector3.Cross(hem[next] - hem[last], up).normalized, width, 0);
                int id = Point(cornice[i], Vector3.Cross(cornice[next] - cornice[last], up).normalized, width, up.magnitude);
                if (i > 0) Quad(id - 3, id - 1, id, id - 2);
            }
        }

        // Sweep a closed, round profile. Rails run in a plane, with an
        // explicit frame axis so that a vertical return has no singularity.
        public void Rail(Material mat, Vector3[] path, Vector3 axis, float radius, int sides = 16)
        {
            Finish(mat);
            int start = p.Count;
            float length = 0;
            int last = path.Length - 1;
            bool loop = last > 2 && path[0] == path[last];
            // Open leads may bend out of plane. A zero axis selects a
            // transported section; planar rails retain their fixed normal.
            bool spatial = axis == Vector3.zero;
            Vector3 previousTangent = default;
            for (int i = 0; i < path.Length; ++i)
            {
                if (i > 0) length += (path[i] - path[i - 1]).magnitude;
                Vector3 a = i > 0 ? (path[i] - path[i - 1]).normalized : Vector3.zero;
                Vector3 b = i + 1 < path.Length ? (path[i + 1] - path[i]).normalized : Vector3.zero;
                if (loop && i == 0) a = (path[last] - path[last - 1]).normalized;
                if (loop && i == last) b = (path[1] - path[0]).normalized;
                Vector3 tangent = (a + b).normalized;
                if (spatial)
                {
                    if (i == 0)
                    {
                        Vector3 reference = Mathf.Abs(tangent.y) > .9f ? Vector3.right : Vector3.up;
                        axis = Vector3.Cross(reference, tangent).normalized;
                    }
                    else axis = Quaternion.FromToRotation(previousTangent, tangent) * axis;
                    previousTangent = tangent;
                }
                Vector3 cross = Vector3.Cross(tangent, axis);
                for (int s = 0; s <= sides; ++s)
                {
                    float phi = 2 * Mathf.PI * (s % sides) / sides;
                    Vector3 n = axis * Mathf.Cos(phi) + cross * Mathf.Sin(phi);
                    int id = Point(path[i] + radius * n, n, s * (2 * Mathf.PI * radius / sides), length);
                    if (i > 0 && s > 0) Quad(id - sides - 2, id - sides - 1, id, id - 1);
                }
            }
            if (loop) return;
            Cap(start, path[0], (path[0] - path[1]).normalized, true);
            Cap(start + (sides + 1) * last, path[last], (path[last] - path[last - 1]).normalized, false);
            void Cap(int first, Vector3 center, Vector3 normal, bool reverse)
            {
                int mid = Point(center, normal, 0, 0);
                for (int i = 0; i <= sides; ++i)
                {
                    float a = 2 * Mathf.PI * (i % sides) / sides;
                    int v = Point(p[first + i], normal, radius * Mathf.Cos(a), radius * Mathf.Sin(a));
                    if (i > 0) Triangle(mid, reverse ? v : v - 1, reverse ? v - 1 : v);
                }
            }
        }

        // Curved walls use concentric offsets of a common plan, not intersecting
        // boxes. Arc length drives the grain continuously around the corner.
        public void Band(Material mat, List<(Vector3 center, Vector3 outside)> path,
            float bottom, float top, float inside, float outside, float fillet,
            Quaternion rotation = default, Vector3 origin = default)
        {
            Finish(mat);
            if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
            float b = Mathf.Min(fillet, .49f * Mathf.Min(top - bottom, outside - inside));
            const int steps = 3, stride = (steps + 1) * 4 + 1;
            int first = p.Count;
            float distance = 0;
            for (int i = 0; i < path.Count; ++i)
            {
                if (i > 0) distance += Vector3.Distance(path[i].center, path[i - 1].center);
                float height = 0;
                for (int j = 0; j < stride; ++j)
                {
                    int k = j % (stride - 1), corner = k / (steps + 1);
                    float angle = (corner + k % (steps + 1) / (float)steps) * Mathf.PI * .5f;
                    Vector3 n = path[i].outside * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
                    float x = corner == 0 || corner == 3 ? outside - b : inside + b;
                    float y = corner < 2 ? top - b : bottom + b;
                    Vector3 v = path[i].center + path[i].outside * x + Vector3.up * y + n * b;
                    v = origin + rotation * v;
                    if (j > 0) height += Vector3.Distance(p[p.Count - 1], v);
                    int id = Point(v, rotation * n, distance, height);
                    if (i > 0 && j > 0) Quad(id - stride - 1, id - stride, id, id - 1);
                }
            }
            if (path[0].center == path[path.Count - 1].center &&
                path[0].outside == path[path.Count - 1].outside) return;
            Close(0, -1);
            Close(path.Count - 1, 1);
            void Close(int index, int sign)
            {
                var station = path[index];
                var normal = Vector3.Cross(station.outside, Vector3.up) * sign;
                Vector3 center = station.center + Vector3.up * ((top + bottom) * .5f)
                    + station.outside * ((outside + inside) * .5f);
                center = origin + rotation * center;
                normal = rotation * normal;
                int mid = Point(center, normal, 0, 0);
                for (int j = 0; j < stride; ++j)
                {
                    var v = p[first + index * stride + j];
                    int id = Point(v, normal, Vector3.Dot(v - center, rotation * station.outside),
                        Vector3.Dot(v - center, rotation * Vector3.up));
                    if (j > 0) Triangle(mid, sign > 0 ? id - 1 : id, sign > 0 ? id : id - 1);
                }
            }
        }

        // Rounded overdoor, developed from the clear opening. Multiple
        // stepped sections can share the same reveal without mitre seams.
        public void Arch(Material mat, Vector3 sill, float width, float height, float radius,
            float inside, float outside, float front, float back, float bead, Quaternion turn = default)
        {
            if (turn.Equals(default(Quaternion))) turn = Quaternion.identity;
            var curve = new List<(Vector3 center, Vector3 outside)>(28)
            {
                (new Vector3(-width * .5f, 0, 0), Vector3.left)
            };
            for (int side = -1; side <= 1; side += 2)
            {
                var head = new Vector3(side * (width * .5f - radius), 0, radius - height);
                for (int j = 0; j <= 12; ++j)
                {
                    float a = (side < 0 ? 180 : 270) + 7.5f * j;
                    var n = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad));
                    curve.Add((head + n * radius, n));
                }
            }
            curve.Add((new Vector3(width * .5f, 0, 0), Vector3.right));
            Band(mat, curve, front, back, inside, outside, bead, turn * Quaternion.Euler(90, 0, 0), sill);
        }

        public Mesh CreateMesh(string label)
        {
            Mesh mesh = new Mesh { name = label };
            if (p.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(p);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = groups.Count;
            for (int i = 0; i < groups.Count; ++i) mesh.SetTriangles(groups[i], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        public Mesh CreateMesh(string label, out Material[] materials)
        {
            materials = finishes.ToArray();
            return CreateMesh(label);
        }

        public GameObject Install(Transform parent, string label, bool shadows = true, bool renderOnly = false)
        {
            var mesh = CreateMesh(label);
            // Opt in only at the final use of decorative trims. Some moving
            // assemblies (e.g. hoist shoes) need the vertices for contacts.
            if (renderOnly && Application.isPlaying) mesh.UploadMeshData(true);
            var root = new GameObject(label);
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = finishes.ToArray();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            root.AddComponent<ProfileResources>().Own(mesh);
            return root;
        }
    }
}
