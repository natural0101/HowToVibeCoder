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
            public Texture Applied;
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
            public TMPro.TextAlignmentOptions PlateAlignment;
            public TMPro.TextWrappingModes PlateWrapping;
            public bool PlateAutoSize;
            public float PlateMinSize, PlateMaxSize;
            public int UiMinSize;
            public bool UiAlignByGeometry;
            public string OrigText;
            public string AppliedText;
            public Font OrigFont;
            public float AuthoredSize;
            public MeshRenderer MeshRenderer;
            public Material OrigMeshMaterial;
            public Vector2 AuthoredMeshBounds;
        }

        private readonly List<DecalEntry> _decals = new List<DecalEntry>();
        private readonly List<MatEntry> _mats = new List<MatEntry>();
        private readonly List<WorldTextEntry> _texts = new List<WorldTextEntry>();
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private static TMPro.TMP_FontAsset _chinesePlateFont;
        private readonly List<GameObject> _entranceLetters = new List<GameObject>();
        private readonly List<bool> _entranceLetterStates = new List<bool>();
        private readonly List<TextMesh> _entranceLocalizedLayers = new List<TextMesh>();
        private Material _entranceFontMaterial;
        private GameObject _entranceRail;
        private bool _entranceRailState;
        private bool _scanned;
        private bool _fitLocalizedPlateInk;
        // Only localized slots need mutable materials. Keep ordinary meshes shared.
        private readonly Dictionary<Material, Material> _localizedMaterialCopies = new Dictionary<Material, Material>();
        private readonly Dictionary<Renderer, Material[]> _originalSignBindings = new Dictionary<Renderer, Material[]>();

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
            ("Biometric status", "review_biometric", false),
            ("Remote laptop embedded display", "review_remote_lcd", false),
            ("Embedded sprint display", "review_sprint_display", false),
            ("Poster_EditorialPrint", "review_f1_poster", false),
            ("PorcelainBoard", "review_f1_whiteboard", false),
            ("StickyNotes", "review_f1_sticky", false),
            ("LiftBacklitMarqueeInk", "review_f1_lift_marquee", false),
            ("F1ExactDialTexture", "review_f1_lift_dial", false),
            ("Printed agreement", "review_agreement", false),
            ("LCD audit_0.png", "review_audit_0", false),
            ("LCD audit_1.png", "review_audit_1", false),
            ("LCD audit_2.png", "review_audit_2", false),
            ("LCD market_0.png", "review_market_0", false),
            ("LCD market_1.png", "review_market_1", false),
            ("LCD market_2.png", "review_market_2", false),
            ("LCD market_3.png", "review_market_3", false),
            ("LCD market_4.png", "review_market_4", false),
            ("LCD market_5.png", "review_market_5", false),
            ("LCD noc.png", "review_noc", false),
            ("LCD polygraph.png", "review_polygraph", false),
            ("Sprint workboard", "review_product_board", false),
            ("LCD retro.png", "review_retro", false),
            ("LCD upgrade.png", "review_upgrade", false),
            ("ControlPanelScreen", "xerox_panel", false),
            ("PrintedPassSheet", "xerox_printed_pass", false),
            ("BugTerm_DisplayScreen", "bug_terminal_screen", false),
            ("VendMarquee", "vending_marquee", false),
            ("VendPlaque", "vending_plaque", false),
            ("VendLedDisp", "vending_lcd", false),
            ("VendPushFlap", "vending_push", false),
            ("VendPayment", "vending_payment", false),
            ("VendPriceRail", "vending_prices", false),
            ("VendSnacks", "vending_snacks", false),
            ("VendBeverages", "vending_beverages", false),
            ("VendKeypad", "vending_keypad", false),
            ("Doubleshot PBT legends", "cad_keyboard", true),
            ("Screen_38", "cad_monitor_wide", true),
            ("Screen_27_Vert", "cad_monitor_portrait", true),
            ("Printed guest credentials", "cad_guest_badge", false),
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
            { "02  ДИЗАЙН И ПРОДУКТ", ("02  DESIGN AND PRODUCT", "02  设计与产品") },
            { "OPEN-SPACE / ПРОДУКТ", ("OPEN SPACE / PRODUCT", "开放办公区 / 产品") },
            { "OPEN-SPACE / РАЗРАБОТКА", ("OPEN SPACE / DEVELOPMENT", "开放办公区 / 开发") },
            { "РЕСЕПШЕН / HR-ИНТЕЙК", ("RECEPTION / HR INTAKE", "前台 / 人事接待") },
            { "РЕСЕПШЕН / HR-БУТИК", ("RECEPTION / HR BOUTIQUE", "前台 / 人事专区") },
            { "ПЕРЕГОВОРНАЯ «ПРОД»", ("PRODUCT MEETING ROOM", "产品会议室") },
            { "КУХНЯ / КОФЕ-ПОИНТ", ("KITCHEN / COFFEE", "厨房 / 咖啡区") },
            { "САНУЗЕЛ / WC", ("RESTROOM / WC", "卫生间 / WC") },
            { "WC / САНУЗЕЛ", ("WC / RESTROOM", "WC / 卫生间") },
            { "ЛАУНЖ И КУХНЯ", ("LOUNGE / KITCHEN", "休息区与厨房") },
            { "ЛАУНЖ И ОТДЫХ", ("BREAK ROOM", "休息区") },
            { "АРХИВ И ПРИНТ-ЗОНА", ("ARCHIVE / PRINT AREA", "档案室 / 打印区") },
            { "ОСТОРОЖНО:\nУТЕЧКА\nПАМЯТИ", ("CAUTION:\nMEMORY\nLEAK", "注意：\n内存\n泄漏") },
            { "АРХИВ КАНДИДАТОВ", ("CANDIDATE ARCHIVE", "候选人档案") },
            { "СОБЕСЕДОВАНИЯ", ("INTERVIEWS", "面试区") },
            { "ПИТЧ-АРЕНА", ("PITCH ARENA", "提案区") },
            { "МАТЧА И ПАУЗА", ("MATCHA BREAK", "抹茶休息区") },
            { "АЛИСА / HR", ("ALICE / HR", "爱丽丝 / 人事") },
            { "ОБЯЗАТЕЛЬНОЕ РЕТРО / 18:00", ("MANDATORY RETRO / 18:00", "强制复盘 / 18:00") },
            { "ОТМЕНИТЬ СОЗВОНЫ", ("CANCEL CALLS", "取消会议") },
            { "СОХРАНИТЬ ЗАПИСЬ", ("KEEP RECORDING", "保留录音") },
            { "03  КРИПТО И GPU-ФЕРМА", ("03  CRYPTO AND GPU FARM", "03  加密金融与GPU集群") },
            { "БИРЖЕВАЯ ЛИНИЯ", ("EXCHANGE FEED", "交易数据线") },
            { "ВЫЧИСЛИТЕЛЬНЫЙ КОНТУР", ("COMPUTE ARRAY", "计算阵列") },
            { "КРИОКОНТУР / СЕРВИС", ("CRYO LOOP / SERVICE", "低温回路 / 维护") },
            { "КЛАПАН I", ("VALVE I", "阀门 I") },
            { "КЛАПАН II", ("VALVE II", "阀门 II") },
            { "КЛАПАН III", ("VALVE III", "阀门 III") },
            { "КРИОКЛАПАН 01", ("CRYO VALVE 01", "低温阀门01") },
            { "КРИОКЛАПАН 02", ("CRYO VALVE 02", "低温阀门02") },
            { "КРИОКЛАПАН 03", ("CRYO VALVE 03", "低温阀门03") },
            { "КОФЕ / ПЕРЕРЫВ", ("COFFEE BREAK", "咖啡休息") },
            { "ПАЯЛЬНИК / СЕРВИС", ("SOLDERING / SERVICE", "焊接工具 / 维护") },
            { "ФИКСИРОВАННЫЙ РАСЧЁТ", ("FIXED SETTLEMENT", "固定结算") },
            { "РЫНОЧНЫЙ РАСЧЁТ", ("MARKET SETTLEMENT", "市价结算") },
            { "04  БЕЗОПАСНОСТЬ И NDA", ("04  SECURITY AND NDA", "04  安保与保密协议") },
            { "ПОЛИГРАФ / КОМПЛАЕНС", ("POLYGRAPH / COMPLIANCE", "测谎 / 合规") },
            { "АРХИВ СОГЛАШЕНИЙ", ("AGREEMENT ARCHIVE", "协议档案") },
            { "НАБЛЮДЕНИЕ / ВЕРХНИЙ ЯРУС", ("SURVEILLANCE / UPPER LEVEL", "监控 / 上层") },
            { "ЛИЧНЫЕ КЛЮЧИ", ("PERSONAL KEYS", "个人密钥") },
            { "СЕРВИСНЫЙ ТОКЕН", ("SERVICE TOKEN", "服务令牌") },
            { "ЗАПЕЧАТАТЬ ДЕЛО", ("SEAL THE CASE", "封存案件") },
            { "ОПУБЛИКОВАТЬ УЛИКИ", ("PUBLISH EVIDENCE", "公开证据") },
            { "ВЫХОД", ("EXIT", "出口") },
            { "ЭНТРОПИК", ("ENTROPIC", "熵能") },
            { "ЭНТРОПИК   •   НАВИГАЦИЯ", ("ENTROPIC DIRECTORY", "熵能楼层指南") },
            { "ЭТАЖ 1  —  ЭНТРОПИК", ("FLOOR 1 — ENTROPIC", "1楼 — 熵能") },
            { "ЭТАЖ 2  —  HR", ("FLOOR 2 — HR", "2楼 — 人事") },
            { "ЭТАЖ 3  —  ФИНТЕХ", ("FLOOR 3 — FINTECH", "3楼 — 金融科技") },
            { "ЭТАЖ 4  —  СБ", ("FLOOR 4 — SECURITY", "4楼 — 安保") },
            { "ТЕХНО-СИТИ", ("TECHNO-CITY", "科技城") },
            { "ЭТАЖ 1 / ВХОД В ОФИС", ("F1 / OFFICE ENTRANCE", "1楼 / 办公区入口") },
            { "ЭТАЖ 1  /  ВХОД В ОФИС", ("F1 / OFFICE ENTRANCE", "1楼  /  办公区入口") },
            { "СЕРВЕРНАЯ / NOC", ("SERVER ROOM / NOC", "服务器机房 / NOC") },
            { "ЛЕСТНИЦА", ("STAIRS", "楼梯") },
            { "<size=150%>↑ 01</size>\nЛЕСТНИЦА", ("<size=150%>↑ 01</size>\nSTAIRS", "<size=150%>↑ 01</size>\n楼梯") },
            { "РЕМОНТ", ("REPAIR", "检修") },
            { "ЗАЯВКА 17", ("TICKET 17", "工单 17") },
            { "HR  ВЕРОНИКА", ("HR  VERONIKA", "人事  维罗妮卡") },
            { "ТЕХ. ЧАСТЬ\nДОСТУП СБ", ("TECH AREA\nSEC PASS", "技术区\n安保门禁") },
            { "ЭТАЖ 1   /   ОФИС «ЭНТРОПИК» →", ("FLOOR 1   /   ENTROPIC OFFICE →", "1楼   /   熵能办公区 →") },
            { "ЭТАЖ 1   /   ОФИС «ЭНТРОПИК» ↗", ("FLOOR 1   /   ENTROPIC OFFICE ↗", "1楼   /   熵能办公区 ↗") },
            { "HR: ТАРО", ("HR: TAROT", "人事：塔罗") },
            { "ЭНТРОПИК БУФЕТ 24/7", ("ENTROPIC BUFFET 24/7", "熵能24小时食堂") },
            { "ТЕХНИЧЕСКАЯ ЧАСТЬ • ДОСТУП СБ", ("TECHNICAL SECTION / SEC PASS", "技术区 / 安保门禁") },
            { "ДОСТУП В ТЕХ. ЧАСТЬ ОТКРЫТ", ("TECH SECTION UNLOCKED", "技术区已解锁") },
            { "ТЕХНИЧЕСКАЯ ЧАСТЬ", ("TECHNICAL SECTION", "技术区") },
            { "ОФИС «ЭНТРОПИК»", ("«ENTROPIC» OFFICE", "「熵能」办公区") },
            { "ЗАПАДНОЕ КРЫЛО", ("WEST WING", "西翼") },
            { "ВОСТОЧНОЕ КРЫЛО", ("EAST WING", "东翼") },
            { "ЗАКРЫТО: КАРАНТИН", ("TECHNICAL SECTION / SEC PASS", "技术区 / 安保门禁") },
            { "КАРАНТИН СНЯТ", ("TECH SECTION UNLOCKED", "技术区已解锁") },
            { "СЕРВЕРНАЯ", ("SERVER ROOM", "服务器机房") },
            { "ТЕХ. ПОМЕЩЕНИЕ", ("TECH ROOM", "技术机房") },
            { "СЛУЖЕБНЫЙ ВХОД", ("STAFF ONLY", "员工通道") },
            { "ОТДЕЛ КАДРОВ", ("HR DEPARTMENT", "人事部门") },
            { "ПЕРЕГОВОРНАЯ", ("MEETING ROOM", "会议室") },
            { "КОВОРКИНГ", ("COWORKING", "共享办公区") },
            { "КАБИНЕТ ДИРЕКТОРА", ("CEO OFFICE", "总裁办公室") },
            { "ЛИФТОВОЙ ХОЛЛ", ("ELEVATOR LOBBY", "电梯厅") },
            { "ОХРАНА", ("SECURITY", "安保室") },
            { "БУФЕТ", ("BUFFET", "食堂") },
            { "СКЛАД", ("STORAGE", "储藏室") },
        };

        public static WorldSignLocalizer EnsureInScene()
        {
            if (Instance != null)
            {
                if (!Instance._scanned) Instance.InitializeAndApply();
                return Instance;
            }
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
                // Authored floors put this component on the shared GameSystems host.
                enabled = false;
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            LocalizationDB.OnLanguageChanged -= ApplyLanguage;
            LocalizationDB.OnLanguageChanged += ApplyLanguage;
            if (_scanned) InitializeAndApply();
        }

        private void OnDisable()
        {
            LocalizationDB.OnLanguageChanged -= ApplyLanguage;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_entranceRail) _entranceRail.SetActive(_entranceRailState);
            for (int i = 0; i < _entranceLetters.Count; i++)
                if (_entranceLetters[i]) _entranceLetters[i].SetActive(_entranceLetterStates[i]);
            foreach (var layer in _entranceLocalizedLayers)
                if (layer) DestroyOwned(layer.gameObject);
            DestroyOwned(_entranceFontMaterial);
            // A replacement localizer must read authored text, not the previous translation.
            foreach (var entry in _texts)
            {
                if (!ReferenceEquals(entry.Plate, null)) SignPlates.Active.Remove(entry.Plate);
                if (entry.Plate && _fitLocalizedPlateInk)
                {
                    entry.Plate.OnPreRenderText -= FitPlateInk;
                    entry.Plate.havePropertiesChanged = true;
                }
                if (entry.Plate && entry.Plate.text == entry.AppliedText)
                {
                    entry.Plate.font = entry.PlateFont;
                    entry.Plate.text = entry.OrigText;
                    entry.Plate.alignment = entry.PlateAlignment;
                    entry.Plate.textWrappingMode = entry.PlateWrapping;
                    entry.Plate.enableAutoSizing = entry.PlateAutoSize;
                    entry.Plate.fontSizeMin = entry.PlateMinSize;
                    entry.Plate.fontSizeMax = entry.PlateMaxSize;
                    if (!entry.PlateAutoSize) entry.Plate.fontSize = entry.AuthoredSize;
                }
                if (entry.UiText && entry.UiText.text == entry.AppliedText)
                {
                    entry.UiText.font = entry.OrigFont;
                    entry.UiText.text = entry.OrigText;
                    entry.UiText.alignByGeometry = entry.UiAlignByGeometry;
                    entry.UiText.resizeTextMinSize = entry.UiMinSize;
                    if (!entry.UiText.resizeTextForBestFit) entry.UiText.fontSize = (int)entry.AuthoredSize;
                }
                if (entry.MeshText && entry.MeshText.text == entry.AppliedText)
                {
                    entry.MeshText.font = entry.OrigFont;
                    entry.MeshText.text = entry.OrigText;
                    entry.MeshText.characterSize = entry.AuthoredSize;
                    if (entry.MeshRenderer) entry.MeshRenderer.sharedMaterial = entry.OrigMeshMaterial;
                }
            }
            // Component removal must not leave renderers pointing at destroyed copies.
            var owned = new HashSet<Material>(_localizedMaterialCopies.Values);
            foreach (var binding in _originalSignBindings)
            {
                if (!binding.Key) continue;
                var current = binding.Key.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < current.Length && i < binding.Value.Length; i++)
                    if (current[i] && owned.Contains(current[i]))
                    { current[i] = binding.Value[i]; changed = true; }
                if (changed) binding.Key.sharedMaterials = current;
            }
            _originalSignBindings.Clear();
            foreach (var material in owned)
                DestroyOwned(material);
            _localizedMaterialCopies.Clear();
            foreach (var decal in _decals)
                if (decal.Image && decal.Image.texture == decal.Applied)
                    decal.Image.texture = decal.OrigRu;
            foreach (var texture in _ownedTextures) DestroyOwned(texture);
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        private static bool MatchesGlbSignRule(string token, string key, string materialName, string textureName, string sceneName)
        {
            // Only the F1 source face carries this word; upper-floor faces encode
            // different highlights and must never match by shared material name.
            if (key == "review_f1_lift_dial" || key == "review_f1_lift_marquee")
            {
                if (!string.Equals(sceneName, "Floor1_Entropic", StringComparison.Ordinal)) return false;
                if (key == "review_f1_lift_dial")
                    return string.Equals(textureName, "dial_albedo", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(textureName, "tex_135f0fe797f1", StringComparison.OrdinalIgnoreCase);
            }
            return materialName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   textureName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void InitializeAndApply()
        {
            ApplyLanguage(LocalizationDB.CurrentLanguage);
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
                    if (t == null || string.IsNullOrWhiteSpace(t.text) || IsControllerOwnedText(t)) continue;
                    _texts.Add(new WorldTextEntry { UiText = t, OrigText = t.text, OrigFont = t.font, AuthoredSize = t.fontSize,
                        UiMinSize = t.resizeTextMinSize, UiAlignByGeometry = t.alignByGeometry });
                }
            }

            foreach (var plate in FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (string.IsNullOrWhiteSpace(plate.text) || IsControllerOwnedText(plate)) continue;
                if (!plate.name.EndsWith("Inscription", StringComparison.Ordinal) && !WorldTextOverrides.ContainsKey(CanonicalSignText(plate.text))) continue;
                SignPlates.Active.Add(plate);
                _texts.Add(new WorldTextEntry
                {
                    Plate = plate, PlateFont = plate.font, OrigText = plate.text, AuthoredSize = plate.fontSize,
                    PlateAlignment = plate.alignment, PlateWrapping = plate.textWrappingMode,
                    PlateAutoSize = plate.enableAutoSizing, PlateMinSize = plate.fontSizeMin, PlateMaxSize = plate.fontSizeMax
                });
                // Fit the actual SDF glyphs to this rectangle. Keep authored line breaks and directory columns.
                if (plate.alignment == TMPro.TextAlignmentOptions.Center)
                    plate.alignment = TMPro.TextAlignmentOptions.MidlineGeoAligned;
                plate.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                if (!plate.enableAutoSizing) plate.fontSizeMax = plate.fontSize;
                plate.fontSizeMin = Mathf.Min(.1f, Mathf.Min(plate.fontSizeMin, plate.fontSizeMax));
                plate.enableAutoSizing = true;
            }

            // 2. 3D TextMesh signs (e.g., desk nameplates, wall labels)
            var tms = FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < tms.Length; i++)
            {
                var tm = tms[i];
                if (tm == null || string.IsNullOrWhiteSpace(tm.text) || IsControllerOwnedText(tm)) continue;
                var renderer = tm.GetComponent<MeshRenderer>();
                _texts.Add(new WorldTextEntry
                {
                    MeshText = tm, OrigText = tm.text, OrigFont = tm.font, AuthoredSize = tm.characterSize,
                    MeshRenderer = renderer, OrigMeshMaterial = renderer ? renderer.sharedMaterial : null,
                    AuthoredMeshBounds = renderer ? (Vector2)renderer.localBounds.size : Vector2.zero
                });
            }

            // The entrance word is assembled from individual mesh strokes, not text.
            // Keep the authored Russian geometry and replace only those letter roots.
            var entrance = GameObject.Find("Entropic3DSignRoot");
            if (entrance != null)
            {
                var rail = entrance.transform.Find("SignMountingRail");
                if (rail) { _entranceRail = rail.gameObject; _entranceRailState = rail.gameObject.activeSelf; }
                foreach (Transform child in entrance.transform)
                    if (child.name.StartsWith("Letter3D_", StringComparison.Ordinal))
                    {
                        _entranceLetters.Add(child.gameObject);
                        _entranceLetterStates.Add(child.gameObject.activeSelf);
                    }
                if (_entranceLetters.Count > 0)
                {
                    // Offset several text faces in depth to retain dimensional lettering.
                    for (int layer = 0; layer < 5; layer++)
                    {
                        var go = new GameObject("LocalizedEntranceLettering_" + layer);
                        go.transform.SetParent(entrance.transform, false);
                        go.transform.localPosition = new Vector3(0f, -0.02f, -0.082f + layer * 0.008f);
                        var text = go.AddComponent<TextMesh>();
                        text.anchor = TextAnchor.MiddleCenter;
                        text.alignment = TextAlignment.Center;
                        text.fontSize = 100;
                        text.characterSize = 0.031f;
                        text.fontStyle = FontStyle.Bold;
                        text.color = layer == 0 ? new Color(0.72f, 0.50f, 0.14f) : new Color(0.22f, 0.13f, 0.03f);
                        _entranceLocalizedLayers.Add(text);
                    }
                }
            }

            // 3. 3D MeshRenderer materials (KYC barricade hologram, security shield, protest placards)
            var seenMats = new HashSet<Material>();
            var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null) continue;
                // Renderer.materials instantiates EVERY slot, even on unrelated props.
                Material[] mats = rend.sharedMaterials;
                bool bindingsChanged = false;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || !mat.shader) continue;
                    if (_localizedMaterialCopies.TryGetValue(mat, out var existingCopy))
                    {
                        if (!_originalSignBindings.ContainsKey(rend))
                            _originalSignBindings.Add(rend, (Material[])mats.Clone());
                        mats[m] = existingCopy;
                        bindingsChanged = true;
                        continue;
                    }
                    if (seenMats.Contains(mat)) continue;
                    Texture baseTex = GetMainTex(mat);
                    string matName = mat.name ?? "";
                    string texName = baseTex != null ? (baseTex.name ?? "") : "";
                    for (int k = 0; k < GlbSignRules.Length; k++)
                    {
                        var rule = GlbSignRules[k];
                        if (MatchesGlbSignRule(rule.MatchToken, rule.BaseKey, matName, texName, rend.gameObject.scene.name))
                        {
                            if (!_originalSignBindings.ContainsKey(rend))
                                _originalSignBindings.Add(rend, (Material[])mats.Clone());
                            var copy = new Material(mat) { name = mat.name + " (Localized)" };
                            _localizedMaterialCopies.Add(mat, copy);
                            mats[m] = copy;
                            mat = copy;
                            bindingsChanged = true;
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
                if (bindingsChanged) rend.sharedMaterials = mats;
            }
        }

        private static bool IsControllerOwnedText(Component text)
        {
            // These labels contain live status/nicknames and localize themselves.
            // Caching them as physical signs would restore stale text and the wrong font role.
            return text.GetComponentInParent<HowToVibeCoder.Entities.VibeCoderNPC>(true) != null ||
                   text.GetComponentInParent<HowToVibeCoder.Soul.InternDroneCompanion>(true) != null ||
                   text.GetComponentInParent<HowToVibeCoder.Coop.RemotePartnerAvatar>(true) != null;
        }

        private Texture2D LoadDecalTex(string key, string suffix)
        {
            string fileName = key + suffix;
            if (_texCache.TryGetValue(fileName, out var cached) && cached != null) return cached;
            var tex = RuntimeModelLoader.LoadTextureFromDiskOrResources("Decals", fileName, out bool ownsTexture);
            if (!tex) return null;
            if (ownsTexture) _ownedTextures.Add(tex);
            if ((key == "vending_plaque" || key == "vending_snacks" || key == "review_f1_poster" || key == "decal_poster_option")
                && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                try
                {
                    var print = CorrectLegacyPrint(tex, key, suffix);
                    if (ownsTexture)
                    {
                        _ownedTextures.Remove(tex);
                        DestroyOwned(tex);
                    }
                    tex = print;
                    _ownedTextures.Add(print);
                }
                catch (UnityException ex)
                {
                    Debug.LogWarning($"[WorldSignLocalizer] Using uncorrected {fileName}: {ex.Message}");
                }
            }
            _texCache[fileName] = tex;
            return tex;
        }

        // These four prints have the old city name baked into their pixels. Copy only the
        // offending line from adjacent paper/ink; keep the artwork, type and UV layout at
        // native resolution. Coordinates refer to the authored PNG, before Unity import scaling.
        private static Texture2D CorrectLegacyPrint(Texture2D source, string key, string suffix)
        {
            var oldTarget = RenderTexture.active;
            bool oldSrgbWrite = GL.sRGBWrite;
            var descriptor = new RenderTextureDescriptor(source.width, source.height,
                UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, 0);
            RenderTexture staging = null, corrected = null;
            Texture2D print = null;
            try
            {
                staging = RenderTexture.GetTemporary(descriptor);
                descriptor.useMipMap = source.mipmapCount > 1;
                descriptor.autoGenerateMips = false;
                corrected = RenderTexture.GetTemporary(descriptor);
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(source, staging);
                Graphics.CopyTexture(staging, 0, 0, corrected, 0, 0);

                void CopyInk(int pageWidth, int pageHeight, int x, int y, int width, int height, int left, int top)
                {
                    float sx = (float)source.width / pageWidth, sy = (float)source.height / pageHeight;
                    Graphics.CopyTexture(staging, 0, 0, Mathf.RoundToInt(x * sx), Mathf.RoundToInt((pageHeight - y - height) * sy),
                        Mathf.RoundToInt(width * sx), Mathf.RoundToInt(height * sy), corrected, 0, 0,
                        Mathf.RoundToInt(left * sx), Mathf.RoundToInt((pageHeight - top - height) * sy));
                }

                bool en = suffix == "_en.png", zh = suffix == "_zh.png";
                switch (key)
                {
                    case "vending_plaque":
                        CopyInk(512, 256, 150, 216, 212, 34, 150, 176);
                        break;
                    case "vending_snacks":
                        // The generic confectionery brand on the next row uses the same foil tag.
                        CopyInk(2048, 1024, 1162, 586, 236, 39, 1162, 74);
                        break;
                    case "review_f1_poster":
                        CopyInk(512, 700, 120, 84, 272, 25, 120, 57);
                        int publisherX = en ? 141 : zh ? 177 : 122;
                        int publisherWidth = en ? 107 : zh ? 83 : 139;
                        CopyInk(512, 700, publisherX, 57, publisherWidth, 25, (512 - publisherWidth) / 2, 57);
                        break;
                    case "decal_poster_option":
                        CopyInk(768, 1024, 88, 876, 592, 28, 88, 907);
                        int towerX = en ? 325 : zh ? 338 : 309;
                        int towerWidth = en ? 322 : zh ? 227 : 369;
                        CopyInk(768, 1024, towerX, 907, towerWidth, 28, (768 - towerWidth) / 2, 907);
                        break;
                }
                if (descriptor.useMipMap) corrected.GenerateMips();
                print = new Texture2D(source.width, source.height, TextureFormat.RGBA32, descriptor.useMipMap)
                {
                    name = source.name, filterMode = source.filterMode, anisoLevel = source.anisoLevel,
                    wrapMode = source.wrapMode, mipMapBias = source.mipMapBias,
                    hideFlags = HideFlags.DontSave, ignoreMipmapLimit = true
                };
                print.Apply(false, true);
                Graphics.CopyTexture(corrected, print);
                return print;
            }
            catch
            {
                DestroyOwned(print);
                throw;
            }
            finally
            {
                RenderTexture.active = oldTarget;
                GL.sRGBWrite = oldSrgbWrite;
                if (corrected) RenderTexture.ReleaseTemporary(corrected);
                if (staging) RenderTexture.ReleaseTemporary(staging);
            }
        }

        public void ApplyLanguage(string lang)
        {
            if (!_scanned)
            {
                ScanSceneSigns();
                _scanned = true;
            }
            LocalizationDB.EnsureInitialized();
            lang = LocalizationDB.ResolveLanguage(lang);
            bool isEn = lang == LocalizationDB.LangEn;
            bool isZh = lang == LocalizationDB.LangZh;
            string suffix = isZh ? "_zh.png" : (isEn ? "_en.png" : "_ru.png");

            Font worldBodyFont = LocalizationDB.GetWorldFont(lang);
            Material fontMaterial = worldBodyFont ? worldBodyFont.material : null;
            bool localizedEntrance = (isEn || isZh) && fontMaterial && fontMaterial.shader;
            if (_entranceRail) _entranceRail.SetActive(false);
            for (int i = 0; i < _entranceLetters.Count; i++)
                if (_entranceLetters[i]) _entranceLetters[i].SetActive(!localizedEntrance && _entranceLetterStates[i]);
            foreach (var text in _entranceLocalizedLayers)
            {
                if (!text) continue;
                text.gameObject.SetActive(localizedEntrance);
                if (!localizedEntrance) continue;
                text.font = worldBodyFont;
                text.characterSize = isZh ? 0.035f : 0.031f;
                text.text = isZh ? "熵能" : "ENTROPIC";
                var renderer = text.GetComponent<MeshRenderer>();
                if (renderer)
                {
                    if (!_entranceFontMaterial)
                    {
                        var shader = Shader.Find("HowToVibeCoder/WorldFontDepth");
                        if (shader && shader.isSupported) _entranceFontMaterial = new Material(shader);
                    }
                    if (_entranceFontMaterial) _entranceFontMaterial.mainTexture = fontMaterial.mainTexture;
                    renderer.sharedMaterial = _entranceFontMaterial ? _entranceFontMaterial : fontMaterial;
                }
            }

            // 1. Swap WorldSpace decal RawImages
            for (int i = 0; i < _decals.Count; i++)
            {
                var d = _decals[i];
                if (d.Image == null) continue;
                // Authored typography variants also cover RU; keep original art as a
                // fallback when a surface has no localized replacement.
                var loc = LoadDecalTex(d.Key, suffix);
                d.Applied = loc != null ? loc : d.OrigRu;
                d.Image.texture = d.Applied;
                _decals[i] = d;
            }

            // 2. Swap 3D GLB sign materials (KYC hologram, barricade shield, protest placards)
            for (int i = 0; i < _mats.Count; i++)
            {
                var me = _mats[i];
                if (me.Mat == null || !me.Mat.shader) continue;
                // Explicit variants take precedence in every language, including the
                // source language of embedded GLB artwork. Geometry remains untouched.
                Texture2D locTex = LoadDecalTex(me.BaseKey, suffix);
                for (int p = 0; p < me.BaseProps.Length; p++)
                {
                    me.Mat.SetTexture(me.BaseProps[p], (locTex != null) ? (Texture)locTex : me.OrigBaseTexs[p]);
                }
                if (me.EmissiveProps.Length == 0) continue;
                Texture2D locEmTex = LoadDecalTex(me.BaseKey + "_em", suffix) ?? locTex;
                for (int p = 0; p < me.EmissiveProps.Length; p++)
                {
                    me.Mat.SetTexture(me.EmissiveProps[p], (locEmTex != null) ? (Texture)locEmTex : me.OrigEmissiveTexs[p]);
                }
            }

            // 3. Translate 3D WorldSpace Text & TextMesh signs
            bool fitPlateInk = isEn || isZh;
            for (int i = 0; i < _texts.Count; i++)
            {
                var te = _texts[i];
                string translated = TranslateWorldString(te.OrigText, lang);
                te.AppliedText = translated;
                _texts[i] = te;
                if (te.Plate)
                {
                    if (fitPlateInk != _fitLocalizedPlateInk)
                    {
                        if (fitPlateInk) te.Plate.OnPreRenderText += FitPlateInk;
                        else te.Plate.OnPreRenderText -= FitPlateInk;
                        te.Plate.havePropertiesChanged = true;
                    }
                    if (isZh && worldBodyFont && !_chinesePlateFont)
                        _chinesePlateFont = TMPro.TMP_FontAsset.CreateFontAsset(worldBodyFont);
                    te.Plate.font = isZh && _chinesePlateFont ? _chinesePlateFont : te.PlateFont;
                    te.Plate.text = translated;
                }
                if (te.UiText != null)
                {
                    te.UiText.text = translated;
                    te.UiText.font = worldBodyFont != null ? worldBodyFont : te.OrigFont;
                    if (te.UiText.alignment == TextAnchor.MiddleCenter) te.UiText.alignByGeometry = true;
                    if (te.UiText.resizeTextForBestFit)
                        te.UiText.resizeTextMinSize = 1;
                    else if (te.AuthoredSize > 0f)
                    {
                        te.UiText.fontSize = (int)te.AuthoredSize;
                        if (te.UiText.font && te.UiText.font.dynamic)
                        {
                            var rect = te.UiText.rectTransform.rect.size;
                            // preferredHeight respects wrapping; preferredWidth is always unwrapped.
                            float width = te.UiText.horizontalOverflow == HorizontalWrapMode.Wrap ? rect.x : te.UiText.preferredWidth;
                            float scale = FitScale(rect, new Vector2(width, te.UiText.preferredHeight));
                            te.UiText.fontSize = Mathf.Max(1, Mathf.FloorToInt(te.AuthoredSize * scale));
                        }
                    }
                }
                if (te.MeshText != null)
                {
                    te.MeshText.text = translated;
                    te.MeshText.font = worldBodyFont != null ? worldBodyFont : te.OrigFont;
                    if (te.MeshRenderer && te.MeshText.font && te.MeshText.font.material)
                        te.MeshRenderer.sharedMaterial = te.MeshText.font.material;
                    if (IsUsableDimension(te.AuthoredSize))
                    {
                        te.MeshText.characterSize = te.AuthoredSize;
                        if (te.MeshRenderer)
                            te.MeshText.characterSize *= FitScale(te.AuthoredMeshBounds, te.MeshRenderer.localBounds.size);
                    }
                }
            }
            _fitLocalizedPlateInk = fitPlateInk;
        }

        // TMP auto-sizing uses advances; bearings and SDF padding can still cross a
        // plate edge. Fit the finished mesh, including fallback-font submeshes.
        private static void FitPlateInk(TMPro.TMP_TextInfo info)
        {
            var plate = info.textComponent;
            Rect rect = plate.rectTransform.rect;
            var margin = plate.margin;
            var lower = rect.min + new Vector2(margin.x, margin.w);
            var upper = rect.max - new Vector2(margin.z, margin.y);
            if (!IsUsableSize(upper - lower)) return;

            var min = Vector2.positiveInfinity;
            var max = Vector2.negativeInfinity;
            for (int m = 0; m < info.materialCount; m++)
            {
                var mesh = info.meshInfo[m];
                for (int v = 0; v < mesh.vertexCount; v++)
                {
                    min = Vector2.Min(min, mesh.vertices[v]);
                    max = Vector2.Max(max, mesh.vertices[v]);
                }
            }
            if (min.x >= lower.x && min.y >= lower.y && max.x <= upper.x && max.y <= upper.y) return;

            Vector2 size = max - min;
            float scale = FitScale(upper - lower, size);
            Vector2 start = (min + max - size * scale) * .5f;
            start.x = Mathf.Clamp(start.x, lower.x, upper.x - size.x * scale);
            start.y = Mathf.Clamp(start.y, lower.y, upper.y - size.y * scale);
            for (int m = 0; m < info.materialCount; m++)
            {
                var mesh = info.meshInfo[m];
                for (int v = 0; v < mesh.vertexCount; v++)
                {
                    Vector3 vertex = mesh.vertices[v];
                    vertex.x = start.x + (vertex.x - min.x) * scale;
                    vertex.y = start.y + (vertex.y - min.y) * scale;
                    mesh.vertices[v] = vertex;
                    mesh.uvs0[v].w *= scale;
                }
            }
        }

        // Shrink from the authored size, never from the previous translation. Inactive
        // labels may not have geometry yet; zero or non-finite bounds are not a size.
        private static float FitScale(Vector2 available, Vector2 measured)
        {
            if (!IsUsableSize(available) || !IsUsableSize(measured))
                return 1f;
            float scale = Mathf.Min(available.x / measured.x, available.y / measured.y);
            return scale > 0f && scale < 1f ? scale : 1f;
        }

        private static bool IsUsableSize(Vector2 size) => IsUsableDimension(size.x) && IsUsableDimension(size.y);
        private static bool IsUsableDimension(float value) => value > 0f && !float.IsInfinity(value);

        private static string CanonicalSignText(string source)
        {
            return string.Equals(source, "МОСКВА-СИТИ", StringComparison.OrdinalIgnoreCase) ? "ТЕХНО-СИТИ" : source;
        }

        private static string TranslateWorldString(string source, string language)
        {
            if (string.IsNullOrWhiteSpace(source)) return source;
            string trimmed = source.Trim();
            bool padded = trimmed.Length != source.Length;
            // Some catalog keys intentionally include leading spaces or a trailing newline.
            if (padded && language != LocalizationDB.LangRu &&
                LocalizationDB.TryLookup(language, source, out var exact)) return exact;

            string key = CanonicalSignText(trimmed);
            WorldTextOverrides.TryGetValue(key, out var pair);
            if (padded && language != LocalizationDB.LangRu && language != LocalizationDB.LangEn)
            {
                string target = language == LocalizationDB.LangZh ? pair.Zh : null;
                if (!string.IsNullOrWhiteSpace(target) || LocalizationDB.TryLookup(language, key, out target))
                    return source.Replace(trimmed, target);
                if (LocalizationDB.TryLookup(LocalizationDB.LangEn, source, out var english)) return english;
            }
            string translated = LocalizationDB.Translate(language, key, pair.En, pair.Zh);
            return padded ? source.Replace(trimmed, translated) : translated;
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
