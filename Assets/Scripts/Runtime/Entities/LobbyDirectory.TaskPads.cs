using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private readonly Dictionary<string, Mesh> _deskParts = new();
        private Material _hide, _wire;
        private static readonly Quaternion DeskPlane = Quaternion.Euler(-90, 0, 0);

        private Transform Tool(Transform desk, string name, Material material,
            System.Action<ArchitecturalProfiles> build)
        {
            if (!_deskParts.TryGetValue(name, out var mesh))
            {
                var parts = new ArchitecturalProfiles();
                build(parts);
                mesh = parts.CreateMesh(name);
                _owned.Add(mesh);
                _deskParts.Add(name, mesh);
            }
            Transform node = Node(desk, name, Vector3.zero);
            Render(node, mesh, material);
            return node;
        }

        private void FitDesk(Transform desk, bool usingMouse = false, float? seat = null)
        {
            var mouse = desk.Find("f1_mouse/f1_mouse");
            if (!mouse || !desk.Find("f1_desk_empty")) return;
            if (!_hide)
            {
                _hide = Finish(new Color32(47, 66, 59, 255), true);
                _hide.SetFloat("_Metallic", .02f);
                _hide.SetFloat("_Smoothness", .32f);
                _wire = Finish(new Color32(46, 43, 41, 255), true);
                _wire.SetFloat("_Metallic", .04f);
                _wire.SetFloat("_Smoothness", .23f);
            }
            // Place the reflection source close to the panel, not next to
            // the sitter's nose. The face still picks up the screen colour
            // without a clipped white patch when viewed from the aisle.
            var bounce = desk.Find("ScreenBounce");
            if (bounce && bounce.TryGetComponent<Light>(out var spill))
            {
                bounce.SetLocalPositionAndRotation(new Vector3(.012f, 1.088f, .021f),
                    Quaternion.LookRotation(new Vector3(0, -.38f, -1)));
                spill.type = LightType.Spot;
                spill.range = 1.18f;
                spill.spotAngle = 118f;
                spill.innerSpotAngle = 65f;
                spill.intensity = Mathf.Min(spill.intensity, .24f);
            }
            var kit = Node(desk, "Worktop fittings", Vector3.zero);
            // The authored 15 mm seat offsets move the hand across the
            // crown of the mouse. Compensate with the pad's compressed
            // thickness in millimetres. Nothing moves the collider or pose.
            int lane = Mathf.RoundToInt(seat.GetValueOrDefault() / .015f);
            float gauge = usingMouse ? lane switch
            {
                -4 => 7.20f, -3 => 7.22f, -2 => 7.74f, -1 => 7.01f,
                1 => 6.99f, 2 => 8.34f, 3 => 6.07f, _ => 6.5f
            } : 6.5f;
            float lift = gauge * .001f;
            mouse.localPosition += Vector3.up * lift;
            int cut = usingMouse ? lane : 0;
            Tool(kit, "Bound leather / mouse mat " + cut, _hide, m =>
                m.Panel(_hide, new Vector3(.32f, .75f + lift / 2, usingMouse ? -.142f : -.151f),
                    new Vector3(.14f, usingMouse ? .176f : .194f, lift), .019f, .0026f, DeskPlane, 5, 2));

            if (seat.HasValue)
            {
                Tool(kit, usingMouse ? "Divided palm rest" : "Keyboard palm rest", _hide, m =>
                {
                    void Rest(float x, float span, float y, float height, float z, float depth)
                    {
                        m.Shell(_hide, new Vector3(x, y, z), DeskPlane,
                            (0, span - .008f, depth - .01f, .016f),
                            (.004f, span, depth, .019f),
                            (.018f, span - .002f, depth - .009f, .017f),
                            (height - .004f, span - .014f, depth - .041f, .014f),
                            (height, span - .028f, depth - .069f, .004f));
                    }
                    Rest(.0115f, .317f, .75f, .0399f, -.269f, .082f);
                    if (usingMouse) Rest(.3045f, .149f, .75f, .0399f, -.271f, .078f);
                });
                // A 3 mm wear mat bridges the carpet pile to the soles.
                Tool(kit, "Chair wear mat", _wire, m =>
                    m.Panel(_wire, new Vector3(0, .02335f, -.181f), new Vector3(.46f, .334f, .0033f),
                        .043f, .0015f, DeskPlane, 5, 1));
            }

            WireDesk(kit, desk);
            // Fine sub-centimetre details are useful only at the nearest
            // benches; share the same tools across rows and cull the lot.
            var group = kit.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.058f, kit.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }

        private void WireDesk(Transform kit, Transform desk)
        {
            var strip = desk.Find("power_bar");
            if (strip)
            {
                // Three-outlet strip used to be half buried in the carpet.
                // Keep it off the foot line in an under-desk tray.
                strip.localPosition = new Vector3(.42f, .524f, .19f);
                Tool(kit, "Power basket", _wire, m =>
                {
                    m.Panel(_wire, new Vector3(.42f, .519f, .19f), new Vector3(.127f, .334f, .01f),
                        .023f, .004f, DeskPlane, 4, 2);
                    foreach (float x in new[] { .365f, .475f })
                        foreach (float z in new[] { .059f, .321f })
                            m.Panel(_wire, new Vector3(x, .616f, z), new Vector3(.012f, .195f, .03f),
                                .005f, .003f, default, 3, 1);
                    for (int i = 0; i < 3; i++)
                    {
                        var plug = new Vector3(.42f, .572f, .106f + i * .084f);
                        m.Rod(_wire, plug, plug + Vector3.up * .032f, .0175f, .004f, 12);
                        m.Rod(_wire, plug + Vector3.up * .03f, plug + Vector3.up * .145f, .0052f, .002f, 8, 1);
                    }
                });
            }

            void Drop(string owner, string key, Vector3 port, float z)
            {
                var device = desk.Find(owner);
                if (!device) return;
                Vector3 gland = new Vector3(port.x, .75f, z);
                var wire = Tool(kit, key, _wire, part =>
                {
                    // Small service loop behind the panel, terminating in a
                    // flush compression gland, clear of the rails and feet.
                    Vector3 a = port + Vector3.forward * .026f;
                    Vector3 b = gland + Vector3.up * .011f;
                    part.Rod(_wire, port, a, .009f, .002f, 10, 1);
                    part.Rod(_wire, gland, b, .021f, .004f, 12, 2);
                    Vector3 p = a + Vector3.forward * ((z - a.z) * .79f);
                    Vector3 q = b + Vector3.up * ((a.y - b.y) * .47f);
                    var path = new Vector3[12];
                    for (int i = 0; i < path.Length; ++i)
                    {
                        float t = i / (path.Length - 1f), k = 1 - t;
                        path[i] = a * (k * k * k) + 3f * (p * k + q * t) * (t * k) + b * (t * t * t);
                    }
                    part.Rail(_wire, path, Vector3.right, .004f, 8);
                });
                device.gameObject.AddComponent<DeskFlex>().Lead = wire.gameObject;
            }
            Drop("f1_monitor_38", "Wide panel flex", new Vector3(.109f, 1.055f, .138f), .312f);
            Drop("f1_monitor_27_vert", "Portrait panel flex", new Vector3(-.511f, .996f, .083f), .304f);
            Drop("f1_pc_tower", "Tower flex", new Vector3(.638f, .862f, .26f), .35f);
        }
    }
}
