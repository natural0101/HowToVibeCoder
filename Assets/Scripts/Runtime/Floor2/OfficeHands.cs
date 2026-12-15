using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // One owner for props. Losing attention changes how the hands carry
    // them, not whether the prop exists. The navigation root never drives
    // the glass, tablet or fingertips through a turn.
    internal sealed class OfficeHands
    {
        readonly bool coach;
        readonly Transform back, head, left, right;
        readonly GameObject tablet, coffee;
        readonly Vector3 saucer;
        readonly OfficeTailoring tailoring;
        readonly Quaternion gripToArm;
        float study, breakTime, taking, lift, sip, lean, tapping, readingDown;
        bool carrying;
        internal bool CanAcknowledge => study <= .28f && (!coach || taking <= .01f);
        Vector3 lastAim;
        static readonly Quaternion Aperture = Quaternion.Euler(0, 180f, 0);

        internal OfficeHands(Floor2EmployeeRole role, Transform back, Transform head,
            Transform left, Transform right, GameObject tablet, GameObject coffee, OfficeTailoring tailoring)
        {
            coach = role == Floor2EmployeeRole.OfficeManager;
            this.back = back;
            this.head = head;
            this.left = left;
            this.right = right;
            this.tablet = tablet;
            this.tailoring = tailoring;
            this.coffee = coffee;
            // Measured front edges of the two matcha counters and the foot
            // of the existing cup, at the authored 62% scale.
            saucer = coach ? new(-17.82f, 1.1261f, 8.552f) : new(19.146f, 1.1261f, 10.592f);
            Reset();
            gripToArm = coach
                ? new(.118497f, .640458f, .747400f, .131016f)
                : new(.050389f, .531717f, .785347f, .312998f);
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        internal void Reset()
        {
            carrying = false;
            tailoring.Close(0f);
            tailoring.Bend(0f);
            study = breakTime = taking = lift = sip = lean = tapping = readingDown = 0f;
            lastAim = saucer;
        }

        internal void Pose(Quaternion frame, float dt, bool read, bool watching, bool atBar, float remaining)
        {
            if (!left || !right || !head || !back) return;
            if (coffee) Drink(frame, dt, atBar, remaining);
            if (tablet) Review(frame, dt, read && !carrying && taking <= .01f, watching);
        }

        void Review(Quaternion frame, float dt, bool read, bool watching)
        {
            // Let the right hand clear the edge before lowering the folio.
            // The other hand keeps its purchase on the same side of the case.
            study = Mathf.MoveTowards(study, read ? 1f : 0f, dt / (read ? .70f : .57f));
            float raise = Ease(0f, .80f, study);
            float join = Ease(.29f, .95f, study);
            float separate = Ease(.78f, .98f, study);
            if (watching || !read) tapping = 0f;
            else tapping += dt;
            float beat = Mathf.Repeat(tapping, 4.27f);
            float tap = Ease(.53f, .67f, beat) - Ease(.76f, .94f, beat)
                + Ease(1.48f, 1.65f, beat) - Ease(1.67f, 1.92f, beat);
            tap *= separate;

            float span = coach ? .2306f : .1478f;
            var grip = head.position - Vector3.up * .345f + frame * new Vector3(0, 0, .296f);
            var slope = frame * Quaternion.Euler(-26f, 0, 0);
            var rim = frame * Vector3.right;
            Quaternion Fingers(int side) => coach
                ? Quaternion.LookRotation(new(.097f * side, .959f, .268f), new(-.214f * side, -.243f, .946f))
                : Quaternion.LookRotation(new(.209f * side, .906f, -.369f), new(.029f * side, .372f, .928f));

            var arm = left.parent;
            var shoulder = arm.parent;
            Vector3 down = shoulder.position + frame * (coach
                ? new Vector3(-.14f, -.40f, .17f)
                : new Vector3(-.14f, -.38f, .215f));
            if (coach)
            {
                // Leave room for the open left hand between the tablet
                // and the counter through both the reach and the pivot.
                float near = Ease(7.5f, 8.08f, shoulder.position.z) * Ease(8.82f, 8.51f, shoulder.position.z)
                    * Ease(1.7f, 1.3f, Mathf.Abs(shoulder.position.x - saucer.x));
                float reach = Mathf.Max(0f, down.z - 8.262f);
                // Along the bar the wrist must travel forward, not into
                // the crossing thigh. Lead with the edge of the folio
                // until the hips have turned to face the cup.
                float parallel = Ease(.29f, .85f, (frame * Vector3.forward).x);
                down.x += near * Mathf.Lerp(-Mathf.Min(.06f, .72f * reach), .14f * Ease(-.075f, .04f, down.z - 8.262f), parallel);
                down.z -= near * reach;
            }
            Vector3 arc = frame * new Vector3(-.042f, 0, .056f) * (4f * raise * (1f - raise));
            ReachWithHand(left, Vector3.Lerp(down, grip - rim * span, raise) + arc, -rim, 1f);
            if (coach)
                arm.rotation = Quaternion.AngleAxis(-40f * (1f - raise), left.position - arm.position) * arm.rotation;
            float follow = coach ? 3.5f * Ease(.93f, .975f, study) : 1.5f * Ease(.80f, .94f, study);
            var hold = Quaternion.RotateTowards(arm.rotation * gripToArm, slope, follow);
            left.rotation = hold * Fingers(-1);
            if (join > 0f && taking <= 0f)
            {
                var place = grip + rim * span + (1f - separate) * (rim * .075f + Vector3.up * .010f);
                place -= Vector3.up * (tap * (coach ? .003f : .001f));
                ReachWithHand(right, place, rim, join);
                right.rotation = Quaternion.Slerp(right.rotation, slope * Fingers(1), join);
            }
            var angle = hold * Quaternion.Euler(coach ? 10.6f : -6.2f, 0, 0);
            var offset = new Vector3(span, coach ? .056f : .0985f, coach ? .117f : .0765f);
            var center = left.position + hold * offset;
            if (!coach) center += angle * new Vector3(-.001f, -.0015f, 0);
            tablet.transform.SetPositionAndRotation(center, angle);
            if (!tablet.activeSelf) tablet.SetActive(true);
            float look = 8f * (1f - Ease(2.2f, 2.67f, beat) + Ease(3.21f, 3.78f, beat));
            readingDown = Mathf.MoveTowards(readingDown, watching ? 0f : (6f + look) * raise, 64f * dt);
            head.rotation = Quaternion.AngleAxis(readingDown, rim) * head.rotation;
        }

        void Drink(Quaternion frame, float dt, bool atBar, float remaining)
        {
            var axis = frame * Vector3.right;
            bool square = atBar && (frame * Vector3.forward).z > .96f;
            breakTime = square ? breakTime + dt : 0f;
            float window = square ? Mathf.Min(breakTime, remaining) : 0f;
            if (window >= .68f && !carrying && remaining >= 1.32f) carrying = true;
            if (square && remaining < .66f && lift <= .001f) carrying = false;
            taking = Mathf.MoveTowards(taking, carrying || (square && remaining >= .66f) ? 1f : 0f, dt / .59f);
            float grab = Ease(0f, 1f, taking);
            lift = Mathf.MoveTowards(lift, carrying && (!atBar || remaining > 1.08f) ? 1f : 0f, dt / .38f);
            float airborne = Ease(0f, 1f, lift);
            float t = Mathf.Repeat(Mathf.Max(0, breakTime - .46f), 5.2f);
            float request = Ease(.51f, 1.22f, t) * (1f - Ease(1.73f, 2.6f, t));
            sip = Mathf.MoveTowards(sip, request * Ease(1.11f, 1.65f, remaining) * airborne, dt * 2.4f);
            float reachOver = square ? grab * (1f - airborne) : 0f;
            lean = Mathf.MoveTowards(lean, reachOver, dt * 3.9f);
            back.rotation = Quaternion.AngleAxis(lean * (coach ? 15f : 34f), axis) * back.rotation;
            head.rotation = Quaternion.AngleAxis((coach ? 9f : -10f) * lean + 4f * sip, axis) * head.rotation;

            var mouth = head.position + head.rotation * (coach
                ? new Vector3(0f, .0011f, .091f) : new Vector3(0f, .0486f, .099f));
            var cradle = Quaternion.Slerp(Quaternion.identity, frame, airborne) * Quaternion.Euler(-23f * sip, 0, 0);
            var rim = cradle * new Vector3(0, .0605f, -.039f);
            var low = head.position - Vector3.up * (coach ? .416f : .335f) + frame * new Vector3(.16f, 0, .34f);
            var target = Vector3.Lerp(low, mouth - rim, sip);
            var cup = Vector3.Lerp(saucer, target, airborne);
            cup += Vector3.up * (.115f * 4f * airborne * (1f - airborne));
            cup += axis * (.04f * 4f * sip * (1f - sip));
            if (!square && carrying)
            {
                // Follow through when a diversion interrupts pickup or return.
                // Never swap from the last world target to a moving target
                // in one frame, even when lift has reached its limit.
                cup = Vector3.Lerp(lastAim, target, 1f - Mathf.Exp(-dt * 14f));
            }
            // The hand and paper turn together, rather than slipping around
            // one another as the elbow opens. The drinking slot faces the
            // mouth at the top of the arc, not throughout the lift.
            var grip = coach ? new Vector3(.06577f, -.020f, -.13808f) : new Vector3(.07125f, -.046612f, -.014115f);
            var palm = coach
                ? new Quaternion(.105553f, .728108f, .673796f, -.068675f)
                : new Quaternion(.18635f, .670928f, .717438f, -.020298f);
            float roll = Ease(.08f, .99f, sip);
            var turn = Quaternion.Euler(0, Mathf.Lerp(coach ? -19f : -28f, coach ? -85f : -81f, roll), 0);
            var hold = cradle * turn;
            tailoring.Close(Ease(.57f, .985f, grab));
            if (grab > 0f)
            {
                var wrist = cup + hold * grip;
                float arc = 4f * grab * (1f - grab);
                // Withdraw the hand towards the body before passing the
                // edge. An arc in height alone clips the worktop on exit.
                float clear = 1f - Ease(.60f, .98f, grab);
                wrist += axis * (.132f * (1f - grab) + (coach ? .099f : .064f) * arc)
                    + arc * (Vector3.up * (coach ? .168f : .092f)
                        - frame * Vector3.forward * (clear * (coach ? .18f : .074f)));
                var collar = right.parent.parent.parent;
                if (collar && roll > 0f)
                {
                    var forward = frame * Vector3.forward;
                    collar.rotation = Quaternion.AngleAxis(20f * roll, forward)
                        * Quaternion.AngleAxis(-12f * roll, Vector3.up) * collar.rotation;
                }
                ReachWithHand(right, wrist, axis, grab, roll);
                var elbow = right.parent;
                elbow.rotation = Quaternion.AngleAxis((coach ? -36f : -22f) * roll, right.position - elbow.position) * elbow.rotation;
                right.rotation = Quaternion.Slerp(right.rotation, hold * palm, grab);
                // Beyond full extension a carried cup must stay in the palm.
                // On the counter the saucer is authoritative instead.
                if (carrying && grab >= 1f && airborne > 0f)
                    cup += right.position - wrist;
            }
            tailoring.Bend(sip);
            lastAim = cup;
            coffee.transform.SetPositionAndRotation(cup, hold * Quaternion.Euler(0, coach ? 85f : 81f, 0) * Aperture);
            if (!coffee.activeSelf) coffee.SetActive(true);
        }

        private static void ReachWithHand(Transform hand, Vector3 target, Vector3 outward, float blend, float roll = 0f)
        {
            // Two-link reach keeps the wrist on its target without stretching the skinned mesh.
            var elbow = hand.parent;
            var shoulder = elbow ? elbow.parent : null;
            if (!shoulder) return;
            float upper = Vector3.Distance(shoulder.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, hand.position);
            Vector3 reach = target - shoulder.position;
            if (upper < .01f || lower < .01f || reach.sqrMagnitude < .0001f) return;
            Vector3 axis = reach.normalized;
            float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            float along = (upper * upper - lower * lower + length * length) / (2f * length);
            var pole = Vector3.Lerp(Vector3.down + outward * .45f, outward * .6f + Vector3.down * .8f, roll);
            var bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            Vector3 toElbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            var upperTurn = Quaternion.FromToRotation(elbow.position - shoulder.position, toElbow);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, upperTurn, blend) * shoulder.rotation;
            var lowerTurn = Quaternion.FromToRotation(hand.position - elbow.position, shoulder.position + axis * length - elbow.position);
            elbow.rotation = Quaternion.Slerp(Quaternion.identity, lowerTurn, blend) * elbow.rotation;
        }

    }
}
