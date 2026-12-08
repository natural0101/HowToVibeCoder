using System;
using UnityEngine;
using UnityEngine.UI;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;

namespace HowToVibeCoder.UI
{
    /// <summary>
    /// Modern 2026 diegetic onboarding messenger -> Live 3D Cold Open (B->A format).
    /// Replaces the old 8-panel AI-generated comic with a crisp translucent 2026 corporate chat
    /// overlaid directly on top of the live 3D Floor 1 lobby, dissolving smoothly into gameplay.
    /// Zero flat black loading screens, zero AI-slop raster panels, keeps 90s hero + frogs canon.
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

        private static readonly ChatBeat[] Beats =
        {
            new ChatBeat(
                fromHero: false, isSystemBadge: false,
                "Вероника, HR ЭНТРОПИК", "Veronika, ENTROPIK HR", "维罗妮卡 (HR)",
                "09:00",
                "Добро пожаловать в башню «ЭНТРОПИК». Вы правда совладелец завода электроники 1998 года, который стоял на этом месте?",
                "Welcome to ENTROPIK Tower. Are you really the 1998 electronics factory co-owner who owned this plot?",
                "欢迎来到熵控大厦。您真的是1998年这片地皮上电子厂的股东吗？",
                4.0f),
            new ChatBeat(
                fromHero: true, isSystemBadge: false,
                "Ты (Совладелец из 90-х)", "You (90s Co-Owner)", "你（90年代股东）",
                "09:00",
                "Вернулся за своей долей. Где фаундер, где касса — и почему у вас стойка B12 дымится, а всем плевать?",
                "Came back for my stake. Where's the founder, where's the safe — and why is rack B12 smoking while nobody cares?",
                "我来拿回我的股份。创始人在哪？保险箱在哪？还有B12机柜都在冒烟了，怎么没人管？",
                4.0f),
            new ChatBeat(
                fromHero: false, isSystemBadge: false,
                "Вероника, HR ЭНТРОПИК", "Veronika, ENTROPIK HR", "维罗妮卡 (HR)",
                "09:01",
                "Фаундер ночью улетел с кассой в Дубай. За главного остался ИИ-директор «Нулевой Промпт» — он запер лифт наверх и развёл по этажам «жабычей».",
                "The founder flew to Dubai with the treasury last night. AI Director 'Zero Prompt' is in charge now — locked the upper elevator and flooded the floors with 'froggies'.",
                "创始人昨晚卷款飞迪拜了。现在由AI总监“零号提示词”当家——他锁了上楼的电梯，还放满了一楼的“青蛙Bug”。",
                4.6f),
            new ChatBeat(
                fromHero: false, isSystemBadge: false,
                "Вероника, HR ЭНТРОПИК", "Veronika, ENTROPIK HR", "维罗妮卡 (HR)",
                "09:01",
                "Хочешь вернуть свои деньги — начинай с ресепшена на первом этаже. Паяльник у тебя с собой, так что прорвёшься.",
                "Want your money back? Start at Floor 1 reception. You brought your soldering iron, so you'll manage.",
                "想拿回你的钱就从一楼前台开始。你自带电烙铁，肯定能杀上去。",
                4.2f),
            new ChatBeat(
                fromHero: false, isSystemBadge: true,
                "ЭНТРОПИК — СИСТЕМА ДОСТУПА", "ENTROPIK ACCESS SYSTEM", "ENTROPIK 门禁系统",
                "09:02",
                "ПРОПУСК ВЫДАН — ЭТАЖ 1 «ЭНТРОПИК» — СМЕНА НАЧАТА",
                "BADGE ISSUED — FLOOR 1 'ENTROPIK' — SHIFT STARTED",
                "门禁卡已发放 — 第1层“熵控大厦” — 开始行动",
                2.2f),
        };

