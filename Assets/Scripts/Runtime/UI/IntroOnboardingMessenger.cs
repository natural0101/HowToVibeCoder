using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;

namespace HowToVibeCoder.UI
{
    /// <summary>
    /// Hand-crafted 2026 indie cardstock onboarding messenger -> Live 3D Cold Open (B->A format).
    /// Overlaid directly on top of the live 3D Floor 1 lobby using the exact indie cardstock
    /// sprite language (indie_panel_cream, indie_section_kraft, indie_btn_*, indie_keycap, indie_tape),
    /// dissolving smoothly into gameplay. Zero flat grey boxes, zero AI-slop raster panels.
    /// </summary>
    public sealed class IntroOnboardingMessenger
    {
        private readonly struct ChatBeat
        {
            public readonly bool FromHero;
            public readonly bool IsSystemBadge;
            public readonly string SenderRu, SenderEn, SenderZh;
            public readonly string TimeLabel;
            public readonly string BodyRu, BodyEn, BodyZh;
            public readonly float AutoDelay;

            public ChatBeat(
                bool fromHero,
                bool isSystemBadge,
                string senderRu, string senderEn, string senderZh,
                string timeLabel,
                string bodyRu, string bodyEn, string bodyZh,
                float autoDelay)
            {
                FromHero = fromHero;
                IsSystemBadge = isSystemBadge;
                SenderRu = senderRu; SenderEn = senderEn; SenderZh = senderZh;
                TimeLabel = timeLabel;
                BodyRu = bodyRu; BodyEn = bodyEn; BodyZh = bodyZh;
                AutoDelay = autoDelay;
            }
        }

        private const string HrRu = "Вероника, HR";
        private const string HrEn = "Veronika, HR";
        private const string HrZh = "维罗妮卡，人力资源";
        private static readonly ChatBeat[] Beats =
        {
            new ChatBeat(
                fromHero: false, isSystemBadge: false,
                HrRu, HrEn, HrZh,
                "09:00",
                "Добро пожаловать в башню «ЭНТРОПИК». Вы правда совладелец завода электроники 1998 года, который стоял на этом месте?",
                "Welcome to ENTROPIC Tower. Are you really the 1998 electronics factory co-owner who owned this plot?",
                "欢迎来到熵能大厦。您真的是1998年这片地皮上电子厂的股东吗？",
                4.0f),
            new ChatBeat(
                fromHero: true, isSystemBadge: false,
                "Ты", "You", "你",
                "09:00",
                "Вернулся за своей долей. Где фаундер, где касса — и почему у вас стойка B12 дымится, а всем плевать?",
                "Came back for my stake. Where's the founder, where's the safe — and why is rack B12 smoking while nobody cares?",
                "我来拿回我的股份。创始人在哪？保险箱在哪？还有B12机柜都在冒烟了，怎么没人管？",
                4.0f),
            new ChatBeat(
                fromHero: false, isSystemBadge: false,
                HrRu, HrEn, HrZh,
                "09:01",
                "Фаундер ночью улетел с кассой в Дубай. За главного остался ИИ-директор «Нулевой Промпт» — он запер лифт наверх и развёл по этажам «жабычей».",
                "The founder flew to Dubai with the treasury last night. AI Director 'Zero Prompt' is in charge now — locked the upper elevator and flooded the floors with 'froggies'.",
                "创始人昨晚卷款飞迪拜了。现在由AI总监“零号提示词”当家——他锁了上楼的电梯，还放满了一楼的“青蛙Bug”。",
                4.6f),
            new ChatBeat(
                fromHero: false, isSystemBadge: false,
                HrRu, HrEn, HrZh,
                "09:01",
                "Хочешь вернуть свои деньги — начинай с ресепшена на первом этаже. Паяльник у тебя с собой, так что прорвёшься.",
                "Want your money back? Start at Floor 1 reception. You brought your soldering iron, so you'll manage.",
                "想拿回你的钱就从一楼前台开始。你自带电烙铁，肯定能杀上去。",
                4.2f),
            new ChatBeat(
                fromHero: false, isSystemBadge: true,
                "СИСТЕМА ДОСТУПА", "ACCESS SYSTEM", "门禁系统",
                "09:02",
                "ПРОПУСК ВЫДАН — ЭТАЖ 1 «ЭНТРОПИК» — СМЕНА НАЧАТА",
                "BADGE ISSUED — FLOOR 1 'ENTROPIC' — SHIFT STARTED",
                "门禁卡已发放 — 第1层“熵能大厦” — 开始行动",
                2.2f),
        };

