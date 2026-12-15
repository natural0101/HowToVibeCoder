using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        private void Post()
        {
            var p = new ArchitecturalProfiles();
            for (float z = 12.5f; z < 16; z += 1f)
            {
                foreach (float y in new[] { .6f, 2.9f })
                    p.Panel(black, new(-6.793f, y, z), new(.126f, .059f, .104f), .012f, .005f, Across);
            }
            // Hang the leading edge off the two solid porcelain pans, not
            // the openings in the coffer or the surveillance dome.
            foreach (float z in new[] { 12.30f, 15.70f })
            {
                p.Rod(nickel, new(-3.05f, 3.317f, z), new(-3.05f, 6.899f, z), .018f);
                p.Rod(black, new(-3.05f, 6.852f, z), new(-3.05f, 6.9f, z), .068f, .006f);
                p.Rod(black, new(-3.05f, 3.316f, z), new(-3.05f, 3.344f, z), .061f, .004f);
                p.Rod(bronze, new(-3.05f, 3.336f, z), new(-3.05f, 3.416f, z), .029f, .004f);
            }
            p.Panel(black, new(-2.741f, 3.262f, 14), new(3.976f, .116f, .024f), .039f, .006f, Across);
            p.Panel(bronze, new(-2.728f, 3.229f, 14), new(3.878f, .019f, .006f), .008f, .002f, Across);

            // A standing counter. There is no knee space behind these doors.
            // Two discrete elastomer stops support the inclined dial pad.
            foreach (float z in new[] { 14.78f, 14.93f })
                p.Panel(black, new(-4.948f, 1.0255f, z), new(.009f, .020f, .011f), .003f, .001f, Flat);
            p.Panel(bronze, new(-4.637f, .947f, 14), new(2.369f, .018f, .008f), .007f, .003f, Across);
            p.Panel(black, new(-4.645f, .966f, 14), new(2.378f, .025f, .024f), .008f, .003f, Across);
            p.Panel(black, new(-4.824f, 1.025f, 14.557f), new(.097f, .052f, .012f), .018f, .003f, Flat);
            p.Rail(black, new[]
            {
                new Vector3(-4.817f, 1.03f, 14.56f), new Vector3(-4.817f, 1.045f, 14.562f),
                new Vector3(-4.818f, 1.058f, 14.571f), new Vector3(-4.818f, 1.064f, 14.589f),
                new Vector3(-4.819f, 1.069f, 14.711f), new Vector3(-4.83f, 1.072f, 14.769f)
            }, Vector3.right, .0038f, 10);
            p.Rail(black, new[]
            {
                new Vector3(-4.751f, 1.324f, 14.044f), new Vector3(-4.712f, 1.316f, 14.066f),
                new Vector3(-4.695f, 1.293f, 14.112f), new Vector3(-4.688f, 1.251f, 14.187f),
                new Vector3(-4.691f, 1.195f, 14.336f), new Vector3(-4.715f, 1.165f, 14.438f),
                new Vector3(-4.769f, 1.144f, 14.507f), new Vector3(-4.841f, 1.118f, 14.548f),
                new Vector3(-4.848f, 1.103f, 14.552f), new Vector3(-4.848f, 1.029f, 14.554f)
            }, Vector3.right, .0046f, 10);
            // Legible from the visitor side as well as over the monitor.
            p.Panel(black, new(-6.623f, 2.207f, 14f), new(2.069f, .384f, .051f), .083f, .009f, Across);
            p.Panel(bronze, new(-6.597f, 2.207f, 14f), new(2.016f, .338f, .008f), .061f, .003f, Across);
            p.Panel(black, new(-6.592f, 2.207f, 14f), new(1.998f, .319f, .009f), .052f, .003f, Across);
            p.Install(hall, "Duty desk supports and service connections");
        }
    }
}
