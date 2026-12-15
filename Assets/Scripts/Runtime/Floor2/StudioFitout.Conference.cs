using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private void Conference()
        {
            var room = Room("Zone_03_ExecutiveMeetingRoom");
            if (!room) return;
            var trim = new ArchitecturalProfiles();
            // The authored origins are at the base, not at the middle of
            // the tilted display. Reflect X and Z in the mesh bounds so
            // that BindOfficeDetails sees the exact original cuboids.
            ReverseFace(room.Find("Meeting_Laptop1"));
            ReverseFace(room.Find("Meeting_Laptop2"));
            foreach (Transform chair in room)
                if (chair.name.StartsWith("Meeting_Chair_") && !chair.name.EndsWith("_Col"))
                    Glides(chair, .022f / chair.localScale.y, .112f, .307f);
            var jug = room.Find("Meeting_WaterCarafe");
            if (jug)
            {
                jug.position = new Vector3(7.16f, .907f, -4.06f);
                trim.Rod(timber, new(7.16f, .78f, -4.06f), new(7.16f, .787f, -4.06f), .069f, .002f, 32);
            }

            var board = room.Find("Meeting_Whiteboard");
            if (board)
            {
                var slips = board.Find("SprintDeadlineSlips");
                if (slips) slips.localPosition += Vector3.back * .0023f;
            }
            foreach (Transform candidate in props)
            {
                if (candidate.name != "prop_ficus_tree" ||
                    (candidate.position - new Vector3(6, 0, 1)).sqrMagnitude > .01f) continue;
                var pot = candidate.Find("DistinctOfficePlant");
                if (pot) pot.position = new Vector3(5.22f, 0, 1);
            }

            // Continuous furring strips carry all 41 battens. Face fixings
            // for the display and the nameplate end at the same backing.
            foreach (float y in new[] { .199f, 1.37f, 2.094f, 2.75f, 4.126f })
                trim.Panel(charcoal, new(6.85f, y, -9.876f), new(5.23f, .057f, .012f), .005f, .002f);
            foreach (float y in new[] { 1.37f, 2.094f })
                trim.Panel(charcoal, new(6.9f, y, -9.818f), new(1.744f, .098f, .021f), .009f, .003f);
            foreach (float y in new[] { 2.658f, 2.842f })
                trim.Panel(nickel, new(6.9f, y, -9.805f), new(2.405f, .033f, .046f), .006f, .002f);
            foreach (float z in new[] { -5.9f, -3.1f })
            {
                trim.Rod(charcoal, new(6.9f, 4.363f, z), new(6.9f, 4.405f, z), .057f, .006f, 24);
                trim.Rod(brass, new(6.9f, 3.132f, z), new(6.9f, 3.18f, z), .022f);
            }
            // Edge-lit rail above the acoustic wall. The screens retain
            // their authored slide and do not receive a second image.
            trim.Panel(charcoal, new(6.9f, 3.078f, -9.766f), new(2.53f, .046f, .131f), .012f, .004f);
            trim.Panel(light, new(6.9f, 3.054f, -9.724f), new(2.431f, .007f, .022f), .003f, .001f);
            if (roots.TryGetValue("F2_LivingCorridor", out var detail))
            {
                var screen = detail.Find("Meeting_ScreenSlideQuad");
                if (screen && screen.TryGetComponent<MeshRenderer>(out var display))
                {
                    var screenInk = keep.Own(new Material(display.sharedMaterial));
                    screenInk.EnableKeyword("_EMISSION");
                    screenInk.SetColor("_EmissionColor", new Color(2.83f, 3.04f, 2.92f));
                    display.sharedMaterial = screenInk;
                }
            }
            var plaque = room.Find("Sign_Meeting_Inside/Sign_Meeting_InsideSatinPlate");
            if (plaque && plaque.TryGetComponent<MeshRenderer>(out var label))
                label.sharedMaterial = Finish("Meeting enamel", 40, 54, 51, .08f, .31f, .24f);

            var blotter = Finish("Forest leather", 64, 86, 73, .02f, .24f, .065f);
            trim.Panel(blotter, new(13, .755f, -6.8f), new(1.2f, .451f, .010f), .021f, .003f, Flat);
            trim.Install(props, "Conference wall, suspension fittings and call desk");
            ClampPhone(props.Find("F2_Station_interview_light/interview_lightAim"));
            ClampPhone(props.Find("F2_Station_arena_light/arena_lightAim"));
        }

        private void ClampPhone(Transform swivel)
        {
            if (!swivel) return;
            var bridge = new ArchitecturalProfiles();
            bridge.Rod(charcoal, new(0, -.219f, 0), new(0, -.087f, 0), .008f);
            bridge.Rod(nickel, new(0, -.127f, 0), new(0, -.084f, 0), .011f);
            bridge.Panel(charcoal, new(0, -.083f, 0), new(.081f, .009f, .031f), .004f, .002f);
            foreach (int side in new[] { -1, 1 })
                bridge.Panel(charcoal, new(side * .037f, -.072f, 0), new(.006f, .022f, .03f), .003f, .001f);
            bridge.Install(swivel, "Phone clamp and telescopic stem");
        }
    }
}
