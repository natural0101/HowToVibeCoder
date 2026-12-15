using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Settlement(Floor3Director floor)
        {
            var frame = new ArchitecturalProfiles();
            var paper = Finish("Contract stock", 233, 227, 210, .02f, .183f, .06f);
            foreach (Transform item in props)
            {
                if (item.name != "f4_contract_lectern") continue;
                float x = item.position.x;
                if (Mathf.Abs(Mathf.Abs(x) - 3) > .001f || Mathf.Abs(item.position.z + 22) > .001f) continue;
                var label = props.Find(x < 0 ? "F3_SettlementLabel-1" : "F3_SettlementLabel1");
                if (!label || label.GetComponentInChildren<Collider>()) continue;

                // The width, face material, UVs and interactive station stay
                // put. Clear the brass fins and the plinth of the lift behind.
                ReportLectern.Fit(item, keep, true);
                if (item.TryGetComponent<MeshRenderer>(out var surface))
                {
                    var finishes = surface.sharedMaterials;
                    for (int i = 0; i < finishes.Length; ++i)
                        if (finishes[i] && finishes[i].name.StartsWith("Printed agreement", System.StringComparison.Ordinal))
                            finishes[i] = paper;
                    surface.sharedMaterials = finishes;
                }

                label.position = new Vector3(x, 1.3544f, -21.992f);
                foreach (int side in new[] { -1, 1 })
                {
                    float leg = x + side * .328f;
                    frame.Panel(ink, new(leg, 1.193f, -22.011f), new(.021f, .168f, .068f), .008f, .004f);
                    frame.Panel(brass, new(leg, 1.261f, -22.011f), new(.026f, .013f, .081f), .005f, .003f);
                }
                frame.Panel(brass, new(x, 1.079f, -21.724f), new(.701f, .014f, .005f), .006f, .002f);
                Wash("Reading pool", new(x, 2.86f, -21.365f), new(x, 1.174f, -21.941f), 2.76f, 2.14f, 56);
                var light = new Vector3(x, 2.922f, -21.365f);
                frame.Panel(ink, light, new(.736f, .14f, .071f), .043f, .008f, Flat);
                frame.Panel(glow, light - Vector3.up * .036f, new(.659f, .096f, .012f), .029f, .004f, Flat);
                foreach (int side in new[] { -1, 1 })
                {
                    float rod = x + side * .245f;
                    frame.Rod(nickel, new(rod, 2.951f, -21.365f), new(rod, 7.359f, -21.365f), .013f);
                    frame.Rod(ink, new(rod, 7.313f, -21.365f), new(rod, 7.362f, -21.365f), .051f, .005f);
                }

                // Separate dry-ink impression, only on the sheet actually
                // selected. Also updated by a loaded or synced decision.
                var stamp = new ArchitecturalProfiles();
                var pigment = Finish("Stamp pad", 123, 32, 48, .01f, .28f);
                stamp.Panel(pigment, new(-.012f, 0, -.006f), new(.027f, .006f, .0006f), .002f, .00016f,
                    Flat * Quaternion.Euler(0, 0, -43));
                stamp.Panel(pigment, new(.014f, 0, .003f), new(.048f, .006f, .0006f), .002f, .00016f,
                    Flat * Quaternion.Euler(0, 0, 46));
                var imprint = stamp.Install(props, "Settlement mark", false);
                imprint.transform.SetPositionAndRotation(new(x - .018f, 1.1522f, -21.847f), Quaternion.Euler(0, 172, 0));
                label.gameObject.AddComponent<SettlementMark>().Bind(floor, x < 0 ? 1 : 2, imprint);
            }
            frame.Install(structure, "Price cards and task lights");
        }
    }
}
