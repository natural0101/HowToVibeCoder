using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void Reception()
        {
            Refreshments();
            foreach (var root in hall.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "HR_Veronika_SanctuaryArchitecture") continue;
                Transform foyer = root.transform.Find("ReceptionIntakeFurniture");
                if (!foyer) break;
                // Two unrelated scaled coffee tables used to straddle the
                // edge of the carpet. Keep the document tray and the extant
                // counter blockers; a smaller pedestal fits on the runner.
                foreach (Transform item in foyer)
                    if (item.name == "f1_prop_coffee_table" && item.TryGetComponent<Renderer>(out var table))
                        table.enabled = false;

                foreach (int side in new[] { -1, 1 }) IntakePedestal(foyer, side);
                var pad = foyer.Find("memo_pad");
                if (pad) pad.localPosition = new Vector3(2.045f, .6723f, -.309f);
                var cup = foyer.Find("porcelain_cup");
                if (cup) cup.localPosition = new Vector3(2.245f, .6748f, -.30f);
                break;
            }

            // Keep the foliage clear of the board's pen rail and rear panel.
            foreach (Transform plant in hall.parent)
            {
                if (plant.name != "prop_concrete_plant" ||
                    (plant.localPosition - new Vector3(-2.6f, 0, 14.96f)).sqrMagnitude > .0001f) continue;
                plant.localScale *= .72f;
                plant.localPosition = new Vector3(-2.68f, 0, 14.932f);
            }
        }

        private void IntakePedestal(Transform foyer, int side)
        {
            Transform plinth = new GameObject(side < 0 ? "Document return" : "Desk draw").transform;
            plinth.SetParent(foyer, false);
            plinth.localPosition = new Vector3(side * 2.12f, 0, -.18f);
            var ped = new ArchitecturalProfiles();
            void Shelf(Material finish, float y, float height, float w, float depth, float r, float edge) =>
                ped.Panel(finish, new Vector3(0, y, 0), new Vector3(w, depth, height), r, edge, Flat, 9);
            Shelf(rubber, .029f, .012f, .302f, .291f, .084f, .003f);
            Shelf(bronze, .046f, .028f, .312f, .302f, .086f, .007f);
            Shelf(satin, .059f, .009f, .304f, .293f, .082f, .003f);
            Shelf(walnut, .288f, .451f, .236f, .226f, .057f, .014f);
            Shelf(bronze, .089f, .046f, .242f, .232f, .06f, .004f);
            Shelf(trim, .114f, .006f, .240f, .230f, .058f, .002f);
            Shelf(dark, .514f, .035f, .382f, .301f, .041f, .012f);
            Shelf(walnut, .571f, .101f, .458f, .376f, .048f, .012f);
            Shelf(bronze, .620f, .013f, .48f, .393f, .056f, .005f);
            Shelf(walnut, .6473f, .043f, .504f, .408f, .064f, .013f);
            // Recessed file drawer, lipped pull with a finger gap.
            ped.Panel(dark, new Vector3(0, .571f, -.187f), new Vector3(.35f, .078f, .009f), .012f, .003f);
            ped.Panel(walnut, new Vector3(0, .571f, -.190f), new Vector3(.342f, .071f, .011f), .011f, .004f);
            foreach (int i in new[] { -1, 1 })
            {
                Vector3 p = new Vector3(i * .056f, .571f, -.195f);
                ped.Rod(bronze, p, p + Vector3.back * .023f, .007f, .002f);
            }
            ped.Panel(satin, new Vector3(0, .571f, -.22f), new Vector3(.142f, .014f, .01f), .006f, .004f);
            if (side > 0) DeskDraw(ped, plinth);
            ped.Install(plinth, "Bullnose writing table");
        }

        private void DeskDraw(ArchitecturalProfiles ped, Transform plinth)
        {
            const float top = .6688f;
            Vector3 coaster = new(.125f, top, -.12f);
            ped.Rod(bronze, coaster, coaster + Vector3.up * .005f, .062f, .002f, 36);
            ped.Rod(rubber, coaster + Vector3.up * .0049f, coaster + Vector3.up * .006f, .057f, .0005f, 36);
            var head = hall.parent.Find("char_hr_veronika_slot_head");
            var crank = hall.parent.Find("char_hr_veronika_slot_lever");
            if (!head || !crank || !head.gameObject.activeSelf || !crank.gameObject.activeSelf) return;
            // Both pieces of the miniature were suspended behind the whiteboard,
            // 33 cm apart. The bottom recess is 16 mm below its GLB pivot.
            Vector3 block = new(0, top, .064f);
            ped.Panel(dark, block + Vector3.up * .007f, new Vector3(.31f, .229f, .014f), .034f, .005f, Flat);
            ped.Panel(trim, block + Vector3.up * .015f, new Vector3(.282f, .22f, .006f), .028f, .002f, Flat);
            head.position = plinth.TransformPoint(block + new Vector3(.009f, .034f, .011f));
            // Pivot centre from the existing 50 mm brass bearing. The
            // lever's innermost face is 4 mm proud of its imported origin.
            crank.position = head.TransformPoint(new Vector3(.12395f, .128f, 0));
        }
    }
}
