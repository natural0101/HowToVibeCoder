using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // All dimensions in the original floor frame, metres. Nothing here owns
    // triggers, doors, progression, raycasts or the state of a signal.
    internal sealed partial class SecurityFixtures
    {
        private readonly Transform hall, props;
        private readonly ProfileResources keep;
        private readonly Material black, nickel, oak, bronze, opal, enamel;
        private static readonly Quaternion Across = Quaternion.Euler(0, 90, 0);
        private static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);

        internal static void Install(Floor4Director director)
        {
            Transform structure = null, stations = null;
            foreach (var root in director.gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "Floor4_Architecture") structure = root.transform;
                if (root.name == "Floor4_Props") stations = root.transform;
            }
            if (!structure || !stations || !structure.Find("SecurityWorkZones")) return;
            var room = new SecurityFixtures(structure, stations);
            room.Arrival();
            room.Post();
            room.Optics();
            room.Reception();
            room.Workroom();
            room.Polygraph();
            room.Files();
            room.Stacks(director.GetComponent<SecurityDirectory>());
            room.Portals();
            room.Gallery(director);
            room.Flight(director.Boss);
            room.Exit();
            DepartmentLighting.Fit(director, 4, director.Boss ? director.Boss.VisualRoot : null);
        }

        private SecurityFixtures(Transform structure, Transform stations)
        {
            hall = structure;
            props = stations;
            keep = hall.gameObject.AddComponent<ProfileResources>();
            black = Finish("Petrol lacquer", 34, 49, 56, .28f, .43f);
            nickel = Finish("Brushed palladium", 167, 182, 191, .58f, .47f);
            oak = Finish("Quarter sawn oak", 145, 105, 71, .04f, .26f);
            bronze = Finish("Burnished bronze", 199, 157, 88, .61f, .46f);
            opal = Finish("Warm opal lens", 255, 227, 188, .05f, .31f, 1.65f);
            enamel = Finish("Parchment enamel", 230, 225, 210, .08f, .32f, .25f);
        }

        private Material Finish(string label, byte red, byte green, byte blue,
            float metal, float smooth, float glow = .045f)
        {
            var mat = keep.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label });
            Color tint = new Color32(red, green, blue, 255);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", smooth);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", tint.linear * glow);
            return mat;
        }

        private void Wash(string label, Vector3 eye, Vector3 aim, float energy, float reach, float cone)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(hall, false);
            lamp.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
            lamp.type = LightType.Spot;
            lamp.spotAngle = cone;
            lamp.innerSpotAngle = .64f * cone;
            lamp.color = new Color32(255, 235, 205, 255);
            lamp.intensity = energy;
            lamp.range = reach;
            lamp.shadows = LightShadows.None;
        }
    }
}
