using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Core
{
    public sealed partial class CampaignLiftTransition
    {
        // Passenger compartment measured in metres; the sliding leaves still run at Z = -4.605.
        // Coordinates refer to the exposed faces so trim can sit exactly on its substrate.
        private const float FasciaZ = -4.18f, RearZ = -.16f, WallX = 2.12f, ConsoleX = 1.52f;
        private const float FloorY = .13f, CeilingY = 2.95f, CentreZ = (FasciaZ + RearZ) * .5f;
        private static readonly Vector3 PassengerEye = new Vector3(0, 1.65f, -1.52f);
        private static readonly Vector3 RadioGrille = new Vector3(ConsoleX, 1.79f, FasciaZ + .022f);
        private Mesh _fitOut;
        private TextMeshPro _tuner;

        private void FitPassengerCar(Transform facade)
        {
            // Share the portal's actual PBR maps. Do not copy materials or change their import settings.
            Material Finish(string suffix)
            {
                var r = FindCadRenderer(facade, suffix);
                if (!r || !r.sharedMaterial) throw new InvalidOperationException("Missing lift finish: " + suffix);
                return r.sharedMaterial;
            }
            var wood = Resources.Load<Material>("LiftVeneer");
            if (!wood) throw new InvalidOperationException("Missing LiftVeneer material");
            var stone = Finish("_travertine");
            var satin = Finish("_steel");
            var brass = Finish("_brass");
            var glass = Finish("_smoked_glass");
            var opal = Finish("_warm_cove");
            var gunmetal = _doorReveal ? _doorReveal : satin;
            var rubber = FindCadRenderer(_left, "_rubber");
            var gasket = rubber && rubber.sharedMaterial ? rubber.sharedMaterial : glass;
            var joinery = new CabinJoinery(wood);
            var front = Vector3.forward;
            var up = Vector3.up;
            var right = Vector3.right;

            // Folded metal jambs return all the way to the leaf pockets. The lintel is deep enough
            // to cover the structural header without entering the path of either door.
            joinery.Panel(gunmetal, new Vector3(0, 2.72f, FasciaZ), front, 2.59f, .46f, .36f, .006f);
            joinery.Panel(satin, new Vector3(0, 2.516f, FasciaZ + .008f), front, 2.59f, .056f, .016f, .004f);
            joinery.Panel(brass, new Vector3(0, 2.546f, FasciaZ + .004f), front, 2.59f, .008f, .01f);
            foreach (int side in new[] { -1, 1 })
            {
                void Front(Material m, float x, float y, float offset, float w, float h, float depth, float bevel = .001f)
                    => joinery.Panel(m, new Vector3(side * x, y, FasciaZ + offset), front, w, h, depth, bevel);

                Front(satin, 1.252f, 1.307f, .008f, .086f, 2.362f, .36f, .004f);
                Front(brass, 1.213f, 1.307f, .012f, .008f, 2.362f, .008f);
                Front(gasket, 1.707f, 1.54f, -.024f, .83f, 2.82f, .08f);
                Front(opal, 1.311f, 1.57f, -.012f, .022f, 2.63f, .013f);
                Front(brass, 1.33f, 1.54f, .002f, .012f, 2.82f, .028f);
                Front(gunmetal, 1.728f, .194f, 0, .78f, .128f, .03f, .003f);
                // One full-height service spine, with a matching uninterrupted veneer on the return.
                Front(side > 0 ? gunmetal : wood, ConsoleX, 1.581f, 0, .36f, 2.632f, .026f, .004f);
                Front(brass, 1.708f, 1.581f, .001f, .008f, 2.632f, .027f);
                // Machined flutes on a continuous dark substrate. The recesses are open at the top.
                for (int i = 0; i < 8; i++)
                    Front(wood, 1.741f + .05f * i, 1.581f, .005f, .043f, 2.632f, .03f, .004f);

                var inward = -side * right;
                void Wall(Material m, float y, float z, float offset, float w, float h, float depth, float bevel = .001f)
                    => joinery.Panel(m, new Vector3(side * (WallX - offset), y, z), inward, w, h, depth, bevel);

                const float length = RearZ - FasciaZ;
                Wall(gasket, 1.54f, CentreZ, -.027f, length, 2.82f, .04f);
                Wall(gunmetal, .194f, CentreZ, 0, length, .128f, .03f, .003f);
                Wall(brass, .266f, CentreZ, -.002f, length, .009f, .028f);
                // The rail is fixed to a continuous steel carrier, not suspended from thin veneer.
                Wall(gunmetal, 1.035f, CentreZ, -.006f, length, .126f, .024f);
                for (int i = 0; i < 4; i++)
                {
                    float z = FasciaZ + (i + .5f) * length / 4;
                    Wall(wood, .62f, z, 0, length / 4 - .018f, .69f, .03f, .006f);
                    Wall(wood, 2f, z, 0, length / 4 - .018f, 1.79f, .03f, .006f);
                    if (i > 0)
                    {
                        float seam = z - length / 8;
                        Wall(brass, .62f, seam, -.004f, .009f, .69f, .024f);
                        Wall(brass, 2f, seam, -.004f, .009f, 1.79f, .024f);
                    }
                }
                var rail = new Vector3(side * (WallX - .092f), 1.035f, CentreZ);
                joinery.Rod(satin, rail - front * 1.81f, rail + front * 1.81f, .024f, rounded: true);
                for (int j = -1; j <= 1; j++)
                {
                    var anchor = rail + front * (1.785f * j);
                    joinery.Rod(brass, anchor - front * .019f, anchor + front * .019f, .026f);
                    joinery.Rod(satin, anchor, anchor - inward * .099f, .019f);
                    joinery.Rod(brass, anchor - inward * .083f, anchor - inward * .099f, .037f);
                }

                // Recessed edge lights with a return for indirect illumination (not painted stripes).
                Wall(opal, 2.923f, CentreZ, -.012f, length, .042f, .02f);
                Wall(brass, 2.897f, CentreZ, .006f, length, .009f, .036f);
                joinery.Panel(gunmetal, new Vector3(side * 1.858f, CeilingY, CentreZ), -up, .524f, length, .045f);
                joinery.Panel(opal, new Vector3(side * 1.556f, CeilingY + .01f, CentreZ), -up, .08f, length, .04f);
                joinery.Panel(brass, new Vector3(side * 1.60f, CeilingY - .004f, CentreZ), -up, .012f, length, .025f);

                // Narrow cones keep the three gross mirror images of the old point lamps off the doors.
                Wash(new Vector3(side * 1.556f, 2.905f, -3.25f), new Vector3(side * .97f, 1.03f, FasciaZ));
                Wash(new Vector3(side * 1.556f, 2.905f, -1.07f), new Vector3(side * WallX, 1.35f, CentreZ));
            }

            // Close the back of the through-shaft and form the ceiling cassette.
            joinery.Panel(gasket, new Vector3(0, 1.54f, RearZ + .025f), -front, 2 * WallX, 2.82f, .05f);
            joinery.Panel(gunmetal, new Vector3(0, .194f, RearZ), -front, 2 * WallX, .128f, .028f);
            for (int i = -2; i <= 2; i++)
                joinery.Panel(wood, new Vector3(i * .848f, 1.581f, RearZ), -front, .84f, 2.632f, .028f, .004f);
            joinery.Panel(opal, new Vector3(0, 2.921f, RearZ), -front, 2 * WallX, .042f, .028f);
            joinery.Panel(gunmetal, new Vector3(0, CeilingY + .017f, CentreZ), -up, 3.04f, RearZ - FasciaZ, .05f);
            for (int i = -1; i <= 1; i++)
                joinery.Panel(stone, new Vector3(0, CeilingY, CentreZ + i * 1.34f), -up, 3.032f, 1.334f, .02f, .003f);

            // Honed stone on a charcoal underlay, with a brass perimeter inlay and grooved sill.
            joinery.Panel(gunmetal, new Vector3(0, FloorY - .004f, CentreZ), up, 2 * WallX, RearZ - FasciaZ, .019f);
            for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++)
                joinery.Panel(stone, new Vector3((i - 2.5f) * .62f, FloorY, CentreZ + (j - 2.5f) * .62f),
                    up, .617f, .617f, .006f, .001f);
            foreach (int side in new[] { -1, 1 })
            {
                joinery.Panel(brass, new Vector3(side * 1.87f, FloorY, CentreZ), up, .014f, 3.754f, .006f);
                joinery.Panel(brass, new Vector3(0, FloorY, CentreZ + side * 1.87f), up, 3.726f, .014f, .006f);
            }
            joinery.Panel(gasket, new Vector3(0, FloorY - .007f, FasciaZ - .18f), up, 2.42f, .36f, .012f);
            for (int i = 0; i < 5; i++)
                joinery.Panel(satin, new Vector3(0, FloorY, FasciaZ - .036f - .072f * i), up, 2.42f, .067f, .012f);

            FitRadio(joinery, brass, gunmetal, gasket, glass);
            FitCapacityPlate(joinery, brass, gasket);
            if (_departureFloor == 1) FitHeightRepeater(joinery, brass, gasket, opal);
            _fitOut = new Mesh { name = "Passenger car | framed joinery & fittings" };
            joinery.Mount(transform, _fitOut);
        }

        private void Wash(Vector3 source, Vector3 target)
        {
            var fixture = new GameObject("CabinWarmLight");
            fixture.transform.SetParent(transform, false);
            fixture.transform.SetLocalPositionAndRotation(source, Quaternion.LookRotation(target - source));
            var lamp = fixture.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.color = new Color(1f, .93f, .84f);
            lamp.range = 5f;
            lamp.intensity = source.z < CentreZ ? 4.2f : 2.1f;
            lamp.spotAngle = source.z < CentreZ ? 65f : 92f;
            lamp.innerSpotAngle = 44f;
            lamp.shadows = LightShadows.None;
            lamp.cullingMask = 1 << CabinLayer;
        }

        // First journey: a physical travel repeater on the service pier opposite the radio.
        // It follows the car's eased height, never load time or the audio clock.
        private const float ScaleBottom = 1.31f, ScaleTravel = .82f;
        private Transform _heightIndex;
        private Mesh _heightIndexMesh;

        private void FitHeightRepeater(CabinJoinery car, Material brass, Material dark, Material opal)
        {
            Vector3 face = Vector3.forward;
            var centre = new Vector3(-ConsoleX, ScaleBottom + ScaleTravel * .5f, FasciaZ);
            car.Panel(brass, centre + face * .018f, face, .233f, 1.146f, .021f, .006f);
            car.Panel(dark, centre + face * .021f, face, .213f, 1.126f, .006f, .003f);
            car.Panel(brass, centre + face * .024f, face, .012f, ScaleTravel, .004f);
            for (int end = 0; end < 2; ++end)
            {
                var level = new GameObject("Landing number");
                level.transform.SetParent(transform, false);
                level.transform.SetLocalPositionAndRotation(centre + new Vector3(0, (end * 2 - 1) * .483f, .025f),
                    Quaternion.Euler(0, 180, 0));
                var number = level.AddComponent<TextMeshPro>();
                number.font = _indicatorFont;
                number.fontSize = .68f;
                number.rectTransform.sizeDelta = new Vector2(.19f, .126f);
                number.alignment = TextAlignmentOptions.Midline;
                number.color = new Color(1f, .83f, .53f);
                number.text = (end == 0 ? _departureFloor : _nextFloor).ToString("00");
            }
            for (int i = 0; i <= 10; ++i)
            {
                float width = i % 5 == 0 ? .058f : .029f;
                for (int side = -1; side <= 1; side += 2)
                    car.Panel(brass, centre + new Vector3(side * (.087f - width * .5f),
                        (i * .1f - .5f) * ScaleTravel, .024f), face, width, .009f, .004f);
            }
            _heightIndex = new GameObject("Height follower").transform;
            _heightIndex.SetParent(transform, false);
            _heightIndex.localPosition = new Vector3(-ConsoleX, ScaleBottom, FasciaZ + .025f);
            var slider = new CabinJoinery(null);
            slider.Panel(brass, face * .008f, face, .139f, .051f, .009f, .004f);
            slider.Panel(opal, face * .01f, face, .115f, .025f, .004f);
            _heightIndexMesh = new Mesh { name = "Lift height cursor" };
            slider.Mount(_heightIndex, _heightIndexMesh);
        }

        private void FitCapacityPlate(CabinJoinery car, Material brass, Material inset)
        {
            var f = Vector3.forward;
            var centre = new Vector3(-ConsoleX, _departureFloor == 1 ? .99f : 1.49f, FasciaZ + .012f);
            car.Panel(brass, centre, f, .262f, .154f, .014f, .004f);
            car.Panel(inset, centre + f * .002f, f, .25f, .142f, .004f);

            // Raised passenger pictogram to the eye's left, centred with the load rating.
            var icon = centre + new Vector3(.079f, 0, .006f);
            car.Rod(brass, icon + Vector3.up * .036f - f * .006f, icon + Vector3.up * .036f, .012f);
            car.Panel(brass, icon + Vector3.up * .006f, f, .039f, .029f, .005f, .003f);
            foreach (int side in new[] { -1, 1 })
                car.Panel(brass, icon + new Vector3(side * .009f, -.026f, 0), f, .013f, .041f, .005f);
            var legend = new GameObject("Rated load");
            legend.transform.SetParent(transform, false);
            legend.transform.SetLocalPositionAndRotation(centre + new Vector3(-.028f, 0, .005f), Quaternion.Euler(0, 180, 0));
            var label = legend.AddComponent<TextMeshPro>();
            label.font = _indicatorFont;
            label.fontSize = .39f;
            label.alignment = TextAlignmentOptions.Midline;
            label.rectTransform.sizeDelta = new Vector2(.18f, .12f);
            label.color = new Color(.86f, .79f, .63f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = "24\n1800 kg";
        }

        private void FitRadio(CabinJoinery car, Material brass, Material satin, Material gasket, Material glass)
        {
            // Recessed DIN tuner and louvred speaker. Acoustic and visual centres move together.
            var f = Vector3.forward;
            car.Panel(brass, RadioGrille + Vector3.up * .036f - f * .011f, f, .221f, .208f, .014f, .004f);
            car.Panel(gasket, RadioGrille + Vector3.up * .036f - f * .009f, f, .209f, .196f, .003f);
            for (int i = -4; i <= 4; i++)
                car.Panel(satin, RadioGrille + Vector3.up * (i * .012f), f, .187f, .008f, .01f);
            car.Panel(glass, RadioGrille + Vector3.up * .094f - f * .005f, f, .186f, .061f, .006f);

            var dial = new GameObject("CabinRadioTuner");
            dial.transform.SetParent(transform, false);
            dial.transform.SetLocalPositionAndRotation(RadioGrille + Vector3.up * .094f, Quaternion.Euler(0, 180, 0));
            _tuner = dial.AddComponent<TextMeshPro>();
            _tuner.font = _indicatorFont;
            _tuner.fontSize = .34f;
            _tuner.alignment = TextAlignmentOptions.Midline;
            _tuner.rectTransform.sizeDelta = new Vector2(.18f, .054f);
            _tuner.color = new Color(1f, .81f, .41f);
            _tuner.textWrappingMode = TextWrappingModes.NoWrap;
            _tuner.text = "FM 94.2";
            _tuner.enabled = false;
        }

        // One transient mesh with a submesh per finish. All fold edges have hard normals and
        // face-local UVs (vertical veneer, horizontal stone). No primitive colliders or Update work.
        private sealed class CabinJoinery
        {
            private readonly List<Vector3> _positions = new(8192);
            private readonly List<Vector2> _uv = new(8192);
            private readonly List<Material> _finishes = new();
            private readonly List<List<int>> _triangles = new();
            private readonly Material _veneer;
            public CabinJoinery(Material veneer) => _veneer = veneer;

            private List<int> Faces(Material m)
            {
                int i = _finishes.IndexOf(m);
                if (i >= 0) return _triangles[i];
                _finishes.Add(m);
                var faces = new List<int>();
                _triangles.Add(faces);
                return faces;
            }

            private int Vertex(Vector3 p, Vector3 s, Vector3 t)
            {
                // Grain scale is fixed in metres, not stretched to fit individual staves.
                _positions.Add(p);
                _uv.Add(new Vector2(Vector3.Dot(p, s), Vector3.Dot(p, t)) * .64f);
                return _positions.Count - 1;
            }

            private void Quad(List<int> faces, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var s = (b - a).normalized;
                var t = Vector3.ProjectOnPlane(d - a, s).normalized;
                int first = Vertex(a, s, t);
                Vertex(b, s, t); Vertex(c, s, t); Vertex(d, s, t);
                faces.Add(first); faces.Add(first + 1); faces.Add(first + 2);
                faces.Add(first); faces.Add(first + 2); faces.Add(first + 3);
            }

            public void Panel(Material m, Vector3 centre, Vector3 n, float w, float h, float depth, float bevel = .001f)
            {
                // Exposed face, four 45° chamfers and four returns. The open rear seats on a substrate.
                var faces = Faces(m);
                var v = n.y == 0 ? Vector3.up : Vector3.forward * -n.y;
                var u = Vector3.Cross(v, n);
                var x = u * (.5f * w - bevel);
                var y = v * (.5f * h - bevel);
                // The long side of the walnut scan follows the height of each veneer leaf.
                if (m == _veneer)
                    Quad(faces, centre + x - y, centre + x + y, centre - x + y, centre - x - y);
                else Quad(faces, centre - x - y, centre + x - y, centre + x + y, centre - x + y);
                Return(-x - y, x - y, -u - v, u - v);
                Return(x - y, x + y, u - v, u + v);
                Return(x + y, y - x, u + v, v - u);
                Return(y - x, -x - y, v - u, -u - v);
                void Return(Vector3 a, Vector3 b, Vector3 da, Vector3 db)
                {
                    var p = centre + a; var q = centre + b;
                    var r = p + (da - n) * bevel; var s = q + (db - n) * bevel;
                    Quad(faces, r, s, q, p);
                    Quad(faces, r - n * (depth - bevel), s - n * (depth - bevel), s, r);
                }
            }

            public void Rod(Material m, Vector3 a, Vector3 b, float radius, bool rounded = false)
            {
                const int segments = 24;
                var faces = Faces(m);
                var axis = (b - a).normalized;
                var side = Vector3.Cross(axis, Vector3.up);
                var cap = rounded ? axis * radius : Vector3.zero;
                int start = Vertex(a - cap, Vector3.up, side);
                int end = Vertex(b + cap, Vector3.up, side);
                var previous = Vector3.up * radius;
                for (int i = 1; i <= segments; i++)
                {
                    float theta = (Mathf.PI * 2 / segments) * i;
                    var next = (Mathf.Cos(theta) * Vector3.up + Mathf.Sin(theta) * side) * radius;
                    Quad(faces, a + previous, a + next, b + next, b + previous);
                    var p = previous; var q = next;
                    if (rounded)
                    {
                        for (int k = 1; k < 6; k++)
                        {
                            float angle = k * Mathf.PI / 12;
                            var u = previous * Mathf.Cos(angle) + cap * Mathf.Sin(angle);
                            var v = next * Mathf.Cos(angle) + cap * Mathf.Sin(angle);
                            Quad(faces, b + p, b + q, b + v, b + u);
                            Quad(faces, a + Vector3.Reflect(q, axis), a + Vector3.Reflect(p, axis),
                                a + Vector3.Reflect(u, axis), a + Vector3.Reflect(v, axis));
                            p = u; q = v;
                        }
                    }
                    faces.Add(start);
                    faces.Add(Vertex(a + Vector3.Reflect(q, axis), Vector3.up, side));
                    faces.Add(Vertex(a + Vector3.Reflect(p, axis), Vector3.up, side));
                    faces.Add(end);
                    faces.Add(Vertex(b + p, Vector3.up, side));
                    faces.Add(Vertex(b + q, Vector3.up, side));
                    previous = next;
                }
            }

            public void Mount(Transform parent, Mesh mesh)
            {
                mesh.SetVertices(_positions);
                mesh.SetUVs(0, _uv);
                mesh.subMeshCount = _finishes.Count;
                for (int i = 0; i < _finishes.Count; i++) mesh.SetTriangles(_triangles[i], i, false);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                var trim = new GameObject("CabinJoinery");
                trim.transform.SetParent(parent, false);
                trim.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = trim.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = _finishes.ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
