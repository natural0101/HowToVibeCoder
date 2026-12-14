using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FitGalleries(Transform root)
        {
            foreach (Transform item in root)
            {
                if (!item.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                string id = item.name;
                if (id.StartsWith("SouthGallery_Chair_") || id.StartsWith("EastGallery_Chair_"))
                {
                    // This version of the station already contains the chair,
                    // its casters and back. Keep the spare for other variants.
                    var desk = root.Find(id.Replace("_Chair_", "_Desk_"));
                    if (desk && desk.TryGetComponent<MeshFilter>(out var station) && station.sharedMesh &&
                        station.sharedMesh.vertexCount == 29173 && filter.sharedMesh.name == "OfficeChairMesh" &&
                        !item.GetComponent<Collider>() && item.TryGetComponent<MeshRenderer>(out var spare))
                        spare.enabled = false;
                    continue;
                }
                if (id.StartsWith("SouthGallery_Desk_"))
                    Mount(filter, Vector3.zero, 180);
                else if (id.StartsWith("EastGallery_Desk_"))
                {
                    // Turn the two end modules out to the aisles. The western
                    // half of the pod shares the bay with two staffed benches.
                    if (id.Contains("_W_"))
                        Mount(filter, new Vector3(.29f, .02f, -.34f));
                    else if (id.StartsWith("EastGallery_Desk_1_E_"))
                    {
                        bool first = item.position.z < 11.5f;
                        // A narrower end bay keeps the exposed glass edge
                        // inside the player stop at the adjacent filing unit.
                        var centre = new Vector3(33.87f, .02f, first ? 9.68f : 12.68f);
                        Mount(filter, centre - item.position, first ? 90 : -90, .847f);
                    }
                    else Mount(filter, Vector3.up * .02f);
                }
                else if (id.StartsWith("SouthGallery_Sofa_"))
                {
                    Mount(filter, Vector3.down * .02f);
                    BindRug(item);
                    GroundContact(item, Vector3.down * .012f, 3.19f, 1.72f);
                }
                else if (id.StartsWith("SouthGallery_CoffeeTable_"))
                {
                    Mount(filter, Vector3.down * .02f);
                    ReadingLamp(item, 1 + (id[^1] - '0'), .42f);
                }
                else if (id.StartsWith("EastGallery_CoffeeTable_"))
                    ReadingLamp(item, id.EndsWith("_0") ? 5 : 6);
                else if (id.StartsWith("EastGallery_Sofa_"))
                {
                    Mount(filter, Vector3.zero, 180);
                    GroundContact(item, Vector3.up * .002f, 3.19f, 1.72f);
                }
            }
            // Set each pot entirely on one surface. None of the planters is solid.
            void Plant(Transform plant, Vector3 location, float yaw, float size)
            {
                if (!plant || plant.GetComponentInChildren<Collider>()) return;
                plant.SetPositionAndRotation(location, Quaternion.Euler(0, yaw, 0));
                plant.localScale = Vector3.one * size;
            }
            Plant(root.Find("EastGallery_Ficus_1"), new Vector3(33, .02f, -20.05f), 131, .91f);
            Plant(root.Find("EastGallery_Ficus_0"), new Vector3(35.85f, 0, .54f), -47, .83f);
            var props = transform.Find("OfficeProps_347");
            Plant(props.Find("Prop_71_PottedFicus"), new Vector3(12.633f, 0, 3.2f), 78, .81f);
            Plant(props.Find("Prop_125_PottedFicus"), new Vector3(35.975f, 0, 15.58f), 163, .93f);
            Plant(props.Find("Prop_229_PottedFicus"), new Vector3(36.22f, 0, 3.81f), 32, .84f);
        }

        // Two short, independent benches straddle the glazed partition.
        // Leave the central 270 mm free for its post, mouldings and sill.
        private void DividerSeat(MeshFilter filter, float floor)
        {
            if (!filter.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var oxblood = Finish(new Color32(123, 56, 44, 255), true);
            oxblood.SetFloat("_Metallic", .035f);
            oxblood.SetFloat("_Smoothness", .36f);
            var welt = Finish(new Color32(154, 83, 55, 255), true);
            welt.SetFloat("_Metallic", .07f);
            var seat = new ArchitecturalProfiles();
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var face = Quaternion.Euler(0, sign < 0 ? 180 : 0, 0);
                var up = face * Quaternion.Euler(-90, 0, 0);
                Vector3 At(float x, float y, float z) => face * new Vector3(x, floor + y, z);
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    float x = leg * .603f;
                    seat.Panel(_shell, At(x, .012f, .305f), new Vector3(.143f, .317f, .024f), .047f, .008f, up);
                    seat.Panel(_trim, At(x, .03f, .305f), new Vector3(.133f, .307f, .018f), .043f, .005f, up);
                    seat.Panel(_shell, At(x, .178f, .302f), new Vector3(.197f, .302f, .072f), .032f, .009f,
                        face * Quaternion.Euler(0, 90, 0));
                    seat.Panel(_trim, At(x, .17f, .401f), new Vector3(.024f, .251f, .008f), .011f, .003f, face);
                }
                seat.Panel(_shell, At(0, .327f, .31f), new Vector3(1.678f, .34f, .057f), .044f, .011f, up);
                seat.Panel(_trim, At(0, .351f, .31f), new Vector3(1.68f, .343f, .009f), .044f, .003f, up);
                seat.Panel(_shell, At(0, .571f, .153f), new Vector3(1.672f, .469f, .03f), .055f, .01f, face);
                seat.Shell(oxblood, At(0, 0, .313f), up,
                    (.351f, 1.601f, .283f, .031f), (.357f, 1.66f, .338f, .049f),
                    (.373f, 1.692f, .352f, .054f), (.395f, 1.697f, .355f, .058f),
                    (.424f, 1.669f, .346f, .06f), (.439f, 1.613f, .323f, .061f),
                    (.444f, 1.566f, .276f, .059f));
                seat.Panel(welt, At(0, .386f, .313f), new Vector3(1.7f, .358f, .005f), .057f, .002f, up);
                for (int pad = -1; pad <= 1; pad += 2)
                {
                    seat.Shell(oxblood, At(pad * .418f, .622f, 0), face,
                        (.163f, .79f, .354f, .047f), (.17f, .826f, .378f, .055f),
                        (.187f, .831f, .382f, .057f), (.211f, .82f, .371f, .059f),
                        (.229f, .789f, .335f, .06f), (.233f, .739f, .278f, .062f));
                }
            }
            var mesh = seat.CreateMesh("Twin banquette", out var materials);
            _owned.Add(mesh);
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            renderer.lightmapIndex = -1;
            var shadow = filter.transform.Find("ContactShadowAO");
            if (shadow)
            {
                shadow.localPosition = Vector3.up * (floor + .002f);
                shadow.localScale = new Vector3(1.89f, 1.14f, 1);
            }
        }
    }
}
