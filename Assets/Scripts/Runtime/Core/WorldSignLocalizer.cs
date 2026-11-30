using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Live-localizes ALL 3D world signage (WorldSpace decal banners, door plaques, quarantine barriers,
    /// KYC barricade GLB materials/hologram/placards, and WorldSpace Text/TextMesh signs) instantly whenever
    /// LocalizationDB switches between RU, EN, and 简体中文 — preserving baked GPU lightmaps 100%.
    /// </summary>
    public class WorldSignLocalizer : MonoBehaviour
    {
        public static WorldSignLocalizer Instance { get; private set; }

        private struct DecalEntry
        {
            public RawImage Image;
            public string Key;
            public Texture OrigRu;
        }

        private struct MatEntry
        {
            public Material Mat;
            public string BaseKey;
            public bool OriginalIsEn;
            public string[] BaseProps;
            public Texture[] OrigBaseTexs;
            public string[] EmissiveProps;
            public Texture[] OrigEmissiveTexs;
        }

        private struct WorldTextEntry
        {
            public Text UiText;
            public TextMesh MeshText;
            public TMPro.TextMeshPro Plate;
            public TMPro.TMP_FontAsset PlateFont;
            public string OrigText;
            public Font OrigFont;
        }

        private readonly List<DecalEntry> _decals = new List<DecalEntry>();
        private readonly List<MatEntry> _mats = new List<MatEntry>();
        private readonly List<WorldTextEntry> _texts = new List<WorldTextEntry>();
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private TMPro.TMP_FontAsset _chinesePlateFont;
        private bool _scanned;

        private static readonly string[] LocalizedDecalKeys =
        {
            "decal_arcana_banner",
            "decal_door_tech",
            "decal_door_service",
            "decal_quarantine_glass",
            "decal_poster_moscow_city",
            "decal_poster_option"
        };

        private static readonly (string MatchToken, string BaseKey, bool OriginalIsEn)[] GlbSignRules =
        {
            ("Holo_KYC_Text",   "kyc_holo_text",        false),
            ("holo_kyc_text",   "kyc_holo_text",        false),
            ("Barricade_Front", "kyc_barricade_front",  false),
            ("barricade_front", "kyc_barricade_front",  false),
            ("Placard_Tokens",  "kyc_placard_tokens",   false),
            ("placard_tokens",  "kyc_placard_tokens",   false),
            ("Placard_Access",  "kyc_placard_access",   true),
            ("placard_access",  "kyc_placard_access",   true),
            ("Placard_Unban",   "kyc_placard_unban",    true),
            ("placard_unban",   "kyc_placard_unban",    true),
            ("BrassNameplateHRTaro", "hr_nameplate",    false),
            ("nameplate_albedo",     "hr_nameplate",    false),
        };

        private static readonly Dictionary<string, (string En, string Zh)> WorldTextOverrides = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            { "ВЫХОД", ("EXIT", "出口") },
            { "ЛЕСТНИЦА", ("STAIRS", "楼梯") },
            { "<size=150%>↑ 01</size>\nЛЕСТНИЦА", ("<size=150%>↑ 01</size>\nSTAIRS", "<size=150%>↑ 01</size>\n楼梯") },
            { "РЕМОНТ", ("REPAIR", "检修") },
            { "HR  ВЕРОНИКА", ("HR  VERONIKA", "人事  维罗妮卡") },
            { "ТЕХ. ЧАСТЬ\nДОСТУП СБ", ("TECH SECTION\nSECURITY ACCESS", "技术区\n安保门禁") },
            { "ЭТАЖ 1   /   ОФИС «ЭНТРОПИК» ↗", ("FLOOR 1   /   ENTROPIC OFFICE ↗", "1楼   /   熵能办公区 ↗") },
            { "HR: ТАРО", ("HR: TAROT", "人事：塔罗") },
            { "ЭНТРОПИК БУФЕТ 24/7", ("ENTROPIC BUFFET 24/7", "熵能24小时食堂") },
            { "ТЕХНИЧЕСКАЯ ЧАСТЬ • ДОСТУП СБ", ("TECHNICAL SECTION • SEC PASS", "技术区 • 安保门禁") },
            { "ДОСТУП В ТЕХ. ЧАСТЬ ОТКРЫТ", ("TECH SECTION UNLOCKED", "技术区已解锁") },
            { "ТЕХНИЧЕСКАЯ ЧАСТЬ", ("TECHNICAL SECTION", "技术区") },
            { "ОФИС «ЭНТРОПИК»", ("«ENTROPIC» OFFICE", "「熵能」办公区") },
            { "ЗАКРЫТО: КАРАНТИН", ("TECHNICAL SECTION • SEC PASS", "技术区 • 安保门禁") },
            { "КАРАНТИН СНЯТ", ("TECH SECTION UNLOCKED", "技术区已解锁") },
            { "СЕРВЕРНАЯ", ("SERVER ROOM", "服务器机房") },
            { "ТЕХ. ПОМЕЩЕНИЕ", ("TECH ROOM", "技术机房") },
            { "СЛУЖЕБНЫЙ ВХОД", ("STAFF ONLY", "员工通道") },
            { "ОТДЕЛ КАДРОВ", ("HR DEPARTMENT", "人事部门") },
            { "ПЕРЕГОВОРНАЯ", ("MEETING ROOM", "会议室") },
            { "КАБИНЕТ ДИРЕКТОРА", ("CEO OFFICE", "总裁办公室") },
            { "ЛИФТОВОЙ ХОЛЛ", ("ELEVATOR LOBBY", "电梯厅") },
            { "ОХРАНА", ("SECURITY", "安保室") },
            { "БУФЕТ", ("BUFFET", "食堂") },
            { "СКЛАД", ("STORAGE", "储藏室") },
        };

        public static WorldSignLocalizer EnsureInScene()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<WorldSignLocalizer>();
            if (existing != null)
            {
                Instance = existing;
                Instance.InitializeAndApply();
                return Instance;
            }
            var go = new GameObject("WorldSignLocalizer");
            Instance = go.AddComponent<WorldSignLocalizer>();
            Instance.InitializeAndApply();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
            LocalizationDB.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
        }

        public void InitializeAndApply()
        {
            if (!_scanned)
            {
                ScanSceneSigns();
                _scanned = true;
            }
            ApplyLanguage(LocalizationDB.CurrentLanguage);
        }

        private void HandleLanguageChanged(string lang)
        {
            if (!_scanned)
            {
                ScanSceneSigns();
                _scanned = true;
            }
            ApplyLanguage(lang);
        }

        private void ScanSceneSigns()
        {
            _decals.Clear();
            _mats.Clear();
            _texts.Clear();

            // 1. WorldSpace Canvas RawImage decals & Text signs
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int c = 0; c < canvases.Length; c++)
            {
                var cv = canvases[c];
                if (cv == null || cv.renderMode != RenderMode.WorldSpace) continue;

                var raws = cv.GetComponentsInChildren<RawImage>(true);
                for (int i = 0; i < raws.Length; i++)
                {
                    var ri = raws[i];
                    if (ri == null || ri.texture == null) continue;
                    string texName = ri.texture.name;
                    for (int k = 0; k < LocalizedDecalKeys.Length; k++)
                    {
                        if (string.Equals(texName, LocalizedDecalKeys[k], StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ri.gameObject.name, LocalizedDecalKeys[k], StringComparison.OrdinalIgnoreCase))
                        {
                            _decals.Add(new DecalEntry
                            {
                                Image = ri,
                                Key = LocalizedDecalKeys[k],
                                OrigRu = ri.texture
                            });
                            break;
                        }
                    }
                }

                var txts = cv.GetComponentsInChildren<Text>(true);
                for (int i = 0; i < txts.Length; i++)
                {
                    var t = txts[i];
                    if (t == null || string.IsNullOrWhiteSpace(t.text)) continue;
                    _texts.Add(new WorldTextEntry { UiText = t, OrigText = t.text.Trim(), OrigFont = t.font });
                }
            }

            foreach (var plate in FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if (plate.name.EndsWith("Inscription",StringComparison.Ordinal))
                    _texts.Add(new WorldTextEntry { Plate=plate, PlateFont=plate.font, OrigText=plate.text });

            // 2. 3D TextMesh signs (e.g., desk nameplates, wall labels)
            var tms = FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < tms.Length; i++)
            {
                var tm = tms[i];
                if (tm == null || string.IsNullOrWhiteSpace(tm.text)) continue;
                _texts.Add(new WorldTextEntry { MeshText = tm, OrigText = tm.text.Trim(), OrigFont = tm.font });
            }

            // 3. 3D MeshRenderer materials (KYC barricade hologram, security shield, protest placards)
            var seenMats = new HashSet<Material>();
            var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null) continue;
                Material[] mats = Application.isPlaying ? rend.materials : rend.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || seenMats.Contains(mat)) continue;
                    Texture baseTex = GetMainTex(mat);
                    string matName = mat.name ?? "";
                    string texName = baseTex != null ? (baseTex.name ?? "") : "";
                    for (int k = 0; k < GlbSignRules.Length; k++)
                    {
                        var rule = GlbSignRules[k];
                        if (matName.IndexOf(rule.MatchToken, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            texName.IndexOf(rule.MatchToken, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            seenMats.Add(mat);
                            var basePropNames = new List<string>();
                            var baseTexList = new List<Texture>();
                            var emPropNames = new List<string>();
                            var emTexList = new List<Texture>();
                            string[] allProps = mat.GetTexturePropertyNames();
                            for (int p = 0; p < allProps.Length; p++)
                            {
                                string pn = allProps[p];
                                Texture t = mat.GetTexture(pn);
                                if (t == null) continue;
                                if (pn.IndexOf("Emiss", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    emPropNames.Add(pn);
                                    emTexList.Add(t);
                                }
                                else if (pn.IndexOf("Base", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         pn.IndexOf("Main", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         pn.IndexOf("Color", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         pn.IndexOf("Albedo", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    basePropNames.Add(pn);
                                    baseTexList.Add(t);
                                }
                            }
                            _mats.Add(new MatEntry
                            {
                                Mat = mat,
                                BaseKey = rule.BaseKey,
                                OriginalIsEn = rule.OriginalIsEn,
                                BaseProps = basePropNames.ToArray(),
                                OrigBaseTexs = baseTexList.ToArray(),
                                EmissiveProps = emPropNames.ToArray(),
                                OrigEmissiveTexs = emTexList.ToArray()
                            });
                            break;
                        }
                    }
                }
            }
        }

        private Texture2D LoadDecalTex(string fileName)
        {
            if (_texCache.TryGetValue(fileName, out var cached) && cached != null) return cached;
            var tex = RuntimeModelLoader.LoadTextureFromDiskOrResources("Decals", fileName);
            if (tex != null) _texCache[fileName] = tex;
            return tex;
        }

        public void ApplyLanguage(string lang)
        {
            bool isEn = string.Equals(lang, LocalizationDB.LangEn, StringComparison.OrdinalIgnoreCase);
            bool isZh = string.Equals(lang, LocalizationDB.LangZh, StringComparison.OrdinalIgnoreCase);
            string suffix = isZh ? "_zh.png" : (isEn ? "_en.png" : "_ru.png");

            // 1. Swap WorldSpace decal RawImages
            for (int i = 0; i < _decals.Count; i++)
            {
                var d = _decals[i];
                if (d.Image == null) continue;
                if (!isEn && !isZh)
                {
                    d.Image.texture = d.OrigRu;
                }
                else
                {
                    var loc = LoadDecalTex(d.Key + suffix);
                    d.Image.texture = loc != null ? loc : d.OrigRu;
                }
            }

            // 2. Swap 3D GLB sign materials (KYC hologram, barricade shield, protest placards)
            for (int i = 0; i < _mats.Count; i++)
            {
                var me = _mats[i];
                if (me.Mat == null) continue;
                bool useOrig = me.OriginalIsEn ? isEn : (!isEn && !isZh);
                Texture2D locTex = useOrig ? null : LoadDecalTex(me.BaseKey + suffix);
                Texture2D locEmTex = useOrig ? null : (LoadDecalTex(me.BaseKey + "_em" + suffix) ?? locTex);
                for (int p = 0; p < me.BaseProps.Length; p++)
                {
                    me.Mat.SetTexture(me.BaseProps[p], (!useOrig && locTex != null) ? (Texture)locTex : me.OrigBaseTexs[p]);
                }
                for (int p = 0; p < me.EmissiveProps.Length; p++)
                {
                    me.Mat.SetTexture(me.EmissiveProps[p], (!useOrig && locEmTex != null) ? (Texture)locEmTex : me.OrigEmissiveTexs[p]);
                }
            }

            // 3. Translate 3D WorldSpace Text & TextMesh signs
            Font cjkFont = isZh ? LocalizationDB.GetCjkDisplayFont() : null;
            for (int i = 0; i < _texts.Count; i++)
            {
                var te = _texts[i];
                string translated = TranslateWorldString(te.OrigText, isEn, isZh);
                if (te.Plate)
                {
                    if (isZh && cjkFont && !_chinesePlateFont)
                        _chinesePlateFont=TMPro.TMP_FontAsset.CreateFontAsset(cjkFont);
                    te.Plate.font=isZh && _chinesePlateFont ? _chinesePlateFont : te.PlateFont;
                    te.Plate.text=translated;
                }
                if (te.UiText != null)
                {
                    te.UiText.text = translated;
                    te.UiText.font = isZh && cjkFont != null ? cjkFont : te.OrigFont;
                }
                if (te.MeshText != null)
                {
                    te.MeshText.text = translated;
                    te.MeshText.font = isZh && cjkFont != null ? cjkFont : te.OrigFont;
                }
            }
        }

        private static string TranslateWorldString(string origRu, bool isEn, bool isZh)
        {
            if (!isEn && !isZh) return origRu;
            if (WorldTextOverrides.TryGetValue(origRu, out var pair))
                return isZh ? pair.Zh : pair.En;
            return LocalizationDB.T(origRu, origRu);
        }

        private static Texture GetMainTex(Material mat)
        {
            string[] candidates = { "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap" };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (mat.HasProperty(candidates[i]))
                {
                    var t = mat.GetTexture(candidates[i]);
                    if (t != null) return t;
                }
            }
            return null;
        }
    }
}
