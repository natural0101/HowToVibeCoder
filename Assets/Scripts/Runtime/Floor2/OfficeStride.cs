using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // The four office rigs have different proportions but only an upper-body
    // idle. Drive a pair of footprints from the completed navigation move.
    // The visual solver never moves the capsule or advances the office routine.
    internal sealed class OfficeStride
    {
        readonly Transform visual, hips, back, chest, head;
        readonly Leg left, right;
        readonly Keyboard keyboard;
        Vector3 finish;
        internal Quaternion Facing => tracked ? Yaw(heading) : visual.rotation;
        readonly float shoulder, tempo;
        bool tracked, applied;
        Quaternion pelvisPose, backPose, chestPose, headPose;
        Vector3 rest, prior, speed, lastRoot, supportShift;
        float heading, lastVisual, yawRate, contactTime, period, fraction;
        float effort, swivel, sway, lowering, cross, rush, catchUp;
        Leg swing, next;

        internal OfficeStride(Transform visual, Transform[] bones, Floor2EmployeeRole role, OfficeTailoring fit)
        {
            this.visual = visual;
            Transform Find(string name) => System.Array.Find(bones, t => t.name == name);
            hips = Find("Hips");
            back = Find("Spine");
            chest = Find("Chest");
            head = Find("Head");
            int type = role == Floor2EmployeeRole.CameraOffRemote ? 3 : (int)role;
            tempo = type switch { 0 => 1.06f, 1 => .97f, 2 => .93f, _ => 1f };
            shoulder = type switch { 0 => .86f, 1 => 1.1f, 2 => .83f, _ => .96f };
            var (port, starboard) = fit.Soles;
            if (port == null || starboard == null)
            {
                // Missing or incompatible tailoring table: sample the original rig.
                var body = Largest(visual.GetComponentsInChildren<SkinnedMeshRenderer>(true));
                if (body) (port, starboard) = Treads(visual, body, body.sharedMesh.vertices, body.sharedMesh.boneWeights);
            }
            left = new Leg(-1, bones, port);
            right = new Leg(1, bones, starboard);
            if (role == Floor2EmployeeRole.CameraOffRemote) keyboard = new Keyboard(bones, this, fit.Fingers);
        }

        static Vector3 Plane(Vector3 p) { p.y = 0f; return p; }
        static Quaternion Yaw(float angle) => Quaternion.AngleAxis(angle, Vector3.up);
        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        internal void Release()
        {
            if (!applied) return;
            applied = false;
            if (!hips) return;
            hips.localPosition = rest;
            hips.localRotation = pelvisPose;
            back.localRotation = backPose;
            chest.localRotation = chestPose;
            head.localRotation = headPose;
            left.Release();
            right.Release();
        }

        internal void Reset()
        {
            Release();
            tracked = false;
            keyboard?.Reset();
        }

        void Stand(Vector3 origin, float direction)
        {
            tracked = true;
            prior = lastRoot = origin;
            lastVisual = heading = direction;
            supportShift = speed = Vector3.zero;
            catchUp = 0f;
            effort = swivel = sway = yawRate = contactTime = fraction = cross = rush = lowering = 0f;
            left.Stand(direction);
            right.Stand(direction);
            swing = null;
            next = left;
        }

        void Advance(Vector3 origin, Vector3 contact, float direction, float dt)
        {
            var travel = contact - lastRoot;
            lastRoot = contact;
            float spin = Mathf.DeltaAngle(lastVisual, direction);
            lastVisual = direction;
            prior = origin;
            var velocity = travel / dt;
            float pace = velocity.magnitude;
            float rate = 1f - Mathf.Exp(-dt * 22f);
            bool reverse = Vector3.Dot(speed, velocity) < -.2f;
            speed = reverse || pace > speed.magnitude + .65f ? velocity : Vector3.Lerp(speed, velocity, rate);
            var priorYaw = heading;
            // The navigation root can turn much faster than a planted shoe.
            // Let the gaze lead, then turn the pelvis as the stance opens up.
            float wanted = Mathf.MoveTowardsAngle(heading, direction, 256f * dt);
            float spread = Vector3.Dot(right.place - left.place, Yaw(wanted) * Vector3.right);
            float was = Vector3.Dot(right.place - left.place, Yaw(heading) * Vector3.right);
            if (spread < was)
                wanted = Mathf.LerpAngle(heading, wanted, Ease(.156f, .222f, was));
            heading = wanted;
            float turning = Mathf.DeltaAngle(priorYaw, heading) / dt;
            yawRate = Mathf.Lerp(yawRate, turning, rate);
            float turn = Mathf.Clamp(yawRate / 285f, -1f, 1f);
            float drive = Mathf.Max(pace, Mathf.Abs(turning) * .00245f);
            float bend = Mathf.Max(Mathf.Abs(turning), Mathf.Abs(Mathf.DeltaAngle(heading, direction)) * 6f);
            bool moving = drive > .045f || Mathf.Abs(spin) > .3f || bend > 12f;
            rush = Mathf.Lerp(rush, Ease(.95f, 1.96f, pace), rate);
            float cadence = Mathf.Lerp(.48f * tempo, Mathf.Clamp(.575f / Mathf.Max(pace, 1f), .22f, .312f), Mathf.Max(rush, Ease(.95f, 1.96f, pace)));
            cadence = Mathf.Min(cadence, Mathf.Lerp(.5f, .202f, Ease(58f, 230f, bend)));
            float step = Mathf.Clamp01(drive / .68f);
            contactTime = Mathf.Max(0, contactTime - dt);
            var across = Yaw(heading) * Vector3.right;
            float sideSpeed = Vector3.Dot(across, velocity);
            float lateral = Ease(.29f, 1.8f, Mathf.Abs(sideSpeed));
            cadence = Mathf.Lerp(cadence, Mathf.Min(cadence, .161f), lateral);
            float width = left.halfWidth - .024f * step + .03f * Ease(45f, 209f, bend);

            if (reverse)
            {
                // A bait can expire between two frames. Don't commit a foot
                // beyond the old mark while the body is already going back.
                contactTime = 0f;
                Vector3 forecast = origin + velocity * .18f;
                Leg far = (forecast - across * width - left.place).sqrMagnitude >
                    (forecast + across * width - right.place).sqrMagnitude ? left : right;
                if (swing == null) next = far;
                else if (far == swing)
                {
                    fraction = Mathf.Min(fraction, 1f - fraction);
                    swing.Redirect(fraction, false);
                }
                else
                {
                    period = Mathf.Min(period, .11f);
                    swing.Redirect(fraction, true);
                }
            }

            if (swing == null && contactTime <= 0f)
            {
                float Error(Leg leg)
                {
                    float shift = (origin + across * (leg.sign * width) - leg.place).magnitude;
                    return shift + Mathf.Abs(Mathf.DeltaAngle(leg.yaw, heading)) * .0018f;
                }
                bool departing = effort < .08f;
                if (moving || Mathf.Max(Error(left), Error(right)) > .025f)
                {
                    if (departing && !reverse)
                    {
                        float side = Vector3.Dot(across, velocity);
                        next = Mathf.Abs(turning) > 40f ? (turning < 0 ? left : right)
                            : (side < -.12f ? left : right);
                    }
                    else if (!moving) next = Error(left) > Error(right) ? left : right;
                    swing = next;
                    next = swing == left ? right : left;
                    period = moving ? Mathf.Max(.137f, cadence * (departing ? .50f : .9f)) : .282f;
                    fraction = 0f;
                    swing.LiftOff();
                }
            }

            if (swing != null)
            {
                // On an outside bend shorten the open step rather than
                // allowing the planted leg to be wound through a half turn.
                float stretch = (origin + across * (next.sign * width) - next.place).magnitude;
                float strain = Mathf.Max(Ease(.24f, .365f, stretch),
                    Ease(39f, 69f, Mathf.Abs(Mathf.DeltaAngle(next.yaw, heading))));
                period = Mathf.Min(period, cadence);
                float rateUp = Mathf.Lerp(1f, 1.58f, strain);
                float elapsed = Mathf.Max(.117f, period / rateUp);
                fraction = Mathf.Min(1f, fraction + dt / elapsed);
                float lookAhead = (1f - fraction) * elapsed + cadence * .475f;
                float anticipate = Mathf.Clamp(yawRate * .135f, -35f, 35f);
                float turnAhead = Mathf.DeltaAngle(heading, direction);
                float aim = moving ? heading + Mathf.Clamp(turnAhead * .38f + anticipate, -56f, 56f) : heading;
                var lead = !moving ? Vector3.zero : Vector3.ClampMagnitude(speed * lookAhead, .75f);
                var target = origin + Yaw(aim) * Vector3.right * (swing.sign * width) + lead;
                if (sideSpeed * swing.sign > 0) target += across * (swing.sign * lateral * .084f);
                // The inside shoe passes around the supporting leg, not
                // through it. Reserve room in the direction of the turn.
                float turnRoom = Ease(32f, 200f, bend);
                var edge = across * swing.sign;
                var side = Yaw(Mathf.Clamp(aim - heading, -23f, 23f)) * edge;
                float space = .168f + .017f * turnRoom;
                target += side * Mathf.Max(0f, space - Vector3.Dot(target - next.place, side));
                target += edge * Mathf.Max(0f, space - Vector3.Dot(target - next.place, edge)) * (1f - turnRoom);
                swing.Carry(target, aim, fraction, rush, dt);
                swing.Clear(next.place, edge, side, turnRoom, dt);
                if (fraction >= 1f)
                {
                    swing = null;
                    contactTime = moving ? .033f * (1f - strain) * (1f - rush) : 0f;
                }
            }
            var active = moving || swing != null;
            effort = Mathf.MoveTowards(effort, active ? 1f : 0f, dt * (active ? 6f : 3.8f));
            var front = Yaw(heading) * Vector3.forward;
            float twist = Mathf.Clamp(Vector3.Dot(right.place - left.place, front), -.57f, .57f);
            cross = Mathf.Lerp(cross, twist, 1f - Mathf.Exp(-dt * 19f));
            swivel = Mathf.Lerp(swivel, Mathf.Clamp(turn, -1, 1), rate);
            var supported = swing == null ? 0f : next.sign * Mathf.Sin(Mathf.PI * fraction);
            sway = Mathf.Lerp(sway, supported, 1f - Mathf.Exp(-dt * 12f));
        }

        internal void Pose(Vector3 position, float dt, OfficeStop? laptop, Vector3? counter, float faceVisitor)
        {
            if (!visual || !hips || !back || !chest || !head || !left.Ready || !right.Ready) return;
            var origin = Plane(position);
            float direction = visual.eulerAngles.y;
            float requested = direction + faceVisitor;
            rest = hips.localPosition;
            pelvisPose = hips.localRotation;
            backPose = back.localRotation;
            chestPose = chest.localRotation;
            headPose = head.localRotation;
            left.SampleRest();
            right.SampleRest();
            applied = true;
            if (!tracked || Vector3.SqrMagnitude(origin - prior) > .56f * .56f)
            {
                keyboard?.Reset();
                finish = Vector3.zero;
                Stand(origin, direction);
            }
            else if (dt > 0)
            {
                if (keyboard != null) origin = keyboard.Align(origin, laptop, heading, dt);
                else if (counter.HasValue || finish.sqrMagnitude > 0f)
                {
                    var shift = counter.HasValue ? Vector3.ClampMagnitude(counter.Value - origin, .43f) : Vector3.zero;
                    finish = Vector3.MoveTowards(finish, shift, .66f * dt);
                    origin += finish;
                }
                var contact = origin;
                // Inertial motion is local to the skeleton. Route position,
                // speed, arrival times and the collider remain authoritative.
                origin += Vector3.ClampMagnitude((prior - origin) * Mathf.Exp(-dt * 14f), .107f);
                // The authored stop has an occupancy radius. Align the last
                // footfall to the straight counter, not a diagonal from the
                // navigation pivot to the look target.
                Advance(origin, contact, counter.HasValue ? 0f : keyboard?.Face(requested) ?? requested, dt);
            }
            else origin = prior;

            // The hips follow the support foot. Use the actual spacing of
            // the legs and the height under each shoe, not a ray to the slab.
            float twist = -9f * cross * effort;
            var pelvisTurn = Yaw(Mathf.DeltaAngle(direction, heading) + twist);
            var frame = Yaw(heading);
            var across = frame * Vector3.right;
            var forward = frame * Vector3.forward;
            float balance = .029f * sway + .018f * swivel;
            float mid = Vector3.Dot(.5f * (left.place + right.place) - origin, across);
            var weightShift = across * (balance + Mathf.Clamp(.65f * mid, -.074f, .074f));
            var adjust = left.Compensate(origin, frame) + right.Compensate(origin, frame);
            hips.rotation = pelvisTurn * hips.rotation;
            hips.position += origin - Plane(position) + weightShift;
            float lift = .5f * (OfficeFinish.At(left.place) + OfficeFinish.At(right.place));
            float DepthAt(Vector3 offset) => Mathf.Max(left.Depth(lift, offset), right.Depth(lift, offset));
            if (dt > 0f)
            {
                // A releasing shoe can drop its entire correction in one tick.
                // Ease the pelvis but never ask the legs for more than 6 mm of
                // extra compression. The plant points themselves stay fixed.
                var goal = Vector3.ClampMagnitude(adjust, .12f);
                var follow = Vector3.Lerp(supportShift, goal, 1f - Mathf.Exp(-10f * dt));
                float extra = DepthAt(follow) - DepthAt(goal);
                supportShift = extra > .006f ? Vector3.Lerp(goal, follow, .006f / extra) : follow;
                if (supportShift.sqrMagnitude < 1e-8f) supportShift = Vector3.zero;
            }
            float required = DepthAt(supportShift);
            hips.position += supportShift;
            float aim = .006f + effort * (.012f + .015f * (1f - Mathf.Abs(sway)) + .014f * rush);
            if (dt > 0) lowering = Mathf.Lerp(lowering, Mathf.Max(aim, required), 1f - Mathf.Exp(-dt * 19f));
            hips.position += Vector3.up * (lift - Mathf.Max(lowering, required));
            keyboard?.Bend();
            left.Plant(heading, direction);
            right.Plant(heading, direction);

            // If a distraction ends behind us, navigation may turn 24 degrees
            // in one frame. Let the eyes and shoulders lead the planted feet
            // without immediately spending the whole neck range.
            float glance = Mathf.Clamp(Mathf.DeltaAngle(heading, counter.HasValue ? 0f : requested), -68f, 68f);
            catchUp = Mathf.MoveTowards(catchUp, glance, 103f * dt);
            float stride = cross * effort;
            back.rotation = Quaternion.AngleAxis(2.4f * effort + 6f * rush, across)
                * Yaw(18f * stride + 4f * swivel + .36f * catchUp)
                * Quaternion.AngleAxis(2.1f * sway - 4.2f * swivel, forward) * back.rotation;
            chest.rotation = Yaw(6f * stride) * chest.rotation;
            left.Swing(across, forward, stride, effort, rush, shoulder);
            right.Swing(across, forward, stride, effort, rush, shoulder);
            head.rotation = Yaw(-10f * stride + 8f * swivel + .5f * catchUp)
                * Quaternion.AngleAxis(-1.6f * sway, forward)
                * Quaternion.AngleAxis(-1.6f * effort - 4.5f * rush, across) * head.rotation;
            if (keyboard != null)
            {
                keyboard.Reach();
                if (dt > 0f) keyboard.FollowThrough(dt);
            }
        }


        sealed class Leg
        {
            readonly Transform thigh, calf, foot, clavicle, arm, elbow, hand;
            readonly Sample[] sole;
            internal readonly int sign;
            internal bool Ready => sole != null && thigh && calf && foot && arm && elbow && hand;
            internal float halfWidth { get; private set; }
            internal Vector3 place { get; private set; }
            internal float yaw { get; private set; }

            float lengthA, lengthB, ankle, startYaw, endYaw, height, pitch, clearance, carried;
            Vector3 start, end, lastPin, liftedFrom;
            float oldHeight;
            float redirect;
            bool plant, newTarget;
            Quaternion high, low, flat, collarPose, upperPose, lowerPose, wristPose, bindHigh, bindLow, bindFlat;
            Quaternion lastShoe, lastShin;
            bool loaded;
            int pressed;

            internal Leg(int side, Transform[] bones, Sample[] samples)
            {
                sign = side;
                sole = samples;
                string prefix = side < 0 ? "Left" : "Right";
                Transform Find(string name) => System.Array.Find(bones, t => t.name == prefix + name);
                thigh = Find("UpperLeg");
                calf = Find("LowerLeg");
                foot = Find("Foot");
                clavicle = Find("Shoulder");
                arm = Find("UpperArm");
                elbow = Find("LowerArm");
                hand = Find("Hand");
            }

            internal void Release()
            {
                thigh.localRotation = high;
                calf.localRotation = low;
                foot.localRotation = flat;
                if (clavicle) clavicle.localRotation = collarPose;
                arm.localRotation = upperPose;
                elbow.localRotation = lowerPose;
                hand.localRotation = wristPose;
            }

            internal void SampleRest()
            {
                high = thigh.localRotation;
                low = calf.localRotation;
                flat = foot.localRotation;
                if (clavicle) collarPose = clavicle.localRotation;
                upperPose = arm.localRotation;
                lowerPose = elbow.localRotation;
                wristPose = hand.localRotation;
                bindHigh = thigh.rotation;
                bindLow = calf.rotation;
                bindFlat = foot.rotation;
            }

            internal void Stand(float direction)
            {
                halfWidth = Plane(thigh.position - thigh.parent.position).magnitude;
                lengthA = (thigh.position - calf.position).magnitude;
                lengthB = (calf.position - foot.position).magnitude;
                ankle = -sole[0].point.y;
                place = Plane(foot.position);
                yaw = direction;
                loaded = false;
                height = pitch = 0;
            }

            internal void LiftOff()
            {
                start = place;
                startYaw = yaw;
                clearance = redirect = carried = 0;
                plant = false;
                newTarget = true;
            }

            internal void Redirect(float progress, bool brake)
            {
                start = end = place;
                startYaw = endYaw = yaw;
                carried = 0f;
                redirect = progress;
                plant = brake;
                newTarget = !brake;
            }

            internal void Carry(Vector3 aim, float facing, float progress, float rush, float dt)
            {
                if (newTarget)
                {
                    newTarget = false;
                    end = aim;
                    endYaw = facing;
                    float far = (aim - start).magnitude;
                    float pivot = Mathf.Abs(Mathf.DeltaAngle(facing, yaw)) * .0035f;
                    if (redirect == 0f) clearance = Mathf.Lerp(.018f, .061f + .043f * rush, Ease(.025f, .45f, far + pivot));
                }
                else
                {
                    float adapt = plant ? 0f : 1f - Ease(.68f, .9f, progress);
                    end = Vector3.MoveTowards(end, aim, dt * 5.85f * adapt);
                    endYaw = Mathf.MoveTowardsAngle(endYaw, facing, dt * 315f * adapt);
                }
                oldHeight = height;
                liftedFrom = place;
                float step = Mathf.InverseLerp(redirect, 1f, progress);
                float x = Mathf.InverseLerp(.044f, .955f, step);
                const float ramp = .23f;
                float t = x < ramp ? x * x / (2f * ramp)
                    : x > 1f - ramp ? 1f - ramp - (1f - x) * (1f - x) / (2f * ramp)
                    : x - .5f * ramp;
                t = Mathf.Clamp01(t / (1f - ramp));
                place = Vector3.Lerp(place, end, Mathf.InverseLerp(carried, 1f, t));
                carried = t;
                yaw = Mathf.LerpAngle(startYaw, endYaw, Ease(.07f, .93f, step));
                float lift = Mathf.Sin(progress * Mathf.PI);
                height = lift * lift * clearance;
                pitch = (11f * Ease(.015f, .28f, progress) - 18f * Ease(.28f, .7f, progress)
                    + 7f * Ease(.7f, .99f, progress)) * Mathf.Clamp01(clearance / .056f);
                if (progress >= 1f)
                {
                    height = pitch = 0f;
                    place = end;
                    yaw = endYaw;
                }
            }

            internal void Clear(Vector3 support, Vector3 edge, Vector3 side, float turn, float dt)
            {
                float margin = .158f + .016f * turn;
                float lift = Ease(.0008f, .015f, height);
                place += side * (.33f * lift * Mathf.Max(0, margin - Vector3.Dot(place - support, side)));
                place += edge * Mathf.Max(0, margin - Vector3.Dot(place - support, edge));
                float motion = Ease(.001f, .036f, Mathf.Max(height, oldHeight));
                place = Vector3.MoveTowards(liftedFrom, place, dt * Mathf.Lerp(1.7f, 7.72f, motion));
            }

            internal Vector3 Compensate(Vector3 origin, Quaternion frame)
            {
                var off = place - origin - frame * Vector3.right * (halfWidth * sign);
                return (off - Vector3.ClampMagnitude(off, .255f)) * (1f - Ease(.005f, .06f, height));
            }

            internal float Depth(float mean, Vector3 shift)
            {
                float length = lengthA + lengthB;
                float r = Plane(thigh.position + shift - place).sqrMagnitude;
                float available = Mathf.Sqrt(Mathf.Max(.20f, length * length - r));
                return length - available + .011f + mean - OfficeFinish.At(place) - height;
            }

            internal void Plant(float bodyYaw, float visualYaw)
            {
                var pin = place;
                var shoe = Yaw(yaw) * Quaternion.Euler(pitch, 0, 0);
                var hip = thigh.position;
                float legYaw = Mathf.LerpAngle(bodyYaw, yaw, .34f);
                var basis = Yaw(legYaw);
                float y = OfficeFinish.At(pin) + height + ankle;
                var shin = basis;
                var femur = basis;
                int support = 0;
                for (int pass = 0; pass < 6; pass++)
                {
                    Vector3 reach = pin + y * Vector3.up - hip;
                    float d = Mathf.Clamp(reach.magnitude, .08f, lengthA + lengthB - .00005f);
                    var line = reach.normalized;
                    var front = Vector3.ProjectOnPlane(basis * Vector3.forward, line).normalized;
                    float run = (d * d + lengthA * lengthA - lengthB * lengthB) / (2f * d);
                    float bend = Mathf.Sqrt(Mathf.Max(0, lengthA * lengthA - run * run));
                    var knee = line * run + front * bend;
                    femur = Quaternion.FromToRotation(Vector3.down, knee) * basis;
                    shin = Quaternion.FromToRotation(Vector3.down, line * d - knee) * basis;
                    if (pass == 5) break;
                    // During planted contact compensate the same skin sample,
                    // not the ankle and not an index chosen in another frame.
                    if (loaded && height < .00132f)
                    {
                        var key = sole[pressed];
                        pin = lastPin + Plane(key.At(lastShoe, lastShin) - key.At(shoe, shin));
                    }
                    // Reject samples too high to bear weight with a pair of
                    // dot products. Even the tallest finish is under 30 mm.
                    var row = Quaternion.Inverse(shoe) * Vector3.up;
                    var diff = Quaternion.Inverse(shin) * Vector3.up - row;
                    var prior = sole[pressed].At(shoe, shin);
                    float top = OfficeFinish.At(pin + prior) - prior.y;
                    support = pressed;
                    for (int i = 0; i < sole.Length; i++)
                    {
                        if (sole[i].Height(row, diff) > .030f - top) continue;
                        var q = sole[i].At(shoe, shin);
                        float ground = OfficeFinish.At(pin + q) - q.y;
                        if (ground <= top) continue;
                        top = ground;
                        support = i;
                    }
                    y = top + height + .0004f;
                }
                loaded = height < .00132f;
                if (loaded) lastPin = place = pin;
                pressed = support;
                lastShin = shin;
                lastShoe = shoe;
                var undo = Yaw(-visualYaw);
                thigh.rotation = femur * undo * bindHigh;
                calf.rotation = shin * undo * bindLow;
                foot.rotation = shoe * undo * bindFlat;
            }

            internal void Swing(Vector3 axis, Vector3 forward, float delta, float effort, float rush, float style)
            {
                float arc = sign * delta * style;
                arm.rotation = Quaternion.AngleAxis(27f * arc, axis)
                    * Quaternion.AngleAxis(-sign * 6f * effort, forward) * arm.rotation;
                elbow.rotation = Quaternion.AngleAxis(-8f * effort - 19f * rush + 13f * arc, axis) * elbow.rotation;
                hand.rotation = Quaternion.AngleAxis(-6f * arc, axis) * hand.rotation;
            }
        }

        // Bind-space extreme points under the heel, tread, and toe box.
        // Each displacement includes the fraction weighted to the lower leg.
        internal readonly struct Sample
        {
            internal readonly Vector3 point;
            readonly float shinWeight;
            internal float Height(Vector3 row, Vector3 diff) =>
                Vector3.Dot(row, point) + shinWeight * Vector3.Dot(diff, point);

            internal Sample(Vector3 p, float w)
            {
                point = p;
                shinWeight = w;
            }

            internal Vector3 At(Quaternion shoe, Quaternion shin) =>
                Vector3.LerpUnclamped(shoe * point, shin * point, shinWeight);
        }

        // Laptop work uses the actual desk, not a pair of targets attached to
        // the eyes. Navigation accepts a 20 cm arrival radius. Finish the last
        // fraction of a stride with the feet, then lean in from the pelvis.
        sealed class Keyboard
        {
            readonly Transform hips, spine, chest, head;
            readonly Typist left, right;
            readonly TypingFingers fingers;
            Vector3 offset, seat;
            Quaternion frame;
            float approach, phrase, release;
            float follow;
            Quaternion look;
            bool sampled;

            internal float Lean { get; private set; }

            internal Keyboard(Transform[] bones, OfficeStride body, TypingFingers fingers)
            {
                this.fingers = fingers;
                hips = body.hips;
                spine = body.back;
                chest = body.chest;
                head = body.head;
                left = new Typist(-1, bones);
                right = new Typist(1, bones);
            }

            internal void Reset()
            {
                fingers?.Rest();
                offset = Vector3.zero;
                approach = Lean = phrase = release = follow = 0f;
                sampled = false;
            }

            internal Vector3 Align(Vector3 origin, OfficeStop? station, float facing, float dt)
            {
                var wanted = Vector3.zero;
                bool atDesk = station.HasValue;
                if (station is OfficeStop desk)
                {
                    seat = new Vector3(desk.Position.X, 0, desk.Position.Z);
                    var look = new Vector3(desk.LookAt.X, 0, desk.LookAt.Z);
                    frame = Quaternion.LookRotation(look - seat);
                    wanted = Vector3.ClampMagnitude(seat - origin, .201f);
                }
                offset = Vector3.MoveTowards(offset, wanted, .63f * dt);
                bool square = atDesk && (offset - wanted).sqrMagnitude < .04f * .04f
                    && Mathf.Abs(Mathf.DeltaAngle(facing, frame.eulerAngles.y)) < 14f;
                approach = Mathf.MoveTowards(approach, square ? 1f : 0f, dt / (square ? .77f : .52f));
                Lean = Ease(.027f, .86f, approach);
                // Keep the last gaze and row while the hands leave the keys.
                // Restarting the typing clip here snapped the gaze down and
                // dragged a still-loaded finger sideways across a key.
                if (approach <= .01f)
                {
                    fingers?.Rest();
                    phrase = release = 0f;
                }
                else
                {
                    release = Mathf.MoveTowards(release, square ? 0f : .52f, dt);
                    if (release > 0f) fingers?.Lift(dt);
                    else if (approach > .96f) phrase += dt;
                }
                return origin + offset;
            }

            internal float Face(float direction) => Lean > 0f ? Mathf.LerpAngle(direction, frame.eulerAngles.y, Lean) : direction;

            internal void FollowThrough(float dt)
            {
                if (release > 0f && Lean > 0f) follow = .43f;
                else follow = Mathf.Max(0f, follow - dt);
                bool trailing = sampled && follow > 0f;
                if (trailing)
                {
                    float speed = Mathf.Lerp(388f, 346f, Ease(0f, .29f, follow));
                    head.rotation = Quaternion.RotateTowards(look, head.rotation, speed * dt);
                }
                look = head.rotation;
                left.Coast(sampled && (trailing || approach <= 0f), dt);
                right.Coast(sampled && (trailing || approach <= 0f), dt);
                sampled = true;
            }

            internal void Bend()
            {
                if (Lean <= 0f) return;
                // Weight goes through the heels; the hips flex more than the neck.
                var contact = seat + Vector3.up * .8544f;
                contact = hips.position + Vector3.ClampMagnitude(contact - hips.position, .103f);
                hips.position = Vector3.Lerp(hips.position, contact, Lean);
                hips.rotation = Quaternion.Slerp(hips.rotation, frame * Quaternion.Euler(38f, 0, 0), Lean);
            }

            internal void Reach()
            {
                if (Lean <= 0f) return;
                float cycle = Mathf.Repeat(phrase, 4.93f);
                float read = Ease(2.93f, 3.47f, cycle) * (1f - Ease(4.12f, 4.89f, cycle));
                float line = Ease(.31f, 2.45f, cycle) * (1f - Ease(3.2f, 4.89f, cycle));
                spine.rotation = Quaternion.Slerp(spine.rotation, frame * Quaternion.Euler(44f, 0, 0), Lean);
                chest.rotation = Quaternion.Slerp(chest.rotation, frame * Quaternion.Euler(48.5f - read, 0, 0), Lean);
                float gaze = Lean * (1f - Ease(.017f, .40f, release));
                head.rotation = Quaternion.Slerp(head.rotation,
                    frame * Quaternion.Euler(39f - 19f * read, (2f * line - 1f) * 4f, -1.5f * read), gaze);
                float reach = Ease(.012f, .973f, approach);
                float keyDown = 1f - Ease(0f, .099f, release);
                // Clear the rim before the turning shoulder reaches full
                // extension. Leave the hands behind the shoulders on exit.
                var contact = seat;
                if (release > 0f)
                {
                    float exit = Ease(.014f, .35f, release);
                    contact += Plane(hips.position - seat) * (.97f * Ease(.018f, .093f, release));
                    reach *= 1f - .25f * exit;
                }
                if (reach <= 0f) return;
                left.Type(contact, frame, reach, cycle, read, keyDown, fingers);
                right.Type(contact, frame, reach, cycle, read, keyDown, fingers);
            }

            sealed class Typist
            {
                readonly int side;
                readonly Transform shoulder, elbow, wrist;
                readonly Quaternion bind, lowerRest, handRest;
                readonly float upper, lower;
                readonly Vector3 sample;
                readonly float handWeight;
                Vector3 prior;

                internal void Coast(bool trailing, float dt)
                {
                    if (!wrist || !shoulder) return;
                    if (trailing)
                    {
                        // Swing the already solved arm around its shoulder.
                        // Preserve the elbow and both segment lengths even
                        // when the body takes off in the opposite direction.
                        var next = Vector3.MoveTowards(prior, wrist.position, 4.65f * dt);
                        var arm = wrist.position - shoulder.position;
                        var goal = next - shoulder.position;
                        if (arm.sqrMagnitude > .01f && goal.sqrMagnitude > .01f)
                            shoulder.rotation = Quaternion.FromToRotation(arm, goal) * shoulder.rotation;
                    }
                    prior = wrist.position;
                }
                static Quaternion Basis(Vector3 along, Vector3 across) =>
                    Quaternion.LookRotation(Vector3.Cross(across, along), along);

                internal Typist(int side, Transform[] bones)
                {
                    this.side = side;
                    string key = side < 0 ? "Left" : "Right";
                    Transform Get(string bone) => System.Array.Find(bones, t => t.name == key + bone);
                    shoulder = Get("UpperArm");
                    elbow = Get("LowerArm");
                    wrist = Get("Hand");
                    if (!shoulder || !elbow || !wrist) return;
                    upper = Vector3.Distance(shoulder.position, elbow.position);
                    lower = Vector3.Distance(elbow.position, wrist.position);
                    // Axis of this rig's radius and ulna in mesh space.
                    lowerRest = Quaternion.AngleAxis(-side * 161.91269f, Vector3.forward);
                    handRest = Quaternion.AngleAxis(-side * 165.03886f, Vector3.forward);
                    bind = Quaternion.Inverse(Basis(lowerRest * Vector3.up, side * Vector3.right));
                    sample = (side < 0 ? new Vector3(-.3763584f, .7678894f, .1119434f)
                        : new Vector3(.3764505f, .7724864f, .1141093f)) - new Vector3(side * .3960417f, .8428f, 0f);
                    handWeight = side < 0 ? .4882877f : .4641231f;
                }

                // Three short clusters, a little correction, then the eyes
                // return to the screen. Offset the hands and the choice of key.
                static readonly float[][] Notes =
                {
                    new[] { .12f, .52f, 1.26f, 1.55f, 2.67f },
                    new[] { .79f, 1.83f, 2.35f },
                    new[] { .26f, .91f, 1.67f, 2.18f, 2.85f },
                    new[] { .40f, 1.39f, 2.51f }
                };

                static float Stroke(float beat, int sequence)
                {
                    foreach (float note in Notes[sequence])
                    {
                        float t = beat - note;
                        if (t > -.095f && t < .13f)
                            return Ease(-.095f, -.012f, t) * (1f - Ease(.028f, .13f, t));
                    }
                    return 0f;
                }

                internal void Type(Vector3 seat, Quaternion frame, float amount, float cycle, float read, float keyDown, TypingFingers fingers)
                {
                    if (!shoulder || !elbow || !wrist || upper < .01f || lower < .01f) return;
                    float index = keyDown * Stroke(cycle, side < 0 ? 0 : 2);
                    float middleTap = keyDown * Stroke(cycle, side < 0 ? 1 : 3);
                    float pulse = Mathf.Max(index, middleTap);
                    float row = side < 0 ? Ease(.91f, 1.16f, cycle) - Ease(1.97f, 2.26f, cycle)
                        : Ease(.58f, .81f, cycle) - Ease(1.79f, 2.08f, cycle);
                    float across = .179f - .0235f * row;
                    var aim = new Vector3(side * across, side < 0 ? .85f : .846f,
                        .7565f + .007f * middleTap + .001f * row);
                    float plane = .79765f - .00235f * pulse + .008f * read + .032f * (1f - keyDown);
                    var start = Quaternion.Inverse(frame) * (shoulder.position - seat);
                    Vector3 middle = default;
                    Quaternion forearm = Quaternion.identity;
                    var palm = Quaternion.Euler(52f, 0f, 0f) * Basis(Vector3.forward, Vector3.up) * bind;
                    palm = Quaternion.AngleAxis(-side * 6f, Vector3.forward) * palm;
                    for (int pass = 0; pass < 4; pass++)
                    {
                        var axis = aim - start;
                        float length = Mathf.Clamp(axis.magnitude, .06f, upper + lower - .001f);
                        axis.Normalize();
                        float reach = (upper * upper - lower * lower + length * length) / (2f * length);
                        var bend = Vector3.ProjectOnPlane(new Vector3(.08f * side, -1, 0), axis).normalized;
                        middle = start + axis * reach + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - reach * reach));
                        var radius = (start + axis * length - middle).normalized;
                        forearm = Quaternion.AngleAxis(-7f * side, radius) * Basis(radius, Vector3.up) * bind;
                        // The finger pad is influenced by both the forearm and
                        // the palm. Lock the pad to the key, not the wrist.
                        aim.y = plane - Mathf.Lerp((forearm * sample).y, (palm * sample).y, handWeight);
                    }
                    var turn = Quaternion.FromToRotation(elbow.position - shoulder.position, frame * (middle - start));
                    shoulder.rotation = Quaternion.Slerp(shoulder.rotation, turn * shoulder.rotation, amount);
                    elbow.rotation = Quaternion.Slerp(elbow.rotation, frame * forearm * lowerRest, amount);
                    wrist.rotation = Quaternion.Slerp(wrist.rotation, frame * palm * handRest, amount);
                    // Clear the front edge with the fingertips before coming
                    // down on the keys. Retract along the same arc.
                    float lift = Ease(.08f, .51f, amount) * (1f - Ease(.69f, 1f, amount));
                    lift = Mathf.Max(lift, Mathf.Min(Ease(.08f, .51f, amount), 3f * (1f - amount)));
                    elbow.rotation = Quaternion.AngleAxis(-35f * lift, frame * Vector3.right) * elbow.rotation;
                    if (keyDown >= 1f) fingers?.Press(side, index * amount, middleTap * amount);
                }
            }
        }

        // Read the two actual soles once. A tiny set of heel and toe markers
        // is not enough on the boundary of the kitchen tile or a raised rug.
        internal static SkinnedMeshRenderer Largest(SkinnedMeshRenderer[] pieces)
        {
            SkinnedMeshRenderer body = null;
            foreach (var piece in pieces)
            {
                if (!piece.sharedMesh || !piece.sharedMesh.isReadable) continue;
                if (!body || piece.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = piece;
            }
            return body;
        }

        internal static (Sample[] left, Sample[] right) Treads(Transform root, SkinnedMeshRenderer body,
            Vector3[] positions, BoneWeight[] weights)
        {
            var joints = body.bones;
            var bind = body.sharedMesh.bindposes;
            if (weights.Length != positions.Length || joints.Length != bind.Length) return default;
            float scale = root.lossyScale.y;
            int Joint(string name) => System.Array.FindIndex(joints, t => t && t.name == name);
            Sample[] Read(string side, int sign)
            {
                int foot = Joint(side + "Foot");
                int shin = Joint(side + "LowerLeg");
                if (foot < 0 || shin < 0) return null;
                var rest = bind[foot].inverse.MultiplyPoint3x4(Vector3.zero);
                var tread = new System.Collections.Generic.List<Sample>(2048);
                float low = float.MaxValue;
                int first = 0;
                for (int i = 0; i < positions.Length; i++)
                {
                    var v = positions[i];
                    if (v.x * sign < 0f || v.y > .086f) continue;
                    if (v.y < low)
                    {
                        low = v.y;
                        first = tread.Count;
                    }
                    var w = weights[i];
                    float strength = w.boneIndex0 == shin ? w.weight0 : w.boneIndex1 == shin ? w.weight1
                        : w.boneIndex2 == shin ? w.weight2 : w.boneIndex3 == shin ? w.weight3 : 0f;
                    tread.Add(new Sample((v - rest) * scale, strength));
                }
                if (tread.Count == 0) return null;
                var result = tread.ToArray();
                (result[0], result[first]) = (result[first], result[0]);
                return result;
            }
            return (Read("Left", -1), Read("Right", 1));
        }
    }
}
