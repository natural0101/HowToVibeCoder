using System;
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

        private const float ReceiptDelay = 0.65f;
        private const float ExitDuration = 0.45f;
        private const float SkipExitDuration = 0.26f;
        private static readonly Vector2 CardAtRest = new Vector2(0f, 4f);

        private readonly Func<string, Vector4, Sprite> _getIndieSprite;
        private Font _heavyFont;
        private Font _boldFont;
        private Font _bodyFont;

        private GameObject _root;
        private Image _scrim;
        private RectTransform _cardRect;
        private CanvasGroup _cardGroup;
        private CanvasGroup _footerGroup;
        private Transform _messagesContainer;
        private GameObject _typingRow;
        private RawImage _onlineDot;
        private RawImage _receiptDot;
        private Text _pendingReceipt;
        private Text _headerTitle;
        private Text _headerSub;
        private Text _nextHintLabel;
        private Text _skipHintLabel;

        private int _shownCount;
        private int _openedFrame;
        private float _beatAge;
        private float _readingDelay;
        private float _typingAt;
        private bool _dissolving;
        private float _dissolveTimer;
        private float _dissolveDuration;

        public IntroOnboardingMessenger(Func<string, Vector4, Sprite> getIndieSprite)
        {
            _getIndieSprite = getIndieSprite;
        }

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
            _scrim = _root.AddComponent<Image>();
            _scrim.color = ShellTheme.Scrim;
            _scrim.raycastTarget = true;

            // Main 9-sliced cream cardstock panel (1020 x 820) matching showcase_settings_console.png
            var card = CreateIndieSliced(_root.transform, "OnboardingMessengerCard",
                "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                CardAtRest, new Vector2(1020f, 820f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _cardRect = card.GetComponent<RectTransform>();
            _cardGroup = card.AddComponent<CanvasGroup>();

            // Diagonal masking tape strips on top corners
            AddIndieTapeStrip(card.transform, "IntroTapeTL", new Vector2(36f, -12f), new Vector2(0f, 1f), 28f, 144f);
            AddIndieTapeStrip(card.transform, "IntroTapeTR", new Vector2(-36f, -12f), new Vector2(1f, 1f), -26f, 144f);

            // Top header ink pill
            var headerPill = CreateIndieSliced(card.transform, "HeaderPill",
                "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(34f, -24f), new Vector2(540f, 52f),
                Vector2.up, Vector2.up, Vector2.up);
            _headerTitle = MakeText(headerPill.transform, "Title",
                LocalizationDB.T("ЭНТРОПИК — КОРПОРАТИВНЫЙ ЧАТ", "ENTROPIC — WORKSPACE CHAT", "熵能 — 企业聊天"),
                19, ShellTheme.Amber, GetHeavyFont(), TextAnchor.MiddleLeft);
            SetRect(_headerTitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 6f), new Vector2(-18f, -2f));

            _onlineDot = CreateStatusDot(card.transform, "OnlineDot");
            var dotRt = _onlineDot.rectTransform;
            dotRt.anchorMin = dotRt.anchorMax = Vector2.up;
            dotRt.pivot = new Vector2(0f, 0.5f);
            dotRt.anchoredPosition = new Vector2(38f, -94f);
            dotRt.sizeDelta = new Vector2(20f, 20f);

            _headerSub = MakeText(card.transform, "Sub", string.Empty,
                16, ShellTheme.Ink, GetBoldFont(), TextAnchor.MiddleLeft);
            SetRect(_headerSub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(66f, -108f), new Vector2(-38f, -80f));
            SetChatOpen(true);

            // Inner kraft paper well (indie_section_kraft.png) with RectMask2D feed inside
            var well = CreateIndieSliced(card.transform, "MessagesWell",
                "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var wellRt = well.GetComponent<RectTransform>();
            SetRect(wellRt, Vector2.zero, Vector2.one, new Vector2(30f, 82f), new Vector2(-34f, -116f));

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

            // Bottom physical keycap hints bar (SPACE -> далее, ESC -> сразу в холл)
            var footer = new GameObject("KeycapFooter");
            footer.transform.SetParent(card.transform, false);
            var footerRt = footer.AddComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.offsetMin = new Vector2(34f, 20f);
            footerRt.offsetMax = new Vector2(-38f, 68f);
            _footerGroup = footer.AddComponent<CanvasGroup>();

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
                LocalizationDB.T("сразу в холл", "enter lobby", "直接进入大厅"));

            return _root;
        }

        public void ResetAndStart()
        {
            _shownCount = 0;
            _openedFrame = Time.frameCount;
            _beatAge = 0f;
            _typingRow = null;
            _pendingReceipt = null;
            _receiptDot = null;
            _dissolving = false;
            _dissolveTimer = 0f;
            ApplyExitPose(0f);

            if (_messagesContainer != null)
            {
                for (int i = _messagesContainer.childCount - 1; i >= 0; i--)
                {
                    RemoveRow(_messagesContainer.GetChild(i).gameObject);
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
                SetChatOpen(true);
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
                _skipHintLabel.text = LocalizationDB.T("сразу в холл", "enter lobby", "直接进入大厅");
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
                float t = Mathf.Clamp01(_dissolveTimer / _dissolveDuration);
                ApplyExitPose(t);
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
                BeginDissolveIntoLobby(SkipExitDuration);
                return;
            }

            _beatAge += unscaledDt;
            // Ignore the press that opened the chat, not a deliberate press on the next frame.
            bool manualAdvance = Time.frameCount != _openedFrame &&
                (GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetMouseButtonDown(0));
            if (manualAdvance || _beatAge >= _readingDelay)
            {
                if (_shownCount >= Beats.Length)
                    BeginDissolveIntoLobby(ExitDuration);
                else
                    RevealNextBeat();
                return;
            }

            if (_pendingReceipt != null && _beatAge >= ReceiptDelay)
                MarkReplyRead();
            if (_shownCount > 0 && _shownCount < Beats.Length && _typingRow == null && _beatAge >= _typingAt)
                ShowTypingPreview(Beats[_shownCount]);
        }

        private void BeginDissolveIntoLobby(float duration)
        {
            if (_dissolving) return;
            _dissolving = true;
            _dissolveTimer = 0f;
            _dissolveDuration = duration;
            ClearTypingPreview();
            SetChatOpen(false);
        }

        private void ApplyExitPose(float progress)
        {
            if (!_cardRect) return;
            // Reveal the live lobby around the still-readable paper before putting the chat away.
            _scrim.canvasRenderer.SetAlpha(Mathf.SmoothStep(1f, 0f, progress / 0.72f));
            _footerGroup.alpha = Mathf.SmoothStep(1f, 0f, progress / 0.4f);
            float paper = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 1f, progress));
            _cardGroup.alpha = 1f - paper;
            _cardRect.anchoredPosition = CardAtRest + Vector2.down * (22f * _cardRect.localScale.y * paper);
        }

        private void RevealNextBeat()
        {
            if (_shownCount >= Beats.Length || _messagesContainer == null) return;
            ClearTypingPreview();
            MarkReplyRead(); // A manual advance can land before the usual receipt delay.
            var beat = Beats[_shownCount];
            _shownCount++;
            _beatAge = 0f;

            string bodyText = LocalizationDB.T(beat.BodyRu, beat.BodyEn, beat.BodyZh);
            float charactersPerSecond = LocalizationDB.IsZh ? 7f : 20f;
            _readingDelay = Mathf.Max(beat.AutoDelay, 0.5f + bodyText.Length / charactersPerSecond);
            SpawnMessageBubble(beat, bodyText);
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.55f);

            if (_shownCount < Beats.Length)
            {
                var next = Beats[_shownCount];
                string draft = LocalizationDB.T(next.BodyRu, next.BodyEn, next.BodyZh);
                float typingDuration = next.IsSystemBadge ? 0.7f :
                    Mathf.Clamp(draft.Length / (3f * charactersPerSecond), 0.8f, 1.8f);
                // Anticipation occupies the tail of the reading window, not extra waiting time.
                _typingAt = _readingDelay - typingDuration;
            }
            else
            {
                SetChatOpen(false);
            }
        }

        private RawImage CreateStatusDot(Transform parent, string name)
        {
            var dot = new GameObject(name).AddComponent<RawImage>();
            dot.transform.SetParent(parent, false);
            var sprite = _getIndieSprite("indie_icon_dot_green.png", Vector4.zero);
            dot.texture = sprite ? sprite.texture : null;
            dot.color = sprite ? Color.white : Color.clear; // The label alone is preferable to a fallback square.
            dot.raycastTarget = false;
            return dot;
        }

        private void SetChatOpen(bool open)
        {
            if (_headerSub == null) return;
            _onlineDot.enabled = open;
            _headerSub.color = open ? ShellTheme.Online : ShellTheme.Muted;
            _headerSub.text = open
                ? LocalizationDB.T("Вероника, HR — в сети", "Veronika, HR — online", "维罗妮卡（人力资源）在线")
                : LocalizationDB.T("Чат завершён. Вход в холл…", "Chat ended. Entering the lobby…", "聊天已结束，正在进入大厅…");
        }

        private void MarkReplyRead()
        {
            if (_pendingReceipt == null) return;
            _pendingReceipt.text = LocalizationDB.T("Прочитано", "Read", "已读");
            _receiptDot.enabled = true;
            _pendingReceipt = null;
        }

        private static void RemoveRow(GameObject row)
        {
            row.SetActive(false); // Destroy is deferred; the layout must release its space now.
            if (Application.isPlaying) UnityEngine.Object.Destroy(row);
            else UnityEngine.Object.DestroyImmediate(row);
        }

        private void ClearTypingPreview()
        {
            if (_typingRow == null) return;
            RemoveRow(_typingRow);
            _typingRow = null;
        }

        private void ShowTypingPreview(ChatBeat next)
        {
            var bubble = CreateBubble(next, "TypingRow", true);
            _typingRow = bubble.transform.parent.gameObject;
            string action = next.IsSystemBadge
                ? LocalizationDB.T("Оформляется пропуск…", "Issuing badge…", "正在办理门禁卡…")
                : next.FromHero
                    ? LocalizationDB.T("Ты набираешь ответ…", "You’re typing…", "你正在输入…")
                    : LocalizationDB.T("Вероника печатает…", "Veronika is typing…", "维罗妮卡正在输入…");
            var label = MakeText(bubble.transform, "TypingIndicator", action, 15,
                next.FromHero ? ShellTheme.HeroMeta : ShellTheme.Ink, GetBodyFont(), TextAnchor.MiddleLeft);
            FitBubbleWidth(bubble, label, 0f, 748f);
        }

        private VerticalLayoutGroup CreateBubble(ChatBeat beat, string rowName, bool preview)
        {
            var row = new GameObject(rowName);
            row.transform.SetParent(_messagesContainer, false);
            var rowHlg = row.AddComponent<HorizontalLayoutGroup>();
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;
            rowHlg.childForceExpandWidth = false;
            rowHlg.childForceExpandHeight = false;
            rowHlg.childAlignment = beat.IsSystemBadge
                ? TextAnchor.MiddleCenter
                : (beat.FromHero ? TextAnchor.UpperRight : TextAnchor.UpperLeft);

            string spriteFile = beat.IsSystemBadge ? (preview ? "indie_btn_amber.png" : "indie_btn_green.png")
                : (beat.FromHero ? "indie_btn_ink.png" : "indie_btn_cream.png");
            var border = new Vector4(28, 36, 32, 28);

            var bubble = new GameObject("Bubble");
            bubble.transform.SetParent(row.transform, false);
            var img = bubble.AddComponent<Image>();
            var sp = _getIndieSprite(spriteFile, border);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = preview ? 2f : 1.25f;
                img.color = Color.white;
            }
            else
            {
                img.color = beat.FromHero ? ShellTheme.Ink : (beat.IsSystemBadge ? ShellTheme.Amber : ShellTheme.Cream);
            }
            img.raycastTarget = false;

            var innerVlg = bubble.AddComponent<VerticalLayoutGroup>();
            // Pad the visible paper face, not the transparent edge and bottom-right printed shadow.
            innerVlg.padding = preview ? new RectOffset(16, 20, 7, 11) : new RectOffset(22, 28, 12, 18);
            innerVlg.spacing = 3f;
            innerVlg.childControlWidth = true;
            innerVlg.childControlHeight = true;
            innerVlg.childForceExpandWidth = true;
            innerVlg.childForceExpandHeight = false;
            return innerVlg;
        }

        private void SpawnMessageBubble(ChatBeat beat, string bodyText)
        {
            var bubble = CreateBubble(beat, $"MsgRow_{_shownCount}", false);
            float metaWidth = 0f;
            if (!beat.IsSystemBadge)
            {
                var meta = new GameObject("Meta").AddComponent<HorizontalLayoutGroup>();
                meta.transform.SetParent(bubble.transform, false);
                meta.spacing = 8f;
                meta.childAlignment = TextAnchor.MiddleLeft;
                meta.childControlWidth = meta.childControlHeight = true;
                meta.childForceExpandWidth = meta.childForceExpandHeight = false;
                Color32 ink = beat.FromHero ? ShellTheme.HeroMeta : ShellTheme.Ochre;
                string sender = LocalizationDB.T(beat.SenderRu, beat.SenderEn, beat.SenderZh);
                var name = MakeText(meta.transform, "Sender", sender, 14, ink, GetHeavyFont(), TextAnchor.MiddleLeft);
                name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                MakeText(meta.transform, "Time", beat.TimeLabel, 14, ink, GetBodyFont(), TextAnchor.MiddleRight);
                if (beat.FromHero)
                {
                    _receiptDot = CreateStatusDot(meta.transform, "ReadDot");
                    var slot = _receiptDot.gameObject.AddComponent<LayoutElement>();
                    slot.preferredWidth = slot.preferredHeight = 16f;
                    _receiptDot.enabled = false;
                    _pendingReceipt = MakeText(meta.transform, "Receipt", LocalizationDB.T("Прочитано", "Read", "已读"),
                        14, ShellTheme.HeroMeta, GetBodyFont(), TextAnchor.MiddleRight);
                    // Reserve the longer label so the timestamp stays put when the receipt changes.
                    float readWidth = _pendingReceipt.preferredWidth;
                    _pendingReceipt.text = LocalizationDB.T("Отправлено", "Sent", "已发送");
                    _pendingReceipt.gameObject.AddComponent<LayoutElement>().preferredWidth =
                        Mathf.Ceil(Mathf.Max(readWidth, _pendingReceipt.preferredWidth)) + 2f;
                }
                meta.CalculateLayoutInputHorizontal();
                metaWidth = meta.preferredWidth;
            }

            var body = MakeText(bubble.transform, "Body", bodyText,
                beat.IsSystemBadge ? 16 : 17,
                beat.FromHero ? ShellTheme.Cream : ShellTheme.Ink,
                beat.IsSystemBadge ? GetHeavyFont() : GetBoldFont(),
                beat.IsSystemBadge ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft);
            body.lineSpacing = LocalizationDB.IsZh ? 1.16f : 1.12f;
            FitBubbleWidth(bubble, body, metaWidth, beat.IsSystemBadge ? 840f : 748f);
        }

        private static void FitBubbleWidth(VerticalLayoutGroup bubble, Text text, float metaWidth, float maxWidth)
        {
            float width = Mathf.Ceil(Mathf.Max(text.preferredWidth, metaWidth)) + bubble.padding.horizontal + 2f;
            var size = bubble.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = Mathf.Min(width, maxWidth);
            size.flexibleWidth = 0f; // Align the paper to its sender instead of stretching it across the row.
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

        private GameObject CreateIndieSliced(Transform parent, string name, string spriteFile, Vector4 border,
            Vector2 pos, Vector2 size, Vector2 ancMin, Vector2 ancMax, Vector2 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            var sp = _getIndieSprite(spriteFile, border);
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
                img.color = spriteFile == "indie_btn_ink.png" ? ShellTheme.Ink : ShellTheme.Cream;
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
            img.sprite = _getIndieSprite("indie_tape.png", Vector4.zero);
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
            txt.color = ShellTheme.Ink;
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
            var t = MakeText(parent, name, content, 16, ShellTheme.Ink, GetBoldFont(), TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            ResizeHintLabel(t);
            return t;
        }

        private static void ResizeHintLabel(Text t)
        {
            if (t == null) return;
            t.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(t.preferredWidth) + 2f, 36f);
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
