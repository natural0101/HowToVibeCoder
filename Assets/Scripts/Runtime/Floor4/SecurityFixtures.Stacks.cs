using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        // Flat archive pockets built against the end wall, not islands
        // in the patrol route. Every row rests on its own folded shelf.
        private void Stacks(SecurityDirectory directory)
        {
            var cloth = new[]
            {
                Finish("Linen", 172, 144, 106, .03f, .29f),
                Finish("Bookcloth", 54, 95, 92, .03f, .27f),
                Finish("Burgundy", 115, 58, 52, .03f, .28f)
            };
            var p = new ArchitecturalProfiles();
            for (int bay = 0; bay < 3; bay++)
            {
                var tickets = new List<(Vector3 center, int number)>();
                float x = -24f + 4f * bay;
                p.Panel(black, new(x, 2.163f, -23.816f), new(3.77f, 4.33f, .108f), .057f, .011f);
                p.Panel(oak, new(x, .567f, -23.727f), new(3.66f, .899f, .122f), .025f, .008f);
                p.Panel(nickel, new(x, .067f, -23.72f), new(3.74f, .137f, .158f), .019f, .006f);
                p.Panel(bronze, new(x, 1.04f, -23.705f), new(3.756f, .054f, .181f), .009f, .004f);
                foreach (float dx in new[] { -1.84f, 0, 1.84f })
                {
                    p.Panel(oak, new(x + dx, 2.522f, -23.709f), new(.069f, 2.918f, .191f), .012f, .005f);
                    p.Panel(bronze, new(x + dx, 2.524f, -23.612f), new(.02f, 2.873f, .007f), .008f, .002f);
                }
                for (int row = 0; row <= 5; row++)
                {
                    float y = 1.094f + row * .516f;
                    p.Panel(nickel, new(x, y, -23.709f), new(3.634f, .036f, .174f), .011f, .005f);
                    if (row == 5) continue;
                    for (int col = 0; col < 8; ++col)
                    {
                        float at = x + (col - 3.5f) * .437f + (col < 4 ? -.048f : .048f);
                        int set = bay * 11 + row * 5 + col;
                        if (set % 17 == 6) continue;
                        float z = -23.704f - (set % 3) * .004f;
                        float h = (row + col / 4) % 3 == 2 ? .372f : .42f;
                        p.Panel(cloth[(bay + row + col / 4) % 3], new(at, y + .018f + h * .5f, z),
                            new(.419f, h, .126f), .014f, .007f, default, 3, 1);
                        p.Panel(black, new(at, y + h - .007f, z + .064f), new(.404f, .007f, .004f),
                            .003f, .001f, default, 2, 1);
                        p.Panel(bronze, new(at, y + .211f, z + .064f), new(.199f, .088f, .008f),
                            .011f, .003f, default, 3, 1);
                        p.Panel(enamel, new(at, y + .211f, z + .068f), new(.179f, .065f, .002f),
                            .007f, .0008f, default, 2, 1);
                        tickets.Add((new Vector3(at, y + .211f, z + .070f),
                            100 * (3 - bay) + 10 * (row + 1) + (8 - col)));
                        p.Panel(black, new(at, y + .106f, z + .064f), new(.107f, .031f, .007f),
                            .015f, .002f, default, 3, 1);
                    }
                }
                p.Panel(oak, new(x, 3.847f, -23.698f), new(3.615f, .308f, .163f), .021f, .007f);
                p.Panel(black, new(x, 4.017f, -23.659f), new(3.84f, .122f, .314f), .032f, .011f);
                p.Panel(bronze, new(x, 4.086f, -23.637f), new(3.835f, .033f, .359f), .011f, .005f);
                p.Panel(opal, new(x, 3.955f, -23.545f), new(3.527f, .059f, .016f), .024f, .005f, Flat);
                if (directory) directory.LabelFiles(tickets);
                Wash("Shelf light", new(x, 3.84f, -23.383f), new(x, 2.35f, -23.639f), 2.7f, 4.32f, 120f);
            }
            p.Install(hall, "Records wall");

            var lights = new ArchitecturalProfiles();
            foreach (float x in new[] { -22.55f, -16.9f })
                Pendant(lights, new(x, 3.615f, -17.823f), 7.14f);
            lights.Install(hall, "Records lighting");
        }
    }
}
