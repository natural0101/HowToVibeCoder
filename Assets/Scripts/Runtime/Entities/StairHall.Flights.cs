using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void FitFlights()
        {
            // Twenty equal 190 mm rises as before. Splitting them 12/8 instead
            // of 10/10 buys a full 1.22 m level apron beyond the lift pilaster.
            // Both walking planes stay below the controller's 45 degree limit.
            var stair = new ArchitecturalProfiles();
            const float edge = .812f;
            void Landing(string name, float x0, float x1, float z0, float z1, float y, int facing)
            {
                var old = hall.Find(name);
                var center = new Vector3((x0 + x1) / 2, y - .12f, (z0 + z1) / 2);
                var size = new Vector3(x1 - x0, .24f, z1 - z0);
                old.localPosition = center;
                old.localScale = size;
                old.GetComponent<BoxCollider>().size = Vector3.one;
                stair.Panel(stone, center - Vector3.up * .016f, new Vector3(size.x, size.z, .208f), .015f, .006f, Flat);
                stair.Panel(tread, center + Vector3.up * .104f, new Vector3(size.x, size.z, .032f), .013f, .006f, Flat);
                float x = facing > 0 ? Left : Right;
                Edge(x, y, facing > 0 ? z0 : z1, facing);
            }
            void Edge(float x, float y, float z, int sign)
            {
                stair.Panel(satin, new Vector3(x, y - .015f, z - sign * .003f),
                    new Vector3(1.622f, .028f, .009f), .004f, .0025f, default, 3, 2);
                stair.Panel(rubber, new Vector3(x, y + .001f, z + sign * .028f),
                    new Vector3(1.535f, .028f, .003f), .009f, .001f, Flat, 3, 1);
            }
            Landing("Stair_MidLanding", -6.76f, -3.24f, Mid, 4.76f, Turn, 1);
            Landing("Flight2_Step_9", -4.92f, -3.2f, .60f, Last, 0, -1);

            // The tread module is reused: a stair has only two distinct
            // goings. Retain the individual walking surfaces in the hierarchy,
            // not a second set of invisible proxy steps.
            void Flight(int index, float x, float z, float end, float y, float top, int rises)
            {
                float rise = (top - y) / rises;
                float run = Mathf.Abs(end - z);
                int dir = end > z ? 1 : -1;
                float go = run / (rises - 1);
                var rotation = Quaternion.Euler(-dir * Mathf.Atan2(top - y, run) * Mathf.Rad2Deg, 0, 0);
                float len = Mathf.Sqrt(run * run + (top - y) * (top - y));
                Vector3 center = new Vector3(x, (y + top) * .5f, (z + end) * .5f);
                var ramp = hall.Find("Flight" + index + "_SmoothRampCollider");
                ramp.SetLocalPositionAndRotation(center - rotation * (Vector3.up * .07f), rotation);
                var shape = ramp.GetComponent<BoxCollider>();
                shape.center = Vector3.zero;
                shape.size = new Vector3(1.624f, .14f, len);
                // Closed stringers, stone waist, separate riser and a rolled
                // nosing with one flush grip strip. No bars hovering on a slope.
                float pitch = Mathf.Atan2(top - y - rise, run);
                float waist = run / Mathf.Cos(pitch);
                var slope = Quaternion.Euler(-dir * pitch * Mathf.Rad2Deg, 0, 0);
                var underside = center - Vector3.up * (rise * .5f + .038f + .089f / Mathf.Cos(pitch));
                stair.Panel(plaster, underside, new Vector3(1.616f, waist, .178f),
                    .014f, .006f, slope * Flat);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 middle = center + Vector3.right * (side * (edge + .012f))
                        + Vector3.up * (rise * .5f + .041f - .181f / Mathf.Cos(pitch));
                    stair.Panel(dark, middle, new Vector3(.035f, waist, .364f), .012f, .005f, slope * Flat);
                    stair.Panel(bronze, middle + slope * Vector3.up * .184f, new Vector3(.045f, waist, .012f),
                        .009f, .004f, slope * Flat);
                }
                var module = new ArchitecturalProfiles();
                module.Panel(tread, Vector3.zero, new Vector3(edge * 2, go + .004f, .032f),
                    .012f, .005f, Flat, 4, 2);
                Mesh treadMesh = resources.Own(module.CreateMesh("Honed tread " + index));
                for (int i = 0; i < rises; ++i)
                {
                    float front = z + dir * go * i;
                    float level = y + rise * (i + 1);
                    stair.Panel(plaster, new Vector3(x, level - .122f, front + dir * .018f),
                        new Vector3(edge * 2, rise - .006f, .036f), .008f, .004f, default, 3, 2);
                    if (i == rises - 1) break;
                    string label = "Flight" + index + "_Step_" + i;
                    var pad = hall.Find(label);
                    if (!pad)
                    {
                        pad = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                        pad.SetParent(hall, false);
                    }
                    pad.localPosition = new Vector3(x, level - .016f, front + dir * go * .5f);
                    pad.localScale = Vector3.one;
                    pad.GetComponent<MeshFilter>().sharedMesh = treadMesh;
                    var surface = pad.GetComponent<MeshRenderer>();
                    surface.sharedMaterial = tread;
                    surface.lightmapIndex = -1;
                    surface.enabled = true;
                    Edge(x, level, front, dir);
                }
            }
            Flight(1, Left, First, Mid, Base, Turn, 12);
            Flight(2, Right, Mid, Last, Turn, 0, 8);

            // A veneered stair spine below the height of the turn, capped
            // with a shallow metal saddle and tied back to the landing.
            stair.Panel(walnut, new Vector3(-5, (Base + Turn) / 2, 2.227f),
                new Vector3(Turn - Base, 3.022f, .114f), .048f, .022f, Across * Quarter);
            stair.Panel(bronze, new Vector3(-5, Turn - .011f, 2.227f),
                new Vector3(3.024f, .038f, .132f), .017f, .007f, Across);
            stair.Panel(dark, new Vector3(-5, Turn - .114f, 4.245f), new Vector3(1.012f, .21f, .128f), .012f, .006f, Across);
            stair.Install(hall, "Flights / limestone and honed treads");

            // Handrail plan and post heights share the same stationing as the
            // walking planes. The return is one semicircle over the half landing.
            var rails = new ArchitecturalProfiles();
            const float inner1 = -5.156f, inner2 = -4.844f;
            const float grip = 1.055f;
            for (int leg = 0; leg < 2; leg++)
            {
                bool lower = leg == 0;
                float x = lower ? inner1 : inner2;
                float from = lower ? First : Last, y = lower ? Base : 0f;
                int count = lower ? 11 : 7;
                float delta = (Mid - from) / count;
                float Floor(float z) => Mathf.LerpUnclamped(y, Turn, (z - from) / (Mid - from));
                // Constant length horizontal tangents join the curved guard.
                foreach (float height in new[] { .338f, .575f, .812f, grip })
                {
                    bool main = height == grip;
                    var path = new List<Vector3>();
                    float lead = lower ? .08f : .76f;
                    if (main) path.Add(new Vector3(x, y + height - .083f, from - lead));
                    path.Add(new Vector3(x, y + height, from - lead));
                    path.Add(new Vector3(x, y + height, from));
                    path.Add(new Vector3(x, Turn + height, Mid));
                    path.Add(new Vector3(x, Turn + height, Mid + .057f));
                    rails.Rail(main ? satin : bronze, Fillet(path, main ? .058f : .035f), Vector3.right, main ? .026f : .011f);
                    if (lower)
                    {
                        var bow = new Vector3[21];
                        for (int i = 0; i < bow.Length; ++i)
                        {
                            float phi = i * Mathf.PI / (bow.Length - 1);
                            bow[i] = new Vector3(-5f - .156f * Mathf.Cos(phi), Turn + height, Mid + .057f + .156f * Mathf.Sin(phi));
                        }
                        rails.Rail(main ? satin : bronze, bow, Vector3.up, main ? .026f : .011f);
                    }
                }
                void Standard(float z, float feet)
                {
                    var foot = new Vector3(x, feet, z);
                    var head = new Vector3(x, Floor(Mathf.Max(z, from)) + grip, z);
                    rails.Rod(dark, foot, head, .022f);
                    rails.Rod(bronze, foot, foot + Vector3.up * .018f, .057f, .004f, 24);
                    rails.Rod(trim, foot + Vector3.up * .017f, foot + Vector3.up * .044f, .03f);
                    rails.Rod(trim, head - Vector3.up * .059f, head - Vector3.up * .018f, .026f);
                }
                for (int i = 0; i < count; i += lower ? 3 : 2)
                    Standard(from + delta * (i + .52f), Mathf.Lerp(y, Turn, (i + 1f) / (count + 1f)));
                if (!lower) Standard(Last - .705f, 0f);

                float outside = lower ? -6.62f : -3.38f;
                float start = lower ? First + .08f : Last + .144f;
                float stop = Mid + .158f;
                Vector3 GripAt(float z) => new Vector3(outside, Floor(Mathf.Min(Mid, z)) + .967f, z);
                var startGrip = GripAt(start);
                var stopGrip = GripAt(stop);
                rails.Rail(satin, Fillet(new List<Vector3>
                    { startGrip + Vector3.down * .118f + (lower ? Vector3.zero : Vector3.back * .08f),
                        startGrip, GripAt(Mid), stopGrip, stopGrip + Vector3.down * .118f },
                    .061f), Vector3.right, .025f);
                for (int k = 0; k < 4; ++k)
                {
                    Vector3 top = GripAt(Mathf.Lerp(start + .089f, Mid - .067f, k / 3f));
                    Vector3 seat = top - Vector3.up * .10f;
                    Vector3 wall = new Vector3(lower ? -6.761f : -3.239f, seat.y, seat.z);
                    rails.Rod(dark, seat, wall, .011f);
                    rails.Rod(bronze, wall + Vector3.right * (lower ? .014f : -.014f), wall, .038f, .004f);
                    rails.Rod(dark, seat, top, .011f);
                }
            }
            rails.Install(hall, "Balustrade / continuous return", renderOnly: true);

            int marker = 0;
            foreach (Transform t in hall)
            {
                if (t.name == "StepMarker")
                {
                    t.localPosition = new Vector3(-6.754f, Base + .49f + .38f * marker,
                        First + (marker * 2 + 1) * (Mid - First) / 11);
                    marker++;
                }
                if (t.name == "PlaqueStud") t.GetComponent<Renderer>().enabled = false;
                if (t.name == "stair_mid_sign") t.localPosition = new Vector3(-5.96f, -.21f, 4.70f);
            }
        }

        // Quadratic tangent fillets around a rail centreline.
        private static Vector3[] Fillet(List<Vector3> corners, float radius)
        {
            var smooth = new List<Vector3> { corners[0] };
            for (int i = 1; i < corners.Count - 1; ++i)
            {
                Vector3 a = corners[i - 1] - corners[i], b = corners[i + 1] - corners[i];
                float d = Mathf.Min(radius, .48f * Mathf.Min(a.magnitude, b.magnitude));
                var entry = corners[i] + a.normalized * d;
                var exit = corners[i] + b.normalized * d;
                for (int j = 0; j <= 6; ++j)
                {
                    float t = j / 6f;
                    smooth.Add(Vector3.Lerp(Vector3.Lerp(entry, corners[i], t), Vector3.Lerp(corners[i], exit, t), t));
                }
            }
            smooth.Add(corners[corners.Count - 1]);
            return smooth.ToArray();
        }
    }
}
