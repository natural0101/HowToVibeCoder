using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // Follows the authored shot, including seeks, pause, skip and load. It
    // never drives the hatch, the encounter timer, or the actor controller.
    [DefaultExecutionOrder(1120)]
    public sealed class LeviathanMount : MonoBehaviour
    {
        private MinerLeviathanBoss boss;
        private Transform saddle, visual, yoke;
        private Leg left, right;
        private Vector3[] rim;
        private bool folded, unsupported, missingStride;
        private LeviathanStride stride;
        private void Update() => stride?.Restore();
        private void OnDisable() => stride?.Restore();

        private LeviathanStride Bearings()
        {
            if (stride == null && !missingStride)
            {
                stride = LeviathanStride.Bind(visual);
                missingStride = stride == null;
            }
            return stride;
        }
        private float pitch = -1;
        private Vector3 seated;

        internal void Bind(MinerLeviathanBoss owner, Transform deck, Transform fork)
        {
            boss = owner;
            visual = boss.VisualRoot;
            saddle = deck;
            yoke = fork;
            TrackLift();
        }

        private void TrackLift()
        {
            float level = boss.Defeated || (boss.Active && boss.IntroRemaining <= 0)
                ? 0f : Mathf.Min(0, visual.localPosition.y);
            var target = new Vector3(0, level, -15);
            if (saddle.position != target) saddle.position = target;
            // Retract the crosshead as the two panels run into the joint.
            // At 0.60 openness the slower right leaf still clears 1.11 m.
            float extend = Mathf.InverseLerp(.61f, .95f, boss.ShaftHatch.Openness);
            var travel = Vector3.down * Mathf.SmoothStep(.534f, 0, extend);
            if (yoke.localPosition != travel) yoke.localPosition = travel;
            // The hoist is parked below the opening when the farm is idle.
            if (saddle.gameObject.activeSelf != (boss.Active || boss.Defeated))
                saddle.gameObject.SetActive(boss.Active || boss.Defeated);
        }

        private void LateUpdate()
        {
            if (!boss || !visual) return;
            TrackLift();
            if (!boss.Defeated)
            {
                if (folded)
                {
                    left.Reset();
                    right.Reset();
                    folded = false;
                    pitch = -1;
                }
                if (boss.Active && visual.gameObject.activeInHierarchy)
                {
                    var game = Core.GameStateManager.Instance;
                    float dt = game && game.CurrentScreen == Core.GameScreen.Playing ? Time.deltaTime : 0f;
                    Bearings()?.Pose(dt, boss.IntroRemaining, boss.CoreExposed);
                }
                else stride?.Park();
                return;
            }

            // The original touchdown solver samples the neutral leg bearings.
            stride?.Restore();

            // Only settle a disabled visual. Renderer bounds are intentionally
            // oversize on the imported skinned meshes and would lift the feet.
            if (unsupported) return;
            if (rim == null && !ReadContacts()) { unsupported = true; return; }
            float angle = visual.localEulerAngles.x;
            if (angle > 90) return;
            if (pitch != angle)
            {
                pitch = angle;
                float radians = angle * Mathf.Deg2Rad;
                float depth = -Bottom(rim, radians);
                depth = Mathf.Max(depth, -Mathf.Min(left.Height(radians, 0), right.Height(radians, 0)));
                left.Bend(radians, depth);
                right.Bend(radians, depth);
                // Roll about the foremost ground contact, not the ankle origin.
                float forward = .66f * (1f - Mathf.Cos(radians));
                seated = new Vector3(0, depth, forward);
                folded = true;
            }
            if (visual.localPosition != seated) visual.localPosition = seated;
            Bearings()?.Brace();
        }

        // Use the physical contact edge and the reactor flange, not a
        // skinned renderer's conservative bounds. No per-frame mesh baking.
        private bool ReadContacts()
        {
            if (!boss.CoreRenderer || !boss.CoreRenderer.TryGetComponent<MeshFilter>(out var filter) ||
                !filter.sharedMesh || !filter.sharedMesh.isReadable) return false;
            var hips = visual.Find("f3_boss_leviathan/f3_boss_leviathan_Rig/Root/Hips");
            if (!hips) return false;
            left = ReadLeg("Left");
            right = ReadLeg("Right");
            if (left == null || right == null) return false;
            rim = Points(filter.transform, filter.sharedMesh, Vector3.zero);
            return true;

            Leg ReadLeg(string side)
            {
                var joint = hips.Find(side + "Thigh");
                var pad = joint ? joint.Find(side + "Shin/" + side + "Foot/Pivot shoe") : null;
                if (!pad || !pad.TryGetComponent<MeshFilter>(out var shoe)) return null;
                var center = visual.InverseTransformPoint(joint.position);
                return new Leg(joint, center, Points(pad, shoe.sharedMesh, center));
            }
        }

        private Vector3[] Points(Transform part, Mesh mesh, Vector3 origin)
        {
            var matrix = visual.worldToLocalMatrix * part.localToWorldMatrix;
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; ++i)
                vertices[i] = matrix.MultiplyPoint3x4(vertices[i]) - origin;
            return vertices;
        }

        private static float Bottom(Vector3[] points, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians), lowest = float.PositiveInfinity;
            foreach (var v in points) lowest = Mathf.Min(lowest, c * v.y - s * v.z);
            return lowest;
        }

        private sealed class Leg
        {
            private readonly Transform hip;
            private readonly Quaternion neutral;
            private readonly Vector3 pivot;
            private readonly Vector3[] sole;

            public Leg(Transform hip, Vector3 pivot, Vector3[] sole)
            {
                this.hip = hip;
                this.pivot = pivot;
                this.sole = sole;
                neutral = hip.localRotation;
            }

            internal float Height(float body, float flex) =>
                pivot.y * Mathf.Cos(body) - pivot.z * Mathf.Sin(body) + Bottom(sole, body - flex);

            internal void Reset() => hip.localRotation = neutral;

            internal void Bend(float body, float depth)
            {
                // Once the forward flange makes contact, let the two hip
                // bearings yield independently instead of levering both feet
                // clear of the glass. Stop at the first contact.
                if (body < 1.05f || Height(body, 0) + depth <= .0001f) { Reset(); return; }
                float lo = 0, hi = .33f;
                for (int i = 0; i < 13; ++i)
                {
                    float test = (lo + hi) * .5f;
                    if (Height(body, test) + depth > 0) lo = test;
                    else hi = test;
                }
                hip.localRotation = Quaternion.AngleAxis(-lo * Mathf.Rad2Deg, Vector3.right) * neutral;
            }
        }
    }
}
