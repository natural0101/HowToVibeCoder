using UnityEngine;

namespace HowToVibeCoder.Coop
{
    // Posture lives entirely below the network anchor. Contact points belong to
    // the floor, not the avatar: interpolation jitter must not drag the soles.
    internal sealed class PartnerLocomotion
    {
        private readonly Transform root, hips, spine, head, leftArm, rightArm, leftElbow, rightElbow;
        private readonly Vector3 neutral;
        private readonly Quaternion upright;
        private readonly Leg left, right;
        private Vector3 previous, speed;
        private float yaw, turnRate, walk, pace, low, weight, counter, bend, bank;
        private float leftFree, rightFree;
        private bool haveSample, active, overlay;
        private Quaternion spineBase, headBase, armL, armR, elbowL, elbowR;

        private readonly PartnerGesture gesture;
        public bool Signals => Ready && gesture.Ready;
        public readonly bool Ready;
        public Vector2 Reaction;

        public PartnerLocomotion(Transform root, Transform model)
        {
            this.root = root;
            var joints = model.GetComponentsInChildren<Transform>(true);
            gesture = new PartnerGesture(root, joints);
            hips = Bone(joints, "Hips");
            spine = Bone(joints, "Spine");
            head = Bone(joints, "Head");
            leftArm = Bone(joints, "LeftUpperArm");
            rightArm = Bone(joints, "RightUpperArm");
            leftElbow = Bone(joints, "LeftLowerArm");
            rightElbow = Bone(joints, "RightLowerArm");
            if (!hips || !spine || !head || !leftArm || !rightArm || !leftElbow || !rightElbow) return;
            neutral = hips.localPosition;
            upright = hips.localRotation;
            left = new Leg(joints, root, "Left", -1);
            right = new Leg(joints, root, "Right", 1);
            Ready = left.Valid && right.Valid;
        }

        private static Transform Bone(Transform[] joints, string name)
        {
            foreach (var t in joints)
                if (t.name == name) return t;
            return null;
        }

        // Undo only the offsets we own before the existing upper-body pose is
        // evaluated. Otherwise an emote blends towards its own previous offset.
        public void RemoveLayer()
        {
            if (!overlay) return;
            gesture.Clear();
            hips.localPosition = neutral;
            hips.localRotation = upright;
            left.Rest();
            right.Rest();
            spine.localRotation = spineBase;
            head.localRotation = headBase;
            leftArm.localRotation = armL;
            rightArm.localRotation = armR;
            leftElbow.localRotation = elbowL;
            rightElbow.localRotation = elbowR;
            overlay = false;
        }

        public void Reset()
        {
            gesture.Reset();
            haveSample = false;
            active = false;
            speed = Vector3.zero;
            low = walk = weight = counter = bend = bank = turnRate = 0f;
        }

        private static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, x);

        public void Animate(float dt, bool crouch, CoopEmoteKind emote, bool free)
        {
            Vector3 position = root.position;
            Vector3 travel = position - previous;
            travel.y = 0f;
            float facing = root.eulerAngles.y;
            float angle = Mathf.DeltaAngle(yaw, facing);
            if (!haveSample || travel.sqrMagnitude > .66f || Mathf.Abs(angle) > 85f || dt > .125f)
            {
                if (!haveSample) low = crouch ? 1f : 0f;
                left.Plant(); right.Plant();
                speed = Vector3.zero;
                turnRate = counter = walk = weight = bend = bank = 0f;
                leftFree = rightFree = free && emote == CoopEmoteKind.None ? 1f : 0f;
                active = false;
                haveSample = true;
            }
            else if (dt > .00001f)
            {
                float follow = 1f - Mathf.Exp(-16f * dt);
                speed = Vector3.Lerp(speed, Vector3.ClampMagnitude(travel / dt, 7.5f), follow);
                turnRate = Mathf.Lerp(turnRate, angle / dt, follow);
                low = Mathf.MoveTowards(low, crouch ? 1f : 0f, dt / (crouch ? .36f : .40f));
                PlanStep(dt, travel, angle);
                leftFree = Mathf.MoveTowards(leftFree, free ? 1f : 0f, dt * 7f);
                rightFree = Mathf.MoveTowards(rightFree, free && emote == CoopEmoteKind.None ? 1f : 0f, dt * 8f);
            }

            previous = position;
            yaw = facing;
            Pose(dt, free);
            if (free) gesture.Apply(emote, dt);
            else gesture.Reset();
        }

