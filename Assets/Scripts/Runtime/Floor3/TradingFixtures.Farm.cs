using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Farm(Floor3Director floor)
        {
            if (!roots.TryGetValue("DepartmentArenaAuthored", out var court)) return;
            var p = new ArchitecturalProfiles();
            foreach (string gate in new[] { "FarmEntry", "FarmService-1", "FarmService1", "FarmExit" })
            {
                var frame = court.Find(gate);
                if (!frame) continue;
                var leaf = frame.Find("MovingLeaf");
                var band = leaf ? leaf.Find("SafetyBand") : null;
                if (!band) continue;
                var guide = new ArchitecturalProfiles();
                float z = Mathf.Sign(band.localPosition.z) * .06375f;
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * .8f;
                    guide.Panel(nickel, new(x, -1.65f, z), new(.094f, .046f, .029f), .009f, .003f);
                    guide.Panel(ink, new(x, 1.813f, 0), new(.301f, .028f, .113f), .011f, .004f);
                    guide.Panel(nickel, new(x, 1.858f, 0), new(.126f, .069f, .079f), .023f, .007f);
                    guide.Rod(brass, new(x, 1.852f, -.049f), new(x, 1.852f, .049f), .019f);
                }
                guide.Install(leaf, "Roller shoes and latch brackets");
                foreach (Transform post in frame)
                {
                    if (post.name != "TrackEndSupport") continue;
                    var foot = post.position;
                    foot.y = 3.636f;
                    p.Panel(nickel, foot, new(.144f, .078f, .198f), .018f, .006f, post.rotation);
                    p.Panel(ink, foot + Vector3.up * .027f, new(.154f, .014f, .205f), .006f, .002f, post.rotation);
                }
            }

            // The ring clears both leaves, including their two raised edges.
            var rim = structure.Find("f3_pit_rim");
            if (rim && !rim.TryGetComponent<Collider>(out _))
            {
                rim.localScale = new Vector3(1, .5f, 1);
                rim.position = new Vector3(0, .03f, -16);
                for (int i = 0; i < 4; ++i)
                {
                    var q = Quaternion.Euler(0, i * 90, 0);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 At(float y, float d) => rim.position + q * new Vector3(.685f * side, y - .03f, d);
                        p.Panel(ink, At(.015f, 3.935f), new(.193f, .237f, .027f), .043f, .005f, q * Flat);
                        p.Panel(nickel, At(.02f, 3.981f), new(.139f, .135f, .029f), .025f, .005f, q * Flat);
                        p.Panel(ink, At(.001f, 4.021f), new(.167f, .069f, .003f), .017f, .001f, q * Flat);
                        p.Rod(brass, At(.033f, 4.018f), At(.04f, 4.018f), .021f, .002f, 6);
                    }
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                var z = -16 + side * 4.1f;
                p.Panel(ink, new(0, .003f, z), new(6.404f, .085f, .013f), .026f, .003f, Flat);
                p.Panel(nickel, new(0, .008f, z), new(6.338f, .075f, .005f), .014f, .002f, Flat);
            }
            p.Panel(nickel, new(0, 3.716f, -15), new(.79f, .253f, .03f), .041f, .009f, Flat);
            p.Panel(glow, new(0, 3.699f, -15), new(.747f, .212f, .019f), .032f, .007f, Flat);
            p.Rod(ink, new(0, 3.838f, -15), new(0, 3.891f, -15), .089f, .008f);
            p.Install(structure, "Gate head plates, hatch dogs and lamp diffuser");

            if (!floor.Boss || !floor.Boss.ShaftHatch) return;
            var hatch = floor.Boss.ShaftHatch;
            if (hatch.Left && hatch.Right)
            {
                HatchLeaf(hatch.Left, 1);
                HatchLeaf(hatch.Right, -1);
            }
            Pit();
        }

        private void HatchLeaf(Transform leaf, int side)
        {
            var p = new ArchitecturalProfiles();
            // Seat the walking face 3 mm below the flush dock. Leave a
            // dedicated rebate for the moving amber stripe along the joint.
            var glass = leaf.Find("InspectionGlass");
            if (glass && !glass.TryGetComponent<Collider>(out _))
            {
                glass.localPosition = new Vector3(-side * .035f, .037f, 0);
                glass.localScale = new Vector3(3.67f, .06f, 7.74f);
            }
            for (int i = 0; i < 4; ++i)
            {
                float z = -3f + i * 2;
                float inset = i == 0 ? .045f : i == 3 ? -.045f : 0f;
                float length = i == 0 || i == 3 ? 1.811f : 1.899f;
                p.Panel(nickel, new(side * 1.83f, .0436f, z + inset),
                    new(.079f, length, .0276f), .01f, .003f, Flat);
                p.Panel(ink, new(-side * 1.85f, .004f, z + inset),
                    new(.044f, length, .012f), .01f, .002f, Flat);
            }
            p.Install(leaf, "Inspection glass gaskets and edge channel");
        }

        private void Pit()
        {
            var p = new ArchitecturalProfiles();
            // The old decorative bottom is part of a static batch. Replace
            // its visible patch, leaving the independent ShaftFloor intact.
            foreach (Transform tile in structure)
                if (tile.name == "f3_floor" && tile.position.y < -2 && !tile.TryGetComponent<Collider>(out _))
                    if (tile.TryGetComponent<MeshRenderer>(out var cover)) cover.enabled = false;
            p.Panel(ink, new(0, -4.263f, -16), new(8f, 8f, .156f), .057f, .017f, Flat);

            foreach (Transform item in props)
            {
                if (item.name != "f3_gpu_rack" || item.position.y >= 0 || item.TryGetComponent<Collider>(out _)) continue;
                // The four reserves sit below the runners (lowest surface
                // -0.48 m). The sixteen working racks keep their full height.
                item.localScale = new Vector3(1, .85f, 1);
                var at = item.position;
                p.Panel(ink, new(at.x, -2.451f, at.z), new(1.13f, 1.03f, .104f), .049f, .009f, Flat);
            }
            p.Panel(stone, new(0, -2.551f, -18.25f), new(7.997f, 3.5f, .102f), .036f, .012f, Flat);
            p.Panel(ink, new(0, -3.382f, -16.57f), new(7.997f, 1.631f, .132f), .033f, .009f);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * 3.937f;
                p.Panel(ink, new(x, -2.378f, -16), new(8f, 3.63f, .142f), .042f, .009f, Across);
                foreach (float z in new[] { -13.1f, -15.75f, -18.38f })
                {
                    p.Panel(nickel, new(s * 3.844f, -2.377f, z), new(.118f, 3.62f, .097f), .021f, .006f, Across);
                    p.Panel(ink, new(s * 3.797f, -.972f, z), new(.218f, .722f, .097f), .021f, .006f, Across);
                    p.Panel(glow, new(s * 3.749f, -.972f, z), new(.092f, .606f, .027f), .021f, .006f, Across);
                }
                p.Panel(ink, new(0, -2.373f, -16 + s * 3.984f), new(7.985f, 3.65f, .101f), .027f, .009f);
            }
            p.Install(structure, "Farm service level and reserve plinths");
        }
    }
}
