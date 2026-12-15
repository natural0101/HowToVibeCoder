using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // The team lead has an authored idle (including the tail), but no
    // locomotion clip. Sample actual travel after the route has moved him.
    internal sealed class TeamLeadStride
    {
        const float Stride = .508f;
        readonly Transform visual, hips;
        readonly Limb left, right;
        Vector3 last, rest, lastRight;
        float phase = .25f, weight;
        bool tracked, applied;

        internal TeamLeadStride(Transform visual, Transform[] bones)
        {
            this.visual = visual;
            hips = System.Array.Find(bones, t => t.name == "Hips");
            left = new Limb(bones, "Left");
            right = new Limb(bones, "Right");
        }

        // Always remove the previous offsets before the Animator runs,
        // including frames where the clip clock is held by a pause.
        internal void Release()
        {
            if (!applied) return;
            applied = false;
            if (!hips) return;
            hips.localPosition = rest;
            left.Release();
            right.Release();
        }

        internal void Reset()
        {
            Release();
            tracked = false;
            phase = .25f;
            weight = 0f;
        }

        internal void Pose(Vector3 position, float dt)
        {
            if (!visual || !hips || !left.Valid || !right.Valid) return;
            var delta = position - last;
            delta.y = 0;
            last = position;
            var across = Vector3.ProjectOnPlane(visual.right, Vector3.up).normalized;
            var forward = Vector3.Cross(across, Vector3.up);
            var arc = (across - lastRight) * .187f;
            lastRight = across;
            if (!tracked || delta.sqrMagnitude > .45f * .45f)
            {
                tracked = true;
                left.Clear();
                right.Clear();
                weight = 0;
                phase = .25f;
                return;
            }
            if (dt > 0)
            {
                // The outside hip travels farther on a bend. Pace the
                // transfer by that arc, even for an in-place turn.
                float distance = Mathf.Max((delta - arc).magnitude, (delta + arc).magnitude);
                float advance = Mathf.Min(distance / Stride, dt * 3.2f);
                // Finish the last half-step as a turn slows to a stop;
                // otherwise a raised paw hangs during the final few degrees.
                float pace = Mathf.Clamp01((distance / dt - .026f) / .31f);
                weight = Mathf.MoveTowards(weight, pace, dt * 7f);
                phase = Mathf.Repeat(phase + Mathf.Max(advance, dt * .96f * weight), 1f);
                if (weight <= 0f)
                {
                    left.Clear();
                    right.Clear();
                    phase = .25f;
                    return;
                }
                float support = distance > .00001f ? Mathf.Min(.5f, advance * Stride * .5f / distance) : .5f;
                float scale = (Stride * .25f) / Mathf.Max(distance, .00001f);
                left.Place(phase, weight, support, (delta - arc) * scale, across, forward);
                right.Place(Mathf.Repeat(phase + .5f, 1f), weight, support, (delta + arc) * scale, across, forward);
            }
            if (weight <= 0f) return;
            float spread = Mathf.Max(left.Extension, right.Extension);
            float dip = .014f * weight + 1.18f * spread + Mathf.Max(0, spread - .018f) * .64f;
            rest = hips.localPosition;
            hips.position -= Vector3.up * dip;
            left.Pose(weight, dip, across, forward);
            right.Pose(weight, dip, across, forward);
            applied = true;
        }

        sealed class Limb
        {
            readonly Transform thigh, calf, paw, shoulder;
            readonly bool left;
            Quaternion high, low, ankle, arm;
            Vector3 anchor;
            Vector2 offset, takeoff, landing;
            bool planted, grazing;
            float lift, priorCycle = 1f, stance;
            internal float Extension => offset.sqrMagnitude;
            internal bool Valid => thigh && calf && paw && shoulder;

            internal Limb(Transform[] bones, string side)
            {
                left = side == "Left";
                foreach (var t in bones)
                {
                    if (t.name == side + "UpperLeg") thigh = t;
                    if (t.name == side + "LowerLeg") calf = t;
                    if (t.name == side + "Foot") paw = t;
                    if (t.name == side + "UpperArm") shoulder = t;
                }
            }

            internal void Clear()
            {
                offset = takeoff = landing = Vector2.zero;
                priorCycle = 1f;
                grazing = false;
                lift = 0f;
                planted = false;
            }

            // Lock the supporting paw in the floor frame. A sharp turn
            // can exhaust the reach of a short leg; never stretch the rig.
            internal void Place(float cycle, float blend, float support, Vector3 lead, Vector3 across, Vector3 forward)
            {
                Vector2 Local(Vector3 vector) => new(Vector3.Dot(vector, across), Vector3.Dot(vector, forward));
                Vector2 step = Local(lead);
                // On an abrupt change of direction at running speed the
                // inside paw pushes off sooner, before the legs can cross.
                if (support < .45f)
                    support *= 1f - .62f * Mathf.InverseLerp(.038f, .108f, Mathf.Abs(step.x));
                step.x = Mathf.Clamp(step.x, -.063f, .063f);
                // Deceleration must not put a paw back into a stance it
                // already left. Keep its swing arc through the next landing.
                bool wrapped = cycle < priorCycle;
                float progress = Mathf.Repeat(cycle - priorCycle, 1f);
                if (wrapped || priorCycle == 1f) stance = support;
                else if (planted) stance = Mathf.Min(stance, support);
                priorCycle = cycle;
                landing = support < .45f || stance < .45f
                    ? Vector2.MoveTowards(landing, step, .73f * progress)
                    : step;
                if (cycle < stance)
                {
                    // If the pad already grazed the floor on descent,
                    // land on that same spot even if the heading changed.
                    if (!planted && !grazing)
                    {
                        offset = landing * (blend * (1f - 2f * cycle / stance));
                        anchor = thigh.position + across * offset.x + forward * offset.y;
                    }
                    else offset = Local(anchor - thigh.position);
                    planted = true;
                    lift = 0;
                }
                else
                {
                    if (planted) takeoff = Local(anchor - thigh.position);
                    planted = false;
                    float t = (cycle - stance) / (1f - stance);
                    offset = Vector2.Lerp(takeoff, landing * blend, Mathf.SmoothStep(0f, 1f, t));
                    lift = Mathf.Sin(t * Mathf.PI);
                }
                // The outside leg can open farther than the inside one:
                // keep the paws apart without dragging the outside pad.
                offset.x = left ? Mathf.Clamp(offset.x, -.144f, .105f) : Mathf.Clamp(offset.x, -.105f, .144f);
                offset = Vector2.ClampMagnitude(offset, .168f * blend);
                grazing = !planted && cycle > .85f && lift * lift * blend < .013f;
                if (grazing) anchor = thigh.position + across * offset.x + forward * offset.y;
            }

            // Lowest skin samples of the heel, pads and toes in metres.
            // Only the calf contribution rotates relative to a level paw.
            float Pad(float angle, float roll)
            {
                float c = 1f - Mathf.Cos(angle) * Mathf.Cos(roll);
                float s = Mathf.Sin(angle) * Mathf.Cos(roll), side = Mathf.Sin(roll);
                float Sample(float x, float y, float z, float influence) =>
                    y + influence * ((.0495f - y) * c - z * s + x * side);
                if (left)
                {
                    float foot = Mathf.Min(Sample(.03813f, .001753f, -.00161f, .28248f),
                        Sample(.02917f, .000552f, .01633f, .17726f));
                    foot = Mathf.Min(foot, Sample(.02415f, .000493f, .03994f, .10023f));
                    return Mathf.Min(foot, Mathf.Min(Sample(.03849f, .000462f, .13417f, .00601f),
                        Sample(.05347f, .000707f, .09712f, .05351f)));
                }
                float heel = Mathf.Min(Sample(-.06203f, .001045f, .00072f, .28411f),
                    Sample(-.05579f, 0, .03613f, .15505f));
                float pad = Mathf.Min(Sample(-.08095f, .001174f, .09820f, .05903f),
                    Sample(-.06385f, .000335f, .11338f, .02948f));
                return Mathf.Min(Sample(-.05311f, .000555f, .1357f, .00284f), Mathf.Min(heel, pad));
            }

            internal void Pose(float blend, float dip, Vector3 axis, Vector3 forward)
            {
                high = thigh.localRotation;
                low = calf.localRotation;
                ankle = paw.localRotation;
                arm = shoulder.localRotation;
                var flat = paw.rotation;
                float reach = offset.y;
                float a = Vector3.Distance(thigh.position, calf.position);
                float b = Vector3.Distance(calf.position, paw.position);
                float drop = a + b - dip - .057f * lift * lift * blend;
                float h = drop;
                float contact = Mathf.Clamp01(blend * 12f);
                for (int i = 0; i < 4; i++)
                {
                    float d = Mathf.Sqrt(h * h + offset.sqrMagnitude);
                    float bend = Mathf.Acos(Mathf.Clamp((d * d + b * b - a * a) / (2 * d * b), -1f, 1f));
                    float down = Mathf.Sqrt(h * h + offset.x * offset.x);
                    float pad = Pad(bend - Mathf.Atan2(reach, down), Mathf.Atan2(offset.x, h));
                    h = drop + (pad - .00055f) * contact;
                }
                float span = Mathf.Sqrt(h * h + offset.sqrMagnitude);
                float line = Mathf.Atan2(reach, Mathf.Sqrt(h * h + offset.x * offset.x));
                float pitch = line + Mathf.Acos(Mathf.Clamp((span * span + a * a - b * b) / (2 * span * a), -1f, 1f));
                float fold = Mathf.Acos(Mathf.Clamp((span * span - a * a - b * b) / (2 * a * b), -1f, 1f));
                var bank = Quaternion.AngleAxis(Mathf.Atan2(offset.x, h) * Mathf.Rad2Deg, forward);
                thigh.rotation = bank * Quaternion.AngleAxis(-pitch * Mathf.Rad2Deg, axis) * thigh.rotation;
                calf.rotation = Quaternion.AngleAxis(fold * Mathf.Rad2Deg, bank * axis) * calf.rotation;
                paw.rotation = flat;
                shoulder.rotation = Quaternion.AngleAxis(94f * reach, axis) * shoulder.rotation;
            }

            internal void Release()
            {
                thigh.localRotation = high;
                calf.localRotation = low;
                paw.localRotation = ankle;
                shoulder.localRotation = arm;
            }
        }
    }
}
