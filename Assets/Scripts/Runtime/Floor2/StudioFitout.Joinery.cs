using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private Transform Room(string path) =>
            roots.TryGetValue("Floor2_ArchitecturalOverhaul", out var floor) ? floor.Find(path) : null;

        // Only edit a per-instance copy. Retain the UVs, hard edges and
        // collider, including any sibling proxy bound by the scene installer.
        private void Refit(Transform item, System.Func<Vector3, Vector3> form, bool turn = false,
            System.Func<Vector3, Vector3> fringe = null, System.Action<Mesh, Vector3[]> beforeMount = null)
        {
            if (!item || !item.TryGetComponent<MeshFilter>(out var filter) ||
                !filter.sharedMesh || !filter.sharedMesh.isReadable ||
                !item.TryGetComponent<MeshRenderer>(out var surface) || surface.isPartOfStaticBatch) return;
            var mesh = keep.Own(Object.Instantiate(filter.sharedMesh));
            mesh.name = item.name + " mounted";
            var points = mesh.vertices;
            beforeMount?.Invoke(mesh, points);
            for (int i = 0; i < points.Length; ++i) points[i] = form(points[i]);
            if (fringe != null)
            {
                // Three textile slots, each with a separate imported vertex
                // stream. Don't displace the slatted fascia or the brass pulls.
                var touched = new bool[points.Length];
                for (int slot = 4; slot <= 6 && slot < mesh.subMeshCount; ++slot)
                    foreach (var vertex in mesh.GetTriangles(slot))
                    {
                        if (touched[vertex]) continue;
                        touched[vertex] = true;
                        points[vertex] = fringe(points[vertex]);
                    }
            }
            mesh.vertices = points;
            if (turn)
            {
                var normals = mesh.normals;
                for (int i = 0; i < normals.Length; ++i)
                {
                    normals[i].x *= -1;
                    normals[i].z *= -1;
                }
                mesh.normals = normals;
                var tangents = mesh.tangents;
                for (int i = 0; i < tangents.Length; ++i)
                {
                    tangents[i].x *= -1;
                    tangents[i].z *= -1;
                }
                mesh.tangents = tangents;
            }
            CleanBevels(mesh, points);
            filter.sharedMesh = mesh;
        }

        internal static void CleanBevels(Mesh mesh, Vector3[] points)
        {
            var shading = mesh.normals;
            // Imported bevels can have coincident vertices at the poles.
            for (int pass = 0; pass < mesh.subMeshCount; ++pass)
            {
                var indices = mesh.GetTriangles(pass);
                int used = 0;
                bool reversed = false;
                for (int j = 0; j < indices.Length; j += 3)
                {
                    var a = points[indices[j]];
                    var b = points[indices[j + 1]];
                    var c = points[indices[j + 2]];
                    // Some CAD fillets also have seams offset by one ULP
                    // (about 60 nm); these needles can reverse their winding.
                    var face = Vector3.Cross(b - a, c - a);
                    if ((b - a).sqrMagnitude < 2.5e-13f || (c - b).sqrMagnitude < 2.5e-13f ||
                        (a - c).sqrMagnitude < 2.5e-13f || face.sqrMagnitude <= 1e-23f) continue;
                    // Reconcile inside-out upholstery seams with the imported
                    // smooth normal field. Never recalculate the whole chair.
                    if (shading.Length == points.Length &&
                        Vector3.Dot(face, shading[indices[j]] + shading[indices[j + 1]] + shading[indices[j + 2]]) < 0)
                    {
                        (indices[j + 1], indices[j + 2]) = (indices[j + 2], indices[j + 1]);
                        reversed = true;
                    }
                    indices[used++] = indices[j];
                    indices[used++] = indices[j + 1];
                    indices[used++] = indices[j + 2];
                }
                if (reversed || used != indices.Length) mesh.SetTriangles(indices, 0, used, pass, false);
            }
            mesh.RecalculateBounds();
        }

        // Move the entire shoe, tapering the adjustment along the straight
        // riser so that neither bevel radius nor seat height is affected.
        private void Glides(Transform item, float dy, float foot = .04f, float fixedAt = .12f)
        {
            Refit(item, v => {
                v.y += dy * (1 - Mathf.InverseLerp(foot, fixedAt, v.y));
                return v;
            });
        }

        private void ReverseFace(Transform item, System.Action<Mesh, Vector3[]> beforeMount = null)
        {
            if (!item || !item.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var twice = filter.sharedMesh.bounds.center * 2;
            Refit(item, v => new Vector3(twice.x - v.x, v.y, twice.z - v.z), true, beforeMount: beforeMount);
        }
    }
}
