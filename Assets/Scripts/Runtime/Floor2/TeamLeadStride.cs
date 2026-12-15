using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // The team lead has an authored idle (including the tail), but no
    // locomotion clip. Sample actual travel after the route has moved him.
    internal sealed class TeamLeadStride
    {
        const float Stride = .508f;
        readonly Transform visual, hips, spine, head, tail;
        Quaternion back, neck, plume;
        readonly Limb left, right;
        Vector3 last, rest, lastRight;
        Vector2 balance;
        float surface, turn, drive, settle, stepWidth, sway;
        bool raised;
        float phase = .25f, weight;
        bool tracked, applied;

        internal TeamLeadStride(Transform visual, Transform[] bones)
        {
            this.visual = visual;
            hips = System.Array.Find(bones, t => t.name == "Hips");
            spine = System.Array.Find(bones, t => t.name == "Spine");
            head = System.Array.Find(bones, t => t.name == "Head");
            tail = System.Array.Find(bones, t => t.name == "Tail");
            left = new Limb(bones, "Left");
            right = new Limb(bones, "Right");
        }

        // Always remove the previous offsets before the Animator runs,
        // including frames where the clip clock is held by a pause.
        internal void Release()
        {
            if (!hips) return;
            if (raised) hips.localPosition = rest;
            raised = false;
            if (!applied) return;
            applied = false;
            if (spine) spine.localRotation = back;
            if (head) head.localRotation = neck;
            if (tail) tail.localRotation = plume;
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
            rest = hips.localPosition;
            raised = true;
            float floor = OfficeFinish.At(position);
            surface = tracked ? Mathf.MoveTowards(surface, floor, dt * .18f) : floor;
            hips.position += Vector3.up * surface;
            var delta = position - last;
            delta.y = 0;
            last = position;
            var across = Vector3.ProjectOnPlane(visual.right, Vector3.up).normalized;
            var forward = Vector3.Cross(across, Vector3.up);
            var previous = Vector3.Cross(lastRight, Vector3.up);
            var arc = (across - lastRight) * .187f;
            lastRight = across;
            if (!tracked || delta.sqrMagnitude > .45f * .45f)
            {
                tracked = true;
                left.Clear();
                right.Clear();
                balance = Vector2.zero;
                weight = drive = turn = settle = stepWidth = sway = 0;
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
                float pace = Mathf.InverseLerp(.026f, .43f, distance / dt);
                if (weight <= 0f && distance > dt * 2f) phase = .07f;
                // Brake with a gathering step. No reset with the back foot
                // still a stride away, or spinning into neutral under load.
                if (pace > 0) settle = .87f;
                else settle = Mathf.Max(0, settle - dt);
                weight = Mathf.MoveTowards(weight, Mathf.Max(pace, Mathf.Clamp01(settle * 2f)), dt * 7f);
                float rate = 1f - Mathf.Exp(-dt * 13f);
                drive = Mathf.Lerp(drive, Mathf.InverseLerp(1.05f, 3.65f, delta.magnitude / dt), rate);
                turn = Mathf.Lerp(turn, Mathf.Clamp(Vector3.SignedAngle(previous, forward, Vector3.up) / (dt * 295f), -1f, 1f), rate);
                phase = Mathf.Repeat(phase + Mathf.Max(advance, dt * 1.77f), 1f);
                if (weight <= 0f)
                {
                    left.Clear();
                    right.Clear();
                    balance = Vector2.zero;
                    drive = turn = stepWidth = sway = 0;
                    phase = .25f;
                    return;
                }
                float support = distance > .00001f ? Mathf.Min(.5f, advance * Stride * .5f / distance) : .5f;
                float scale = pace * (Stride * .25f) / Mathf.Max(distance, .00001f);
                left.Place(phase, weight, support, (delta - arc) * scale, across, forward, delta - arc, previous);
                right.Place(Mathf.Repeat(phase + .5f, 1f), weight, support, (delta + arc) * scale, across, forward, delta + arc, previous);
                if (settle < .21f)
                {
                    float finish = Mathf.SmoothStep(0f, 1f, settle / .21f);
                    left.Gather(forward, finish);
                    right.Gather(forward, finish);
                }
                stepWidth = Mathf.Lerp(stepWidth, right.Forward - left.Forward, 1f - Mathf.Exp(-dt * 25f));
                sway = Mathf.Lerp(sway, right.Clearance - left.Clearance, rate);

                // On an outside pivot the planted paw can need another few
                // centimetres. Let the pelvis follow before limiting reach;
                // keep both feet in the same world frame as the body shifts.
                var lean = left.RequiredShift() + right.RequiredShift();
                var release = Vector2.MoveTowards(balance, Vector2.zero, dt * .38f);
                balance = lean.sqrMagnitude >= release.sqrMagnitude || Vector2.Dot(lean, release) < 0
                    ? lean : release;
                balance = Vector2.ClampMagnitude(balance, .057f);
                left.Balance(balance);
                right.Balance(balance);
            }
            if (weight <= 0f) return;
            float spread = Mathf.Max(left.Extension, right.Extension);
            float dip = .014f * weight + 1.18f * spread + Mathf.Max(0, spread - .018f) * .64f;
            hips.position += across * balance.x + forward * balance.y - Vector3.up * dip;
            left.Pose(weight, dip, across, forward);
            right.Pose(weight, dip, across, forward);
            // The sternum follows the rearward push. Eyes get to a
            // corner first; the tail drags outside it, then comes around.
            if (spine)
            {
                back = spine.localRotation;
                spine.rotation = Quaternion.AngleAxis(3f * weight + 10f * drive, across)
                    * Quaternion.AngleAxis(22f * stepWidth + turn * 6f, Vector3.up)
                    * Quaternion.AngleAxis(sway * 3f - turn * 5f, forward) * spine.rotation;
            }
            if (head)
            {
                neck = head.localRotation;
                head.rotation = Quaternion.AngleAxis(-2f * weight - 7f * drive, across)
                    * Quaternion.AngleAxis(turn * 7f - 18f * stepWidth, Vector3.up) * head.rotation;
            }
            if (tail)
            {
                plume = tail.localRotation;
                tail.rotation = Quaternion.AngleAxis(8f * drive + 4f * weight, across)
                    * Quaternion.AngleAxis(-13f * turn - 18f * stepWidth, Vector3.up) * tail.rotation;
            }
            applied = true;
        }

        sealed class Limb
        {
            readonly Transform thigh, calf, paw, shoulder, elbow;
            readonly bool left;
            Quaternion high, low, ankle, arm, forearm;
            Vector3 anchor, facing, liftOff;
            Vector2 offset, takeoff, landing;
            bool planted, grazing;
            float lift, priorCycle = 1f, stance;
            float amplitude;
            internal float Forward => offset.y;
            internal float Clearance => lift * lift;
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
                    if (t.name == side + "LowerArm") elbow = t;
                }
            }

            internal void Clear()
            {
                offset = takeoff = landing = Vector2.zero;
                priorCycle = 1f;
                grazing = false;
                amplitude = lift = 0f;
                planted = false;
                facing = liftOff = Vector3.zero;
            }

            // Lock the supporting paw in the floor frame. A sharp turn
            // can exhaust the reach of a short leg; never stretch the rig.
            internal void Place(float cycle, float blend, float support, Vector3 lead, Vector3 across, Vector3 forward, Vector3 travel, Vector3 previous)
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
                bool starting = priorCycle == 1f;
                bool wrapped = cycle < priorCycle;
                if (starting)
                {
                    anchor = thigh.position - travel;
                    facing = liftOff = previous;
                    amplitude = 1f;
                    takeoff = Local(-travel);
                }
                float progress = Mathf.Repeat(cycle - priorCycle, 1f);
                if (wrapped || starting)
                {
                    stance = support;
                    // At very low frame rates an entire short stance can
                    // occur between samples. Never reuse the previous anchor.
                    if (cycle >= stance && !starting)
                    {
                        anchor = thigh.position - lead;
                        takeoff = Local(-lead);
                        liftOff = forward;
                    }
                }
                else if (planted) stance = Mathf.Min(stance, support);
                priorCycle = cycle;
                landing = support < .45f || stance < .45f
                    ? Vector2.MoveTowards(landing, step, .73f * progress)
                    : step;
                if (cycle < stance)
                {
                    // If the pad already grazed the floor on descent,
                    // land on that same spot even if the heading changed.
                    if (!planted && !grazing && !starting)
                    {
                        offset = landing * (blend * (1f - 2f * cycle / stance));
                        anchor = thigh.position + across * offset.x + forward * offset.y;
                        facing = forward;
                    }
                    else offset = Local(anchor - thigh.position);
                    planted = true;
                    lift = 0;
                }
                else
                {
                    if (planted)
                    {
                        // Continue the roll off the same pad until it clears the deck.
                        takeoff = Local(anchor - thigh.position);
                        liftOff = facing;
                        amplitude = Mathf.Clamp01((takeoff.magnitude + step.magnitude) * 7f
                            + Vector3.Angle(forward, facing) / 39f);
                    }
                    planted = false;
                    float t = (cycle - stance) / (1f - stance);
                    offset = Vector2.Lerp(takeoff, landing * blend, Mathf.SmoothStep(0f, 1f, t));
                    lift = Mathf.Sin(t * Mathf.PI) * Mathf.Sqrt(amplitude);
                    if (t <= .12f && lift * lift * blend < .022f && liftOff != Vector3.zero)
                    {
                        offset = Local(anchor - thigh.position);
                        facing = liftOff;
                    }
                    else if (!grazing)
                        facing = Vector3.Slerp(liftOff, forward, Mathf.SmoothStep(0f, 1f, t * 1.14f));
                }
                bool touching = !planted && cycle > .85f && lift * lift * blend < .025f;
                if (touching)
                {
                    if (grazing) offset = Local(anchor - thigh.position);
                    else anchor = thigh.position + across * offset.x + forward * offset.y;
                }
                grazing = touching;
            }

            internal void Gather(Vector3 forward, float finish)
            {
                offset *= finish;
                facing = Vector3.Slerp(forward, facing, finish);
                lift *= finish;
            }

            internal Vector2 RequiredShift()
            {
                if (!planted && !grazing && lift > .24f) return Vector2.zero;
                static float Follow(float over, float ease)
                {
                    if (over <= -ease) return 0f;
                    return over >= ease ? over : (over + ease) * (over + ease) / (4f * ease);
                }
                // Follow the lateral reach as well. A pivot can exhaust
                // adduction before it reaches the radial limit.
                float sign = Mathf.Sign(offset.x);
                float limit = (left ? sign > 0f : sign < 0f) ? .105f : .144f;
                float side = sign * Follow(Mathf.Abs(offset.x) - limit, .032f);
                var remaining = offset - new Vector2(side, 0f);
                var shift = remaining.normalized * Follow(remaining.magnitude - .168f, .038f);
                shift.x += side;
                return planted || grazing ? shift : shift * (1f - Mathf.InverseLerp(.16f, .24f, lift));
            }

            internal void Balance(Vector2 shift)
            {
                offset -= shift;
                offset.x = left ? Mathf.Clamp(offset.x, -.144f, .105f) : Mathf.Clamp(offset.x, -.105f, .144f);
                offset = Vector2.ClampMagnitude(offset, .168f);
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
                float h = a + b - dip - .057f * lift * lift * blend;
                float span = Mathf.Sqrt(h * h + offset.sqrMagnitude);
                float line = Mathf.Atan2(reach, Mathf.Sqrt(h * h + offset.x * offset.x));
                float pitch = line + Mathf.Acos(Mathf.Clamp((span * span + a * a - b * b) / (2 * span * a), -1f, 1f));
                float fold = Mathf.Acos(Mathf.Clamp((span * span - a * a - b * b) / (2 * a * b), -1f, 1f));
                var bank = Quaternion.AngleAxis(Mathf.Atan2(offset.x, h) * Mathf.Rad2Deg, forward);
                thigh.rotation = bank * Quaternion.AngleAxis(-pitch * Mathf.Rad2Deg, axis) * thigh.rotation;
                calf.rotation = Quaternion.AngleAxis(fold * Mathf.Rad2Deg, bank * axis) * calf.rotation;
                float twist = Vector3.SignedAngle(forward, facing, Vector3.up);
                paw.rotation = Quaternion.AngleAxis(Mathf.Clamp(twist, -52f, 52f), Vector3.up) * flat;
                shoulder.rotation = Quaternion.AngleAxis(104f * reach, axis)
                    * Quaternion.AngleAxis((left ? 7f : -7f) * blend, forward) * shoulder.rotation;
                if (elbow)
                {
                    forearm = elbow.localRotation;
                    elbow.rotation = Quaternion.AngleAxis(-12f * blend + 57f * reach, axis) * elbow.rotation;
                }
            }

            internal void Release()
            {
                thigh.localRotation = high;
                calf.localRotation = low;
                paw.localRotation = ankle;
                shoulder.localRotation = arm;
                if (elbow) elbow.localRotation = forearm;
            }
        }
    }
}
