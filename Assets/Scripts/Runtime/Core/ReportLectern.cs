using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    internal static class ReportLectern
    {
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
                foreach (int i in mesh.GetIndices(slot))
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
            mesh.name = "Reader facing report";
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            filter.sharedMesh = mesh;
        }
    }
}
