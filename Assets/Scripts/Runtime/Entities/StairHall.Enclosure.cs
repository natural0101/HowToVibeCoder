using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private static readonly Quaternion Quarter = Quaternion.Euler(0, 0, 90);

        private void Enclose()
        {
            // The elevation returns into the shoulder of the central lift,
            // not into the lift doorway. Three tangent radii wrap the stair.
            var walls = new ArchitecturalProfiles();
            var outline = new List<(Vector3 center, Vector3 outside)>();
            const float rear = 4.845f, west = -6.845f, front = .622f, arc = .254f;
            void At(float x, float z, Vector3 normal) => outline.Add((new Vector3(x, 0, z), normal));
            void Corner(float x, float z, float degrees)
            {
                for (int i = 0; i <= 12; i++)
                {
                    float angle = (degrees + i * 7.5f) * Mathf.Deg2Rad;
                    Vector3 n = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    At(x + n.x * arc, z + n.z * arc, n);
                }
            }
            At(DoorX, 3.325f, Vector3.right);
            Corner(DoorX - arc, rear - arc, 0);
            Corner(west + arc, rear - arc, 90);
            int split = outline.Count;
            Corner(west + arc, front + arc, 180);
            At(-4.493f, front, Vector3.back);
            // Stop the low return at the vestibule opening. One face runs
            // the entire height of the stair, including both curved reveals.
            var ring = outline.GetRange(0, split + 1);
            walls.Band(plaster, ring, Base, 4.163f, -.088f, .085f, .004f);
            walls.Band(plaster, outline.GetRange(split, outline.Count - split),
                -.326f, 4.163f, -.088f, .085f, .004f);
            var landing = outline.GetRange(1, split - 1);
            walls.Band(bronze, landing, Turn + .068f, Turn + .179f, -.105f, -.085f, .004f);
            walls.Band(trim, landing, Turn + .176f, Turn + .188f, -.105f, -.085f, .003f);
            walls.Band(dark, outline, .001f, .133f, .083f, .106f, .005f);
            walls.Band(trim, outline, .134f, .144f, .084f, .106f, .003f);
            walls.Band(dark, outline, 3.87f, 4.18f, .084f, .114f, .008f);
            walls.Band(light, outline, 3.842f, 3.869f, .084f, .101f, .003f);
            walls.Band(bronze, outline, 3.816f, 3.842f, .084f, .111f, .005f);
            walls.Band(bronze, outline, 2.88f, 2.96f, -.12f, -.083f, .008f);
            walls.Band(light, outline, 2.96f, 2.996f, -.1f, -.083f, .003f);
            // The solid return past the sliding pocket. A horizontal bronze
            // shadow joint meets the existing lobby dado around the corner.
            walls.Band(bronze, outline, 1.039f, 1.061f, .083f, .091f, .003f);
            walls.Panel(plaster, new Vector3(-5f, 3.11f, 2.72f),
                new Vector3(3.62f, 4.10f, .16f), .152f, .019f, Flat, 9);
            walls.Panel(dark, new Vector3(-5f, 4.16f, 2.73f),
                new Vector3(3.8f, 4.39f, .084f), .293f, .018f, Flat, 9);
            walls.Panel(stone, new Vector3(-4.526f, 1.49f, .748f), new Vector3(.227f, 3.08f, .164f), .024f, .013f);
            walls.Panel(dark, new Vector3(-4.604f, 1.56f, .814f), new Vector3(.055f, 3.12f, .066f), .017f, .01f);
            // A slim soffit fixture follows each flight, set into the new
            // ceiling rather than attached to the office floor above it.
            foreach (float x in new[] { Left, Right })
            {
                walls.Panel(dark, new Vector3(x, 3.01f, 2.78f), new Vector3(.172f, 2.72f, .046f),
                    .085f, .01f, Flat, 10);
                walls.Panel(light, new Vector3(x, 2.983f, 2.78f), new Vector3(.098f, 2.615f, .017f),
                    .048f, .006f, Flat, 10);
            }
            // Lower wall dimensions and contact points are inherited from the
            // hall. New inside linings bridge the old daylight slit at slab level.
            walls.Panel(plaster, new Vector3(-3.232f, -1.902f, 1.9125f),
                new Vector3(2.825f, 3.802f, .022f), .007f, .003f, Across);
            walls.Panel(plaster, new Vector3(-6.7475f, -2.055f, .686f),
                new Vector3(.384f, 3.49f, .021f), .007f, .003f, Across);
            walls.Panel(plaster, new Vector3(-4.12f, -2.04f, .722f),
                new Vector3(1.742f, 3.496f, .023f), .009f, .004f);
            walls.Panel(plaster, new Vector3(-3.80f, 3.602f, .651f),
                new Vector3(1.506f, 1.122f, .402f), .012f, .004f);
            walls.Panel(dark, new Vector3(-5.96f, -.21f, 4.732f), new Vector3(1.19f, .354f, .06f), .041f, .01f);

            // Concealed side of the door pocket above and below the opening.
            walls.Panel(stone, new Vector3(DoorX, 3.426f, 2.086f),
                new Vector3(2.478f, 1.474f, .17f), .019f, .007f, Across);
            walls.Panel(dark, new Vector3(DoorX + .099f, 4.025f, 2.086f),
                new Vector3(2.478f, .31f, .03f), .012f, .004f, Across);
            walls.Panel(light, new Vector3(DoorX + .092f, 3.8555f, 2.086f),
                new Vector3(2.478f, .027f, .017f), .009f, .004f, Across);
            walls.Panel(bronze, new Vector3(DoorX + .097f, 3.829f, 2.086f),
                new Vector3(2.478f, .026f, .027f), .009f, .003f, Across);
            // Pocket depth 96 mm, leaf 48 mm plus flush finger recesses.
            foreach (int side in new[] { -1, 1 })
            {
                walls.Panel(side == 1 ? walnut : plaster, new Vector3(DoorX + side * .067f, 1.344f, 2.6975f),
                    new Vector3(2.69f, 1.255f, .038f), .012f, .005f, Across * Quarter);
                if (side == -1) continue;
                walls.Panel(dark, new Vector3(DoorX + .094f, .067f, 2.6975f),
                    new Vector3(1.255f, .133f, .021f), .008f, .003f, Across);
                walls.Panel(trim, new Vector3(DoorX + .094f, .139f, 2.6975f),
                    new Vector3(1.255f, .01f, .021f), .004f, .002f, Across);
            }
            for (int i = 0; i < 17; ++i)
            {
                float z = 2.226f + i * .063f;
                walls.Panel(walnut, new Vector3(DoorX + .103f, 1.414f, z),
                    new Vector3(2.52f, .042f, .039f), .016f, .009f, Across * Quarter, 4, 2);
            }
            walls.Panel(trim, new Vector3(DoorX + .099f, 1.41f, 3.31f), new Vector3(.02f, 2.528f, .03f), .007f, .005f, Across);
            // Wall light on the pocket, with turned brass caps.
            Vector3 foot = new Vector3(DoorX + .183f, 1.25f, 2.737f);
            walls.Panel(bronze, foot + new Vector3(-.059f, .405f, 0), new Vector3(.167f, 1.025f, .04f), .078f, .01f, Across, 9);
            walls.Rod(light, foot, foot + Vector3.up * .81f, .037f, .006f, 24);
            foreach (float h in new[] { 0f, .81f })
            {
                var joint = foot + Vector3.up * h;
                walls.Rod(trim, joint - Vector3.up * .035f, joint + Vector3.up * .035f, .046f, .005f, 24);
                walls.Rod(bronze, joint, joint + Vector3.left * .058f, .027f);
            }
            // The sconce was set at grip height on the steeper return.
            // Raise its original lens, bezel and all three light lobes together.
            foreach (Transform item in hall)
            {
                if (Mathf.Abs(item.localPosition.z - 3.38f) > .005f || item.localPosition.x > -6.5f) continue;
                if (item.name == "f1_prop_wall_sconce_bronze" || item.name.StartsWith("Sconce", System.StringComparison.Ordinal))
                    item.localPosition += Vector3.up * .634f;
            }
            LevelMarker(walls);
            walls.Install(hall, "Stair core / radiused limestone return", renderOnly: true);
            Solid("Core north return", new Vector3(-6.837f, 0, .55f), new Vector3(-4.50f, 3.04f, .708f));
            Solid("Stringer infill", new Vector3(-5.064f, Base, .736f), new Vector3(-4.936f, .853f, Mid - .105f));
            Solid("Pocket backing", new Vector3(DoorX - .092f, 0, Far), new Vector3(DoorX + .128f, 3.04f, 3.32f));
            // The three existing curb colliders follow the enclosure up.
            foreach (string edge in new[] { "East", "South", "West" })
            {
                var wall = hall.Find("Floor1_StairGuard_" + edge);
                var b = wall.GetComponent<BoxCollider>();
                var size = b.size;
                size.y = 3.05f / wall.localScale.y;
                b.size = size;
                b.center = Vector3.up * ((3.05f - 1.1f) * .5f / wall.localScale.y);
            }
            // Re-aim existing illumination into the two darker zones; the
            // upper landing and pocket require their own local light.
            var wash = hall.Find("LandingWash");
            wash.localPosition = new Vector3(-4.61f, .80f, 3.98f);
            wash.GetComponent<Light>().color = new Color(1f, .929f, .829f);
            wash.GetComponent<Light>().intensity = 1.74f;
            wash.GetComponent<Light>().range = 4.23f;
            var up = hall.Find("StairWallWash");
            up.localPosition = new Vector3(-5.88f, -.52f, 2.43f);
            up.GetComponent<Light>().color = new Color(1f, .938f, .86f);
            up.GetComponent<Light>().intensity = 1.89f;
            Lit("Landing ceiling", new Vector3(-4.1f, 2.68f, 2.18f), 3.14f, 4.4f);
            Lit("Pocket lamp", foot + new Vector3(.191f, .405f, 0), .46f, 2.1f);
        }

        // Raised metal floor number on the walnut return of the lift. The
        // direction is relative to the person facing the end of the flight.
        private void LevelMarker(ArchitecturalProfiles walls)
        {
            const float x = -3.883f, z = .863f, y = 1.706f;
            void Inlay(Vector3[] outline)
            {
                for (int i = 0; i < outline.Length; ++i) outline[i] += new Vector3(x, y, z);
                walls.Rail(satin, outline, Vector3.forward, .014f, 16);
            }
            var loop = new List<Vector3>();
            for (int j = 0; j <= 1; ++j)
                for (int i = 0; i <= 20; ++i)
                {
                    float t = (i / 20f + j) * Mathf.PI;
                    loop.Add(new Vector3(.105f + .084f * Mathf.Cos(t), (1 - 2 * j) * .112f + .084f * Mathf.Sin(t), 0));
                }
            loop.Add(loop[0]);
            Inlay(loop.ToArray());
            Inlay(Fillet(new List<Vector3> { new(-.043f, .123f, 0), new(-.144f, .212f, 0), new(-.144f, -.194f, 0) }, .067f));
            Inlay(new[] { new Vector3(-.14f, -.36f, 0), new Vector3(.174f, -.36f, 0) });
            Inlay(Fillet(new List<Vector3> { new(.093f, -.278f, 0), new(.177f, -.36f, 0), new(.093f, -.442f, 0) }, .034f));
        }

        private void Lit(string name, Vector3 at, float power, float range)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(hall, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, .943f, .86f);
            lamp.intensity = power;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
        }
    }
}
