using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FinishNorthCar(Transform architecture)
        {
            var core = architecture.Find("CentralElevatorCore");
            if (!core || !core.Find("elevator_cabin_interior") || !core.Find("NorthElevatorCabinPanel")) return;
            var car = Node(core, "North car lining", Vector3.zero);
            var life = car.gameObject.AddComponent<ProfileResources>();
            Material Metal(byte r, byte g, byte b, float metal, float smooth, Color glow) =>
                life.Own(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(r, g, b, 255), metal, smooth, glow));
            var brass = Metal(208, 164, 98, .58f, .52f, new Color(.038f, .019f, .006f));
            var bronze = Metal(101, 69, 46, .39f, .43f, new Color(.018f, .008f, .004f));
            var satin = Metal(166, 152, 134, .44f, .48f, new Color(.024f, .019f, .012f));
            var light = Metal(255, 242, 207, .03f, .42f, new Color(1.37f, .974f, .586f));
            var stock = Resources.Load<Material>("LiftVeneer");
            var veneer = stock ? life.Own(new Material(stock) { name = "North car walnut" }) : _shell;
            if (stock) veneer.SetTextureScale("_BaseMap", new Vector2(.48f, .53f));
            var timber = Metal(128, 69, 50, .04f, .29f, new Color(.056f, .020f, .012f));
            var felt = Metal(102, 39, 43, .04f, .32f, new Color(.043f, .01f, .008f));
            var oak = Metal(86, 56, 37, .1f, .38f, new Color(.026f, .012f, .007f));
            var stone = Metal(66, 58, 53, .05f, .42f, new Color(.017f, .013f, .01f));
            var interior = core.Find("elevator_cabin_interior");
            foreach (Transform section in interior)
            {
                if (!section.TryGetComponent<MeshRenderer>(out var surface) || !surface.sharedMaterial) continue;
                string part = surface.sharedMaterial.name;
                switch (part)
                {
                    case "walnut": surface.sharedMaterial = timber; break;
                    case "walnut_dk": surface.sharedMaterial = oak; break;
                    case "burgundy": surface.sharedMaterial = felt; break;
                    case "brass_hi": surface.sharedMaterial = brass; break;
                    case "brass": surface.sharedMaterial = brass; break;
                }
                // Restore the datum of the inlay only in this half of the car.
                // Its brass strip shares a renderer with the cornice and rails.
                if (part is not ("brass" or "obsidian" or "travertine" or "nero")) continue;
                if (!section.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh ||
                    !mf.sharedMesh.isReadable || surface.isPartOfStaticBatch) continue;
                var floor = life.Own(Instantiate(mf.sharedMesh));
                floor.name = "Rebated car floor " + part;
                var verts = floor.vertices;
                var lower = section.InverseTransformVector(Vector3.down * .1f);
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 world = section.TransformPoint(verts[i]);
                    if (world.y < .124f && world.z < -4.16f) verts[i] += lower;
                }
                floor.vertices = verts;
                floor.RecalculateBounds();
                mf.sharedMesh = floor;
            }

            var p = new ArchitecturalProfiles();
            var along = Quaternion.Euler(0, 90, 0);
            var flat = Quaternion.Euler(90, 0, 0);

            // The through-car mesh has a central divider on this landing.
            // Carry the bookmatched lining back from the two jambs to the corners.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 2.806f;
                if (side < 0)
                    p.Panel(veneer, new Vector3(x, 1.65f, -8.17f), new Vector3(2.799f, 3.066f, .058f), .031f, .008f);
                else
                {
                    // The door return is split around the live station, with its face
                    // proud of the backplate rather than hidden in the new veneer.
                    p.Panel(veneer, new Vector3(2.946f, 1.65f, -8.17f),
                        new Vector3(2.519f, 3.066f, .058f), .019f, .008f);
                    p.Panel(veneer, new Vector3(1.545f, 2.466f, -8.17f),
                        new Vector3(.28f, 1.434f, .058f), .019f, .008f);
                    p.Panel(veneer, new Vector3(1.545f, .55f, -8.17f),
                        new Vector3(.28f, .866f, .058f), .019f, .008f);
                    p.Panel(brass, new Vector3(1.541f, 1.366f, -8.19f),
                        new Vector3(.31f, .783f, .024f), .018f, .005f);
                    p.Panel(bronze, new Vector3(1.541f, 1.366f, -8.177f),
                        new Vector3(.284f, .738f, .017f), .017f, .004f);
                }
                p.Panel(bronze, new Vector3(side * 1.376f, 1.64f, -8.172f),
                    new Vector3(.057f, 3.07f, .067f), .015f, .006f);
                p.Panel(brass, new Vector3(side * 1.387f, 1.61f, -8.134f),
                    new Vector3(.014f, 3.016f, .016f), .006f, .003f);
                p.Panel(bronze, new Vector3(x, .155f, -8.125f), new Vector3(2.784f, .162f, .044f), .016f, .005f);
                p.Panel(brass, new Vector3(x, .235f, -8.113f), new Vector3(2.785f, .018f, .033f), .006f, .003f);
                foreach (float offset in new[] { 1.72f, 2.888f, 4.056f })
                    p.Panel(brass, new Vector3(side * offset, 1.673f, -8.139f),
                        new Vector3(.015f, 2.851f, .018f), .006f, .003f);
                p.Panel(bronze, new Vector3(side * 1.274f, 2.344f, -4.229f),
                    new Vector3(.413f, 1.792f, .083f), .042f, .009f);
                p.Panel(brass, new Vector3(side * 1.274f, 2.354f, -4.269f),
                    new Vector3(.211f, 1.448f, .058f), .086f, .015f);
                p.Panel(light, new Vector3(side * 1.274f, 2.354f, -4.301f),
                    new Vector3(.151f, 1.375f, .064f), .073f, .022f);

                // The two original long rails terminated in mid-air.
                foreach (float z in new[] { -7.85f, -6.2f, -4.55f })
                {
                    p.Rod(brass, new Vector3(side * 4.10f, 1.166f, z),
                        new Vector3(side * 4.204f, 1.166f, z), .019f, .003f);
                    p.Rod(bronze, new Vector3(side * 4.153f, 1.166f, z),
                        new Vector3(side * 4.256f, 1.166f, z), .051f, .006f);
                }
                foreach (float z in new[] { -7.85f, -4.55f })
                    p.Rod(brass, new Vector3(side * 4.10f, 1.166f, z - .023f),
                        new Vector3(side * 4.10f, 1.166f, z + .023f), .031f, .008f);
                p.Rod(brass, new Vector3(side * 3.92f, 1.166f, -4.198f),
                    new Vector3(side * 3.92f, 1.166f, -4.332f), .022f, .004f);
                p.Panel(bronze, new Vector3(side * 4.152f, 1.657f, -4.407f),
                    new Vector3(.445f, 3.048f, .084f), .026f, .009f, along);
                p.Panel(brass, new Vector3(side * 4.105f, 1.657f, -4.438f),
                    new Vector3(.028f, 3.049f, .023f), .01f, .005f, along);
                p.Panel(brass, new Vector3(side * 4.19f, 1.36f, -6.217f),
                    new Vector3(3.887f, .035f, .043f), .011f, .004f, along);
            }

            // The plinth bridges the black gap below the offset stone inset.
            p.Panel(stone, new Vector3(0, -.006f, -6.167f), new Vector3(8.487f, 4.014f, .027f), .018f, .006f, flat);
            p.Panel(bronze, new Vector3(0, .069f, -4.225f), new Vector3(8.47f, .144f, .06f), .016f, .005f);
            for (int side = -1; side <= 1; side += 2)
                p.Panel(bronze, new Vector3(side * 4.18f, .069f, -6.19f), new Vector3(4.005f, .144f, .117f), .016f, .005f, along);
            p.Panel(satin, new Vector3(0, -.004f, -7.958f), new Vector3(2.414f, .863f, .029f),
                .016f, .006f, flat);
            for (int i = 0; i < 4; ++i)
                p.Panel(bronze, new Vector3(0, .01f, -7.772f - i * .112f),
                    new Vector3(2.397f, .016f, .006f), .006f, .002f, flat);

            p.Install(car, "North vestibule and rail returns");
            void Bounce(Vector3 at, Vector3 target, float power)
            {
                var fitting = Node(car, "Diffuser bounce", at);
                fitting.rotation = Quaternion.LookRotation(target - at);
                var l = fitting.gameObject.AddComponent<Light>();
                l.type = LightType.Spot;
                l.shadows = LightShadows.None;
                l.color = new Color(1f, .837f, .657f);
                l.range = 5.3f;
                l.spotAngle = 101;
                l.innerSpotAngle = 64;
                l.intensity = power;
            }
            Bounce(new Vector3(0, 2.94f, -6.93f), new Vector3(0, 1.2f, -4.225f), 8f);
            Bounce(new Vector3(0, 2.95f, -5.12f), new Vector3(.2f, 1.04f, -8.19f), 6f);
        }
    }
}
