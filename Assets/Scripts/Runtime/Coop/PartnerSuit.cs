using UnityEngine;

namespace HowToVibeCoder.Coop
{
    // One fitted cut per imported pair of meshes, shared until the last
    // wearer leaves. Never change the source prefab or the wardrobe model.
    internal sealed class PartnerSuit
    {
        private sealed class Pattern
        {
            public Mesh Source, PantsSource, Coat, Trousers;
            public int Users;
        }

        private static Pattern current;
        private Pattern cut;
        private readonly SkinnedMeshRenderer jacket;
        private readonly Transform hips, spine, chest, left, right, kneeL, kneeR;
        private readonly Quaternion basis;
        private readonly float leftRest, rightRest, spineRest;

        private static float Ease(float a, float b, float v) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

        public PartnerSuit(Transform actor, Transform model)
        {
            SkinnedMeshRenderer pants = null;
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = renderer.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.blendShapeCount != 0) continue;
                if (renderer.name == "Hero90s_Blazer_4K" && mesh.vertexCount == 208380) jacket = renderer;
                if (renderer.name == "Hero90s_Trousers_4K" && mesh.vertexCount == 163314) pants = renderer;
            }
            if (!jacket || !pants) return;
            Transform[] bones = jacket.bones;
            var legs = pants.bones;
            if (bones.Length != 49 || legs.Length != bones.Length) return;
            for (int i = 0; i < legs.Length; ++i)
                if (!bones[i] || legs[i] != bones[i]) return;
            if (bones[0].name != "Hips" || bones[1].name != "Spine" || bones[2].name != "Chest" ||
                bones[6].name != "LeftUpperArm" || bones[7].name != "LeftLowerArm" ||
                bones[25].name != "RightUpperArm" || bones[26].name != "RightLowerArm" ||
                bones[43].name != "LeftUpperLeg" || bones[44].name != "LeftLowerLeg" ||
                bones[46].name != "RightUpperLeg" || bones[47].name != "RightLowerLeg") return;

            hips = bones[0];
            spine = bones[1]; chest = bones[2];
            left = bones[43]; kneeL = bones[44];
            right = bones[46]; kneeR = bones[47];
            basis = Quaternion.Inverse(hips.rotation) * actor.rotation;
            leftRest = Pitch(kneeL.position - left.position);
            rightRest = Pitch(kneeR.position - right.position);
            spineRest = Pitch(spine.position - chest.position);