        // Indie cardstock palette (matches GameUIManager.cs)
        private static readonly Color32 ScrimColor      = new Color32(18, 15, 13, 134);
        private static readonly Color32 IndieInk        = new Color32(20, 17, 15, 255);
        private static readonly Color32 IndieMuted      = new Color32(82, 70, 58, 255);
        private static readonly Color32 IndieCream      = new Color32(250, 243, 224, 255);
        private static readonly Color32 IndieAmber      = new Color32(255, 174, 26, 255);
        private static readonly Color32 IndieOchre      = new Color32(146, 78, 8, 255);
        private static readonly Color32 IndieHeroMeta   = new Color32(255, 222, 138, 255);

        private readonly Dictionary<string, Sprite> _indieSprites = new Dictionary<string, Sprite>();
        private Font _heavyFont;
        private Font _boldFont;
        private Font _bodyFont;

        private GameObject _root;
        private RectTransform _cardRect;
        private CanvasGroup _canvasGroup;
        private Transform _messagesContainer;
        private Text _typingIndicator;
        private Text _headerTitle;
        private Text _headerSub;
        private Text _nextHintLabel;
        private Text _skipHintLabel;

        private int _shownCount;
        private int _openedFrame;
        private float _beatAge;
        private float _readingDelay;
        private bool _dissolving;
        private float _dissolveTimer;

        public GameObject Build(Transform canvasRoot)
        {
            _root = new GameObject("Screen_IntroComic");
            _root.transform.SetParent(canvasRoot, false);
            var rootRt = _root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Warm translucent scrim so the LIVE 3D Floor 1 lobby stays visible behind the cardstock
            var scrim = _root.AddComponent<Image>();
            scrim.color = ScrimColor;
            scrim.raycastTarget = true;

            _canvasGroup = _root.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;

            // Main 9-sliced cream cardstock panel (1020 x 820) matching showcase_settings_console.png
            var card = CreateIndieSliced(_root.transform, "OnboardingMessengerCard",
                "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                new Vector2(0f, 4f), new Vector2(1020f, 820f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _cardRect = card.GetComponent<RectTransform>();

            // Diagonal masking tape strips on top corners
            AddIndieTapeStrip(card.transform, "IntroTapeTL", new Vector2(36f, -12f), new Vector2(0f, 1f), 28f, 144f);
            AddIndieTapeStrip(card.transform, "IntroTapeTR", new Vector2(-36f, -12f), new Vector2(1f, 1f), -26f, 144f);

            // Top header ink pill (indie_btn_ink.png + IndieAmber bold title)
            var headerPill = CreateIndieSliced(card.transform, "HeaderPill",
                "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(34f, -24f), new Vector2(540f, 52f),
                Vector2.up, Vector2.up, Vector2.up);
            _headerTitle = MakeText(headerPill.transform, "Title",
                LocalizationDB.T("ЭНТРОПИК — КОРПОРАТИВНЫЙ ЧАТ", "ENTROPIC — WORKSPACE CHAT", "熵能 — 企业聊天"),
                19, IndieAmber, GetHeavyFont(), TextAnchor.MiddleLeft);
            SetRect(_headerTitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 6f), new Vector2(-18f, -2f));

            // Green online dot + Veronika status subtitle in crisp #14110F ink
            var dotGo = new GameObject("OnlineDot");
            dotGo.transform.SetParent(card.transform, false);
            var dotRaw = dotGo.AddComponent<RawImage>();
            var dotTex = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "indie_icon_dot_green.png");
            if (dotTex != null)
            {
                dotTex.filterMode = FilterMode.Bilinear;
                dotTex.wrapMode = TextureWrapMode.Clamp;
                dotRaw.texture = dotTex;
                dotRaw.color = Color.white;
            }
            else
            {
                dotRaw.color = new Color32(42, 196, 98, 255);
            }
            dotRaw.raycastTarget = false;
            var dotRt = dotRaw.rectTransform;
            dotRt.anchorMin = dotRt.anchorMax = Vector2.up;
            dotRt.pivot = new Vector2(0f, 0.5f);
            dotRt.anchoredPosition = new Vector2(38f, -94f);
            dotRt.sizeDelta = new Vector2(20f, 20f);

