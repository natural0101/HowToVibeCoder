using HowToVibeCoder.Core;
using UnityEngine;
using HowToVibeCoder.Entities;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        // Re-use one mesh per fitting, including its finishes. The host
        // transform stays in the source model's frame, not the camera's.
        private System.Func<Transform, Transform> Fitting(ArchitecturalProfiles p, string label)
        {
            var mesh = keep.Own(p.CreateMesh("Bound " + label, out var mats));
            return parent =>
            {
                var fitting = new GameObject(label) { layer = parent.gameObject.layer };
                fitting.transform.SetParent(parent, false);
                fitting.AddComponent<MeshFilter>().sharedMesh = mesh;
                fitting.AddComponent<MeshRenderer>().sharedMaterials = mats;
                return fitting.transform;
            };
        }

        private System.Action<Transform> DropLead(string model, Vector3 port, float z)
        {
            var wire = new ArchitecturalProfiles();
            var a = port + Vector3.forward * .026f;
            Vector3 foot = new(port.x, .749f, z), b = foot + Vector3.up * .012f;
            wire.Rod(black, port, a, .009f, .002f, 12);
            wire.Rod(black, foot, b, .021f, .004f);
            var p = a + Vector3.forward * ((z - a.z) * .79f);
            var q = b + Vector3.up * ((a.y - b.y) * .47f);
            var path = new Vector3[12];
            for (int i = 0; i < path.Length; ++i)
            {
                float t = i / (path.Length - 1f), k = 1 - t;
                path[i] = a * (k * k * k) + 3f * (p * k + q * t) * (t * k) + b * (t * t * t);
            }
            wire.Rail(black, path, Vector3.right, .004f, 10);
            var install = Fitting(wire, "Sheathed lead");
            return desk =>
            {
                var outer = desk.Find(model);
                if (!outer) return;
                var lead = install(desk).gameObject;
                // Either the holder or its first child may leave the desk.
                outer.gameObject.AddComponent<DeskFlex>().Lead = lead;
                var device = outer.Find(model);
                if (device) device.gameObject.AddComponent<DeskFlex>().Lead = lead;
            };
        }

        private void Workroom()
        {
            var wide = DropLead("f1_monitor_38", new(.109f, 1.055f, .138f), .312f);
            var portrait = DropLead("f1_monitor_27_vert", new(-.483f, .996f, .076f), .304f);
            var tower = DropLead("f1_pc_tower", new(.638f, .862f, .26f), .35f);
            var film = new MaterialPropertyBlock();
            var strip = new ArchitecturalProfiles();
            foreach (Transform desk in props)
            {
                if (desk.name != "Floor1_AAA_Workstation") continue;
                var card = desk.Find("f1_acc_rfid_badge/f1_acc_rfid_badge");
                if (card)
                {
                    // Rest the clip and the lower corners on the surface.
                    // The CAD print is on +Z; do not turn the entire holder.
                    card.SetPositionAndRotation(desk.TransformPoint(.43f, .752812f, -.18f),
                        desk.rotation * Quaternion.Euler(-86.99237f, 158f, 0));
                }
                foreach (var panel in desk.GetComponentsInChildren<MeshRenderer>())
                {
                    if (panel.name != "OLED assembly") continue;
                    var board = panel.sharedMaterials;
                    for (int i = 0; i < board.Length; i++)
                    {
                        if (!board[i] || !board[i].name.StartsWith("Screen_", System.StringComparison.Ordinal)) continue;
                        panel.GetPropertyBlock(film, i);
                        film.SetFloat("roughnessFactor", .54f);
                        film.SetFloat("_Smoothness", .46f);
                        panel.SetPropertyBlock(film, i);
                    }
                }
                wide(desk);
                portrait(desk);
                tower(desk);
                Pendant(strip, desk.position + new Vector3(0, 3.42f, -.138f), 7.14f);
            }
            strip.Install(hall, "Suspended luminaires");
            SoundWall();
            WallDial();
        }

        private void Pendant(ArchitecturalProfiles p, Vector3 at, float ceiling)
        {
            p.Panel(black, at, new(2.42f, .284f, .098f), .128f, .016f, Flat, 9);
            p.Panel(bronze, at - Vector3.up * .036f, new(2.425f, .289f, .016f), .131f, .005f, Flat, 9);
            p.Panel(opal, at - Vector3.up * .054f, new(2.317f, .199f, .021f), .098f, .008f, Flat, 9);
            foreach (int side in new[] { -1, 1 })
            {
                var low = at + new Vector3(.877f * side, .044f, 0);
                Vector3 high = new(low.x, ceiling + .003f, low.z);
                p.Rod(black, low, high, .009f, .001f, 10);
                p.Rod(nickel, low, low + Vector3.up * .082f, .019f);
                p.Rod(nickel, high - Vector3.up * .038f, high, .057f, .005f);
            }
            Wash("Reading light", at - Vector3.up * .086f, at - Vector3.up * 2.6f, 13f, 4.65f, 85f);
        }

        // Stagger the oak battens over charcoal felt. The full lining and
        // its raking light remain behind the existing skirting line at foot level.
        private void SoundWall()
        {
            var p = new ArchitecturalProfiles();
            var felt = Finish("Absorber", 53, 78, 82, .01f, .17f);
            foreach (float x in new[] { 12f, 16f, 20f, 24f })
            {
                p.Panel(black, new(x, 2.86f, 23.82f), new(3.88f, 3.586f, .112f), .204f, .018f);
                p.Panel(felt, new(x, 2.86f, 23.76f), new(3.81f, 3.516f, .042f), .176f, .013f);
                for (int i = -10; i <= 10; ++i)
                {
                    float y = 2.86f + .266f * Mathf.Cos(i * .312f);
                    float height = 2.667f - .172f * (Mathf.Abs(i) / 3);
                    p.Panel(oak, new(x + .167f * i, y, 23.723f), new(.126f, height, .056f),
                        .061f, .011f, default, 5, 2);
                }
                p.Panel(bronze, new(x, 4.567f, 23.633f), new(3.375f, .337f, .060f), .099f, .014f, Flat);
                p.Panel(opal, new(x, 4.536f, 23.543f), new(3.119f, .075f, .019f), .037f, .005f, Flat);
                Wash("Acoustic bay", new(x, 4.46f, 23.49f), new(x, 2.6f, 23.723f), 6f, 4.59f, 118f);
            }
            p.Install(hall, "Acoustic bays");
        }

        private void WallDial()
        {
            // Sink the face into a stepped case. Its local -Z looks into the room.
            var p = new ArchitecturalProfiles();
            for (int i = 0; i < 3; i++)
            {
                float width = 8.31f - 1.65f * i;
                p.Panel(black, new(0, 0, -.024f * i), new(width, .816f + .44f * i, .044f),
                    .19f, .012f);
                p.Panel(bronze, new(0, 0, -.024f * i - .022f), new(width - .061f, .763f + .44f * i, .012f),
                    .17f, .004f);
                p.Panel(black, new(0, 0, -.024f * i - .028f), new(width - .089f, .735f + .44f * i, .010f),
                    .161f, .003f);
            }
            void Rim(Material m, float r, float back, float front) =>
                p.Rod(m, Vector3.back * back, Vector3.back * front, r, .011f, 96);
            Rim(nickel, 1.232f, -.026f, .112f);
            Rim(black, 1.218f, .098f, .144f);
            Rim(bronze, 1.151f, .134f, .162f);
            Rim(enamel, 1.113f, .151f, .168f);
            for (int i = 0; i < 12; ++i)
            {
                var place = Quaternion.Euler(0, 0, 30f * i);
                bool main = i % 3 == 0;
                p.Panel(black, place * new Vector3(0, main ? .933f : .985f, -.173f),
                    new(main ? .071f : .039f, main ? .228f : .124f, .014f), .015f, .004f, place);
            }
            Rim(black, .093f, .165f, .252f);
            Rim(bronze, .060f, .246f, .268f);
            var boss = p.Install(hall, "Bureau clock").transform;
            boss.SetPositionAndRotation(new Vector3(25.805f, 3.214f, 10), Across);
            Transform Hand(string label, float reach, float width, float level, Material material)
            {
                var h = new ArchitecturalProfiles();
                h.Panel(material, new(0, reach * .5f, -level), new(width, reach, .015f),
                    .018f, .003f);
                return h.Install(boss, label, false).transform;
            }
            var clock = boss.gameObject.AddComponent<SecurityClock>();
            clock.Hour = Hand("Hours", .591f, .091f, .191f, black);
            clock.Minute = Hand("Minutes", .826f, .052f, .213f, black);
            clock.Second = Hand("Seconds", .977f, .027f, .235f,
                Finish("Vermilion", 166, 42, 28, .10f, .28f));
            clock.SetHands();
        }
    }
}