        private void PlanStep(float dt, Vector3 travel, float angle)
        {
            float velocity = speed.magnitude;
            float turn = Mathf.Abs(turnRate);
            float motion = Mathf.Max(velocity, .003f * turn);
            float errL = left.Error(root);
            float errR = right.Error(root);
            float gate = motion > .18f ? .015f : .035f;
            if (!active && Mathf.Max(errL, errR) > gate)
            {
                float side = Vector3.Dot(speed, root.right);
                bool leadRight = Mathf.Abs(side) > .12f ? side > 0f : errR > errL;
                pace = leadRight ? .28f : 1.28f;
                left.Begin(phase: pace);
                right.Begin(phase: Mathf.Repeat(pace + 1f, 2f));
                active = true;
            }
            float effort = Mathf.Clamp01(motion / 1.1f);
            walk = Mathf.MoveTowards(walk, effort, dt * 6.5f);
            bank = Mathf.Lerp(bank, Mathf.Clamp(Vector3.Dot(root.right, speed) / 3.4f, -1f, 1f),
                1f - Mathf.Exp(-11f * dt));
            if (!active) return;

            // One unit of phase is one step. At a run, the step is longer
            // than the foot's available excursion: shorten stance, not the leg.
            float step = Mathf.Lerp(.326f, .20f, Mathf.InverseLerp(.65f, 5.2f, velocity));
            // A crouched step is shorter, not a series of low jumps.
            // Side shuffles have to gather before the next push-off.
            float lateral = Mathf.Abs(Vector3.Dot(root.right, speed));
            float gather = Smooth(Mathf.InverseLerp(.6f, 2.8f, lateral));
            step = Mathf.Lerp(step, .163f, gather);
            step = Mathf.Lerp(step, Mathf.Min(step, .162f), Mathf.InverseLerp(55f, 185f, turn));
            float grounded = 1f - Smooth(Mathf.InverseLerp(2.15f, 3f, velocity));
            float limit = Mathf.Lerp(.453f, .218f, gather) / Mathf.Max(velocity, .1f);
            step = Mathf.Lerp(step, Mathf.Max(.156f, Mathf.Min(step, limit)), grounded);
            float length = Mathf.Max(velocity * step, .15f);
            float flow = Mathf.Lerp(dt / step, travel.magnitude / length, .40f * effort);
            pace = Mathf.Repeat(pace + Mathf.Clamp(Mathf.Max(flow, Mathf.Abs(angle) / 58f), 0f, .42f), 2f);
            var stride = root.InverseTransformDirection(speed) * step;
            float across = Mathf.Abs(stride.x) / length;
            float range = Mathf.Lerp(.49f, .245f, across * across);
            float stance = Mathf.Clamp(range / length, .25f, 1.09f);
            stance = Mathf.Lerp(stance, Mathf.Max(stance, 1.05f), grounded);
            float lead = Mathf.Clamp(turnRate * step, -46f, 46f);
            bool stopping = motion < .12f;
            left.Step(root, pace, stance, stride, lead, stopping, velocity);
            right.Step(root, Mathf.Repeat(pace + 1f, 2f), stance, stride, lead, stopping, velocity);
            if (stopping && left.Grounded && right.Grounded && Mathf.Max(left.Error(root), right.Error(root)) < .035f)
                active = false;
        }

