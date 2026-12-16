using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.Soul
{
    public sealed partial class InternDroneCompanion
    {
        private Transform _aerial, _suspension;
        private readonly StairHall.CarriageRig _landingRig = new();
        private Material _groundContact;
        private Mesh _contactPatch;
        internal Transform Cabinet => _suspension;

        private void SettleCarriage(int floor, Vector3 rider, float dt)
        {
            if (floor != 1 || State != InternDroneState.FollowPlayer)
            {
                _landingRig.Reset();
                _suspension.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            else
            {
                var fit = _landingRig.Fit(rider, transform.position, transform.rotation, dt);
                _suspension.SetPositionAndRotation(fit.position, fit.rotation);
            }
            if (floor != 1 || !_groundContact || !_contactPatch || Mathf.Abs(_suspension.forward.y) > .04f) return;
            Vector3 at = _suspension.position;
            if (!Physics.Raycast(at + Vector3.up * .092f, Vector3.down, out var surface, .151f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || surface.normal.y < .99f) return;
            var draw = new RenderParams(_groundContact);
            var matrix = Matrix4x4.TRS(surface.point + Vector3.up * .008f,
                _suspension.rotation * Quaternion.Euler(90, 0, 0), new Vector3(1.34f, 1.49f, 1));
            Graphics.RenderMesh(draw, _contactPatch, 0, matrix);
        }

        private void BindContact()
        {
            var contact = GameObject.Find("ContactShadowAO");
            _groundContact = contact ? contact.GetComponent<MeshRenderer>()?.sharedMaterial : null;
            _contactPatch = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        }

        private static readonly Quaternion Shelf = Quaternion.Euler(-90, 0, 0);

        // Independent machined assemblies keep the original suspension,
        // wheel axes, cargo space, head tracking and blink animation.
        private void Chassis(Material cream, Material alloy, Material blue, Material rubber, Material satin)
        {
            var fixedBase = new ArchitecturalProfiles();
            fixedBase.Panel(rubber, new Vector3(0, .176f, 0), new Vector3(.69f, .824f, .054f), .095f, .017f, Shelf, 9);
            fixedBase.Panel(cream, new Vector3(0, .197f, 0), new Vector3(.675f, .81f, .045f), .089f, .012f, Shelf, 9);
            fixedBase.Panel(blue, new Vector3(0, .219f, 0), new Vector3(.596f, .71f, .012f), .081f, .004f, Shelf, 9);
            // The 190 mm rises are taller than the wheels. A pair of
            // continuous rubber runners bridges successive stone nosings.
            var loop = new List<(Vector3 center, Vector3 outside)>();
            for (int end = 0; end < 2; ++end)
            {
                Vector3 axle = Vector3.forward * (end == 0 ? .30f : -.30f);
                for (int j = 0; j <= 20; ++j)
                {
                    float angle = Mathf.PI * (end + j / 20f);
                    Vector3 n = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    loop.Add((axle + n * .07f, n));
                }
            }
            loop.Add(loop[0]);
            Quaternion cross = Quaternion.Euler(0, 0, 90);
            foreach (int side in new[] { -1, 1 })
            {
                var origin = new Vector3(side * .28f, .075f, 0);
                fixedBase.Band(rubber, loop, -.036f, .036f, -.0045f, .005f, .0028f, cross, origin);
                fixedBase.Panel(alloy, origin, new Vector3(.51f, .074f, .035f), .031f,
                    .009f, Quaternion.Euler(0, 90, 0));
                for (int j = -1; j <= 1; ++j)
                {
                    Vector3 pin = origin + new Vector3(0, -.024f, j * .155f);
                    fixedBase.Rod(blue, pin - Vector3.right * .028f, pin + Vector3.right * .028f,
                        .0415f, .003f, 20);
                    fixedBase.Rod(satin, pin - Vector3.right * .033f, pin + Vector3.right * .033f,
                        .018f, .003f, 16);
                }
            }
            // Stainless carriers bridge the tyres rather than intersecting
            // the shafts. The hubs and their inset spindles actually spin.
            for (int i = 0; i < 4; ++i)
            {
                float x = i % 2 == 0 ? -.28f : .28f;
                Vector3 center = new Vector3(x, .075f, i < 2 ? .3f : -.3f);
                var wheel = new ArchitecturalProfiles();
                wheel.Rod(rubber, Vector3.down * .035f, Vector3.up * .035f, .0655f, .006f, 32, 3);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 spoke = Vector3.up * side;
                    wheel.Rod(satin, spoke * .034f, spoke * .039f, .05f, .002f, 24);
                    wheel.Rod(blue, spoke * .038f, spoke * .042f, .039f, .0015f, 24);
                    for (int k = 0; k < 3; ++k)
                    {
                        float turn = k * Mathf.PI * 2f / 3f;
                        Vector3 pin = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * .030f;
                        wheel.Rod(satin, pin + spoke * .041f, pin + spoke * .044f, .004f, .001f, 10, 1);
                    }
                    var hub = center + Vector3.right * (side * .05f);
                    fixedBase.Panel(alloy, hub + Vector3.up * .032f, new Vector3(.029f, .111f, .016f),
                        .014f, .005f, Quaternion.Euler(0, 90, 0), 6);
                    fixedBase.Rod(satin, hub, hub + Vector3.right * (side * .014f), .011f);
                }
                var item = wheel.Install(_visualRoot.transform, "Wheel_" + i).transform;
                item.SetLocalPositionAndRotation(center, Quaternion.Euler(0, 0, 90));
                _wheels.Add(item);
            }
            fixedBase.Install(_visualRoot.transform, "Caster frame and impact bumper");
            var sprung = new ArchitecturalProfiles();
            sprung.Panel(alloy, new Vector3(0, .507f, 0), new Vector3(.655f, .775f, .043f), .081f, .009f, Shelf, 8);
            sprung.Panel(blue, new Vector3(0, .53f, 0), new Vector3(.668f, .789f, .046f), .086f, .014f, Shelf, 8);
            sprung.Panel(rubber, new Vector3(0, .555f, 0), new Vector3(.598f, .717f, .009f), .072f, .004f, Shelf, 8);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int end in new[] { -1, 1 })
                {
                    var joint = new Vector3(.267f * side, 0, .318f * end);
                    void Section(Material mat, float from, float to, float radius) =>
                        sprung.Rod(mat, joint + Vector3.up * from, joint + Vector3.up * to, radius, .003f);
                    Section(satin, .175f, .367f, .018f);
                    Section(alloy, .345f, .50f, .023f);
                    Section(cream, .458f, .50f, .031f);
                    Section(blue, .34f, .36f, .026f);
                }
                sprung.Rod(alloy, new Vector3(.299f * side, .526f, .22f), new Vector3(.337f * side, .60f, .22f), .019f);
                var clamp = new ArchitecturalProfiles();
                clamp.Panel(alloy, Vector3.zero, new Vector3(.34f, .114f, .045f), .049f, .012f, Quaternion.Euler(0, 90, 0));
                clamp.Panel(rubber, Vector3.left * (side * .024f), new Vector3(.301f, .08f, .011f), .036f, .004f, Quaternion.Euler(0, 90, 0));
                clamp.Rod(satin, Vector3.right * (.02f * side), Vector3.right * (.03f * side), .024f);
                var arm = clamp.Install(_sprungBody, side < 0 ? "ClampL" : "ClampR").transform;
                arm.localPosition = new Vector3(side * .34f, .64f, .22f);
                if (side < 0) _clampLeft = arm;
                else _clampRight = arm;
            }
            Vector3 axis = new Vector3(0, .28f, -.079f).normalized;
            var handle = new List<Vector3>();
            var foot = new Vector3(-.26f, .52f, -.329f);
            handle.Add(foot);
            for (int j = 0; j < 2; ++j)
                for (int i = 0; i <= 10; ++i)
                {
                    float a = (i / 10f + j) * Mathf.PI * .5f;
                    Vector3 arc = axis * Mathf.Sin(a) - Vector3.right * Mathf.Cos(a);
                    handle.Add(new Vector3(j == 0 ? -.192f : .192f, .52f, -.329f) + axis * .243f + arc * .068f);
                }
            handle.Add(foot + Vector3.right * .52f);
            sprung.Rail(alloy, handle.ToArray(), Vector3.Cross(Vector3.right, axis), .017f);
            Vector3 grip = new Vector3(0, .52f, -.329f) + axis * .311f;
            sprung.Rod(rubber, grip + Vector3.left * .183f, grip + Vector3.right * .183f, .024f, .006f, 20);
            var socket = new ArchitecturalProfiles();
            socket.Rod(satin, new Vector3(0, .554f, .06f), new Vector3(0, .586f, .06f), .078f, .007f, 24);
            _socket = socket.Install(_sprungBody, "Monitor slide").transform;
            sprung.Install(_sprungBody, "Sprung shelf and tubular handle");
        }

        private void PictureTube(Material cream, Material alloy, Material blue, Material rubber, Material satin)
        {
            var crt = new ArchitecturalProfiles();
            crt.Rod(alloy, Vector3.down * .245f, Vector3.down * .146f, .051f, .005f, 20);
            crt.Rod(blue, Vector3.down * .179f, Vector3.down * .146f, .068f, .006f, 20);
            // Tapered rear bucket, gasket and deep face moulding.
            crt.Shell(cream, Vector3.zero, Quaternion.identity,
                (-.174f,.252f,.198f,.038f),(-.172f,.284f,.226f,.045f),(-.163f,.307f,.247f,.047f),
                (-.144f,.318f,.258f,.048f),(.032f,.404f,.306f,.058f),(.057f,.411f,.311f,.061f),
                (.064f,.404f,.307f,.058f));
            crt.Panel(alloy, new Vector3(0, 0, .066f), new Vector3(.406f, .307f, .012f), .061f, .004f, default, 9);
            crt.Panel(cream, new Vector3(0, 0, .117f), new Vector3(.424f, .321f, .097f), .061f, .019f, default, 10, 4);
            crt.Panel(rubber, new Vector3(0, .008f, .163f), new Vector3(.369f, .258f, .02f), .045f, .008f, default, 10);
            crt.Panel(_visorGlass, new Vector3(0, .008f, .173f), new Vector3(.349f, .241f, .017f), .04f, .008f, default, 10);
            for (int side = -1; side <= 1; side += 2)
            {
                var eye = new ArchitecturalProfiles();
                eye.Panel(_eyeMaterial, Vector3.zero, Vector3.one, .354f, .145f, default, 8, 2);
                var pupil = eye.Install(_headPivot, side < 0 ? "EyeLeft" : "EyeRight", false).transform;
                pupil.localPosition = new Vector3(.085f * side, .025f, .183f);
                pupil.localScale = new Vector3(.075f, .055f, .015f);
                if (side < 0) _leftEye = pupil;
                else _rightEye = pupil;
                // Cooling louvers following the draft angle of the bucket.
                for (int i = 0; i < 6; ++i)
                {
                    float z = -.111f + i * .023f;
                    float x = .159f + (z + .144f) * .244f;
                    crt.Panel(alloy, new Vector3(x * side, .029f, z), new Vector3(.011f, .119f, .006f),
                        .005f, .002f, Quaternion.Euler(0, 76.26f * side, 0), 4, 2);
                }
            }
            var smile = new Vector3[17];
            for (int i = 0; i < smile.Length; ++i)
            {
                float t = (i - 8) * .125f;
                smile[i] = new Vector3(.069f * t, -.06f + .016f * t * t, .184f);
            }
            crt.Rail(_eyeMaterial, smile, Vector3.forward, .008f);
            crt.Panel(blue, new Vector3(0, -.136f, .164f), new Vector3(.097f, .011f, .007f), .005f, .003f);
            crt.Rod(alloy, new Vector3(0, .125f, 0), new Vector3(0, .189f, 0), .075f, .008f, 28);
            crt.Rod(satin, Vector3.up * .186f, Vector3.up * .2f, .073f, .005f, 28);
            crt.Rod(rubber, new Vector3(.135f, .121f, -.077f), new Vector3(.135f, .169f, -.077f), .021f);
            crt.Install(_headPivot, "CRT / enamel case and inset visor");
        }

        private void Aerial(Material alloy, Material silver)
        {
            _aerial = new GameObject("AntennaRoot").transform;
            _aerial.SetParent(_headPivot, false);
            _aerial.localPosition = new Vector3(.135f, .16f, -.077f);
            var mast = new ArchitecturalProfiles();
            mast.Rod(alloy, Vector3.zero, Vector3.up * .145f, .009f);
            mast.Rod(silver, Vector3.up * .142f, Vector3.up * .319f, .005f);
            mast.Rod(alloy, Vector3.up * .311f, Vector3.up * .333f, .009f);
            mast.Install(_aerial, "Telescopic aerial");
            CreatePart("AntennaTip", PrimitiveType.Sphere, _aerial, new Vector3(0f, .34f, 0f),
                new Vector3(.049f, .049f, .049f), Quaternion.identity, _eyeMaterial);
        }
    }
}