        private static readonly Color32 ScrimColor       = new Color32(11, 14, 20, 148);
        private static readonly Color32 PhoneShellColor  = new Color32(18, 22, 30, 242);
        private static readonly Color32 HeaderColor      = new Color32(24, 30, 42, 255);
        private static readonly Color32 BubbleHrColor    = new Color32(34, 42, 58, 255);
        private static readonly Color32 BubbleHeroColor  = new Color32(138, 36, 48, 255);
        private static readonly Color32 BubbleSysColor   = new Color32(28, 72, 54, 255);
        private static readonly Color32 TextPrimary      = new Color32(244, 246, 250, 255);
        private static readonly Color32 TextMuted        = new Color32(162, 174, 194, 255);
        private static readonly Color32 AccentEmerald    = new Color32(74, 222, 128, 255);
        private static readonly Color32 AccentAmber      = new Color32(245, 194, 92, 255);

        private GameObject _root;
        private CanvasGroup _canvasGroup;
        private Transform _messagesContainer;
        private Text _typingIndicator;
        private Text _footerHint;
        private Text _headerTitle;
        private Text _headerSub;

        private int _shownCount;
        private float _beatAge;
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

            // Translucent architectural scrim so the LIVE 3D lobby is visible behind the onboarding chat!
            var scrim = _root.AddComponent<Image>();
            scrim.color = ScrimColor;
            scrim.raycastTarget = true;

            _canvasGroup = _root.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;

            // Centered 2026 corporate glass messenger card (940 x 760)
            var card = new GameObject("OnboardingMessengerCard");
            card.transform.SetParent(_root.transform, false);
            var cardImg = card.AddComponent<Image>();
            cardImg.color = PhoneShellColor;
            var cardOutline = card.AddComponent<Outline>();
            cardOutline.effectColor = new Color32(255, 255, 255, 36);
            cardOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = new Vector2(0f, 12f);
            cardRt.sizeDelta = new Vector2(940f, 760f);

            // Top corporate messenger header
            var header = new GameObject("Header");
            header.transform.SetParent(card.transform, false);
            var hdrImg = header.AddComponent<Image>();
            hdrImg.color = HeaderColor;
            var hdrRt = header.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.anchoredPosition = Vector2.zero;
            hdrRt.sizeDelta = new Vector2(0f, 78f);

            _headerTitle = MakeText(header.transform, "Title",
                LocalizationDB.T("ЭНТРОПИК — КОРПОРАТИВНЫЙ ЧАТ", "ENTROPIK — WORKSPACE CHAT", "ENTROPIK — 企业聊天"),
                22, TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft);
            SetRect(_headerTitle.rectTransform, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(28f, 0f), new Vector2(-180f, -6f));

            _headerSub = MakeText(header.transform, "Sub",
                LocalizationDB.T("Вероника (HR) — в сети, Москва-Сити, Башня А", "Veronika (HR) — online, Moscow City, Tower A", "维罗妮卡 (HR) — 在线"),
                14, AccentEmerald, FontStyle.Normal, TextAnchor.MiddleLeft);
            SetRect(_headerSub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(28f, 6f), new Vector2(-180f, 0f));

            // Messages vertical feed with RectMask2D to prevent overflow on longer EN/ZH localizations
            var feed = new GameObject("MessagesFeed");
            feed.transform.SetParent(card.transform, false);
            var feedRt = feed.AddComponent<RectTransform>();
            SetRect(feedRt, Vector2.zero, Vector2.one, new Vector2(28f, 92f), new Vector2(-28f, -94f));
            feed.AddComponent<RectMask2D>();
            var vlg = feed.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _messagesContainer = feed.transform;

