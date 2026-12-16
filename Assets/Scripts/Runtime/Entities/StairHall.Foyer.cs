using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void Foyer()
        {
            Transform entry = hall.parent.Find("Floor1_OfficeEntranceFacade");
            if (!entry || !entry.Find("OfficeDoorLeaf_L") || !entry.Find("OfficeDoorLeaf_R")) return;
            Material carpet = null;
            foreach (Transform item in entry)
            {
                if (!item.TryGetComponent<Renderer>(out var part)) continue;
                switch (item.name)
                {
                    case "OfficeDoor_JambL": case "OfficeDoor_JambR": case "OfficeDoor_HeadFrame":
                    case "OfficeDoorStile_L": case "OfficeDoorStile_R":
                    case "OfficeDoorPullBar_L": case "OfficeDoorPullBar_R":
                    case "EntranceSconceBody_L": case "EntranceSconceBody_R":
                    case "EntranceSconceGlow_L": case "EntranceSconceGlow_R":
                        part.enabled = false;
                        break;
                    case "FoyerSideSolidWall_West": case "FoyerSideSolidWall_East":
                        FitWallReturn(entry, Mathf.Sign(item.localPosition.x));
                        part.enabled = false;
                        break;
                    case "OfficeDoor_WelcomeMat":
                        carpet = part.sharedMaterial;
                        part.enabled = false;
                        break;
                }
            }

            var metal = new ArchitecturalProfiles();
            // The mat seats inside a rounded bronze retainer. Leave a clean
            // strip of the stone field between it and the lift medallion.
            if (carpet)
            {
                metal.Panel(bronze, new Vector3(0, .005f, 4.612f), new Vector3(3.536f, .854f, .01f),
                    .133f, .0049f, Flat, 10);
                metal.Panel(satin, new Vector3(0, .0105f, 4.612f), new Vector3(3.508f, .836f, .006f),
                    .119f, .0029f, Flat, 10);
                metal.Panel(carpet, new Vector3(0, .013f, 4.612f), new Vector3(3.477f, .807f, .009f),
                    .106f, .004f, Flat, 10);
                foreach (float z in new[] { 5.056f, 5.34f })
                    metal.Panel(dark, new Vector3(0, .0203f, z), new Vector3(3.414f, .016f, .002f),
                        .007f, .0009f, Flat, 4);
                metal.Panel(satin, new Vector3(0, .0118f, 5.369f), new Vector3(3.554f, .02f, .022f),
                    .009f, .006f, Flat, 5);
            }
            // The broad radius belongs to the hall face. The inside rebate
            // has a tighter radius to clear the top corner of the open glass.
            void Casing(Material m, float r, float start, float end, float a, float b, float lip) =>
                metal.Arch(m, new Vector3(0, 0, 5.20f), 3.584f, 2.623f, r, start, end, a, b, lip);
            Casing(dark, .066f, 0, .127f, -.125f, .176f, .009f);
            Casing(walnut, .227f, 0, .15f, -.203f, -.112f, .011f);
            Casing(bronze, .227f, .117f, .167f, -.22f, -.136f, .01f);
            Casing(satin, .227f, .021f, .045f, -.215f, -.196f, .006f);
            Casing(light, .227f, .052f, .059f, -.206f, -.196f, .003f);
            Casing(satin, .066f, .074f, .095f, .169f, .181f, .004f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 1.75f;
                MarkGlass(entry.Find(side < 0 ? "OfficeDoorLeaf_L" : "OfficeDoorLeaf_R"));
                // The hardware is carried by the frame, never by the
                // breakable pane. Its original intact/fracture pair is kept.
                metal.Panel(dark, new Vector3(x, 1.30f, 6.32f), new Vector3(.085f, 2.58f, .07f), .017f, .008f, Across);
                metal.Panel(bronze, new Vector3(x, 1.3f, 6.361f), new Vector3(.051f, 2.55f, .013f), .011f, .005f);
                metal.Panel(dark, new Vector3(x, 1.3f, 5.324f), new Vector3(.064f, 2.58f, .064f), .01f, .007f, Across);
                metal.Panel(dark, new Vector3(x, .094f, 5.816f), new Vector3(.955f, .146f, .046f), .009f, .005f, Across);
                metal.Panel(satin, new Vector3(x, .052f, 5.816f), new Vector3(.953f, .042f, .052f), .007f, .006f, Across);
                metal.Panel(dark, new Vector3(x, 2.537f, 5.816f), new Vector3(.956f, .111f, .046f), .011f, .006f, Across);
                // Three barrels with fixed hinge plates on the jamb.
                foreach (float y in new[] { .273f, 1.338f, 2.355f })
                {
                    Vector3 pin = new Vector3(side * 1.784f, y, 5.355f);
                    metal.Panel(bronze, new Vector3(side * 1.815f, y, 5.366f), new Vector3(.068f, .14f, .029f), .012f, .005f);
                    metal.Rod(satin, pin - Vector3.up * .092f, pin + Vector3.up * .092f, .019f, .004f);
                    metal.Rod(dark, pin - Vector3.up * .031f, pin + Vector3.up * .031f, .021f, .002f);
                }
                // Opposed, bracketed pulls bolted to a common steel stile.
                foreach (int face in new[] { -1, 1 })
                {
                    float gripX = x + face * .084f;
                    Vector3 grip = new Vector3(gripX, 1.126f, 6.171f);
                    metal.Rod(satin, grip + Vector3.down * .472f, grip + Vector3.up * .472f, .019f, .008f, 24, 3);
                    foreach (float level in new[] { .738f, 1.514f })
                    {
                        Vector3 boss = new Vector3(x + face * .028f, level, 6.317f);
                        Vector3 crook = new Vector3(gripX, level, 6.317f);
                        metal.Rod(bronze, boss, boss + Vector3.right * (face * .024f), .031f, .005f, 20);
                        metal.Rail(mat: satin, path: Fillet(new System.Collections.Generic.List<Vector3>
                            { boss, crook, new Vector3(gripX, level, grip.z) }, .024f), axis: Vector3.up, radius: .011f);
                    }
                }
                // Opal tubes on the existing light centres; the wall plates
                // bridge the gap to the stone and carry both end caps.
                float center = side < 0 ? -2.42f : 2.55f;
                metal.Panel(bronze, new Vector3(center, 2.02f, 5.038f), new Vector3(.178f, 1.076f, .051f),
                    .086f, .014f, default, 9);
                Vector3 lamp = new Vector3(center, 2.02f, 4.944f);
                metal.Rod(light, lamp + Vector3.down * .407f, lamp + Vector3.up * .407f, .041f, .006f, 24);
                foreach (int dir in new[] { -1, 1 })
                {
                    Vector3 cap = lamp + Vector3.up * (.416f * dir);
                    metal.Rod(dark, cap - Vector3.up * .029f, cap + Vector3.up * .029f, .048f, .006f, 24);
                    metal.Rod(satin, cap, cap + Vector3.forward * .081f, .023f);
                }
            }
            // Contactless reader: recessed face and angled slot. The live
            // indicator and its material remain owned by the original prop.
            metal.Panel(bronze, new Vector3(2.18f, 1.28f, 5.056f), new Vector3(.174f, .263f, .018f), .033f, .008f);
            metal.Panel(rubber, new Vector3(2.18f, 1.265f, 5.013f), new Vector3(.105f, .116f, .012f), .021f, .005f);
            metal.Panel(satin, new Vector3(2.18f, 1.217f, 5.006f), new Vector3(.088f, .012f, .015f), .005f, .003f);
            metal.Install(entry, "Foyer / walnut portal and glazed leaves", renderOnly: true);
            FloorInsets(entry);
        }

        // Continue the lobby's stone courses, recessed dado and picture rail
        // right up to the shutter jamb. The office side runs another 280 mm
        // behind the perpendicular stone wall. No duplicate wall faces.
        private void FitWallReturn(Transform parent, float side)
        {
            var panel = new ArchitecturalProfiles();
            for (int face = -1; face <= 1; face += 2)
            {
                float end = face > 0 ? 5.34f : 5.06f;
                void Course(Material mat, float lo, float hi, float thick, float bead,
                    float start = 3.30f, float finish = 0)
                {
                    if (finish == 0) finish = end;
                    var at = new Vector3(side * (9.6f + face * thick * .5f), (hi + lo) * .5f,
                        (finish + start) * .5f);
                    panel.Panel(mat, at, new Vector3(finish - start, hi - lo, thick),
                        bead * 1.4f, bead, Across);
                }
                Course(dark, 0, .16f, .15f, .005f);
                Course(walnut, .16f, 1.18f, .108f, .004f);
                Course(bronze, 1.18f, 1.25f, .155f, .005f);
                Course(stone, 1.25f, 4.1f, .12f, .004f);
                Course(dark, 4.1f, 4.152f, .142f, .003f);
                Course(bronze, 4.152f, 4.2f, .16f, .003f);
                for (int i = 0; i < 2; i++)
                {
                    float z = 3.75f + .9f * i;
                    panel.Panel(walnut, new Vector3(side * (9.6f + face * .118f), .67f, z),
                        new Vector3(.048f, 1.02f, .024f), .005f, .003f, Across);
                }
            }
            panel.Install(parent, side < 0 ? "West stone return" : "East stone return");
        }

        private void MarkGlass(Transform leaf)
        {
            var pane = leaf.GetComponent<EnvironmentFX.BreakableGlassPanel>();
            if (!pane || !pane.Intact || pane.Intact.transform.Find("FrostedAmberCautionBand")) return;
            // Keep the film with the intact piece. A rebuild that already
            // supplied a privacy band doesn't need the replacement.
            var stripe = new ArchitecturalProfiles();
            stripe.Panel(glass, new Vector3(0, .143f, 0), new Vector3(.929f, .059f, .012f), .008f, .001f);
            stripe.Panel(satin, new Vector3(0, .189f, 0), new Vector3(.929f, .009f, .012f), .004f, .001f);
            var part = stripe.Install(leaf, "FrostedAmberCautionBand", false);
            part.GetComponent<MeshRenderer>().sortingOrder = 1;
            part.transform.SetParent(pane.Intact.transform, true);
        }

        private void FloorInsets(Transform entry)
        {
            foreach (var root in entry.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Architecture") continue;
                Transform core = root.transform.Find("CentralElevatorCore");
                Transform runner = root.transform.Find("SouthLobbyRunner");
                if (!core || !runner) break;
                // Match the north medallion. The emblem is an inlay, not a
                // raised step. Keep the original material for carpet footfalls.
                foreach (Transform part in core)
                {
                    if (part.name == "elevator_floor_medallion" && part.localPosition.z > 0)
                    {
                        var scale = part.localScale;
                        scale.y = .025f;
                        part.localScale = scale;
                        var pos = part.localPosition;
                        pos.y = .0002f;
                        part.localPosition = pos;
                    }
                    if (part.name == "RunnerGoldInlay" && part.localPosition.z > 0)
                    {
                        float x = part.position.x;
                        float width = part.localScale.x;
                        part.localScale = new Vector3(width, .002f, 9.91f);
                        part.position = new Vector3(Mathf.Sign(x) * (width > .03f ? 2.254f : 2.145f), .0233f, 10.335f);
                    }
                }
                runner.localScale = new Vector3(4.6f, .022f, 9.922f);
                runner.position = new Vector3(0, .012f, 10.339f);
                break;
            }
        }
    }
}