            _headerSub = MakeText(card.transform, "Sub",
                LocalizationDB.T(HrRu, HrEn, HrZh),
                16, IndieInk, GetBoldFont(), TextAnchor.MiddleLeft);
            SetRect(_headerSub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(66f, -108f), new Vector2(-38f, -80f));

            // Inner kraft paper well (indie_section_kraft.png) with RectMask2D feed inside
            var well = CreateIndieSliced(card.transform, "MessagesWell",
                "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var wellRt = well.GetComponent<RectTransform>();
            SetRect(wellRt, Vector2.zero, Vector2.one, new Vector2(30f, 108f), new Vector2(-34f, -116f));

            var feed = new GameObject("MessagesFeed");
            feed.transform.SetParent(well.transform, false);
            var feedRt = feed.AddComponent<RectTransform>();
            SetRect(feedRt, Vector2.zero, Vector2.one, new Vector2(16f, 14f), new Vector2(-18f, -14f));
            feed.AddComponent<RectMask2D>();
            var vlg = feed.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _messagesContainer = feed.transform;

            // Typing indicator just below the kraft well
            _typingIndicator = MakeText(card.transform, "TypingIndicator", string.Empty,
                15, IndieMuted, GetBodyFont(), TextAnchor.MiddleLeft);
            _typingIndicator.fontStyle = FontStyle.Italic;
            SetRect(_typingIndicator.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(36f, 74f), new Vector2(-36f, 102f));

            // Bottom physical keycap hints bar (SPACE -> далее, ESC -> сразу в холл)
            var footer = new GameObject("KeycapFooter");
            footer.transform.SetParent(card.transform, false);
            var footerRt = footer.AddComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.offsetMin = new Vector2(34f, 20f);
            footerRt.offsetMax = new Vector2(-38f, 68f);

            var footerHlg = footer.AddComponent<HorizontalLayoutGroup>();
            footerHlg.spacing = 12f;
            footerHlg.childAlignment = TextAnchor.MiddleCenter;
            footerHlg.childControlWidth = false;
            footerHlg.childControlHeight = false;
            footerHlg.childForceExpandWidth = false;
            footerHlg.childForceExpandHeight = false;

            CreateIndieKeycap(footer.transform, "SPACE", out _);
            _nextHintLabel = MakeFooterHintLabel(footer.transform, "NextHint",
                LocalizationDB.T("далее", "next", "继续"));

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(footer.transform, false);
            var spacerRt = spacer.AddComponent<RectTransform>();
            spacerRt.sizeDelta = new Vector2(36f, 10f);

            CreateIndieKeycap(footer.transform, "ESC", out _);
            _skipHintLabel = MakeFooterHintLabel(footer.transform, "SkipHint",
                LocalizationDB.T("сразу в холл", "enter lobby", "跳过"));

            return _root;
        }

