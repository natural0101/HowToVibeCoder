using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        // Replace the visible square stock only. The original housings
        // still own their box colliders, optics and animated glass.
        private void Portals()
        {
            var p = new ArchitecturalProfiles();
            var ferrule = Finish("Dark rubber feet", 21, 28, 33, .02f, .29f);
            p.Panel(ferrule, new(.15f, .0065f, 0), new(.30f, .418f, .015f), .031f, .003f, Flat);
            p.Panel(nickel, new(.148f, .057f, 0), new(.295f, .4f, .086f), .031f, .008f, Flat);
            p.Panel(black, new(.121f, .106f, 0), new(.243f, .376f, .017f), .019f, .006f, Flat);
            // The graphite panel is a static batch with a fitted collider.
            // Roll only the four exposed corners, leaving the face and its
            // signal markings uncovered between the edge protectors.
            foreach (float x in new[] { .010f, .210f })
                foreach (float z in new[] { -.165f, .165f })
                    p.Panel(black, new(x, .939f, z), new(.029f, .039f, 1.694f), .012f, .004f, Flat);
            p.Panel(nickel, new(.12f, 1.80f, 0), new(.24f, .38f, .055f), .032f, .008f, Flat);
            p.Panel(black, new(.049f, 2.95f, 0), new(.18f, .16f, .10f), .019f, .007f, Across);
            p.Panel(nickel, new(.10f, 2.95f, 0), new(.15f, .13f, .012f), .014f, .004f, Across);
            foreach (float z in new[] { -.18f, .18f })
            {
                p.Panel(nickel, new(.032f, .94f, z), new(.023f, 1.671f, .009f), .005f, .002f);
                p.Panel(bronze, new(.185f, 1.335f, z), new(.013f, .741f, .008f), .005f, .002f);
            }
            foreach (float y in new[] { 1.85f, 2.832f })
                p.Panel(black, new(.055f, y, 0), new(.162f, .040f, .065f), .011f, .003f, Across);
            var fit = Fitting(p, "Rounded frame");
            foreach (Transform gate in props)
            {
                if (!gate.name.StartsWith("F4_LaserGate_", System.StringComparison.Ordinal)) continue;
                foreach (Transform parent in gate)
                {
                    if (parent.name is not ("EmitterHousing" or "ReceiverHousing")) continue;
                    foreach (Transform part in parent)
                        if (part.name is "BaseShoe" or "TopLip" or "JunctionBox")
                            part.GetComponent<MeshRenderer>().enabled = false;
                    fit(parent);
                }
            }
        }
    }
}
