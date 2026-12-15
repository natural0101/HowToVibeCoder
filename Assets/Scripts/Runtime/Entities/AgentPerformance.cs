using System;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // One visual owner for the imported agent. The lift, camera and game body
    // keep their original tracks. The rig's two legs are NOT mirror images.
    internal sealed class AgentPerformance
    {
        const int Hip = 5, Back = 6, Neck = 57, Head = 58;
        const int Left = 59, Right = 64, SleeveL = 9, SleeveR = 33;
        readonly Transform[] bones;
        readonly Quaternion[] bind;
        readonly Pose[] home, frozen;
        readonly Transform root;
        readonly float factor;
        Vector3[] treadL, treadR;
        bool valid, preview;

        internal static AgentPerformance Bind(GameObject model, Transform actor,
            System.Collections.Generic.List<(Transform foot, Vector3[] points)> supports)
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh) continue;
                var rig = skin.bones;
                if (rig.Length != 71 || Array.Exists(rig, t => !t) ||
                    rig[Hip].name != "pelvis" || rig[Head].name != "Head" ||
                    rig[SleeveL + 3].name != "hand_l" || rig[SleeveR + 3].name != "hand_r" ||
                    rig[Left + 2].name != "foot_l" || rig[Right + 2].name != "foot_r") continue;
                var matrices = skin.sharedMesh.bindposes;
                if (matrices.Length != rig.Length) continue;
                var pose = new AgentPerformance(rig, matrices, actor, skin.transform.lossyScale.y);
                foreach (var support in supports)
                {
                    if (rig[Left+2] == support.foot) pose.treadL = support.points;
                    if (rig[Right+2] == support.foot) pose.treadR = support.points;
                }
                return pose;
            }
            return null;
        }

        AgentPerformance(Transform[] rig, Matrix4x4[] matrices, Transform actor, float size)
        {
            bones = rig;
            root = actor;
            factor = size;
            bind = new Quaternion[rig.Length];
            home = new Pose[rig.Length];
            frozen = new Pose[rig.Length];
            for (int i = 0; i < rig.Length; ++i) bind[i] = matrices[i].inverse.rotation;
            Save(home);
        }

        internal void Capture(Action<Transform> capture)
        {
            preview = true;
            foreach (var joint in bones) capture(joint);
        }

        void Save(Pose[] pose)
        {
            for (int i = 0; i < bones.Length; ++i)
                pose[i] = new Pose(bones[i].localPosition, bones[i].localRotation);
        }

        void Load(Pose[] pose)
        {
            for (int i = 0; i < bones.Length; ++i)
                bones[i].SetLocalPositionAndRotation(pose[i].position, pose[i].rotation);
        }

        internal void Reset()
        {
            valid = preview = travelling = airborne = dashing = stopping = false;
            sprint = recovery = 0f;
            speedWeight = phase = impact = brace = shock = thrust = breath = armBeat = 0f;
        }

        internal void EndPreview() => preview = false;

        // A paused or off-screen sample of a Legacy clip must not release a foot.
        internal void Hold()
        {
            if (valid && !preview) Load(frozen);
        }

        static float Ease(float a, float b, float t)
        {
            t = Mathf.InverseLerp(a, b, t);
            return t * t * (3f - 2f * t);
        }
        static float Beat(float a, float b, float c, float t) => Ease(a,b,t) * (1f - Ease(b,c,t));
        static float Arch(float p) => 4f * p * (1f - p);
        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
        static Quaternion Yaw(float angle) => Quaternion.AngleAxis(angle, Vector3.up);

        // Physical top of the runner, badge and threshold, not the slab collider
        // below them. Include the overhang of the broad rigid metal shoes.
        static float Floor(Vector3 p, Quaternion yaw)
        {
            float x = Mathf.Abs(p.x), z = -p.z;
            Vector3 axis = yaw * Vector3.forward;
            float dz = Mathf.Abs(axis.z) * .179f + Mathf.Abs(axis.x) * .10f;
            float dx = Mathf.Abs(axis.x) * .179f + Mathf.Abs(axis.z) * .10f;
            float a = z - dz, b = z + dz;
            if (x <= 2.4f + dx && a <= 24.5f && b >= 12.2f) return .025f;
            if (x > 1.5f) return 0f;
            if (a <= 9.278f && b >= 9.254f) return .020f;
            if (a <= 9.254f && b >= 8.668f) return .018f;
            if (a <= 8.535f && b >= 8.36f) return .016f;
            if (a <= 7.218f && b >= 7.182f) return .02276f;
            if (a <= 7.05f && b >= 6.4f) return .02028f;
            if (a <= 7.22f && b >= 7.05f) return .0178f;
            if (a <= 7.52f && b >= 7.22f) return .01532f;
            if (a <= 8.116f && b >= 7.764f) return .013f;
            if (a <= 8.36f && b >= 7.52f) return .0105f;
            return (z - 10.84f) * (z - 10.84f) + x * x < 2.12f ? .00081f : 0f;
        }

        // The bevel on the toe extends another 67 mm beyond the level
        // tread. At an edge, find the actual limiting vertex rather than
        // choosing between burying the toe and floating the entire shoe.
        Vector3 Support(Boot boot, bool left)
        {
            Vector3 ankle = boot.Ankle(left);
            Vector3[] points = left ? treadL : treadR;
            float x = Mathf.Abs(ankle.x), z = -ankle.z;
            if (points == null || points.Length == 0 || boot.point.y > .070f ||
                x > 2.74f || z < 11.86f || z > 24.84f ||
                (z > 12.54f && z < 24.16f && x < 2.06f)) return ankle;

            var rotation = boot.facing * Quaternion.Euler(boot.toe,0f,0f) * bind[(left ? Left : Right)+2];
            var m = Matrix4x4.TRS(ankle,rotation,Vector3.one*factor);
            float required = float.NegativeInfinity;
            foreach (var p in points)
            {
                var t = m.MultiplyPoint3x4(p);
                float y = Mathf.Abs(t.x) <= 2.4f && t.z <= -12.2f && t.z >= -24.5f ? .025f :
                    (t.z+10.84f)*(t.z+10.84f)+t.x*t.x <= 1.275f*1.275f ? .00081f : 0f;
                required = Mathf.Max(required,y + .00045f - t.y);
            }
            float free = boot.point.y - Floor(boot.point,boot.facing) - .00045f;
            // Preserve lift over the lip rather than clamping a moving sole
            // against it. Only a level, planted shoe can settle onto the bevel.
            if (Mathf.Abs(boot.toe) < .001f && Mathf.Abs(free) < .00004f)
                ankle.y += required;
            else
                ankle.y += Mathf.Max(0f, required + Mathf.Min(.028f, Mathf.Abs(boot.toe)*.0032f));
            return ankle;
        }

        struct Boot
        {
            public Vector3 point;
            public Quaternion facing;
            public float toe;

            public Boot(Vector3 pos, Quaternion rotation)
            {
                facing = rotation;
                point = pos;
                point.y = Floor(pos, rotation) + .00045f;
                toe = 0f;
            }

            public Vector3 Ankle(bool left)
            {
                float height = left ? .15999f : .16551f;
                Vector3 sole = new Vector3(0f,height,0f);
                // Roll around the heel on approach, around the toe on departure.
                Vector3 pivot = new Vector3(0,0,toe > 0f ? .179f : -.162f);
                return point + facing * (pivot + Quaternion.Euler(toe,0,0) * (sole - pivot));
            }

            public static Boot Swing(Boot from, Boot to, float t, float clearance)
            {
                float along = Ease(.055f, .928f, t);
                float rise = Beat(0f, .43f, 1f, t);
                return new Boot {
                    point = Vector3.Lerp(from.point, to.point, along) + Vector3.up * (clearance * rise),
                    facing = Quaternion.Slerp(from.facing, to.facing, along),
                    toe = Mathf.Lerp(from.toe,to.toe,along) + 18f * Beat(.033f,.26f,.57f,t) - 9f * Beat(.50f,.79f,.935f,t)
                };
            }
        }

        // All angles are relative to the mesh bind frame, not arbitrary local
        // Euler conventions on the GLB joints. In particular foot->ball is oblique.
        void Set(int i, Quaternion attitude) => bones[i].rotation = attitude * bind[i];
        float Length(int i) => bones[i].localPosition.magnitude * factor;

        float HipLimit(int first, Vector3 ankle)
        {
            float reach = Length(first+1) + Length(first+2) - .014f;
            float offset = Flat(bones[first].position - ankle).sqrMagnitude;
            return ankle.y + Mathf.Sqrt(Mathf.Max(.12f,reach * reach - offset)) - bones[first].position.y;
        }

        void Leg(int first, Boot step, Vector3 ankle, Quaternion frame)
        {
            var hip = bones[first];
            var shin = bones[first+1];
            var shoe = bones[first+2];
            float side = first == Left ? -1f : 1f;
            var pole = frame * Yaw(side * 11f);
            var axis = ankle - hip.position;
            float d = Mathf.Max(.001f,axis.magnitude);
            axis /= d;
            float a = Length(first+1), b = Length(first+2);
            float along = (a*a - b*b + d*d) / (2f*d);
            float flex = Mathf.Sqrt(Mathf.Max(0f,a*a - along*along));
            var ahead = Vector3.ProjectOnPlane(pole * Vector3.forward, axis).normalized;
            var knee = hip.position + axis * along + ahead * flex;
            Set(first,pole);
            hip.rotation = Quaternion.FromToRotation(shin.position - hip.position, knee - hip.position) * hip.rotation;
            Set(first+1,pole);
            shin.rotation = Quaternion.FromToRotation(shoe.position - shin.position, ankle - shin.position) * shin.rotation;
            Set(first+2,step.facing * Quaternion.Euler(step.toe,0f,0f));
            Set(first+3,step.facing * Quaternion.Euler(step.toe,0f,0f));
        }

        struct Stance
        {
            public float sway, advance, height, bank, turn, lean, glance, nod, roll;
            public float swing, reach, lift, release, curl, guard, tuck, spread, droop;
        }

        void PoseBody(Boot l, Boot r, Stance s)
        {
            Load(home);
            var frame = root.rotation;
            var pelvis = bones[Hip];
            Set(Hip,frame * Quaternion.Euler(-5f, -23f + s.bank, s.roll));
            var middle = (bones[Left].position + bones[Right].position) * .5f;
            var at = Flat(root.position) + frame * new Vector3(s.sway, s.height, s.advance - .16f);
            pelvis.position += at - middle;
            var a = Support(l,true);
            var b = Support(r,false);
            // A trailing foot near full extension may still be loaded for
            // one frame as the torso changes heading. Transfer the weight
            // toward that ankle before allowing any vertical compression.
            Vector3 Balance(int first, Vector3 ankle)
            {
                var off = Flat(ankle - bones[first].position);
                float y = bones[first].position.y - ankle.y;
                float reach = Length(first+1) + Length(first+2) - .031f;
                float radius = Mathf.Sqrt(Mathf.Max(.12f,reach*reach - y*y));
                return off - Vector3.ClampMagnitude(off,radius);
            }
            pelvis.position += Vector3.ClampMagnitude(Balance(Left,a) + Balance(Right,b),.157f);
            float limit = Mathf.Min(HipLimit(Left,a),HipLimit(Right,b));
            if (limit < 0f) pelvis.position += Vector3.up * limit;
            Leg(Left,l,a,frame);
            Leg(Right,r,b,frame);

            Set(Back,frame * Quaternion.Euler(-4f + s.lean * .23f,-13f + s.turn * .26f,s.roll * .65f));
            Set(Back+1,frame * Quaternion.Euler(5f + s.lean * .65f,s.turn * .68f,-s.roll * .25f));
            var chest = frame * Quaternion.Euler(15f + s.lean,9f + s.turn,-s.roll);
            Set(Back+2,chest);
            Set(Neck,frame * Quaternion.Euler(5f + .3f*s.lean + .55f*s.nod,6f + .4f*s.turn + .5f*s.glance,-s.roll*.55f));
            Set(Head,frame * Quaternion.Euler(13f + s.nod,s.glance,-2f - s.roll*.25f));
            Arm(SleeveL,frame,chest,s);
            Arm(SleeveR,frame,chest,s);
            if (!preview)
            {
                Save(frozen);
                valid = true;
            }
        }

        void Arm(int i, Quaternion frame, Quaternion chest, Stance s)
        {
            bool left = i == SleeveL;
            float side = left ? -1f : 1f;
            float reach = left ? s.reach : 0f;
            float counter = left ? 0f : s.reach;
            float guard = s.guard * (left ? 1f : .5f);
            float swing = -side * s.swing;
            Set(i,chest * Quaternion.Euler(-3f - reach * 6f, -side * (8f + 18f*reach), -side*(4f + 5f*s.spread)));

            float upper = -11f + swing + 19f*guard - 22f*counter + 10f*s.tuck + 48f*s.spread - 13f*s.droop;
            float lower = 17f + .81f*swing + 57f*guard - 24f*counter + 24f*s.tuck + 68f*s.spread - 11f*s.droop;
            float outAngle = 22f + 18f*counter + 5f*s.tuck + 18f*s.spread;
            float bend = 9f - 22f*guard + 8f*counter;
            upper = Mathf.Lerp(upper,59f + 26f*s.lift + 18f*s.release,reach);
            lower = Mathf.Lerp(lower,103f + 25f*s.lift + 8f*s.release,reach);
            outAngle = Mathf.Lerp(outAngle,-8f - 6f*s.lift - 15f*s.release,reach);
            bend = Mathf.Lerp(bend,-38f - 5f*s.lift - 6f*s.release,reach);

            Quaternion Aim(int index, float pitch, float lateral)
            {
                float x = lateral*Mathf.Deg2Rad;
                float y = pitch*Mathf.Deg2Rad;
                var want = new Vector3(side*Mathf.Sin(x),-Mathf.Cos(x)*Mathf.Cos(y),Mathf.Cos(x)*Mathf.Sin(y));
                var original = bind[index] * bones[index+1].localPosition;
                var orientation = frame * Quaternion.FromToRotation(original, want);
                Set(index,orientation);
                return orientation;
            }
            Aim(i+1,upper,outAngle);
            var fore = Aim(i+2,lower,bend);
            Set(i+3,fore * Quaternion.Euler(-5f - 6f*reach, -side*(3f + 15f*guard), side*(8f - 21f*reach)));
            // Uncoil the fingers before the wrist comes forward. Close from
            // little finger to index, with the opposed thumb following last.
            float open = left ? s.curl : .16f * s.spread;
            for (int digit=0; digit<5; ++digit)
            {
                int start = i+4 + digit*4;
                bool thumb = digit == 4;
                float amount = Mathf.Clamp01(open * (thumb ? 1.25f : 1.06f - digit*.063f));
                for (int j=0; j<3; ++j)
                {
                    float unbend = thumb ? (j == 0 ? 9f : j == 1 ? 17f : 49f) : (j == 0 ? 43f : j == 1 ? 57f : 51f);
                    bones[start+j].localRotation = home[start+j].rotation * Quaternion.Euler(-amount*unbend,0f,0f);
                }
            }
        }

        // Split the 2.05 m exit into three load transfers. Subsequent beats
        // land at the existing footfall cues. Evaluate by absolute cue time so
        // skipping, scrubbing and repeated evaluation cannot advance a step.
        Boot Mark(bool left, float distance, float width)
        {
            float side = left ? -1f : 1f;
            return new Boot(new Vector3(-side*width,0,-distance),Yaw(180f + side*8f));
        }

        internal void Intro(bool repair, float r, float u, bool isPreview)
        {
            preview = isPreview;
            if (repair) u = 0f;
            float wake = repair ? Ease(.77f,.95f,r) : 1f;
            float coil = repair ? Ease(.88f,1f,r) : 1f-Ease(0f,.017f,u);
            var l = Mark(true,7.345f,.238f);
            var b = Mark(false,6.735f,.242f);
            float load = 0f, beat = 0f, rise = 0f, bank = 0f;
            void Transfer(ref Boot boot, bool onLeft, float from, float to, float dest, float width)
            {
                if (u <= from) return;
                Boot end = Mark(onLeft,dest,width);
                if (u >= to) { boot = end; return; }
                float t = Mathf.InverseLerp(from,to,u);
                float turn = onLeft ? -1f : 1f;
                bool fast = to <= .068f;
                boot = Boot.Swing(boot,end,t,fast ? .110f : .158f);
                load = -turn * Beat(0f,.43f,1f,t);
                bank = turn * (Ease(0f,1f,t)*2f - 1f);
                beat = turn * Mathf.SmoothStep(-1f,1f,t) * (fast ? Ease(0f,.017f,u)*(1f - Ease(.054f,.068f,u)) : .68f*Arch(t));
                rise = Beat(.02f,.51f,1f,t);
            }
            Transfer(ref b,false,0f,.02631f,8.010f,.206f);
            Transfer(ref l,true,.02631f,.04169f,8.710f,.208f);
            Transfer(ref b,false,.04169f,.068f,9.412f,.236f);
            Transfer(ref l,true,.28f,.39f,10.280f,.223f);
            Transfer(ref b,false,.54f,.65f,11.226f,.230f);
            Transfer(ref l,true,.67f,.78f,11.94f,.246f);
            float weight = Ease(0f,.006f,u) * (1f - Ease(.056f,.068f,u)) +
                Beat(.28f,.341f,.39f,u)+Beat(.54f,.603f,.65f,u)+Beat(.67f,.731f,.78f,u);
            float hit = Beat(.063f,.074f,.103f,u) + Beat(.382f,.397f,.431f,u) +
                        Beat(.641f,.656f,.669f,u) + Beat(.771f,.788f,.826f,u);
            float take = Ease(.029f,.065f,u) - Ease(.198f,.263f,u);
            float lift = Ease(.065f,.109f,u) - Ease(.18f,.226f,u);
            float wind = Beat(.15f,.182f,.195f,u);
            float cast = Beat(.182f,.198f,.252f,u);
            float track = Beat(.235f,.35f,.48f,u) + Beat(.60f,.734f,.87f,u);
            float order = Beat(.46f,.582f,.696f,u);
            float ready = Ease(.80f,.946f,u);
            float time = repair ? 2.3f * (r-1f) : u * BossIntroCutsceneController.IntroPhaseDuration;
            float air = Mathf.Sin(2.4f*time);
            float braceWeight = 1f - Ease(.88f,1f,u);
            var s = new Stance {
                sway = .060f*load - .042f*coil + .032f*wind - .036f*cast,
                advance = -.052f*coil + .050f*take + .045f*cast - .052f*wind,
                height = Mathf.Min(l.point.y,b.point.y) + 1.218f + .032f*rise -
                    .093f*(1f-wake) - .048f*coil - .078f*hit + .034f*lift - .074f*wind +
                    .004f*air*braceWeight,
                roll = -load*3.1f + 4f*wind - 2f*take + .6f*air*braceWeight,
                bank = -7f*bank*weight - 7f*wind + 6f*cast,
                turn = 10f*beat + 9f*take - 16f*wind + 23f*cast - 7f*order + 3f*track,
                lean = 14f*(1f-wake) + 10f*coil + 6f*weight + 5f*hit + 5f*take -
                       9f*lift - 6f*wind + 14f*cast - 4f*order + 1.4f*air*braceWeight,
                glance = 4f*take - 8f*wind + 10f*track - 7f*order - 5f*ready,
                nod = 20f*(1f-wake) - 6f*coil + 6f*take - 13f*lift + 4f*hit - 12f*wind +
                      10f*cast + 6f*track - 5f*order + 1.2f*air*braceWeight,
                swing = 17f*beat + 2.3f*air*braceWeight,
                guard = .18f*wake + .32f*order + .57f*ready,
                spread = .23f*order,
                reach = take, lift = lift, release = cast,
                curl = Beat(.029f,.055f,.071f,u) + Beat(.187f,.204f,.276f,u)
            };
            PoseBody(l,b,s);
            if (!preview)
            {
                plantL = l;
                plantR = b;
                last = Flat(root.position);
                course = root.forward;
                travelling = airborne = dashing = stopping = false;
                sprint = recovery = 0f;
                phase = speedWeight = impact = brace = shock = thrust = breath = armBeat = 0f;
                swingLeft = false;
            }
        }

        Boot plantL, plantR, origin, aim, takeL, takeR;
        bool travelling, swingLeft, airborne, dashing, stopping;
        Vector3 last, course;
        float phase, length, plantedLead, speedWeight, impact, brace, shock, thrust, breath, armBeat;
        float sprint, recovery;
        internal void Restore()
        {
            Reset();
            Stand();
            Drive(0f,-1f,0f,false,0f);
        }

        Boot Rest(bool left, float lead, float width)
        {
            float side = left ? -1f : 1f;
            return new Boot(Flat(root.position) + root.rotation * new Vector3(side*width,0,lead-.16f),
                root.rotation * Yaw(side*8f));
        }

        void Stand()
        {
            plantL = Rest(true,.300f,.246f);
            plantR = Rest(false,-.414f,.230f);
            swingLeft = travelling = stopping = airborne = dashing = false;
            last = Flat(root.position);
            phase = sprint = 0f;
            course = root.forward;
        }

        void Walk(Vector3 delta, float dt)
        {
            float distance = delta.magnitude;
            bool moving = distance > .0002f;
            float pace = distance / Mathf.Max(.001f,dt);
            float stride = Mathf.Lerp(.81f,.94f,Ease(2.6f,4.6f,pace));
            var forward = moving ? delta.normalized : root.forward;
            bool redirect = moving && (stopping || Vector3.Dot(course,forward) < .68f);
            if (moving) course = forward;
            if (!travelling || redirect)
            {
                bool midair = travelling;
                var wantedL = Rest(true,.17f,.235f);
                var wantedR = Rest(false,-.17f,.235f);
                float leftCost = (wantedL.point - plantL.point).magnitude;
                float rightCost = (wantedR.point - plantR.point).magnitude;
                bool turn = Quaternion.Angle(wantedL.facing,plantL.facing) > 36f ||
                            Quaternion.Angle(wantedR.facing,plantR.facing) > 36f;
                if (!moving && !turn && Mathf.Max(leftCost,rightCost) < .68f) return;
                if (moving)
                {
                    float lead = Vector3.Dot(plantL.point - plantR.point,delta.normalized);
                    if (!midair)
                    {
                        if (Mathf.Abs(lead) > .09f) swingLeft = lead < 0f;
                        float lateral = Vector3.Dot(forward,root.right);
                        if (Mathf.Abs(lateral) > .59f) swingLeft = lateral < 0f;
                    }
                }
                else swingLeft = leftCost > rightCost;
                origin = swingLeft ? plantL : plantR;
                length = stride;
                plantedLead = swingLeft ? .43f : .39f;
                if (moving)
                {
                    var previous = last - delta - root.forward * .16f;
                    var planted = (swingLeft ? plantR : plantL).point;
                    float front = Vector3.Dot(planted - previous,delta.normalized);
                    length = Mathf.Clamp(front + (swingLeft ? .35f : .30f),.38f,stride);
                    if (redirect && midair)
                    {
                        length = Mathf.Min(length,.49f);
                        plantedLead = .28f;
                    }
                }
                travelling = true;
                phase = 0f;
                stopping = !moving;
                aim = swingLeft ? wantedL : wantedR;
                if (!moving && turn)
                {
                    // Open the arc of a pivot before bringing the other foot
                    // underneath. Never sweep the boot through the support.
                    var other = swingLeft ? plantR : plantL;
                    float side = swingLeft ? -1f : 1f;
                    var lateral = root.right * side;
                    float shortfall = .37f - Vector3.Dot(aim.point - other.point,lateral);
                    if (shortfall > 0) aim = new Boot(aim.point + lateral * Mathf.Min(.16f,shortfall),aim.facing);
                }
            }

            float advance = Mathf.Max(distance / length, dt/(stopping ? .22f : .29f));
            // Include the last fraction of a stride in this landing, rather
            // than adding another full frame of root travel to a planted foot.
            if (phase + advance*1.38f >= 1f) advance = 1f - phase;
            phase = Mathf.Min(1f,phase + advance);
            if (moving)
            {
                // Lead with the next heading when the body pivots. A target
                // directly along an oblique velocity can put both knees on
                // the same side of the pelvis for several frames.
                float side = swingLeft ? -1f : 1f;
                Quaternion turn = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(forward),.68f);
                var center = last - root.forward * .16f;
                var destination = new Boot(center + turn * new Vector3(side*.222f,0f,0f),turn * Yaw(side*8f));
                Vector3 p = destination.point + delta.normalized * (length * (1f-phase) + plantedLead);
                p += root.right * (side * Mathf.Max(0f,.174f - Vector3.Dot(p-center,root.right)*side));
                var target = new Boot(p,destination.facing);
                float follow = 1f - Ease(.62f,.98f,phase);
                if (phase <= advance || stopping || redirect) follow = 1f;
                aim = new Boot(Vector3.Lerp(aim.point,target.point,follow),
                    Quaternion.Slerp(aim.facing,target.facing,follow));
                stopping = false;
            }
            else if (!stopping)
            {
                var target = Rest(swingLeft,swingLeft ? .115f : .07f,.228f);
                float cut = 1f - Ease(.62f,.94f,phase);
                aim = new Boot(Vector3.Lerp(aim.point,target.point,cut),
                    Quaternion.Slerp(aim.facing,target.facing,cut));
                // Replan from the current foot, not the original point on
                // the other side of a stopped body.
                if (cut > .01f)
                {
                    origin = swingLeft ? plantL : plantR;
                    phase = 0f;
                }
                stopping = true;
            }

            var foot = Boot.Swing(origin,aim,phase,stopping ? .050f : .127f);
            if (phase < 1f)
            {
                // Bias the recovery arc outboard, leaving the planted
                // boot and both contact positions exactly where they are.
                float side = swingLeft ? -1f : 1f;
                var fixedFoot = swingLeft ? plantR : plantL;
                float gap = Vector3.Dot(foot.point-fixedFoot.point,root.right)*side;
                if (gap < .369f && phase>.04f && phase<.95f)
                {
                    foot.point += root.right * (side * Mathf.Min(.28f,.369f-gap) * Arch(phase) * (1f-Ease(.82f,.95f,phase)));
                    foot.point.y = Mathf.Max(foot.point.y,Floor(foot.point,foot.facing)+.00045f);
                }
            }
            if (swingLeft) plantL = foot; else plantR = foot;
            if (phase >= 1f)
            {
                travelling = false;
                swingLeft = !swingLeft;
                phase = 0f;
            }
        }

        // At dash velocity a planted walking support would need a leg several
        // metres long. Short contacts alternate with a suspended recovery.
        void Dash(Vector3 delta)
        {
            const float stride = 2.26f;
            if (!dashing)
            {
                dashing = true;
                travelling = false;
                sprint = recovery = 0f;
                takeL = plantL;
                takeR = plantR;
            }
            sprint += delta.magnitude / stride;
            Boot Bound(bool left)
            {
                float step = sprint + (left ? 0f : 1f);
                float t = Mathf.Repeat(step,2f);
                float z, lift, angle;
                if (t <= .36f)
                {
                    z = (.18f - t) * stride;
                    lift = angle = 0f;
                }
                else
                {
                    float f = (t-.36f)/1.64f;
                    // Keep the ground velocity zero through toe-off and
                    // heel strike, even between two samples of the sprint.
                    float swing = Mathf.Lerp(-.60f,.59f,Ease(.17f,.83f,f));
                    z = Mathf.Lerp((.18f-t)*stride,swing,Ease(.032f,.181f,f));
                    z = Mathf.Lerp(z,(2.18f-t)*stride,Ease(.833f,.956f,f));
                    lift = .289f*Beat(0f,.42f,1f,f);
                    angle = 29f*Beat(.04f,.29f,.67f,f) - 13f*Beat(.57f,.83f,.947f,f);
                }
                var foot = Rest(left,0f,.203f);
                foot = new Boot(foot.point + delta.normalized*z,foot.facing);
                foot.point.y += lift;
                foot.toe = angle;
                return foot;
            }
            float depart = Ease(0f,.31f,sprint);
            if (depart < 1f)
            {
                plantL = Boot.Swing(takeL,Bound(true),depart,.018f);
                plantR = Boot.Swing(takeR,Bound(false),depart,.042f);
            }
            else
            {
                plantL = Bound(true);
                plantR = Bound(false);
            }
        }

        internal void Drive(float dt, float leap, float prepare, bool stunned, float ending)
        {
            if (preview) return;
            if (valid && dt <= 0f) { Hold(); return; }
            Vector3 p = Flat(root.position);
            if (!valid || (p-last).sqrMagnitude > 2.56f) Stand();
            Vector3 delta = p-last;
            last = p;
            float speed = delta.magnitude / Mathf.Max(.001f,dt);
            float jump = 0f;
            if (leap >= 0f)
            {
                if (!airborne)
                {
                    takeL = plantL; takeR = plantR;
                    airborne = true; travelling = dashing = false; recovery = 0f;
                }
                jump = Beat(.018f,.44f,.96f,leap);
                float tuck = Ease(0f,.86f,leap);
                plantL = Boot.Swing(takeL,Rest(true,.235f,.252f),tuck,.14f);
                plantR = Boot.Swing(takeR,Rest(false,-.261f,.254f),tuck,.15f);
                plantL.point.y += .105f*jump;
                plantR.point.y += .049f*jump;
            }
            else
            {
                if (airborne)
                {
                    plantL = Rest(true,.235f,.252f);
                    plantR = Rest(false,-.261f,.254f);
                    swingLeft = false;
                    impact = .001f;
                    airborne = false;
                }
                if (speed > 7.5f) Dash(delta);
                else
                {
                    if (dashing)
                    {
                        dashing = false;
                        recovery = .001f;
                        takeL = plantL;
                        takeR = plantR;
                    }
                    if (recovery > 0f)
                    {
                        recovery += dt;
                        float t = Mathf.Clamp01(recovery/.155f);
                        bool leads = Vector3.Dot(takeL.point-takeR.point,root.forward)>0;
                        Boot Brake(Boot start, bool left)
                        {
                            if (start.point.y - Floor(start.point,start.facing) < .001f &&
                                Flat(start.point-p).magnitude < .59f && speed < .1f) return start;
                            var next = Rest(left,left==leads ? .215f : -.21f,.242f);
                            return Boot.Swing(start,next,t,.024f);
                        }
                        plantL = Brake(takeL,true);
                        plantR = Brake(takeR,false);
                        if (t >= 1f) { recovery = 0f; impact = .001f; }
                    }
                    else Walk(delta,dt);
                }
            }

            float h = Mathf.Max(0f,root.position.y - .05f);
            plantL.point.y += h;
            plantR.point.y += h;
            if (impact > 0) impact = impact + dt < .53f ? impact + dt : 0f;
            float settle = Beat(0f,.104f,.525f,impact);
            float loss = Ease(.02f,.55f,ending);
            float bow = Ease(.30f,.78f,ending);
            float drive = Mathf.Clamp01(speed*.34f);
            speedWeight = Mathf.MoveTowards(speedWeight,drive,dt * 6f);
            brace = Mathf.MoveTowards(brace,prepare,dt*4.5f);
            shock = Mathf.MoveTowards(shock,stunned ? 1f : 0f,dt*(stunned ? 7f : 3.2f));
            thrust = Mathf.MoveTowards(thrust,dashing ? 1f : 0f,dt*6.2f);
            breath += dt;
            float air = Mathf.Sin(2.4f*breath);
            float side = swingLeft ? -1f : 1f;
            float wave = travelling ? Arch(phase) * (stopping ? .56f : 1f) : 0f;
            float swing = travelling ? -side * Mathf.Cos(Mathf.PI * phase) : 0f;
            if (dashing) swing = -Mathf.Cos(sprint * Mathf.PI);
            armBeat = Mathf.MoveTowards(armBeat,swing,dt * (dashing ? 20f : 11f));
            float pressure = side*wave;
            float lunge = .55f*speedWeight + .45f*thrust;
            float floor = Mathf.Min(plantL.point.y,plantR.point.y);
            if (dashing || recovery > 0f)
            {
                float ground = Floor(p,root.rotation);
                floor = ground + Mathf.Clamp(floor - ground,0f,.036f);
            }
            var s = new Stance {
                sway = -.039f*pressure - .044f*brace + .037f*shock + .008f*air,
                advance = .012f*lunge - .054f*brace - .038f*settle,
                height = 1.218f + floor + .034f*wave + .008f*air - .136f*brace -
                    .14f*shock - .122f*thrust - .187f*jump - (.207f - .116f*shock)*settle - .267f*loss,
                roll = pressure*3.1f + 2.8f*shock + 7f*loss - 2f*bow - .65f*air,
                bank = -6f*armBeat + 7f*shock,
                turn = 8f*armBeat - 9f*brace - 9f*shock + 8f*loss - 17f*bow,
                lean = 10f*lunge + 14f*brace + 12f*thrust + 19f*shock + 21f*settle +
                       8f*jump + 1.3f*air - 17f*loss + 44f*bow,
                glance = -5f + 2f*air + 7f*shock - 7f*bow,
                nod = -2f*lunge + 8f*settle + 9f*jump + 15f*shock - 16f*loss + 36f*bow + 1f*air,
                swing = 26f*armBeat + 2f*air,
                guard = .75f - .43f*speedWeight - .32f*shock - .59f*loss,
                tuck = brace + settle + .53f*shock,
                spread = jump + .36f*loss - .31f*bow,
                droop = shock + bow, curl = .44f*shock + .36f*bow
            };
            PoseBody(plantL,plantR,s);
            plantL.point.y -= h;
            plantR.point.y -= h;
        }
    }
}
