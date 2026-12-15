using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // This GLB has individual fingers and nails but only a single palm joint.
    // Small local flexion targets on the private mesh let the index and middle
    // fingers touch individual keys, without hinging a whole hand at a wrist.
    internal sealed class TypingFingers
    {
        readonly SkinnedMeshRenderer body;
        readonly Transform[] bones;
        readonly Matrix4x4[] bind;
        readonly int first;
        readonly float[] previous = new float[10];
        readonly List<Pad>[] pads = new List<Pad>[10];

        readonly struct Pad
        {
            readonly Vector3 point, motion;
            readonly float palm, elbow;

            internal Pad(Vector3 p, Vector3 shift, BoneWeight skin, int wrist)
            {
                static float Influence(BoneWeight w, int joint) =>
                    (w.boneIndex0 == joint ? w.weight0 : 0f) + (w.boneIndex1 == joint ? w.weight1 : 0f)
                    + (w.boneIndex2 == joint ? w.weight2 : 0f) + (w.boneIndex3 == joint ? w.weight3 : 0f);
                point = p;
                motion = shift;
                palm = Influence(skin, wrist);
                elbow = Influence(skin, wrist - 1);
            }

            internal float Stop(Vector4 upper, Vector4 lower, Vector4 hand)
            {
                var row = upper + lower * elbow + hand * palm;
                float descent = -(row.x * motion.x + row.y * motion.y + row.z * motion.z);
                if (descent < .00001f) return 1f;
                float y = row.x * point.x + row.y * point.y + row.z * point.z + row.w;
                return (y - .79136f) / descent;
            }
        }

        static readonly Vector3[] Knuckle =
        {
            new(.332f, .858f, .100f), new(.378f, .833f, .105f), new(.391f, .832f, .080f),
            new(.407f, .837f, .051f), new(.403f, .837f, .024f)
        };

        // Bind-space cuts lie between disconnected digits on this mesh.
        static int Finger(Vector3 p)
        {
            float x = Mathf.Abs(p.x);
            if (x < .285f || p.y >= .86f) return -1;
            if (x < .350f) return 0;
            if (p.z >= .065f) return p.y < .835f ? (p.z >= .094f ? 1 : 2) : -1;
            return p.y < .840f ? (p.z >= .038f ? 3 : 4) : -1;
        }

        internal TypingFingers(SkinnedMeshRenderer renderer, Mesh copy, Vector3[] rest, BoneWeight[] skin)
        {
            body = renderer;
            bones = renderer.bones;
            bind = copy.bindposes;
            first = copy.blendShapeCount;
            var selection = new List<int>[10];
            for (int j = 0; j < selection.Length; j++) selection[j] = new List<int>();
            for (int i = 0; i < rest.Length; i++)
            {
                int digit = Finger(rest[i]);
                if (digit >= 0) selection[(rest[i].x < 0f ? 0 : 5) + digit].Add(i);
            }
            var shift = new Vector3[rest.Length];
            var tilt = new Vector3[rest.Length];
            var normals = copy.normals;
            for (int j = 0; j < selection.Length; j++)
            {
                int side = j < 5 ? -1 : 1, digit = j % 5;
                Vector3 centre = Knuckle[digit];
                centre.x *= side;
                float angle = digit switch { 0 => 6f, 1 => 14f, 2 => 24f, 3 => 9f, _ => 6f };
                float seam = digit == 0 ? .860f : digit < 3 ? .835f : .840f;
                var tips = pads[j] = new List<Pad>();
                foreach (int i in selection[j])
                {
                    float blend = Mathf.SmoothStep(0f, 1f, (seam - rest[i].y) / .016f);
                    var curl = Quaternion.AngleAxis(-side * angle * blend, Vector3.forward);
                    var radius = rest[i] - centre;
                    shift[i] = curl * radius - radius;
                    tilt[i] = curl * normals[i] - normals[i];
                    if (digit == 1 || digit == 2) tips.Add(new Pad(rest[i], shift[i], skin[i], side < 0 ? 9 : 13));
                }
                copy.AddBlendShapeFrame("Key" + j, 100f, shift, tilt, null);
                foreach (int i in selection[j]) shift[i] = tilt[i] = Vector3.zero;
            }
        }

        void Set(int finger, float fraction)
        {
            float value = 100f * Mathf.Clamp01(fraction);
            if (Mathf.Abs(previous[finger] - value) < .001f) return;
            previous[finger] = value;
            body.SetBlendShapeWeight(first + finger, value);
        }

        internal void Lift(float dt)
        {
            if (body)
                for (int i = 0; i < 10; i++)
                    Set(i, Mathf.Max(0f, .01f * previous[i] - 8f * dt));
        }

        internal void Rest()
        {
            if (body)
                for (int i = 0; i < 10; i++) Set(i, 0f);
        }

        internal void Press(int side, float index, float middle)
        {
            if (!body) return;
            int baseIndex = side < 0 ? 0 : 5;
            int wrist = side < 0 ? 9 : 13;
            Vector4 Row(int joint) => (bones[joint].localToWorldMatrix * bind[joint]).GetRow(1);
            var upper = Row(wrist - 2);
            var lower = Row(wrist - 1) - upper;
            var palm = Row(wrist) - upper;
            float Stroke(int finger, float pulse)
            {
                if (pulse <= 0f) return 0f;
                float stop = 1f;
                foreach (var point in pads[finger])
                    stop = Mathf.Min(stop, point.Stop(upper, lower, palm));
                return Mathf.Clamp01(stop) * pulse;
            }
            Set(baseIndex, .16f * index);
            Set(baseIndex + 1, Stroke(baseIndex + 1, index));
            Set(baseIndex + 2, Stroke(baseIndex + 2, middle));
            Set(baseIndex + 3, .46f * middle + .09f * index);
            Set(baseIndex + 4, .18f * middle);
        }
    }
}
