using System;
using System.IO;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    [Serializable]
    public struct AppearancePreset
    {
        public string NameRu;
        public string NameEn;
        public Color32 Swatch;
        public string AssetName;

        public AppearancePreset(string nameRu, string nameEn, byte r, byte g, byte b, string assetName = null)
        {
            NameRu = nameRu;
            NameEn = nameEn;
            Swatch = new Color32(r, g, b, 255);
            AssetName = assetName;
        }

        public string DisplayName => LocalizationDB.T(NameRu, NameEn);
    }

    /// <summary>
    /// Full Floor 1 character customization model:
    /// 6 skin tones, 8 1990s blazer colors, 8 eye / 3D eyewear styles, 9 hats.
    /// Saved as character.json in the active profile and packed into 16 bits for LAN co-op.
    /// </summary>
    [Serializable]
    public sealed class GameAppearance
    {
        public const int SkinCount = 6;
        public const int OutfitCount = 8;
        public const int EyeCount = 8;
        public const int HatCount = 9;

        public static readonly AppearancePreset[] Skins =
        {
            new AppearancePreset("Светлая", "Fair", 232, 194, 166),
            new AppearancePreset("Загорелая", "Tanned", 208, 158, 122),
            new AppearancePreset("Смуглая", "Swarthy", 172, 120, 86),
            new AppearancePreset("Оливковая", "Olive", 214, 182, 142),
            new AppearancePreset("Тёмная", "Deep", 112, 74, 52),
            new AppearancePreset("Офисная бледность", "Office Pale", 236, 224, 214)
        };

        public static readonly AppearancePreset[] Outfits =
        {
            new AppearancePreset("Малиновый 90-х", "90s Crimson", 152, 22, 34),
            new AppearancePreset("Чёрный кашемир", "Black Cashmere", 32, 34, 40),
            new AppearancePreset("Синий дипломат", "Diplomat Navy", 35, 75, 142),
            new AppearancePreset("Изумрудный коммерс", "Emerald Founder", 31, 110, 74),
            new AppearancePreset("Белый «Курорт-98»", "Resort-98 White", 234, 228, 214),
            new AppearancePreset("Бордовый бархат", "Burgundy Velvet", 108, 24, 44),
            new AppearancePreset("Рыжий вельвет", "Rust Corduroy", 166, 86, 38),
            new AppearancePreset("Серый «Совет»", "Boardroom Grey", 96, 102, 112)
        };

        // In outfit order: crimson, cashmere, navy, emerald, linen, velvet, corduroy, grey.
        private static readonly float[] WardrobeBlazerRoughness =
            { 0.72f, 0.88f, 0.62f, 0.54f, 0.82f, 0.68f, 0.86f, 0.76f };

        public static readonly AppearancePreset[] Eyes =
        {
            new AppearancePreset("Карие", "Brown", 92, 56, 34),
            new AppearancePreset("Голубые", "Blue", 76, 154, 218),
            new AppearancePreset("Зелёные", "Green", 64, 164, 96),
            new AppearancePreset("Красные", "Bloodshot Red", 218, 52, 48),
            new AppearancePreset("Авиаторы 90-х", "90s Aviators", 196, 156, 74, "eye_aviators"),
            new AppearancePreset("Тёмные «Матрица»", "Matrix Shades", 24, 26, 30, "eye_matrix"),
            new AppearancePreset("Очки бухгалтера", "Accountant Glasses", 164, 156, 142, "eye_accountant"),
            new AppearancePreset("Пиксельные", "Pixel Shades", 32, 32, 36, "eye_dealwithit")
        };

        public static readonly AppearancePreset[] Hats =
        {
            new AppearancePreset("Без шляпы", "No Hat", 96, 84, 70),
            new AppearancePreset("Шапка из фольги", "Tinfoil Hat", 198, 206, 214, "hat_tinfoil"),
            new AppearancePreset("Ушанка 90-х", "90s Ushanka", 118, 86, 62, "hat_ushanka"),
            new AppearancePreset("Корона Бургер-Босса", "Burger-Boss Crown", 224, 176, 56, "hat_crown"),
            new AppearancePreset("Дорожный конус", "Traffic Cone", 234, 102, 28, "hat_traffic_cone"),
            new AppearancePreset("Ковбойская шляпа", "Cowboy Hat", 138, 88, 50, "hat_cowboy"),
            new AppearancePreset("Колпак повара", "Chef Toque", 242, 238, 230, "hat_chef"),
            new AppearancePreset("Пиратская треуголка", "Pirate Tricorne", 46, 36, 34, "hat_pirate"),
            new AppearancePreset("Джаба-жаба на голове", "Jaba-Frog on Head", 86, 172, 74, "hat_frog_head")
        };

        [SerializeField] private int skinIndex;
        [SerializeField] private int outfitIndex;
        [SerializeField] private int eyeIndex;
        [SerializeField] private int hatIndex;

        public int SkinIndex
        {
            get => skinIndex;
            set => skinIndex = Mathf.Clamp(value, 0, SkinCount - 1);
        }

        public int OutfitIndex
        {
            get => outfitIndex;
            set => outfitIndex = Mathf.Clamp(value, 0, OutfitCount - 1);
        }

        public int EyeIndex
        {
            get => eyeIndex;
            set => eyeIndex = Mathf.Clamp(value, 0, EyeCount - 1);
        }

        public int HatIndex
        {
            get => hatIndex;
            set => hatIndex = Mathf.Clamp(value, 0, HatCount - 1);
        }

        public Color SkinColor => Skins[SkinIndex].Swatch;
        public Color OutfitColor => Outfits[OutfitIndex].Swatch;

        public Color LapelColor
        {
            get
            {
                if (OutfitIndex == 1) return new Color32(46, 48, 56, 255);
                if (OutfitIndex == 4) return new Color32(206, 198, 182, 255);
                Color c = OutfitColor;
                return new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, 1f);
            }
        }

        public Color EyeIrisColor => EyeIndex < 4 ? (Color)Eyes[EyeIndex].Swatch : (Color)new Color32(84, 54, 34, 255);
        public string EyewearAsset => Eyes[EyeIndex].AssetName;
        public string HatAsset => Hats[HatIndex].AssetName;
        public bool HasEyewear => !string.IsNullOrEmpty(EyewearAsset);

        /// <summary>
        /// Multiplicative skin tint applied over default Fair FPS hands albedo.
        /// </summary>
        public Color FpsSkinTint
        {
            get
            {
                if (SkinIndex == 0) return Color.white;
                Color s = SkinColor;
                Color baseSkin = Skins[0].Swatch;
                return new Color(
                    Mathf.Clamp(s.r / Mathf.Max(0.01f, baseSkin.r), 0.25f, 1.35f),
                    Mathf.Clamp(s.g / Mathf.Max(0.01f, baseSkin.g), 0.25f, 1.35f),
                    Mathf.Clamp(s.b / Mathf.Max(0.01f, baseSkin.b), 0.25f, 1.35f),
                    1f);
            }
        }

        public int Pack() =>
            (SkinIndex & 0xF) |
            ((OutfitIndex & 0xF) << 4) |
            ((EyeIndex & 0xF) << 8) |
            ((HatIndex & 0xF) << 12);

        public static GameAppearance Unpack(int packed)
        {
            return new GameAppearance
            {
                SkinIndex = packed & 0xF,
                OutfitIndex = (packed >> 4) & 0xF,
                EyeIndex = (packed >> 8) & 0xF,
                HatIndex = (packed >> 12) & 0xF
            };
        }

        public GameAppearance Clone()
        {
            return new GameAppearance
            {
                SkinIndex = SkinIndex,
                OutfitIndex = OutfitIndex,
                EyeIndex = EyeIndex,
                HatIndex = HatIndex
            };
        }

        public void CopyFrom(GameAppearance other)
        {
            if (other == null) return;
            SkinIndex = other.SkinIndex;
            OutfitIndex = other.OutfitIndex;
            EyeIndex = other.EyeIndex;
            HatIndex = other.HatIndex;
        }

        public void Randomize(System.Random rng = null)
        {
            if (rng == null)
            {
                SkinIndex = UnityEngine.Random.Range(0, SkinCount);
                OutfitIndex = UnityEngine.Random.Range(0, OutfitCount);
                EyeIndex = UnityEngine.Random.Range(0, EyeCount);
                HatIndex = UnityEngine.Random.Range(0, HatCount);
            }
            else
            {
                SkinIndex = rng.Next(SkinCount);
                OutfitIndex = rng.Next(OutfitCount);
                EyeIndex = rng.Next(EyeCount);
                HatIndex = rng.Next(HatCount);
            }
        }

        public static GameAppearance Current { get; private set; } = new GameAppearance();
        public static event Action<GameAppearance> OnAppearanceChanged;

        public static string SavePath => Path.Combine(GameProfile.DataPath, "character.json");

        public static void NotifyChanged()
        {
            OnAppearanceChanged?.Invoke(Current);
        }

        public static void LoadFromDisk()
        {
            var appearance = new GameAppearance();
            try
            {
                string path = SavePath;
                if (File.Exists(path))
                {
                    appearance.CopyFrom(JsonUtility.FromJson<GameAppearance>(File.ReadAllText(path)));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameAppearance] Failed to load character.json: {ex.Message}");
            }

            Current = appearance;
            NotifyChanged();
        }

        public void SaveToDisk()
        {
            try
            {
                string path = SavePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(path, JsonUtility.ToJson(this, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameAppearance] Failed to save character.json: {ex.Message}");
            }

            if (ReferenceEquals(this, Current))
            {
                NotifyChanged();
            }
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        // glTFast URP ShaderGraph PBR / SpecGloss properties (used by Hero90s_Unity.glb & fps_hands_*.glb)
        private static readonly int GltfBaseColorFactorId = Shader.PropertyToID("baseColorFactor");
        private static readonly int GltfBaseColorTextureId = Shader.PropertyToID("baseColorTexture");
        private static readonly int GltfDiffuseFactorId = Shader.PropertyToID("diffuseFactor");

        /// <summary>
        /// Tints all matching URP / glTFast materials on a 3D Hero rig (Hero90s_Unity.glb or fallback)
        /// for skin, blazer, lapels, and eye irises.
        /// Note: Tex_Hero_Blazer / Tex_Hero_Lapel / Tex_Hero_Skin / Tex_Hero_Iris are verified neutral grayscale
        /// fabrics/albedos (meanRGB ~220/209/246/141), so preserving textures while tinting baseColorFactor & _BaseColor
        /// renders vibrant White «Курорт-98», Emerald, Navy, and Crimson with full cloth weave detail.
        /// </summary>
        public void ApplyMaterialsToCharacter(GameObject characterRoot) =>
            ApplyCharacterMaterials(characterRoot, false, null, null);

        public void ApplyWardrobeMaterialsToCharacter(GameObject characterRoot, Transform hatSocket, Transform eyewearSocket) =>
            ApplyCharacterMaterials(characterRoot, true, hatSocket, eyewearSocket);

        private void ApplyCharacterMaterials(GameObject characterRoot, bool wardrobePreview, Transform hatSocket, Transform eyewearSocket)
        {
            if (characterRoot == null) return;
            var renderers = characterRoot.GetComponentsInChildren<Renderer>(true);
            Color skin = SkinColor;
            Color blazer = OutfitColor;
            Color lapel = LapelColor;
            // Tex_Hero_Iris has mid-grey luminance (~0.55), so boost iris tint slightly for clear eye color readability.
            Color rawIris = EyeIrisColor;
            Color iris = new Color(
                Mathf.Clamp01(rawIris.r * 1.25f),
                Mathf.Clamp01(rawIris.g * 1.25f),
                Mathf.Clamp01(rawIris.b * 1.25f),
                1f);

            foreach (var r in renderers)
            {
                if (r == null) continue;
                // Mounted accessories have their own finishes (e.g. PirateCrimsonCockade is not blazer cloth).
                if ((hatSocket != null && r.transform.IsChildOf(hatSocket)) ||
                    (eyewearSocket != null && r.transform.IsChildOf(eyewearSocket))) continue;
                var mats = r.materials;
                var tint = new MaterialPropertyBlock();
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    r.GetPropertyBlock(tint, i);
                    string cleanName = StripInstanceSuffix(m.name);
                    string n = cleanName.ToLowerInvariant();

                    if (n == "mat_hero_shirt")
                    {
                        var shirtCol = new Color(0.95f, 0.94f, 0.91f, 1f);
                        SetMaterialColor(m, tint, shirtCol);
                        ApplyDirectMaterialColor(m, shirtCol);
                        r.SetPropertyBlock(tint, i);
                    }
                    if (n.Contains("shirt") || n.Contains("collar") || n.Contains("cuff") ||
                        n.Contains("pocket") || n.Contains("tie") || n.Contains("button") ||
                        n.Contains("gold") || n.Contains("trouser") || n.Contains("shoe") ||
                        n.Contains("hair") || n.Contains("sclera") || n.Contains("pupil")) continue;

                    if (string.Equals(cleanName, "Mat_Hero_Skin", StringComparison.OrdinalIgnoreCase) ||
                        n.Contains("skin") || n.Contains("face") || n.Contains("head_skin") || n.Contains("hand"))
                    {
                        SetMaterialColor(m, tint, skin);
                        ApplyDirectMaterialColor(m, skin);
                    }
                    else if (string.Equals(cleanName, "Mat_Hero_Lapel", StringComparison.OrdinalIgnoreCase) ||
                             n.Contains("lapel"))
                    {
                        SetMaterialColor(m, tint, lapel);
                        ApplyDirectMaterialColor(m, lapel);
                        if (wardrobePreview) SetClothRoughness(m, tint, WardrobeBlazerRoughness[OutfitIndex] - 0.18f);
                    }
                    else if (string.Equals(cleanName, "Mat_Hero_Blazer", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(cleanName, "Material_0.001", StringComparison.OrdinalIgnoreCase) ||
                             n.Contains("blazer") || n.Contains("crimson") || n.Contains("jacket") ||
                             n.Contains("sleeve") || n.Contains("suit") || n.Contains("coat"))
                    {
                        if (string.Equals(cleanName, "Material_0.001", StringComparison.OrdinalIgnoreCase))
                        {
                            if (m.HasProperty(GltfBaseColorTextureId)) m.SetTexture(GltfBaseColorTextureId, Texture2D.whiteTexture);
                            if (m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, Texture2D.whiteTexture);
                            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
                        }
                        SetMaterialColor(m, tint, blazer);
                        ApplyDirectMaterialColor(m, blazer);
                        if (wardrobePreview)
                            SetClothRoughness(m, tint, WardrobeBlazerRoughness[OutfitIndex]);
                        else if (OutfitIndex == 0)
                            SetClothRoughness(m, tint, 0.80f);
                    }
                    else if (string.Equals(cleanName, "Mat_Hero_Iris", StringComparison.OrdinalIgnoreCase) ||
                             n.Contains("iris") || n.Contains("eye_color"))
                    {
                        SetMaterialColor(m, tint, iris);
                        ApplyDirectMaterialColor(m, iris);
                    }
                    else continue;
                    r.SetPropertyBlock(tint, i);
                }
            }
        }

        /// <summary>
        /// Tints first-person hands skin, nails, and blazer cuffs/sleeves cleanly to match current customization.
        /// </summary>
        public void ApplyMaterialsToFpsHands(GameObject fpsHandsRoot)
        {
            if (fpsHandsRoot == null) return;
            var renderers = fpsHandsRoot.GetComponentsInChildren<Renderer>(true);
            Color skinDirect = SkinColor;
            Color nailColor = Color.Lerp(skinDirect, new Color(0.95f, 0.78f, 0.74f, 1f), 0.35f);
            Color blazer = OutfitColor;
            Color lapel = LapelColor;

            foreach (var r in renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                var tint = new MaterialPropertyBlock();
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    r.GetPropertyBlock(tint,i);
                    string n = StripInstanceSuffix(m.name).ToLowerInvariant();

                    if (n.Contains("nail"))
                    {
                        // fps_hands_*.glb nails have no albedo texture; tint directly instead of multiplicative white.
                        SetMaterialColor(m, tint, nailColor);
                    }
                    else if (n.Contains("skin") || n.Contains("hand") || n.Contains("finger"))
                    {
                        var albedo = m.HasProperty(GltfBaseColorTextureId) ? m.GetTexture(GltfBaseColorTextureId) : null;
                        if (albedo != null && albedo.name == "fps_skin_baked_albedo")
                        {
                            // The belt hand already contains the fair studio complexion and crease blush.
                            // Tint relative to fair in linear space, keeping the baked details for every preset.
                            Color fair = ((Color)Skins[0].Swatch).linear;
                            Color selected = skinDirect.linear;
                            tint.SetVector(GltfBaseColorFactorId, new Vector4(
                                selected.r / fair.r, selected.g / fair.g, selected.b / fair.b, 1f));
                        }
                        else
                        {
                            if (m.HasProperty(GltfBaseColorTextureId)) tint.SetTexture(GltfBaseColorTextureId, Texture2D.whiteTexture);
                            if (m.HasProperty(BaseMapId)) tint.SetTexture(BaseMapId, Texture2D.whiteTexture);
                            SetMaterialColor(m, tint, skinDirect);
                        }
                        if (m.HasProperty("roughnessFactor")) tint.SetFloat("roughnessFactor", 0.72f);
                        if (m.HasProperty("metallicFactor")) tint.SetFloat("metallicFactor", 0f);
                        if (m.HasProperty("_Smoothness")) tint.SetFloat("_Smoothness", 0.28f);
                    }
                    else if (n.Contains("lapel") || n.Contains("cuff_trim"))
                    {
                        SetMaterialColor(m, tint, lapel);
                    }
                    else if (n.Contains("crimson") || n.Contains("sleeve") || n.Contains("blazer") || n.Contains("jacket"))
                    {
                        SetMaterialColor(m, tint, blazer);
                    }
                    else continue;
                    r.SetPropertyBlock(tint,i);
                }
            }
        }

        private static void SetClothRoughness(Material material, MaterialPropertyBlock block, float roughness)
        {
            if (material.HasProperty("roughnessFactor"))
            {
                material.SetFloat("roughnessFactor", roughness);
                block.SetFloat("roughnessFactor", roughness);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 1f - roughness);
                block.SetFloat("_Smoothness", 1f - roughness);
            }
        }

        private static string StripInstanceSuffix(string matName)
        {
            if (string.IsNullOrEmpty(matName)) return string.Empty;
            const string suffix = " (Instance)";
            return matName.EndsWith(suffix, StringComparison.Ordinal)
                ? matName.Substring(0, matName.Length - suffix.Length)
                : matName;
        }

        private static void SetMaterialColor(Material m, MaterialPropertyBlock tint, Color col)
        {
            if (m == null) return;
            // Linear glTF factors are vectors, not color properties with automatic sRGB conversion.
            if (m.HasProperty(GltfBaseColorFactorId))
                tint.SetVector(GltfBaseColorFactorId, col.linear);
            if (m.HasProperty(GltfDiffuseFactorId))
                tint.SetVector(GltfDiffuseFactorId, col.linear);
            if (m.HasProperty(BaseColorId))
                tint.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId))
                tint.SetColor(ColorId, col);
        }

        private static void ApplyDirectMaterialColor(Material m, Color col)
        {
            if (m == null) return;
            if (m.HasProperty(GltfBaseColorFactorId))
                m.SetVector(GltfBaseColorFactorId, col.linear);
            if (m.HasProperty(GltfDiffuseFactorId))
                m.SetVector(GltfDiffuseFactorId, col.linear);
            if (m.HasProperty(BaseColorId))
                m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId))
                m.SetColor(ColorId, col);
        }
    }
}
