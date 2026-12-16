using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {
        private static void SeatOutputLiner(Mesh mesh, Vector3[] points)
        {
            // The dark liner and the light shell have coincident faces at
            // z=.020 behind the frog. Move the entire insert, not the roller,
            // on the instance copy, before the cabinet is turned to the aisle.
            if (mesh.subMeshCount < 2) return;
            var moved = new bool[points.Length];
            foreach (int i in mesh.GetTriangles(1))
            {
                if (moved[i]) continue;
                var p = points[i];
                if (p.x is < -.271f or > .591f || p.y is < .749f or > .931f || p.z is < .019f or > .061f) continue;
                moved[i] = true;
                points[i].z -= .002f;
            }
        }

        private void Records()
        {
            var archive = Room("Zone_06_ArchivePrintServer");
            if (!archive) return;
            ReverseFace(archive.Find("Archive_MFD"), SeatOutputLiner);
            var p = new ArchitecturalProfiles();
            // The rear feet overhang the old sill once the controls face
            // the aisle. Join a projecting steel edge with a matte insert.
            p.Panel(nickel, new(-8, .895f, 3.165f), new(2.84f, .052f, .03f), .006f, .002f, Flat);
            p.Panel(charcoal, new(-8, .884f, 3.19f), new(2.815f, .039f, .015f), .006f, .002f);
            StandOffs(archive.Find("Sign_Archive_Print"), .069f);
            foreach (Transform item in props)
                if (item.name == "f2_cafe_table" && item.position.z < -17)
                    Glides(item, -.005f, .048f, .25f);

            // The former east desk pool was baked into the worktop only:
            // a hooded strip bounces light across the chair backs as well.
            foreach (int side in new[] { -1, 1 })
            {
                float x = 19 + 1.65f * side;
                p.Rod(charcoal, new(x, 3.764f, -2.825f), new(x, 4.405f, -2.825f), .009f);
                p.Rod(nickel, new(x, 4.366f, -2.825f), new(x, 4.403f, -2.825f), .046f);
            }
            p.Panel(charcoal, new(19, 3.736f, -2.825f), new(4.102f, .082f, .175f), .026f, .007f);
            p.Panel(light, new(19, 3.695f, -2.825f), new(4.062f, .143f, .019f), .02f, .006f, Flat);
            p.Install(props, "Print bench return and studio suspension");
            WorkLight("East office fill", new(19, 3.67f, -2.825f), 36f, 7.9f);
            WorkLight("Print station fill", new(-8, 3.994f, 1.938f), 12f, 4.45f);
            // The archive pendants light the carpet in the bake, but the
            // moving figure went black between the high shelves and table.
            WorkLight("Archive aisle pendant", new(-12, 4.24f, -20), 34f, 7.5f);
            var rim = WorkLight("Archive transom", new(-17.4f, 3.65f, -23.73f), 32f, 7.2f);
            rim.transform.rotation = Quaternion.LookRotation(new Vector3(-.2f, -.86f, 1));
            rim.color = new Color32(207, 220, 255, 255);
            rim.spotAngle = 110;
        }

        private Light WorkLight(string name, Vector3 position, float intensity, float range)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(props, false);
            lamp.transform.SetPositionAndRotation(position, Flat);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 127;
            lamp.innerSpotAngle = 78;
            lamp.color = new Color32(255, 237, 211, 255);
            lamp.intensity = intensity;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
            return lamp;
        }
    }
}
