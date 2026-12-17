using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private void WaitingRoom()
        {
            if (!roots.TryGetValue("F2_ArrivalAndWaiting", out var waiting)) return;
            var seating = props.Find("DepartmentFunctionalFitout");
            if (!seating) return;
            IntakeLight();
            var fabric = Finish("Sage wool piping", 130, 143, 111, .02f, .29f, .117f);
            var wool = Finish("Blue serge", 84, 99, 118, .01f, .26f, .18f);
            var facing = Finish("Folded wool facing", 113, 127, 147, .01f, .25f, .179f);
            var pad = Finish("Black leather insert", 79, 67, 57, .025f, .27f, .05f);
            foreach (Transform item in seating)
            {
                if (!item.gameObject.activeSelf || item.name != "f2_lounge_sofa" ||
                    Mathf.Abs(Mathf.Abs(item.position.x) - 3.43f) > .01f) continue;
                // Front feet stand on the runner; rear feet on porcelain.
                AdjustFeet(item, true);
                if (item.TryGetComponent<MeshRenderer>(out var seat))
                    LiftTextile(seat, 1, new Color(1.15f, 1.194f, 1.148f));
                var p = new ArchitecturalProfiles();
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * 1.02f;
                    Shoe(p, x, .29f, .016f);
                    Shoe(p, x, -.29f, 0);
                    // Rolled edges follow the two individual seat pads.
                    p.Panel(fabric, new(side * .5f, .425f, .095f),
                        new(.945f, .632f, .0045f), .059f, .003f, Flat);
                }
                p.Panel(timber, new(0, .254f, .405f), new(2.31f, .019f, .014f), .007f, .004f);
                p.Install(item, "Upholstery welt and foot glides");
            }

            foreach (Transform item in waiting)
            {
                if (item.name == "f2_low_table")
                {
                    AdjustFeet(item, false);
                    // The baked occlusion was painted on top of the desk.
                    // Preserve its wood and UVs, relight from the room probes.
                    if (item.TryGetComponent<MeshRenderer>(out var table))
                    {
                        table.lightmapIndex = -1;
                        table.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                    }
                    var p = new ArchitecturalProfiles();
                    foreach (int s in new[] { -1, 1 })
                    {
                        // Dimensions are in the table's unscaled local frame.
                        p.Panel(pad, new(s * .565f, .028f, 0), new(.084f, .526f, .014f),
                            .019f, .004f, Flat);
                        p.Panel(brass, new(s * .565f, .044f, 0), new(.081f, .524f, .018f),
                            .018f, .004f, Flat);
                    }
                    p.Panel(timber, new(0, .403f, 0), new(1.585f, .69f, .004f), .035f, .003f, Flat);
                    p.Install(item, "Oak apron and carpet pads");
                }
                else if (item.name == "intake_folders")
                {
                    var p = new ArchitecturalProfiles();
                    // A brass ticket sleeve with rolled sides on the bookcloth.
                    p.Panel(brass, new(.066f, .0302f, .011f), new(.096f, .152f, .003f), .009f, .001f, Flat);
                    p.Panel(enamel, new(.066f, .032f, .011f), new(.083f, .139f, .002f), .005f, .0008f, Flat);
                    p.Panel(charcoal, new(.041f, .0331f, .012f), new(.010f, .099f, .0007f), .003f, .0002f, Flat);
                    p.Panel(pad, new(.076f, .0331f, .012f), new(.003f, .099f, .0007f), .001f, .0002f, Flat);
                    p.Install(item, "Filing ticket and press frame");
                }
                else if (item.name == "prop_coat_rack")
                {
                    if (item.position.x > 0) DressStand(item, wool, facing);
                    else
                    {
                        // Free pegs for visitors. Keep the stand, including its
                        // five arms, weighted foot and original collision.
                        foreach (var piece in item.GetComponentsInChildren<MeshRenderer>())
                            if (piece.name is "DrapedCoat" or "Torus" or "Torus.001" ||
                                piece.name.StartsWith("CoatSleeve_")) piece.enabled = false;
                    }
                }
            }
        }

        // The reception side is for applicants filling in forms. Keep the opposite
        // glass clear so that the route into the lounge is visible on arrival.
        private void IntakeLight()
        {
            var fixture = new ArchitecturalProfiles();
            var felt = Finish("Rust wool acoustic fins", 155, 99, 69, .012f, .22f, .046f);
            // The rails fix to the glazing uprights at 13.49 and 15.65 m,
            // behind the settee. Nothing occupies the door swing at 11.12 m.
            foreach (float y in new[] { 1.18f, 2.45f })
                fixture.Panel(charcoal, new(-3.90f,y,14.57f), new(2.21f,.043f,.037f), .008f,.003f, Across);
            for (int i = 0; i < 17; i++)
            {
                float z = 13.58f + i * .123f;
                float length = 1.44f + .39f * Mathf.SmoothStep(0f,1f,i / 16f);
                fixture.Panel(i % 3 == 0 ? timber : felt, new(-3.841f, 1.121f + length * .5f, z),
                    new(.072f,length,.081f), .019f,.004f, Quaternion.Euler(0, 14f, 0));
            }
            // Suspended reading light with a turned green shade and opal lens.
            var lamp = new Vector3(-2.87f,2.14f,14.53f);
            fixture.Rod(charcoal, new(lamp.x,4.27f,lamp.z), new(lamp.x,4.40f,lamp.z), .083f,.006f);
            fixture.Rod(charcoal, lamp + Vector3.up * .225f, new(lamp.x,4.28f,lamp.z), .007f);
            fixture.Rod(brass, lamp + Vector3.up * .188f, lamp + Vector3.up * .267f, .037f,.002f);
            fixture.Shell(charcoal,lamp,Quaternion.Euler(-90,0,0),
                (.004f,.592f,.592f,.295f), (.018f,.618f,.618f,.308f), (.043f,.612f,.612f,.305f),
                (.062f,.598f,.598f,.298f), (.129f,.52f,.52f,.259f), (.171f,.391f,.391f,.195f),
                (.194f,.236f,.236f,.117f), (.202f,.071f,.071f,.035f));
            fixture.Rod(brass, lamp - Vector3.up * .006f, lamp + Vector3.up * .012f, .299f,.003f,48);
            fixture.Rod(light, lamp - Vector3.up * .027f, lamp, .276f,.006f,48);
            var installed = fixture.Install(props, "Intake reading booth", renderOnly:true);
            var spot = new GameObject("Applicant task lamp").AddComponent<Light>();
            spot.transform.SetParent(installed.transform, false);
            spot.transform.SetPositionAndRotation(lamp - Vector3.up * .05f, Quaternion.Euler(90f,0f,0f));
            spot.type = LightType.Spot;
            spot.intensity = 5.2f;
            spot.spotAngle = 110f;
            spot.innerSpotAngle = 52f;
            spot.color = new Color(1f, .826f, .624f);
            spot.range = 3.55f;
            spot.shadows = LightShadows.None;
        }


        private void DressStand(Transform stand, Material wool, Material facing)
        {
            // The imported overcoat used to envelop the central post. Hang
            // all five pieces on the same form at the outer edge of one peg.
            foreach (var r in stand.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name == "Cylinder") r.lightmapIndex = -1;
                if (r.name == "DrapedCoat" || r.name.StartsWith("CoatSleeve_"))
                {
                    bool sleeve = r.name != "DrapedCoat";
                    r.transform.localPosition = new Vector3(-.04f, 0, sleeve ? .127f : .122f);
                    r.transform.localScale = new Vector3(1, .96f, sleeve ? .66f : .52f);
                    r.sharedMaterial = wool;
                }
                else if (r.name == "Torus" || r.name == "Torus.001")
                {
                    bool collar = r.name == "Torus";
                    r.transform.localPosition = collar ? new Vector3(.003f, 1.52f, .146f) : new Vector3(.014f, 1.026f, .142f);
                    r.transform.localScale = collar ? new Vector3(.89f, 1.08f, .7f) : new Vector3(1.051f, 1.28f, .453f);
                    r.sharedMaterial = collar ? facing : charcoal;
                }
            }

            var p = new ArchitecturalProfiles();
            p.Rod(brass, new(0, .021f, 0), new(0, .031f, 0), .201f, .003f, 48);
            // A wire hook bears on the upper peg. Its shank returns to the
            // wooden yoke inside the collar, clear of the second rank of pegs.
            p.Rail(nickel, new Vector3[] {
                new(.027f,1.744f,.091f), new(.027f,1.761f,.091f), new(.019f,1.773f,.091f),
                new(0,1.78f,.091f), new(-.019f,1.773f,.091f), new(-.027f,1.754f,.091f),
                new(-.025f,1.736f,.091f), new(0,1.709f,.091f), new(0,1.692f,.091f) },
                Vector3.forward, .004f);
            p.Rail(nickel, new Vector3[] { new(0,1.693f,.091f), new(0,1.667f,.091f),
                new(0,1.631f,.122f), new(0,1.608f,.145f), new(0,1.543f,.145f) },
                Vector3.right, .004f);
            p.Rod(timber, new(0, 1.5f, .145f), new(0, 1.565f, .145f), .011f);
            // Folded back yoke beneath the collar and a stitched inner hem.
            p.Shell(wool, new(.006f, 0, .144f), Quaternion.Euler(-90, 0, 0),
                (1.375f, .205f, .068f, .032f), (1.415f, .288f, .097f, .046f),
                (1.466f, .253f, .097f, .046f), (1.504f, .189f, .092f, .045f),
                (1.552f, .113f, .078f, .036f));
            p.Shell(charcoal, new(.002f, 0, .144f), Quaternion.Euler(-90, 0, 0),
                (.493f, .312f, .097f, .046f), (.503f, .343f, .124f, .061f),
                (.528f, .331f, .116f, .055f), (.645f, .212f, .088f, .041f));
            foreach (int side in new[] { -1, 1 })
            {
                p.Rod(timber, new(0, 1.522f, .145f), new(side * .131f, 1.406f, .145f), .008f);
                p.Panel(facing, new(.006f + side * .037f, 1.405f, .192f), new(.046f, .214f, .016f),
                    .012f, .005f, Quaternion.Euler(-2, side * 10, -side * 20));
            }
            p.Panel(brass, new(.012f, 1.026f, .197f), new(.057f, .04f, .009f), .007f, .003f);
            p.Panel(charcoal, new(.012f, 1.026f, .201f), new(.043f, .027f, .004f), .004f, .001f);
            p.Panel(facing, new(.001f, 1.175f, .191f), new(.012f, .258f, .009f), .005f, .002f,
                Quaternion.Euler(2, 0, -1));
            p.Install(stand, "Outerwear hanger and belt");
        }

        private void Shoe(ArchitecturalProfiles p, float x, float z, float surface)
        {
            p.Panel(charcoal, new(x, surface + .005f, z), new(.071f, .071f, .010f), .012f, .003f, Flat);
            p.Panel(brass, new(x, surface + .017f, z), new(.07f, .07f, .021f), .011f, .003f, Flat);
        }

        private static void LiftTextile(MeshRenderer surface, int slot, Color multiplier)
        {
            var slots = surface.sharedMaterials;
            if (slot >= slots.Length || !slots[slot] || !slots[slot].HasProperty("baseColorFactor")) return;
            var block = new MaterialPropertyBlock();
            surface.GetPropertyBlock(block, slot);
            block.SetColor("baseColorFactor", slots[slot].GetColor("baseColorFactor") * multiplier);
            surface.SetPropertyBlock(block, slot);
        }

        private void AdjustFeet(Transform body, bool sofa)
        {
            if (!body.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                !filter.sharedMesh.isReadable || !body.TryGetComponent<MeshRenderer>(out var surface) ||
                surface.isPartOfStaticBatch) return;
            var mesh = keep.Own(Object.Instantiate(filter.sharedMesh));
            mesh.name = sofa ? "Offset sofa feet" : "Carpeted trestle";
            var points = mesh.vertices;
            for (int i = 0; i < points.Length; ++i)
            {
                var point = points[i];
                if (point.y > .046f) continue;
                if (!sofa || point.z > 0) point.y += .016f;
                points[i] = point;
            }
            mesh.vertices = points;
            // The imported trestle contains collapsed triangles at the ends
            // of its bevels. Drop only the zero-area faces on this local copy.
            if (!sofa)
            {
                for (int pass = 0; pass < mesh.subMeshCount; ++pass)
                {
                    var indices = mesh.GetTriangles(pass);
                    int used = 0;
                    for (int j = 0; j < indices.Length; j += 3)
                    {
                        var a = points[indices[j]];
                        var b = points[indices[j + 1]];
                        var c = points[indices[j + 2]];
                        if (Vector3.Cross(b - a, c - a).sqrMagnitude <= 1e-23f) continue;
                        indices[used++] = indices[j];
                        indices[used++] = indices[j + 1];
                        indices[used++] = indices[j + 2];
                    }
                    if (used != indices.Length) mesh.SetTriangles(indices, 0, used, pass, false);
                }
            }
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
        }
    }
}