        private void Pose(float dt, bool free)
        {
            float sit = Smooth(low);
            float run = Smooth(Mathf.InverseLerp(2f, 5.6f, speed.magnitude));
            float spread = Vector3.Dot(right.Point - left.Point, root.forward);
            float follow = 1f - Mathf.Exp(-20f * dt);
            weight = Mathf.Lerp(weight, left.Air - right.Air, follow);
            counter = Mathf.Lerp(counter, Mathf.Clamp(spread / .48f, -1f, 1f), follow);
            var shift = new Vector3(.026f * weight, -.365f * sit, -.188f * sit);
            hips.position += root.rotation * shift;
            Rotate(hips, 0f, -5f * counter, -1.7f * weight);
            float need = Mathf.Max(left.Depth(), right.Depth());
            float compress = (.033f + .026f * run + .018f * Mathf.Abs(counter) - .016f * Mathf.Abs(weight)) * walk * (1f - .62f * sit);
            bend = Mathf.Max(Mathf.Min(need, .10f), Mathf.Lerp(bend, compress, 1f - Mathf.Exp(-18f * dt)));
            hips.position -= root.up * bend;
            float usePole = Smooth(walk + sit * 7f + bend * 35f + left.Air + right.Air);
            left.Place(root, usePole);
            right.Place(root, usePole);

            overlay = true;
            spineBase = spine.localRotation;
            headBase = head.localRotation;
            armL = leftArm.localRotation;
            armR = rightArm.localRotation;
            elbowL = leftElbow.localRotation;
            elbowR = rightElbow.localRotation;
            if (!free) return;
            float tilt = 29f * sit + 4f * walk + 10f * run;
            Rotate(spine, tilt + Reaction.x * .87f, 10f * counter, 2f * weight + Reaction.y * .92f - 7f * bank);
            Rotate(head, -tilt * .76f - Reaction.x * .43f, -5f * counter, -1.4f * weight - Reaction.y * .42f + 5f * bank);
            float sweep = (23f + 15f * run - 11f * sit) * counter;
            float elbow = 12f * walk + 43f * run + 49f * sit;
            Rotate(leftArm, (-sweep - tilt * .95f) * leftFree, 0f, -5f * sit);
            Rotate(rightArm, sweep * rightFree - tilt * .95f, 0f, 5f * sit * rightFree);
            Rotate(leftElbow, -elbow * leftFree, 0f, 0f);
            Rotate(rightElbow, -elbow * rightFree, 0f, 0f);
        }

        private void Rotate(Transform t, float pitch, float yawAngle, float roll)
        {
            t.rotation = root.rotation * Quaternion.Euler(pitch, yawAngle, roll) * Quaternion.Inverse(root.rotation) * t.rotation;
        }

        private sealed class Leg
        {
            private readonly Transform thigh, knee, shoe;
            private readonly Quaternion thighRest, kneeRest, shoeRest, flat;
            private readonly float upper, lower;
            private readonly Vector3 home, pole;
            private readonly int side;
            private Quaternion turn;
            private float lastPhase, liftOff;
            private Vector3 start;
            private Quaternion toeOff;
            public readonly bool Valid;
            public Vector3 Point;
            public float Air;
            public bool Grounded => Air <= 0f;

            public Leg(Transform[] bones, Transform root, string prefix, int side)
            {
                this.side = side;
                thigh = Bone(bones, prefix + "UpperLeg");
                knee = Bone(bones, prefix + "LowerLeg");
                shoe = Bone(bones, prefix + "Foot");
                if (!thigh || !knee || !shoe) return;
                thighRest = thigh.localRotation;
                kneeRest = knee.localRotation;
                shoeRest = shoe.localRotation;
                home = root.InverseTransformPoint(shoe.position);
                flat = Quaternion.Inverse(root.rotation) * shoe.rotation;
                upper = Vector3.Distance(thigh.position, knee.position);
                lower = Vector3.Distance(shoe.position, knee.position);
                var axis = shoe.position - thigh.position;
                var mid = knee.position - thigh.position;
                if (Mathf.Abs(axis.y) < .55f || upper < .3f || lower < .3f) return;
                pole = root.InverseTransformDirection((mid - axis * (mid.y / axis.y)).normalized);
                Valid = true;
            }

            public void Rest()
            {
                thigh.localRotation = thighRest;
                knee.localRotation = kneeRest;
                shoe.localRotation = shoeRest;
            }

            public void Plant()
            {
                Point = shoe.position;
                turn = shoe.rotation;
                Air = 0f;
                lastPhase = 0f;
            }

            public void Begin(float phase)
            {
                lastPhase = phase;
            }

            public float Error(Transform root)
            {
                var delta = root.InverseTransformPoint(Point) - home;
                delta.y = 0f;
                return delta.magnitude + .0013f * Quaternion.Angle(root.rotation * flat, turn);
            }

