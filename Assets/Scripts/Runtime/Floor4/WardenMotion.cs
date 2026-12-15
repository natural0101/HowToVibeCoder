using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // One procedural layer on top of the imported idle clip. No root motion:
    // contact is derived from the distance already travelled by the encounter.
    internal sealed class WardenMotion
    {
        const float Stride = 1.52f, FallDuration = 1.2f;
        readonly Transform owner, visual, hips;
        readonly SkinnedMeshRenderer body;
        readonly Vector3 rest;
        readonly Quaternion basis;
        readonly Leg left, right;
        float phase, blend, elapsed, takeoff, plantTime;
        Vector3 last, hipRest;
        bool planted, posed;
        Vector3[] support;
        int contacts;

        sealed class Leg
        {
            readonly Transform thigh, shin, foot, arm;
            readonly bool left;
            Quaternion high, low, ankle, shoulder;
            public bool Valid => thigh && shin && foot && arm;

            public Leg(Transform[] bones, string side)
            {
                left = side == "Left";
                foreach (var t in bones)
                {
                    if (t.name == side + "UpperLeg") thigh = t;
                    if (t.name == side + "LowerLeg") shin = t;
                    if (t.name == side + "Foot") foot = t;
                    if (t.name == side + "UpperArm") arm = t;
                }
            }

            public void Step(float cycle, float weight, float dip, Vector3 axis)
            {
                high = thigh.localRotation; low = shin.localRotation;
                ankle = foot.localRotation; shoulder = arm.localRotation;
                var flat = foot.rotation;
                float t = Mathf.Repeat(2 * cycle, 1);
                bool swing = cycle >= .5f;
                float z = (swing ? Mathf.SmoothStep(-1, 1, t) : 1 - 2 * t) * (.25f * Stride) * weight;
                float lift = swing ? Mathf.Sin(t * Mathf.PI) : 0;
                float a = Vector3.Distance(thigh.position, shin.position);
                float b = Vector3.Distance(shin.position, foot.position);
                float h = a + b - dip - .108f * lift * lift * weight;
                // Heel and front rim have different shin/foot skin weights.
                // Solve for ankle height, not just the ankle pivot, at contact.
                float lo = -.005f * weight, hi = .034f * weight;
                for (int i = 0; i < 8; ++i)
                {
                    float liftAtAnkle = (lo + hi) * .5f;
                    float drop = h - liftAtAnkle;
                    float span = Mathf.Sqrt(drop * drop + z * z);
                    float angle = Mathf.Acos(Mathf.Clamp((span * span + b * b - a * a) / (2 * span * b), -1, 1))
                                  - Mathf.Atan2(z, drop);
                    float c = 1 - Mathf.Cos(angle), s = Mathf.Sin(angle);
                    float heel = left ? .6453f * (.192f * c + .2163f * s)
                                      : .00073f + .6527f * (.1913f * c + .2286f * s);
                    float rim = left ? .00221f + .4093f * (.1898f * c - .05434f * s)
                                     : .00390f + .4127f * (.1881f * c - .05487f * s);
                    if (Mathf.Min(heel, rim) + liftAtAnkle < .00045f) lo = liftAtAnkle;
                    else hi = liftAtAnkle;
                }
                h -= hi;
                float length = Mathf.Sqrt(h * h + z * z);
                float line = Mathf.Atan2(z, h);
                float bend = Mathf.Acos(Mathf.Clamp((length * length + a * a - b * b) / (2 * length * a), -1, 1));
                float knee = Mathf.Acos(Mathf.Clamp((length * length - a * a - b * b) / (2 * a * b), -1, 1));
                thigh.rotation = Quaternion.AngleAxis(-(line + bend) * Mathf.Rad2Deg, axis) * thigh.rotation;
                shin.rotation = Quaternion.AngleAxis(knee * Mathf.Rad2Deg, axis) * shin.rotation;
                foot.rotation = flat;
                arm.rotation = Quaternion.AngleAxis(27f * z, axis) * arm.rotation;
            }

            public void Release()
            {
                thigh.localRotation = high; shin.localRotation = low;
                foot.localRotation = ankle; arm.localRotation = shoulder;
            }
        }

        public WardenMotion(Transform owner, Transform visual)
        {
            this.owner = owner; this.visual = visual;
            rest = visual.localPosition; basis = visual.localRotation;
            body = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var bones = visual.GetComponentsInChildren<Transform>(true);
            foreach (var bone in bones) if (bone.name == "Hips") hips = bone;
            left = new Leg(bones, "Left"); right = new Leg(bones, "Right");
        }

        // Remove last frame's offsets before Unity evaluates the next clip.
        public void Release()
        {
            if (!posed) return;
            posed = false;
            if (!hips) return;
            hips.localPosition = hipRest;
            left.Release(); right.Release();
        }

        public void Reset()
        {
            Release();
            planted = false; phase = .25f; blend = 0; support = null;
        }

        public void Pose(bool grounded, float bow)
        {
            if (!visual || !grounded) { planted = false; return; }
            // The forward rim of the boot takes over from the sole on a bow.
            float rad = bow * Mathf.Deg2Rad;
            visual.localPosition = rest + Vector3.up * Mathf.Max(0, .0545f * Mathf.Sin(rad) - .00221f * Mathf.Cos(rad));
            if (!hips || !left.Valid || !right.Valid) return;
            var delta = owner.position - last;
            last = owner.position; delta.y = 0;
            float distance = planted ? delta.magnitude : 0;
            planted = true;
            float dt = Time.deltaTime;
            if (dt > 0)
            {
                bool walking = distance > .01f * dt && distance <= 3.2f * dt && bow == 0;
                if (walking) phase = Mathf.Repeat(phase + distance / Stride, 1);
                blend = Mathf.MoveTowards(blend, walking ? 1 : 0, dt * 7f);
            }
            StridePose(blend);
        }

        private void StridePose(float amount)
        {
            if (amount <= 0) return;
            float weight = Mathf.SmoothStep(0, 1, amount);
            float contact = Mathf.Cos(2 * Mathf.PI * phase);
            float dip = (.031f + .043f * contact * contact) * weight;
            hipRest = hips.localPosition;
            hips.position -= Vector3.up * dip;
            left.Step(phase, weight, dip, owner.right);
            right.Step(Mathf.Repeat(phase + .5f, 1), weight, dip, owner.right);
            posed = true;
        }

        // Renderer bounds include empty space around the joints. Project the
        // frozen skin instead, once per pose, until the back plates settle.
        public bool Fall(bool immediate)
        {
            if (!body || !visual || !body.sharedMesh) return false;
            // Don't bake a suspended leg into the final pose. Set down the
            // moving foot within the first part of the existing fall time.
            Release();
            var skin = new Mesh();
            body.BakeMesh(skin);
            var points = skin.vertices;
            Object.Destroy(skin);
            if (points.Length == 0) return false;
            takeoff = Mathf.DeltaAngle(0, (Quaternion.Inverse(basis) * visual.localRotation).eulerAngles.x);
            var local = visual.worldToLocalMatrix * body.localToWorldMatrix;
            support = points;
            var scale = visual.localScale;
            for (int i = 0; i < support.Length; i++)
                support[i] = Vector3.Scale(scale, local.MultiplyPoint3x4(support[i]));
            plantTime = !immediate && Mathf.Abs(takeoff) < .001f ? blend * .16f : 0f;
            contacts = immediate ? support.Length : ContactCandidates();
            elapsed = immediate ? FallDuration : 0;
            Settle(0);
            return true;
        }

        // Between two pitches the up vector is a positive combination of
        // their up vectors. A vertex beaten at both endpoints by the same
        // sole/plate can never touch. Compact the baked array in place.
        int ContactCandidates()
        {
            float start = Mathf.Tan(takeoff * Mathf.Deg2Rad);
            float end = Mathf.Tan(2.5f * Mathf.Deg2Rad);
            float A(Vector3 p) => p.y - start * p.z;
            float B(Vector3 p) => p.y + p.z;                // -45 degrees
            float C(Vector3 p) => p.z - end * p.y;          // -92.5 degrees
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

        public void Settle(float dt)
        {
            if (support == null || !visual) return;
            elapsed = Mathf.Min(FallDuration, elapsed + dt);
            if (plantTime > 0)
            {
                Release();
                if (elapsed < plantTime)
                {
                    StridePose(blend * (1f - elapsed / plantTime));
                    return;
                }
            }
            float angle = Mathf.SmoothStep(takeoff, -92.5f, (elapsed - plantTime) / (FallDuration - plantTime));
            float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
            float low = float.MaxValue;
            for (int i = 0; i < contacts; ++i)
            {
                float y = support[i].y * c - support[i].z * s;
                if (y < low) low = y;
            }
            visual.localRotation = basis * Quaternion.Euler(angle, 0, 0);
            visual.localPosition = new Vector3(rest.x, -low, rest.z);
            if (elapsed >= FallDuration) support = null;
        }
    }
}
