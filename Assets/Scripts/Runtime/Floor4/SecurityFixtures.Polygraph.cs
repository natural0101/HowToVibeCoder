using HowToVibeCoder.Core;
using UnityEngine;
using System.Collections.Generic;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        // Only the visible copy changes. Keep the table, its collider,
        // station and material slot order intact, including the live lens.
        private Mesh Resurface(Mesh original, Material[] slots, bool instrument)
        {
            var mesh = keep.Own(Object.Instantiate(original));
            mesh.name = instrument ? "Audit copy polygraph" : "Audit copy case trays";
            var v = mesh.vertices;
            var normals = mesh.normals;
            var visited = new HashSet<int>();
            for (int slot = 0; slot < mesh.subMeshCount; ++slot)
            {
                bool FinishIs(string label) => slots[slot].name.StartsWith(label, System.StringComparison.Ordinal);
                bool rubber = FinishIs("Soft touch black");
                bool pad = FinishIs("Deep forest upholstery");
                bool tag = FinishIs("Warm key legends");
                bool engraving = FinishIs("Graphite anodized alloy");
                bool seal = FinishIs("Oxblood archive binding");
                var indices = mesh.GetIndices(slot);
                // Old leads are separate islands in the rubber slot. On the
                // evidence tables, remove just the smaller overlapping mat.
                bool Remove(Vector3 a) => instrument
                    ? rubber && a.y > .795f && (a.z > .165f || a.x < -.60f)
                    : pad && Mathf.Abs(a.x) < .642f;
                var retained = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = v[indices[i]];
                    var b = v[indices[i + 1]];
                    var c = v[indices[i + 2]];
                    if (Remove(a) && Remove(b) && Remove(c)) continue;
                    // Some original fillet poles have coincident vertices.
                    if (Vector3.Cross(b - a, c - a).sqrMagnitude <= 1e-23f) continue;
                    retained.Add(indices[i]);
                    retained.Add(indices[i + 1]);
                    retained.Add(indices[i + 2]);
                }
                if (retained.Count != indices.Length) mesh.SetTriangles(retained, slot, false);
                foreach (int i in indices)
                {
                    if (!visited.Add(i)) continue;
                    if (instrument)
                    {
                        if (rubber && v[i].x > .706f) v[i].x -= .0073f;
                        if (pad && v[i].y < .804f)
                        {
                            v[i].y = .795f + (v[i].y - .7955f) * (7.5f / 7f);
                            normals[i].y *= 7f / 7.5f;
                        }
                    }
                    else if (pad)
                    {
                        v[i].y = .795f + (v[i].y - .799f) * (15f / 8f);
                        normals[i].y *= 8f / 15f;
                    }
                    else if (tag || engraving && v[i].y > .98f) v[i].y -= .0015f;
                    else if (seal) v[i].y -= .003f;
                    normals[i].Normalize();
                }
            }
            mesh.vertices = v;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private void Polygraph()
        {
            var test = new ArchitecturalProfiles();
            var tray = new ArchitecturalProfiles();
            var rubber = Finish("Rubber sheathing", 27, 35, 38, .08f, .34f);

            // Thin heel under the electronics and a cradle for the wrist rest.
            test.Panel(rubber, new(.4f, .796f, -.07f), new(.582f, .356f, .0026f), .027f, .001f, Flat);
            test.Panel(rubber, new(-.49f, .7997f, -.18f), new(.246f, .066f, .010f), .023f, .003f, Flat);
            test.Panel(rubber, new(-.49f, .8035f, -.129f), new(.246f, .041f, .0026f), .017f, .001f, Flat);
            test.Panel(nickel, new(.1891f, .9736f, -.0448f), new(.018f, .005f, .0021f), .002f, .0005f);

            // Straight plugs, two controlled bends, then a short approach
            // over the pad. The outer channels take the longer path.
            for (int i = 0; i < 4; ++i)
            {
                float x = .25f + .12f * i, u = -.27f - .05f * i, z = .29f + .015f * i;
                test.Rod(rubber, new(x, .855f, .138f), new(x, .855f, .142f), .011f, .001f);
                test.Rod(rubber, new(x, .855f, .177f), new(x, .855f, .191f), .006f);
                test.Rod(nickel, new(u, .818f, .193f), new(u, .818f, .212f), .0065f);
                test.Rod(rubber, new(u, .818f, .211f), new(u, .818f, .224f), .0056f);
                var path = new List<Vector3>(40) { new(x, .855f, .186f) };
                void Turn(Vector3 a, Vector3 b, Vector3 c)
                {
                    for (int n = 0; n <= 6; n++)
                    {
                        float t = n / 6f, k = 1 - t;
                        path.Add(k * k * a + 2 * t * k * b + t * t * c);
                    }
                }
                Turn(new(x, .855f, .193f), new(x, .855f, .216f), new(x, .826f, .239f));
                Turn(new(x, .821f, .243f), new(x, .799f, .261f), new(x, .799f, z - .016f));
                Turn(new(x, .799f, z - .014f), new(x, .799f, z), new(x - .014f, .799f, z));
                Turn(new(u + .014f, .799f, z), new(u, .799f, z), new(u, .801f, z - .014f));
                Turn(new(u, .808f, .266f), new(u, .818f, .244f), new(u, .818f, .227f));
                path.Add(new(u, .818f, .219f));
                test.Rail(rubber, path.ToArray(), Vector3.zero, .004f, 12);
            }

            var hose = new Vector3[26];
            for (int i = 0; i < hose.Length; ++i)
            {
                float t = i / 25f, k = 1 - t;
                hose[i] = k * k * k * new Vector3(-.616f, .818f, -.173f)
                    + 3f * k * k * t * new Vector3(-.795f, .812f, -.181f)
                    + 3f * k * t * t * new Vector3(-.82f, .813f, .117f)
                    + t * t * t * new Vector3(-.52f, .818f, .117f);
            }
            test.Rail(rubber, hose, Vector3.zero, .005f, 12);
            test.Rod(nickel, new(-.504f, .818f, .117f), new(-.525f, .818f, .117f), .007f);

            // Each pull returns to two ferrules on the case, not to the
            // moving lid. The seals and engraved bars sit on the lid itself.
            foreach (float x in new[] { -.47f, 0, .47f })
                foreach (float dx in new[] { -.065f, .065f })
                    tray.Rod(nickel, new(x + dx, .879f, .149f), new(x + dx, .879f, .167f), .011f);
            var attach = Fitting(test, "Test leads and supports");
            var grips = Fitting(tray, "Case fittings");
            Mesh station = null, cases = null;
            foreach (Transform item in props)
            {
                if (item.name is not ("f4_polygraph" or "f4_evidence_bench") ||
                    !item.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                    !filter.sharedMesh.isReadable || !item.TryGetComponent<MeshRenderer>(out var surface)) continue;
                if (item.name == "f4_polygraph")
                {
                    if (!station) station = Resurface(filter.sharedMesh, surface.sharedMaterials, true);
                    filter.sharedMesh = station;
                    attach(item);
                }
                else
                {
                    if (!cases) cases = Resurface(filter.sharedMesh, surface.sharedMaterials, false);
                    filter.sharedMesh = cases;
                    grips(item);
                }
            }
        }
    }
}