        public void ResetAndStart()
        {
            _shownCount = 0;
            _openedFrame = Time.frameCount;
            _beatAge = 0f;
            _dissolving = false;
            _dissolveTimer = 0f;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;

            if (_messagesContainer != null)
            {
                for (int i = _messagesContainer.childCount - 1; i >= 0; i--)
                {
                    var childGo = _messagesContainer.GetChild(i).gameObject;
                    childGo.SetActive(false); // Destroy is deferred; old rows must leave the layout now.
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(childGo);
                    else
                        UnityEngine.Object.DestroyImmediate(childGo);
                }
            }

            if (_headerTitle != null)
            {
                _headerTitle.font = GetHeavyFont();
                _headerTitle.text = LocalizationDB.T("ЭНТРОПИК — КОРПОРАТИВНЫЙ ЧАТ", "ENTROPIC — WORKSPACE CHAT", "熵能 — 企业聊天");
            }
            if (_headerSub != null)
            {
                _headerSub.font = GetBoldFont();
                _headerSub.text = LocalizationDB.T(HrRu, HrEn, HrZh);
            }
            if (_nextHintLabel != null)
            {
                _nextHintLabel.font = GetBoldFont();
                _nextHintLabel.text = LocalizationDB.T("далее", "next", "继续");
                ResizeHintLabel(_nextHintLabel);
            }
            if (_skipHintLabel != null)
            {
                _skipHintLabel.font = GetBoldFont();
                _skipHintLabel.text = LocalizationDB.T("сразу в холл", "enter lobby", "跳过");
                ResizeHintLabel(_skipHintLabel);
            }

            FitCardToCanvas();
            RevealNextBeat();
        }

        private void FitCardToCanvas()
        {
            if (_cardRect == null || !(_cardRect.parent is RectTransform viewport)) return;
            Vector2 available = viewport.rect.size;
            if (available.x <= 0f || available.y <= 0f) return;
            // Preserve the five-row layout and space for the corner tape even on ultrawide canvases.
            Vector2 size = _cardRect.rect.size + new Vector2(80f, 64f);
            float scale = Mathf.Min(1f, Mathf.Min(available.x / size.x, available.y / size.y));
            if (!Mathf.Approximately(_cardRect.localScale.x, scale))
                _cardRect.localScale = Vector3.one * scale;
        }

        public void Tick(float unscaledDt)
        {
            FitCardToCanvas();
            if (_dissolving)
            {
                _dissolveTimer += unscaledDt;
                float t = Mathf.Clamp01(_dissolveTimer / 0.45f);
                if (_canvasGroup != null) _canvasGroup.alpha = 1f - t;
                if (t >= 1f)
                {
                    _dissolving = false;
                    StudioAudioSystem.Instance?.StopComicNarration();
                    GameStateManager.Instance?.SetScreen(GameScreen.Playing);
                }
                return;
            }

            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                BeginDissolveIntoLobby();
                return;
            }

            _beatAge += unscaledDt;
            // Ignore the press that opened the chat, not a deliberate press on the next frame.
            bool manualAdvance = Time.frameCount != _openedFrame &&
                (GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetMouseButtonDown(0));
            if (manualAdvance || _beatAge >= _readingDelay)
            {
                if (_shownCount >= Beats.Length)
                    BeginDissolveIntoLobby();
                else
                    RevealNextBeat();
            }
        }

        private void BeginDissolveIntoLobby()
        {
            if (_dissolving) return;
            _dissolving = true;
            _dissolveTimer = 0f;
            if (_typingIndicator != null) _typingIndicator.text = string.Empty;
        }

        private void RevealNextBeat()
        {
            if (_shownCount >= Beats.Length || _messagesContainer == null) return;
            var beat = Beats[_shownCount];
            _shownCount++;
            _beatAge = 0f;

            string bodyText = LocalizationDB.T(beat.BodyRu, beat.BodyEn, beat.BodyZh);
            float charactersPerSecond = LocalizationDB.IsZh ? 7f : 20f;
            _readingDelay = Mathf.Max(beat.AutoDelay, 0.5f + bodyText.Length / charactersPerSecond);
            SpawnMessageBubble(beat, bodyText);
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.55f);