            public void Step(Transform root, float phase, float stance, Vector3 stride, float lead, bool stopping, float velocity)
            {
                // Both feet can leave the floor only for the flight portion of a
                // run. Freeze the take-off phase, so changing speed cannot send
                // a swinging foot backwards to the start of its arc.
                var local = root.InverseTransformPoint(Point);
                var error = local - home;
                error.y = 0f;
                float yawError = Quaternion.Angle(root.rotation * flat, turn);
                bool early = error.magnitude > .332f || side * local.x < .068f ||
                    yawError > 73f || stance < 1f && side * local.x < .105f;
                float from = lastPhase;
                bool heelStrike = phase < from;
                lastPhase = phase;
                if (Grounded)
                {
                    if (!early && (phase < stance || stopping && Error(root) < .035f))
                    {
                        Point.y = root.position.y + home.y;
                        return;
                    }
                    // Launch from the *current* planted foot. At the first
                    // step or an interrupt it need not be at full extension.
                    liftOff = from;
                    toeOff = turn;
                    start = Point;
                }
                float u = heelStrike ? 1f : Mathf.InverseLerp(liftOff, 2f, phase);
                float rise = Mathf.Sin(Mathf.PI * u);
                Air = heelStrike ? 0f : Mathf.Max(.046f, rise * rise);
                float swing = stance * .5f - (heelStrike ? 2f + phase : phase) + 2f * Smooth(u);
                float across = Mathf.Min(1f, Mathf.Abs(stride.x) / Mathf.Max(.1f, stride.magnitude));
                var offset = stride * swing;
                // Side shuffle: the leading shoe reaches out, the following
                // shoe gathers under its own hip, never through the other leg.
                offset.x += side * .107f * across * across;
                offset.x = side * Mathf.Clamp(side * offset.x, -.023f, .215f);
                offset.z = Mathf.Clamp(offset.z, -.33f, .30f);

                float run = Smooth(Mathf.InverseLerp(2f, 5.6f, velocity));
                float tilt = Mathf.Clamp(-offset.z * 68f, -9f, 25f) * Air;
                float lift = (.046f + run * (.115f - .084f * across)) * Air + Mathf.Max(0f, .00375f * tilt);
                var rotation = Quaternion.AngleAxis(lead * Mathf.Clamp(swing, -.44f, .44f), Vector3.up);
                float blend = Smooth(u * 2.45f);
                Vector3 p = Vector3.Lerp(root.InverseTransformPoint(start), rotation * (home + offset), blend);
                p.x = side * Mathf.Clamp(p.x * side, .117f, .38f);
                p.z = Mathf.Clamp(p.z, home.z - .34f, home.z + .31f);
                p.y = home.y + lift;
                Point = root.TransformPoint(p);
                turn = Quaternion.Slerp(toeOff, root.rotation * rotation * flat, blend);
                turn = Quaternion.AngleAxis(tilt, root.right) * turn;
            }

            public float Depth()
            {
                var delta = Point - thigh.position;
                float reach = upper + lower - .001f;
                return Mathf.Max(0f, -delta.y - Mathf.Sqrt(Mathf.Max(.001f, reach * reach - delta.x * delta.x - delta.z * delta.z)));
            }

            // FromToRotation can round a tiny remaining angle to zero even
            // when it is a visible fraction of a millimetre at the sole.
            private static Quaternion Align(Vector3 a, Vector3 b)
            {
                var cross = Vector3.Cross(a, b);
                float w = Mathf.Sqrt(a.sqrMagnitude * b.sqrMagnitude) + Vector3.Dot(a, b);
                if (w < .00001f) return Quaternion.FromToRotation(a, b);
                return new Quaternion(cross.x, cross.y, cross.z, w).normalized;
            }

            public void Place(Transform root, float usePole)
            {
                Vector3 target = Point - thigh.position;
                float length = Mathf.Clamp(target.magnitude, Mathf.Abs(upper - lower) + .0001f, upper + lower - .0001f);
                var axis = target.normalized;
                var guide = Vector3.Slerp(pole, new Vector3(.14f * side, 0f, 1f), usePole);
                var bend = Vector3.ProjectOnPlane(root.TransformDirection(guide), axis).normalized;
                float mid = (upper * upper - lower * lower + length * length) / (2f * length);
                var shin = axis * mid + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - mid * mid));
                thigh.rotation = Align(knee.position - thigh.position, shin) * thigh.rotation;
                knee.rotation = Align(shoe.position - knee.position, Point - knee.position) * knee.rotation;
                shoe.rotation = turn;
            }
        }
    }
}
