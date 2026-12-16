using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // A few trouser and sleeve seams follow a wrist or the opposite thigh.
    // The correction table holds weights and an elbow corrective indexed by
    // bind position. UV splits share the same solution. Keep the GLBs and all
    // rest vertices intact, including the second mesh of the pitch champion.
    internal sealed class OfficeTailoring
    {
        internal TypingFingers Fingers { get; private set; }
        internal (OfficeStride.Sample[] left, OfficeStride.Sample[] right) Soles { get; private set; }

        static readonly string[] Rig =
        {
            "Root", "Hips", "Spine", "Chest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes",
            "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes"
        };

        internal OfficeTailoring(Transform visual, Core.ProfileResources keep)
        {
            byte[] pattern = Resources.Load<TextAsset>("OfficeTailoring")?.bytes;
            if (pattern == null || pattern.Length < 4) return;
            using var input = new MemoryStream(pattern, false);
            using var reader = new BinaryReader(input);
            if (reader.ReadUInt32() != 0x33573246) return; // F2W3
            var bodies = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var main = OfficeStride.Largest(bodies);
            while (input.Position + 16 <= input.Length)
            {
                int size = reader.ReadInt32();
                int count = reader.ReadInt32();
                int replacements = reader.ReadInt32();
                int elbow = reader.ReadInt32();
                if (elbow < 0 || elbow > size) return;
                // Three floats, four joint indices, three UNorm16 weights.
                // The fourth weight is the exact remainder.
                long end = input.Position + count * 22L + elbow * 40L;
                if (size <= 0 || count <= 0 || count > replacements || replacements > size || end > input.Length) return;
                foreach (var body in bodies)
                {
                    var mesh = body.sharedMesh;
                    if (!mesh || !mesh.isReadable || mesh.vertexCount != size || !Compatible(body.bones)) continue;
                    Fit(body, mesh, reader, count, replacements, elbow, keep, body == main ? visual : null);
                    break;
                }
                input.Position = end;
            }
        }

        static bool Compatible(Transform[] joints)
        {
            if (joints.Length != Rig.Length) return false;
            for (int j = 0; j < joints.Length; j++)
                if (!joints[j] || joints[j].name != Rig[j]) return false;
            return true;
        }

        void Fit(SkinnedMeshRenderer body, Mesh source, BinaryReader reader, int count, int expected, int elbow, Core.ProfileResources keep, Transform measure)
        {
            var indices = new Dictionary<Vector3, int>(count);
            var weights = new BoneWeight[count];
            var used = new bool[count];
            for (int i = 0; i < count; i++)
            {
                var point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                int a = reader.ReadByte(), b = reader.ReadByte(), c = reader.ReadByte(), d = reader.ReadByte();
                int x = reader.ReadUInt16(), y = reader.ReadUInt16(), z = reader.ReadUInt16();
                int w = 65535 - x - y - z;
                if (a >= Rig.Length || b >= Rig.Length || c >= Rig.Length || d >= Rig.Length ||
                    x < y || y < z || z < w || w < 0) return;
                if (!indices.TryAdd(point, i)) return;
                weights[i] = new BoneWeight {
                    boneIndex0 = a, boneIndex1 = b, boneIndex2 = c, boneIndex3 = d,
                    weight0 = x / 65535f, weight1 = y / 65535f, weight2 = z / 65535f, weight3 = w / 65535f
                };
            }

            var rest = source.vertices;
            var skin = source.boneWeights;
            if (skin.Length != rest.Length) return;
            int changed = 0, matched = 0;
            for (int i = 0; i < rest.Length; i++)
            {
                if (!indices.TryGetValue(rest[i], out var index)) continue;
                if (!used[index])
                {
                    used[index] = true;
                    matched++;
                }
                skin[i] = weights[index];
                changed++;
            }
            if (changed != expected || matched != count) return;
            var copy = Object.Instantiate(source);
            copy.name = source.name + " (office fit)";
            copy.boneWeights = skin;
            if (source.vertexCount == 322164 && copy.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal))
                Fingers = new TypingFingers(body, copy, rest, skin);
            if (source.vertexCount is 70454 or 202024 or 54761)
                Grip(body, copy, rest, source.vertexCount == 70454);
            if (elbow > 0) Elbow(body, copy, rest, reader, elbow);
            body.sharedMesh = copy;
            // Keep only the heel and toe samples. Reading the entire suit back
            // from Unity a second time would allocate another 44 bytes per vertex.
            if (measure) Soles = OfficeStride.Treads(measure, body, rest, skin);
            // Only the renderer owns this adjusted suit. Retaining the source
            // until the end of the shift also pins its CPU vertex buffers.
            keep.Own(copy);
        }

        // A single flex target for the paper sleeve. The four fingers
        // close towards the palm while the thumb opposes them. The thumb
        // base is continuous with the palm; keep its falloff on both axes.
        readonly List<(SkinnedMeshRenderer body, int shape)> grips = new();
        float closure = -1f;

        internal void Close(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Abs(closure - value) < .00001f) return;
            closure = value;
            foreach (var (body, shape) in grips)
                if (body) body.SetBlendShapeWeight(shape, value * 100f);
        }

        void Grip(SkinnedMeshRenderer renderer, Mesh copy, Vector3[] rest, bool coach)
        {
            var normals = copy.normals;
            if (normals.Length != rest.Length) return;
            var shift = new Vector3[rest.Length];
            var tilt = new Vector3[rest.Length];
            Vector3 socket = coach ? new(.373f, .859f, .044f) : new(.451f, .878f, .058f);
            var oppose = Quaternion.AngleAxis(coach ? -24.574f : -35.093f, Vector3.forward)
                * Quaternion.AngleAxis(-46f, Vector3.up)
                * Quaternion.AngleAxis(coach ? -2.141f : -10.916f, Vector3.right);
            static float Smooth(float value) => Mathf.SmoothStep(0f, 1f, value);
            for (int i = 0; i < rest.Length; ++i)
            {
                var point = rest[i];
                float x = point.x, y = point.y, z = point.z;
                if (x < (coach ? .300f : .333f) || y > (coach ? .846f : .885f)) continue;
                float thumb = coach
                    ? Smooth((.846f - y) / .042f) * Smooth((.383f - x) / .020f)
                    : Smooth((.885f - y) / .046f) * Smooth((.446f - x) / .032f);
                float below = (coach ? .800f : .843f) - y;
                float curl = coach
                    ? (.45f + .55f * Smooth(below / .073f)) * Smooth((x - .363f) / .018f)
                    : (.42f + .58f * Smooth(below / .055f)) * Smooth((x - .424f) / .018f);
                curl *= Smooth(below / .023f);
                if (coach ? z > .048f : z >= .079f && y < .835f) curl *= 1.04f;
                else if (coach ? z <= -.013f + .1f * (.79f - y) : z <= .027f && y < .835f) curl *= 1.15f;
                var pivot = coach
                    ? new Vector3(.407f + .07f * (y - .760f), .787f, z)
                    : new Vector3(.471f + .10f * (y - .816f), .829f, z);
                var bend = Quaternion.AngleAxis((coach ? -21.508f : -53.588f) * curl, Vector3.forward);
                var finger = point - pivot;
                var pad = point - socket;
                shift[i] = bend * finger - finger + thumb * (oppose * pad - pad);
                tilt[i] = bend * normals[i] - normals[i] + thumb * (oppose * normals[i] - normals[i]);
            }
            grips.Add((renderer, copy.blendShapeCount));
            copy.AddBlendShapeFrame("Paper sleeve", 100f, shift, tilt, null);
        }

        // At deep flexion linear skinning collapses the inside of the
        // coach's elbow. Restore volume on the cloned mesh, using a local
        // corrective authored against the two arm joints at peak flexion.
        SkinnedMeshRenderer sleeve;
        int shapeIndex;
        Transform upperArm, lowerArm;
        Quaternion upperBind, lowerBind;

        void Elbow(SkinnedMeshRenderer body, Mesh copy, Vector3[] rest, BinaryReader reader, int count)
        {
            var displacements = new Dictionary<Vector3, (Vector3 shift, Vector3 normal, float blend)>(count);
            Vector3 ReadPoint() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; ++i)
            {
                var point = ReadPoint();
                var delta = ReadPoint();
                var normal = ReadPoint();
                float blend = reader.ReadSingle();
                if (delta.sqrMagnitude > .026f || blend < 0f || blend > 1f || !displacements.TryAdd(point, (delta, normal, blend))) return;
            }
            var shift = new Vector3[rest.Length];
            var normals = copy.normals;
            if (normals.Length != rest.Length) return;
            var tilt = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; ++i)
            {
                if (!displacements.TryGetValue(rest[i], out var pose)) continue;
                shift[i] = pose.shift;
                tilt[i] = (pose.normal - normals[i]) * pose.blend;
            }
            var bones = body.bones;
            var bind = copy.bindposes;
            upperArm = bones[11];
            lowerArm = bones[12];
            upperBind = bind[11].rotation;
            lowerBind = bind[12].rotation;
            sleeve = body;
            shapeIndex = copy.blendShapeCount;
            copy.AddBlendShapeFrame("Folded elbow", 100f, shift, tilt, null);
        }

        internal void Bend(float sip)
        {
            if (!sleeve || !upperArm || !lowerArm) return;
            float angle = Quaternion.Angle(upperArm.rotation * upperBind, lowerArm.rotation * lowerBind);
            float contact = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.46f, .9f, sip));
            float flex = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(123f, 150f, angle));
            sleeve.SetBlendShapeWeight(shapeIndex, 100f * contact * flex);
        }

    }
}
