using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // Additive pose on the imported idle. Never write the encounter root or its clock.
    internal sealed class WardenMotion
    {
        const float FallDuration = 1.2f;
        readonly Transform owner, visual, hips, spine, chest, neck, head;
        readonly SkinnedMeshRenderer body;
        readonly Vector3 rest;
        readonly Quaternion basis;
        readonly Limb left, right;
        readonly Transform[] joints;
        readonly Quaternion[] previous, captured, neutral;
        Vector3 hipRest, capturedHip;
        bool posed, capturedPose;
        float recoveryDuration, command, survey;

        sealed class Limb
        {
            public readonly Transform thigh, shin, foot, shoulder, arm, elbow, hand;
            public readonly int side;
            public readonly Quaternion hipBind, shinBind, footBind;
            public readonly float upper, lower;
            public bool Valid => thigh && shin && foot && shoulder && arm && elbow && hand;

            public Limb(Transform[] bones, string prefix, int side)
            {
                this.side = side;
                foreach (var t in bones)
                {
                    if (t.name == prefix + "UpperLeg") thigh = t;
                    if (t.name == prefix + "LowerLeg") shin = t;
                    if (t.name == prefix + "Foot") foot = t;
                    if (t.name == prefix + "Shoulder") shoulder = t;
                    if (t.name == prefix + "UpperArm") arm = t;
                    if (t.name == prefix + "LowerArm") elbow = t;
                    if (t.name == prefix + "Hand") hand = t;
                }
                if (!Valid) return;
                Quaternion inverse = Quaternion.Inverse(thigh.parent.rotation);
                hipBind = inverse * thigh.rotation;
                shinBind = inverse * shin.rotation;
                footBind = inverse * foot.rotation;
                upper = Vector3.Distance(thigh.position, shin.position);
                lower = Vector3.Distance(shin.position, foot.position);
            }
        }

        public WardenMotion(Transform owner, Transform visual)
        {
            this.owner = owner; this.visual = visual;
            rest = visual.localPosition; basis = visual.localRotation;
            body = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var bones = visual.GetComponentsInChildren<Transform>(true);
            foreach (var bone in bones)
            {
                if (bone.name == "Hips") hips = bone;
                if (bone.name == "Spine") spine = bone;
                if (bone.name == "Chest") chest = bone;
                if (bone.name == "Neck") neck = bone;
                if (bone.name == "Head") head = bone;
            }
            left = new Limb(bones, "Left", -1);
            right = new Limb(bones, "Right", 1);
            if (!hips || !spine || !chest || !neck || !head || !left.Valid || !right.Valid) return;
            joints = new[] { hips, spine, chest, neck, head,
                left.thigh, left.shin, left.foot, left.shoulder, left.arm, left.elbow, left.hand,
                right.thigh, right.shin, right.foot, right.shoulder, right.arm, right.elbow, right.hand };
            previous = new Quaternion[joints.Length];
            captured = new Quaternion[joints.Length];
            neutral = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) neutral[i] = joints[i].localRotation;
        }

        // Snapshot the incoming clip, not the pose we produced last frame.
        void BeginPose()
        {
            hipRest = hips.localPosition;
            for (int i = 0; i < joints.Length; i++) previous[i] = joints[i].localRotation;
            posed = true;
        }

        public void Release()
        {
            if (!posed || !hips) return;
            posed = false;
            hips.localPosition = hipRest;
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = previous[i];
        }

        public void Reset()
        {
            Release();
            stepping = planted = capturedPose = false;
            support = null;
            moving = twist = command = survey = 0;
            recoveryDuration = 1.8f;
        }

        public void BeginRecovery(float duration) => recoveryDuration = duration;

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        static float Pulse(float a, float peak, float b, float t) =>
            Ease(a, peak, t) * (1f - Ease(peak, b, t));

        // Express rotations in the facing frame. The imported left and right
        // arms have opposite roll axes; the elbow on both sides bends forward.
        void Offset(Transform joint, float pitch, float yaw = 0, float roll = 0)
        {
            var frame = owner.rotation;
            joint.rotation = frame * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(frame) * joint.rotation;
        }

        void Arm(Limb limb, float swing, float spread, float curl, float wrist, float shrug)
        {
            int side = limb.side;
            Offset(limb.shoulder, 0, -side * shrug * .54f, side * shrug);
            Offset(limb.arm, -swing, -side * curl * .36f, side * spread);
            Offset(limb.elbow, -curl, -side * curl * .55f, -side * spread * .16f);
            Offset(limb.hand, wrist, side * wrist * .46f, -side * curl * .24f);
        }

        // Each narrow boot has a heel and a rim, both partly weighted to
        // the shin. Lock the lower skinned contact, not the ankle transform.
        struct Boot
        {
            public Vector3 point;
            public Quaternion facing;
            public float pitch;

            public Boot(Vector3 point, Quaternion facing, float pitch = 0)
            {
                this.point = point; this.facing = facing; this.pitch = pitch;
            }

            public static Boot Blend(Boot a, Boot b, float t) =>
                new Boot(Vector3.Lerp(a.point, b.point, t), Quaternion.Slerp(a.facing, b.facing, t),
                    Mathf.Lerp(a.pitch, b.pitch, t));
        }

        static void Solve(Limb leg, Boot boot)
        {
            bool left = leg.side < 0;
            // Bind-space lever arms and the two shin weights from the Warden skin.
            Vector3 rim = left ? new Vector3(-.11651f, -.18979f, .05434f)
                               : new Vector3(.11619f, -.18810f, .05487f);
            Vector3 heel = left ? new Vector3(.01386f, -.19200f, -.21628f)
                                : new Vector3(.01472f, -.19127f, -.22858f);
            float rimWeight = left ? .4093f : .4127f;
            float heelWeight = left ? .6453f : .6527f;
            Vector3 edge = left ? new Vector3(-.01100f, -.19104f, -.22878f)
                                : new Vector3(-.02237f, -.19111f, -.21693f);
            Vector3 start = leg.thigh.position;
            float a = leg.upper, b = leg.lower;
            Vector3 pole = boot.facing * new Vector3(leg.side * .09f, 0, 1);
            Vector3 contact = boot.point + boot.facing * new Vector3(rim.x, .00036f, rim.z);
            Vector3 target = boot.point + Vector3.up * .192f;
            Quaternion high = default, low = default;
            var flat = boot.facing * Quaternion.Euler(boot.pitch, 0, 0);
            for (int pass = 0; pass < 6; pass++)
            {
                var line = target - start;
                float length = Mathf.Clamp(line.magnitude, .15f, a + b - .0001f);
                var axis = line.normalized;
                float along = (length * length + a * a - b * b) / (2 * length);
                var knee = axis * along + Vector3.ProjectOnPlane(pole, axis).normalized *
                    Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                high = Quaternion.FromToRotation(Vector3.down, knee) * boot.facing;
                low = Quaternion.FromToRotation(Vector3.down, axis * length - knee) * boot.facing;
                var front = Vector3.Lerp(flat * rim, low * rim, rimWeight);
                var rear = Vector3.Lerp(flat * heel, low * heel, heelWeight);
                var corner = Vector3.Lerp(flat * edge, low * edge, heelWeight);
                var heelPoint = rear.y < corner.y ? rear : corner;
                var heelBind = rear.y < corner.y ? heel : edge;
                var correction = Vector3.Lerp(contact - front, boot.point + boot.facing * heelBind - heelPoint,
                    Ease(-.002f, .002f, front.y - heelPoint.y));
                correction.y = contact.y - Mathf.Min(front.y, heelPoint.y);
                target = Vector3.Lerp(target, correction, .72f);
            }
            leg.thigh.rotation = high * leg.hipBind;
            leg.shin.rotation = low * leg.shinBind;
            leg.foot.rotation = flat * leg.footBind;
        }

        Boot Sole(Vector3 centre, int side, float lead, float height = 0, float pitch = 0, float width = .245f) =>
            new Boot(centre + owner.rotation * new Vector3(side * width, height, lead), owner.rotation, pitch);

        Boot l, r, origin, destination;
        Vector3 last;
        Quaternion lastFacing;
        float age, duration, moving, twist;
        int swing;
        bool planted, stepping;

        void Plant(Vector3 centre)
        {
            l = Sole(centre, -1, .155f);
            r = Sole(centre, 1, -.115f);
            last = centre; lastFacing = owner.rotation;
            planted = true; stepping = false;
            swing = -1;
        }

        void Advance(float dt, bool rushing)
        {
            Vector3 centre = owner.position;
            if (!planted) Plant(centre);
            if (dt <= 0) return;
            Vector3 delta = centre - last;
            float turn = Vector3.SignedAngle(lastFacing * Vector3.forward, owner.forward, Vector3.up);
            last = centre; lastFacing = owner.rotation;
            if (rushing || delta.magnitude > 3.4f * dt)
            {
                Plant(centre);
                moving = twist = 0;
                return;
            }
            var v = delta / dt;
            float speed = v.magnitude;
            twist = Mathf.Lerp(twist, Mathf.Clamp(turn / dt * .055f, -12, 12), 1 - Mathf.Exp(-dt * 13f));
            moving = Mathf.MoveTowards(moving, Mathf.Clamp01(speed * .55f), dt * 5.5f);
            float yawL = Quaternion.Angle(owner.rotation, l.facing);
            float yawR = Quaternion.Angle(owner.rotation, r.facing);
            // The body can change heading while a foot is on its way down.
            // If that foot would plant on the far side of the centre line,
            // shorten the step and redirect it before doubling support.
            float spin = turn / dt;
            float lateral = Vector3.Dot(v, owner.right);
            int inside = lateral < 0 ? -1 : 1;
            bool cutting = Mathf.Abs(lateral) > .72f && Mathf.Abs(spin) > 85f;
            if (stepping && cutting && swing == inside && duration > .17f &&
                inside * Vector3.Dot(destination.point - centre, owner.right) < .17f)
            {
                origin = inside < 0 ? l : r;
                age = 0;
                duration = .159f;
                stepping = false;
            }
            if (!stepping)
            {
                float dl = (l.point - Sole(centre, -1, 0).point).sqrMagnitude;
                float dr = (r.point - Sole(centre, 1, 0).point).sqrMagnitude;
                bool walking = speed > .05f;
                if (!walking && Mathf.Max(yawL, yawR) < 16 && Mathf.Max(dl, dr) < .068f) return;
                // Lift the trailing leg first. A turn in place must also pick
                // up a boot: rotating both feet about the root would skate.
                if (cutting && inside * Vector3.Dot((inside < 0 ? l : r).point - centre, owner.right) < .22f)
                    swing = inside;
                else if (walking && Mathf.Abs(Vector3.Dot(r.point - l.point, v.normalized)) > .075f)
                    swing = Vector3.Dot(r.point - l.point, v) < 0 ? 1 : -1;
                else if (Mathf.Abs(yawL - yawR) > 4f) swing = yawL > yawR ? -1 : 1;
                else if (Mathf.Abs(dl - dr) > .035f) swing = dl > dr ? -1 : 1;
                else swing = -swing;
                origin = swing < 0 ? l : r;
                duration = Mathf.Clamp(.565f / Mathf.Max(speed, 1.8f), .19f, .31f);
                if (Mathf.Abs(spin) > 75f) duration = Mathf.Min(duration, cutting ? .16f : .204f);
                stepping = true; age = 0;
            }
            age += dt;
            float t = Mathf.Clamp01(age / duration);
            float lead = Mathf.Max(0, duration - age) + .47f * duration;
            float anticipate = Mathf.Clamp(spin * lead * .7f, -39f, 39f);
            var heading = Quaternion.AngleAxis(anticipate, Vector3.up) * owner.rotation;
            var step = new Boot(centre + v * lead + heading * new Vector3(.245f * swing, 0, 0), heading);
            if (cutting)
            {
                float width = swing * Vector3.Dot(step.point - centre, owner.right);
                step.point += owner.right * swing * Mathf.Max(0, .185f - width);
            }
            // Set the destination early. Corrections fade out before contact.
            destination = age <= dt ? step :
                Boot.Blend(destination, step, (1 - Ease(.55f, .95f, t)) * (1 - Mathf.Exp(-dt * 24f)));
            Boot shoe = Boot.Blend(origin, destination, Ease(0, 1, t));
            float arc = Pulse(0, .43f, 1, t) * (origin.point.y > centre.y + .025f ? .5f : 1);
            shoe.point.y += (.075f + .065f * moving) * arc;
            shoe.pitch += 14f * Pulse(.02f, .31f, .67f, t) - 7f * Pulse(.57f, .8f, 1, t);
            if (swing < 0) l = shoe; else r = shoe;
            if (t >= 1) stepping = false;
        }

        // Landing and recovery use the encounter's countdowns, including when
        // restored partway through. All secondary motion follows scaled time.
        public void Pose(float dt, float intro, float landing, Vector3 ground,
            bool grounded, float recovery, float windup, bool chargeNext, float charge)
        {
            if (joints == null) return;
            BeginPose();
            float arrival = intro > 0 ? 2.4f - intro : 2.4f;
            float unfold = 1 - Ease(0, 1.65f, arrival);
            float descent = landing > 0 ? 2 - landing : grounded ? 2 : 0;
            float settle = grounded && recovery > 0 ? recoveryDuration - recovery : 2.5f;
            bool first = recoveryDuration == 1.8f;
            float strike = grounded ? settle : descent - 2;
            float extended = Ease(.7f, 1.83f, descent);
            float hover = 1 - Ease(.12f, 1.54f, descent);
            float sweep = Pulse(.05f, .74f, 1.84f, descent);
            float brake = Pulse(-.96f, -.29f, .38f, strike);
            float open = Ease(-.43f, -.06f, strike) * (1 - Ease(.2f, 1.02f, strike));
            float impact = Pulse(-.025f, .175f, .59f, strike);
            float spent = Ease(.11f, .42f, strike) * Ease(0, .86f, recovery);
            float ready = Ease(.76f, .17f, recovery) * Ease(0, .17f, recovery);
            // An interrupted cue folds back instead of snapping the arm to idle.
            float request = windup >= 0 && !grounded ? Pulse(0, .53f, 1, windup) : 0;
            command = Mathf.MoveTowards(command, request, 3f * dt);
            float gather = grounded && windup >= 0 ? Ease(.17f, .83f, windup) : 0;
            float dash = charge > 0 ? 1f : (chargeNext ? Ease(.84f, 1, windup) : 0);
            float thrust = charge > 0 ? Pulse(0, .19f, .53f, .6f - charge) : 0;
            float coil = chargeNext ? gather * (1 - dash) : 0;
            float slam = chargeNext ? 0 : gather * (1 - Ease(.71f, 1, windup));
            if (grounded && !first)
            {
                open *= .52f;
                brake = 0;
                if (recoveryDuration > 2) dash = Mathf.Max(dash, 1 - Ease(0, .116f, settle));
            }

            // A long asymmetric suspension: the visor leads the shoulders,
            // then the two feet unfold at different times.
            if (intro > 0) survey = 3 - intro;
            else if (!grounded) survey += dt;
            float loop = Mathf.Repeat(survey, 5.86f);
            float drift = 1 - Ease(0, .56f, descent);
            float scan = (Pulse(0, 1.54f, 3.23f, loop) - Pulse(3.23f, 4.12f, 5.86f, loop)) * drift;
            float floatUp = (Pulse(.18f, 1.83f, 2.98f, loop) - .55f * Pulse(3, 4.63f, 5.86f, loop)) * hover * drift;
            var centre = owner.position;
            Boot a, b;
            if (!grounded)
            {
                planted = false;
                moving = twist = 0;
                var launch = visual.position;
                a = Sole(launch, -1, .095f + .185f * sweep, .115f + .148f * sweep + .087f * unfold, 14f + 19f * sweep);
                b = Sole(launch, 1, -.21f - .17f * sweep, .19f + .083f * sweep + .046f * scan, 23 + 12 * sweep);
                if (landing > 0 && intro <= 0)
                {
                    var lead = Sole(centre, -1, .155f);
                    lead = Boot.Blend(lead, Sole(ground, -1, .155f), Ease(1.71f, 1.96f, descent));
                    a = Boot.Blend(a, lead, extended);
                    b = Boot.Blend(b, Sole(centre, 1, -.115f, .055f, 8), Ease(.93f, 1.98f, descent));
                }
            }
            else
            {
                Advance(dt, charge > 0);
                a = l; b = r;
                if (first && settle < .12f)
                {
                    float trail = 1 - Ease(0, .12f, settle);
                    b.point.y += .055f * trail; b.pitch += 8f * trail;
                }
                if (dash > 0)
                {
                    a = Boot.Blend(a, Sole(centre, -1, .115f + .194f * thrust, .079f + .09f * thrust, 4), dash);
                    b = Boot.Blend(b, Sole(centre, 1, -.36f - .138f * thrust, .16f + .12f * thrust, 23), dash);
                }
            }

            float weight = grounded && stepping ? -swing * Pulse(0, .48f, 1, age / duration) : 0;
            float stride = grounded ? Vector3.Dot(b.point - a.point, owner.forward) : 0;
            float walk = Mathf.Clamp(stride, -.64f, .64f) * moving;
            float drop = .048f + .184f * impact + .063f * spent + .022f * ready +
                .022f * open + .041f * moving - .033f * Mathf.Abs(weight) + .103f * coil + .095f * dash - .043f * thrust;
            float sway = .049f * weight - .044f * ready - .064f * impact + .025f * spent + .029f * scan * hover;
            float back = -.112f * impact - .063f * spent + .049f * ready - .084f * coil + .074f * dash;
            hips.position += owner.rotation * new Vector3(sway, -drop + .038f * floatUp + .031f * hover, back);
            Offset(hips, 2 * open + 5 * impact, -7 * open - 5 * spent - 9 * walk + 4 * hover, -weight * 2.6f);

            KeepReach(left, a); KeepReach(right, b);
            Solve(left, a); Solve(right, b);

            float bow = 4 + 7 * unfold + 6 * sweep + 10 * open + 21 * impact +
                10 * spent + 8 * ready + 5 * moving + 15 * coil + 23 * dash + 7 * thrust - 11 * slam;
            float turn = 4 * hover * scan + 13 * open + 7 * spent + 16 * walk + twist * .73f;
            float bank = -5 * impact + 3 * ready + 3.2f * weight - .42f * twist;
            Offset(spine, bow * .55f, turn * .45f, bank * .6f);
            Offset(chest, bow * .45f, turn * .55f, bank * .4f);
            float visor = -bow * .77f + 17 * hover + 11 * brake + 16 * impact
                + 6 * spent - 10 * Pulse(.34f, .67f, 1.2f, strike) + 10 * unfold;
            Offset(neck, visor * .55f, -turn * .22f, -bank * .3f);
            Offset(head, visor * .45f, -turn * .48f + 7 * scan * hover + twist, -bank * .49f);

            float reach = Pulse(.09f, .32f, .82f, strike);
            float release = Pulse(.35f, .73f, 1.54f, strike);
            float spread = 5 + 13 * hover - 11 * unfold + 17 * sweep + 25 * brake + 11 * open +
                9 * impact + 4 * spent + 6 * moving + 18 * slam - 4 * dash;
            float elbow = 12 + 19 * unfold + 9 * sweep + 12 * open - 7 * reach +
                11 * ready + 6 * moving + 27 * coil + 13 * slam;
            // Counter the forward chest pitch. Let the elbows follow the hands
            // through contact instead of carrying the arms behind the coat.
            float swingBack = -5 - 4 * hover - 4 * sweep + 3 * brake + 11 * reach + 8 * spent +
                9 * open + 18 * impact + 5 * moving;
            float guard = 28 * command * hover + 12 * release;
            float shrug = 2 * hover + 4 * brake + 5 * open - 6 * reach + 3 * release;
            Arm(left, swingBack + 29 * walk + 7 * open + 9 * ready + 64 * slam + 21 * coil + 23 * dash,
                spread + 4 * open, elbow + 5 * spent, 7 + 11 * brake - 12 * reach, shrug);
            Arm(right, swingBack - 29 * walk - 4 * open - 12 * ready + guard + 75 * slam - 26 * coil - 14 * dash,
                spread - 4 * hover + 4 * release, elbow + .59f * guard + 8 * impact,
                4 + 13 * brake - 11 * release, shrug + .16f * guard);

            capturedL = a; capturedR = b;
            capturedHip = hips.localPosition;
            for (int i = 0; i < joints.Length; i++) captured[i] = joints[i].localRotation;
            capturedPose = true;
        }

        void KeepReach(Limb leg, Boot boot)
        {
            Vector3 delta = leg.thigh.position - boot.point;
            float span = leg.upper + leg.lower - .012f;
            float limit = Mathf.Sqrt(Mathf.Max(.25f, span * span - delta.x * delta.x - delta.z * delta.z));
            hips.position -= Vector3.up * Mathf.Max(0, delta.y - .192f - limit);
        }

        // Brace on the last planted boot, then rotate onto the back plates.
        // Bake the folded silhouette once, not the renderer bounds every tick.
        Vector3[] support;
        int contacts;
        float elapsed, plantTime, pitchAtRest;
        const int Samples = 64;
        readonly float[] travel = new float[Samples + 1];
        Quaternion[] folded;
        Vector3 foldedHip;
        Boot capturedL, capturedR, endL, endR;

        public bool Fall(bool immediate)
        {
            if (!body || !visual || !body.sharedMesh || joints == null) return false;
            Release();
            visual.localRotation = basis;
            visual.localPosition = rest;
            BeginPose();
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = neutral[i];
            endL = Sole(owner.position, -1, -.034f, width: .32f);
            endR = Sole(owner.position, 1, -.085f, width: .284f);
            hips.position -= Vector3.up * .083f;
            Offset(spine, -2, -2, 1);
            Offset(chest, -2, -2, 2);
            Offset(head, 12, 19);
            Arm(left, -20.6f, 27, 4, 3, 2);
            Arm(right, -24.4f, 17, 8, 3, -2);
            Solve(left, endL); Solve(right, endR);
            foldedHip = hips.localPosition;
            folded = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) folded[i] = joints[i].localRotation;
            var skin = new Mesh();
            body.BakeMesh(skin);
            var points = skin.vertices;
            Object.Destroy(skin);
            if (points.Length == 0) { Release(); return false; }
            var local = visual.worldToLocalMatrix * body.localToWorldMatrix;
            support = points;
            var scale = visual.localScale;
            for (int i = 0; i < support.Length; i++)
                support[i] = Vector3.Scale(scale, local.MultiplyPoint3x4(support[i]));
            plantTime = !immediate && capturedPose ? .285f : 0f;
            contacts = ContactCandidates();
            PlanRoll();
            elapsed = immediate ? FallDuration : 0;
            Settle(0);
            return true;
        }

        // Between two pitches the up vector is a positive combination of
        // their up vectors. A vertex beaten at both endpoints by the same
        // sole/plate can never touch. Compact the baked array in place.
        int ContactCandidates()
        {
            float end = Mathf.Tan(12f * Mathf.Deg2Rad);
            float A(Vector3 p) => p.y;
            float B(Vector3 p) => p.y + p.z;                // -45 degrees
            float C(Vector3 p) => p.z - end * p.y;          // -102 degrees
            var a = support[0]; var b = a; var c = a;
            foreach (var p in support)
            {
                if (A(p) < A(a)) a = p;
                if (B(p) < B(b)) b = p;
                if (C(p) < C(c)) c = p;
            }
            const float pad = .00001f;
            float ab = A(b) + pad, ba = B(a) + pad, bc = B(c) + pad, cb = C(b) + pad;
            int n = 0;
            foreach (var p in support)
                if ((A(p) <= ab && B(p) <= ba) || (B(p) <= bc && C(p) <= cb)) support[n++] = p;
            return n;
        }

        float Lowest(float angle)
        {
            float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
            float low = float.MaxValue;
            for (int i = 0; i < contacts; ++i)
                low = Mathf.Min(low, support[i].y * c - support[i].z * s);
            return low;
        }

        // Balance the lowest points above and below the pelvis. A fixed
        // angle can leave both boots suspended from the collar after impact.
        void PlanRoll()
        {
            float lo = -102, hi = -78;
            for (int pass = 0; pass < 14; pass++)
            {
                float angle = (lo + hi) * .5f;
                float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
                float boot = float.MaxValue, back = float.MaxValue;
                for (int i = 0; i < contacts; ++i)
                {
                    Vector3 p = support[i];
                    float h = p.y * c - p.z * s;
                    if (p.y < 1.45f) boot = Mathf.Min(boot, h); else back = Mathf.Min(back, h);
                }
                if (back < boot) lo = angle; else hi = angle;
            }
            pitchAtRest = (lo + hi) * .5f;
            // dz / d(pitch) = y. Roll about the supporting edge, rather
            // than dragging the heel under a rotation about the capsule.
            float step = pitchAtRest / Samples;
            float lastY = Lowest(0);
            for (int i = 1; i <= Samples; i++)
            {
                float y = Lowest(step * i);
                travel[i] = travel[i - 1] - (lastY + y) * .5f * step * Mathf.Deg2Rad;
                lastY = y;
            }
        }

        static Boot Brace(Boot from, Boot to, float t)
        {
            Boot foot = Boot.Blend(from, to, Ease(0, 1, t));
            foot.point.y += Mathf.Min(.076f, Vector3.Distance(from.point, to.point) * .28f) * Pulse(0, .35f, 1, t);
            return foot;
        }

        public void Settle(float dt)
        {
            if (support == null || !visual) return;
            elapsed = Mathf.Min(FallDuration, elapsed + dt);
            if (elapsed < plantTime)
            {
                float t = elapsed / plantTime;
                float amount = Ease(0, 1, t);
                hips.localPosition = Vector3.Lerp(capturedHip, foldedHip, amount);
                for (int i = 0; i < joints.Length; i++)
                    joints[i].localRotation = Quaternion.Slerp(captured[i], folded[i], amount);
                bool leftFirst = capturedL.point.y >= capturedR.point.y;
                Boot a = Brace(capturedL, endL, 2 * t - (leftFirst ? 0 : 1));
                Boot b = Brace(capturedR, endR, 2 * t - (leftFirst ? 1 : 0));
                KeepReach(left, a); KeepReach(right, b);
                Solve(left, a); Solve(right, b);
                Offset(head, -14 * Pulse(0, .32f, 1, t));
                return;
            }

            float fall = Mathf.Clamp01((elapsed - plantTime) / (FallDuration - plantTime));
            float arc = Mathf.Clamp01(fall / .816f);
            float ratio = arc * arc * (1.48f - .48f * arc) - .027f * Pulse(.816f, .89f, 1, fall);
            float angle = pitchAtRest * ratio;
            float idx = ratio * Samples;
            int k = Mathf.Min((int)idx, Samples - 1);
            hips.localPosition = foldedHip;
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = folded[i];
            float lag = Pulse(0, .49f, .86f, fall);
            Offset(left.elbow, -32 * lag);
            Offset(right.elbow, -24 * lag);
            Offset(head, 11 * lag);
            visual.localRotation = basis * Quaternion.Euler(angle, 0, 0);
            visual.localPosition = new Vector3(rest.x, -Lowest(angle), rest.z + Mathf.Lerp(travel[k], travel[k + 1], idx - k));
            if (elapsed >= FallDuration) support = null;
        }
    }
}
