using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // Dimensioned returns and light fittings, in the floor's own frame.
    // Install only in the full scene and after all game objects are bound.
    internal sealed partial class TradingFixtures
    {
        private readonly Dictionary<string, Transform> roots = new();
        private readonly Transform structure, props;
        private readonly ProfileResources keep;
        private readonly Material stone, brass, nickel, ash, ink, glow, lining;
        private static readonly Quaternion Across = Quaternion.Euler(0, 90, 0);
        private static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);

        internal static void Install(Floor3Director floor)
        {
            var building = new TradingFixtures(floor);
            if (!building.structure || !building.props) return;
            building.Entry();
            building.Signals();
            building.Exchange();
            building.Service();
            building.Farm(floor);
            building.Hoist(floor);
            building.Settlement(floor);
            building.ServerRoom();
            building.Cooling();
            DepartmentLighting.Fit(floor, 3, floor.Boss ? floor.Boss.VisualRoot : null);
        }

        private TradingFixtures(Floor3Director floor)
        {
            foreach (var root in floor.gameObject.scene.GetRootGameObjects())
                roots[root.name] = root.transform;
            if (!roots.TryGetValue("Floor3_Architecture", out structure) ||
                !roots.TryGetValue("Floor3_Props", out props)) return;
            keep = structure.gameObject.AddComponent<ProfileResources>();
            stone = Finish("Honed blue basalt", 89, 98, 107, .08f, .34f, .045f);
            brass = Finish("Pale brass lipping", 200, 161, 96, .65f, .46f, .04f);
            nickel = Finish("Satin titanium", 153, 165, 173, .63f, .53f, .035f);
            ash = Finish("Heat treated ash", 102, 71, 54, .06f, .29f, .045f);
            ink = Finish("Blackened metal", 44, 51, 56, .42f, .36f, .045f);
            glow = Finish("Fluted opal", 255, 232, 198, .02f, .38f, 1.65f);
            lining = Finish("Ivory reveal", 208, 203, 188, .08f, .38f, .04f);
        }

        private Material Finish(string label, byte red, byte green, byte blue,
            float metal, float smooth, float emission = 0)
        {
            var m = keep.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label });
            Color tint = new Color32(red, green, blue, 255);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (emission > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", tint.linear * emission);
            }
            return m;
        }

        private void Wash(string label, Vector3 eye, Vector3 aim, float energy, float reach, float cone)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(structure, false);
            lamp.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
            lamp.type = LightType.Spot;
            lamp.spotAngle = cone;
            lamp.innerSpotAngle = .64f * cone;
            lamp.color = new Color32(255, 238, 216, 255);
            lamp.intensity = energy;
            lamp.range = reach;
            lamp.shadows = LightShadows.None;
        }
    }
}
