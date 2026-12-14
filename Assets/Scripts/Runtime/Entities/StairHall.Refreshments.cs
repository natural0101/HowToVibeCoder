using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void Refreshments()
        {
            // The cabinet, machine and the loose cup share an imported mesh.
            // The tray, rear casting and cup sit 2.5 / 6 / 2 mm above the stone.
            var station = hall.parent.Find("Coffee_Machine_Station");
            if (station)
            {
                var feet = new ArchitecturalProfiles();
                feet.Panel(rubber, new Vector3(-.055f, .88925f, .055f),
                    new Vector3(.479f, .399f, .00254f), .032f, .001f, Flat);
                feet.Panel(rubber, new Vector3(-.055f, .891f, -.170f),
                    new Vector3(.436f, .041f, .0061f), .012f, .002f, Flat);
                feet.Rod(dark, new Vector3(.315f, .888f, 0), new Vector3(.315f, .89f, 0), .058f, .0008f, 40);
                feet.Install(station, "Drip tray feet and porcelain rest", false);
            }

            // Narrow returns go beside, not underneath, the fountains. One
            // paper return at the north pier. Keep their existing simulation
            // roots, colliders and detach behaviour, even if they are knocked over.
            var props = hall.parent.Find("OfficeProps_347");
            if (!props) return;
            Return(341, -7.364f, 10.64f, .254f, .249f, 180f);
            Return(342, 9.82f, -13.98f, .296f, .118f, -90f);
            Return(343, -7.46f, -16.56f, .298f, .198f, 0, true);
            Return(344, 16.173f, 19.735f, .169f, .200f, 0);
            Return(345, -16.178f, 19.735f, .16f, .200f, 0);
            Return(346, -9.36f, 10.99f, .307f, .150f, -90f);

            void Return(int id, float x, float z, float w, float d, float yaw, bool paper = false)
            {
                var root = props.Find($"Prop_{id}_TrashBin");
                if (!root || !root.TryGetComponent<Renderer>(out var bin)) return;
                var shell = new ArchitecturalProfiles();
                float radius = Mathf.Min(.058f, d * .36f, w * .36f);
                void Base(Material mat, float y, float h, float inset, float bevel) =>
                    shell.Panel(mat, new Vector3(0, y, 0), new Vector3(w - inset, d - inset, h),
                        radius - inset * .5f, bevel, Flat);

                Base(rubber, .009f, .018f, .037f, .005f);
                Base(bronze, .03f, .026f, .019f, .006f);
                shell.Shell(enamel, Vector3.zero, Flat,
                    (.042f, w - .03f, d - .03f, radius - .015f),
                    (.044f, w - .022f, d - .022f, radius - .011f),
                    (.047f, w - .02f, d - .02f, radius - .01f),
                    (.144f, w - .006f, d - .006f, radius - .003f),
                    (.464f, w - .006f, d - .006f, radius - .003f),
                    (.469f, w - .01f, d - .01f, radius - .005f),
                    (.470f, w - .02f, d - .02f, radius - .01f));
                Base(dark, .472f, .009f, .014f, .002f);
                // Folded metal cap, return lip and recessed collection throat.
                float hole = paper ? w - .068f : .087f;
                float r = paper ? .014f : .043f;
                float depth = paper ? .036f : .087f;
                shell.Shell(satin, Vector3.zero, Flat,
                    (.476f, w - .01f, d - .01f, radius - .005f),
                    (.477f, w - .004f, d - .004f, radius - .002f),
                    (.481f, w, d, radius),
                    (.491f, w, d, radius),
                    (.498f, w - .007f, d - .007f, radius - .0035f),
                    (.501f, w - .018f, d - .018f, radius - .009f),
                    (.501f, hole + .008f, depth + .008f, r + .004f),
                    (.499f, hole + .002f, depth + .002f, r + .001f),
                    (.495f, hole, depth, r),
                    (.478f, hole, depth, r));
                shell.Panel(rubber, new Vector3(0, .480f, 0),
                    new Vector3(hole + .002f, depth + .002f, .003f), r, .0005f, Flat);
                Vector3 axle = new(0, .472f, d * .5f - .006f);
                shell.Rod(bronze, axle + Vector3.left * .049f, axle + Vector3.right * .049f, .006f);

                Vector3 mark = new(0, .352f, -.5f * d + .0025f);
                void Stroke(float a, float b, float c, float e) =>
                    shell.Rod(trim, mark + new Vector3(a, b, 0), mark + new Vector3(c, e, 0), .0025f, .001f, 8);
                if (paper)
                {
                    Stroke(-.021f, -.028f, -.021f, .028f);
                    Stroke(-.021f, .028f, .011f, .028f);
                    Stroke(.011f, .028f, .021f, .018f);
                    Stroke(.021f, .018f, .021f, -.028f);
                    Stroke(.021f, -.028f, -.021f, -.028f);
                    Stroke(-.011f, .006f, .011f, .006f);
                    Stroke(-.011f, -.006f, .005f, -.006f);
                }
                else
                {
                    Stroke(-.024f, .025f, .024f, .025f);
                    Stroke(-.020f, .024f, -.014f, -.026f);
                    Stroke(.020f, .024f, .014f, -.026f);
                    Stroke(-.015f, -.026f, .015f, -.026f);
                    Stroke(-.018f, .010f, .018f, .010f);
                }
                var item = shell.Install(root, paper ? "Paper return" : "Cup return");
                item.transform.SetPositionAndRotation(new Vector3(x, root.position.y, z), Quaternion.Euler(0, yaw, 0));
                bin.enabled = false;
            }
        }
    }
}
