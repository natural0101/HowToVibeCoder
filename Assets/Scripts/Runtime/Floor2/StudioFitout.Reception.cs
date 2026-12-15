using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private void Reception()
        {
            if (!roots.TryGetValue("F2_TaxelleReceptionPreview", out var lobby)) return;
            var p = new ArchitecturalProfiles();
            // The centre line of the pendant shares the ceiling channel.
            // Two recessed junction boxes break the diffuser at the drops.
            foreach (int side in new[] { -1, 1 })
            {
                float z = 10 + side * .81f;
                Vector3 centre = new(-12, 4.328f, z);
                p.Panel(charcoal, centre, new(.212f, .251f, .149f), .045f, .009f, Flat);
                p.Panel(brass, centre - Vector3.up * .078f, new(.182f, .218f, .012f), .036f, .004f, Flat);
                p.Rod(charcoal, new(-12, 4.234f, z), new(-12, 4.246f, z), .041f, .002f, 20);
                p.Rod(brass, new(-12, 4.207f, z), new(-12, 4.237f, z), .019f, .003f, 20);
            }

            // Follow the milled crown, including the reveal between the 39 mm
            // acoustic element and the plaster. Keep the raspberry surface.
            var felt = lobby.Find("f2_taxelle_felt_arch");
            if (felt)
            {
                Vector3 basePoint = felt.position;
                p.Arch(timber, basePoint, 2.15f, 3.25f, 1.074f, -.035f, .016f, -.055f, .009f, .004f);
                p.Arch(brass, basePoint, 2.15f, 3.25f, 1.074f, -.002f, .013f, .007f, .023f, .003f);
                p.Panel(timber, basePoint + new Vector3(0, -.002f, -.007f), new(2.174f, .016f, .087f), .006f, .002f);
            }

            // Resilient pads fill the gap down to the oak without displacing
            // any of the authored colliders or the two chairs' LOD pivots.
            p.Panel(charcoal, new(-7.3f, .020f, 5.45f), new(.251f, .208f, .0105f), .097f, .003f, Flat);
            p.Panel(charcoal, new(-8.85f, .0195f, 4.65f), new(.218f, .165f, .0095f), .081f, .003f, Flat);
            p.Install(props, "Intake canopy and acoustic reveal");
            SeatPlinth(lobby.Find("f2_taxelle_reception_counter"));
            // Set the shoes on the 15 mm parquet. The lower writing shelf
            // projects 500 mm past the cutaway in the guest counter. Keep
            // both imported rigs behind it without moving either E target.
            var alice = props.Find("f2_hr_alisa");
            if (alice)
                foreach (Transform child in alice)
                    if (child.name is "f2_hr_alisa_Rig" or "NativeLOD1")
                        child.position += new Vector3(-.085f, .015f, 0);
            foreach (Transform item in lobby)
            {
                if (item.name is "TaxelleChair_Left" or "TaxelleChair_Right")
                {
                    var upholstery = item.Find("CloudBoucleChair");
                    if (upholstery && !upholstery.GetComponentInChildren<Collider>())
                        upholstery.position = new Vector3(upholstery.position.x, .015f, upholstery.position.z);
                }
            }

            var tray = props.Find("f2_intake_tray");
            if (tray)
            {
                var clip = new ArchitecturalProfiles();
                // Rear brass rail is at +102 mm. Both curved shoes span it,
                // holding the register at the upward reading angle.
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * .082f;
                    clip.Panel(brass, new(x, .103f, -.188f), new(.043f, .014f, .033f), .005f, .002f);
                    clip.Rod(charcoal, new(x, .106f, -.189f), new(x, .134f, -.173f), .011f);
                    clip.Rod(brass, new(x - .018f, .124f, -.177f), new(x + .018f, .124f, -.177f), .012f);
                }
                clip.Install(tray, "Tally hinges");
            }

            var name = props.Find("F2_AlisaName");
            if (name && name.TryGetComponent<TMPro.TextMeshPro>(out var text))
                text.fontStyle |= TMPro.FontStyles.Bold;

            TeaLibrary(lobby);
        }

        private void SeatPlinth(Transform item)
        {
            if (!item || !item.TryGetComponent<MeshFilter>(out var filter) ||
                !filter.sharedMesh || !filter.sharedMesh.isReadable) return;
            var surface = keep.Own(Object.Instantiate(filter.sharedMesh));
            var points = surface.vertices;
            for (int i = 0; i < points.Length; i++)
                if (points[i].y < .035f) points[i].y -= .003f;
            surface.vertices = points;
            surface.RecalculateBounds();
            filter.sharedMesh = surface;
        }

        private void TeaLibrary(Transform lobby)
        {
            // Grazing light over the shelf; a separate soft bounce towards
            // the staff side of the bar, not another overhead on the guest.
            var bounce = lobby.Find("Reception_Matcha");
            if (bounce && bounce.TryGetComponent<Light>(out var key))
            {
                bounce.position = new Vector3(-16.76f, 3.429f, 9.02f);
                bounce.LookAt(new Vector3(-18.91f, 1.41f, 7.891f));
                key.spotAngle = 107;
                key.innerSpotAngle = 58;
                key.intensity = 21;
            }

            var uplight = lobby.Find("Reception_Files");
            if (uplight && uplight.TryGetComponent<Light>(out var wash))
            {
                uplight.position = new Vector3(-20.528f, 3.849f, 14.347f);
                uplight.LookAt(new Vector3(-20.735f, 1.94f, 17.412f));
                wash.spotAngle = 109;
                wash.innerSpotAngle = 67;
                wash.intensity = 36;
            }

            var p = new ArchitecturalProfiles();
            foreach (Transform item in props)
            {
                if (item.name == "f2_matcha_shelf" && item.position.z > 17)
                {
                    float x = item.position.x;
                    foreach (int side in new[] { -1, 1 })
                    {
                        float joint = x + side * 1.18f;
                        p.Rod(charcoal, new(joint, 1.019f, 17.62f), new(joint, 1.673f, 17.62f), .018f);
                        p.Rod(brass, new(joint, 1.019f, 17.62f), new(joint, 1.05f, 17.62f), .031f);
                        p.Panel(charcoal, new(joint, 2.802f, 17.79f), new(.038f, .054f, .354f), .007f, .003f);
                    }
                    p.Panel(brass, new(x, 1.742f, 17.395f), new(2.344f, .021f, .042f), .007f, .004f);
                    p.Panel(light, new(x, 1.731f, 17.395f), new(2.309f, .004f, .021f), .002f, .001f);
                }
                if (item.name == "f2_matcha_set" && item.position.x < -16f)
                {
                    float x = item.position.x, z = item.position.z;
                    float h = z > 17 ? .015f : .01f;
                    float scale = item.localScale.x;
                    p.Panel(timber, new(x, item.position.y - .5f * h, z),
                        new(.432f * scale, .291f * scale, h), .032f, .003f, Flat);
                }
            }

            var label = props.Find("F2_MatchaLabel");
            if (label)
            {
                label.position = new Vector3(-19.5f, 3.18f, 17.42f);
                StandOffs(label, .044f);
                if (label.Find("F2_MatchaLabelSatinPlate") is Transform plate &&
                    plate.TryGetComponent<MeshRenderer>(out var face))
                    face.sharedMaterial = Finish("Tea enamel", 231, 228, 210, .08f, .34f, .34f);
                p.Panel(charcoal, new(-19.5f, 3.18f, 17.483f), new(2.055f, .265f, .037f), .021f, .005f);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = -19.5f + side * 1.18f;
                    p.Panel(charcoal, new(x, 3.061f, 17.62f), new(.035f, .22f, .036f), .008f, .003f);
                    p.Rod(brass, new(x, 3.147f, 17.62f), new(-19.5f + side * .998f, 3.147f, 17.486f), .015f);
                }
            }
            p.Install(props, "Matcha shelving uprights and light rail");
        }
    }
}
