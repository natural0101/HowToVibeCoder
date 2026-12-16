using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FitPortals(Transform architecture)
        {
            CrownShaft(architecture);
            FinishNorthCar(architecture);
            // Complete the interior openings at the existing stone and glass
            // datums. The four leaves, readers, signs and solids are untouched.
            var bay = architecture.Find("WallBay_16_north_partition_inner");
            if (!bay) return;
            Material Surface(string name, Material fallback)
            {
                var t = bay.Find(name);
                if (t && t.TryGetComponent<MeshRenderer>(out var r) && r.sharedMaterial) return r.sharedMaterial;
                return fallback;
            }
            var glass = Surface("TintedOfficeGlass", _ink);
            var steel = Surface("TransomRail", _shell);
            var timber = Resources.Load<Material>("LiftVeneer");
            if (!timber) timber = _shell;
            for (int i = 0; i < 4; ++i)
            {
                var leaf = architecture.Find("TechDoor_" + i);
                if (!leaf || !architecture.Find("DoorSteppedCap_" + i)) continue;
                bool north = i >= 2;
                var frame = Node(architecture, "Portal lining " + i, leaf.position);
                var joinery = new ArchitecturalProfiles();
                var screen = new ArchitecturalProfiles();
                void Piece(Material m, float x, float y, float z, float w, float h, float d, float r = .009f)
                    => joinery.Panel(m, new Vector3(x, y, z), new Vector3(w, h, d), r, .004f);
                float top = north ? 4.1f : 4.44f;
                float z = north ? 0 : .055f;
                for (int side = -1; side <= 1; side += 2)
                {
                    bool elbow = i == 0 && side < 0;
                    float width = elbow ? .151f : .103f;
                    float x = side * (1.25f - width * .5f + (elbow ? .056f : .006f));
                    Piece(_shell, x, 1.612f, z, width, 3.224f, .294f);
                    Piece(_trim, x, 1.611f, z - .148f, .018f, 3.18f, .01f);
                    Piece(_trim, x, 1.611f, z + .148f, .018f, 3.18f, .01f);
                    Piece(steel, x, .086f, z, width + .007f, .172f, .318f);
                    if (elbow)
                        Piece(timber, -1.244f, 2.249f, -.295f, .119f, 4.498f, .414f);
                }
                Piece(_shell, 0, 2.819f, 0, 2.326f, .027f, .31f);
                Piece(_shell, 0, 3.249f, z, 2.511f, .058f, .25f);
                // Recessed plaque pad contacts both the original nuts and frieze.
                Piece(_ink, 0, 3.025f, north ? .163f : -.163f, 1.326f, .253f, .011f, .012f);
                float h = top - 3.28f;
                Piece(timber, 0, top - h / 2, z, 2.514f, h + .006f, .218f);
                // An inset acoustic grille, backed on both sides. The small
                // original north indicator remains proud of its brass bezel.
                for (int side = -1; side <= 1; side += 2)
                {
                    Piece(_shell, 0, top - .369f, z + side * .11f, 2.238f, .54f, .024f, .028f);
                    for (int blade = 0; blade < 6; blade++)
                        Piece(timber, 0, top - .179f - blade * .076f, z + side * .126f,
                            2.145f, .044f, .035f, .011f);
                }
                if (north)
                {
                    Piece(_trim, 0, 3.383f, .137f, .502f, .205f, .082f, .024f);
                    Piece(steel, 0, 3.383f, .172f, .48f, .185f, .012f, .017f);
                    Piece(_shell, 0, 4.127f, 0, 2.512f, .054f, .284f);
                    Piece(_trim, 0, 4.177f, 0, 2.516f, .046f, .319f);
                    foreach (float y in new[] { 4.228f, 5.29f, 5.622f })
                        Piece(steel, 0, y, 0, 2.506f, .055f, .072f);
                    for (int mullion = -1; mullion <= 1; ++mullion)
                        Piece(steel, mullion * 1.246f, 4.926f, 0, .048f, 1.35f, .062f);
                    screen.Panel(glass, new Vector3(0, 4.928f, 0), new Vector3(2.473f, 1.39f, .022f), .008f, .002f);
                    screen.Install(frame, "Office borrowed light", false);
                }
                else
                {
                    Piece(_shell, 0, 4.468f, z, 2.51f, .057f, .264f);
                    Piece(_trim, 0, 4.489f, z, 2.52f, .019f, .286f);
                }
                joinery.Install(frame, "Rebated stiles and head", renderOnly: true);
            }

            // The eastern planter was half sunk into the end of the HR wall.
            foreach (Transform item in transform)
                if (item.name == "prop_concrete_plant" &&
                    (item.position - new Vector3(2.74f, 0, 15.62f)).sqrMagnitude < .001f &&
                    !item.GetComponentInChildren<Collider>())
                    item.position = new Vector3(2.693f, 0, 15.04f);
        }

        private void CrownShaft(Transform architecture)
        {
            var lintel = architecture.Find("CentralElevatorCore/ElevatorCoreWall_2_portal_lintel");
            var wall = transform.Find("Floor1_OfficeEntranceFacade/OfficeWall_West_SolidWall");
            if (!lintel || !wall || !wall.TryGetComponent<MeshRenderer>(out var surface) || !surface.sharedMaterial)
                return;
            var stone = LocalFinish(surface.sharedMaterial);
            stone.SetTextureScale("_BaseMap", Vector2.one * .52f);
            stone.SetColor("_BaseColor", new Color32(235, 218, 196, 255));
            stone.SetFloat("_Metallic", .035f);
            stone.SetFloat("_Smoothness", .34f);
            var trim = Finish(new Color32(176, 140, 92, 255), true);
            var crown = Node(architecture, "Shaft overrun", new Vector3(0, 7.145f, -8.5f));
            var face = new ArchitecturalProfiles();
            // The lift facade stops at the cornice. Carry its pilaster axes
            // on up to the crosshead, with a shadow gap above the warm cove.
            face.Panel(_shell, new Vector3(0, 1.90f, -.044f), new Vector3(9.035f, 3.8f, .103f), .031f, .01f);
            float[] ends = { -4.55f, -2.82f, -1.49f, 1.49f, 2.82f, 4.55f };
            for (int i = 1; i < ends.Length; i++)
            {
                float x = .5f * (ends[i] + ends[i - 1]);
                float width = ends[i] - ends[i - 1] - .015f;
                bool reveal = i == 2 || i == 4;
                face.Panel(stone, new Vector3(x, 1.872f, reveal ? -.098f : -.143f),
                    new Vector3(width, 3.622f, .102f), .026f, .009f);
                if (!reveal) continue;
                for (int side = -1; side <= 1; side += 2)
                    face.Panel(trim, new Vector3(x + side * .603f, 1.872f, -.16f),
                        new Vector3(.028f, 3.612f, .032f), .009f, .006f);
            }
            for (int side = -1; side <= 1; side += 2)
                face.Panel(stone, new Vector3(4.524f * side, 1.872f, .032f),
                    new Vector3(.052f, 3.622f, .257f), .014f, .007f);
            face.Panel(trim, new Vector3(0, 3.709f, -.122f), new Vector3(9.103f, .049f, .195f), .017f, .008f);
            face.Panel(_shell, new Vector3(0, 3.771f, -.083f), new Vector3(9.147f, .076f, .258f), .022f, .008f);
            for (int side = -1; side <= 1; side += 2)
                face.Panel(stone, new Vector3(side * 2.354f, 3.932f, -.055f),
                    new Vector3(4.346f, .246f, .137f), .015f, .006f);
            face.Install(crown, "Travertine pilasters");
        }

        private void DropReadingLights(Transform architecture)
        {
            var ceiling = architecture.Find("ArtDeco_Pendants_36");
            if (!ceiling) return;
            // Keep the installed brass fixtures and their lights as one unit.
            // Over the north desk and settees, lower them to reading height.
            foreach (Transform lamp in ceiling)
            {
                if (lamp.name != "prop_pendant_lamp" || lamp.position.z > -29.7f ||
                    Mathf.Abs(lamp.position.x) > 6.3f || lamp.position.y < 11) continue;
                bool desk = Mathf.Abs(lamp.position.x) < .1f;
                float ceilingY = desk ? 10.96f : 10.88f;
                if (!desk) lamp.position = new Vector3(lamp.position.x, lamp.position.y, -29.955f);
                float fixtureY = desk ? 4.45f : 5.15f;
                lamp.position = new Vector3(lamp.position.x, fixtureY, lamp.position.z);
                var stem = new ArchitecturalProfiles();
                float span = ceilingY - fixtureY;
                stem.Panel(_shell, Vector3.up * (span - .027f), new Vector3(.273f, .054f, .196f), .023f, .009f);
                stem.Panel(_trim, Vector3.up * (span - .061f), new Vector3(.221f, .018f, .149f), .008f, .004f);
                stem.Rod(_shell, Vector3.zero, Vector3.up * (span - .069f), .022f);
                stem.Rod(_trim, Vector3.down * .012f, Vector3.up * .136f, .035f, .005f);
                stem.Rod(_trim, Vector3.up * (span - .22f), Vector3.up * (span - .065f), .034f, .005f);
                stem.Install(lamp, "Rigid suspension");
                var light = lamp.GetComponentInChildren<Light>();
                if (!light) continue;
                light.type = LightType.Spot;
                light.transform.rotation = Quaternion.Euler(90, 0, 0);
                light.spotAngle = 118;
                light.innerSpotAngle = 59;
                light.color = new Color(1, .864f, .679f);
                light.intensity = desk ? 10.1f : 11.6f;
                light.range = desk ? 5.6f : 7.3f;
            }
        }
    }
}
