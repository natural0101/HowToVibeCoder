using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        private void Gallery(Floor4Director director)
        {
            if (!director.Arena || !director.Boss) return;
            var stage = director.Arena.transform;
            var p = new ArchitecturalProfiles();
            foreach (var gate in director.Arena.Gates)
            {
                if (!gate || !gate.Leaf || !gate.LeafCollider) continue;
                float half = gate.LeafCollider.size.x * .5f;
                var motor = gate.transform.Find("MotorHousing");
                if (!motor) continue;
                float side = Mathf.Sign(motor.localPosition.z);
                var truck = new ArchitecturalProfiles();
                var mount = new ArchitecturalProfiles();
                foreach (int d in new[] { -1, 1 })
                {
                    float x = d * (half + .09f);
                    mount.Panel(nickel, new(x, 3.34f, side * .445f), new(.103f, .17f, .020f), .014f, .004f);
                    mount.Panel(black, new(x, .123f, side * .32f), new(.159f, .284f, .248f),
                        .024f, .009f, Flat);
                    mount.Panel(nickel, new(x, .249f, side * .32f), new(.152f, .271f, .021f), .017f, .004f, Flat);
                    foreach (float y in new[] { -1.24f, 1.24f })
                        truck.Panel(nickel, new(d * (half + .015f), y, 0), new(.034f, .136f, .092f), .009f, .004f);
                    truck.Panel(black, new(d * .80f, -1.46f, -.06375f), new(.078f, .028f, .0295f), .006f, .003f);
                    // End covers leave the centre of both signal windows clear.
                    mount.Panel(nickel, new(x, 3.34f, side * .60f), new(.126f, .23f, .317f), .022f, .006f);
                }
                mount.Panel(black, new(0, 6.638f, side * .32f), new(2 * half + .295f, .124f, .247f), .024f, .009f);
                mount.Panel(bronze, new(0, 3.398f, side * .752f), new(2 * half - .043f, .014f, .008f), .006f, .002f);
                truck.Install(gate.Leaf, "Sliding shoes");
                mount.Install(gate.transform, "Lift guides and supports");
            }

            var rig = director.Boss;
            if (rig.EntranceLeft && rig.EntranceRight)
            {
                foreach (var panel in new[] { rig.EntranceLeft, rig.EntranceRight })
                {
                    var face = new ArchitecturalProfiles();
                    face.Panel(nickel, new(0, .036f, .043f), new(1.549f, 3.10f, .019f), .114f, .006f);
                    face.Panel(black, new(0, .036f, .055f), new(1.491f, 3.048f, .020f), .091f, .007f);
                    foreach (int d in new[] { -1, 1 })
                    {
                        face.Panel(nickel, new(d * .56f, 1.67f, 0), new(.09f, .044f, .085f), .009f, .003f);
                        face.Panel(bronze, new(d * .621f, .03f, .066f), new(.023f, 2.854f, .008f), .01f, .002f);
                    }
                    face.Install(panel, "Observation shutter");
                }
            }

            // The original lamp intersected the shutters and shone into
            // the helmet. Move the actual source and its brass reveal together.
            var lamp = stage.Find("AlcoveLampHousing");
            var point = stage.Find("WardenActivationLight");
            if (lamp) lamp.position = new Vector3(0, 6.45f, -20.665f);
            if (point) point.position = new Vector3(0, 6.315f, -20.342f);
            p.Panel(black, new(0, 6.59f, -20.674f), new(.899f, .457f, .169f), .083f, .018f, Flat);
            p.Panel(opal, new(0, 6.39f, -20.665f), new(.622f, .165f, .019f), .051f, .005f, Flat);
            foreach (int d in new[] { -1, 1 })
            {
                p.Panel(nickel, new(d * 1.58f, 6.595f, -21.02f), new(.113f, .108f, .074f), .014f, .005f);
                p.Panel(nickel, new(d * 1.72f, 4.882f, -21.214f), new(.171f, 3.231f, .318f), .035f, .007f);
                p.Panel(opal, new(d * 1.63f, 4.887f, -21.217f), new(.151f, 3.018f, .021f),
                    .062f, .006f, Across);
                p.Panel(bronze, new(d * 1.723f, 4.874f, -21.052f), new(.082f, 3.187f, .014f), .028f, .005f);
                // The rail is continuous; the small clamps capture only
                // the pane edges, leaving the view of the landing open.
                foreach (Transform rail in hall)
                {
                    if (rail.name != "f4_glass_rail") continue;
                    foreach (float y in new[] { .28f, .99f })
                        p.Panel(nickel, rail.TransformPoint(d * 1.44f, y, 0),
                            new(.068f * rail.localScale.x, .056f, .046f), .009f, .004f, rail.rotation, 3, 2);
                }

                // Recessed cross-light on the upper landing and main floor.
                foreach (float z in new[] { -11.33f, -17.724f })
                {
                    var x = d * 4.574f;
                    p.Panel(nickel, new(x, 7.119f, z), new(1.538f, .198f, .053f), .087f, .009f, Flat);
                    p.Panel(opal, new(x, 7.086f, z), new(1.453f, .137f, .021f), .067f, .007f, Flat);
                    Wash("Gallery cross light", new(x, 7.043f, z),
                        new(d * .52f, 1.446f, z - 1.452f), 51f, 11.5f, 82f);
                }
                Wash("Balcony light", new(d * 4.57f, 7.03f, -17.725f),
                    new(0, 4.96f, -20.823f), 35f, 8.7f, 68f);
            }
            var board = props.Find("F4_Balcony");
            if (board)
            {
                board.position = new Vector3(0, 6.832f, -20.737f);
                p.Panel(black, new(0, 6.832f, -20.785f), new(2.897f, .301f, .093f), .036f, .011f);
                foreach (int d in new[] { -1, 1 })
                    p.Panel(nickel, new(1.249f * d, 6.669f, -20.829f), new(.122f, .072f, .111f), .017f, .005f);
            }
            p.Install(hall, "Observation gallery fittings");
        }
    }
}
