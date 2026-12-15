using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        private void Arrival()
        {
            var p = new ArchitecturalProfiles();
            // The sign sits just proud of the pier, on the four fasteners
            // already modelled on the face. Keep its dynamic localised type.
            var title = props.Find("F4_Title/F4_TitleSatinPlate");
            if (title && title.TryGetComponent<MeshRenderer>(out var plate))
            {
                plate.sharedMaterial = enamel;
                foreach (float x in new[] { -1.232f, 1.232f })
                    foreach (float y in new[] { 3.058f, 3.342f })
                        p.Rod(nickel, new(x, y, 21.960f), new(x, y, 21.967f), .008f, .001f);
            }

            // Both returns are visible: west from the lobby and east from
            // the office. Carry the dado right round to the lift casing.
            foreach (int side in new[] { -1, 1 })
            {
                float X(float x) => x * side;
                p.Panel(black, new(X(4.491f), 3.565f, 23.311f), new(1.034f, 7.144f, .036f),
                    .017f, .005f, Across);
                p.Panel(nickel, new(X(4.518f), 3.564f, 22.838f), new(.094f, 7.143f, .032f),
                    .023f, .006f, Across);
                p.Panel(nickel, new(X(4.515f), .081f, 23.322f), new(1.007f, .164f, .051f),
                    .013f, .004f, Across);
                for (int i = 0; i < 10; ++i)
                {
                    float z = 22.931f + .090f * i;
                    p.Panel(oak, new(X(4.518f), 1.784f, z), new(.079f, 3.269f, .029f),
                        .009f, .005f, Across, 3, 2);
                }
                p.Panel(nickel, new(X(4.523f), 1.040f, 23.322f), new(1.026f, .054f, .038f),
                    .01f, .003f, Across);
                p.Panel(bronze, new(X(4.546f), 1.040f, 23.327f), new(1.002f, .016f, .010f),
                    .004f, .002f, Across);
                p.Panel(bronze, new(X(5.259f), 1.040f, 23.806f), new(1.436f, .016f, .010f),
                    .005f, .002f);
                p.Panel(black, new(X(4.527f), 3.463f, 23.341f), new(.947f, .098f, .056f),
                    .014f, .004f, Across);
                p.Panel(opal, new(X(4.542f), 3.412f, 23.335f), new(.026f, .854f, .012f),
                    .008f, .003f, Flat);
                p.Panel(nickel, new(X(4.510f), 5.313f, 23.339f), new(.914f, 3.595f, .021f),
                    .016f, .004f, Across);
                p.Panel(black, new(X(4.52f), 5.313f, 23.339f), new(.883f, 3.564f, .013f),
                    .011f, .003f, Across);

                // Recessed downlights in the two plain ceiling tiles,
                // outside the banks of pendants and the cabin path.
                var centre = new Vector3(X(3.218f), 7.114f, 20.86f);
                p.Rod(black, centre, centre + Vector3.up * .034f, .193f, .007f, 32);
                p.Rod(nickel, centre - Vector3.up * .012f, centre + Vector3.up * .006f, .173f, .005f, 32);
                p.Rod(opal, centre - Vector3.up * .016f, centre - Vector3.up * .009f, .149f, .002f, 32);
                Wash("Arrival grazing light", centre - Vector3.up * .043f,
                    new(X(2.94f), 1.32f, 22.19f), 36f, 8.3f, 76f);

                foreach (float z in new[] { 16f, 8f, 0f, -8f })
                {
                    float x = X(1.34f);
                    // The overhead service trays leave this central strip
                    // clear, so each tie terminates in the slab itself.
                    Vector3 lower = new(x, 4.447f, z + .071f), top = new(x, 7.146f, z + .071f);
                    p.Rod(black, lower, top, .017f, .002f, 12);
                    p.Rod(nickel, lower, lower + Vector3.up * .086f, .035f, .003f);
                    p.Rod(nickel, top - Vector3.up * .052f, top, .064f, .005f);
                }
            }
            p.Install(hall, "Lift vestibule and suspended frames");
        }
    }
}
