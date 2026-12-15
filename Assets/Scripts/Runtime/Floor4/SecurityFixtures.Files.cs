using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        private void Files()
        {
            var p = new ArchitecturalProfiles();
            for (int i = 0; i < 5; i++)
            {
                float y = .19f + .39f * i;
                foreach (float x in new[] { -.23f, .10f })
                    p.Rod(nickel, new(x, y, .310f), new(x, y, .323f), .012f);
                p.Rod(black, new(-.37f, y + .13f, .31f), new(-.37f, y + .13f, .323f), .016f);
                p.Panel(enamel, new(.22f, y + .11f, .3227f), new(.166f, .042f, .0039f), .006f, .001f);
            }
            // Folded back panels are visible on both sides of the archive
            // aisles. Leave the existing four corner feet and side skins clear.
            p.Panel(nickel, new(0, 1.073f, -.281f), new(.944f, 2.026f, .008f), .014f, .002f);
            p.Panel(black, new(0, 1.073f, -.286f), new(.913f, 1.986f, .009f), .024f, .002f);
            for (int i = 0; i < 2; i++)
                p.Panel(nickel, new(0, .591f + i * .962f, -.29f),
                    new(.847f, .925f, .011f), .054f, .004f, default, 6, 2);
            var sockets = Fitting(p, "Drawer bosses and ticket stock");
            foreach (var root in new[] { props, hall })
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                {
                    if (item.name == "f4_archive_cabinet")
                        sockets(item);
                    else if (item.name == "intake_folders")
                    {
                        float drop = item.position.y is > 1.021f and < 1.04f ? item.position.y - 1.02f : 0;
                        // Re-seat the two folders and clipboard, leaving their
                        // existing collider and its parent transform untouched.
                        foreach (Transform page in item)
                        {
                            float slip = page.name switch
                            {
                                "Folder.001" or "Documents.001" => .0005f,
                                "Clipboard" or "Clip" => .0015f,
                                _ => 0
                            };
                            page.position -= Vector3.up * (slip + drop);
                        }
                    }
                }

            var guard = new ArchitecturalProfiles();
            foreach (Transform item in hall)
            {
                if (item.name != "f3_server_cage") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 On(float x, float y, float z) => item.TransformPoint(side * x, y, z);
                    guard.Panel(black, On(1.4375f, 1.5f, 0), new(.016f, 2.948f, .033f), .005f, .002f, item.rotation);
                    guard.Panel(nickel, On(1.395f, 1.45f, .036f), new(.127f, .366f, .053f), .014f, .005f, item.rotation);
                    guard.Panel(black, On(1.35f, 1.45f, .065f), new(.035f, .342f, .014f), .009f, .003f, item.rotation);
                }
            }

            var terminal = props.Find("upgrade_terminal");
            if (terminal)
            {
                guard.Panel(black, terminal.TransformPoint(0, 1.16125f, -.05f),
                    new(.19f, .17f, .004f), .015f, .001f, terminal.rotation * Flat);
                guard.Panel(black, terminal.TransformPoint(-.2f, 1.19875f, .16f),
                    new(.082f, .092f, .004f), .009f, .001f, terminal.rotation * Flat);
                guard.Panel(nickel, terminal.TransformPoint(-.2109f, 1.2636f, -.01f),
                    new(.019f, .005f, .0023f), .002f, .0006f, terminal.rotation);
            }

            // The western two tiles used to slice through the sliding gate
            // and the glazing. Keep their vent and move the light strip
            // onto the shortened tile, clear of the existing dome.
            foreach (Transform item in hall)
            {
                if (item.name is not ("f2_ceiling_plain" or "f4_service_ceiling") ||
                    Mathf.Abs(item.position.x + 14f) > .001f || Mathf.Abs(item.position.y - 3.35f) > .001f ||
                    !item.TryGetComponent<MeshRenderer>(out var surface)) continue;
                // Static batching may merge these emitters with the rest of
                // the floor. Retire only these two renderers, never rewrite
                // the combined scene mesh or another ceiling bay.
                var finish = surface.sharedMaterials;
                bool vent = item.name == "f4_service_ceiling";
                if (finish.Length < (vent ? 3 : 1)) continue;
                surface.enabled = false;
                guard.Panel(finish[0], new(-14.89f, 3.35f, item.position.z),
                    new(2.22f, 4, .12f), .003f, .002f, Flat);
                if (!vent) continue;
                guard.Panel(finish[1], new(-15.1f, 3.272f, -7.10f), new(.60f, .60f, .036f),
                    .037f, .006f, Flat);
                for (int i = 0; i < 6; i++)
                    guard.Panel(finish[0], new(-15.1f, 3.247f, -7.31f + i * .084f),
                        new(.50f, .042f, .016f), .014f, .005f, Flat);
                guard.Panel(finish[1], new(-14.125f, 3.277f, -6), new(.18f, 2.4f, .026f),
                    .022f, .006f, Flat);
                guard.Panel(finish[2], new(-14.125f, 3.26f, -6), new(.12f, 2.32f, .014f),
                    .021f, .004f, Flat);
                Wash("West gate wash", new(-14.125f, 3.22f, -6), new(-13.764f, 1.07f, -7), 5f, 4.03f, 92f);
            }

            void Fascia(float x, float y, float z, float length, int side)
            {
                guard.Panel(black, new(x, y, z), new(length, .138f, .021f), .009f, .003f, Across);
                foreach (float dy in new[] { -.063f, .063f })
                    guard.Panel(nickel, new(x + .024f * side, y + dy, z), new(length, .012f, .068f), .005f, .003f, Across);
            }
            Fascia(-13.776f, 3.35f, -8, 8, -1);
            Fascia(13.996f, 3.45f, -12, 12, 1);
            guard.Install(hall, "Soffit channels, partition seals and terminal feet");
        }
    }
}
