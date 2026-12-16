using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FinishMezzanine(Transform skyline)
        {
            if (!skyline) return;
            var slab = skyline.Find("Mezzanine");
            var glazing = skyline.Find("Balustrade");
            var cap = skyline.Find("Handrail");
            var lining = skyline.Find("MezzanineUndersideSoffit/MezzanineSoffitPanel");
            var lip = skyline.Find("MezzanineUndersideSoffit/MezzanineFrontFascia");
            if (!slab || !glazing || !cap || !lining || !lip) return;
            foreach (var piece in new[] { slab, glazing, cap, lining, lip })
                if (piece.GetComponent<Collider>() || !piece.GetComponent<MeshRenderer>()) return;
            var template = transform.Find("Floor1_GroundHallAndTechStairs/StreetBackdrop_West");
            if (!template || !template.TryGetComponent<MeshRenderer>(out var source) || !source.sharedMaterial) return;
            var glass = LocalFinish(source.sharedMaterial);
            glass.SetColor("_BaseColor", new Color(.36f, .53f, .51f, .29f));
            var steel = Finish(new Color32(68, 61, 52, 255), true);
            steel.SetFloat("_Metallic", .62f);
            var veneer = Resources.Load<Material>("LiftVeneer");
            var walnut = veneer ? LocalFinish(veneer) : _shell;
            if (veneer) walnut.SetTextureScale("_BaseMap", new Vector2(.51f, .79f));
            var opal = Finish(new Color32(249, 218, 172, 255), true);
            opal.EnableKeyword("_EMISSION");
            opal.SetColor("_EmissionColor", new Color(1.31f, .913f, .546f));

            // End the concrete and its walnut lining at the inside face of
            // the mullions. No load or fastener bears on the curtain glass.
            void CutBack(Transform part, float depth)
            {
                var size = part.localScale;
                part.localPosition += Vector3.forward * ((depth - size.z) * .5f);
                part.localScale = new Vector3(size.x, size.y, depth);
            }
            CutBack(slab, 4.215f);
            CutBack(lining, 4.245f);
            glazing.GetComponent<MeshRenderer>().enabled = false;
            cap.GetComponent<MeshRenderer>().enabled = false;
            lip.GetComponent<MeshRenderer>().enabled = false;
            var balcony = Node(skyline, "South gallery", new Vector3(0, 6.46f, 33.6f));

            const float edge = 35.6f, span = 4.45f;
            var rim = new ArchitecturalProfiles();
            var panes = new ArchitecturalProfiles();
            var flat = Quaternion.Euler(-90, 0, 0);
            void Rail(Vector3 start, float yaw, float length, int bays)
            {
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3 At(float x, float y) => start + q * new Vector3(x, y, 0);
                void Bar(Material m, float h, float height, float depth, float r)
                    => rim.Panel(m, At(.5f * length, h), new Vector3(length, height, depth), r, r * .6f, q);
                Bar(steel, .048f, .096f, .09f, .009f);
                Bar(_trim, .089f, .012f, .096f, .005f);
                Bar(steel, 1.024f, .033f, .04f, .006f);
                Bar(_trim, 1.04f, .015f, .063f, .006f);
                Bar(walnut, 1.071f, .062f, .074f, .021f);
                float pitch = length / bays;
                for (int p = 0; p <= bays; p++)
                {
                    bool end = p == bays;
                    if ((p % 2 == 0 || end) && (p > 0 || yaw == 0))
                    {
                        rim.Panel(steel, At(p * pitch, .551f), new Vector3(.036f, .94f, .046f),
                            .007f, .004f, q, 3, 2);
                        rim.Panel(_trim, At(p * pitch, .114f), new Vector3(.057f, .046f, .061f),
                            .008f, .005f, q, 3, 2);
                    }
                    if (end) continue;
                    float left = p % 2 == 0 ? .024f : .006f;
                    float right = p % 2 == 1 || p == bays - 1 ? .024f : .006f;
                    panes.Panel(glass, At((p + .5f) * pitch + (left - right) * .5f, .551f),
                        new Vector3(pitch - left - right, .96f, .022f), .005f, .002f, q, 2, 1);
                }
            }
            Rail(new Vector3(-edge, 0, .12f), 0, edge * 2, 64);
            for (int side = -1; side <= 1; side += 2)
            {
                Rail(new Vector3(side * edge, 0, .12f), -90, 4.06f, 3);
                var turn = Quaternion.Euler(0, -90, 0);
                rim.Panel(steel, new Vector3(side * 35.814f, -.178f, 2.084f),
                    new Vector3(4.26f, .403f, .078f), .012f, .007f, turn);
                rim.Panel(walnut, new Vector3(side * 35.857f, -.179f, 2.079f),
                    new Vector3(4.241f, .292f, .025f), .009f, .005f, turn);
                foreach (float y in new[] { -.014f, -.342f })
                    rim.Panel(_trim, new Vector3(side * 35.858f, y, 2.076f),
                        new Vector3(4.254f, .023f, .045f), .008f, .004f, turn);
                // Square end blocks cover the joint between return and cap.
                rim.Panel(_trim, new Vector3(side * edge, 1.07f, .12f),
                    new Vector3(.093f, .074f, .093f), .016f, .009f);
                rim.Panel(steel, new Vector3(side * edge, .051f, .12f),
                    new Vector3(.106f, .103f, .106f), .013f, .006f);
            }
            rim.Install(balcony, "Bronze shoe and handrail", renderOnly: true);
            panes.Install(balcony, "Laminated balustrade", false);

            // The sixteen bays repeat along the soffit. Four short batches
            // keep their bounds local when the player looks along the window.
            for (int run = 0; run < 4; ++run)
            {
                var frame = new ArchitecturalProfiles();
                float mid = (run - 1.5f) * 4 * span;
                float length = span * 4;
                if (run == 0 || run == 3)
                {
                    float end = Mathf.Sign(mid) * 35.716f;
                    frame.Panel(steel, new Vector3(end, -.178f, -.024f),
                        new Vector3(.232f, .401f, .063f), .013f, .007f);
                    frame.Panel(walnut, new Vector3(end, -.179f, -.062f),
                        new Vector3(.223f, .292f, .03f), .011f, .006f);
                    foreach (float y in new[] { -.014f, -.342f })
                        frame.Panel(_trim, new Vector3(end, y, -.062f),
                            new Vector3(.229f, .023f, .047f), .008f, .004f);
                }
                frame.Panel(steel, new Vector3(mid, -.178f, -.024f), new Vector3(length, .401f, .063f), .013f, .007f);
                frame.Panel(walnut, new Vector3(mid, -.179f, -.062f), new Vector3(length - .009f, .292f, .03f), .011f, .006f);
                foreach (float y in new[] { -.014f, -.342f })
                    frame.Panel(_trim, new Vector3(mid, y, -.062f), new Vector3(length - .004f, .023f, .047f), .008f, .004f);
                for (int bay = 0; bay < 4; ++bay)
                {
                    float x = mid + (bay - 1.5f) * span;
                    float head = Mathf.Abs(Mathf.Abs(x) - 20.025f) < .01f ? 4.50f : 4.74f;
                    foreach (float z in new[] { .4f, 3.98f })
                    {
                        Vector3 Point(float h) => new Vector3(x, h, z);
                        frame.Panel(steel, Point(.016f), new Vector3(.22f, .22f, .032f), .042f, .009f, flat, 3, 2);
                        frame.Panel(steel, Point(head - .021f), new Vector3(.262f, .262f, .042f), .046f, .008f, flat, 3, 2);
                        frame.Rod(steel, Point(.03f), Point(head - .04f), .022f, .003f, 12, 1);
                        frame.Rod(_trim, Point(.031f), Point(.156f), .038f, .006f, 12, 1);
                        frame.Rod(_trim, Point(head - .196f), Point(head - .04f), .041f, .006f, 12, 1);
                    }
                    frame.Panel(steel, new Vector3(x, -.435f, 2.109f), new Vector3(.111f, .076f, 4.19f), .013f, .007f);
                    frame.Panel(_trim, new Vector3(x, -.468f, 2.109f), new Vector3(.051f, .013f, 4.164f), .005f, .002f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float centre = x + side * 1.14f;
                        frame.Panel(walnut, new Vector3(centre, -.405f, 2.098f),
                            new Vector3(2.155f, 4.193f, .018f), .014f, .004f, flat, 3, 2);
                        frame.Panel(steel, new Vector3(centre, -.421f, .345f),
                            new Vector3(2.146f, .026f, .14f), .009f, .005f);
                        frame.Panel(opal, new Vector3(centre, -.435f, .345f),
                            new Vector3(2.094f, .02f, .081f), .009f, .006f);
                    }
                }
                frame.Install(balcony, "Hangers and soffit " + run, renderOnly: true);
            }
        }
    }
}
