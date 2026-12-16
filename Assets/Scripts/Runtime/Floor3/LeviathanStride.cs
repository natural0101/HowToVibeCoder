using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // Presentation only. The encounter already owns all translation and yaw.
    // Step from the motion observed this frame, including a pivot on the spot.
    internal sealed class LeviathanStride
    {
        private readonly Transform body;
        private readonly Pad left, right;
        private Pad moving, next;
        private Vector3 previous;
        private float yaw, phase, stride, lift, release, weight;
        private bool walking;

        internal static LeviathanStride Bind(Transform visual)
        {
            var hips = visual.Find("f3_boss_leviathan/f3_boss_leviathan_Rig/Root/Hips");
            if (!hips) return null;
            var left = Pad.Bind(visual, hips, "Left", -1);
            var right = Pad.Bind(visual, hips, "Right", 1);
            return left != null && right != null ? new LeviathanStride(visual, left, right) : null;
        }

        private LeviathanStride(Transform visual, Pad a, Pad b)
        {
            body = visual;
            left = a;
            right = b;
            Park();
        }

        internal void Restore()
        {
            left.Restore();
            right.Restore();
        }

        internal void Brace()
        {
            left.AlignBearing(body, 0f, 0f);
            right.AlignBearing(body, 0f, 0f);
        }

        internal void Park()
        {
            moving = null;
            next = right;
            previous = body.position;
            yaw = body.eulerAngles.y;
            walking = false;
            phase = release = weight = 0f;
            left.Home(previous, yaw);
            right.Home(previous, yaw);
        }

        internal void Pose(float dt, float intro, bool cold)
        {
            var at = body.position;
            float facing = body.eulerAngles.y;
            if (intro > 0f)
            {
                Park();
                // Load the springs as the carriage decelerates at the top.
                float catchLift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.05f, .63f, intro))
                                * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .63f, intro));
                Apply(.047f + .038f * catchLift, 1f);
                return;
            }

            var delta = at - previous;
            delta.y = 0f;
            float angle = Mathf.DeltaAngle(yaw, facing);
            if (delta.sqrMagnitude > .32f || Mathf.Abs(angle) > 62f || Mathf.Abs(at.y - previous.y) > .3f)
            {
                Park(); // Skip or restore. Never pull a foot across the arena.
                delta = Vector3.zero;
                angle = 0f;
            }
            previous = at;
            yaw = facing;
            if (dt > 0f)
            {
                float sweep = .67f * Mathf.Abs(angle) * Mathf.Deg2Rad;
                float travel = delta.magnitude + sweep;
                bool advancing = travel > dt * .026f;
                float speed = travel / dt;
                if (moving == null)
                {
                    if (next.Error(at, facing) < .001f) next = Other(next);
                    if (advancing || next.Error(at, facing) > .001f)
                    {
                        moving = next;
                        next = Other(next);
                        phase = 0f;
                        stride = walking ? .52f : .246f;
                        lift = advancing ? (walking ? .092f : .063f) :
                            Mathf.Lerp(.021f, .061f, Mathf.InverseLerp(0f, .28f, moving.Error(at, facing)));
                        moving.Begin();
                    }
                }
                if (moving != null)
                {
                    // Shorten the first step from rest. Adapt cadence to yaw
                    // as well as translation so the supporting shoe can stay put.
                    float duration = advancing ? Mathf.Min(.41f, stride / speed) : .24f;
                    float progress = Mathf.Max(dt / duration, travel / stride);
                    float prior = phase;
                    // Don't spend a last fractional tick effectively grounded
                    // while the landing point still follows the chassis.
                    float raw = phase + progress;
                    phase = raw >= .977f ? 1f : raw;
                    float lead = advancing ? Mathf.Min(.185f, .244f / speed) : 0f;
                    float horizon = Mathf.Max(0f, lead + duration * (1f - raw));
                    var center = at + delta * (horizon / dt);
                    float bearing = facing + angle * (horizon / dt);
                    moving.Swing(center, bearing, phase, prior, lift, dt);
                    if (phase >= 1f) moving = null;
                }
                walking = advancing;
                float target = moving == null ? 0f : (moving == right ? -1f : 1f) *
                    Mathf.SmoothStep(0f, 1f, 4f * phase * (1f - phase));
                weight = Mathf.MoveTowards(weight, target, dt * 7f);
                release = Mathf.MoveTowards(release, cold && moving == null ? 1f : 0f, dt * 3f);
            }

            float flex = 1f - Mathf.SmoothStep(0f, 1f, release);
            float compression = .047f + .011f * Mathf.Abs(weight);
            Apply(compression * flex, flex);
        }

        private Pad Other(Pad pad) => pad == left ? right : left;

        private void Apply(float bend, float flex)
        {
            left.Solve(body, bend, weight, flex);
            right.Solve(body, bend, weight, flex);
        }

        private sealed class Pad
        {
            private Transform hip, knee, foot, arm;
            private Vector3 hipRest, armRest, offset, target, takeoff;
            private Quaternion upRest, lowRest, shoeRest, mount, armNeutral;
            private float sign, thigh, shin, yaw, originYaw, height;
            private bool applied, mounted;

            internal static Pad Bind(Transform body, Transform hips, string side, int sign)
            {
                var hip = hips.Find(side + "Thigh");
                var knee = hip ? hip.Find(side + "Shin") : null;
                var foot = knee ? knee.Find(side + "Foot") : null;
                var arm = hips.Find("Lower" + side + "UpperArm");
                if (!foot || !arm) return null;
                return new Pad
                {
                    hip = hip, knee = knee, foot = foot, arm = arm, sign = sign,
                    hipRest = hip.localPosition, upRest = hip.localRotation,
                    lowRest = knee.localRotation, shoeRest = foot.localRotation,
                    mount = Quaternion.Inverse(body.rotation) * foot.rotation,
                    offset = body.InverseTransformPoint(foot.position),
                    thigh = Vector3.Distance(hip.position, knee.position),
                    shin = Vector3.Distance(knee.position, foot.position)
                };
            }

            internal void Restore()
            {
                // The deck and the actor are separate scene objects; the actor
                // can be destroyed first during a floor change or on quit.
                if (mounted && arm) arm.SetLocalPositionAndRotation(armRest, armNeutral);
                mounted = false;
                if (!applied) return;
                applied = false;
                if (!hip || !knee || !foot) return;
                hip.SetLocalPositionAndRotation(hipRest, upRest);
                knee.localRotation = lowRest;
                foot.localRotation = shoeRest;
            }

            private Vector3 Station(Vector3 center, float angle) =>
                center + Quaternion.Euler(0, angle, 0) * offset;

            internal float Error(Vector3 center, float angle) => Vector3.Distance(target, Station(center, angle));

            internal void Home(Vector3 center, float angle)
            {
                target = Station(center, angle);
                yaw = angle;
                height = 0f;
            }

            internal void Begin()
            {
                takeoff = target;
                originYaw = yaw;
            }

            internal void Swing(Vector3 center, float bearing, float t, float previous, float clearance, float dt)
            {
                float ease = Mathf.SmoothStep(0f, 1f, t);
                float arch = 4f * t * (1f - t);
                var desired = Vector3.Lerp(takeoff, Station(center, bearing), ease);
                target = Vector3.MoveTowards(target, desired, Mathf.Max(4.6f * dt, .96f * (t - previous)));
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.LerpAngle(originYaw, bearing, ease), dt * 495f);
                height = clearance * arch * arch;
            }

            // The two lower bearings sit at different depths in the rib cage.
            // Keep them seated in chassis space even while the deck tips over.
            internal void AlignBearing(Transform body, float load, float flex)
            {
                mounted = true;
                armNeutral = arm.localRotation;
                armRest = arm.localPosition;
                var shim = sign < 0f ? new Vector3(0, .095f, -.044f) : Vector3.up * (.115f - .020f * flex);
                arm.position += body.TransformDirection(shim);
                arm.rotation = Quaternion.AngleAxis(sign * 10.5f + .8f * load, body.forward) * arm.rotation;
            }

            internal void Solve(Transform body, float drop, float load, float flex)
            {
                applied = true;
                AlignBearing(body, load, flex);

                var goal = target + Vector3.up * height;
                var home = hip.position;
                var displacement = goal - home;
                float reach = thigh + shin - .001f;
                float planar = displacement.x * displacement.x + displacement.z * displacement.z;
                float slack = Mathf.Sqrt(Mathf.Max(.01f, reach * reach - planar));
                drop = Mathf.Max(drop - sign * .009f * load, -displacement.y - slack);
                if (flex <= 0f && height <= 0f && Error(body.position, body.eulerAngles.y) < .001f) return;
                hip.position = home + Vector3.down * drop;
                Vector3 axis = goal - hip.position;
                float distance = axis.magnitude;
                if (distance < .01f) return;
                axis /= distance;
                float along = (thigh * thigh - shin * shin + distance * distance) / (2f * distance);
                float radius = Mathf.Sqrt(Mathf.Max(0, thigh * thigh - along * along));
                Vector3 pole = Vector3.ProjectOnPlane(body.forward, axis).normalized;
                Vector3 joint = hip.position + axis * along + pole * radius;
                hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, joint - hip.position) * hip.rotation;
                knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, goal - knee.position) * knee.rotation;
                foot.rotation = Quaternion.Euler(0, yaw, 0) * mount;
            }
        }
    }
}
