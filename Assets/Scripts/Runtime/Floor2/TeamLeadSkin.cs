using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // One instance of the archive lead. Keep the imported mesh, bind poses,
    // UVs, fur shells and every rest vertex intact. The original weights put
    // part of his tail on a shoe and parts of his coat on the swinging paw.
    internal sealed class TeamLeadSkin
    {
        readonly SkinnedMeshRenderer body;
        readonly Mesh original, fitted;

        internal TeamLeadSkin(Transform visual)
        {
            body = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!body) return;
            original = body.sharedMesh;
            if (!original || !original.isReadable || original.vertexCount != 55108) return;
            var joints = body.bones;
            int Joint(string name) => System.Array.FindIndex(joints, t => t && t.name == name);
            int hips = Joint("Hips"), root = Joint("Tail"), tip = Joint("TailTip");
            int spine = Joint("Spine"), chest = Joint("Chest");
            int l = Joint("LeftUpperLeg"), r = Joint("RightUpperLeg");
            int lc = Joint("LeftLowerLeg"), rc = Joint("RightLowerLeg");
            int lf = Joint("LeftFoot"), rf = Joint("RightFoot");
            int neck = Joint("Neck"), head = Joint("Head");
            int la = Joint("LeftUpperArm"), ra = Joint("RightUpperArm");
            int le = Joint("LeftLowerArm"), re = Joint("RightLowerArm");
            int lh = Joint("LeftHand"), rh = Joint("RightHand");
            if (neck < 0 || head < 0 || la < 0 || ra < 0 || le < 0 || re < 0 || lh < 0 || rh < 0) return;
            if (hips < 0 || root < 0 || tip < 0 || spine < 0 || chest < 0 ||
                l < 0 || r < 0 || lc < 0 || rc < 0 || lf < 0 || rf < 0) return;

            var points = original.vertices;
            var weights = original.boneWeights;
            if (weights.Length != points.Length) return;
            int fur = 0;
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[i];
                float x = point.x, y = point.y, z = point.z;
                float width = Mathf.Abs(x + .016f);
                // Both nested tail surfaces, separated from the right trouser
                // leg by an oblique plane. The tip curls up, not straight out.
                if (x >= .048f && y < .39f && z + .2f * (y - .3f) < -.105f)
                {
                    float baseMix = Ease(.06f, .19f, x);
                    float curl = Ease(.192f, .36f, x + .14f * (y - .213f) - .25f * (z + .236f));
                    weights[i] = Blend(hips, 1f - baseMix, root, baseMix * (1f - curl), tip, baseMix * curl);
                    fur++;
                    continue;
                }
                if (y < .395f)
                {
                    // The two trouser panels meet above the crotch. Fade the
                    // inside seams into the pelvis earlier than the outside.
                    float side = Ease(0, .163f, Mathf.Abs(x));
                    float pelvis = Ease(.048f + .067f * side, .235f + .163f * side, y);
                    pelvis = Mathf.Max(pelvis, Ease(.025f, .176f, -z) * Ease(.183f, .245f, y));
                    float foot = (1f - pelvis) * (1f - Ease(.027f, .149f + .19f * Mathf.Max(0, z), y));
                    float knee = Ease(.078f, .318f, y);
                    float leg = Mathf.Max(0, 1f - pelvis - foot);
                    weights[i] = Blend(hips, pelvis, x < 0 ? l : r, leg * knee,
                        x < 0 ? lc : rc, leg * (1f - knee), x < 0 ? lf : rf, foot);
                }
                else if (y < .866f)
                {
                    // The vest and both sleeves are a single surface at the
                    // armhole. Fade across it rather than pulling sharp points
                    // on the vest with the elbow. The hands retain wrist flex.
                    float cut = Ease(.518f, .639f, y);
                    float seam = .224f - .052f * cut;
                    float reach = width - Mathf.Abs(z - .078f) * (.10f + .23f * cut);
                    float sleeve = Ease(seam - .008f - cut * .035f, seam + .073f + cut * .035f, reach)
                        * (1f - Ease(.714f, .810f, y)) * Ease(.395f, .436f, y + Mathf.Max(0, width - .26f));
                    int upper = x < 0 ? la : ra;
                    int lower = x < 0 ? le : re;
                    int a = hips, b = spine;
                    float rise = Ease(.395f, .49f, y);
                    if (y > .74f) { a = neck; b = head; rise = Ease(.74f, .866f, y); }
                    else if (y > .625f) { a = chest; b = neck; rise = Ease(.625f, .74f, y); }
                    else if (y > .49f) { a = spine; b = chest; rise = Ease(.49f, .625f, y); }
                    float bend = 1f - Ease(.525f, .634f, y);
                    if (y < .525f)
                    {
                        upper = x < 0 ? lh : rh;
                        bend = 1f - .33f * (1f - Ease(.456f, .525f, y));
                    }
                    weights[i] = Blend(a, (1f - sleeve) * (1f - rise), b, (1f - sleeve) * rise,
                        upper, sleeve * (1f - bend), lower, sleeve * bend);
                }
                else weights[i] = Blend(head, 1, neck, 0, chest, 0);
            }
            if (fur != 1508) return;
            fitted = Object.Instantiate(original);
            fitted.name = original.name + " (archive lead)";
            fitted.boneWeights = weights;
            body.sharedMesh = fitted;
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        static BoneWeight Blend(int a, float x, int b, float y, int c, float z, int d = 0, float w = 0)
        {
            // BoneWeight requires descending influences, including when a
            // renderer uses fewer than four bones for distant characters.
            if (x < y) { (x, y) = (y, x); (a, b) = (b, a); }
            if (z < w) { (z, w) = (w, z); (c, d) = (d, c); }
            if (x < z) { (x, z) = (z, x); (a, c) = (c, a); }
            if (y < w) { (y, w) = (w, y); (b, d) = (d, b); }
            if (y < z) { (y, z) = (z, y); (b, c) = (c, b); }
            return new BoneWeight { boneIndex0 = a, weight0 = x, boneIndex1 = b, weight1 = y,
                boneIndex2 = c, weight2 = z, boneIndex3 = d, weight3 = w };
        }

        internal void Dispose()
        {
            if (!fitted) return;
            if (body && body.sharedMesh == fitted) body.sharedMesh = original;
            Object.Destroy(fitted);
        }
    }
}
