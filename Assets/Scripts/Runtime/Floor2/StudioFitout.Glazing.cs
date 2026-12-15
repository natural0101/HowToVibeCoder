using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private void Glazing()
        {
            if (roots.TryGetValue("F2_ArchGlazing_Overhaul", out var glazing))
                foreach (Transform bay in glazing)
                    if (bay.name.StartsWith("Door_")) Frame(bay);

            if (roots.TryGetValue("Floor2_ArchitecturalOverhaul", out var rooms))
            {
                RestroomEntrance(rooms);
                foreach (Transform room in rooms)
                foreach (Transform sign in room)
                {
                    if (sign.name == "Sign_Kitchen_Entry")
                    {
                        HangingSign(sign);
                        continue;
                    }
                    float distance = sign.name switch
                    {
                        "Sign_Corridor_Reception" or "Sign_Corridor_Meeting" or
                            "Sign_EastOS_NorthDoor" or "Sign_EastOS_BossDoor" => .037f,
                        "Sign_Corridor_Lounge" => .022f,
                        "Sign_Corridor_WC" => .031f,
                        "Sign_Kitchen_Back" => .034f,
                        "Sign_WestOS_North" or "Sign_WestOS_South" => .057f,
                        "Sign_Archive_Print" => .067f,
                        "Sign_Lounge_Zone" => .05f,
                        "Sign_WC_Inside" => .02f,
                        _ => 0
                    };
                    if (distance > 0) StandOffs(sign, distance);
                }
            }
            StandOffs(props.Find("F2_ArchiveLabel"), .021f);
            StandOffs(props.Find("F2_InterviewLabel"), .027f);
            PrivacyReturn();
        }

        private void Frame(Transform bay)
        {
            Transform glass = bay.Find("Transom_Glass");
            if (!glass || !bay.Find("Header_Transom") || glass.GetComponent<Collider>()) return;
            // Dimension the daylight opening between the original lintel and
            // the underside of the opaque door portal, not the room ceiling.
            glass.localPosition = new Vector3(0, 2.93f, 0);
            glass.localScale = new Vector3(.016f, .445f, 2.30f);
            var p = new ArchitecturalProfiles();
            foreach (int side in new[] { -1, 1 })
            {
                float edge = side * 1.177f;
                p.Panel(charcoal, new(0, 2.93f, edge), new(.071f, .47f, .085f), .006f, .003f, Across);
                p.Panel(nickel, new(0, 2.93f, side * 1.142f), new(.018f, .447f, .031f), .004f, .0015f, Across);
                p.Panel(charcoal, new(0, 2.93f + side * .222f, 0), new(2.293f, .028f, .047f), .004f, .002f, Across);

                // Upper and lower shoes meet the actual pivot, not the centre
                // of the plate fixed to the rotated leaf.
                var pivot = bay.Find(side < 0 ? "GlassLeafPivot_S" : "GlassLeafPivot_N");
                if (!pivot) continue;
                var axis = pivot.localPosition;
                void Pin(float bottom, float top, float radius, Material finish)
                {
                    p.Rod(finish, axis + Vector3.up * bottom, axis + Vector3.up * top, radius, .002f, 20);
                }
                Pin(2.582f, 2.628f, .015f, nickel);
                Pin(2.61f, 2.625f, .029f, brass);
                Pin(2.591f, 2.604f, .023f, charcoal);
                Pin(.001f, .032f, .015f, nickel);
                Pin(.001f, .019f, .031f, brass);
                Pin(.018f, .024f, .022f, charcoal);
            }
            // Low threshold bridges the 15 mm change of floor at the two
            // wood-finished lounges. Do not shift the interactive walk plane.
            bool oak = bay.name is "Door_Lounge" or "Door_Reception";
            float thickness = oak ? .018f : .005f;
            p.Panel(nickel, new(0, thickness * .5f, 0), new(.106f, 2.195f, thickness), .01f, .005f, Flat);
            p.Install(bay, "Transom channel and pivot sockets");
        }

        private void StandOffs(Transform sign, float depth)
        {
            if (!sign) return;
            // Both recesses face away from the luminous ceiling. Give their
            // existing porcelain faces the same modest fill as the lift sign.
            if (sign.name is "F2_InterviewLabel" or "Sign_EastOS_NorthDoor")
            {
                var face = sign.Find(sign.name + "SatinPlate");
                if (face && face.TryGetComponent<MeshRenderer>(out var plate))
                    plate.sharedMaterial = Finish("Opal directory", 232, 224, 201, .07f, .34f, .32f);
            }
            var p = new ArchitecturalProfiles();
            int pins = 0;
            foreach (Transform fastener in sign)
            {
                if (!fastener.name.EndsWith("Fastener")) continue;
                Vector3 start = new Vector3(fastener.localPosition.x, fastener.localPosition.y, .0028f);
                Vector3 end = start + Vector3.forward * depth;
                p.Rod(nickel, start, end + Vector3.forward * .001f, .008f, .001f, 12);
                p.Rod(charcoal, end - Vector3.forward * .004f, end + Vector3.forward * .001f, .014f, .001f, 16);
                pins++;
            }
            if (pins > 0) p.Install(sign, "Enamel mounting barrels");
        }

        private void HangingSign(Transform sign)
        {
            var p = new ArchitecturalProfiles();
            p.Panel(charcoal, new(0, 0, .018f), new(2.312f, .265f, .032f), .019f, .005f);
            p.Panel(brass, new(0, 0, .035f), new(2.286f, .241f, .005f), .016f, .002f);
            p.Panel(timber, new(0, 0, .038f), new(2.248f, .205f, .006f), .014f, .002f);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 at = new(side * .85f, 0, .018f);
                p.Rod(charcoal, at + Vector3.up * .127f, at + Vector3.up * .947f, .011f);
                p.Rod(brass, at + Vector3.up * .129f, at + Vector3.up * .175f, .022f);
                p.Rod(nickel, at + Vector3.up * .922f, at + Vector3.up * .96f, .054f, .004f, 24);
            }
            p.Install(sign, "Cafe sign suspension");
        }

        // The arena's sliding door pocket ends 380 mm from the west wall.
        // Set the 1.4 m opening BEFORE the pocket instead of in its blind
        // alley. The only solid elements moved are the two adjoining wall
        // sections and their own lintel. Leave the seals and door travel alone.
        private void RestroomEntrance(Transform rooms)
        {
            var wc = rooms.Find("Zone_02_RestroomWC");
            var hall = rooms.Find("Zone_00_CentralSpine");
            if (!wc || !hall || !roots.TryGetValue("Floor2_HR_Architecture", out var arch)) return;
            var south = wc.Find("WC_WallEast_S");
            var north = wc.Find("WC_WallEast_N");
            var head = wc.Find("WC_WallEast_Header");
            if (!south || !north || !head || Mathf.Abs(head.position.z + 10) > .005f) return;

            const float entry = -7.5f;
            void Place(Transform t, float z, float length = 0)
            {
                if (!t) return;
                Vector3 pos = t.position;
                t.position = new Vector3(pos.x, pos.y, z);
                if (length > 0) t.localScale = new Vector3(t.localScale.x, t.localScale.y, length);
                if (t.TryGetComponent<MeshRenderer>(out var surface))
                {
                    surface.lightmapIndex = -1;
                    surface.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                }
            }

            Place(south, -11.1f, 5.8f);
            Place(north, -6.4f, .8f);
            Place(head, entry, 1.4f);
            Place(wc.Find("WC_WallEastTile_S"), -11.1f, 5.78f);
            Place(wc.Find("WC_WallEastTile_N"), -6.4f, .78f);
            Place(wc.Find("WC_DoorFrame_L"), entry - .72f);
            Place(wc.Find("WC_DoorFrame_R"), entry + .72f);
            Place(wc.Find("WC_DoorFrame_Top"), entry);
            Place(hall.Find("Sign_Corridor_WC"), entry);
            Place(hall.Find("SpineBase_W3"), -6.641f, .218f);
            Place(hall.Find("SpineBase_W3_Brass"), -4.58f, 4.34f);
            foreach (Transform door in arch)
                if (door.name == "f2_door_portal" && Mathf.Abs(door.position.x + 4f) < .01f &&
                    Mathf.Abs(door.position.z + 10f) < .01f)
                    Place(door, entry);

            var p = new ArchitecturalProfiles();
            // The edging runs from the new portal to the fixed glass return.
            p.Panel(nickel, new(-3.901f, .079f, -9.405f), new(2.292f, .133f, .036f), .006f, .003f, Across);
            p.Panel(brass, new(-3.898f, .148f, -9.405f), new(2.292f, .006f, .042f), .002f, .002f, Across);
            p.Panel(nickel, new(-3.901f, .079f, -11.071f), new(.673f, .133f, .036f), .006f, .003f, Across);
            p.Panel(brass, new(-3.898f, .148f, -11.071f), new(.673f, .006f, .042f), .002f, .002f, Across);
            p.Panel(nickel, new(-3.965f, .014f, entry), new(.126f, 1.376f, .029f), .012f, .008f, Flat);
            p.Panel(charcoal, new(-3.931f, 2.507f, entry), new(1.506f, .072f, .118f), .008f, .003f, Across);
            p.Panel(light, new(-3.917f, 2.469f, entry), new(.043f, 1.302f, .009f), .004f, .003f, Flat);
            p.Install(props, "Recessed washroom portal");
        }

        private void PrivacyReturn()
        {
            if (!roots.TryGetValue("DepartmentArenaAuthored", out var arena)) return;
            foreach (Transform panel in arena)
            {
                if (panel.name != "FixedGlazing" || Mathf.Abs(panel.position.x + 3.907f) > .01f ||
                    Mathf.Abs(panel.position.z + 10.6243f) > .01f) continue;
                // Keep the entire footprint of the partition. Split it at the
                // WC wall: glass on the arena side, opaque return inside, both
                // seated against the partition. Neither end post nor collider moves.
                var p = new ArchitecturalProfiles();
                foreach (Transform part in panel)
                {
                    if (part.name is not ("Glazing" or "HorizontalFrame" or "KickPlate")
                        || part.GetComponent<Collider>()) continue;
                    var size = part.localScale;
                    var center = part.localPosition;
                    const float cut = .049f;
                    float end = center.x + size.x * .5f;
                    part.localScale = new Vector3(end - cut, size.y, size.z);
                    part.localPosition = new Vector3((end + cut) * .5f, center.y, center.z);
                }
                p.Panel(charcoal, new(.041f, 0, 0), new(.111f, 3.152f, .158f), .009f, .005f);
                p.Panel(nickel, new(-.069f, 0, 0), new(.206f, 3.15f, .145f), .01f, .004f);
                p.Panel(charcoal, new(-.227f, 0, 0), new(.132f, 3.15f, .15f), .009f, .004f);
                p.Panel(enamel, new(-.561f, 0, 0), new(.577f, 3.069f, .072f), .012f, .006f);
                p.Panel(nickel, new(-.56f, 1.539f, 0), new(.614f, .071f, .119f), .007f, .003f);
                p.Panel(nickel, new(-.56f, -1.488f, 0), new(.614f, .138f, .119f), .007f, .003f);
                p.Install(panel, "Jamb and privacy screen");
                break;
            }
        }
    }
}
