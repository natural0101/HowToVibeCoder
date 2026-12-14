using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FitRackReadouts()
        {
            Material FinishEdge(Color32 color)
            {
                var m = RuntimeModelLoader.CreateUrpLitMaterial(color, .26f, .34f, (Color)color * .064f);
                _owned.Add(m);
                return m;
            }
            var graphite = FinishEdge(new Color32(60, 66, 70, 255));
            var brushed = FinishEdge(new Color32(145, 121, 92, 255));
            var traffic = new[]
            {
                FinishEdge(new Color32(20, 92, 73, 255)),
                FinishEdge(new Color32(137, 79, 13, 255)),
                FinishEdge(new Color32(165, 37, 18, 255))
            };

            foreach (Transform rack in transform)
            {
                if (!rack.TryGetComponent<InteractableStation>(out var station) || station.Kind != StationKind.ServerRack)
                    continue;
                if (!rack.Find("Display_noc_server_telemetry")) continue;
                // Keep the four independent hardware readings, including mains
                // power. Use the empty corner of the LCD header for service state.
                var bezel = new ArchitecturalProfiles();
                bezel.Panel(graphite, new Vector3(0, 1.51f, -.445f), new Vector3(.832f, .395f, .051f), .028f, .009f);
                for (int side = -1; side <= 1; side += 2)
                {
                    bezel.Panel(brushed, new Vector3(side * .412f, 1.51f, -.472f),
                        new Vector3(.012f, .332f, .04f), .005f, .003f);
                    bezel.Panel(graphite, new Vector3(side * .456f, 1.16f, -.446f),
                        new Vector3(.024f, 2.201f, .044f), .011f, .005f);
                }
                bezel.Install(rack, "Rack rails and NOC bezel");
                GameObject Header(int index, string ru, string en, string zh)
                {
                    var tab = Node(rack, "Service readout " + index, new Vector3(.219f, 1.638f, -.511f));
                    var plate = new ArchitecturalProfiles();
                    plate.Panel(traffic[index], Vector3.zero, new Vector3(.215f, .046f, .004f), .01f, .001f);
                    plate.Install(tab, "Gauge", false);
                    Letter(tab, 0, .199f, .032f, Stop.None, ru, en, zh);
                    return tab.gameObject;
                }
                station.BindRackLegend(Header(0, "В НОРМЕ", "ONLINE", "正常"),
                    Header(1, "ТЕХДОЛГ", "TECH DEBT", "技术债"), Header(2, "АВАРИЯ P1", "OUTAGE P1", "P1 故障"));
            }
        }
    }
}
