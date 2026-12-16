using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void WingPortals()
        {
            // The bay extents on the collision plan include the wall return.
            // Set the visible width out between finished wall faces instead.
            Material clerestory = glass;
            var architecture = hall.gameObject.scene.GetRootGameObjects();
            foreach (var root in architecture)
            {
                if (root.name != "Floor1_Architecture") continue;
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (part.name != "TintedOfficeGlass" || !part.sharedMaterial) continue;
                    clerestory = part.sharedMaterial;
                    break;
                }
            }

            var roomPlate = hall.parent.Find("Floor1_ZoneArchPlaques/NorthServerNocArchPlaque_W");
            if (roomPlate)
            {
                roomPlate.localPosition = new Vector3(-6.99f, 3.512f, -7.4f);
                foreach (Transform face in roomPlate)
                    if (face.name == "arch_server_noc")
                    {
                        face.localPosition = Vector3.forward * (Mathf.Sign(face.localPosition.z) * .132f);
                        SatinPrint(face.Find("arch_server_nocSatinPlate"));
                    }
            }

            foreach (var gate in hall.parent.GetComponentsInChildren<QuarantineGateController>(true))
            {
                if (gate.Leaves == null || gate.StatusLights == null) continue;
                foreach (var leaf in gate.Leaves)
                {
                    if (!leaf || leaf.name != "GlassLeaf" || !leaf.TryGetComponent<MeshRenderer>(out var sheet)
                        || Mathf.Abs(leaf.localScale.y - 3.2f) > .001f || leaf.GetComponent<WingShutter>()) continue;
                    Vector3 origin = leaf.localPosition;
                    origin.y = 0;
                    var head = origin + Vector3.up * 3.28f;
                    MeshRenderer header = null;
                    Light beacon = null;
                    foreach (Transform item in gate.transform)
                        if (item.name == "BronzeLintel" && (item.localPosition - head).sqrMagnitude < .0001f)
                            header = item.GetComponent<MeshRenderer>();
                    foreach (var lamp in gate.StatusLights)
                        if (lamp && (lamp.transform.localPosition - head).sqrMagnitude < .0001f) beacon = lamp;
                    var lens = beacon ? beacon.transform.Find("StatusLens") : null;
                    var muntins = leaf.Find("GlazingMullions");
                    if (!header || !lens || !muntins) continue;

                    Vector3 center = origin;
                    bool north = gate.Zone == QuarantineZone.North;
                    bool vestibule = !north && Mathf.Abs(origin.z - 5.2f) < .02f;
                    float width = leaf.localScale.x - .04f;
                    if (vestibule)
                    {
                        // The office return and its plaster wall together
                        // occupy the first 2.06 m of this nominal 3.84 m bay.
                        center.z = 6.22f;
                        width = 1.76f;
                    }
                    else if (north)
                    {
                        float side = Mathf.Sign(origin.x);
                        if (origin.z < -14f)
                        {
                            width = 2.8f;
                            center.x = side * 5.50f;
                        }
                        else if (Mathf.Abs(origin.x) < 9f)
                        {
                            width = 4.98f;
                            center.x = side * 6.99f;
                        }
                        else
                        {
                            width = 4.68f;
                            center.x = side * 12.06f;
                        }
                    }

                    var pitch = new GameObject("Portal / lifting cassette").transform;
                    pitch.SetParent(gate.transform, false);
                    pitch.SetLocalPositionAndRotation(center, leaf.localRotation);
                    Material pane = sheet.sharedMaterial;
                    Material film = muntins.Find("FrostedAmberCautionBand")?.GetComponent<MeshRenderer>()?.sharedMaterial;
                    sheet.enabled = false;
                    header.enabled = false;
                    foreach (var piece in muntins.GetComponentsInChildren<Renderer>(true)) piece.enabled = false;

                    // Retain every original interlock, the sweep order and both
                    // lens states. Put it above, not behind, the zone plaque.
                    beacon.transform.localPosition = center + Vector3.up * 3.695f;
                    beacon.intensity = Mathf.Min(.155f, beacon.intensity);
                    beacon.range = 1.15f;
                    FitLenses(lens);
                    var frame = new ArchitecturalProfiles();
                    Cassette(frame, width);
                    // Clear transom, with the same rail heights as the adjacent
                    // clerestory. No strip of daylight above a floating beam.
                    bool alongAtrium = north && origin.z > -10;
                    float upperWidth = vestibule ? 3.8f : width;
                    float upperX = vestibule ? 1.02f : 0;
                    var toplight = new ArchitecturalProfiles();
                    Transom(frame, toplight, clerestory, upperX, upperWidth,
                        alongAtrium ? 4.8f : 5.65f);
                    frame.Install(pitch, "Lift guides and service valance", renderOnly: true);
                    toplight.Install(pitch, "Overlight", false);

                    var track = leaf.gameObject.AddComponent<WingShutter>();
                    // Positive local Z faces the existing ID plate. The
                    // second sash is the outermost of four parallel slides.
                    float[] offsets = { .017f, .051f, -.017f, -.051f };
                    for (int i = 0; i < 4; ++i)
                    {
                        var sash = new GameObject("Telescoping pane " + (i + 1)).transform;
                        sash.SetParent(pitch, false);
                        sash.localPosition = new Vector3(0, .8f * i, offsets[i]);
                        // Undo the inherited collider stretch before fitting
                        // seals measured in millimetres. Axes are aligned.
                        sash.SetParent(leaf, true);
                        track.Sashes[i] = sash;
                        FitSash(sash, i, width - .097f, pane, film);
                    }
                    Transform plate = leaf.Find("tech_section_gate");
                    if (!plate) continue;
                    plate.SetParent(track.Sashes[1], true);
                    plate.localPosition = new Vector3(0, .524f, .0555f);
                    SatinPrint(plate.Find("tech_section_gateSatinPlate"));
                }
            }
        }

        private Material _letterMetal;

        private void SatinPrint(Transform plate)
        {
            if (!plate || !plate.TryGetComponent<MeshRenderer>(out var printer)) return;
            if (!_letterMetal)
            {
                _letterMetal = resources.Own(new Material(printer.sharedMaterial) { name = "Interlock brushed sign" });
                _letterMetal.SetFloat("_Metallic", .12f);
                _letterMetal.SetFloat("_Smoothness", .29f);
                _letterMetal.EnableKeyword("_EMISSION");
                _letterMetal.SetColor("_EmissionColor", new Color(.196f, .144f, .081f));
            }
            printer.sharedMaterial = _letterMetal;
        }

        // Separate signal lenses keep the cavity free for the glass.
        // Leave the renderer in place for the existing red/amber/green sweep.
        private void FitLenses(Transform face)
        {
            if (!face.TryGetComponent<MeshFilter>(out var filter)) return;
            face.localScale = Vector3.one;
            var pair = new ArchitecturalProfiles();
            for (int sign = -1; sign <= 1; sign += 2)
                pair.Panel(light, Vector3.forward * (sign * .141f),
                    new Vector3(.454f, .059f, .007f), .028f, .003f, default, 7);
            filter.sharedMesh = resources.Own(pair.CreateMesh("Interlock / paired diffusers"));
        }

        private void Cassette(ArchitecturalProfiles frame, float width)
        {
            // The pocket has 220 mm clear depth. Two service panels, not
            // a solid block, leave room for the four nested frames and sign.
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (width * .5f - .026f);
                frame.Panel(dark, new Vector3(x, 2.049f, 0), new Vector3(.225f, 4.098f, .053f), .015f, .008f, Across);
                frame.Panel(bronze, new Vector3(x, .081f, 0), new Vector3(.245f, .162f, .063f), .009f, .004f, Across);
                float z = side * .116f;
                frame.Panel(dark, new Vector3(0, 3.658f, z), new Vector3(width, .922f, .008f), .025f, .003f);
                frame.Panel(walnut, new Vector3(0, 3.705f, side * .123f), new Vector3(width - .064f, .653f, .012f), .016f, .005f);
                frame.Panel(bronze, new Vector3(0, 3.695f, side * .13f), new Vector3(.542f, .124f, .014f), .058f, .005f);
                frame.Panel(dark, new Vector3(0, 3.695f, side * .136f), new Vector3(.48f, .083f, .009f), .032f, .004f);
                frame.Panel(satin, new Vector3(0, 3.389f, side * .13f), new Vector3(width - .128f, .013f, .01f), .006f, .003f);
                // Face mouldings bridge a sharp wall edge into the recessed guide.
                float lo = side > 0 ? .111f : -.153f;
                float hi = side > 0 ? .153f : -.111f;
                frame.Arch(bronze, Vector3.zero, width - .148f, 3.137f, .151f, 0, .114f, lo, hi, .009f);
                frame.Arch(satin, Vector3.zero, width - .148f, 3.137f, .151f, .014f, .027f, lo - .004f, hi + .004f, .003f);
            }
            // Flexible brush seals rather than an open, backlit slit.
            foreach (float z in new[] { -.09f, -.034f, 0f, .034f, .09f })
                frame.Panel(rubber, new Vector3(0, 3.213f, z),
                    new Vector3(width - .1f, Mathf.Abs(z) > .05f ? .057f : .024f, .017f),
                    .009f, .004f, Flat, 3, 1);
            frame.Panel(dark, new Vector3(0, 4.118f, 0), new Vector3(width, .075f, .283f), .008f, .006f);
            frame.Panel(bronze, new Vector3(0, 4.176f, 0), new Vector3(width, .048f, .32f), .008f, .006f);
            frame.Panel(satin, new Vector3(0, .002f, 0), new Vector3(width - .117f, .164f, .004f), .014f, .0019f, Flat);
        }

        private void Transom(ArchitecturalProfiles frame, ArchitecturalProfiles pane,
            Material clear, float x, float width, float top)
        {
            int lights = Mathf.Max(1, Mathf.RoundToInt(width / 1.77f));
            float step = width / lights;
            pane.Panel(clear, new Vector3(x, (4.2f + top) * .5f, 0),
                new Vector3(width - .04f, top - 4.25f, .022f), .009f, .003f, default, 3, 1);
            void Rail(float y) => frame.Panel(dark, new Vector3(x, y, 0),
                new Vector3(width, .055f, .074f), .006f, .004f, default, 3, 2);
            Rail(4.2275f);
            Rail(top - .0275f);
            if (top > 5.3f) Rail(5.29f);
            for (int i = 0; i <= lights; ++i)
                frame.Panel(dark, new Vector3(x + i * step - width * .5f, (4.2f + top) * .5f, 0),
                    new Vector3(.044f, top - 4.3f, .066f), .005f, .003f, default, 3, 2);
        }

        private void FitSash(Transform root, int tier, float width, Material pane, Material film)
        {
            // Glazing floats inside a rolled rectangular edge. Split the
            // packet into opaque and clear draws so the film stays legible.
            var rails = new ArchitecturalProfiles();
            var clear = new ArchitecturalProfiles();
            clear.Panel(pane, Vector3.up * .402f, new Vector3(width - .032f, .784f, .012f), .009f,
                .003f, default, 3, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                rails.Panel(dark, new Vector3(side * (width * .5f - .015f), .402f, 0),
                    new Vector3(.03f, .8f, .026f), .006f, .004f, default, 3, 2);
                bool baseRail = tier == 0 && side < 0;
                float h = baseRail ? .102f : .024f;
                rails.Panel(baseRail ? bronze : dark, new Vector3(0, side > 0 ? .79f : .004f + h * .5f, 0),
                    new Vector3(width - .056f, h, .028f), .006f, .005f, default, 3, 2);
            }
            if (width > 2.5f)
                rails.Panel(dark, Vector3.up * .402f, new Vector3(.039f, .769f, .027f), .008f, .003f);
            if (tier == 1)
            {
                Material band = film ? film : satin;
                clear.Panel(band, Vector3.up * .524f, new Vector3(width - .057f, .108f, .016f),
                    .005f, .002f, default, 3, 1);
                clear.Panel(band, Vector3.up * .607f, new Vector3(width - .057f, .008f, .016f),
                    .003f, .002f, default, 3, 1);
            }
            rails.Install(root, "Eased guides");
            clear.Install(root, "Safety glazing", false);
        }
    }
}
