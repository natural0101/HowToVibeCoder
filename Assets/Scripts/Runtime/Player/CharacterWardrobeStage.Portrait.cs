using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Player
{
    public sealed partial class CharacterWardrobeStage
    {
        private Transform _portraitStudio, _chest, _leftArm, _rightArm, _leftSleeve, _rightSleeve;
        private Quaternion _chestRest, _leftRest, _rightRest, _leftFold, _rightFold;
        private Transform _portraitHead;
        private Quaternion _headRest;
        private float _breath, _portraitYaw, _turnFollow;
        private Mesh _portraitScan;
        private byte[] _complexion;
        private Color32[] _tints;
        private int _lastTone = -1;
        private Material _shoeContact;
        private Mesh _contactQuad;

        private void FitPortraitStudio()
        {
            if (_portraitStudio) return;
            var old = transform.Find("TailorSalonArchitecture");
            if (old) old.gameObject.SetActive(false);
            var shadow = GameObject.Find("ContactShadowAO");
            if (shadow) _shoeContact = shadow.GetComponent<MeshRenderer>()?.sharedMaterial;
            _contactQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _portraitStudio = new GameObject("Salon / fitting alcove").transform;
            _portraitStudio.SetParent(transform, false);
            var keeper = _portraitStudio.gameObject.AddComponent<ProfileResources>();
            Material Finish(byte r, byte g, byte b, float metal, float gloss, Color? glow = null) =>
                keeper.Own(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(r, g, b, 255), metal, gloss, glow));
            var baize = Finish(109, 29, 42, .01f, .19f);
            var bronze = Finish(74, 47, 33, .45f, .43f);
            var brass = Finish(206, 154, 87, .62f, .59f);
            var lining = Finish(87, 40, 45, 0, .28f);
            var walnut = Finish(78, 44, 34, .03f, .3f);
            var alabaster = Finish(253, 218, 164, 0, .4f, new Color(1.34f, .83f, .46f));
            var floor = Finish(142, 113, 96, .02f, .48f);
            if (FloorMarbleTexture && floor.HasProperty("_BaseMap"))
                floor.SetTexture("_BaseMap", FloorMarbleTexture);
            var shop = new ArchitecturalProfiles();
            shop.Panel(floor, new Vector3(0, -.16f, 0), new Vector3(12, 9, .1f), .04f, .006f, Quaternion.Euler(-90, 0, 0));
            void Plinth(Material mat, float radius, float bottom, float top, float roll) =>
                shop.Rod(mat, Vector3.up * bottom, Vector3.up * top, radius, roll, 112, 4);
            Plinth(bronze, .659f, -.11f, -.078f, .009f);
            Plinth(brass, .636f, -.078f, -.068f, .003f);
            Plinth(walnut, .614f, -.068f, -.032f, .008f);
            Plinth(brass, .618f, -.032f, -.022f, .004f);
            Plinth(baize, .607f, -.022f, 0, .01f);

            // Offset the rear wall for parallax on the off-centre camera.
            const float bay = .34f;
            // The velvet is pleated in section and drawn slightly tighter at
            // the heading. The outer folds tuck into the two lamp jambs.
            const int bays = 15, samples = bays * 20;
            var hem = new Vector3[samples + 1];
            var head = new Vector3[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples, x = Mathf.Lerp(-1.18f, 1.18f, t);
                float a = Mathf.PI * 2 * bays * t + Mathf.Sin(t * 14) * .32f;
                float z = -1.65f + .22f * x * x;
                float fold = Mathf.Sin(a) - .21f * Mathf.Cos(2 * a);
                hem[i] = new Vector3(x + bay, -.1f, z + .036f * fold);
                head[i] = new Vector3(x + bay, 3.8f, z + .026f * fold);
            }
            shop.Drape(lining, hem, head);
            foreach (int side in new[] { -1, 1 })
            {
                Quaternion slope = Quaternion.Euler(0, -side * 19f, 0);
                Vector3 At(float x, float y, float z) => new Vector3(bay + side * 1.26f, 0, -1.33f)
                    + slope * new Vector3(side * x, y, z);
                shop.Panel(walnut, At(2.07f, 1.74f, -.105f), new Vector3(4.5f, 3.7f, .19f), .072f, .022f, slope);
                shop.Panel(bronze, At(2.07f, .005f, .015f), new Vector3(4.5f, .23f, .06f), .026f, .009f, slope);
                shop.Panel(brass, At(2.07f, .126f, .018f), new Vector3(4.5f, .012f, .045f), .004f, .003f, slope);
                shop.Panel(bronze, At(0, 1.74f, .015f), new Vector3(.35f, 3.7f, .133f), .07f, .033f, slope);
                foreach (float x in new[] { -.139f, .139f })
                    shop.Rod(brass, At(x, -.11f, .082f), At(x, 3.5f, .082f), .008f);
                shop.Panel(brass, At(0, 1.32f, .094f), new Vector3(.133f, 1.35f, .038f), .065f, .01f, slope, 10);
                shop.Rod(alabaster, At(0, .79f, .157f), At(0, 1.85f, .157f), .036f, .01f, 32);
                foreach (float y in new[] { .758f, 1.882f })
                {
                    shop.Rod(brass, At(0, y - .036f, .157f), At(0, y + .036f, .157f), .047f, .008f, 32);
                    shop.Rod(bronze, At(0, y, .11f), At(0, y, .157f), .022f);
                }
            }
            shop.Install(_portraitStudio, "Velvet drop, opal lamps and stepped dais", false);
            // Grazing light over the folds rather than a second full-scene fill.
            var lamp = new GameObject("Valance wash").AddComponent<Light>();
            lamp.transform.SetParent(_portraitStudio, false);
            lamp.transform.localPosition = new Vector3(.13f, 2.45f, -.42f);
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -1.25f, -1.1f));
            lamp.type = LightType.Spot;
            lamp.color = new Color(1, .78f, .6f);
            lamp.intensity = 5.8f;
            lamp.range = 3.4f;
            lamp.spotAngle = 96;
            lamp.innerSpotAngle = 48;
            lamp.shadows = LightShadows.None;

            var bounce = new GameObject("Dais fill").AddComponent<Light>();
            bounce.transform.SetParent(_portraitStudio, false);
            bounce.transform.localPosition = new Vector3(.04f, .51f, .93f);
            bounce.transform.localRotation = Quaternion.LookRotation(new Vector3(-.04f, -.39f, -.93f));
            bounce.type = LightType.Spot;
            bounce.color = new Color(.86f, .92f, 1);
            bounce.intensity = .82f;
            bounce.range = 2.15f;
            bounce.spotAngle = 54;
            bounce.innerSpotAngle = 31;
            bounce.shadows = LightShadows.None;
        }

        // Fit to the 1760 mm crest of the actual swept-back hairstyle.
        // The socket follows the head, not the stationary turntable pivot.
        private static void FitHeadwear(Transform hat, string style)
        {
            (float height, float forward, float width, float depth) = style switch
            {
                "hat_tinfoil" => (.019f, .014f, 1.04f, 1.06f),
                "hat_chef" => (.016f, .009f, 1.065f, 1.17f),
                "hat_cowboy" => (.026f, .019f, 1.04f, 1.15f),
                "hat_traffic_cone" => (.048f, .022f, 1f, 1.06f),
                "hat_crown" => (.054f, .027f, .85f, .88f),
                "hat_ushanka" => (.004f, .006f, .87f, .94f),
                "hat_pirate" => (.019f, .008f, 1f, 1f),
                "hat_frog_head" => (.009f, .004f, 1f, 1f),
                _ => (0f, 0f, 1f, 1f)
            };
            hat.localPosition = new Vector3(0, height, forward);
            hat.localScale = new Vector3(width, 1, depth);
        }

        // Head albedo is a coloured scan; the hands have no base texture.
        // Set matching *relative* scan gains, not a second coat of skin colour.
        private void MatchPortraitSkin(GameAppearance look)
        {
            Color fair = ((Color)GameAppearance.Skins[0].Swatch).linear;
            Color selected = look.SkinColor.linear;
            Color relative = new Color(selected.r / fair.r, selected.g / fair.g, selected.b / fair.b);
            var head = FindChildRecursive(HeroModelInstance.transform, "Hero90s_HeadBust_4K");
            var face = head ? head.GetComponent<SkinnedMeshRenderer>() : null;
            if (Application.isPlaying && face && look.SkinIndex != 0 && face.sharedMesh != _portraitScan)
            {
                _portraitScan = null;
                if (face.sharedMesh && face.sharedMesh.isReadable)
                {
                    _portraitScan = head.gameObject.AddComponent<ProfileResources>().Own(Instantiate(face.sharedMesh));
                    var p = _portraitScan.vertices;
                    _complexion = new byte[p.Length];
                    _tints = new Color32[p.Length];
                    for (int i = 0; i < p.Length; ++i)
                    {
                        // This scan contains both the collar and the face.
                        // Leave the collar, tie knot and crest of hair untinted.
                        float neck = Mathf.InverseLerp(1.451f, 1.471f, p[i].y);
                        float hair = Mathf.InverseLerp(1.716f, 1.655f, p[i].y);
                        _complexion[i] = (byte)Mathf.RoundToInt(255 * neck * hair);
                    }
                    face.sharedMesh = _portraitScan;
                    _lastTone = -1;
                }
            }
            if (_portraitScan && face && face.sharedMesh == _portraitScan)
            {
                if (_lastTone != look.SkinIndex)
                {
                    for (int i = 0; i < _tints.Length; ++i)
                        _tints[i] = Color.LerpUnclamped(Color.white, relative, _complexion[i] / 255f);
                    _portraitScan.colors32 = _tints;
                    _lastTone = look.SkinIndex;
                }
                Set("Hero90s_HeadBust_4K", new Color(1.52f, 1.5f, 1.46f));
            }
            else Set("Hero90s_HeadBust_4K", new Color(1.52f, 1.5f, 1.46f) * relative);
            Set("Hero90s_Shirt_Ext", new Color(.42f, .416f, .405f));
            Set("Hero90s_Tie_Ext", new Color(.053f, .046f, .053f));
            Set("Hero90s_Trousers_4K", new Color(1.28f, 1.28f, 1.28f));
            Set("MODULE_Hand_L", new Color(.41f, .214f, .139f) * relative);
            Set("MODULE_Hand_R", new Color(.41f, .214f, .139f) * relative);
            void Set(string name, Color multiplier)
            {
                var node = FindChildRecursive(HeroModelInstance.transform, name);
                var r = node ? node.GetComponentInChildren<Renderer>(true) : null;
                if (!r || !r.sharedMaterial) return;
                var m = r.sharedMaterial;
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block, 0);
                if (m.HasProperty("baseColorFactor")) block.SetVector("baseColorFactor", multiplier);
                if (m.HasProperty("_BaseColor")) block.SetColor("_BaseColor", multiplier.gamma);
                r.SetPropertyBlock(block, 0);
            }
        }

        // The tailored inserts sit 7 to 17 mm behind the scanned collar.
        // Match the chest curve at the junction, taper back inside the collar
        // above it and preserve the original rig, UVs and imported prefab.
        private void FitPlacket(string part, bool tie)
        {
            var node = FindChildRecursive(HeroModelInstance.transform, part);
            if (!node || !node.TryGetComponent<SkinnedMeshRenderer>(out var shirt)) return;
            Mesh source = shirt.sharedMesh;
            if (!source || !source.isReadable || source.name != part) return;
            var fit = node.gameObject.AddComponent<ProfileResources>().Own(Instantiate(source));
            var vertices = fit.vertices;
            for (int i = 0; i < vertices.Length; ++i)
            {
                Vector3 v = vertices[i];
                float across = Mathf.Abs(v.x);
                float y = Mathf.Lerp(1.185f, tie ? 1.426f : 1.421f, Mathf.InverseLerp(1.185f, tie ? 1.372f : 1.375f, v.y));
                float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.202f, 1.313f, y));
                float fold = Mathf.InverseLerp(1.362f, 1.425f, y);
                if (tie)
                {
                    v.x *= 1.082f - .74f * fold * fold;
                    float ridge = Mathf.Clamp01(1 - across / .022f);
                    v.z += (.009f + .0021f * ridge * ridge) * rise - .003f * fold - .022f * Mathf.Pow(fold, 5);
                }
                else
                {
                    float tuck = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.043f, .067f, across));
                    v.z += (.009f + across * across * 6.55f) * rise * tuck
                        - .027f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.358f, 1.42f, y));
                }
                v.y = y;
                vertices[i] = v;
            }
            fit.vertices = vertices;
            fit.RecalculateNormals();
            fit.RecalculateTangents();
            fit.RecalculateBounds();
            shirt.sharedMesh = fit;
        }

        private void BindPortraitBones()
        {
            Transform Bone(string name, out Quaternion rest)
            {
                var t = FindChildRecursive(HeroModelInstance.transform, name);
                rest = t ? t.localRotation : Quaternion.identity;
                return t;
            }
            if (Application.isPlaying)
            {
                FitPlacket("Hero90s_Shirt_Ext", false);
                FitPlacket("Hero90s_Tie_Ext", true);
            }
            _chest = Bone("Chest", out _chestRest);
            _leftArm = Bone("LeftUpperArm", out _leftRest);
            _rightArm = Bone("RightUpperArm", out _rightRest);
            _leftSleeve = Bone("LeftLowerArm", out _leftFold);
            _rightSleeve = Bone("RightLowerArm", out _rightFold);
            _portraitYaw = _yawDeg;
            _turnFollow = 0f;
            _portraitHead = Bone("Head", out _headRest);
            var head = _portraitHead;
            if (!head) return;
            if (SocketHat && SocketHat.parent == HeroModelInstance.transform) SocketHat.SetParent(head, true);
            if (SocketEyewear && SocketEyewear.parent == HeroModelInstance.transform) SocketEyewear.SetParent(head, true);
        }

        private void UpdatePortrait(float dt)
        {
            if (_showingWeaponPreview || !_chest || !_leftArm || !_rightArm || !_leftSleeve || !_rightSleeve) return;
            if (_shoeContact && _contactQuad && WardrobeCamera)
            {
                var shade = new RenderParams(_shoeContact) { camera = WardrobeCamera };
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 foot = new Vector3(.108f * side, .001f, .019f);
                    var patch = Matrix4x4.TRS(foot, Quaternion.Euler(90, 0, 0), new Vector3(.229f, .48f, 1));
                    Graphics.RenderMesh(shade, _contactQuad, 0, TurntableRoot.localToWorldMatrix * patch);
                }
            }
            _breath += dt * 1.58f;
            // The feet rotate with the dais. Let the shoulders and gaze
            // settle independently, without turning the preview camera.
            float turn = Mathf.DeltaAngle(_portraitYaw, _yawDeg);
            _portraitYaw = _yawDeg;
            float rate = dt > .0001f ? Mathf.Clamp(turn / (115f * dt), -1f, 1f) : 0f;
            _turnFollow = Mathf.Lerp(_turnFollow, rate, 1f - Mathf.Exp(-8f * dt));
            float lift = Mathf.Sin(_breath), shift = Mathf.Sin(_breath * .57f);
            _chest.localRotation = _chestRest * Quaternion.Euler(-.85f * lift, 1.65f * shift, .45f + .55f * shift);
            _chest.rotation = Quaternion.AngleAxis(-3f * _turnFollow, TurntableRoot.up) * _chest.rotation;
            if (_portraitHead)
            {
                _portraitHead.localRotation = _headRest;
                float glance = 5f * Mathf.Sin(_breath * .72f + .42f) - 6.5f * _turnFollow;
                var nod = Quaternion.AngleAxis(1.7f * Mathf.Sin(_breath - .68f), TurntableRoot.right);
                _portraitHead.rotation = Quaternion.AngleAxis(glance, TurntableRoot.up) * nod * _portraitHead.rotation;
            }

            void Ease(Transform arm, Quaternion rest, Transform sleeve, Quaternion fold, float bend)
            {
                arm.localRotation = rest;
                float sign = Mathf.Sign(TurntableRoot.InverseTransformPoint(arm.position).x);
                float swing = sign * (3.4f * _turnFollow + 1.4f * shift);
                arm.rotation = Quaternion.AngleAxis(swing, TurntableRoot.right)
                    * Quaternion.AngleAxis(-sign * (7.9f - .85f * lift), TurntableRoot.forward) * arm.rotation;
                sleeve.localRotation = fold;
                float flex = bend + 1.65f * Mathf.Sin(_breath - sign * .72f) + 2.5f * Mathf.Abs(_turnFollow);
                sleeve.rotation = Quaternion.AngleAxis(-flex, TurntableRoot.right) * sleeve.rotation;
            }
            Ease(_leftArm, _leftRest, _leftSleeve, _leftFold, 11f);
            Ease(_rightArm, _rightRest, _rightSleeve, _rightFold, 6f);
        }
    }
}
