using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    internal static class ReportLectern
    {
        internal const string FittedName = "Reader facing report";

        // The lecterns facing the lift are turned 180 degrees in the scene.
        // Rotate the *entire* writing set back toward the reader, including
        // the binding, paper edges and pen, without mirroring the print.
        internal static void Fit(Transform desk, ProfileResources keep, bool shallow)
        {
            if (!desk.TryGetComponent<MeshFilter>(out var filter) || !desk.TryGetComponent<MeshRenderer>(out var surface) ||
                !filter.sharedMesh || !filter.sharedMesh.isReadable) return;
            var mesh = keep.Own(Object.Instantiate(filter.sharedMesh));
            var materials = surface.sharedMaterials;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var visited = new HashSet<int>();
            float page = shallow ? .76f : .91f;
            float offset = shallow ? -.094f : -.035f;
            for (int slot = 0; slot < mesh.subMeshCount; ++slot)
            {
                string finish = materials[slot].name;
                bool ceramic = finish.StartsWith("Warm ceramic powdercoat", System.StringComparison.Ordinal);
                bool graphite = finish.StartsWith("Graphite anodized alloy", System.StringComparison.Ordinal);
                var indices = mesh.GetIndices(slot);
                // The stitched mat has coincident poles on each corner.
                // Discard only zero-area triangles, keeping the UV seams.
                if (finish.StartsWith("Deep forest upholstery", System.StringComparison.Ordinal))
                {
                    var retained = new List<int>(indices.Length);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).sqrMagnitude <= 1e-23f)
                            continue;
                        retained.Add(a); retained.Add(b); retained.Add(c);
                    }
                    if (retained.Count != indices.Length) mesh.SetTriangles(retained, slot, false);
                }
                foreach (int i in indices)
                {
                    if (!visited.Add(i)) continue;
                    var v = vertices[i];
                    var n = normals[i];
                    if (ceramic && v.y < 1.111f)
                    {
                        if (shallow) { v.z = .63f * v.z - .1f; n.z /= .63f; }
                        else v.z -= .083f * Mathf.InverseLerp(.16f, .25f, v.z);
                    }
                    else if (graphite && v.y < .1f)
                    {
                        float scale = shallow ? .61f : .85f;
                        v.z = scale * v.z - (shallow ? .093f : .027f);
                        n.z /= scale;
                    }
                    else if (v.y >= 1.109f)
                    {
                        v.x *= -page;
                        v.z = offset - v.z * page;
                        n.x /= -page;
                        n.z /= -page;
                    }
                    vertices[i] = v;
                    normals[i] = n.normalized;
                }
            }
            mesh.name = FittedName;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            filter.sharedMesh = mesh;
        }
    }
}