            if (_typingIndicator != null)
            {
                _typingIndicator.font = GetBodyFont();
                if (_shownCount < Beats.Length)
                {
                    var next = Beats[_shownCount];
                    _typingIndicator.text = next.FromHero
                        ? LocalizationDB.T("Ты набираешь ответ...", "You are typing...", "正在输入...")
                        : (next.IsSystemBadge
                            ? LocalizationDB.T("Система активирует пропуск...", "Activating security badge...", "正在激活门禁...")
                            : LocalizationDB.T("Вероника печатает...", "Veronika is typing...", "维罗妮卡正在输入..."));
                }
                else
                {
                    _typingIndicator.text = LocalizationDB.T("Вход в холл Этажа 1...", "Entering Floor 1 Lobby...", "正在进入一楼大厅...");
                }
            }
        }

        private void SpawnMessageBubble(ChatBeat beat, string bodyText)
        {
            var row = new GameObject($"MsgRow_{_shownCount}");
            row.transform.SetParent(_messagesContainer, false);
            var rowHlg = row.AddComponent<HorizontalLayoutGroup>();
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;
            rowHlg.childForceExpandWidth = false;
            rowHlg.childForceExpandHeight = false;
            rowHlg.childAlignment = beat.IsSystemBadge
                ? TextAnchor.MiddleCenter
                : (beat.FromHero ? TextAnchor.UpperRight : TextAnchor.UpperLeft);

            string spriteFile = beat.IsSystemBadge
                ? "indie_btn_green.png"
                : (beat.FromHero ? "indie_btn_crimson.png" : "indie_btn_cream.png");
            var border = new Vector4(28, 36, 32, 28);

            var bubble = new GameObject("Bubble");
            bubble.transform.SetParent(row.transform, false);
            var img = bubble.AddComponent<Image>();
            var sp = GetIndieSprite(spriteFile, border);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.25f;
                img.color = Color.white;
            }
            else
            {
                img.color = IndieCream;
            }
            img.raycastTarget = false;

            var le = bubble.AddComponent<LayoutElement>();
            le.preferredWidth = beat.IsSystemBadge ? 840f : 748f;
            le.flexibleWidth = 0f;

            var innerVlg = bubble.AddComponent<VerticalLayoutGroup>();
            // Extra bottom & right padding compensates for the hand-drawn 3D bottom lip and drop shadow
            innerVlg.padding = beat.IsSystemBadge
                ? new RectOffset(22, 26, 12, 18)
                : new RectOffset(22, 26, 11, 18);
            innerVlg.spacing = 4f;
            innerVlg.childControlWidth = true;
            innerVlg.childControlHeight = true;
            innerVlg.childForceExpandWidth = true;
            innerVlg.childForceExpandHeight = false;

            if (!beat.IsSystemBadge)
            {
                string sender = LocalizationDB.T(beat.SenderRu, beat.SenderEn, beat.SenderZh);
                var meta = MakeText(bubble.transform, "Meta", $"{sender}   {beat.TimeLabel}",
                    13, beat.FromHero ? IndieHeroMeta : IndieOchre, GetHeavyFont(), TextAnchor.MiddleLeft);
                meta.gameObject.AddComponent<LayoutElement>().minHeight = 18f;
            }

            var body = MakeText(bubble.transform, "Body", bodyText,
                beat.IsSystemBadge ? 16 : 17,
                beat.IsSystemBadge ? IndieInk : (beat.FromHero ? IndieCream : IndieInk),
                beat.IsSystemBadge ? GetHeavyFont() : GetBoldFont(),
                beat.IsSystemBadge ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft);
            body.lineSpacing = 1.12f;
            body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        // ============================================================
        // Indie Cardstock Helpers (matching GameUIManager.cs)
        // ============================================================
        private Font GetHeavyFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_heavyFont == null)
                _heavyFont = RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf")
                          ?? LocalizationDB.GetDisplayFont();
            return _heavyFont;
        }

        private Font GetBoldFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_boldFont == null)
                _boldFont = RuntimeModelLoader.LoadFontOrBuiltin("03_Golos_Text.ttf")
                         ?? LocalizationDB.GetBodyFont();
            return _boldFont;
        }

        private Font GetBodyFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_bodyFont == null)
                _bodyFont = RuntimeModelLoader.LoadFontOrBuiltin("03_Golos_Text.ttf")
                         ?? GetBoldFont();
            return _bodyFont;
        }

        private Sprite GetIndieSprite(string fileName, Vector4 border)
        {
            string key = fileName + "_" + border.x + "_" + border.y;
            if (_indieSprites.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", fileName);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _indieSprites[key] = sp;
            return sp;
        }

        private GameObject CreateIndieSliced(Transform parent, string name, string spriteFile, Vector4 border,
            Vector2 pos, Vector2 size, Vector2 ancMin, Vector2 ancMax, Vector2 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            var sp = GetIndieSprite(spriteFile, border);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                float vSum = border.y + border.w;
                float hSum = border.x + border.z;
                float ppu = 1f;
                if (vSum > size.y - 12f && size.y > 16f) ppu = Mathf.Max(ppu, vSum / (size.y - 12f));
                if (hSum > size.x - 12f && size.x > 16f) ppu = Mathf.Max(ppu, hSum / (size.x - 12f));
                img.pixelsPerUnitMultiplier = ppu;
                img.color = Color.white;
            }
            else
            {
                img.color = IndieCream;
            }
            var rt = img.rectTransform;
            rt.anchorMin = ancMin;
            rt.anchorMax = ancMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private void AddIndieTapeStrip(Transform parent, string name, Vector2 pos, Vector2 anchor, float angleDeg, float width = 148f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = GetIndieSprite("indie_tape.png", Vector4.zero);
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, width * 0.25f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        }

        private GameObject CreateIndieKeycap(Transform parent, string keyLabel, out float measuredWidth)
        {
            var cap = CreateIndieSliced(parent, "Key_" + keyLabel, "indie_keycap.png", new Vector4(18, 28, 20, 18),
                Vector2.zero, new Vector2(54f, 44f), Vector2.up, Vector2.up, new Vector2(0.5f, 0.5f));
            cap.GetComponent<Image>().raycastTarget = false;

            var txtGo = new GameObject("KeyText");
            txtGo.transform.SetParent(cap.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.text = keyLabel;
            txt.font = GetHeavyFont();
            txt.fontSize = 15;
            txt.color = IndieInk;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            float textW = Mathf.Ceil(txt.preferredWidth);
            measuredWidth = Mathf.Clamp(textW + 38f, 54f, 132f);
            cap.GetComponent<RectTransform>().sizeDelta = new Vector2(measuredWidth, 44f);

            var trt = txt.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(-1f, 5f);
            trt.sizeDelta = new Vector2(measuredWidth - 12f, 28f);

            return cap;
        }

        private Text MakeFooterHintLabel(Transform parent, string name, string content)
        {
            var t = MakeText(parent, name, content, 16, IndieInk, GetBoldFont(), TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            ResizeHintLabel(t);
            return t;
        }

        private static void ResizeHintLabel(Text t)
        {
            if (t == null) return;
            float w = Mathf.Ceil(t.preferredWidth) + 8f;
            t.rectTransform.sizeDelta = new Vector2(Mathf.Max(60f, w), 36f);
        }

        private static Text MakeText(Transform parent, string name, string content, int size, Color32 color, Font font, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font != null ? font : LocalizationDB.GetGameplayFont();
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static void SetRect(RectTransform rt, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
