using HowToVibeCoder.Core;
using UnityEngine;
using System.Collections.Generic;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        // Split at the actual air gap between the casting and the camera.
        // Keep UVs, normals and the five material slots of the imported model.
        private bool SplitCamera(Mesh original, out Mesh bed, out Mesh optic)
        {
            bed = optic = null;
            if (!original || !original.isReadable || original.subMeshCount != 5) return false;
            var points = original.vertices;
            bool Blade(Vector3 p) => p.y > .010f && p.y < .020f &&
                Mathf.Abs(p.x) > .179f && Mathf.Abs(p.z) > .119f;
            var fixedParts = new List<int>[5];
            var moving = new List<int>[5];
            int blades = 0, lower = 0;
            for (int slot = 0; slot < original.subMeshCount; ++slot)
            {
                var input = original.GetTriangles(slot);
                fixedParts[slot] = new List<int>();
                moving[slot] = new List<int>();
                for (int i = 0; i < input.Length; i += 3)
                {
                    int a = input[i], b = input[i + 1], c = input[i + 2];
                    if (slot == 0 && Blade(points[a]) && Blade(points[b]) && Blade(points[c]))
                    {
                        ++blades;
                        continue;
                    }
                    bool camera = points[a].y < -.0775f;
                    if ((points[b].y < -.0775f) != camera || (points[c].y < -.0775f) != camera) return false;
                    if (camera) ++lower;
                    var dest = camera ? moving[slot] : fixedParts[slot];
                    dest.Add(a); dest.Add(b); dest.Add(c);
                }
            }
            if (blades != 1504 || lower != 1392) return false;
            bed = keep.Own(Object.Instantiate(original));
            optic = keep.Own(Object.Instantiate(original));
            bed.name = "Bound patrol deck";
            optic.name = "Bound patrol lens";
            for (int i = 0; i < 5; i++)
            {
                bed.SetTriangles(fixedParts[i], i, false);
                optic.SetTriangles(moving[i], i, false);
            }
            return true;
        }

        private void Flight(NDAWardenBoss warden)
        {
            if (!warden || warden.DroneAnchors == null) return;
            var hub = new ArchitecturalProfiles();
            hub.Rod(nickel, new(0, -.089f, .05f), new(0, -.066f, .05f), .031f, .002f);
            var yoke = new ArchitecturalProfiles();
            yoke.Panel(black, new(0, .126f, 0), new(.21f, .016f, .044f), .007f, .003f);
            var fan = new ArchitecturalProfiles();
            foreach (int side in new[] { -1, 1 })
            {
                yoke.Panel(nickel, new(side * .098f, .056f, 0), new(.044f, .154f, .015f),
                    .019f, .003f, Across);
                yoke.Rod(black, new(side * .082f, 0, 0), new(side * .109f, 0, 0), .017f, .002f);
                yoke.Rod(bronze, new(side * .108f, 0, 0), new(side * .112f, 0, 0), .012f, .001f);
                foreach (int z in new[] { -1, 1 })
                    hub.Rod(nickel, new(side * .32f, .023f, z * .26f), new(side * .32f, .041f, z * .26f),
                        .014f, .002f);
            }

            fan.Rod(black, new(0, -.008f, 0), new(0, .009f, 0), .022f, .003f);
            fan.Rod(bronze, new(0, .008f, 0), new(0, .014f, 0), .014f, .002f);
            for (int i = 0; i < 3; ++i)
            {
                var turn = Quaternion.Euler(0, i * 120f, 0);
                fan.Panel(nickel, turn * new Vector3(.076f, 0, 0), new(.128f, .023f, .006f),
                    .01f, .0015f, turn * Quaternion.Euler(99, 0, 0), 4, 2);
            }
            var housings = Fitting(hub, "Spindles and bearing");
            var pivots = Fitting(yoke, "Pan");
            var rotors = Fitting(fan, "Impeller");
            Mesh deck = null, glass = null;
            foreach (var station in warden.DroneAnchors)
            {
                var model = station ? station.Find("f4_camera_drone") : null;
                if (!model || !model.TryGetComponent<MeshFilter>(out var filter) ||
                    !model.TryGetComponent<MeshRenderer>(out var surface)) continue;
                if (!deck && !SplitCamera(filter.sharedMesh, out deck, out glass)) return;
                filter.sharedMesh = deck;
                housings(model);
                var pan = pivots(model);
                pan.localPosition = new Vector3(0, -.22f, .05f);
                var tilt = new GameObject("Tilt").transform;
                tilt.SetParent(pan, false);
                var lens = new GameObject("Camera barrel") { layer = model.gameObject.layer };
                lens.transform.SetParent(tilt, false);
                lens.transform.localPosition = new Vector3(0, .15f, -.077f);
                lens.AddComponent<MeshFilter>().sharedMesh = glass;
                lens.AddComponent<MeshRenderer>().sharedMaterials = surface.sharedMaterials;
                var head = model.gameObject.AddComponent<ObservationHead>();
                head.Pan = pan; head.Tilt = tilt;
                head.Home = 180f - 43f * Mathf.Sign(station.position.x);
                for (int i = 0; i < 4; ++i)
                {
                    var rotor = head.Rotors[i] = rotors(model);
                    rotor.localPosition = new Vector3(i < 2 ? -.32f : .32f, .042f, (i & 1) == 0 ? -.26f : .26f);
                }
            }
        }
    }
}
