using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // Suspension travel belongs to the chair and its occupant only. In
    // particular the boss pivot, targeting camera and three wings stay put.
    internal sealed class DirectorSeat
    {
        private const float Deck = .015f;
        private const float Landed = Deck - .0405f;
        private const float TravelTime = .29f;
        private readonly Transform root;
        private readonly Light beam;
        private readonly Transform[] parts;
        private readonly Vector3[] anchors;
        private float start, clock, drop;

        internal static DirectorSeat Mount(Transform visual)
        {
            if (!visual) return null;
            var seat = visual.Find("f2_hover_chair");
            var body = visual.Find("f2_boss_max_torso");
            var lamp = visual.Find("f2_ring_light");
            if (!seat || !body || !lamp) return null;
            return new DirectorSeat(visual, seat, body, lamp);
        }

        private DirectorSeat(Transform visual, Transform chair, Transform body, Transform lamp)
        {
            root = visual;
            var frame = new GameObject("Director carriage").transform;
            frame.SetParent(root, false);
            frame.gameObject.layer = root.gameObject.layer;
            var keep = frame.gameObject.AddComponent<ProfileResources>();
            Material Finish(string label, byte r, byte g, byte b, float metal, float smooth)
            {
                var m = keep.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label });
                m.SetColor("_BaseColor", new Color32(r, g, b, 255));
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            var wool = Finish("Charcoal serge", 43, 45, 50, .04f, .29f);
            var leather = Finish("Burnished calf", 28, 27, 24, .12f, .66f);
            var rubber = Finish("Crepe sole", 19, 20, 20, .04f, .31f);
            var alloy = Finish("Desk rail", 126, 128, 122, .67f, .49f);
            var bronze = Finish("Cast bronze", 189, 146, 86, .68f, .53f);
            var steel = Finish("Graphite carriage", 49, 56, 54, .52f, .4f);
            var p = new ArchitecturalProfiles();
            new SeatedSuit().Tailor(frame, p, wool, leather, rubber, alloy, bronze);
            var flat = Quaternion.Euler(90, 0, 0);

            // The ring should frame Max in his webcam, not obscure his eyes
            // from the player's viewpoint. Carry its tripod on the outer leaf.
            lamp.localPosition = new Vector3(.426f, 1.036f, .398f);
            lamp.localRotation = Quaternion.Euler(0, -138f, 0);
            p.Panel(steel, new(.156f, 1.019f, .398f), new(.928f, .364f, .029f), .047f, .006f, flat);
            p.Panel(leather, new(.156f, 1.0348f, .398f), new(.896f, .346f, .004f), .036f, .001f, flat);
            p.Panel(bronze, new(.156f, 1.017f, .580f), new(.788f, .005f, .005f), .002f, .001f);
            p.Rod(steel, new(.291f, .944f, .273f), new(.553f, 1.01f, .372f), .012f);
            // The camera-facing status band repeats the existing phase colour
            // on the back of the lamp. The bright side actually lights the sitter.
            var lampMesh = lamp.GetComponent<MeshRenderer>();
            var lens = lampMesh ? System.Array.Find(lampMesh.sharedMaterials,
                m => m && m.name.StartsWith("Warm white diffuser", System.StringComparison.Ordinal)) : null;
            if (lens)
            {
                var rim = new ArchitecturalProfiles();
                var loop = new System.Collections.Generic.List<(Vector3 center, Vector3 outside)>(49);
                for (int i = 0; i <= 48; ++i)
                {
                    float angle = (i % 48) * Mathf.PI / 24;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    loop.Add((dir * .235f, dir));
                }
                rim.Band(lens, loop, -.031f, -.021f, -.012f, .012f, .004f, flat, Vector3.up * 1.65f);
                rim.Install(lamp, "Phase return", shadows: false);
            }
            beam = new GameObject("Director ring bounce").AddComponent<Light>();
            beam.transform.SetParent(lamp, false);
            beam.transform.localPosition = new Vector3(0, 1.65f, .048f);
            beam.transform.localRotation = Quaternion.Euler(28f, 0, 0);
            beam.type = LightType.Spot;
            beam.enabled = false;
            beam.intensity = .32f;
            beam.range = 1.41f;
            beam.spotAngle = 99f;
            beam.innerSpotAngle = 54f;
            beam.shadows = LightShadows.None;
            // The footboard bridges the drive ring, not the room floor.
            p.Panel(steel, new(0, .292f, .443f), new(.539f, .339f, .019f), .043f, .004f, flat);
            p.Panel(rubber, new(0, .303f, .443f), new(.521f, .324f, .006f), .038f, .002f, flat);
            p.Panel(bronze, new(0, .292f, .611f), new(.417f, .004f, .005f), .0018f, .001f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * .291f;
                p.Rod(steel, new(x, .685f, .267f), new(x, 1.012f, .267f), .014f);
                p.Rod(bronze, new(x, .706f, .267f), new(x, .728f, .267f), .023f);
                p.Rod(alloy, new(x, .892f, .267f), new(x, 1.005f, .267f), .017f);
                p.Rod(steel, new(x, .936f, .267f), new(x, 1.014f, .419f), .008f);
                float support = side * .181f;
                p.Rod(alloy, new(support, .595f, .237f), new(support, .297f, .297f), .016f);
                p.Rod(steel, new(support, .586f, .221f), new(support, .586f, .263f), .031f);
            }
            p.Install(frame, "Folding table and footboard");
            ClearFingers(chair, keep);
            parts = new[] { chair, body, lamp, frame };
            anchors = System.Array.ConvertAll(parts, part => part.localPosition);
        }

        // Ease the inner lips of the two pads away from the little fingers.
        // Leave the central metal supports and imported model untouched.
        private static void ClearFingers(Transform chair, ProfileResources keep)
        {
            if (!chair.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                !filter.sharedMesh.isReadable || !chair.TryGetComponent<MeshRenderer>(out var surface)) return;
            var materials = surface.sharedMaterials;
            int slot = System.Array.FindIndex(materials, m => m && m.name.StartsWith("Soft touch black"));
            if (slot < 0 || slot >= filter.sharedMesh.subMeshCount) return;
            var mesh = keep.Own(Object.Instantiate(filter.sharedMesh));
            var vertices = mesh.vertices;
            var seen = new bool[vertices.Length];
            foreach (int i in mesh.GetTriangles(slot))
            {
                if (seen[i]) continue;
                seen[i] = true;
                var v = vertices[i];
                float inset = 1 - Mathf.InverseLerp(.255f, .309f, Mathf.Abs(v.x));
                v.x += Mathf.Sign(v.x) * .012f * inset * Mathf.InverseLerp(.57f, .65f, v.y);
                vertices[i] = v;
            }
            mesh.vertices = vertices;
            StudioFitout.CleanBevels(mesh, vertices);
            filter.sharedMesh = mesh;
        }

        private void Shift(float y)
        {
            for (int i = 0; i < parts.Length; ++i)
                parts[i].localPosition = anchors[i] + Vector3.up * y;
        }

        private const float Pickup = .37f;
        private float hoverClock = Pickup, pickupHeight;

        // Only the sprung carriage moves relative to its guides. The hatch,
        // wings and director collider retain their original linear track.
        // Deriving this part from elapsed time also handles a mid-lift load.
        internal void Lower(float elapsed, float height, float rest)
        {
            const float length = 2.2f, release = .24f, brake = .19f;
            float t = Mathf.Max(0, elapsed - .5f);
            float speed = height / length;
            float y = height - speed * t;
            if (t < release)
            {
                // Pick up the speed of the rail without a jolt at the hatch.
                float s = 1f - t / release;
                y += speed * t * s * s * s;
            }
            float stop = t - length;
            if (stop > -brake)
            {
                // Integral of a smoothstep in velocity. Absorb the last
                // centimetre on the cushion, then ease up into the hover.
                float u = Mathf.InverseLerp(-brake, brake, stop);
                float tail = 1f - u;
                y = speed * brake * tail * tail * tail * (1f + u)
                    - .013f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.04f, .16f, stop))
                    + .062f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .5f, stop));
            }
            pickupHeight = rest + y;
            hoverClock = 0f;
            Shift(pickupHeight - root.localPosition.y);
        }

        internal float Height => root.localPosition.y + parts[0].localPosition.y - anchors[0].y;

        internal void CatchFromRest(float? previous)
        {
            pickupHeight = previous ?? root.localPosition.y;
            hoverClock = 0f;
            Shift(pickupHeight - root.localPosition.y);
        }

        internal void Float(float dt)
        {
            if (hoverClock >= Pickup) return;
            hoverClock = Mathf.Min(Pickup, hoverClock + dt);
            float follow = Mathf.SmoothStep(1f, 0f, hoverClock / Pickup);
            Shift((pickupHeight - root.localPosition.y) * follow);
        }

        internal void SetRing(Color signal, bool powered)
        {
            if (!beam) return;
            beam.color = Color.Lerp(new Color(1f, .94f, .87f), signal, .24f);
            beam.enabled = powered;
        }

        internal void Reset()
        {
            if (beam) beam.enabled = false;
            hoverClock = Pickup;
            clock = TravelTime;
            drop = 0;
            Shift(0);
        }

        internal void Touchdown(float? previous = null)
        {
            clock = 0;
            hoverClock = Pickup;
            start = previous ?? Height;
        }

        internal void Settle(float dt)
        {
            clock = Mathf.Min(clock + dt, TravelTime);
            float h = Mathf.SmoothStep(start, Landed, clock / TravelTime);
            Shift(h - root.localPosition.y);
        }

        internal void Tip()
        {
            var position = root.localPosition;
            position.y += parts[0].localPosition.y - anchors[0].y;
            Shift(0);
            root.localPosition = position;
            drop = Mathf.Max(0, position.y - Landed);
        }

        internal void Roll(float dt)
        {
            // Lower convex meridian of the 1.35x chair rim in local metres.
            // A rotated renderer AABB includes empty space outside the bevel.
            var orientation = root.localRotation;
            float up = (orientation * Vector3.up).y;
            float forward = (orientation * Vector3.forward).y;
            float lowest = Mathf.Min(
                Mathf.Min(.040500f * up + .645973f * forward, .040771f * up + .646986f * forward),
                Mathf.Min(.041513f * up + .647728f * forward, .042525f * up + .648000f * forward));
            var position = root.localPosition;
            drop = Mathf.MoveTowards(drop, 0f, .97f * dt);
            position.y = Deck - lowest + drop;
            root.localPosition = position;
        }
    }
}
