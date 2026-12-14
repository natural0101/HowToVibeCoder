using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // Both office rigs have a thick jacket. In the bind pose the sleeve is
    // almost touching the side panel, so proximity weights cross the air gap.
    // Calibrate a single runtime copy per cut, never the imported mesh.
    internal static class OfficeCoat
    {
        private static VibeCoderManager _room;
        private static Mesh _first, _second;

        internal static void Fit(GameObject model, int rig)
        {
            var room = VibeCoderManager.Instance;
            if (!room) return;
            if (room != _room)
            {
                _room = room;
                _first = _second = null;
            }
            bool bomber = rig == 2;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var source = skin.sharedMesh;
                if (!source || !source.isReadable || source.subMeshCount != 1 ||
                    source.vertexCount != (bomber ? 17494 : 14843) ||
                    source.name != (bomber ? "v2_v3_pure_ready" : "vibecoder_v1_s_ready")) continue;
                var coat = bomber ? _second : _first;
                if (!coat)
                {
                    var keeper = room.GetComponent<ProfileResources>();
                    if (!keeper) keeper = room.gameObject.AddComponent<ProfileResources>();
                    coat = keeper.Own(Object.Instantiate(source));
                    var vertices = coat.vertices;
                    if (bomber) OrientLining(coat, vertices);
                    FitSides(coat, vertices, skin.bones, bomber ? 1.20f : 1.125f);
                    if (bomber) _second = coat;
                    else _first = coat;
                }
                skin.sharedMesh = coat;
                return;
            }
        }

        private static void FitSides(Mesh mesh, Vector3[] points, Transform[] bones, float underarm)
        {
            // In these two bind poses the outer hem stops at 218 mm and
            // the sleeve starts beyond 233 mm until the underarm seam.
            var weights = mesh.boneWeights;
            var arm = new bool[bones.Length];
            for (int i = 0; i < bones.Length; ++i)
                arm[i] = bones[i] && (bones[i].name.StartsWith("upperarm_") || bones[i].name.StartsWith("lowerarm_"));

            for (int i = 0; i < points.Length; ++i)
            {
                var p = points[i];
                float side = Mathf.Abs(p.x);
                if (side > .225f || p.y < .84f || p.y > underarm + .065f) continue;
                float mix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(underarm - .028f, underarm + .065f, p.y));
                var w = weights[i];
                if (arm[w.boneIndex0]) w.weight0 *= mix;
                if (arm[w.boneIndex1]) w.weight1 *= mix;
                if (arm[w.boneIndex2]) w.weight2 *= mix;
                if (arm[w.boneIndex3]) w.weight3 *= mix;
                float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                if (total < .001f || total > .99999f) continue;
                w.weight0 /= total;
                w.weight1 /= total;
                w.weight2 /= total;
                w.weight3 /= total;
                // Keep descending order for quality levels with fewer influences.
                Order(ref w);
                weights[i] = w;
            }
            mesh.boneWeights = weights;
        }

        private static void Order(ref BoneWeight w)
        {
            for (int i = 0; i < 3; ++i)
            {
                if (w.weight0 < w.weight1)
                {
                    (w.weight0, w.weight1) = (w.weight1, w.weight0);
                    (w.boneIndex0, w.boneIndex1) = (w.boneIndex1, w.boneIndex0);
                }
                if (w.weight1 < w.weight2)
                {
                    (w.weight1, w.weight2) = (w.weight2, w.weight1);
                    (w.boneIndex1, w.boneIndex2) = (w.boneIndex2, w.boneIndex1);
                }
                if (w.weight2 < w.weight3)
                {
                    (w.weight2, w.weight3) = (w.weight3, w.weight2);
                    (w.boneIndex2, w.boneIndex3) = (w.boneIndex3, w.boneIndex2);
                }
            }
        }

        // The second coat's inner back panel was exported facing the
        // same way as the outer panel. Match seams by bind position only
        // for traversal: hard normals and separate UV indices must survive.
        private static void OrientLining(Mesh mesh, Vector3[] points)
        {
            int[] indices = mesh.triangles;
            var ids = new Dictionary<Vector3, int>(points.Length);
            var position = new int[points.Length];
            for (int i = 0; i < points.Length; ++i)
            {
                if (!ids.TryGetValue(points[i], out int id)) ids.Add(points[i], id = ids.Count);
                position[i] = id;
            }
            var edges = new Dictionary<(int, int), int>(indices.Length / 2);
            var links = new int[indices.Length];
            for (int i = 0; i < indices.Length; ++i)
            {
                int a = position[indices[i]];
                int b = position[indices[i % 3 == 2 ? i - 2 : i + 1]];
                var edge = a < b ? (a, b) : (b, a);
                if (!edges.TryGetValue(edge, out int other))
                {
                    edges.Add(edge, i);
                    continue;
                }
                if (links[other] != 0) return;
                int parity = position[indices[other]] == a ? -1 : 1;
                links[i] = parity * (other / 3 + 1);
                links[other] = parity * (i / 3 + 1);
            }

            var signs = new int[indices.Length / 3];
            var queue = new Queue<int>();
            signs[0] = 1;
            queue.Enqueue(0);
            while (queue.Count > 0)
            {
                int face = queue.Dequeue();
                for (int k = face * 3; k < face * 3 + 3; ++k)
                {
                    int link = links[k];
                    if (link == 0) continue; // Open neckline.
                    int next = Mathf.Abs(link) - 1;
                    int sign = link < 0 ? -signs[face] : signs[face];
                    if (signs[next] == -sign) return;
                    if (signs[next] == sign) continue;
                    signs[next] = sign;
                    queue.Enqueue(next);
                }
            }

            // Only reverse a separately indexed lining. If a replacement
            // asset shares normals across this seam it needs a different fit.
            var normalSign = new int[points.Length];
            int flips = 0;
            for (int i = 0; i < indices.Length; ++i)
            {
                int sign = signs[i / 3], index = indices[i];
                if (sign == 0 || normalSign[index] == -sign) return;
                normalSign[index] = sign;
                if (sign < 0 && i % 3 == 0)
                {
                    (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                    ++flips;
                }
            }
            if (flips == 0 || flips * 6 >= indices.Length) return;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            for (int i = 0; i < normalSign.Length; ++i)
            {
                if (normalSign[i] >= 0) continue;
                normals[i] = -normals[i];
                if (tangents.Length > 0) tangents[i].w *= -1f;
            }
            mesh.normals = normals;
            if (tangents.Length > 0) mesh.tangents = tangents;
            mesh.SetTriangles(indices, 0, false);
        }
    }
}
