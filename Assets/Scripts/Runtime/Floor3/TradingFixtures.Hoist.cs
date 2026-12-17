using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Hoist(Floor3Director floor)
        {
            var boss = floor.Boss;
            if (!boss || !boss.VisualRoot || !boss.CoreAnchor || !boss.ShaftHatch) return;
            // An inspection strip on the approach side. The amber pendant
            // behind the shaft remains the arrival cue and the warm rim.
            var rail = new ArchitecturalProfiles();
            var diffuser = Finish("Inspection glass", 202, 230, 255, .02f, .43f, 2.26f);
            rail.Panel(ink, new(-3.05f, 4.627f, -10.64f), new(1.856f, .251f, .087f), .082f, .012f, Flat);
            rail.Panel(nickel, new(-3.05f, 4.578f, -10.64f), new(1.754f, .211f, .022f), .074f, .008f, Flat);
            rail.Panel(diffuser, new(-3.05f, 4.559f, -10.64f), new(1.703f, .168f, .019f), .061f, .004f, Flat);
            rail.Install(structure, "Shaft inspection rail");
            Wash("Inspection wash", new(-3.05f, 4.503f, -10.64f), new(0, 1.52f, -14.52f), 48f, 10.8f, 72f);
            var shell = Finish("Deep graphite", 40, 46, 55, .81f, .40f);
            var sleeves = Finish("Worn copper", 152, 84, 55, .71f, .47f);
            var alloy = Finish("Blued titanium", 106, 124, 142, .81f, .38f);
            var p = new ArchitecturalProfiles();
            Vector3 On(float depth) => new(0, 1.9f, depth);
            p.Rod(shell, On(.248f), On(.878f), .181f, .017f, 32);
            p.Rod(alloy, On(.428f), On(.503f), .242f, .015f, 32);
            p.Rod(shell, On(.645f), On(.827f), .256f, .021f, 32);
            p.Rod(sleeves, On(.706f), On(.766f), .269f, .008f, 32);

            // A hollow rear bell seats the stock ring. Leave the ceramic
            // channels, spindle, and the animated front of the core exposed.
            var path = new List<(Vector3 center, Vector3 outside)>();
            for (int i = 0; i <= 56; ++i)
            {
                float a = (i % 56) * Mathf.PI / 28;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                path.Add((dir * .377f, dir));
            }
            p.Band(shell, path, .848f, .954f, -.146f, .081f, .014f, Flat, On(0));
            p.Band(alloy, path, .907f, .962f, .017f, .087f, .008f, Flat, On(0));
            p.Band(sleeves, path, .852f, .871f, .068f, .085f, .005f, Flat, On(0));
            p.Rod(alloy, On(.792f), On(.861f), .32f, .014f, 40);
            for (int i = 0; i < 8; ++i)
            {
                float a = (i + .5f) * Mathf.PI / 4;
                Vector3 At(float r, float d) => On(d) + new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), 0);
                p.Rod(alloy, At(.227f, .646f), At(.409f, .866f), .038f, .004f);
                p.Rod(shell, At(.354f, .81f), At(.398f, .864f), .061f, .007f, 8);
            }
            foreach (int s in new[] { -1, 1 })
            {
                foreach (int h in new[] { -1, 1 })
                {
                    Vector3 Axle(float depth) => new(.274f * s, 1.9f + h * .196f, depth);
                    p.Rod(shell, Axle(.219f), Axle(.637f), .084f, .007f, 12);
                    p.Rod(alloy, Axle(.591f), Axle(.851f), .051f, .006f);
                    p.Rod(sleeves, Axle(.593f), Axle(.649f), .091f, .005f, 12);
                }
                var pipe = new Vector3[12];
                pipe[0] = new Vector3(s * .422f, 1.747f, .216f);
                for (int i = 0; i <= 9; ++i)
                {
                    float a = Mathf.PI * i / 18;
                    pipe[i + 1] = new Vector3(s * (.341f + .081f * Mathf.Cos(a)), 1.747f, .686f + .081f * Mathf.Sin(a));
                }
                pipe[11] = new Vector3(s * .214f, 1.747f, .767f);
                p.Rail(sleeves, pipe, Vector3.up, .031f);
                p.Rod(alloy, pipe[0], new(s * .422f, 1.747f, .49f), .048f, .007f);
            }
            p.Install(boss.VisualRoot, "Reactor spider and return circuit");
            // Shared contact edge for the high and reduced-detail toes. Fix
            // these to the joint itself, not to one of the mutually exclusive
            // skins, so a change of viewing distance cannot shift the fulcrum.
            var hips = boss.VisualRoot.Find("f3_boss_leviathan/f3_boss_leviathan_Rig/Root/Hips");
            if (hips)
                foreach (string side in new[] { "Left", "Right" })
                {
                    var joint = hips.Find(side + "Thigh/" + side + "Shin/" + side + "Foot");
                    if (!joint) continue;
                    bool left = side == "Left";
                    float x = left ? -.68f : .632f;
                    var shoe = new ArchitecturalProfiles();
                    shoe.Panel(shell, new(0, .009f, .622f), new(.091f, .086f, .018f), .026f, .005f, Flat);
                    shoe.Panel(alloy, new(0, .018f, .63f), new(.074f, .059f, .012f), .017f, .004f, Flat);
                    float high = left ? .0786f : .059f;
                    shoe.Panel(shell, new(0, (high + .016f) / 2, .622f), new(.012f, high - .016f, .004f), .004f, .001f);
                    var pad = shoe.Install(joint, "Pivot shoe").transform;
                    pad.SetPositionAndRotation(boss.VisualRoot.TransformPoint(x, 0, 0), boss.VisualRoot.rotation);
                }
            var deck = new ArchitecturalProfiles();
            // The hoist saddle nests between the cross-members. Two 14 mm
            // lifting blades fit through the 20 mm centre joint as it closes.
            deck.Panel(alloy, new(0, -.0015f, .098f), new(2.442f, 1.407f, .003f), .171f, .001f, Flat);
            var yoke = new ArchitecturalProfiles();
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * .67f;
                deck.Panel(shell, new(x, .0003f, .098f), new(.846f, 1.212f, .0009f), .11f, .0003f, Flat);
                for (int j = -4; j <= 4; ++j)
                    deck.Panel(ink, new(x, .00087f, .098f + j * .122f), new(.763f, .017f, .00053f), .008f, .0002f, Flat);
                deck.Panel(ink, new(side * 1.146f, .0003f, .098f), new(.038f, 1.124f, .001f), .015f, .0004f, Flat);
                deck.Panel(brass, new(side * 1.146f, .0008f, .098f), new(.013f, 1.066f, .001f), .006f, .0004f, Flat);
                float z = side * .347f + .098f;
                deck.Panel(nickel, new(0, -2.104f, z), new(.584f, 4.202f, .014f), .036f, .003f, Across);
                yoke.Panel(shell, new(0, -.089f, z), new(2.214f, .174f, .196f), .074f, .027f);
                yoke.Panel(ink, new(0, -.425f, z), new(.548f, .818f, .259f), .046f, .009f);
                yoke.Panel(alloy, new(0, -.225f, z), new(.557f, .064f, .271f), .022f, .008f);
                foreach (int bearing in new[] { -1, 1 })
                {
                    float end = bearing * .93f;
                    yoke.Rod(nickel, new(bearing * .226f, -.6f, z), new(end, -.111f, z), .048f, .01f);
                    yoke.Rod(sleeves, new(end, -.087f, z - .112f), new(end, -.087f, z + .112f), .038f);
                }
            }
            var saddle = deck.Install(structure, "Shaft lifting saddle").transform;
            var fork = yoke.Install(saddle, "Sliding lift crosshead").transform;
            floor.gameObject.AddComponent<LeviathanMount>().Bind(boss, saddle, fork);
        }
    }
}
