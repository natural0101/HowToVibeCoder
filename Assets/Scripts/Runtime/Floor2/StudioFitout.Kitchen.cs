using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        // A combined static mesh may not be readable. Retire only that
        // renderer, never the aligned collider, handles or moving contents.
        private static bool Retire(Transform group, string name)
        {
            var item = group.Find(name);
            if (!item || !item.TryGetComponent<MeshRenderer>(out var old)) return false;
            old.enabled = false;
            return true;
        }

        private void Kitchen()
        {
            var room = Room("Zone_01_KitchenCoffeePoint");
            if (!room) return;
            var pieces = new ArchitecturalProfiles();
            var lacquer = Finish("Pistachio end panel", 81, 102, 82, .05f, .335f, .029f);
            if (Retire(room, "Kitchen_BaseNorth"))
            {
                // A shortened cabinet, not a smaller wastebasket. The last
                // 196 mm of stone now cantilever over the bin. Return both
                // sides of the existing 700 x 420 mm sink cut to the back.
                void Box(float x0, float x1, float y0, float y1, float z0, float z1)
                {
                    pieces.Panel(lacquer, new((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2),
                        new(x1 - x0, y1 - y0, z1 - z0), .006f, .002f);
                }
                Box(16.066f, 19.25f, .101f, .88f, 17.01f, 17.69f);
                Box(19.95f, 23.6f, .101f, .88f, 17.01f, 17.69f);
                Box(19.25f, 19.95f, .101f, .722f, 17.01f, 17.69f);
                Box(19.25f, 19.95f, .722f, .88f, 17.01f, 17.1f);
                Box(19.25f, 19.95f, .722f, .88f, 17.52f, 17.69f);
            }
            if (Retire(room, "Kitchen_KickNorth"))
                pieces.Panel(charcoal, new(19.825f, .063f, 17.365f), new(7.46f, .08f, .586f), .006f, .002f);
            var door = room.Find("F2_KitchenVisuals/North shaker doors/Door 1");
            if (door && door.TryGetComponent<MeshRenderer>(out var original))
            {
                // The original leaf is statically batched. Fit a new 530 mm
                // leaf using the existing lacquer, 53 mm rails and 164 mm pull.
                original.enabled = false;
                var sage = original.sharedMaterial;
                const float x = 16.336f;
                pieces.Panel(sage, new(x, .4925f, 17.002f), new(.53f, .759f, .016f), .004f, .002f);
                foreach (int side in new[] { -1, 1 })
                {
                    pieces.Panel(sage, new(x + .2385f * side, .4925f, 16.985f),
                        new(.053f, .759f, .018f), .003f, .001f);
                    pieces.Panel(sage, new(x, .4925f + .353f * side, 16.985f),
                        new(.424f, .053f, .018f), .003f, .001f);
                    float pin = x + .082f * side;
                    pieces.Rod(brass, new(pin, .77f, 16.995f), new(pin, .77f, 16.95f), .009f);
                }
                pieces.Rod(brass, new(x - .09f, .77f, 16.95f), new(x + .09f, .77f, 16.95f), .009f, .005f);
            }
            var east = room.Find("Kitchen_QuartzEast");
            if (east && east.TryGetComponent<MeshRenderer>(out var slab) && slab.sharedMaterial)
            {
                slab.enabled = false;
                pieces.Panel(slab.sharedMaterial, new(23.33f, .905f, 13.764f),
                    new(.74f, 6.388f, .05f), .013f, .004f, Flat);
                pieces.Panel(nickel, new(23.33f, .904f, 16.959f), new(.732f, .048f, .004f), .0018f, .001f);
            }

            // Double refrigerator with inset water well. The original toe
            // and case remain the structural back for the folded door skins.
            foreach (string part in new[] { "SplitV", "SplitH", "HandleL", "HandleR", "Dispenser" })
                Retire(room, "Kitchen_Fridge" + part);
            var steel = Finish("Hairline stainless", 173, 174, 166, .57f, .43f, .056f);
            pieces.Panel(steel, new(15.1f, .365f, 16.917f), new(.948f, .612f, .034f), .021f, .007f);
            pieces.Panel(charcoal, new(15.1f, .624f, 16.896f), new(.711f, .053f, .012f), .012f, .003f);
            pieces.Panel(nickel, new(15.1f, .647f, 16.883f), new(.722f, .012f, .034f), .005f, .003f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = 15.1f + side * .239f;
                pieces.Panel(steel, new(x, 1.376f, 16.917f), new(.47f, 1.389f, .034f), .021f, .008f);
                x = 15.1f + side * .08f;
                foreach (float y in new[] { 1.135f, 1.625f })
                {
                    pieces.Panel(charcoal, new(x, y, 16.898f), new(.044f, .046f, .012f), .011f, .003f);
                    pieces.Rod(nickel, new(x, y, 16.897f), new(x, y, 16.849f), .014f, .003f, 20);
                }
                pieces.Rod(nickel, new(x, 1.099f, 16.85f), new(x, 1.661f, 16.85f), .015f, .004f, 24);
            }
            pieces.Panel(nickel, new(14.82f, 1.35f, 16.897f), new(.213f, .307f, .022f), .023f, .005f);
            pieces.Panel(charcoal, new(14.82f, 1.35f, 16.882f), new(.191f, .28f, .014f), .018f, .004f);
            pieces.Panel(steel, new(14.82f, 1.219f, 16.848f), new(.183f, .012f, .077f), .005f, .003f);
            pieces.Panel(nickel, new(14.82f, 1.454f, 16.853f), new(.125f, .061f, .07f), .011f, .005f);
            pieces.Rod(charcoal, new(14.82f, 1.409f, 16.842f), new(14.82f, 1.43f, 16.842f), .012f);
            pieces.Panel(light, new(14.82f, 1.454f, 16.817f), new(.072f, .005f, .004f), .002f, .001f);

            Glides(room.Find("Kitchen_TrashBin"), .024f, .021f, .29f);
            foreach (Transform item in room)
            {
                if (item.name.StartsWith("Kitchen_Chair_") && !item.name.EndsWith("_Col"))
                    Glides(item, .024f / item.localScale.y, .026f, .235f);
                if (item.name == "Espresso task wash" && item.TryGetComponent<Light>(out var lamp))
                {
                    item.position = new Vector3(22.826f, 1.738f, 15.199f);
                    item.LookAt(new Vector3(23.12f, 1.062f, 15.19f));
                    lamp.intensity = 1.56f;
                    lamp.spotAngle = 91;
                    lamp.innerSpotAngle = 54;
                }
            }
            pieces.Install(props, "Refrigerator, worktop return and recessed cabinet");
        }
    }
}