            // Typing indicator just above footer
            _typingIndicator = MakeText(card.transform, "TypingIndicator", string.Empty,
                14, TextMuted, FontStyle.Italic, TextAnchor.MiddleLeft);
            SetRect(_typingIndicator.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 52f), new Vector2(-30f, 80f));

            // Clean bottom hint bar (zero `[E]` / `·` AI-slop brackets)
            _footerHint = MakeText(card.transform, "FooterHint",
                LocalizationDB.T("ПРОБЕЛ / КЛИК — далее     ESC — сразу в холл", "SPACE / CLICK — next     ESC — enter lobby", "SPACE / 点击 — 继续     ESC — 跳过"),
                15, AccentAmber, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetRect(_footerHint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 12f), new Vector2(-24f, 46f));

            return _root;
        }

        public void ResetAndStart()
        {
            _shownCount = 0;
            _beatAge = 0f;
            _dissolving = false;
            _dissolveTimer = 0f;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;

            if (_messagesContainer != null)
            {
                for (int i = _messagesContainer.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.Destroy(_messagesContainer.GetChild(i).gameObject);
            }

            if (_headerTitle != null)
                _headerTitle.text = LocalizationDB.T("ЭНТРОПИК — КОРПОРАТИВНЫЙ ЧАТ", "ENTROPIK — WORKSPACE CHAT", "ENTROPIK — 企业聊天");
            if (_headerSub != null)
                _headerSub.text = LocalizationDB.T("Вероника (HR) — в сети, Москва-Сити, Башня А", "Veronika (HR) — online, Moscow City, Tower A", "维罗妮卡 (HR) — 在线");
            if (_footerHint != null)
                _footerHint.text = LocalizationDB.T("ПРОБЕЛ / КЛИК — далее     ESC — сразу в холл", "SPACE / CLICK — next     ESC — enter lobby", "SPACE / 点击 — 继续     ESC — 跳过");

            RevealNextBeat();
        }

        public void Tick(float unscaledDt)
        {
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
            float delay = _shownCount > 0 && _shownCount <= Beats.Length
                ? Beats[_shownCount - 1].AutoDelay
                : 3.5f;

            bool manualAdvance = GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetMouseButtonDown(0);
            if (manualAdvance || _beatAge >= delay)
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

            SpawnMessageBubble(beat);
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.55f);

            if (_typingIndicator != null)
            {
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

        private void SpawnMessageBubble(ChatBeat beat)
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

            var bubble = new GameObject("Bubble");
            bubble.transform.SetParent(row.transform, false);
            var img = bubble.AddComponent<Image>();
            img.color = beat.IsSystemBadge
                ? BubbleSysColor
                : (beat.FromHero ? BubbleHeroColor : BubbleHrColor);

            var le = bubble.AddComponent<LayoutElement>();
            le.preferredWidth = beat.IsSystemBadge ? 840f : 720f;
            le.flexibleWidth = 0f;

            var innerVlg = bubble.AddComponent<VerticalLayoutGroup>();
            innerVlg.padding = new RectOffset(18, 18, 12, 12);
            innerVlg.spacing = 4f;
            innerVlg.childControlWidth = true;
            innerVlg.childControlHeight = true;
            innerVlg.childForceExpandWidth = true;
            innerVlg.childForceExpandHeight = false;

            if (!beat.IsSystemBadge)
            {
                string sender = LocalizationDB.T(beat.SenderRu, beat.SenderEn, beat.SenderZh);
                var meta = MakeText(bubble.transform, "Meta", $"{sender}   {beat.TimeLabel}",
                    13, beat.FromHero ? new Color32(255, 210, 214, 255) : AccentAmber, FontStyle.Bold, TextAnchor.MiddleLeft);
                meta.gameObject.AddComponent<LayoutElement>().minHeight = 18f;
            }

            string bodyText = LocalizationDB.T(beat.BodyRu, beat.BodyEn, beat.BodyZh);
            var body = MakeText(bubble.transform, "Body", bodyText,
                beat.IsSystemBadge ? 16 : 18,
                beat.IsSystemBadge ? AccentEmerald : TextPrimary,
                beat.IsSystemBadge ? FontStyle.Bold : FontStyle.Normal,
                beat.IsSystemBadge ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft);
            body.lineSpacing = 1.18f;
            body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private static Text MakeText(Transform parent, string name, string content, int size, Color32 color, FontStyle style, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = LocalizationDB.GetGameplayFont();
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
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
