using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // The baker's non-uniform cylinder carries the existing capsule. In
    // PhysX that capsule stands on its radius, not the height of the mesh.
    // Work in metres from the textile and leave the physics root untouched.
    internal sealed class VacuumHousing
    {
        internal const float Runner = .016f;
        internal const float Axle = .029f;
        private const float HalfTrack = .156f;
        internal const float Ground = Runner - .23f;
        private readonly Transform hub;
        private readonly ProfileResources keep;
        private readonly Material rubber, pearl, graphite, steel, glass;
        private readonly Vector3 datum = Vector3.up * Ground;
        private static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);

        private Transform shadow;
        private Vector3 previousPosition;
        private float previousYaw;

        internal static VacuumHousing Fit(Transform root, Renderer lamp, Transform guard, Transform[] spinners)
        {
            var hull = root.Find("VacuumBody");
            var cap = root.Find("LedRingCenter");
            if (!hull || !hull.TryGetComponent<CapsuleCollider>(out var shell) ||
                !hull.TryGetComponent<MeshRenderer>(out var body) ||
                !lamp || !guard || !cap || !guard.TryGetComponent<MeshRenderer>(out var pad) ||
                !guard.TryGetComponent<MeshFilter>(out var mesh) || guard.GetComponent<Collider>() ||
                !cap.TryGetComponent<MeshRenderer>(out var crown) || root.Find("DriveWheel_L") ||
                root.Find("DriveWheel_R") || spinners[0] || spinners[1]) return null;
            if (Mathf.Abs(shell.radius * hull.lossyScale.x - .23f) > .001f ||
                Mathf.Abs(hull.lossyScale.z - hull.lossyScale.x) > .001f) return null;

            var housing = new VacuumHousing(root);
            housing.Case();
            housing.Bumper(guard, mesh, pad);
            housing.Controls(lamp, crown);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                housing.Wheel(side);
                spinners[i] = housing.Brush(side);
            }
            body.enabled = false;
            housing.InstallShadow();
            housing.previousPosition = root.position;
            housing.previousYaw = root.eulerAngles.y;
            return housing;
        }

        private VacuumHousing(Transform hub)
        {
            this.hub = hub;
            keep = hub.gameObject.AddComponent<ProfileResources>();
            rubber = Surface("Tread", 40, 45, 50, .02f, .22f);
            pearl = Surface("Porcelain polymer", 220, 216, 196, .05f, .43f);
            graphite = Surface("Graphite ABS", 66, 83, 87, .1f, .36f);
            steel = Surface("Satin aluminium", 174, 170, 146, .5f, .58f);
            glass = Surface("Smoked sensor glass", 28, 54, 60, .12f, .81f);
        }

        private Material Surface(string label, byte r, byte g, byte b, float metal, float smooth)
        {
            var mat = keep.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label });
            Color tint = new Color32(r, g, b, 255);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", smooth);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", tint.linear * .13f);
            return mat;
        }

        private static List<(Vector3 center, Vector3 outside)> Arc(float radius, float from, float to, int segments)
        {
            var path = new List<(Vector3, Vector3)>(segments + 1);
            for (int i = 0; i <= segments; ++i)
            {
                float angle = Mathf.Lerp(from, to, i / (float)segments) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                path.Add((radius * dir, dir));
            }
            return path;
        }

        private void InstallShadow()
        {
            var contacts = GameObject.Find("Floor2FixtureContacts")?.GetComponent<MeshRenderer>();
            if (!contacts || !contacts.sharedMaterial) return;
            shadow = Pivot("Chassis occlusion", new Vector3(0, .002f, 0));
            shadow.localScale = new Vector3(.74f, .74f, 1);
            shadow.localRotation = Flat;
            shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var decal = shadow.gameObject.AddComponent<MeshRenderer>();
            decal.sharedMaterial = contacts.sharedMaterial;
            decal.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            decal.receiveShadows = false;
            decal.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            decal.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        internal void Roll(Transform[] wheels)
        {
            // MoveRotation changes heading without a matching angular velocity.
            // Integrate the two travelled arcs from the interpolated pose.
            Vector3 position = hub.position;
            float yaw = hub.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousYaw, yaw);
            var heading = Quaternion.Euler(0, previousYaw + .5f * turn, 0) * Vector3.forward;
            float travel = Vector3.Dot(position - previousPosition, heading);
            float difference = HalfTrack * turn * Mathf.Deg2Rad;
            for (int i = 0; i < wheels.Length; ++i)
            {
                if (!wheels[i]) continue;
                float arc = travel + (i == 0 ? difference : -difference);
                wheels[i].Rotate(Vector3.right, arc * Mathf.Rad2Deg / Axle, Space.Self);
            }
            previousYaw = yaw;
            previousPosition = position;
            if (shadow)
            {
                // Keep the contact on the runner even during the short hop.
                float y = Mathf.Abs(position.x) < 3.3f && position.z > -10 && position.z < 18 ? Runner : 0;
                shadow.position = new Vector3(position.x, y + .002f, position.z);
            }
        }

        private void Case()
        {
            var p = new ArchitecturalProfiles();
            void Layer(Material mat, float bottom, float top, float radius, float roll)
                => p.Rod(mat, Vector3.up * bottom, Vector3.up * top, radius, roll, 80, 4);

            Layer(rubber, .013f, .045f, .207f, .009f);
            Layer(graphite, .026f, .102f, .205f, .006f);
            Layer(rubber, .027f, .042f, .222f, .006f);
            Layer(steel, .091f, .101f, .223f, .004f);
            Layer(pearl, .099f, .129f, .226f, .012f);
            Layer(graphite, .128f, .132f, .192f, .001f);
            Layer(pearl, .130f, .137f, .189f, .003f);

            var rear = Arc(.217f, 160, 380, 52);
            p.Band(graphite, rear, .042f, .091f, -.018f, .006f, .004f);
            // Exhaust vanes follow the curve, set inside the rear bash strip.
            var throat = Arc(.222f, 227, 313, 28);
            p.Band(rubber, throat, .049f, .083f, -.004f, .002f, .003f);
            for (int i = 0; i < 3; ++i)
                p.Band(graphite, throat, .054f + .010f*i, .058f + .010f*i, .001f, .004f, .001f);

            // Recessed pull for lifting the cassette, aligned with the key.
            p.Panel(graphite, new(0, .137f, -.143f), new(.126f, .023f, .003f), .011f, .001f, Flat);
            p.Panel(steel, new(0, .139f, -.149f), new(.105f, .006f, .003f), .003f, .001f, Flat);

            // Rear caster, with a proper contact patch instead of a painted mark.
            p.Rod(graphite, new(0, .021f, -.159f), new(0, .038f, -.159f), .034f, .004f, 24);
            p.Rod(rubber, new(-.020f, .021f, -.159f), new(.020f, .021f, -.159f), .021f, .005f, 24);
            p.Install(hub, "Sweeper chassis").transform.localPosition = datum;
        }

        private void Bumper(Transform guard, MeshFilter filter, MeshRenderer surface)
        {
            // Profile is centred on the wheelbase in plan. Preserve the pivot's
            // authored Z so the existing 16 mm spring travel still acts on it.
            var arc = Arc(.22f, 21, 159, 36);
            var p = new ArchitecturalProfiles();
            var center = Vector3.back * guard.localPosition.z;
            p.Band(graphite, arc, -.023f, .023f, -.018f, .007f, .005f, origin: center);
            p.Band(rubber, arc, -.014f, .015f, .004f, .012f, .0035f, origin: center);
            p.Band(glass, Arc(.232f, 65, 115, 20), -.012f, .012f, -.003f, .002f, .002f, origin: center);
            foreach (int side in new[] { -1, 1 })
            {
                var outwards = Quaternion.Euler(0, side * 13f, 0) * Vector3.forward;
                p.Rod(steel, center + outwards * .231f, center + outwards * .235f, .0088f, .001f);
                p.Rod(glass, center + outwards * .2349f, center + outwards * .236f, .0067f, .0005f);
            }
            guard.localScale = Vector3.one;
            guard.localPosition = new Vector3(0, Ground + .0665f, guard.localPosition.z);
            filter.sharedMesh = keep.Own(p.CreateMesh("Spring bumper", out var materials));
            surface.sharedMaterials = materials;
        }

        private void Controls(Renderer lamp, MeshRenderer crown)
        {
            // Existing LED renderer still receives every colour and pulse from
            // the controller. The overlapping discs form a recessed light pipe.
            lamp.transform.localPosition = datum + Vector3.up * .138f;
            lamp.transform.localScale = new Vector3(.162f, .0015f, .162f);
            crown.transform.localPosition = datum + Vector3.up * .14f;
            crown.transform.localScale = new Vector3(.139f, .002f, .139f);
            crown.sharedMaterial = graphite;
            var p = new ArchitecturalProfiles();
            p.Rod(rubber, Vector3.up * .136f, Vector3.up * .1375f, .092f, .0006f, 56);
            p.Rod(glass, Vector3.up * .141f, Vector3.up * .1435f, .044f, .001f, 40);
            p.Band(pearl, Arc(.022f, 122, 418, 32), .143f, .1442f, -.002f, .002f, .00045f);
            p.Panel(pearl, new(0, .1438f, .015f), new(.004f, .024f, .001f), .0019f, .0004f, Flat);
            p.Install(hub, "Start key").transform.localPosition = datum;
        }

        private Transform Pivot(string label, Vector3 local)
        {
            var pivot = new GameObject(label).transform;
            pivot.SetParent(hub, false);
            pivot.localPosition = datum + local;
            pivot.gameObject.layer = hub.gameObject.layer;
            return pivot;
        }

        private void Wheel(float side)
        {
            var pivot = Pivot(side < 0 ? "DriveWheel_L" : "DriveWheel_R", new(side * HalfTrack, Axle, -.044f));
            var p = new ArchitecturalProfiles();
            var axis = Vector3.right * side;
            p.Rod(rubber, -axis * .017f, axis * .017f, Axle, .004f, 32);
            p.Rod(graphite, axis * .016f, axis * .0185f, .02f, .001f, 24);
            p.Rod(steel, axis * .018f, axis * .0195f, .008f, .0006f, 16);
            for (int i = 0; i < 12; ++i)
            {
                var q = Quaternion.Euler(i * 30f, 0, 0);
                p.Panel(graphite, q * (Vector3.up * (Axle - .0006f)), new(.025f, .0013f, .003f),
                    .0006f, .0004f, q, 2, 1);
            }
            p.Install(pivot, "Traction wheel");
        }

        private Transform Brush(float side)
        {
            var pivot = Pivot(side < 0 ? "SideBrush_L" : "SideBrush_R", new(side * .165f, .0048f, .109f));
            var p = new ArchitecturalProfiles();
            p.Rod(graphite, Vector3.zero, Vector3.up * .030f, .021f, .003f, 24);
            for (int i = 0; i < 3; ++i)
            {
                var q = Quaternion.Euler(0, i * 120f, 0);
                var elbow = q * new Vector3(side * .006f, .001f, .061f);
                p.Rod(graphite, Vector3.zero, elbow, .0048f, .002f, 10);
                for (int j = -2; j <= 2; ++j)
                {
                    var bristle = q * new Vector3(side * .03f + .0045f*j, -.0033f, .116f - .001f*j*j);
                    p.Rod(j == 0 ? steel : rubber, elbow, bristle, .00145f, .0005f, 7, 1);
                }
            }
            p.Install(pivot, "Sweep fingers");
            return pivot;
        }
    }
}
