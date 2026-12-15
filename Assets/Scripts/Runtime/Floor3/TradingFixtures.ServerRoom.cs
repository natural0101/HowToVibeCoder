using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void ServerRoom()
        {
            var rails = new ArchitecturalProfiles();
            var frames = new ArchitecturalProfiles();
            var nameplate = props.Find("F3_Server");
            if (nameplate)
            {
                // Centre the enamel on one pane, clear of the mullion.
                nameplate.position = new Vector3(16.5f, 2.7f, 14.016f);
                frames.Panel(ink, new(16.5f, 2.7f, 14.0125f), new(2.382f, .212f, .004f), .02f, .001f);
                frames.Panel(nickel, new(16.5f, 2.823f, 14.021f), new(2.392f, .019f, .031f), .008f, .003f);
                frames.Panel(nickel, new(16.5f, 2.577f, 14.021f), new(2.392f, .019f, .031f), .008f, .003f);
            }
            foreach (Transform item in props)
            {
                if (item.name == "f3_gpu_rack") RackRails(rails, item);
                if (item.name != "f3_server_cage") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 On(float x, float y, float z) => item.TransformPoint(side * x, y, z);
                    frames.Panel(ink, On(1.4375f, 1.5f, 0), new(.016f, 2.948f, .033f), .005f, .002f, item.rotation);
                    frames.Panel(nickel, On(1.395f, 1.45f, .036f), new(.127f, .366f, .053f), .014f, .005f, item.rotation);
                    frames.Panel(ink, On(1.35f, 1.45f, .065f), new(.035f, .342f, .014f), .009f, .003f, item.rotation);
                }
            }

            // Weather strip seats the sloping light on the bay frame.
            frames.Panel(ink, new(25.965f, 4.758f, -2f), new(12.018f, .195f, .214f), .026f, .012f, Across);
            frames.Panel(nickel, new(25.859f, 4.701f, -2f), new(12.026f, .039f, .029f), .013f, .005f, Across);
            foreach (float z in new[] { -8f, -4f, 0f, 4f })
                frames.Panel(ink, new(25.856f, 4.761f, z), new(.106f, .211f, .04f), .012f, .005f, Across);
            frames.Install(structure, "Glazing beads, weather seals and light cassettes");
            rails.Install(structure, "Rack sleds, status extrusions and fan hubs", false);
        }

        // All sixteen towers use the same local chassis datum. The front
        // shrouds sit behind the animated rings, never in the heat slot.
        private void RackRails(ArchitecturalProfiles p, Transform rack)
        {
            var q = rack.rotation;
            Vector3 At(float x, float y, float z) => rack.TransformPoint(x, y, z);
            p.Panel(ink, At(-.48f, 1.1f, .46f), new(.026f, 1.926f, .009f), .009f, .003f, q);
            for (int bay = 0; bay < 6; ++bay)
            {
                float y = .345f + .31f * bay;
                foreach (int side in new[] { -1, 1 })
                {
                    p.Panel(nickel, At(.443f * side, y, .2615f), new(.04f, .14f, .213f), .009f, .004f, q, 2, 1);
                    p.Panel(ink, At(.443f * side, y, .372f), new(.032f, .114f, .015f), .006f, .003f, q, 2, 1);
                    float x = side * .23f;
                    p.Rod(ink, At(x, y, .378f), At(x, y, .397f), .083f, .003f, 20, 1);
                    p.Rod(nickel, At(x, y, .414f), At(x, y, .417f), .085f, .001f, 24, 1);
                    p.Rod(ink, At(x, y, .412f), At(x, y, .434f), .026f, .004f, 12, 1);
                    p.Rod(nickel, At(x, y, .433f), At(x, y, .437f), .014f, .001f, 10, 1);
                }
            }
        }
    }
}
