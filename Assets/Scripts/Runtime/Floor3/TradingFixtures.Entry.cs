using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Entry()
        {
            var p = new ArchitecturalProfiles();
            // The tall lift occupies an opening through the suspended
            // ceiling. Bridge the exposed back of the clock to the core;
            // the cabin itself ends just above the top of the doors.
            p.Panel(ink, new(0, 5.431f, 23.361f), new(8.742f, 3.728f, 1.064f), .023f, .009f);
            p.Panel(stone, new(0, 7.323f, 23.267f), new(8.816f, .083f, 1.299f), .015f, .009f);
            p.Panel(ink, new(0, 7.238f, 22.231f), new(9.052f, .179f, 1.144f), .029f, .008f);
            p.Panel(nickel, new(0, 7.173f, 21.674f), new(9.103f, .044f, .061f), .012f, .006f);
            p.Panel(glow, new(0, 7.242f, 21.656f), new(8.936f, .031f, .018f), .009f, .004f);
            // The stepped wall is deliberately shallower than the projecting
            // end piers. Keep the two passages at the sides of the lift open.
            foreach (int side in new[] { -1, 1 })
            {
                float X(float x) => x * side;
                p.Panel(stone, new(X(4.46f), 3.659f, 23.343f),
                    new(1.108f, 7.329f, .063f), .024f, .008f, Across);
                p.Panel(nickel, new(X(4.542f), 3.548f, 22.846f),
                    new(.196f, 7.105f, .065f), .015f, .006f);
                p.Panel(ink, new(X(4.498f), 1.806f, 23.365f),
                    new(.962f, 3.31f, .026f), .019f, .004f, Across);
                for (int i = 0; i < 9; ++i)
                {
                    float z = 22.94f + i * .106f;
                    p.Panel(ash, new(X(4.523f), 1.811f, z), new(.094f, 3.274f, .029f),
                        .008f, .004f, Across, 3, 2);
                }
                p.Panel(nickel, new(X(4.504f), .075f, 23.37f), new(1.007f, .15f, .08f), .009f, .003f, Across);
                p.Panel(brass, new(X(4.51f), .163f, 23.367f), new(1.01f, .019f, .066f), .005f, .003f, Across);
                p.Panel(ink, new(X(4.516f), 3.499f, 23.362f), new(.979f, .08f, .071f), .013f, .004f, Across);
                p.Panel(nickel, new(X(4.504f), 5.359f, 23.367f), new(.941f, 3.593f, .024f), .016f, .004f, Across);
                p.Panel(stone, new(X(4.516f), 5.359f, 23.367f), new(.887f, 3.538f, .013f), .016f, .004f, Across);
                p.Panel(brass, new(X(4.522f), 5.314f, 22.933f), new(.023f, 3.526f, .018f), .007f, .003f, Across);
                // Return the titanium dado into the fluted cheek. The brass
                // edge follows the corner instead of ending in empty space.
                p.Panel(nickel, new(X(4.55f), 1.04f, 23.356f), new(.985f, .054f, .034f), .009f, .004f, Across);
                p.Panel(brass, new(X(4.571f), 1.04f, 23.352f), new(.985f, .017f, .013f), .006f, .003f, Across);
                p.Panel(brass, new(X(5.276f), 1.04f, 23.827f), new(1.426f, .017f, .013f), .006f, .003f);

                // Cove under the step in the ceiling, with a matching
                // vertical reveal and a light aimed at the timber return.
                p.Panel(ink, new(X(5.951f), 4.656f, 21.997f), new(4.046f, .116f, .172f), .018f, .005f, Across);
                p.Panel(glow, new(X(5.891f), 4.599f, 21.991f), new(3.887f, .019f, .022f), .006f, .003f, Across);
                p.Panel(nickel, new(X(5.925f), 7.338f, 22.0f), new(3.942f, .054f, .057f), .013f, .004f, Across);
                Wash("Pocket wall wash", new(X(5.83f), 4.549f, 22.427f),
                    new(X(4.54f), 1.49f, 23.392f), 15f, 5.7f, 79f);
            }
            p.Panel(ink, new(0, 4.657f, 20.013f), new(11.755f, .115f, .104f), .021f, .006f);
            p.Panel(nickel, new(0, 4.617f, 20.053f), new(11.77f, .033f, .054f), .011f, .004f);
            p.Panel(glow, new(0, 4.664f, 20.064f), new(11.715f, .016f, .012f), .005f, .003f);
            p.Panel(nickel, new(0, 7.337f, 20.077f), new(11.871f, .052f, .057f), .013f, .004f);
            // Allow for the lamp print and the existing sill. This is a
            // rolled end to the runner, not a second floor or collision ramp.
            p.Panel(nickel, new(0, .005f, 20.025f), new(4.009f, .052f, .0105f), .009f, .003f, Flat);
            p.Panel(brass, new(0, .004f, 20.059f), new(3.987f, .015f, .0085f), .005f, .003f, Flat);
            p.Install(structure, "Exchange entrance returns and pocket cornice");
        }
    }
}
