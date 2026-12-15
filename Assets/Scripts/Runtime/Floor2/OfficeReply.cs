using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // One finite reaction to the call, another to the actual acceptance.
    // These are visual offsets. They never reserve a desk, pay or delay E.
    internal sealed class OfficeReply
    {
        readonly Transform visual, neck, head, back, arm, elbow, hand, tail, tip;
        readonly Transform[] chain;
        readonly Quaternion[] rest;
        readonly bool coach, senior, striker, remote, cat;
        bool applied;
        float heard, answer, direction, turn, delay, inspect, speed, freeHand;
        Vector3 source;
        bool agreed;
        internal float FacingOffset { get; private set; }

        internal OfficeReply(Transform visual, Transform[] bones, Floor2EmployeeRole role)
        {
            this.visual = visual;
            Transform Joint(string key) => System.Array.Find(bones, t => t.name == key);
            coach = role == Floor2EmployeeRole.OfficeManager;
            striker = role == Floor2EmployeeRole.FoosballChampion;
            senior = role == Floor2EmployeeRole.PajamaSenior;
            remote = role == Floor2EmployeeRole.CameraOffRemote;
            cat = role == Floor2EmployeeRole.CatTeamLead;
            var side = striker ? "Left" : "Right";
            head = Joint("Head");
            back = Joint("Spine");
            neck = Joint("Neck");
            arm = Joint(side + "UpperArm");
            elbow = Joint(side + "LowerArm");
            hand = Joint(side + "Hand");
            tail = Joint("Tail");
            tip = Joint("TailTip");
            chain = new[] { back, neck, head, arm, elbow, hand, tail, tip };
            rest = new Quaternion[chain.Length];
            Reset();
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        static float Pulse(float a, float b, float c, float d, float t) =>
            Ease(a, b, t) * (1f - Ease(c, d, t));

        public void Release()
        {
            if (!applied) return;
            applied = false;
            for (int i = 0; i < chain.Length; i++)
                if (chain[i]) chain[i].localRotation = rest[i];
        }

        internal void Reset()
        {
            Release();
            answer = heard = 5f;
            turn = direction = delay = FacingOffset = inspect = speed = freeHand = 0f;
            agreed = false;
        }

        internal void Hear()
        {
            if (heard > 1.1f) heard = 0f;
        }

        internal void Accept(Vector3 at, bool signature)
        {
            answer = 0f;
            agreed = signature;
            source = at;
            var delta = Vector3.ProjectOnPlane(at - visual.position, Vector3.up);
            direction = delta.sqrMagnitude > .001f
                ? Mathf.DeltaAngle(visual.eulerAngles.y, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg) : 0f;
            // People step around with both shoes. The cat keeps his stance
            // and attends with his ears, neck and shoulders instead.
            turn = cat ? 0f : Mathf.Clamp(direction * .92f, -157f, 157f);
            delay = .0041f * Mathf.Abs(turn);
        }

        internal void Tick(float dt)
        {
            heard = Mathf.Min(5f, heard + dt);
            answer = Mathf.Min(5f, answer + dt);
            FacingOffset = turn * Ease(.08f, .34f + delay, answer);
        }

        internal void Pose(Quaternion frame, float dt, float glance, bool free)
        {
            if (!head || !back || !visual) return;
            inspect = Mathf.SmoothDamp(inspect, glance, ref speed, .104f, 184f, dt);
            freeHand = Mathf.MoveTowards(freeHand, free ? 1f : 0f, dt * 5f);
            if (answer >= 3f && heard >= 1.24f && inspect < .03f) return;
            applied = true;
            for (int i = 0; i < chain.Length; i++)
                if (chain[i]) rest[i] = chain[i].localRotation;

            var right = frame * Vector3.right;
            var ahead = frame * Vector3.forward;
            float t = answer - delay;
            float meet = Pulse(.03f, .29f, 1.05f, 1.84f, t);
            float contact = Ease(.04f, .34f, answer) * (1f - Ease(1.05f, 1.94f, t));
            float flash = Pulse(0f, .144f, .20f, .59f, heard) * (1f - contact);
            float listen = Pulse(.18f, .49f, .73f, 1.18f, heard) * (1f - contact);
            float nod = cat ? Pulse(.31f, .52f, .55f, .80f, t) : Pulse(.155f, .39f, .43f, .73f, t);
            float lift = Pulse(.43f, .76f, .80f, 1.08f, t);
            float after = Pulse(.78f, .94f, .96f, 1.18f, t);
            float strength = agreed || cat ? 1f : .58f;
            float yaw = 0f, pitch = 0f;
            if (contact > 0f)
            {
                var ray = source - head.position;
                // Measure what remains after the stride's own anticipation.
                // Keep the chosen side when the viewer is exactly behind.
                float residual = direction - FacingOffset;
                float relative = Mathf.DeltaAngle(head.eulerAngles.y, Mathf.Atan2(ray.x, ray.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(relative) > 140f) relative = Mathf.Sign(residual) * 140f;
                yaw = contact * Mathf.Clamp(relative, -44f, 44f);
                pitch = contact * Mathf.Clamp(-Mathf.Atan2(ray.y, new Vector2(ray.x, ray.z).magnitude) * Mathf.Rad2Deg, cat ? -21f : -28f, 14f);
            }
            float notice = (remote ? -11f : coach ? -6f : -4f) * flash + (striker ? 7f : 4f) * listen;
            float bow = (cat ? 16f : senior ? 8f : 13f) * nod - 3.2f * lift + (remote || striker ? 4.5f : 1f) * after;
            float tilt = (cat ? -10f : striker ? 6f : senior ? -5.2f : -3.4f) * meet + (remote ? 6f : -3.7f) * flash;
            float lean = notice * .36f + strength * (3.8f * nod - 1.7f * lift + .7f * meet);
            back.rotation = Quaternion.AngleAxis(yaw * .29f, Vector3.up) *
                Quaternion.AngleAxis(lean, right) * back.rotation;
            float dip = pitch + notice + strength * bow - lean + inspect * (1f - contact);
            if (neck)
                neck.rotation = Quaternion.AngleAxis(.35f * yaw, Vector3.up) *
                    Quaternion.AngleAxis(.39f * dip, right) * neck.rotation;
            head.rotation = Quaternion.AngleAxis((neck ? .36f : .71f) * yaw, Vector3.up) *
                Quaternion.AngleAxis(tilt, ahead) * Quaternion.AngleAxis(neck ? .61f * dip : dip, right) * head.rotation;
            if (cat && tail)
            {
                float sweep = 18f * Pulse(.07f, .39f, .56f, .96f, t) - 8f * Pulse(.60f, .93f, 1.0f, 1.43f, t);
                tail.rotation = Quaternion.AngleAxis(sweep, Vector3.up) * tail.rotation;
                if (tip) tip.rotation = Quaternion.AngleAxis(13f * lift - 4f * after, Vector3.up) * tip.rotation;
            }
            if (freeHand <= 0f || !arm || !elbow || !hand) return;
            strength *= Ease(0f, 1f, freeHand);
            float wave = Pulse(remote ? .47f : .26f, remote ? .75f : .57f, .89f, 1.39f, t) * strength;
            float fore = Pulse(remote ? .52f : .32f, remote ? .82f : .61f, .95f, 1.29f, t) * strength;
            float palm = Pulse(.44f, .73f, .93f, 1.18f, t) * strength;
            float side = striker ? -1f : 1f;
            arm.rotation = Quaternion.AngleAxis(side * (cat ? 6f : striker ? 13f : senior ? 5f : 7f) * wave, ahead) *
                Quaternion.AngleAxis(-(cat ? 12f : striker ? 27f : remote ? 16f : senior ? 13f : 17f) * wave, right) * arm.rotation;
            elbow.rotation = Quaternion.AngleAxis(-(cat ? 27f : striker ? 79f : remote ? 65f : senior ? 46f : 52f) * fore, right) * elbow.rotation;
            var axis = hand.position - elbow.position;
            if (axis.sqrMagnitude > .001f)
                hand.rotation = Quaternion.AngleAxis(side * (cat ? 8f : remote ? 46f : striker ? 54f : 28f) * palm, axis) *
                    Quaternion.AngleAxis(-(striker ? 14f : 8f) * palm, right) * hand.rotation;
        }
    }
}
