using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // One instance per directory, after the floor has installed its authored
    // fixtures. Only a moving part's own fittings ride on its frame.
    internal sealed partial class StudioFitout
    {
        private readonly Dictionary<string, Transform> roots = new();
        private readonly Transform props;
        private readonly ProfileResources keep;
        private readonly Material enamel, nickel, brass, charcoal, timber, light;
        private static readonly Quaternion Across = Quaternion.Euler(0, 90, 0);
        private static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);

        internal static void Install(Transform props)
        {
            if (!props || props.name != "Floor2_HR_Props") return;
            var shop = new StudioFitout(props);
            shop.Landing();
            shop.WaitingRoom();
            shop.Glazing();
            shop.Reception();
            shop.Lounge();
            shop.Kitchen();
            shop.Conference();
            shop.Records();
            shop.Washroom();
            shop.Pitch();
        }

        private StudioFitout(Transform props)
        {
            this.props = props;
            keep = props.gameObject.AddComponent<ProfileResources>();
            foreach (var root in props.gameObject.scene.GetRootGameObjects())
                roots[root.name] = root.transform;
            enamel = Finish("Glazed ivory", 232, 224, 201, .09f, .34f, .09f);
            nickel = Finish("Silvered channel", 178, 169, 149, .58f, .54f, .025f);
            brass = Finish("Satin brass", 202, 156, 96, .61f, .48f, .045f);
            charcoal = Finish("Bottle green powder coat", 47, 62, 57, .26f, .41f, .035f);
            timber = Finish("Smoked oak", 92, 63, 48, .04f, .32f, .03f);
            light = Finish("Frosted opal insert", 255, 227, 183, 0, .38f, 1.65f);
        }

        private Material Finish(string label, byte r, byte g, byte b, float metal, float smooth, float glow = 0)
        {
            var m = keep.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label });
            Color tint = new Color32(r, g, b, 255);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (glow > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", tint.linear * glow);
            }
            return m;
        }

        private void Landing()
        {
            var trim = new ArchitecturalProfiles();
            // The broad passage at each side of the lift is walkable. Return
            // the shaft only to the actual edge of the curtain wall mullion.
            foreach (int end in new[] { -1, 1 })
            {
                float front = end > 0 ? 22.84f : 23.14f;
                float back = 24.005f;
                float span = back - front;
                float mid = end * (front + span * .5f);
                trim.Panel(charcoal, new(0, 3.984f, mid), new(8.742f, .842f, span + .024f), .015f, .005f);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * 4.379f;
                    trim.Panel(charcoal, new(x, 2.2f, mid), new(span + .012f, 4.4f, .022f), .008f, .004f, Across);
                    // Each joint lands in the recessed backing, including the
                    // narrower reveals between the lift and the window mullion.
                    int stiles = end > 0 ? 10 : 8;
                    float pitch = (span - .062f) / stiles;
                    for (int i = 0; i < stiles; ++i)
                    {
                        float z = end * (front + .031f + pitch * (i + .5f));
                        float face = side * 4.394f;
                        trim.Panel(timber, new(face, 1.862f, z), new(pitch - .008f, 3.385f, .014f),
                            .004f, .003f, Across, 2, 1);
                        trim.Panel(timber, new(face, 3.963f, z), new(pitch - .008f, .766f, .014f),
                            .004f, .003f, Across, 2, 1);
                    }
                    trim.Panel(nickel, new(x, .084f, mid), new(span + .021f, .168f, .042f), .008f, .004f, Across);
                    trim.Panel(brass, new(x, 3.563f, mid), new(span + .018f, .026f, .051f), .006f, .003f, Across);
                    trim.Panel(charcoal, new(side * 4.405f, 2.199f, end * 23.956f),
                        new(.07f, 4.404f, .1f), .006f, .003f);
                    trim.Panel(nickel, new(side * 4.472f, 4.374f, mid),
                        new(span + .014f, .052f, .19f), .009f, .003f, Across);
                    trim.Panel(light, new(side * 4.53f, 4.347f, mid),
                        new(span - .04f, .008f, .024f), .003f, .002f, Across);
                }
            }

            // The north end steps down to stone; the pitch end meets oak
            // only one millimetre below the textile. No new collision surface.
            trim.Panel(nickel, new(0, .0081f, 18.016f), new(6.6f, .033f, .0162f), .006f, .003f, Flat);
            trim.Panel(brass, new(0, .015f, 17.976f), new(6.496f, .025f, .0066f), .006f, .002f, Flat);
            trim.Panel(nickel, new(0, .0161f, -10.016f), new(6.6f, .04f, .0038f), .006f, .001f, Flat);
            trim.Panel(brass, new(0, .015f, -9.976f), new(6.496f, .025f, .0066f), .006f, .002f, Flat);
            foreach (int side in new[] { -1, 1 })
            {
                trim.Panel(nickel, new(side * 3.34f, .004f, 4), new(.08f, 28.079f, .008f), .004f, .0018f, Flat);
                float x = side * (4.22f * .345f);
                trim.Rod(nickel, new(x, 4.377f, 11.6f), new(x, 4.408f, 11.6f), .057f, .005f, 24);
                trim.Rod(brass, new(x, 4.325f, 11.6f), new(x, 4.38f, 11.6f), .022f);
            }
            trim.Install(props, "Lift shaft returns and textile thresholds");

            var title = props.Find("F2_EntranceTitle");
            if (!title) return;
            var plate = title.Find("F2_EntranceTitleSatinPlate");
            if (!plate || !plate.TryGetComponent<MeshRenderer>(out var surface)) return;
            // Keep the original live type, face and four machined standoffs.
            surface.sharedMaterial = Finish("Backlit title enamel", 239, 230, 198, .03f, .36f, .42f);
            var casework = new ArchitecturalProfiles();
            casework.Panel(brass, new(0, 0, .011f), new(2.193f, .323f, .02f), .023f, .005f);
            casework.Panel(charcoal, new(0, 0, .041f), new(2.148f, .292f, .052f), .026f, .007f);
            casework.Panel(light, new(0, -.147f, .04f), new(2.016f, .008f, .016f), .003f, .002f);
            casework.Install(title, "Floor directory lightbox");
        }
    }
}
