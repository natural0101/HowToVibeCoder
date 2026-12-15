using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // A handheld review sheet for the two standing jobs. The remote
    // worker has a real laptop and doesn't need a second display.
    internal static class ReviewSlate
    {
        internal static GameObject Make(Transform parent)
        {
            var pad = new GameObject("Review folio");
            pad.transform.SetParent(parent, false);
            var keeper = pad.AddComponent<ProfileResources>();
            Material Ink(string name, byte r, byte g, byte b, float glow)
            {
                var m = keeper.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name });
                Color tint = new Color32(r, g, b, 255);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Smoothness", .36f);
                if (glow > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", tint.linear * glow);
                }
                return m;
            }
            var p = new ArchitecturalProfiles();
            var cover = Ink("Calfskin sleeve", 70, 57, 48, 0);
            var bezel = Ink("Champagne edging", 184, 160, 104, .04f);
            var screen = Ink("Ink display", 33, 54, 53, .14f);
            var print = Ink("Warm paper", 231, 221, 193, .38f);
            var status = Ink("Selected entry", 110, 211, 176, .54f);
            var flat = Quaternion.Euler(90, 0, 0);
            p.Panel(cover, Vector3.zero, new(.226f, .156f, .015f), .015f, .004f, flat);
            p.Panel(bezel, new(0, .006f, 0), new(.219f, .149f, .006f), .012f, .002f, flat);
            p.Panel(screen, new(0, .009f, 0), new(.213f, .143f, .002f), .01f, .0007f, flat);
            p.Panel(status, new(-.053f, .0101f, .05f), new(.071f, .009f, .001f), .002f, .0003f, flat);
            for (int i = 0; i < 4; ++i)
            {
                float z = .022f - i * .023f;
                float length = .081f + .012f * ((i * 3) % 4);
                p.Panel(print, new(-.089f + length * .5f, .0101f, z), new(length, .004f, .001f),
                    .0016f, .0003f, flat, 2, 1);
                p.Panel(i < 2 ? status : print, new(.068f, .0101f, z), new(.034f, .007f, .001f),
                    .002f, .0003f, flat, 2, 1);
            }
            p.Install(pad.transform, "Signed proofs");
            pad.SetActive(false);
            return pad;
        }
    }
}
