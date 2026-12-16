using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void Vestibule()
        {
            var joinery = new ArchitecturalProfiles();
            var entrance = new Vector3(-5.93f, Base, .477f);
            // Bell mouth to the flight, stepped jambs with the light source
            // tucked into the return. Clear height measured from the terrazzo.
            void Surround(Material m, float inset, float width, float face, float back, float lip) =>
                joinery.Arch(m, entrance, 1.59f, 2.402f, .227f, inset, inset + width, face, back, lip);
            Surround(walnut, 0, .105f, -.052f, .263f, .013f);
            Surround(satin, .018f, .024f, -.063f, -.042f, .006f);
            Surround(bronze, .094f, .024f, -.069f, .004f, .008f);
            Surround(light, -.002f, .006f, .136f, .155f, .002f);
            joinery.Panel(dark, new Vector3(-4.68f, -2.08f, .447f), new Vector3(.577f, .508f, .066f), .047f, .008f);
            joinery.Panel(bronze, new Vector3(-4.68f, -2.08f, .42f), new Vector3(.548f, .48f, .012f), .027f, .005f);

            foreach (Transform item in hall)
            {
                string name = item.name;
                if (name == "StreetDoorHandle_L" || name == "StreetDoorHandle_R" ||
                    name == "BronzeArris" || name == "StreetSkirt" || name == "Dado" ||
                    name.StartsWith("StreetMullion_", System.StringComparison.Ordinal))
                {
                    if (item.TryGetComponent<Renderer>(out var old)) old.enabled = false;
                    continue;
                }
                if (name == "HallWash")
                {
                    var lamp = item.GetComponent<Light>();
                    lamp.color = new Color(1f, .941f, .852f);
                    lamp.intensity = 3.2f;
                    lamp.range = 5.34f;
                }
                if (name == "RecessedDownlight" && item.eulerAngles.x > 86f)
                    item.GetComponent<Light>().intensity = 2.54f;
                if (name == "HonedTerrazzoSlab") item.GetComponent<Renderer>().sharedMaterial = tread;
                if (name == "StreetGlazingFill")
                {
                    item.localPosition = new Vector3(-8.66f, -1.32f, 2.89f);
                    var lamp = item.GetComponent<Light>();
                    lamp.intensity = 2.54f;
                    lamp.range = 4.31f;
                    lamp.color = new Color(.83f, .904f, 1f);
                }
            }

            // Continuous wainscot below the glazed notices, with real
            // thickness, rails and end returns between the existing fins.
            void Dado(float x1, float x2, float z, float side)
            {
                float width = x2 - x1;
                float x = (x1 + x2) * .5f;
                joinery.Panel(walnut, new Vector3(x, -3.2f, z + side * .016f),
                    new Vector3(.9f, width, .039f), .016f, .006f, Quarter);
                joinery.Panel(bronze, new Vector3(x, -2.75f, z + side * .027f),
                    new Vector3(width, .037f, .055f), .01f, .008f);
                joinery.Panel(satin, new Vector3(x, -2.726f, z + side * .027f),
                    new Vector3(width, .013f, .048f), .005f, .003f);
            }
            float previous = -9.943f;
            foreach (float end in new[] { -8.80f, -6.45f, -4.10f, -1.75f, .60f, 1.89f })
            {
                Dado(previous, end - .03f, -5.26f, 1);
                Dado(previous, end - .03f, 5.26f, -1);
                previous = end + .03f;
            }
            // Existing screw heads, print sheets and interaction plane sit
            // above the new stepped edge of the bulletin frame.
            joinery.Panel(bronze, new Vector3(-5.18f, -2.13f, -5.239f), new Vector3(1.073f, .739f, .045f), .041f, .009f);
            joinery.Panel(walnut, new Vector3(-5.18f, -2.13f, -5.222f), new Vector3(.694f, 1.026f, .019f), .028f, .006f, Quarter);
            // Stone-lined access side of the lift: previously a lightless
            // blank corner. Preserve the service route all the way around.
            joinery.Panel(stone, new Vector3(-2.992f, -2.048f, 2.811f), new Vector3(4.382f, 3.424f, .018f), .008f, .004f, Across);
            joinery.Panel(bronze, new Vector3(-2.973f, -2.741f, 2.816f), new Vector3(4.36f, .034f, .024f), .012f, .005f, Across);
            joinery.Panel(bronze, new Vector3(-3.104f, -2.062f, .479f), new Vector3(.08f, 3.42f, .094f), .024f, .013f);
            foreach (float z in new[] { 1.12f, 3.68f })
            {
                joinery.Panel(dark, new Vector3(-.6f, -.413f, z), new Vector3(3.21f, .211f, .087f), .092f, .016f, Flat, 9);
                joinery.Panel(light, new Vector3(-.6f, -.469f, z), new Vector3(3.023f, .093f, .035f), .045f, .008f, Flat, 8);
                Lit("Lift side gallery", new Vector3(-.61f, -1.068f, z), 2.18f, 4.2f);
            }
            // A rolled threshold, two lines of anti-slip inlay and a fixed
            // jamb on each side stop short of the working indicators.
            Vector3 foot = new Vector3(1.871f, Base, -2);
            joinery.Arch(bronze, foot, 2.705f, 2.516f, .11f, 0f, .144f, -.072f, .101f, .017f, Across);
            joinery.Arch(satin, foot, 2.705f, 2.516f, .11f, .034f, .054f, .093f, .115f, .007f, Across);
            foreach (float x in new[] { 1.892f, 1.946f })
                joinery.Panel(rubber, new Vector3(x, Base + .006f, -2), new Vector3(.012f, 2.654f, .003f), .005f, .001f, Flat);
            joinery.Install(hall, "Vestibule / bulletin frame, stair and lift reveals", renderOnly: true);
            Shopfront();
        }

        private void Shopfront()
        {
            // The pavement backdrop is viewed through fixed sidelights and
            // two leaves. One set of pull handles, bracketed to the meeting
            // stiles, not a pair of rods floating in front of one giant pane.
            var window = new ArchitecturalProfiles();
            void Bar(Material m, float z, float y, float w, float h, float x, float depth, float r) =>
                window.Panel(m, new Vector3(x, y, z), new Vector3(w, h, depth), r, Mathf.Min(.008f, r * .5f), Across);
            foreach (float z in new[] { -5.21f, -4.06f, -3.126f, -.874f, .197f, 1.955f, 3.53f, 5.21f })
            {
                Bar(dark, z, -2.062f, .078f, 3.467f, -10.018f, .15f, .012f);
                Bar(satin, z, -2.063f, .018f, 3.45f, -9.938f, .017f, .006f);
            }
            Bar(dark, 0, -1.269f, 10.505f, .104f, -10.004f, .142f, .014f);
            Bar(bronze, 0, -1.297f, 10.508f, .018f, -9.928f, .025f, .007f);
            Bar(dark, 0, -3.751f, 10.518f, .094f, -10.004f, .147f, .011f);
            Bar(bronze, 0, -3.71f, 10.5f, .017f, -9.932f, .018f, .005f);
            foreach (int dir in new[] { -1, 1 })
            {
                float middle = -2f + dir * .542f;
                Bar(bronze, -2f + dir * .034f, -2.524f, .062f, 2.408f, -10.024f, .104f, .009f);
                Bar(dark, middle, -3.609f, 1.08f, .181f, -10.018f, .07f, .012f);
                Bar(satin, middle, -3.535f, 1.075f, .018f, -9.974f, .026f, .006f);
                Bar(satin, middle, -2.274f, 1.074f, .028f, -10.081f, .006f, .006f);
                Bar(dark, middle, -1.369f, 1.079f, .113f, -9.998f, .088f, .011f);
                Bar(bronze, -2f + dir * .78f, -1.375f, .403f, .095f, -9.917f, .088f, .026f);
                Vector3 grip = new Vector3(-9.813f, -2.65f, -2 + dir * .172f);
                window.Rod(satin, grip + Vector3.down * .49f, grip + Vector3.up * .49f, .023f, .009f, 20, 3);
                foreach (float level in new[] { -.381f, .381f })
                {
                    Vector3 pin = grip + Vector3.up * level;
                    window.Rod(bronze, pin, pin + Vector3.left * .253f, .016f);
                    window.Rod(dark, pin + Vector3.left * .251f, pin + Vector3.left * .28f, .047f, .005f, 24);
                    window.Rod(satin, pin + Vector3.left * .245f, pin + Vector3.left * .255f, .038f);
                }
            }
            Bar(satin, 2.209f, -2.274f, 6.082f, .028f, -10.081f, .006f, .006f);
            Bar(satin, -4.184f, -2.274f, 2.126f, .028f, -10.081f, .006f, .006f);
            window.Install(hall, "Shopfront / transom, stiles and pull handles", renderOnly: true);
            Lit("Glazed transom", new Vector3(-9.13f, -1.495f, -1.916f), 1.58f, 3.67f);
        }
    }
}
