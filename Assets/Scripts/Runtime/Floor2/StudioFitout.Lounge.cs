using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private void Lounge()
        {
            var room = Room("Zone_05_BreakLounge");
            if (!room) return;
            var trim = new ArchitecturalProfiles();
            var leather = Finish("Olive saddle leather", 101, 109, 77, 0, .19f, .046f);
            // The café chairs previously cut through both the banquette
            // and the trestle. Turn the intact set to face along the window.
            foreach (Transform item in props)
            {
                var place = item.position;
                if (Mathf.Abs(place.z - 14) < .001f && Mathf.Abs(place.x - 10) < .86f &&
                    item.name is "f2_cafe_table" or "f2_matcha_set" or "f1_ergo_chair")
                {
                    item.SetPositionAndRotation(new Vector3(12.52f, place.y, 14.265f - (place.x - 10)),
                        Across * item.rotation);
                    if (item.name == "f1_ergo_chair") Glides(item, .015f / .8f, .113f, .31f);
                }
                if (item.name == "f2_cafe_table" && place.z > 0 && item.gameObject.activeSelf) Glides(item, -.005f, .048f, .25f);
                if (item.name == "f2_lounge_sofa" && Mathf.Abs(place.x - 7) < .01f)
                    Glides(item, -.005f, .01f);
                if (item.name == "f2_low_table" && Mathf.Abs(place.x - 7) < .01f)
                    Glides(item, -.010f, .024f);
            }

            trim.Panel(leather, new(12.52f, .745f, 14.265f), new(.252f, .36f, .010f), .038f, .004f, Flat);
            trim.Panel(leather, new(8.5f, .445f, 13.8f), new(.387f, .245f, .010f), .04f, .003f,
                Quaternion.Euler(0, 30, 0) * Flat);
            Glides(room.Find("Lounge_NorthCoffeeTable"), .023f, .034f, .21f);
            foreach (Transform item in room)
            {
                if (item.name is "Lounge_NorthSofaA" or "Lounge_NorthSofaB")
                    item.position += Vector3.up * .023f;
                if (item.name == "Lounge_NorthCoffeeTable" && item.TryGetComponent<MeshRenderer>(out var table))
                {
                    table.lightmapIndex = -1;
                    table.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                }
            }

            var plant = room.Find("Lounge_Ficus_SW");
            if (plant)
            {
                plant.SetPositionAndRotation(new Vector3(5.252f, .023f, 2.724f), Quaternion.Euler(0, 66, 0));
                plant.localScale = Vector3.one * .86f;
            }
            var baseDisc = room.Find("Lounge_LampBase");
            if (baseDisc) baseDisc.position += Vector3.up * .023f;
            trim.Rod(charcoal, new(5.15f, .061f, 4.75f), new(5.15f, .094f, 4.75f), .033f, .005f, 24);
            trim.Rod(brass, new(5.15f, .088f, 4.75f), new(5.15f, .108f, 4.75f), .024f, .003f, 24);
            // A recessed backboard stops shelf edges shimmering against
            // the uprights. Keep the 95 individual book covers and spines.
            trim.Panel(timber, new(4.262f, 1.303f, 4.75f), new(4.176f, 1.802f, .019f), .008f, .003f, Across);
            trim.Panel(charcoal, new(4.45f, .402f, 4.75f), new(4.16f, .005f, .356f), .002f, .001f, Across);
            foreach (Transform item in room)
            {
                if (item.name.StartsWith("Lounge_ShelfPost_"))
                {
                    item.localScale = new Vector3(.35f, 1.89f, .04f);
                    float z = item.position.z;
                    item.position = new Vector3(4.45f, 1.348f, z);
                    trim.Panel(charcoal, new(4.635f, 1.345f, z), new(.019f, 1.888f, .045f), .006f, .003f);
                    for (int i = 0; i < 5; ++i)
                        trim.Panel(brass, new(4.64f, .42f + .44f * i, z), new(.017f, .046f, .056f), .005f, .002f);
                }
            }
            trim.Panel(timber, new(4.451f, 2.295f, 4.75f), new(4.203f, .035f, .399f), .009f, .004f, Across);
            for (int i = 0; i < 4; ++i)
            {
                float y = .842f + i * .44f;
                trim.Panel(brass, new(4.611f, y, 4.75f), new(4.15f, .01f, .019f), .004f, .002f, Across);
                trim.Panel(light, new(4.611f, y - .005f, 4.75f), new(4.136f, .004f, .012f), .002f, .001f, Across);
            }
            // Lead's blanket curls around the eased front edge of the
            // credenza. Move only the loose cloth, not the folded layers.
            Refit(props.Find("f2_linen_console"), v => {
                if (v.y < .04f) v.y -= .007f;
                return v;
            }, fringe: v => {
                if (v.y > .45f && v.z > .24f)
                    v.z += .007f * (1 - Mathf.InverseLerp(.77f, .94f, v.y));
                return v;
            });
            GameTable(trim);
            trim.Install(props, "Club reading nook and table hardware");
        }

        private void GameTable(ArchitecturalProfiles trim)
        {
            var game = props.Find("f2_foosball");
            if (!game) return;
            Refit(game, v => {
                if (v.y < .04f) v.y += .015f;
                else if (v.y >= .9049f && v.y < .99f && Mathf.Abs(v.z) < .24f && Mathf.Abs(v.x) < .55f)
                {
                    if ((v - new Vector3(-.2f, .931f, .12f)).sqrMagnitude < .0004f) v.y += .004f;
                    else v.y += .014f * (.99f - v.y) / .085f;
                }
                return v;
            });
            // The eight shafts run in flanged bushings pressed into the two
            // oak cheeks. The inner and outer lips capture the 9 mm axle.
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 8; ++i)
                {
                    var axis = new Vector3(13 - .516f + i * .148f, .99f, 6);
                    var dir = Vector3.forward * side;
                    trim.Rod(nickel, axis + dir * .324f, axis + dir * .406f, .022f, .002f, 20);
                    trim.Rod(charcoal, axis + dir * .401f, axis + dir * .417f, .026f, .003f, 24);
                    trim.Rod(brass, axis + dir * .415f, axis + dir * .421f, .015f, .001f, 20);
                }
            }
        }
    }
}