            if (current == null || current.Source != jacket.sharedMesh || current.PantsSource != pants.sharedMesh)
            {
                current = new Pattern
                {
                    Source = jacket.sharedMesh, PantsSource = pants.sharedMesh,
                    Coat = FitCoat(jacket.sharedMesh),
                    Trousers = FitTrousers(pants.sharedMesh)
                };
            }
            cut = current;
            ++cut.Users;
            jacket.sharedMesh = cut.Coat;
            pants.sharedMesh = cut.Trousers;
        }

        public void Release()
        {
            if (cut == null) return;
            if (--cut.Users == 0)
            {
                Object.Destroy(cut.Coat);
                Object.Destroy(cut.Trousers);
                if (current == cut) current = null;
            }
            cut = null;
        }

        private float Pitch(Vector3 segment)
        {
            Vector3 local = Quaternion.Inverse(hips.rotation * basis) * segment;
            return Mathf.Atan2(local.z, -local.y) * Mathf.Rad2Deg;
        }

        public void Drape()
        {
            if (cut == null || !jacket) return;
            float torso = .4f * Mathf.DeltaAngle(Pitch(spine.position - chest.position), spineRest);
            float a = Mathf.DeltaAngle(leftRest, Pitch(kneeL.position - left.position));
            float b = Mathf.DeltaAngle(rightRest, Pitch(kneeR.position - right.position));
            jacket.SetBlendShapeWeight(0, 100f * Ease(5f, 100f, a + torso));
            jacket.SetBlendShapeWeight(1, 100f * Ease(5f, 100f, b + torso));
        }

        // Retain four influences, ordered even at the transition from
        // imported to fitted weights. UV splits retain their own normals.
        private sealed class Mixer
        {
            private readonly float[] total = new float[49];
            private readonly int[] keys = new int[49];
            private int count;

            public void Add(int key, float value)
            {
                if (value <= 0f) return;
                if (total[key] == 0f) keys[count++] = key;
                total[key] += value;
            }

            public void Include(BoneWeight w, float part)
            {
                Add(w.boneIndex0, part * w.weight0);
                Add(w.boneIndex1, part * w.weight1);
                Add(w.boneIndex2, part * w.weight2);
                Add(w.boneIndex3, part * w.weight3);
            }

            public BoneWeight Finish()
            {
                for (int i = 1; i < count; ++i)
                {
                    int key = keys[i];
                    int j = i;
                    for (; j > 0 && total[key] > total[keys[j - 1]]; --j) keys[j] = keys[j - 1];
                    keys[j] = key;
                }
                int a = keys[0], b = keys[1], c = keys[2], d = keys[3];
                float x = total[a], y = count > 1 ? total[b] : 0f;
                float z = count > 2 ? total[c] : 0f, w = count > 3 ? total[d] : 0f;
                float s = 1f / (x + y + z + w);
                while (count > 0) total[keys[--count]] = 0f;
                return new BoneWeight {
                    boneIndex0 = a, boneIndex1 = b, boneIndex2 = c, boneIndex3 = d,
                    weight0 = x * s, weight1 = y * s, weight2 = z * s, weight3 = w * s
                };
            }
        }

        // Splits in the imported UVs differ by up to a micron. Keep the
        // original positions, normals, tangents and indices. Share only the
        // skin at a seam, before computing the two folds. Run once per cut.
        private static int Root(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        private static void MatchSeams(Vector3[] rest, BoneWeight[] skin, Mixer mix)
        {
            int n = rest.Length;
            int[] parent = new int[n], link = new int[n];
            int[] heads = new int[Mathf.NextPowerOfTwo(n)];
            for (int i = 0; i < n; ++i) parent[i] = i;

            // Stagger the cells so coincident points on a boundary are
            // tested together. Verify the actual distance even on a hash hit.
            for (int pass = 0; pass < 2; ++pass)
            {
                if (pass != 0) System.Array.Clear(heads, 0, heads.Length);
                float bias = pass * .5f;
                for (int i = 0; i < n; ++i)
                {
                    Vector3 p = rest[i] * 100000f;
                    int h = unchecked(Mathf.FloorToInt(p.x + bias) * 73856093 ^
                                      Mathf.FloorToInt(p.y + bias) * 19349663 ^
                                      Mathf.FloorToInt(p.z + bias) * 83492791) & (heads.Length - 1);
                    for (int j = heads[h] - 1; j >= 0; j = link[j] - 1)
                    {
                        if ((rest[i] - rest[j]).sqrMagnitude > 1e-12f) continue;
                        int a = Root(parent, i), b = Root(parent, j);
                        if (a != b) parent[Mathf.Max(a, b)] = Mathf.Min(a, b);
                    }
                    link[i] = heads[h];
                    heads[h] = i + 1;
                }
            }

            System.Array.Clear(heads, 0, heads.Length);
            for (int i = n - 1; i >= 0; --i)
            {
                int root = Root(parent, i);
                link[i] = heads[root];
                heads[root] = i + 1;
            }
            for (int i = 0; i < n; ++i)
            {
                if (heads[i] == 0 || link[i] == 0) continue;
                for (int j = i; j >= 0; j = link[j] - 1) mix.Include(skin[j], 1f);
                BoneWeight w = mix.Finish();
                for (int j = i; j >= 0; j = link[j] - 1) skin[j] = w;
            }
        }

        private static Mesh FitTrousers(Mesh source)
        {
            var rest = source.vertices;
            var skin = source.boneWeights;
            var mix = new Mixer();
            MatchSeams(rest, skin, mix);
            for (int i = 0; i < rest.Length; ++i)
            {
                float amount = Ease(.70f, .895f, rest[i].y);
                if (amount <= 0f) continue;
                mix.Include(skin[i], 1f - amount);
                mix.Add(0, amount);
                skin[i] = mix.Finish();
            }
            Mesh fitted = Object.Instantiate(source);
            fitted.name = "Partner waist";
            fitted.boneWeights = skin;
            fitted.UploadMeshData(true);
            return fitted;
        }

        private static void Sleeve(Vector3 p, ref BoneWeight skin, Mixer mix)
        {
            float side = Mathf.Abs(p.x);
            float amount = Ease(.10f, .138f, side) * Ease(1.065f, 1.115f, p.y);
            if (amount <= 0f) return;
            float top = Ease(1.08f, 1.225f, p.y);
            float band = .04f + .145f * top;
            float gap = side - .18f + top * (.014f - .15f * (p.z + .045f) - .23f * Mathf.Clamp(p.y - 1.22f, 0f, .165f));
            float arm = Ease(-.5f * band, .5f * band, gap);
            float chest = Ease(1.15f, 1.345f, p.y);
            float elbow = Ease(1.205f, 1.056f, p.y);
            int upper = p.x < 0f ? 6 : 25;
            mix.Include(skin, 1f - amount);
            mix.Add(1, amount * (1f - arm) * (1f - chest));
            mix.Add(2, amount * (1f - arm) * chest);
            mix.Add(upper, amount * arm * (1f - elbow));
            mix.Add(upper + 1, amount * arm * elbow);
            skin = mix.Finish();
        }

        private static float Pelvis(BoneWeight w) =>
            w.boneIndex0 == 0 ? w.weight0 : w.boneIndex1 == 0 ? w.weight1 :
            w.boneIndex2 == 0 ? w.weight2 : w.boneIndex3 == 0 ? w.weight3 : 0f;

        private static Mesh FitCoat(Mesh source)
        {
            var rest = source.vertices;
            var skin = source.boneWeights;
            var mix = new Mixer();
            MatchSeams(rest, skin, mix);
            var left = new Vector3[rest.Length];
            var right = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; ++i)
            {
                Vector3 p = rest[i];
                float panel = Ease(.214f, .187f, Mathf.Abs(p.x));
                float amount = panel * Ease(1.285f, 1.14f, p.y);
                // Raise the front skirt over the thigh. Account for the
                // forward lean already contributed by the upper spine.
                float panelHeight = Mathf.Clamp01((1.315f - p.y) / .465f);
                float rise = panel * Ease(-.075f, .060f, p.z) * panelHeight;
                float y = rise * .222f;
                float z = rise * (.055f + .035f * panelHeight);
                float influence = 1f - Pelvis(skin[i]);
                float a = 1f - .14f * influence, b = .515f * influence;
                float d = a * a + b * b;
                var fold = new Vector3(.07f * p.x * amount, (a * y + b * z) / d, (a * z - b * y) / d);
                // The side vent falls outside the knee instead of lifting
                // straight off the leg with the centre of the front panel.
                float wing = panel * Ease(.119f, .162f, Mathf.Abs(p.x)) *
                    Ease(1.11f, .85f, p.y) * Ease(-.064f, .03f, p.z);
                fold += wing * new Vector3(.024f * Mathf.Sign(p.x), -.03f, .052f);
                float bias = Ease(-.09f, .09f, p.x);
                left[i] = (1f - bias) * fold;
                right[i] = bias * fold;
                rest[i].x += .10f * p.x * panel * Ease(1.13f, .888f, p.y);
                Sleeve(p, ref skin[i], mix);
            }

            Mesh fitted = Object.Instantiate(source);
            fitted.name = "Partner jacket";
            fitted.vertices = rest;
            fitted.boneWeights = skin;
            fitted.AddBlendShapeFrame("Fold left", 100f, left, null, null);
            fitted.AddBlendShapeFrame("Fold right", 100f, right, null, null);
            fitted.RecalculateBounds();
            fitted.UploadMeshData(true);
            return fitted;
        }
    }
}
