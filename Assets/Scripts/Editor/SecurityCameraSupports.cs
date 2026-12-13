#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Editor
{
    internal static class SecurityCameraSupports
    {
        internal static void Apply(Transform architecture)
        {
            const string batchName = "SecurityCameraSupports";
            if (Application.isPlaying || !architecture || architecture.name != "Floor4_Architecture")
                throw new InvalidOperationException("Expected the Floor 4 architecture in edit mode.");

            var cameras = architecture.Cast<Transform>().Where(t => t.name == "f4_security_camera").ToArray();
            if (cameras.Length != 12 || cameras.Any(c => (c.lossyScale - Vector3.one).sqrMagnitude > .00001f))
                throw new InvalidOperationException("Expected twelve full-scale security cameras.");
            var finishes = cameras[0].GetComponentInChildren<MeshRenderer>().sharedMaterials;
            var titanium = finishes.Single(m => m && m.name == "Brushed titanium");
            var graphite = finishes.Single(m => m && m.name == "Gunmetal anodized");

            // Keep each camera directly under architecture: the live tally controller walks its children.
            Transform MountAt(Vector3 original, Vector3 installed, float yaw)
            {
                var camera = cameras.Single(c => (c.position - original).sqrMagnitude < .00001f ||
                                                 (c.position - installed).sqrMagnitude < .00001f);
                camera.SetPositionAndRotation(installed, Quaternion.Euler(0, yaw, 0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                return camera;
            }

            // The rear doors travel out to |x|=3.33; the balcony walking surface is at y=3.20.
            // Leave both the sliding track and the Warden's entrance shot clear.
            MountAt(new Vector3(0, 4.1f, -21), new Vector3(-4.6f, 5.76f, -20.8f), 35);
            // The interview suite and records room have separate suspended ceilings.
            // Keep the cameras in the rooms, not hidden in the plenum over their tiles.
            var interview = MountAt(new Vector3(-18, 4.1f, -8), new Vector3(-20.95f, 2.76f, -8.77f), 25);
            var records = MountAt(new Vector3(18, 4.1f, -8), new Vector3(17.55f, 2.86f, -8.95f), -20);
            var portal = architecture.Cast<Transform>().Single(t =>
                t.name == "f4_portal_rib" && Mathf.Abs(t.position.z + 8f) < .001f);
            var onPortal = MountAt(new Vector3(0, 4.1f, -8), portal.position + new Vector3(0, 4.22f, -.36f), 180);

            // One scene-local mesh, two CAD finishes. The turned profiles have smooth circumferences,
            // separate normals at the shoulders, and open ends only where they seat against the CAD.
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new[] { new List<int>(), new List<int>() };
            const int metal = 0, seal = 1, segments = 16;
            void Turn(Vector3 origin, Vector3 axis, params (float height, float radius, int finish)[] profile)
            {
                var rotation = Quaternion.FromToRotation(Vector3.up, axis);
                for (int band = 1; band < profile.Length; band++)
                {
                    var a = profile[band - 1];
                    var b = profile[band];
                    var triangles = indices[b.finish];
                    int first = vertices.Count;
                    for (int i = 0; i < segments; i++)
                    {
                        float angle = 2 * Mathf.PI * i / segments;
                        var radial = rotation * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        var normal = radial * (b.height - a.height) - axis * (b.radius - a.radius);
                        var localNormal = architecture.InverseTransformDirection(normal.normalized);
                        vertices.Add(architecture.InverseTransformPoint(origin + axis * a.height + radial * a.radius));
                        vertices.Add(architecture.InverseTransformPoint(origin + axis * b.height + radial * b.radius));
                        normals.Add(localNormal);
                        normals.Add(localNormal);
                        int j = first + i * 2, next = first + (i + 1) % segments * 2;
                        triangles.Add(j); triangles.Add(j + 1); triangles.Add(next + 1);
                        triangles.Add(j); triangles.Add(next + 1); triangles.Add(next);
                    }
                }
            }

            var tiles = architecture.Cast<Transform>().Where(t =>
                t.name == "f2_ceiling_plain" || t.name == "f4_service_ceiling").ToArray();
            foreach (var camera in cameras)
            {
                if (camera == onPortal)
                {
                    // The rear of the 80 mm arm seats on a short adapter, clear of the opal strip.
                    var heel = camera.TransformPoint(0, .12f, -.15f);
                    Turn(heel, -camera.forward, (0, .031f, metal), (.024f, .031f, metal),
                        (.030f, .038f, metal), (.036f, .038f, seal), (.036f, .055f, metal),
                        (.041f, .060f, metal), (.055f, .060f, metal), (.060f, .060f, seal));
                    continue;
                }

                // The service bay is also a 120 mm slab. Its HVAC grille is *not* the soffit.
                var foot = camera.TransformPoint(0, .16f, -.10f);
                var slab = tiles.Where(t => t.position.y > foot.y && Mathf.Abs(t.position.x - foot.x) < 2 &&
                                            Mathf.Abs(t.position.z - foot.z) < 2)
                    .OrderBy(t => t.position.y).First();
                float h = slab.position.y - .06f - foot.y;
                bool lowBay = camera == interview || camera == records;
                if (lowBay ? Mathf.Abs(h - .37f) > .001f : h < 1 || h > 3) throw new InvalidOperationException("Unexpected camera drop at " + foot);
                Turn(foot, Vector3.up, (0, .031f, metal), (.011f, .031f, seal),
                    (.011f, .037f, metal), (.038f, .037f, metal), (.044f, .031f, metal),
                    (.071f, .031f, seal), (.071f, .023f, metal), (.084f, .023f, metal),
                    (.088f, .017f, metal), (h - .085f, .017f, metal), (h - .085f, .026f, seal),
                    (h - .060f, .026f, seal), (h - .034f, .052f, metal), (h - .034f, .056f, metal),
                    (h - .030f, .060f, metal), (h - .008f, .060f, metal), (h, .060f, seal));
            }

            var batch = architecture.Find(batchName);
            if (!batch)
            {
                batch = new GameObject(batchName, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                batch.SetParent(architecture, false);
            }
            var filter = batch.GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh;
            if (!mesh || AssetDatabase.Contains(mesh)) mesh = new Mesh { name = batchName };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
            filter.sharedMesh = mesh;
            var renderer = batch.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { titanium, graphite };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
#endif
