using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private void Washroom()
        {
            var room = Room("Zone_02_RestroomWC");
            if (!room) return;
            var trim = new ArchitecturalProfiles();
            for (int i = 0; i < 4; ++i)
            {
                if (!Retire(room, "WC_StallLeg_" + i)) continue;
                float z = -13.65f + i * 1.5f;
                Vector3 p = new(-9.95f, 0, z);
                trim.Rod(charcoal, p + Vector3.up * .028f, p + Vector3.up * .034f, .046f);
                trim.Rod(nickel, p + Vector3.up * .033f, p + Vector3.up * .051f, .043f, .004f);
                trim.Rod(nickel, p + Vector3.up * .044f, p + Vector3.up * .169f, .02f);
                trim.Panel(nickel, p + Vector3.up * .167f, new(.078f, .012f, .052f), .005f, .002f);
            }

            // Fit to the clear aperture at full throw and at rest. Existing
            // pivots, lever assemblies, rubber seals and door hits are kept.
            for (int i = 0; i < 3; ++i)
            {
                var hinge = room.Find("WC_StallDoorPivot_" + i);
                if (!hinge) continue;
                var panel = hinge.Find("WC_StallDoor_" + i);
                if (!panel || !panel.TryGetComponent<MeshRenderer>(out var old)) continue;
                var hpl = old.sharedMaterial;
                old.enabled = false;
                var leaf = new ArchitecturalProfiles();
                leaf.Panel(hpl, new(0, 1.16f, .499f), new(.954f, 1.94f, .04f), .008f, .003f, Across);
                leaf.Panel(nickel, new(0, .254f, .499f), new(.941f, .105f, .0418f), .007f, .002f, Across);
                leaf.Install(hinge, "Radiused stall panel with kick plate");
            }
            // The dark outlet is recessed into a folded stainless throat.
            trim.Panel(nickel, new(-6.18f, 1.07f, -6.241f), new(.184f, .025f, .085f), .009f, .004f);
            trim.Panel(charcoal, new(-6.18f, 1.059f, -6.242f), new(.168f, .011f, .046f), .005f, .002f);
            trim.Panel(enamel, new(-8.7f, .844f, -6.095f), new(4.197f, .092f, .013f), .006f, .002f);
            trim.Panel(enamel, new(-8.7f, .893f, -6.104f), new(4.193f, .013f, .031f), .006f, .003f);
            trim.Panel(timber, new(-8.7f, .685f, -6.095f), new(4.113f, .225f, .014f), .005f, .002f);
            var bin = room.Find("WC_TrashBin");
            if (bin) Glides(bin, .028f / bin.localScale.y, .023f, .27f);
            trim.Install(props, "Stall ferrules, vanity return and dryer duct");
        }
    }
}
