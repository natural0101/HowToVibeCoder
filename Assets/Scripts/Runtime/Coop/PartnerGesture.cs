using UnityEngine;

namespace HowToVibeCoder.Coop
{
    // A hand signal targets the partner's face or facing direction, not the
    // rolled local X axis of the upper arm. The moving shoulder is the origin.
    internal sealed class PartnerGesture
    {
        private readonly Transform root, head, upper, elbow, hand, hat, glasses;
        private readonly Transform[] digits = new Transform[15];
        private readonly Quaternion[] natural = new Quaternion[15];
        private readonly Quaternion palm, index;
        private readonly float humerus, radius;
        private Quaternion rest;
        private float stress, point, invite;
        private bool overlay;
        public readonly bool Ready;

        internal PartnerGesture(Transform actor, Transform[] joints)
        {
            root = actor;
            Transform Get(string name) => System.Array.Find(joints, t => t.name == name);
            head = Get("Head");
            hat = Get("Socket_Hat");
            glasses = Get("Socket_Eyewear");
            upper = Get("RightUpperArm");
            elbow = Get("RightLowerArm");
            hand = Get("RightHand");
            if (!head || !upper || !elbow || !hand) return;
            int k = 0;
            foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                foreach (string part in new[] { "Proximal", "Intermediate", "Distal" })
                {
                    var joint = Get("Right" + digit + part);
                    if (!joint) return;
                    digits[k] = joint;
                    natural[k++] = joint.localRotation;
                }
            humerus = Vector3.Distance(upper.position, elbow.position);
            radius = Vector3.Distance(elbow.position, hand.position);
            Vector3 across = digits[3].position - digits[12].position;
            Quaternion frame = Quaternion.LookRotation(digits[6].position - hand.position, across);
            palm = Quaternion.Inverse(frame) * hand.rotation;
            frame = Quaternion.LookRotation(digits[3].position - hand.position, across);
            index = Quaternion.Inverse(frame) * hand.rotation;
            Ready = humerus > .15f && radius > .15f;
        }

        public void Clear()
        {
            if (!overlay) return;
            hand.localRotation = rest;
            for (int i = 0; i < digits.Length; ++i) digits[i].localRotation = natural[i];
            overlay = false;
        }

        public void Reset() => stress = point = invite = 0f;

        public void Apply(CoopEmoteKind emote, float dt)
        {
            if (!Ready) return;
            float response = 1f - Mathf.Exp(-14f * dt);
            stress = Mathf.Lerp(stress, emote == CoopEmoteKind.Facepalm ? 1f : 0f, response);
            point = Mathf.Lerp(point, emote == CoopEmoteKind.Point ? 1f : 0f, response);
            invite = Mathf.Lerp(invite, emote == CoopEmoteKind.ComeHere ? 1f : 0f, response);
            float total = stress + point + invite;
            if (total < .001f) return;
            float blend = Mathf.SmoothStep(0f, 1f, total);
            float wave = Mathf.Sin(Time.time * 11f);
            float jab = Mathf.Sin(Time.time * 7.5f);
            // With a brim, sweep across the brow instead of through the
            // crown. Leave room for the front of the frames on the way in.
            bool lenses = glasses && glasses.childCount > 0;
            bool covered = lenses || hat && hat.childCount > 0;
            Vector3 contact = covered
                ? new Vector3(.100f, .023f, lenses ? .179f : .156f)
                : new Vector3(.076f, .039f, .160f);
            contact.z += .065f * (1f - stress);
            Vector3 near = head.TransformPoint(contact);
            Vector3 far = upper.position + root.TransformDirection(new Vector3(-.037f, .007f + .024f * jab, .445f));
            Vector3 call = upper.position + root.TransformDirection(new Vector3(.053f, .048f + .045f * wave, .322f - .029f * wave));
            Vector3 goal = (stress * near + point * far + invite * call) / total;
            var pole = new Vector3(.53f, -1f, .24f);
            Reach(goal, root.TransformDirection(pole), blend);

            rest = hand.localRotation;
            overlay = true;
            Quaternion sweep = covered ? Quaternion.AngleAxis(35f, Vector3.forward) : Quaternion.identity;
            Quaternion toFace = head.rotation * sweep * Quaternion.Euler(25f, -6f, 0f) *
                Quaternion.LookRotation(new Vector3(-.53f, .83f, -.11f), Vector3.right) * palm;
            Quaternion ahead = root.rotation * Quaternion.Euler(-2f * jab, 0f, 0f) * index;
            Quaternion summon = root.rotation * Quaternion.LookRotation(new Vector3(0f, .72f + wave * .38f, 1f), Vector3.right) * palm;
            var signal = Quaternion.Slerp(ahead, summon, invite / Mathf.Max(.0001f, invite + point));
            hand.rotation = Quaternion.Slerp(hand.rotation, Quaternion.Slerp(signal, toFace, stress / total), blend);

            // Point with one straight index; middle, ring and little fingers
            // close incrementally rather than folding all five as one paddle.
            float beckon = invite * (14f + 22f * wave);
            for (int i = 3; i < digits.Length; ++i)
            {
                float curl = i < 6 ? -13f * point : point * (i % 3 == 0 ? 35f : 32f);
                digits[i].localRotation = natural[i] * Quaternion.AngleAxis(curl + beckon - 6f * stress, Vector3.right);
            }
            if (point < .001f) return;
            for (int i = 3; i < 5; ++i)
            {
                Vector3 ray = digits[i + 1].position - digits[i].position;
                var aim = Quaternion.FromToRotation(ray, root.forward);
                digits[i].rotation = Quaternion.Slerp(Quaternion.identity, aim, point) * digits[i].rotation;
            }
        }

        private void Reach(Vector3 goal, Vector3 pole, float blend)
        {
            Quaternion start = upper.localRotation, startForearm = elbow.localRotation;
            Vector3 delta = goal - upper.position;
            float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(humerus - radius) + .002f, humerus + radius - .002f);
            var axis = delta.normalized;
            float along = (humerus * humerus - radius * radius + d * d) / (2f * d);
            Vector3 side = Vector3.ProjectOnPlane(pole, axis).normalized;
            var aim = axis * along + side * Mathf.Sqrt(Mathf.Max(0f, humerus * humerus - along * along));
            upper.rotation = Quaternion.FromToRotation(elbow.position - upper.position, aim) * upper.rotation;
            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, axis * d - aim) * elbow.rotation;
            upper.localRotation = Quaternion.Slerp(start, upper.localRotation, blend);
            elbow.localRotation = Quaternion.Slerp(startForearm, elbow.localRotation, blend);
        }
    }
}
