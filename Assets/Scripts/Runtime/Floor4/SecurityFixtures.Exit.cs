using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        internal const string ReportStock = "Archive record paper";

        // A load can restore the stamp before the directory's first Start.
        // Prepare the same reader-facing page in either order, once per desk.
        internal static void FitRecord(Transform desk)
        {
            if (!desk.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                filter.sharedMesh.name == ReportLectern.FittedName) return;
            ReportLectern.Fit(desk, desk.gameObject.AddComponent<ProfileResources>(), false);
        }

        private void Exit()
        {
            var frame = new ArchitecturalProfiles();
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 4;
                var sign = props.Find("F4_VerdictLabel" + side);
                if (!sign) continue;
                sign.SetPositionAndRotation(new(x, 1.39f, -22.18f), Quaternion.Euler(0, 180, 0));
                foreach (string part in new[] { "DeskFoot", "FoldedRear" })
                {
                    var tab = sign.Find(sign.name + part);
                    if (tab && tab.TryGetComponent<MeshRenderer>(out var lip)) lip.enabled = false;
                }
                var face = sign.Find(sign.name + "SatinPlate");
                if (face && face.TryGetComponent<MeshRenderer>(out var plate)) plate.sharedMaterial = enamel;
                frame.Panel(bronze, new(x, 1.39f, -22.193f), new(.714f, .182f, .021f), .023f, .005f);
                frame.Panel(black, new(x, 1.39f, -22.218f), new(.692f, .165f, .042f), .017f, .004f);
                frame.Panel(bronze, new(x, 1.079f, -21.724f), new(.701f, .014f, .005f), .006f, .002f);
                frame.Panel(black, new(x, 2.958f, -21.451f), new(.864f, .189f, .088f), .058f, .009f, Flat);
                frame.Panel(opal, new(x, 2.91f, -21.451f), new(.778f, .114f, .016f), .046f, .004f, Flat);
                Wash("Document light", new(x, 2.872f, -21.451f), new(x, 1.263f, -21.955f), 3.26f, 2.35f, 61f);
            }

            // The balcony hides the original marquee. Use the clear band
            // above the actual signal lens; leave its light and timers intact.
            var exit = props.Find("F4_LiftLabel");
            if (exit)
            {
                exit.position = new Vector3(0, 2.741f, -22.201f);
                frame.Panel(bronze, new(0, 2.741f, -22.213f), new(2.538f, .351f, .019f), .018f, .005f);
                frame.Panel(black, new(0, 2.741f, -22.241f), new(2.504f, .329f, .043f), .014f, .004f);
            }

            // Door shoes have 16 mm underneath. The runner sits below them,
            // not on the raised car floor. The return is behind the pockets.
            frame.Panel(black, new(0, .004f, -22.89f), new(2.406f, .121f, .01f), .009f, .002f, Flat);
            foreach (float z in new[] { -22.917f, -22.863f })
                frame.Panel(nickel, new(0, .01f, z), new(2.403f, .024f, .005f), .01f, .001f, Flat);
            frame.Panel(nickel, new(0, .055f, -22.958f), new(2.396f, .109f, .023f), .012f, .004f);
            frame.Panel(bronze, new(0, .111f, -22.984f), new(2.396f, .061f, .005f), .016f, .001f, Flat);

            // The control panel was floating in the reveal. Tie it into the
            // inside wall and close the horizontal gap behind the rear rail.
            frame.Panel(black, new(-1.52f, 1.38f, -23.199f), new(.215f, .563f, .235f), .033f, .009f);
            frame.Panel(bronze, new(-1.52f, 1.38f, -23.312f), new(.233f, .59f, .019f), .032f, .005f);
            frame.Panel(black, new(0, 1.346f, -27.456f), new(8.452f, .143f, .134f), .024f, .004f);
            frame.Install(hall, "Archive counter and lift joinery");
        }
    }
}
