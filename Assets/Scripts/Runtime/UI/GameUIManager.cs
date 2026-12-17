using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.Soul;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace HowToVibeCoder.UI
{
    /// <summary>
    /// Anti-slop Unity 6 uGUI Canvas builder & controller for ALL Floor 1 screens:
    /// - 5-Button Main Menu
    /// - First-shift cover and cassette reel
    /// - 8-Panel Voiced Intro Comic (RU/EN)
    /// - Ultra-Clean Minimalist Single-Row Bottom-Left HUD (crisp procedural vector Heart/Bolt/Espresso icons + physical keycaps, zero missing glyphs, zero box clutter)
    /// - Borderless Dark Souls / Sekiro Boss Bar (serif/display title + 10px arterial crimson bar + subtle hairline gold border + ghost drain + 2 phase ticks + 4px cyan shield ONLY when shield > 0)
    /// - Walnut-Brass Character Wardrobe Overlay (right half, unobstructed left 3D stage, live active swatch rings)
    /// - Veronika Arsenal Shop & 777 Slot Machine Roulette
    /// - Elevator Soldering Minigame
    /// - Manila Paper Escape / Decommissioning Dossier
    /// - Pause, Settings (RU/EN + Audio Mixer + Sensitivity), Contracts & LAN Co-op controls.
    /// </summary>
    public sealed partial class GameUIManager : MonoBehaviour
    {
        public static GameUIManager Instance { get; private set; }

        [Header("Typography (Unbounded / Golos Text / JetBrains Mono / Noto CJK)")]
        public Font BodyFont;
        public Font DisplayFont;

        private Font _latinBodyFont;
        private Font _latinDisplayFont;

        // Palette — 1998 Techno-City Art-Deco Noir (zero neon AI-slop, zero middle dots)
        private static readonly Color32 ColWalnutDark = new Color32(28, 19, 16, 242);
        private static readonly Color32 ColWalnutMid = new Color32(46, 30, 24, 242);
        private static readonly Color32 ColBrass = new Color32(198, 158, 86, 255);
        private static readonly Color32 ColBrassHairline = new Color32(198, 158, 86, 175);
        private static readonly Color32 ColIvory = new Color32(240, 228, 202, 255);
        private static readonly Color32 ColMuted = new Color32(178, 164, 142, 235);
        private static readonly Color32 ColCrimson = new Color32(182, 34, 46, 255);
        private static readonly Color32 ColManilaPaper = new Color32(236, 224, 196, 252);
        private static readonly Color32 ColSepiaInk = new Color32(34, 26, 22, 255);
        private static readonly Color32 ColStampRed = new Color32(146, 32, 38, 255);
        private static readonly Color32 ColKeycapBg = new Color32(32, 23, 19, 235);
        private static readonly Color32 ColKeycapEdge = new Color32(14, 9, 8, 240);

        private Canvas _canvas;
        private readonly Dictionary<GameScreen, GameObject> _panels = new Dictionary<GameScreen, GameObject>();

        // UI icons use sprites instead of font-dependent pictograms.
        private Sprite _heartSprite;
        private Sprite _boltSprite;
        private Sprite _coffeeSprite;
        private Sprite _tapeReelSprite;
        private Sprite _checkBoxEmptySprite;
        private Sprite _checkBoxCheckedSprite;
        private Sprite _knobSprite;
        private Sprite _slotNeedleDownSprite;
        private Sprite _slotNeedleUpSprite;
        private Sprite _hitmarkerSprite;
        private Sprite _damageVignetteSprite;
        private Sprite _frogBadgeSprite;
        private Sprite _solderGlowSprite;

        // HUD elements (clean 2026 Indie Playing HUD)
        private RectTransform _hudHpFill;
        private RectTransform _hudStaminaFill;
        private CanvasGroup _hudStaminaGroup;
        private Text _hudConsumableHint;
        private float _hudStaminaVisibleFor;
        private float _hudBaitVisibleFor;
        private int _hudSeenBaitStock = -1;
        private WeaponType _hudSeenWeapon = WeaponType.BareHands;
        private GameObject _hudFrogBadgeObj;
        private Text _hudFrogBadgeText;
        private Text _hudCashText;
        private Text _hudCashPopupText;
        private RectTransform _hudCashPopupRect;
        private float _cashPopupTimer;
        private float _lastSeenCashGainTime = -999f;
        private int _lastSeenCashGainAmount;
        private GameObject _objectiveCard;
        private Text _hudObjectiveText;
        private Text _hudWeaponText;
        private float _itemLabelAge;
        private GameObject _hudDropCoderRow;
        private GameObject _hudMetersPill;
        private GameObject _hudStylePill;
        private Text _hudStyleText;
        private GameObject _hudPagerPill;
        private Text _hudPagerText;
        private const float HudPromptBottom = 188f;
        private const float HudMessageGap = 12f;
        private const float HudDownedGap = 10f;
        private RectTransform _hudPromptRow;
        private RectTransform _hudPromptKeycap;
        private Text _hudPromptKeycapText;
        private Text _hudPromptText;
        private string _hudPromptRawText;
        private Vector2 _hudMessageViewport;
        private float _hudMessageScale;
        private Text _hudBannerText;
        private GameObject _hudBannerObj;
        private RectTransform _hudBannerRect;
        private string _hudBannerRawText;
        private Image _crosshairDot;
        private Image _hitmarkerImg;
        private Image _damageVignette;

        // Co-op Playing HUD elements (hidden in Solo so Solo HUD stays ultra-clean)
        private GameObject _hudCoopStripRoot;
        private RectTransform _hudCoopStripRect;
        private Image _hudVoiceDot;
        private Text _hudVoiceStatusText;
        private Text _hudVoiceTransportText;
        private readonly GameObject[] _hudTeammateRows = new GameObject[2];
        private readonly Image[] _hudTeammateDots = new Image[2];
        private readonly Text[] _hudTeammateNames = new Text[2];
        private readonly Image[] _hudTeammateBadgeBgs = new Image[2];
        private readonly Text[] _hudTeammateBadgeTexts = new Text[2];
        private GameObject _hudDownedBannerObj;
        private Outline _hudDownedBannerOutline;
        private Text _hudDownedTimerText;

        // Borderless Souls Boss Bar elements
        private GameObject _bossBarRoot;
        private CanvasGroup _bossBarGroup;
        private Text _bossTitleText;
        private Text _bossWhisperText;
        private Text _campaignBossHint;
        private RectTransform _localHintShade;
        private object _lastBossHudSource;
        private GameObject _bossWhisperPill;
        private RectTransform _bossHpFill;
        private RectTransform _bossHpGhost;
        private GameObject _bossShieldRow;
        private RectTransform _bossShieldFill;
        private float _bossGhostHp;
        private float _bossLastHp;
        private float _bossGhostHold;

        // Eyecatch & Intro Comic state
        private RawImage _eyecatchImage;
        private RectTransform _eyecatchReel;
        private float _eyecatchTimer;
        private const float EyecatchDuration = 2.2f;

        private IntroOnboardingMessenger _introMessenger;

        // Wardrobe dynamic elements (enamel shell with appearance swatches).
        private int _wardrobeTab;
        private int _wardrobeSkinWeaponIdx = 1; // default Belt (WeaponOrder[1])
        private readonly GameObject[] _wardrobeTabPages = new GameObject[2];
        private readonly Image[] _wardrobeTabBgs = new Image[2];
        private readonly RectTransform[] _wardrobeTabRects = new RectTransform[2];
        private readonly Text[] _wardrobeTabLabels = new Text[2];
        private Button _wardrobeRandomButton;
        private Transform _wardrobeWeaponPillsRoot;
        private Transform _wardrobeSkinsGridRoot;
        private Text _wardrobeSkinsCountText;
        private Text _wardrobeSkinHeader;
        private Text _wardrobeOutfitHeader;
        private Text _wardrobeEyeLabel;
        private Text _wardrobeHatLabel;
        private readonly Image[] _wardrobeSkinRings = new Image[GameAppearance.SkinCount];
        private readonly Image[] _wardrobeOutfitRings = new Image[GameAppearance.OutfitCount];

        // Shop & Animated 777 Slot Machine Roulette
        private const int SlotCardCount = 40;
        private const float SlotCardWidth = 172f;
        private const float SlotCardHeight = 184f;
        private const float SlotCardStride = 186f;
        private Transform _shopListRoot;
        private Text _shopCashHeader;
        private Text _shopGrant;
        private Text _slotHeadlineText;
        private Text _slotSubText;
        private Text _slotReceiptText;
        private Text _slotTerms, _slotStoreText;
        private bool _chargingSpin, _quotedCoupon, _quotedGuest;
        private int _slotOpenedFrame = -1;
        private Text _spinAgainText;
        private Text _shopSpinStatus;
        private string _slotRefusal;
        private float _slotRefusalUntil;
        private GameObject _slotButtonsRow;
        private RectTransform _slotStripRoot;
        private readonly RectTransform[] _slotCardRects = new RectTransform[SlotCardCount];
        private readonly Image[] _slotCardBorders = new Image[SlotCardCount];
        private readonly Image[] _slotCardRarityStripes = new Image[SlotCardCount];
        private readonly RawImage[] _slotCardWeaponIcons = new RawImage[SlotCardCount];
        private readonly Image[] _slotCardSwatches = new Image[SlotCardCount];
        private readonly Text[] _slotCardLabels = new Text[SlotCardCount];
        private readonly Texture2D[] _slotWeaponTextures = new Texture2D[5];
        private int _slotLastTickIndex = -1;
        private float _slotLastElapsed = -1f;
        private bool _slotStripPopulated;

        // Soldering minigame state (real tactile 0.45s pin soldering + molten glow + sparks)
        private readonly bool[] _solderedWires = new bool[4];
        private readonly Button[] _solderWireButtons = new Button[4];
        private readonly Image[] _solderWireBgs = new Image[4];
        private readonly Text[] _solderWireLabels = new Text[4];
        private readonly Image[] _solderWireGlows = new Image[4];
        private readonly RectTransform[] _solderSparks = new RectTransform[6];
        private readonly Image[] _solderSparkImgs = new Image[6];
        private readonly Vector2[] _solderPinPositions =
        {
            new Vector2(472f, -381f),
            new Vector2(711f, -381f),
            new Vector2(952f, -383f),
            new Vector2(319f, -419f)
        };
        private int _activeSolderPin = -1;
        private float _solderAnimTimer;
        private float _solderCompleteDelay;
        private const float SolderPinDuration = 0.45f;
        private Text _solderStatusText;

        // Dossier dynamic texts
        private Text _dossierTitleText;
        private Text _dossierStampText;
        private Text _dossierLeadText;
        private Text _dossierOpt1Text;
        private Text _dossierOpt2Text;
        private Text _dossierOpt1Payout, _dossierOpt2Payout;
        private readonly GameObject[] _dossierPages = new GameObject[5];
        private readonly Button[] _dossierTabs = new Button[5];
        private int _dossierTab;

        // Victory & Knockout dynamic texts
        private RawImage _victoryPosterImage;
        private AspectRatioFitter _victoryPosterAspect;
        private Text _victoryTimeValue;
        private Text _victoryCashValue;
        private Text _victoryCodersValue;
        private Text _victoryShinyValue;
        private Text _victoryVerdictSub;
        private Text _knockoutBodyText;

        // Shift Creation Modal & 3-Player Steam + LAN Co-op Lobby elements
        private GameObject _shiftModeModal;
        private Image _lobbyTransportDot;
        private Text _lobbyTransportBadgeText;
        private Text _lobbyStatusLineText;
        private Text _lobbySlotCountText;
        private readonly Image[] _lobbySlotCardBgs = new Image[3];
        private readonly Image[] _lobbySlotBadgeBgs = new Image[3];
        private readonly Text[] _lobbySlotBadgeTexts = new Text[3];
        private readonly Text[] _lobbySlotNameTexts = new Text[3];
        private readonly Text[] _lobbySlotSubTexts = new Text[3];
        private readonly Image[] _lobbySlotReadyBgs = new Image[3];
        private readonly Text[] _lobbySlotReadyTexts = new Text[3];
        private InputField _lobbyIpInput;
        private Transform _lobbyLanListRoot;
        private Text _lobbyLanEmptyText;
        private Image _lobbyStartBtnBg;
        private Text _lobbyStartBtnLabel, _lobbyBackBtnLabel;
        private Button _lobbyStart;
        private float _lobbyRefreshTimer;
        private int _lobbyLastDiscoveredHash = -1;

        // Pause / Main Menu Save / Settings / Coop state (2026 Viral Steam Indie Sticker/Cardstock UI)
        private const int SettingsTabCount = 4;
        private const int SettingsTabAudio = 0;
        private const int SettingsTabVideo = 1;
        private const int SettingsTabControls = 2;
        private const int SettingsTabCoop = 3;
        private GameScreen _settingsReturnScreen = GameScreen.MainMenu;
        private GameObject _mainMenuContinueBtnObj;
        private bool _continueSolo;
        private static bool IsGuest => LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Guest;
        private RectTransform _mainMenuLowerGroup;
        private Button _pauseResumeButton, _pauseSaveButton;
        private Text _pauseSaveBtnLabel;
        private float _pauseSaveFeedbackTimer;
        private bool _pauseDetachedGuest, _pauseBorrowedHost;
        private Text _coopStatusText;
        private InputField _coopIpInput;
        private Text _pauseTimeCellText;
        private Text _pauseCashCellText;
        private Text _pauseFloorCellText;
        private Text _objectiveTitleText;
        private Text _foyerControls;
        private Text _contractClock;
        private int _incomeFrame = -1, _receiptFrame = -1;
        private long _frameIncome, _receiptTotal;
        private int _receiptBonus;
        private float _receiptTime, _receiptGainStamp;
        private bool _visitorMoved;
        internal string VisibleBanner => _hudBannerObj && _hudBannerObj.activeInHierarchy && _bannerTimer > 0f
            ? _hudBannerRawText : null;
        private Text _victoryStampText;
        private Text _victoryCaptionText;
        private Text _victoryCaptionSubText;
        private Text _victoryArchiveText;
        private Text _victoryContinueText;
        private Text _victoryMenuText;
        private bool _victoryOfferSave, _victoryRetry, _victoryLiftStarted;
        private float _victorySkipAfter;
        private int _settingsTab;
        private readonly GameObject[] _settingsTabPages = new GameObject[SettingsTabCount];
        private readonly Image[] _settingsTabBgs = new Image[SettingsTabCount];
        private readonly RectTransform[] _settingsTabRects = new RectTransform[SettingsTabCount];
        private readonly Text[] _settingsTabLabels = new Text[SettingsTabCount];
        private Text _videoResolutionLabel;
        private Button _videoResolutionPrevious;
        private Button _videoResolutionNext;
        private float _nextSettingsRefresh;
        private readonly Image[] _videoQualityBtnBgs = new Image[3];
        private Image _videoFullscreenBtnBg;
        private Text _videoFullscreenBtnLbl;
        private Image _videoVsyncBtnBg;
        private Text _videoVsyncBtnLbl;
        private readonly Dictionary<(string, Vector4), Sprite> _indieSprites = new Dictionary<(string, Vector4), Sprite>();
        private Font _indieHeavyFont;
        private Font _indieBoldFont;
        private static readonly Color32 IndieInk = ShellTheme.Ink;
        private static readonly Color32 IndieMuted = ShellTheme.Muted;
        private static readonly Color32 IndieCream = ShellTheme.Cream;
        private static readonly Color32 IndieAmber = ShellTheme.Amber;
        private static readonly Color32 IndieEmerald = new Color32(107, 255, 158, 255);
        private static readonly Color32 IndieWhite = new Color32(255, 255, 255, 255);

        private float _bannerTimer;
        private readonly Queue<(string text, float duration)> _bannerQueue = new Queue<(string text, float duration)>();
        private float _menuOrbitAngle;
        private string _autoCaptureMenuShotPath;
        private int _autoCaptureMenuFrames;
        private bool _autoCaptureMenuTriggered;

        private static readonly string[] SlotArt = { "icon_slot_net", "icon_slot_1_belt", "icon_slot_2_solder", "icon_slot_3_uzi", "icon_slot_4_shotgun" };
        private RectTransform _weaponDock;
        private int? _dockInventory;
        private readonly Image[] _slotFrames = new Image[5];
        private readonly RawImage[] _slotIcons = new RawImage[5];
        private readonly Image[] _slotBgImages = new Image[5];
        private readonly Text[] _slotNumberLabels = new Text[5];
        private Text _meters;
        private Image _checkIronBox, _checkCardBox;
        private RectTransform _solderIron;
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            LocalizationDB.EnsureInitialized();
            GameVideoSettings.ApplySaved();
            _latinBodyFont = RuntimeModelLoader.LoadFontOrBuiltin("03_Golos_Text.ttf");
            _latinDisplayFont = RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf");
            RefreshActiveFonts();

            BuildProceduralSprites();
            EnsureEventSystem();
            BuildRootCanvas();
            BuildAllScreens();
            WorldSignLocalizer.EnsureInScene();

            var gsm = GameStateManager.Instance;
            if (gsm != null)
            {
                gsm.OnScreenChanged += HandleScreenChanged;
                gsm.OnBannerRequested += ShowBanner;
                gsm.OnBannerQueued += EnqueueBanner;
                gsm.OnEconomyChanged += RefreshShopIfOpen;
                gsm.OnCashEarned += CountShiftIncome;
                gsm.OnContractPaid += ShowContractReceipt;
                HandleScreenChanged(gsm.CurrentScreen);
            }
            LocalizationDB.OnLanguageChanged += HandleLanguageChanged;
        }

        private void RefreshActiveFonts()
        {
            BodyFont = LocalizationDB.GetBodyFont(_latinBodyFont);
            DisplayFont = LocalizationDB.GetDisplayFont(_latinDisplayFont);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
            if (GameStateManager.Instance != null)
            {
                GameStateManager.Instance.OnScreenChanged -= HandleScreenChanged;
                GameStateManager.Instance.OnBannerRequested -= ShowBanner;
                GameStateManager.Instance.OnBannerQueued -= EnqueueBanner;
                GameStateManager.Instance.OnEconomyChanged -= RefreshShopIfOpen;
                GameStateManager.Instance.OnCashEarned -= CountShiftIncome;
                GameStateManager.Instance.OnContractPaid -= ShowContractReceipt;
            }
            // Art textures belong to the loader; only the sprite wrappers belong to this UI.
            foreach (var sprite in _indieSprites.Values) DestroyUiObject(sprite);
            var proceduralSprites = new[]
            {
                _heartSprite, _boltSprite, _coffeeSprite, _tapeReelSprite, _checkBoxEmptySprite,
                _checkBoxCheckedSprite, _knobSprite, _slotNeedleDownSprite, _slotNeedleUpSprite,
                _hitmarkerSprite, _damageVignetteSprite, _frogBadgeSprite, _solderGlowSprite
            };
            foreach (var sprite in proceduralSprites)
            {
                if (!sprite) continue;
                var texture = sprite.texture;
                DestroyUiObject(sprite);
                DestroyUiObject(texture);
            }
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildRootCanvas()
        {
            var canvasGo = new GameObject("HowToVibeCoder_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Fixed cardstock layouts keep both design dimensions on 4:3 and ultrawide displays.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasGo.AddComponent<GraphicRaycaster>();
        }

        private void BuildAllScreens()
        {
            BuildMainMenuScreen();
            BuildEyecatchScreen();
            BuildIntroComicScreen();
            BuildPlayingHudScreen();
            BuildWardrobeScreen();
            BuildShopScreen();
            BuildSlotMachineScreen();
            BuildSolderingMinigameScreen();
            BuildEscapeDossierScreen();
            BuildPauseScreen();
            BuildSettingsScreen();
            BuildCoopLobbyScreen();
            BuildContractsScreen();
            if (TicketSeventeen.Enabled) BuildDispatchScreen();
            if (Floor4.AuditFile.Enabled && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Floor4_Security")
                BuildEvidenceDesk();
            if (Floor2.RetroNotes.Enabled && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Floor2_HR")
                BuildAgendaDesk();
            if (Floor3.BatchNotes.Enabled && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Floor3_Fintech")
                BuildBatchSlips();
            BuildVictoryScreen();
            BuildKnockoutScreen();
        }

        private void HandleLanguageChanged(string lang)
        {
            if (this == null || _canvas == null)
            {
                LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
                return;
            }
            string settingsIp = _coopIpInput ? _coopIpInput.text : null;
            string lobbyIp = _lobbyIpInput ? _lobbyIpInput.text : null;
            bool hadBanner = _hudBannerObj && _hudBannerObj.activeSelf;
            string prevBannerRaw = _hudBannerRawText;
            int dossierTab = _dossierTab;
            WorldSignLocalizer.EnsureInScene()?.ApplyLanguage(lang);
            GameScreen cur = GameStateManager.Instance != null ? GameStateManager.Instance.CurrentScreen : GameScreen.MainMenu;
            RefreshActiveFonts();
            foreach (var panel in _panels.Values) RetireUiElement(panel);
            _panels.Clear();
            BuildAllScreens();
            if (_coopIpInput && settingsIp != null) _coopIpInput.SetTextWithoutNotify(settingsIp);
            if (_lobbyIpInput && lobbyIp != null) _lobbyIpInput.SetTextWithoutNotify(lobbyIp);
            HandleScreenChanged(cur);
            if (hadBanner && !string.IsNullOrEmpty(prevBannerRaw) &&
                LocalizationDB.TryLookup(lang, prevBannerRaw, out var translatedBanner))
            {
                _hudBannerRawText = translatedBanner;
                _bannerQueue.Clear();
                RefreshHudBanner();
            }
            else
            {
                _hudBannerRawText = string.Empty;
                _bannerTimer = 0f;
                _bannerQueue.Clear();
                if (_hudBannerObj) _hudBannerObj.SetActive(false);
            }
            if (cur == GameScreen.EscapeDossier) SelectDossierTab(dossierTab);
        }

        private void HandleScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.MainMenu) _receiptTime = 0f;
            var gsm = GameStateManager.Instance;
            foreach (var kv in _panels)
            {
                if (kv.Value != null) kv.Value.SetActive(kv.Key == screen && (screen != GameScreen.Playing || !DeveloperConsoleController.IsOpen));
            }
            if (_crosshairDot != null)
            {
                _crosshairDot.gameObject.SetActive(screen == GameScreen.Playing && !DeveloperConsoleController.IsOpen);
            }

            if (screen == GameScreen.MainMenu)
            {
                ShowShiftModeModal(false);
                RefreshMainMenuSaveButton();
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.MainMenu);
            }
            else if (screen == GameScreen.CoopLobby)
            {
                ShowShiftModeModal(false);
                var address = LanCoopSession.Instance?.LanHostAddress;
                if (_lobbyIpInput && !string.IsNullOrEmpty(address)) _lobbyIpInput.SetTextWithoutNotify(address);
                LanCoopSession.Instance?.StartLanDiscoveryScan();
                _lobbyLastDiscoveredHash = -1;
                _lobbyRefreshTimer = 0f;
                RefreshCoopLobbyScreen(forceLanRebuild: true);
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.MainMenu);
            }
            else if (screen == GameScreen.Eyecatch)
            {
                _eyecatchTimer = 0f;
                if (_eyecatchImage) _eyecatchImage.rectTransform.localScale = Vector3.one;
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.MainMenu);
            }
            else if (screen == GameScreen.IntroComic)
            {
                // Snap camera from orbiting main menu straight to eye-level in the Floor 1 lobby so dissolve into Playing has zero jump.
                var camera = PlayerFPSController.Instance?.PlayerCamera;
                if (camera != null)
                {
                    camera.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    camera.fieldOfView = PlayerFPSController.Instance.FieldOfView;
                }
                OpenComicPanel(0);
            }
            else if (screen == GameScreen.Playing)
            {
                // Return the orbiting menu camera to the player's eye pivot.
                var camera = PlayerFPSController.Instance?.PlayerCamera;
                if (camera != null)
                {
                    camera.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    camera.fieldOfView = PlayerFPSController.Instance.FieldOfView;
                }
                var boss = ElevatorBossController.Instance;
                StudioAudioSystem.Instance?.PlayMusic((CampaignHud.Source?.BossActive ?? false) || (boss != null && boss.IsInCombat) ? MusicTrack.BossFight : MusicTrack.Office90s);
            }
            else if (screen == GameScreen.Wardrobe)
            {
                SelectWardrobeTab(0);
                RefreshWardrobeUI();
                _wardrobeTabBgs[0].GetComponent<Button>().Select();
            }
            else if (screen == GameScreen.Shop)
            {
                _holidayZoom = false;
                int suggested = gsm ? gsm.SuggestedShopItem : -1;
                if (suggested >= 0)
                {
                    _shopTab = 0;
                    _shopSelection = suggested;
                }
                RebuildShopEntries();
            }
            else if (screen == GameScreen.SlotMachine)
            {
                ResetAndPopulateSlotStrip();
            }
            else if (screen == GameScreen.SolderingMinigame)
            {
                ResetSolderingPanel();
            }
            else if (screen == GameScreen.EscapeDossier)
            {
                SelectDossierTab(0);
                RefreshDossierTexts();
            }
            else if (screen == GameScreen.Contracts)
            {
                RefreshContractsScreen();
            }
            else if (screen == GameScreen.Settings)
            {
                if (gsm != null && (gsm.PreviousScreen == GameScreen.Pause || gsm.PreviousScreen == GameScreen.MainMenu))
                {
                    _settingsReturnScreen = gsm.PreviousScreen;
                }
                SelectSettingsTab(_settingsTab);
                RefreshVideoSettingsUI();
                _settingsTabBgs[_settingsTab].GetComponent<Button>().Select();
            }
            else if (screen == GameScreen.Pause)
            {
                RefreshPauseMeta();
                _pauseResumeButton.Select();
            }
            else if (screen == GameScreen.Victory)
            {
                RefreshVictoryScreen();
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.MainMenu);
            }
            else if (screen == GameScreen.Knockout)
            {
                RetireLiftStart(gsm);
                RefreshKnockoutScreen();
            }
            if (TicketSeventeen.Enabled) ShowDispatch(screen);
            ApplyShellTheme(screen);
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;

            if (gsm.CurrentScreen == GameScreen.Playing)
            {
                bool hudVisible = !DeveloperConsoleController.IsOpen;
                if (_panels.TryGetValue(GameScreen.Playing, out var playingPanel) && playingPanel != null && playingPanel.activeSelf != hudVisible)
                    playingPanel.SetActive(hudVisible);
                bool showAim = hudVisible && !(gsm.CurrentFloor == 1 &&
                    PlayerFPSController.Instance?.CurrentInteractable is VeronikaBoothController booth && booth.ExplainingLift);
                if (_crosshairDot != null && _crosshairDot.gameObject.activeSelf != showAim)
                    _crosshairDot.gameObject.SetActive(showAim);
            }

            if (_bannerTimer > 0f && gsm.CurrentScreen == GameScreen.Playing)
            {
                _bannerTimer -= HowToVibeCoder.Core.GameStateManager.UnscaledStep;
                if (_bannerTimer <= 0f)
                {
                    if (_bannerQueue.Count > 0)
                    {
                        var next = _bannerQueue.Dequeue();
                        DisplayBannerImmediate(next.text, next.duration);
                    }
                    else if (_hudBannerObj != null)
                    {
                        _hudBannerObj.SetActive(false);
                    }
                }
            }

            switch (gsm.CurrentScreen)
            {
                case GameScreen.MainMenu:
                    if (_continueSolo != IsGuest) RefreshMainMenuSaveButton();
                    UpdateMainMenuCameraOrbit();
                    if (_autoCaptureMenuShotPath == null)
                    {
                        var cmdArgs = GameProfile.ReviewRequested ? Environment.GetCommandLineArgs() : Array.Empty<string>();
                        _autoCaptureMenuShotPath = string.Empty;
                        for (int ai = 0; ai < cmdArgs.Length - 1; ai++)
                        {
                            if (string.Equals(cmdArgs[ai], "-captureMenuShot", StringComparison.OrdinalIgnoreCase))
                            {
                                _autoCaptureMenuShotPath = cmdArgs[ai + 1];
                                break;
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(_autoCaptureMenuShotPath))
                    {
                        _autoCaptureMenuFrames++;
                        if (!_autoCaptureMenuTriggered && _autoCaptureMenuFrames >= 30)
                        {
                            _autoCaptureMenuTriggered = true;
                            ScreenCapture.CaptureScreenshot(_autoCaptureMenuShotPath);
                            Debug.Log("[StandaloneMenuShot] Captured live windowed MainMenu to " + _autoCaptureMenuShotPath);
                        }
                        else if (_autoCaptureMenuTriggered && _autoCaptureMenuFrames >= 48 && Time.realtimeSinceStartup >= 6.1f)
                        {
                            var menuTf = transform.Find("HowToVibeCoder_Canvas/Screen_MainMenu");
                            var playBtn = menuTf != null ? menuTf.Find("Btn_Play")?.GetComponent<Button>() : null;
                            var coopBtn = menuTf != null ? menuTf.Find("MainMenuLowerStack/Btn_Coop") : null;
                            bool noCoop = coopBtn == null || !coopBtn.gameObject.activeInHierarchy;
                            if (playBtn != null) playBtn.onClick.Invoke();
                            var pPos = PlayerFPSController.Instance != null ? PlayerFPSController.Instance.transform.position : Vector3.zero;
                            bool ok = noCoop && gsm.HasStartedShift && pPos.y < -3.0f;
                            Debug.Log($"[StandalonePlayClick] {(ok ? "PASS" : "FAIL")}! NoCoop={noCoop}, Started={gsm.HasStartedShift}, Screen={gsm.CurrentScreen}, SpawnPos={pPos:F2}");
                            Application.Quit(ok ? 0 : 5);
                        }
                    }
                    if (_shiftModeModal != null && _shiftModeModal.activeSelf && GameInput.GetKeyDown(KeyCode.Escape))
                    {
                        ShowShiftModeModal(false);
                    }
                    break;
                case GameScreen.CoopLobby:
                    UpdateMainMenuCameraOrbit();
                    UpdateCoopLobby();
                    break;
                case GameScreen.Eyecatch:
                    UpdateEyecatch();
                    break;
                case GameScreen.IntroComic:
                    UpdateIntroComic();
                    break;
                case GameScreen.Playing:
                    UpdatePlayingHud();
                    break;
                case GameScreen.Wardrobe:
                    if (_wardrobeRandomButton && _wardrobeRandomButton.isActiveAndEnabled &&
                        _wardrobeRandomButton.IsInteractable() && GameInput.GetKeyDown(KeyCode.R))
                        _wardrobeRandomButton.onClick.Invoke();
                    break;
                case GameScreen.SlotMachine:
                    UpdateSlotMachine();
                    break;
                case GameScreen.Pause:
                    if (_pauseSaveButton && (_pauseSaveButton.interactable == GameSaveSystem.PersonalSlotProtected ||
                        _pauseDetachedGuest != GameSaveSystem.DetachedGuest ||
                        _pauseBorrowedHost != GameSaveSystem.BorrowedHost))
                        RefreshSaveButton();
                    else if (_pauseSaveFeedbackTimer > 0f)
                    {
                        _pauseSaveFeedbackTimer -= GameStateManager.UnscaledStep;
                        if (_pauseSaveFeedbackTimer <= 0f) RefreshSaveButton();
                    }
                    break;
                case GameScreen.Victory:
                    UpdateVictoryActions(gsm);
                    break;
                case GameScreen.EscapeDossier:
                    UpdateDossierHotkeys();
                    break;
                case GameScreen.Settings:
                    // Display changes and LAN joins can finish after the click, including while paused.
                    if (Time.unscaledTime >= _nextSettingsRefresh)
                    {
                        _nextSettingsRefresh = Time.unscaledTime + 0.25f;
                        if (_settingsTab == SettingsTabVideo) RefreshVideoSettingsUI();
                        else if (_settingsTab == SettingsTabCoop) RefreshCoopSettingsStatus();
                    }
                    if (GameInput.GetKeyDown(KeyCode.Escape)) CloseSettingsReturn();
                    break;
                case GameScreen.Shop:
                    if (_shopTab == 3 && (SpinPriceChanged(gsm) ||
                        (_shopBadgeSubTab == 3 && _decorReadOnly != GameSaveSystem.PersonalSlotProtected)))
                        RebuildShopEntries();
                    if (GameInput.GetKeyDown(KeyCode.Escape) && !ExitHolidayZoom()) gsm.SetScreen(GameScreen.Playing);
                    break;
                case GameScreen.Contracts:
                    if (GameInput.GetKeyDown(KeyCode.Escape)) gsm.SetScreen(GameScreen.Playing);
                    break;
                case GameScreen.SolderingMinigame:
                    UpdateSolderingMinigame();
                    break;
            }
        }

        private void UpdateMainMenuCameraOrbit()
        {
            var player = PlayerFPSController.Instance;
            if (player == null || player.PlayerCamera == null) return;
            _menuOrbitAngle += HowToVibeCoder.Core.GameStateManager.UnscaledStep;
            float t = .5f - .5f * Mathf.Cos(_menuOrbitAngle * Mathf.PI / 22f);
            var cam = player.PlayerCamera;
            // Keep both guards and the full hologram inside the right edge throughout
            // the dolly. The sconce on the left must stay clear of the Play button.
            cam.transform.SetPositionAndRotation(
                Vector3.Lerp(new Vector3(-2.35f, 1.78f, 1.90f), new Vector3(-2.23f, 1.788f, 1.96f), t),
                Quaternion.Euler(3.2f, Mathf.Lerp(31.25f, 31.55f, t), 0f));

            // Match the menu canvas's Expand policy: reveal more above and below
            // on narrow monitors rather than cropping the entrance.
            const float referenceAspect = 16f / 9f, verticalFov = 74f;
            cam.fieldOfView = cam.aspect < referenceAspect
                ? Camera.HorizontalToVerticalFieldOfView(Camera.VerticalToHorizontalFieldOfView(verticalFov, referenceAspect), cam.aspect)
                : verticalFov;
        }

        // ============================================================
        // Cardstock UI typography and controls
        // ============================================================
        private Font GetIndieHeavyFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_indieHeavyFont == null)
                _indieHeavyFont = RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf")
                               ?? LocalizationDB.GetDisplayFont()
                               ?? BodyFont;
            return _indieHeavyFont;
        }

        private Font GetIndieBoldFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_indieBoldFont == null)
                _indieBoldFont = RuntimeModelLoader.LoadFontOrBuiltin("03_Golos_Text.ttf")
                              ?? LocalizationDB.GetBodyFont();
            return _indieBoldFont;
        }

        private Sprite GetIndieSprite(string fileName, Vector4 border)
        {
            var key = (fileName, border);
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
            }
            img.color = ShellTheme.PaperColor(spriteFile, sp != null);
            var rt = img.rectTransform;
            rt.anchorMin = ancMin;
            rt.anchorMax = ancMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static bool IsGameplayText(Transform parent)
        {
            for (var node = parent; node != null; node = node.parent)
                if (node.name == "Screen_Playing" || node.name == "Screen_Soldering") return true;
            return false;
        }

        private Text CreateIndieText(Transform parent, string name, string content, int fontSize, Color color,
            Vector2 pos, Vector2 size, TextAnchor align = TextAnchor.MiddleLeft,
            Vector2? anchor = null, Vector2? pivot = null, Font overrideFont = null, bool heavy = true, bool fitToCell = true,
            Color? keyline = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.font = overrideFont != null ? overrideFont : (heavy ? (fontSize >= 20 ? GetIndieHeavyFont() : GetIndieBoldFont()) : BodyFont);
            if (overrideFont == null && !heavy && IsGameplayText(parent)) txt.font = LocalizationDB.GetGameplayFont();
            txt.fontSize = fontSize;
            txt.lineSpacing = 1.08f;
            txt.color = color;
            txt.alignment = align;
            if (fitToCell)
                FitLabelWithinCell(txt);
            else
            {
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
            }
            txt.raycastTarget = false;
            var rt = txt.rectTransform;
            var anc = anchor ?? Vector2.up;
            var piv = pivot ?? Vector2.up;
            rt.anchorMin = anc;
            rt.anchorMax = anc;
            rt.pivot = piv;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            if (keyline.HasValue) AddTextKeyline(txt, keyline.Value);
            return txt;
        }

        private Image CreateIndieIcon(Transform parent, string name, string iconFile, Vector2 pos, float size,
            Vector2 anchor, Vector2 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = GetIndieSprite(iconFile, Vector4.zero);
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            return img;
        }

        private static void FitLabelWithinCell(Text label, int minSize = 0)
        {
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minSize > 0 ? minSize :
                Mathf.Min(label.fontSize, Mathf.Max(12, Mathf.CeilToInt(label.fontSize * 0.75f)));
            label.resizeTextMaxSize = label.fontSize;
        }

        private static Font GetLocalizedReadoutFont()
        {
            return LocalizationDB.IsZh ? LocalizationDB.GetGameplayFont() : LocalizationDB.GetMonoFont();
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

        private Button CreateIndieStickerButton(Transform parent, string name, string label,
            string spriteFile, Vector4 border, Color textColor,
            Vector2 pos, Vector2 size, Action onClick,
            string iconFile = null, int fontSize = 22, float tiltDeg = 0f,
            TextAnchor align = TextAnchor.MiddleLeft, Font overrideFont = null, Vector2? anchor = null)
        {
            var origin = anchor ?? Vector2.up;
            var go = CreateIndieSliced(parent, name, spriteFile, border, pos, size, origin, origin, Vector2.one * 0.5f);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(pos.x + size.x * 0.5f, pos.y - size.y * 0.5f);

            // Optical center compensating for AA pad + hard bottom-right drop shadow + bottom 3D lip
            float optX = -3f;
            float optY = 3f;

            if (align == TextAnchor.MiddleLeft)
            {
                float textLeft = 24f;
                if (!string.IsNullOrEmpty(iconFile))
                {
                    float iconSize = Mathf.Clamp(size.y * 0.42f, 24f, 34f);
                    CreateIndieIcon(go.transform, "Icon", iconFile, new Vector2(22f, optY), iconSize,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                    textLeft = 22f + iconSize + 14f;
                }
                CreateIndieText(go.transform, "Label", label, fontSize, textColor,
                    new Vector2(textLeft, optY), new Vector2(size.x - textLeft - 20f, size.y - 12f),
                    TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), overrideFont, heavy: true);
            }
            else if (!string.IsNullOrEmpty(iconFile))
            {
                // Let the group re-center when the action text changes (e.g. the next floor).
                var group = go.AddComponent<HorizontalLayoutGroup>();
                group.padding = new RectOffset(16, 22, 4, 10);
                group.spacing = 12f;
                group.childAlignment = TextAnchor.MiddleCenter;
                group.childControlWidth = true;
                group.childControlHeight = group.childForceExpandWidth = group.childForceExpandHeight = false;
                float iconSize = Mathf.Clamp(size.y * 0.42f, 24f, 34f);
                var icon = CreateIndieIcon(go.transform, "Icon", iconFile, Vector2.zero, iconSize,
                    Vector2.one * 0.5f, Vector2.one * 0.5f);
                var iconCell = icon.gameObject.AddComponent<LayoutElement>();
                iconCell.minWidth = iconCell.preferredWidth = iconSize;
                CreateIndieText(go.transform, "Label", label, fontSize, textColor, Vector2.zero,
                    new Vector2(size.x - group.padding.horizontal - group.spacing - iconSize, size.y - 14f),
                    TextAnchor.MiddleLeft, Vector2.one * 0.5f, Vector2.one * 0.5f, overrideFont, heavy: true);
            }
            else
            {
                CreateIndieText(go.transform, "Label", label, fontSize, textColor,
                    new Vector2(optX, optY), new Vector2(size.x - 32f, size.y - 14f),
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), overrideFont, heavy: true);
            }

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            go.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(tiltDeg);
            return btn;
        }

        // ============================================================
        // 1. VIRAL 2026 STEAM INDIE MAIN MENU (LIVE 3D LOBBY + STICKERS)
        // ============================================================
        private void BuildMainMenuScreen()
        {
            var root = CreateFullScreenPanel("Screen_MainMenu", Color.clear);
            _panels[GameScreen.MainMenu] = root;

            // Live type keeps the Latin brand logo crisp in Unbounded across all languages (including ZH).
            Font logoFont = RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf");
            var titleLead = CreateIndieText(root.transform, "TitleLead", "HOW TO", 33,
                IndieCream, new Vector2(62f, -39f), new Vector2(466f, 48f), overrideFont: logoFont, fitToCell: false);
            var title = CreateIndieText(root.transform, "TitleLogoWordmark",
                "VIBE\n<color=#EA6165>CODER</color>", 58, IndieCream,
                new Vector2(58f, -80f), new Vector2(474f, 128f), overrideFont: logoFont, fitToCell: false);
            title.lineSpacing = 0.88f;
            title.supportRichText = true;
            foreach (var wordmark in new[] { titleLead, title })
            {
                var outline = wordmark.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(24, 17, 15, 255);
                outline.effectDistance = new Vector2(2f, -2f);
                var shadow = wordmark.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color32(24, 17, 15, 220);
                shadow.effectDistance = new Vector2(4f, -5f);
            }

            // High-contrast crimson floor stamp cleanly under wordmark (covers accidental 3D wall lamp gap!)
            var tagGo = CreateIndieSliced(root.transform, "FloorStickerTag", "indie_btn_crimson.png", new Vector4(28, 36, 32, 28),
                new Vector2(216f, -242f), new Vector2(314f, 52f), Vector2.up, Vector2.up, new Vector2(0.5f, 0.5f));
            tagGo.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            tagGo.GetComponent<Image>().raycastTarget = false;
            CreateIndieText(tagGo.transform, "FloorTagText",
                LocalizationDB.T("ЭТАЖ 1: ЭНТРОПИК", "FLOOR 1: ENTROPIC", "第1层：熵能"),
                19, IndieWhite, new Vector2(-3f, 3f), new Vector2(288f, 34f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

            // Compact punchy sticker stack (ExtraBold typography, AA-padded zero-aliasing edges, tighter proportions!)
            float x = 58f;
            float y = -286f;
            CreateIndieStickerButton(root.transform, "Btn_Play",
                LocalizationDB.T("ИГРАТЬ", "PLAY"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(x, y), new Vector2(344f, 82f),
                () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.65f, 1.06f);
                    LanCoopSession.Instance?.StartSoloShift();
                    GameStateManager.Instance?.StartNewShift(false);
                },
                iconFile: "indie_icon_play.png", fontSize: 30, tiltDeg: -1.1f, align: TextAnchor.MiddleLeft);

            // Dynamic CONTINUE button shown cleanly below PLAY whenever a Floor 1 save file exists
            var contBtn = CreateIndieStickerButton(root.transform, "Btn_Continue",
                LocalizationDB.T("ПРОДОЛЖИТЬ", "CONTINUE", "继续游戏"),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(x + 2f, y - 94f), new Vector2(344f, 70f),
                () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.05f);
                    ContinuePersonalShift();
                },
                iconFile: "indie_icon_play.png", fontSize: 25, tiltDeg: 0.8f, align: TextAnchor.MiddleLeft);
            _mainMenuContinueBtnObj = contBtn.gameObject;

            // Lower button group shifts smoothly when Btn_Continue is visible without disturbing MenuButtonHighlight base positions
            var lowerGo = new GameObject("MainMenuLowerStack");
            lowerGo.transform.SetParent(root.transform, false);
            _mainMenuLowerGroup = lowerGo.AddComponent<RectTransform>();
            _mainMenuLowerGroup.anchorMin = _mainMenuLowerGroup.anchorMax = _mainMenuLowerGroup.pivot = Vector2.up;
            _mainMenuLowerGroup.anchoredPosition = Vector2.zero;
            _mainMenuLowerGroup.sizeDelta = new Vector2(460f, 640f);

            y -= 96f;
            CreateIndieStickerButton(lowerGo.transform, "Btn_Character",
                LocalizationDB.T("ПЕРСОНАЖ", "CHARACTER"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(x + 4f, y), new Vector2(314f, 68f),
                () => GameStateManager.Instance?.SetScreen(GameScreen.Wardrobe),
                iconFile: "indie_icon_char.png", fontSize: 23, tiltDeg: 0.7f, align: TextAnchor.MiddleLeft);

            y -= 78f;
            CreateIndieStickerButton(lowerGo.transform, "Btn_Settings",
                LocalizationDB.T("НАСТРОЙКИ", "SETTINGS"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(x, y), new Vector2(314f, 68f), () =>
                {
                    _settingsTab = SettingsTabAudio;
                    _settingsReturnScreen = GameScreen.MainMenu;
                    GameStateManager.Instance?.SetScreen(GameScreen.Settings);
                },
                iconFile: "indie_icon_settings.png", fontSize: 23, tiltDeg: -0.6f, align: TextAnchor.MiddleLeft);

            y -= 86f;
            CreateIndieStickerButton(lowerGo.transform, "Btn_Exit",
                LocalizationDB.T("ВЫХОД", "EXIT"),
                "indie_btn_crimson.png", new Vector4(28, 36, 32, 28), IndieWhite,
                new Vector2(x, y), new Vector2(236f, 64f), () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                },
                iconFile: "indie_icon_exit.png", fontSize: 22, tiltDeg: -0.9f, align: TextAnchor.MiddleLeft);

            RefreshMainMenuSaveButton();
            CreateIndieMainLangStickers(root.transform);
            BuildShiftModeModal(root.transform);
        }

        public void ShowShiftModeModal(bool visible)
        {
            if (_shiftModeModal != null)
            {
                _shiftModeModal.SetActive(visible);
                if (visible)
                {
                    _shiftModeModal.transform.SetAsLastSibling();
                    ShellTheme.Apply(_shiftModeModal, GetIndieBoldFont());
                }
            }
        }

        private void BuildShiftModeModal(Transform mainMenuRoot)
        {
            var scrim = new GameObject("ShiftModeModal");
            scrim.transform.SetParent(mainMenuRoot, false);
            var scrimImg = scrim.AddComponent<Image>();
            scrimImg.color = new Color32(12, 10, 9, 178);
            scrimImg.raycastTarget = true;
            StretchFull(scrimImg.rectTransform);
            _shiftModeModal = scrim;

            var mid = new Vector2(0.5f, 0.5f);
            var card = CreateIndieSliced(scrim.transform, "ShiftModeCard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                Vector2.zero, new Vector2(820f, 476f), mid, mid, mid);
            AddIndieTapeStrip(card.transform, "ModeTapeTL", new Vector2(28f, -14f), new Vector2(0f, 1f), 26f, 138f);
            AddIndieTapeStrip(card.transform, "ModeTapeBR", new Vector2(-30f, 20f), new Vector2(1f, 0f), 24f, 134f);

            // Clean crimson corner [X] close button
            var closeGo = CreateIndieSliced(card.transform, "Btn_ShiftModalClose", "indie_btn_crimson.png", new Vector4(28, 36, 32, 28),
                new Vector2(792f, -28f), new Vector2(64f, 64f), Vector2.up, Vector2.up, mid);
            CreateIndieIcon(closeGo.transform, "CloseIcon", "indie_icon_close.png", new Vector2(-2f, 2f), 24f, mid, mid);
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(() =>
            {
                StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.55f, 0.92f);
                ShowShiftModeModal(false);
            });
            closeGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(3.2f);

            CreateIndieText(card.transform, "ModeTitle",
                LocalizationDB.T("НАЧАТЬ СМЕНУ — ВЫБЕРИ РЕЖИМ", "START SHIFT — CHOOSE MODE", "开始班次 — 选择模式"),
                31, IndieInk, new Vector2(38f, -28f), new Vector2(704f, 48f), TextAnchor.MiddleLeft, heavy: true);

            CreateIndieText(card.transform, "ModeSub",
                LocalizationDB.T("Этаж 1 — Башня «ЭНТРОПИК» — одиночный рейд или кооператив с друзьями",
                                 "Floor 1 — Entropic Tower — solo shift or co-op with friends",
                                 "第1层 — 熵能大厦 — 单人挑战或好友联机合作"),
                16, IndieMuted, new Vector2(38f, -80f), new Vector2(730f, 36f), TextAnchor.MiddleLeft, heavy: false);

            // ---- LEFT CARD: SOLO (1 PLAYER) ----
            var soloCard = CreateIndieSliced(card.transform, "SoloModeCard", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(38f, -126f), new Vector2(364f, 308f), Vector2.up, Vector2.up, Vector2.up);
            soloCard.GetComponent<Image>().raycastTarget = false;

            var soloPill = CreateIndieSliced(soloCard.transform, "SoloTag", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(22f, -20f), new Vector2(148f, 36f), Vector2.up, Vector2.up, Vector2.up);
            soloPill.GetComponent<Image>().raycastTarget = false;
            CreateIndieText(soloPill.transform, "Lbl",
                LocalizationDB.T("1 ИГРОК", "1 PLAYER", "1 名玩家"),
                14, IndieAmber, new Vector2(-2f, 2f), new Vector2(134f, 24f), TextAnchor.MiddleCenter, mid, mid, heavy: true);

            CreateIndieText(soloCard.transform, "SoloTitle",
                LocalizationDB.T("СОЛО", "SOLO", "单人模式"),
                30, IndieInk, new Vector2(22f, -68f), new Vector2(320f, 38f), TextAnchor.MiddleLeft, heavy: true);

            var soloDesc = CreateIndieText(soloCard.transform, "SoloDesc",
                LocalizationDB.T("Классическая смена в одиночку.\nПауза, сохранения и полная тишина без лишнего HUD.",
                                 "Classic solo Floor 1 shift.\nFull pause, saves, and clean distraction-free HUD.",
                                 "经典单人班次体验。\n支持暂停、存档以及极简清爽界面。"),
                15, IndieMuted, new Vector2(22f, -114f), new Vector2(320f, 84f), TextAnchor.UpperLeft, heavy: false);
            soloDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            soloDesc.verticalOverflow = VerticalWrapMode.Truncate;
            soloDesc.lineSpacing = 1.15f;

            CreateIndieStickerButton(soloCard.transform, "Btn_PickSolo",
                LocalizationDB.T("СОЛО — В БОЙ!", "START SOLO", "开始单人"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(22f, -214f), new Vector2(320f, 70f), () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 1.08f);
                    ShowShiftModeModal(false);
                    LanCoopSession.Instance?.StartSoloShift();
                    GameStateManager.Instance?.StartNewShift(false);
                },
                iconFile: "indie_icon_play.png", fontSize: 22, tiltDeg: -0.7f, align: TextAnchor.MiddleCenter);

            // ---- RIGHT CARD: CO-OP (UP TO 3 PLAYERS) ----
            var coopCard = CreateIndieSliced(card.transform, "CoopModeCard", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(418f, -126f), new Vector2(364f, 308f), Vector2.up, Vector2.up, Vector2.up);
            coopCard.GetComponent<Image>().raycastTarget = false;

            var coopPill = CreateIndieSliced(coopCard.transform, "CoopTag", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(22f, -20f), new Vector2(266f, 36f), Vector2.up, Vector2.up, Vector2.up);
            coopPill.GetComponent<Image>().raycastTarget = false;
            CreateIndieText(coopPill.transform, "Lbl",
                LocalizationDB.T("ДО 3 ИГРОКОВ — STEAM / LAN", "UP TO 3 PLAYERS — STEAM / LAN", "最多3人 — STEAM / LAN"),
                13, IndieEmerald, new Vector2(-2f, 2f), new Vector2(252f, 24f), TextAnchor.MiddleCenter, mid, mid, heavy: true);

            CreateIndieText(coopCard.transform, "CoopTitle",
                LocalizationDB.T("КООП (ДРУЗЬЯ)", "CO-OP (FRIENDS)", "好友联机"),
                28, IndieInk, new Vector2(22f, -68f), new Vector2(320f, 38f), TextAnchor.MiddleLeft, heavy: true);

            var coopDesc = CreateIndieText(coopCard.transform, "CoopDesc",
                LocalizationDB.T("Пригласи до 2 друзей в Steam или LAN.\n3D-голос, подъём раненых, броски кадров и ремень по своим!",
                                 "Invite up to 2 friends via Steam or LAN.\n3D proximity voice, revives, coder throws & friendly-fire chaos!",
                                 "通过 Steam 或局域网邀请最多 2 位好友。\n3D 语音、拉起队友、投掷程序员与欢乐混战！"),
                15, IndieMuted, new Vector2(22f, -114f), new Vector2(320f, 84f), TextAnchor.UpperLeft, heavy: false);
            coopDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            coopDesc.verticalOverflow = VerticalWrapMode.Truncate;
            coopDesc.lineSpacing = 1.15f;

            CreateIndieStickerButton(coopCard.transform, "Btn_PickCoop",
                LocalizationDB.T("КООП ДО 3 ИГРОКОВ", "CO-OP (UP TO 3)", "创建联机房间"),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(22f, -214f), new Vector2(320f, 70f), () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 1.08f);
                    ShowShiftModeModal(false);
                    GameStateManager.Instance?.OpenLobby();
                },
                iconFile: "indie_icon_coop.png", fontSize: 20, tiltDeg: 0.7f, align: TextAnchor.MiddleCenter);

            scrim.SetActive(false);
        }

        private void ContinuePersonalShift()
        {
            // If membership changed between displaying the action and clicking,
            // refresh the label instead of silently leaving a room.
            if (_continueSolo != IsGuest) { RefreshMainMenuSaveButton(); return; }
            if (GameSaveSystem.LoadNow() && _continueSolo) LanCoopSession.Instance?.StartSoloShift();
        }

        private void RefreshMainMenuSaveButton()
        {
            _continueSolo = IsGuest;
            bool hasSave = GameSaveSystem.HasSaveFile();
            if (_mainMenuContinueBtnObj != null)
            {
                _mainMenuContinueBtnObj.SetActive(hasSave);
                var label = _mainMenuContinueBtnObj.GetComponentInChildren<Text>(true);
                if (label) label.text = _continueSolo
                    ? LocalizationDB.T("ЗАГРУЗИТЬ СОЛО", "CONTINUE SOLO", "继续单人班次")
                    : LocalizationDB.T("ПРОДОЛЖИТЬ", "CONTINUE", "继续游戏");
            }
            if (_mainMenuLowerGroup != null)
            {
                _mainMenuLowerGroup.anchoredPosition = new Vector2(0f, hasSave ? -80f : 0f);
            }
        }

        private void CreateIndieMainLangStickers(Transform parent)
        {
            (string Label, string Code, bool IsCjk, float W, float Tilt)[] items =
            {
                ("RU", LocalizationDB.LangRu, false, 84f, -1.0f),
                ("EN", LocalizationDB.LangEn, false, 84f, 0.8f),
                ("中文", LocalizationDB.LangZh, true, 94f, -0.7f)
            };
            Font cjkFont = LocalizationDB.GetCjkDisplayFont();
            Font latinFont = GetIndieHeavyFont();
            float cx = 58f;
            float yBottom = 42f;

            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                bool active = string.Equals(LocalizationDB.CurrentLanguage, item.Code, StringComparison.OrdinalIgnoreCase);
                string code = item.Code;
                // Active language pops in juicy Hazard Amber on the dark carpet!
                string sp = active ? "indie_btn_amber.png" : "indie_btn_cream.png";
                Vector4 brd = active ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28);

                var go = CreateIndieSliced(parent, "LangSticker_" + code.ToUpperInvariant(), sp, brd,
                    new Vector2(cx + item.W * 0.5f, yBottom + 28f), new Vector2(item.W, 56f),
                    Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
                CreateIndieText(go.transform, "Lbl", item.Label, 20,
                    IndieInk, new Vector2(-3f, 3f), new Vector2(item.W - 16f, 38f),
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    item.IsCjk ? cjkFont : latinFont, heavy: true);
                var btn = go.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => LocalizationDB.SetLanguage(code));
                go.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(item.Tilt);

                cx += item.W + 8f;
            }
        }

        private void CreateIndieLanguageButtonsRow(Transform parent, string prefix, float startX, float yPos, float totalWidth, float height, float gap, int fontSize,
            params (string Label, string LangCode, bool UseCjkFont)[] items)
        {
            if (items == null || items.Length == 0) return;
            float btnW = (totalWidth - gap * (items.Length - 1)) / items.Length;
            Font cjkFont = LocalizationDB.GetCjkDisplayFont();
            Font latinFont = GetIndieHeavyFont();

            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                bool isActive = string.Equals(LocalizationDB.CurrentLanguage, item.LangCode, StringComparison.OrdinalIgnoreCase);
                float x = startX + i * (btnW + gap);
                string code = item.LangCode;
                // Consistent Hazard Amber active state across BOTH Main Menu & Settings!
                CreateIndieStickerButton(parent, $"{prefix}_{code.ToUpperInvariant()}", item.Label,
                    isActive ? "indie_btn_amber.png" : "indie_btn_cream.png",
                    isActive ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28),
                    IndieInk,
                    new Vector2(x, yPos), new Vector2(btnW, height),
                    () => LocalizationDB.SetLanguage(code),
                    iconFile: null, fontSize: fontSize, tiltDeg: 0f,
                    align: TextAnchor.MiddleCenter,
                    overrideFont: item.UseCjkFont ? cjkFont : latinFont);
            }
        }

        // ============================================================
        // 2. FIRST-SHIFT COVER
        // ============================================================
        private void BuildEyecatchScreen()
        {
            var root = CreateFullScreenPanel("Screen_Eyecatch", new Color32(9, 8, 11, 255));
            _panels[GameScreen.Eyecatch] = root;

            var artGo = new GameObject("EyecatchArt");
            artGo.transform.SetParent(root.transform, false);
            _eyecatchImage = artGo.AddComponent<RawImage>();
            StretchFull(_eyecatchImage.rectTransform);
            var tex = Resources.Load<Texture2D>("ShiftComic/shift_cover")
                   ?? RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "session_01_card.png");
            if (tex != null)
            {
                _eyecatchImage.texture = tex;
                var cover = artGo.AddComponent<AspectRatioFitter>();
                cover.aspectRatio = tex.width / (float)tex.height;
                cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            else _eyecatchImage.color = new Color32(22, 16, 18, 255);

            // Asymmetric editorial lower-left typography
            var eyebrow = CreateText(root.transform, "EyeEyebrow", LocalizationDB.T("ТЕХНО-СИТИ, 2026", "TECHNO-CITY, 2026"),
                22, ColBrass, new Vector2(108f, 260f), new Vector2(720f, 36f), TextAnchor.MiddleLeft, true, anchorBottomLeft: true);
            AddTextKeyline(eyebrow, IndieInk);

            var title = CreateText(root.transform, "EyeTitle", LocalizationDB.T("СЕССИЯ #01", "SESSION #01"),
                78, ColIvory, new Vector2(104f, 162f), new Vector2(780f, 96f), TextAnchor.MiddleLeft, true, anchorBottomLeft: true);
            AddTextKeyline(title, IndieInk);

            var sub = CreateText(root.transform, "EyeSub", LocalizationDB.T("БЛЮЗ ПЕРВОГО ЭТАЖА", "FIRST FLOOR BLUES"),
                30, ColBrass, new Vector2(108f, 114f), new Vector2(720f, 44f), TextAnchor.MiddleLeft, true, anchorBottomLeft: true);
            AddTextKeyline(sub, IndieInk);

            // Diegetic circular spinning 1998 cassette tape reel indicator (lower-right, zero generic progress bar!)
            var reelGo = new GameObject("TapeReel");
            reelGo.transform.SetParent(root.transform, false);
            var reelImg = reelGo.AddComponent<Image>();
            reelImg.sprite = _tapeReelSprite;
            reelImg.color = ColBrass;
            reelImg.raycastTarget = false;
            _eyecatchReel = reelImg.rectTransform;
            _eyecatchReel.anchorMin = _eyecatchReel.anchorMax = _eyecatchReel.pivot = new Vector2(1f, 0f);
            _eyecatchReel.anchoredPosition = new Vector2(-88f, 82f);
            _eyecatchReel.sizeDelta = new Vector2(54f, 54f);
        }

        private void UpdateEyecatch()
        {
            float dt = HowToVibeCoder.Core.GameStateManager.UnscaledStep;
            _eyecatchTimer += dt;

            if (_eyecatchImage != null)
            {
                float zoom = 1f + 0.035f * Mathf.Clamp01(_eyecatchTimer / EyecatchDuration);
                _eyecatchImage.rectTransform.localScale = Vector3.one * zoom;
            }
            if (_eyecatchReel != null)
            {
                _eyecatchReel.Rotate(0f, 0f, -195f * dt);
            }

            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                GameStateManager.Instance?.SetScreen(GameScreen.Playing);
                return;
            }
            if (_eyecatchTimer >= EyecatchDuration || GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetMouseButtonDown(0))
            {
                // Start in control. The correspondence can still be read on the hall board.
                GameStateManager.Instance?.SetScreen(GameScreen.Playing);
            }
        }

        // ============================================================
        // ============================================================
        // 3. MODERN 2026 DIEGETIC MESSENGER -> LIVE 3D COLD OPEN (B->A)
        // ============================================================
        private void BuildIntroComicScreen()
        {
            _introMessenger = new IntroOnboardingMessenger(GetIndieSprite);
            var root = _introMessenger.Build(_canvas.transform);
            var card = root.transform.Find("OnboardingMessengerCard");
            FitLabelWithinCell(card.Find("HeaderPill/Title").GetComponent<Text>(), 16);
            FitLabelWithinCell(card.Find("Sub").GetComponent<Text>(), 14);
            // The chat owns bubble heights; keep their paper edges clear of the feed mask.
            var rows = card.Find("MessagesWell/MessagesFeed").GetComponent<VerticalLayoutGroup>();
            rows.padding = new RectOffset(8, 8, 6, 6);
            rows.spacing = 8f;
            _panels[GameScreen.IntroComic] = root;
        }

        private void OpenComicPanel(int index)
        {
            _introMessenger?.ResetAndStart();
        }

        private void UpdateIntroComic()
        {
            _introMessenger?.Tick(HowToVibeCoder.Core.GameStateManager.UnscaledStep);
        }

        // ============================================================
        // 4. COMMERCIAL 2026 INDIE PLAYING HUD + BORDERLESS SOULS BOSS BAR
        // ============================================================
        private void BuildPlayingHudScreen()
        {
            var root = CreateFullScreenPanel("Screen_Playing", Color.clear);
            _panels[GameScreen.Playing] = root;

            // Procedural radial edge-only red damage vignette (zero flat red rectangle!)
            var dmgGo = new GameObject("DamageVignette");
            dmgGo.transform.SetParent(root.transform, false);
            _damageVignette = dmgGo.AddComponent<Image>();
            _damageVignette.sprite = _damageVignetteSprite;
            _damageVignette.color = new Color(1f, 1f, 1f, 0f);
            _damageVignette.raycastTarget = false;
            StretchFull(_damageVignette.rectTransform);

            // Center crosshair dot with crisp 1px #14110F outline (readable on white marble AND dark walnut)
            var crossGo = new GameObject("Crosshair");
            crossGo.transform.SetParent(root.transform, false);
            _crosshairDot = crossGo.AddComponent<Image>();
            _crosshairDot.color = new Color(1f, 0.97f, 0.90f, 0.92f);
            _crosshairDot.raycastTarget = false;
            _crosshairDot.rectTransform.sizeDelta = new Vector2(6f, 6f);
            var crossOut = crossGo.AddComponent<Outline>();
            crossOut.effectColor = IndieInk;
            crossOut.effectDistance = new Vector2(1.25f, -1.25f);

            // Real procedural 4-tick '×' FPS hitmarker
            var hitGo = new GameObject("Hitmarker");
            hitGo.transform.SetParent(root.transform, false);
            _hitmarkerImg = hitGo.AddComponent<Image>();
            _hitmarkerImg.sprite = _hitmarkerSprite;
            _hitmarkerImg.preserveAspect = true;
            _hitmarkerImg.color = new Color(1f, 1f, 1f, 0f);
            _hitmarkerImg.raycastTarget = false;
            _hitmarkerImg.rectTransform.sizeDelta = new Vector2(36f, 36f);
            _hitmarkerImg.rectTransform.localRotation = Quaternion.identity;

            // Bottom-left: cash and health; stamina and consumables appear contextually.
            BuildMinimalBottomLeftHud(root.transform);

            // Bottom-right weapon + ammo readout
            _hudWeaponText = CreateIndieText(root.transform, "HudWeapon", "",
                24, IndieCream, new Vector2(-38f, 32f), new Vector2(560f, 54f),
                TextAnchor.MiddleRight, new Vector2(1f, 0f), new Vector2(1f, 0f), overrideFont: GetLocalizedReadoutFont(), heavy: true, keyline: IndieInk);

            // Top-left: SINGLE clean 2026 Indie dark-ink Objective Card (no stacked double boxes, no duplicate "Цель:")
            var objCard = CreateBox(root.transform, "ObjectiveCard", new Vector2(24f, -22f), new Vector2(436f, 118f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(24, 20, 18, 232));
            _objectiveCard = objCard;
            objCard.GetComponent<Image>().raycastTarget = false;
            HotbarDockVisuals.Style(objCard.GetComponent<Image>());
            var objShadow = objCard.AddComponent<Shadow>();
            objShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            objShadow.effectDistance = new Vector2(4f, -5f);

            // Clean top-left Objective Card (no side color strip)
            _objectiveTitleText = CreateIndieText(objCard.transform, "ObjTitle",
                LocalizationDB.T("ПРОРЫВ НА 2-Й ЭТАЖ", "REACH FLOOR 2", "突破至第2层"),
                16, IndieAmber, new Vector2(16f, -8f), new Vector2(404f, 24f), TextAnchor.MiddleLeft, heavy: true);

            var checkRow = new GameObject("EquipmentRow");
            checkRow.transform.SetParent(objCard.transform, false);
            var checkRt = checkRow.AddComponent<RectTransform>();
            checkRt.anchorMin = checkRt.anchorMax = checkRt.pivot = Vector2.up;
            checkRt.anchoredPosition = new Vector2(18f, -34f);
            checkRt.sizeDelta = new Vector2(404f, 24f);
            var checkHlg = checkRow.AddComponent<HorizontalLayoutGroup>();
            checkHlg.childAlignment = TextAnchor.MiddleLeft;
            checkHlg.spacing = 6f;
            checkHlg.childControlWidth = false;
            checkHlg.childControlHeight = false;
            checkHlg.childForceExpandWidth = false;
            checkHlg.childForceExpandHeight = false;
            _checkIronBox = CreateChecklistBox(checkRow.transform, "CheckIronBox");
            _taskLeft = CreateChecklistLabel(checkRow.transform, "CheckIronLbl", LocalizationDB.T("Паяльник ($90)", "Soldering Iron ($90)", "电烙铁 ($90)"), 180f);
            CreateHudSpacer(checkRow.transform, 6f);
            _checkCardBox = CreateChecklistBox(checkRow.transform, "CheckCardBox");
            _taskRight = CreateChecklistLabel(checkRow.transform, "CheckCardLbl", LocalizationDB.T("Пропуск СБ", "Security Pass", "安保通行证"), 148f);

            var divLine = CreateBox(objCard.transform, "ObjDivider", new Vector2(18f, -61f), new Vector2(400f, 1.5f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(250, 243, 224, 42));
            divLine.GetComponent<Image>().raycastTarget = false;

            var objNextGo = new GameObject("ObjNextStep");
            objNextGo.transform.SetParent(objCard.transform, false);
            _hudObjectiveText = objNextGo.AddComponent<Text>();
            _hudObjectiveText.font = LocalizationDB.GetGameplayFont();
            _hudObjectiveText.text = string.Empty;
            _hudObjectiveText.fontSize = 15;
            _hudObjectiveText.resizeTextForBestFit = true;
            _hudObjectiveText.resizeTextMinSize = 12;
            _hudObjectiveText.resizeTextMaxSize = 16;
            _hudObjectiveText.color = IndieCream;
            _hudObjectiveText.alignment = TextAnchor.MiddleLeft;
            _hudObjectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hudObjectiveText.verticalOverflow = VerticalWrapMode.Truncate;
            _hudObjectiveText.raycastTarget = false;
            var objNextRt = _hudObjectiveText.rectTransform;
            objNextRt.anchorMin = objNextRt.anchorMax = objNextRt.pivot = Vector2.up;
            objNextRt.anchoredPosition = new Vector2(18f, -65f);
            objNextRt.sizeDelta = new Vector2(404f, 46f);
            _foyerControls = CreateIndieText(objCard.transform, "ArrivalControls", "",
                16, new Color32(209, 207, 197, 255), new Vector2(18f, -76f), new Vector2(400f, 26f),
                TextAnchor.MiddleLeft, overrideFont: LocalizationDB.GetGameplayFont());
            _foyerControls.gameObject.SetActive(false);
            _contractClock = CreateIndieText(objCard.transform, "ContractClock", "", 15, IndieAmber,
                new Vector2(18f, -112f), new Vector2(400f, 24f), TextAnchor.MiddleLeft,
                overrideFont: LocalizationDB.GetGameplayFont());
            FitLabelWithinCell(_contractClock, 13);
            _contractClock.gameObject.SetActive(false);

            // Conditional Security Alert / Outage pill cleanly BELOW the objective card
            _hudMetersPill = CreateBox(root.transform, "MetricsPill", new Vector2(24f, -148f), new Vector2(436f, 50f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(28, 14, 16, 234));
            _hudMetersPill.GetComponent<Image>().raycastTarget = false;
            var mOut = _hudMetersPill.AddComponent<Outline>();
            mOut.effectColor = IndieInk;
            mOut.effectDistance = new Vector2(2f, -2f);
            _meters = CreateIndieText(_hudMetersPill.transform, "Metrics", "", 15, IndieAmber,
                new Vector2(16f, 0f), new Vector2(404f, 40f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), overrideFont: GetLocalizedReadoutFont(), heavy: true);
            FitLabelWithinCell(_meters, 12);
            _hudMetersPill.SetActive(false);

            // Top-right Style Rank + Cash Multiplier + TechDebt pill
            _hudStylePill = CreateBox(root.transform, "StyleRankPill", new Vector2(-24f, -24f), new Vector2(320f, 36f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Color32(20, 17, 16, 224));
            _hudStylePill.GetComponent<Image>().raycastTarget = false;
            var stOut = _hudStylePill.AddComponent<Outline>();
            stOut.effectColor = IndieInk;
            stOut.effectDistance = new Vector2(2f, -2f);
            _hudStyleText = CreateIndieText(_hudStylePill.transform, "StyleText", "D  ×0.85", 15, IndieAmber,
                new Vector2(0f, 0f), new Vector2(304f, 30f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
            _hudStyleText.font = GetLocalizedReadoutFont();
            FitLabelWithinCell(_hudStyleText, 12);

            // Top-right Pager [P] Cooldown pill (visible when Pager upgrade owned)
            _hudPagerPill = CreateBox(root.transform, "PagerCooldownPill", new Vector2(-24f, -66f), new Vector2(210f, 30f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Color32(22, 20, 18, 220));
            _hudPagerPill.GetComponent<Image>().raycastTarget = false;
            var pgOut = _hudPagerPill.AddComponent<Outline>();
            pgOut.effectColor = IndieInk;
            pgOut.effectDistance = new Vector2(1.8f, -1.8f);
            _hudPagerText = CreateIndieText(_hudPagerPill.transform, "PagerText", string.Empty, 13, IndieEmerald,
                new Vector2(0f, 0f), new Vector2(194f, 24f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), overrideFont: GetLocalizedReadoutFont(), heavy: true);
            _hudPagerPill.SetActive(false);

            // Co-op HUD Teammate Strip + Local Voice Pill (STRICTLY hidden in Solo!)
            BuildCoopHudStrip(root.transform);

            // One quiet glass-like dock; standard sliced UI sprites, no scene blur or extra render pass.
            var hotbarBottom = new Vector2(.5f, 0f);
            var hotbarCenter = Vector2.one * .5f;
            var hotbarLeft = new Vector2(0f, .5f);
            var hotbarDock = CreateBox(root.transform, "WeaponDock", new Vector2(0f, 18f), Vector2.zero,
                hotbarBottom, hotbarBottom, hotbarBottom, HotbarDockVisuals.DockColor);
            _weaponDock = (RectTransform)hotbarDock.transform;
            _dockInventory = null;
            HotbarDockVisuals.Style(hotbarDock.GetComponent<UnityEngine.UI.Image>());
            var dockEdge = CreateBox(hotbarDock.transform, "DockEdge", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, hotbarCenter, new Color32(235, 241, 248, 38));
            HotbarDockVisuals.Style(dockEdge.GetComponent<UnityEngine.UI.Image>(), edge: true);

            for (int i = 0; i < _slotBgImages.Length; i++)
            {
                var slot = CreateBox(_weaponDock, "WeaponSlot" + i, Vector2.zero, Vector2.zero,
                    hotbarLeft, hotbarLeft, hotbarCenter, HotbarDockVisuals.IdleSlotColor);
                _slotBgImages[i] = slot.GetComponent<UnityEngine.UI.Image>();
                HotbarDockVisuals.Style(_slotBgImages[i]);
                var frame = CreateBox(slot.transform, "Frame", Vector2.zero, Vector2.zero,
                    Vector2.zero, Vector2.one, hotbarCenter, Color.clear);
                _slotFrames[i] = frame.GetComponent<UnityEngine.UI.Image>();
                HotbarDockVisuals.Style(_slotFrames[i], edge: true);
                // The atlas rim is one texel: give it at least one display pixel at 720p.
                _slotFrames[i].pixelsPerUnitMultiplier = 2f / 3f;

                var iconGo = new GameObject("WeaponIcon");
                iconGo.transform.SetParent(slot.transform, false);
                var iconImg = iconGo.AddComponent<RawImage>();
                iconImg.texture = GetCachedWeaponTexture(i);
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;
                iconImg.rectTransform.anchorMin = iconImg.rectTransform.anchorMax = iconImg.rectTransform.pivot = hotbarCenter;
                iconImg.rectTransform.anchoredPosition = new Vector2(7f, 0f);
                iconImg.rectTransform.sizeDelta = new Vector2(40f, 40f);
                _slotIcons[i] = iconImg;

                // Reserve a separate column for each key. Numeric glyphs use the same face in RU/EN/ZH.
                _slotNumberLabels[i] = CreateIndieText(slot.transform, "Number", (i + 1).ToString(), 16, HotbarDockVisuals.NumberColor,
                    Vector2.zero, new Vector2(14f, 24f), TextAnchor.MiddleCenter, hotbarCenter, hotbarCenter,
                    overrideFont: LocalizationDB.GetMonoFont(), fitToCell: false);
            }
            FitWeaponDock(GameStateManager.Instance);

            // Center interaction prompt (auto-converts leading [E]/[F] into physical keycap!)
            BuildInteractionPromptRow(root.transform);

            // Bottom-centered dialogue & subtitle panel strictly ABOVE the weapon hotbar
            var subtitleBottom = new Vector2(0.5f, 0f);
            _hudBannerObj = CreateBox(root.transform, "HudBannerPanel", new Vector2(0f, 110f), new Vector2(920f, 58f),
                subtitleBottom, subtitleBottom, subtitleBottom, new Color32(10, 12, 16, 252));
            var bannerBg = _hudBannerObj.GetComponent<Image>();
            HotbarDockVisuals.Style(bannerBg);
            _hudBannerRect = _hudBannerObj.GetComponent<RectTransform>();

            var bannerEdge = CreateBox(_hudBannerObj.transform, "HudBannerEdge", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Color32(235, 241, 248, 36));
            HotbarDockVisuals.Style(bannerEdge.GetComponent<Image>(), edge: true);

            _hudBannerText = CreateIndieText(_hudBannerObj.transform, "HudBanner", "", 22, new Color32(246, 242, 234, 255),
                Vector2.zero, new Vector2(864f, 44f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: false, fitToCell: false);
            _hudBannerText.supportRichText = true;
            _hudBannerText.lineSpacing = 1.14f;
            _hudBannerText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hudBannerText.verticalOverflow = VerticalWrapMode.Truncate;
            var captionShadow = _hudBannerText.gameObject.AddComponent<Shadow>();
            captionShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            captionShadow.effectDistance = new Vector2(1.2f, -1.5f);
            _hudBannerObj.SetActive(false);

            BuildDownedBanner(root.transform);
            BuildBorderlessSoulsBossBar(root.transform);
            foreach (var label in root.GetComponentsInChildren<Text>(true))
            {
                if (label.GetComponent<Shadow>() != null) continue;
                var shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.92f);
                shadow.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        private void BuildMinimalBottomLeftHud(Transform parent)
        {
            // Money and health stay visible; secondary information appears when it is useful.
            RectTransform Group(string name, Vector2 position, Vector2 size)
            {
                var go = new GameObject(name, typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
                rt.anchoredPosition = position;
                rt.sizeDelta = size;
                return rt;
            }
            var vitals = Group("HudVitalsRow", new Vector2(30f, 30f), new Vector2(162f, 24f));
            var layout = vitals.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            CreateHudIcon(vitals, "IconHeart", _heartSprite, new Color32(236, 62, 72, 255), 20f, 20f);
            _hudHpFill = CreateHudMeterBar(vitals, "HpBar", 128f, 8f, new Color32(218, 42, 54, 255));

            var stamina = Group("HudStaminaRow", new Vector2(60f, 22f), new Vector2(128f, 4f));
            _hudStaminaGroup = stamina.gameObject.AddComponent<CanvasGroup>();
            _hudStaminaGroup.blocksRaycasts = _hudStaminaGroup.interactable = false;
            _hudStaminaGroup.alpha = 0f;
            _hudStaminaFill = CreateHudMeterBar(stamina, "StaminaBar", 128f, 4f, IndieAmber);

            var cash = Group("HudCashReadout", new Vector2(28f, 60f), new Vector2(142f, 30f));
            _hudCashText = CreateIndieText(cash, "Cash", "$0", 26, IndieEmerald,
                new Vector2(2f, 0f), new Vector2(140f, 30f), TextAnchor.MiddleLeft,
                new Vector2(0f, .5f), new Vector2(0f, .5f), heavy: true, keyline: IndieInk);
            _hudCashText.font = LocalizationDB.GetMonoFont();
            _hudCashText.raycastTarget = false;

            var frogs = Group("FrogPocketBadge", new Vector2(174f, 60f), new Vector2(70f, 30f));
            _hudFrogBadgeObj = frogs.gameObject;
            var frogLayout = frogs.gameObject.AddComponent<HorizontalLayoutGroup>();
            frogLayout.childAlignment = TextAnchor.MiddleLeft;
            frogLayout.spacing = 6f;
            frogLayout.childControlWidth = frogLayout.childControlHeight = false;
            frogLayout.childForceExpandWidth = frogLayout.childForceExpandHeight = false;
            CreateHudIcon(frogs, "FrogIcon", _frogBadgeSprite, IndieEmerald, 20f, 20f);
            _hudFrogBadgeText = CreateHudRowValue(frogs, "FrogCount", "0", 40f, IndieEmerald, 22);
            AddTextKeyline(_hudFrogBadgeText, IndieInk);
            _hudFrogBadgeObj.SetActive(false);

            _hudConsumableHint = CreateIndieText(parent, "HudConsumableHint", "", 18, IndieCream,
                new Vector2(30f, 104f), new Vector2(350f, 26f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.zero, heavy: false, keyline: IndieInk);
            _hudConsumableHint.raycastTarget = false;
            _hudConsumableHint.gameObject.SetActive(false);

            _hudCashPopupText = CreateIndieText(parent, "CashGainPopup", "", 22, IndieEmerald,
                new Vector2(250f, 60f), new Vector2(180f, 30f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.zero, heavy: true, keyline: IndieInk);
            _hudCashPopupText.font = LocalizationDB.GetMonoFont();
            _hudCashPopupRect = _hudCashPopupText.rectTransform;
            _hudCashPopupText.gameObject.SetActive(false);

            // Show the throw hint only while carrying a coder.
            var hintRow = new GameObject("HudKeyHintsRow");
            hintRow.transform.SetParent(parent, false);
            var hrt = hintRow.AddComponent<RectTransform>();
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = Vector2.zero;
            hrt.anchoredPosition = new Vector2(30f, 138f);
            hrt.sizeDelta = new Vector2(520f, 30f);
            var hhlg = hintRow.AddComponent<HorizontalLayoutGroup>();
            hhlg.childAlignment = TextAnchor.MiddleLeft;
            hhlg.spacing = 8f;
            hhlg.childControlWidth = false;
            hhlg.childControlHeight = false;
            hhlg.childForceExpandWidth = false;
            hhlg.childForceExpandHeight = false;

            _hudDropCoderRow = new GameObject("DropCoderHint");
            _hudDropCoderRow.transform.SetParent(hintRow.transform, false);
            var drt = _hudDropCoderRow.AddComponent<RectTransform>();
            drt.sizeDelta = new Vector2(280f, 28f);
            var dhlg = _hudDropCoderRow.AddComponent<HorizontalLayoutGroup>();
            dhlg.childAlignment = TextAnchor.MiddleLeft;
            dhlg.spacing = 7f;
            dhlg.childControlWidth = false;
            dhlg.childControlHeight = false;
            dhlg.childForceExpandWidth = false;
            dhlg.childForceExpandHeight = false;
            CreateKeycapBadge(_hudDropCoderRow.transform, "F", 26f, 26f);
            CreateIndieText(_hudDropCoderRow.transform, "DropLbl",
                LocalizationDB.T("БРОСИТЬ КАДРА", "THROW CODER", "投掷程序员"), 18, IndieAmber,
                Vector2.zero, new Vector2(220f, 32f), heavy: false, keyline: IndieInk);
            _hudDropCoderRow.SetActive(false);
        }

        private RectTransform CreateHudMeterBar(Transform parent, string name, float width, float height, Color fillColor)
        {
            var track = CreateBox(parent, name, Vector2.zero, new Vector2(width, height),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Color32(20, 17, 15, 224));
            track.GetComponent<Image>().raycastTarget = false;
            var border = track.AddComponent<Outline>();
            border.effectColor = IndieInk;
            border.effectDistance = new Vector2(1.6f, -1.6f);

            var fill = CreateBox(track.transform, "Fill", Vector2.zero, new Vector2(width, height),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), fillColor);
            fill.GetComponent<Image>().raycastTarget = false;
            return fill.GetComponent<RectTransform>();
        }

        private void BuildInteractionPromptRow(Transform parent)
        {
            var bottom = new Vector2(0.5f, 0f);
            var left = new Vector2(0f, 0.5f);
            var row = CreateBox(parent, "HudPromptRow", new Vector2(0f, HudPromptBottom), new Vector2(820f, 44f),
                bottom, bottom, bottom, new Color32(23, 17, 20, 242));
            _hudPromptRow = (RectTransform)row.transform;
            row.GetComponent<Image>().raycastTarget = false;
            var promptOut = row.AddComponent<Outline>();
            promptOut.effectColor = IndieInk;
            promptOut.effectDistance = new Vector2(2f, -2f);

            var keycap = CreateKeycapBadge(_hudPromptRow, "E", 32f, 30f, out _hudPromptKeycapText);
            _hudPromptKeycap = (RectTransform)keycap.transform;
            _hudPromptKeycap.anchorMin = _hudPromptKeycap.anchorMax = _hudPromptKeycap.pivot = left;
            StretchFull(_hudPromptKeycapText.rectTransform, 2f);
            _hudPromptText = CreateIndieText(_hudPromptRow, "HudPromptText", string.Empty, 22, IndieCream,
                Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft, left, left, heavy: false, fitToCell: false);
            _hudPromptText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hudPromptText.verticalOverflow = VerticalWrapMode.Truncate;
            _hudPromptRawText = null;
            row.SetActive(false);
        }

        private void BuildBorderlessSoulsBossBar(Transform parent)
        {
            // Borderless Dark Souls / Sekiro Boss Bar:
            // ZERO dark background box, ZERO [I][II][III] boxes, ZERO [ЯДРО] pill!
            // Sleek 10px arterial crimson bar + subtle hairline gold border + ghost drain + 2 hairline phase ticks + thin 4px cyan shield ONLY while ShieldHp > 0.
            _bossBarRoot = new GameObject("SoulsBossBar");
            _bossBarRoot.transform.SetParent(parent, false);
            var rt = _bossBarRoot.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            rt.sizeDelta = new Vector2(820f, 84f);
            _bossBarGroup = _bossBarRoot.AddComponent<CanvasGroup>();
            _bossBarGroup.alpha = 0f;
            // Do not keep retired children through a language-driven HUD rebuild.
            _liftDecision = null;
            _campaignBossHint = null;

            // Floating title (left) + plain status whisper (right)
            _bossTitleText = CreateText(_bossBarRoot.transform, "BossTitle", LocalizationDB.T("ИИ-АГЕНТ v0.1", "AI AGENT v0.1"),
                26, ColIvory, new Vector2(0f, -2f), new Vector2(520f, 36f), TextAnchor.MiddleLeft, true, keyline: IndieInk);

            // High-contrast obsidian pill backdrop behind boss status tag ("ЭНЕРГОЩИТ" / "ПЕРЕГРЕВ") so it never washes out over bright travertine
            _bossWhisperPill = CreateBox(_bossBarRoot.transform, "BossWhisperPill", new Vector2(532f, -2f), new Vector2(288f, 34f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Color32(12, 16, 24, 228));
            _bossWhisperPill.GetComponent<Image>().raycastTarget = false;
            var pillOutline = _bossWhisperPill.AddComponent<Outline>();
            pillOutline.effectColor = new Color32(92, 212, 245, 190);
            pillOutline.effectDistance = new Vector2(1f, -1f);

            _bossWhisperText = CreateText(_bossWhisperPill.transform, "BossWhisper", "",
                15, new Color32(190, 242, 255, 255), new Vector2(12f, -3f), new Vector2(264f, 28f), TextAnchor.MiddleCenter, true);

            // Sleek 10px arterial crimson HP track with subtle 1px hairline gold border
            var hpTrack = CreateBox(_bossBarRoot.transform, "HpTrack", new Vector2(0f, -42f), new Vector2(820f, 10f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Color32(16, 10, 12, 230));
            hpTrack.GetComponent<Image>().raycastTarget = false;
            var goldBorder = hpTrack.AddComponent<Outline>();
            goldBorder.effectColor = ColBrassHairline;
            goldBorder.effectDistance = new Vector2(1f, -1f);

            var hpGhostObj = CreateBox(hpTrack.transform, "HpGhost", Vector2.zero, new Vector2(820f, 10f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Color32(236, 198, 118, 235));
            hpGhostObj.GetComponent<Image>().raycastTarget = false;
            _bossHpGhost = hpGhostObj.GetComponent<RectTransform>();

            var hpLiveObj = CreateBox(hpTrack.transform, "HpLive", Vector2.zero, new Vector2(820f, 10f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Color32(194, 34, 36, 255));
            hpLiveObj.GetComponent<Image>().raycastTarget = false;
            _bossHpFill = hpLiveObj.GetComponent<RectTransform>();

            // Two subtle hairline phase notches (1/3 and 2/3)
            for (int p = 1; p <= 2; p++)
            {
                var tick = CreateBox(hpTrack.transform, $"PhaseTick_{p}", new Vector2(820f * (p / 3f), 0f), new Vector2(1.5f, 10f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Color32(10, 6, 8, 210));
                tick.GetComponent<Image>().raycastTarget = false;
            }

            // Thin 4px luminous cyan shield line ONLY visible while Shield > 0
            _bossShieldRow = CreateBox(_bossBarRoot.transform, "ShieldTrack", new Vector2(0f, -57f), new Vector2(820f, 4f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Color32(10, 20, 28, 210));
            _bossShieldRow.GetComponent<Image>().raycastTarget = false;
            var shieldLive = CreateBox(_bossShieldRow.transform, "ShieldLive", Vector2.zero, new Vector2(820f, 4f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Color32(118, 218, 248, 255));
            shieldLive.GetComponent<Image>().raycastTarget = false;
            _bossShieldFill = shieldLive.GetComponent<RectTransform>();
            _bossShieldRow.SetActive(false);
        }

        // Only a purchase, load or rebuilt HUD changes the layout. Cycling slots never moves a key.
        private void FitWeaponDock(GameStateManager gsm)
        {
            int inventory = gsm ? gsm.OwnedWeaponsMask : 0;
            if (_dockInventory == inventory) return;
            const float padding = 6f, gap = 4f, height = 48f;
            float left = padding;
            for (int i = 0; i < _slotBgImages.Length; i++)
            {
                bool owned = gsm && gsm.HasWeapon((WeaponType)(i + 1));
                float width = owned ? 60f : 30f;
                var slot = _slotBgImages[i].rectTransform;
                slot.sizeDelta = new Vector2(width, height);
                slot.anchoredPosition = new Vector2(left + width * .5f, 0f);
                _slotIcons[i].gameObject.SetActive(owned);
                _slotNumberLabels[i].rectTransform.anchoredPosition = owned ? new Vector2(-20f, 0f) : Vector2.zero;
                left += width + gap;
            }
            _weaponDock.sizeDelta = new Vector2(left - gap + padding, height + 8f);
            _dockInventory = inventory;
        }

        // A hire can trigger completion before the HR payment (target coder) or
        // inside it (cash milestone). Preserve both credits independent of banners.
        private void CountShiftIncome(int amount, string reason)
        {
            if (GameStateManager.Instance.CurrentFloor != 1) return;
            if (_incomeFrame != Time.frameCount) _frameIncome = 0;
            _incomeFrame = Time.frameCount;
            _frameIncome += amount;
            if (_receiptFrame == _incomeFrame) _receiptTotal = _frameIncome;
        }

        private void ShowContractReceipt(int index, int bonus)
        {
            var game = GameStateManager.Instance;
            if (!game || game.CurrentFloor != 1) return;
            _receiptFrame = Time.frameCount;
            _receiptBonus = bonus;
            _receiptTotal = _incomeFrame == _receiptFrame ? _frameIncome : bonus;
            _receiptGainStamp = game.LastCashGainTime;
            _receiptTime = 3.8f;
        }

        private string ReceiptText()
        {
            long other = _receiptTotal - _receiptBonus;
            return other > 0
                ? string.Format(LocalizationDB.T("Доход +${0}     Контракт +${1}", "Earnings +${0}     Contract +${1}",
                    "收入 +${0}     合约 +${1}"), other, _receiptBonus)
                : string.Format(LocalizationDB.T("Контракт выполнен   +${0}", "Contract complete   +${0}",
                    "合约完成   +${0}"), _receiptBonus);
        }

        private void UpdatePlayingHud()
        {
            var gsm = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            var ws = WeaponSystem.Instance;
            if (gsm == null || player == null) return;

            var threats = FloorThreatDirector.Instance;
            var guru = ActiveWingEncounter(gsm, player);
            bool combat = (CampaignHud.Source?.BossActive ?? false) || (ElevatorBossController.Instance?.IsInCombat ?? false) || (threats?.RaidCount ?? 0) > 0 ||
                guru != null;
            var coders = VibeCoderManager.Instance?.ActiveCoders;
            for (int i = 0; !combat && coders != null && i < coders.Count; i++)
                combat = coders[i] != null && coders[i].isActiveAndEnabled && coders[i].State == CoderAIState.Combat;
            // A single coder protesting the catch is part of the tutorial,
            // not a reason to take away its only instructions.
            bool duringEntrance = gsm.CurrentFloor == 1 && BossIntroCutsceneController.Instance && BossIntroCutsceneController.Instance.IsPlaying;
            bool hideTask = duringEntrance || combat && (gsm.CurrentFloor != 1 || (ElevatorBossController.Instance?.IsInCombat ?? false)
                || (threats?.RaidCount ?? 0) > 0 || guru != null);
            bool visitor = !combat && gsm.CurrentFloor == 1 && !gsm.WestUnlocked && !gsm.HasElevatorKeycard &&
                !gsm.IsFloor2Unlocked && !gsm.HasSolderingIron && gsm.CarriedCoder == null;
            bool emptyHands = visitor && ws && ws.EquippedWeapon == WeaponType.Belt && ws.BeltAtRest;
            if (_hudStylePill) _hudStylePill.SetActive(!visitor);
            if (_weaponDock) _weaponDock.gameObject.SetActive(!emptyHands);
            if (_hudWeaponText) _hudWeaponText.gameObject.SetActive(!emptyHands);
            float dt = GameStateManager.UnscaledStep;
            float hpRatio = Mathf.Clamp01(player.Health / Mathf.Max(1f, player.MaxHealth));
            float stRatio = Mathf.Clamp01(player.Stamina / Mathf.Max(1f, player.MaxStamina));
            if (_hudHpFill) _hudHpFill.sizeDelta = new Vector2(128f * hpRatio, 8f);
            if (_hudStaminaFill) _hudStaminaFill.sizeDelta = new Vector2(128f * stRatio, 4f);
            _hudStaminaVisibleFor = stRatio < .995f ? 1f : Mathf.Max(0f, _hudStaminaVisibleFor - dt);
            if (_hudStaminaGroup) _hudStaminaGroup.alpha = Mathf.Clamp01(_hudStaminaVisibleFor / .25f);

            var selectedWeapon = ws ? ws.EquippedWeapon : WeaponType.BareHands;
            if ((_hudSeenBaitStock >= 0 && _hudSeenBaitStock != gsm.BaitStock)
                || (selectedWeapon == WeaponType.CaptureNet && _hudSeenWeapon != selectedWeapon))
                _hudBaitVisibleFor = 2.5f;
            else _hudBaitVisibleFor = Mathf.Max(0f, _hudBaitVisibleFor - dt);
            _hudSeenBaitStock = gsm.BaitStock;
            _hudSeenWeapon = selectedWeapon;
            if (_hudConsumableHint)
            {
                bool needsCoffee = hpRatio < .7f && gsm.CoffeeCharges > 0;
                bool showBait = !visitor && !combat && _hudBaitVisibleFor > 0f;
                _hudConsumableHint.gameObject.SetActive(needsCoffee || showBait);
                if (needsCoffee) _hudConsumableHint.text = "H  " + LocalizationDB.T("Кофе", "Coffee", "咖啡") + "  " + gsm.CoffeeCharges;
                else if (showBait) _hudConsumableHint.text = "G  " + LocalizationDB.T("Наживка", "Bait", "诱饵") + "  " + gsm.BaitStock;
            }

            // Jaba-Frog pocket badge (visible ONLY when PocketFrogCount > 0)
            if (_hudFrogBadgeObj != null)
            {
                bool hasFrogs = !combat && gsm.PocketFrogCount > 0;
                _hudFrogBadgeObj.SetActive(hasFrogs);
                if (hasFrogs && _hudFrogBadgeText != null)
                {
                    _hudFrogBadgeText.text = gsm.PocketFrogCount.ToString();
                }
            }

            if (_hudCashText != null)
            {
                _hudCashText.transform.parent.gameObject.SetActive(!combat);
                _hudCashText.text = $"${gsm.Cash}";
            }

            // Animated +$XX floating cash gain pop-up whenever gsm.LastCashGainTime updates
            if (gsm.LastCashGainTime > _lastSeenCashGainTime || (gsm.LastCashGainTime == _lastSeenCashGainTime &&
                gsm.LastCashGainAmount != _lastSeenCashGainAmount))
            {
                _lastSeenCashGainTime = gsm.LastCashGainTime;
                _lastSeenCashGainAmount = gsm.LastCashGainAmount;
                // A zero credit must dismiss the previous payment, including
                // one shown earlier in the very same frame.
                long gain = gsm.LastCashGainAmount <= 0 ? 0 :
                    _receiptTime > 0 && _receiptGainStamp == gsm.LastCashGainTime ? _receiptTotal : gsm.LastCashGainAmount;
                _cashPopupTimer = gain > 0 ? 1.35f : 0f;
                if (_hudCashPopupText != null)
                {
                    if (gain > 0) _hudCashPopupText.text = $"+${gain}";
                    _hudCashPopupText.gameObject.SetActive(gain > 0 && !combat);
                }
            }
            if (_cashPopupTimer > 0f && _hudCashPopupText != null && _hudCashPopupRect != null)
            {
                _cashPopupTimer -= dt;
                float norm = 1f - Mathf.Clamp01(_cashPopupTimer / 1.35f);
                float easeOut = 1f - (1f - norm) * (1f - norm);
                _hudCashPopupRect.anchoredPosition = new Vector2(250f, 60f + easeOut * 18f);
                float popScale = norm < 0.14f ? Mathf.Lerp(0.75f, 1.18f, norm / 0.14f) : Mathf.Lerp(1.18f, 1f, Mathf.Clamp01((norm - 0.14f) / 0.22f));
                _hudCashPopupRect.localScale = Vector3.one * popScale;
                if (combat || _cashPopupTimer <= 0f) _hudCashPopupText.gameObject.SetActive(false);
            }

            if (gsm.CurrentFloor != 1 || gsm.ActiveContractIndex >= 0) _receiptTime = 0f;
            bool showReceipt = _receiptTime > 0f;
            if (showReceipt && !duringEntrance) _receiptTime -= dt;
            bool timedJob = gsm.CurrentFloor == 1 && gsm.ActiveContractIndex >= 0;
            // The alarm is a separate, two-column readout. Collapse the task
            // itself to one row; never inject contract text into either column.
            bool compactJob = hideTask && !duringEntrance && (timedJob || showReceipt);
            bool showTask = !hideTask || compactJob;
            if (_objectiveCard && _objectiveCard.activeSelf != showTask) _objectiveCard.SetActive(showTask);
            if (_objectiveTitleText) _objectiveTitleText.gameObject.SetActive(!compactJob);
            if (_hudObjectiveText != null)
            {
                _hudObjectiveText.gameObject.SetActive(!compactJob);
                if (!compactJob) _hudObjectiveText.text = GetCleanObjectiveCardText(gsm);
                bool upperFloor = gsm.CurrentFloor > 1;
                var arrival = gsm.ArrivalStage;
                if (!_visitorMoved && (arrival != GameStateManager.Arrival.Lobby ||
                    (player.transform.position - PlayerFPSController.LobbyRespawn).sqrMagnitude > .45f))
                    _visitorMoved = true;
                bool orient = !compactJob && !_visitorMoved && arrival == GameStateManager.Arrival.Lobby;
                if (_foyerControls)
                {
                    _foyerControls.gameObject.SetActive(orient);
                    if (orient) _foyerControls.text = LocalizationDB.T("WASD   Ходьба       Мышь   Обзор",
                        "WASD   Move       Mouse   Look", "WASD   移动       鼠标   环顾");
                }
                bool firstHire = gsm.CurrentFloor == 1 && gsm.CodersCaughtThisShift == 0 &&
                    !gsm.HasElevatorKeycard && !gsm.HasSolderingIron && !gsm.IsFloor2Unlocked;
                bool checklist = !firstHire && !compactJob && !upperFloor && arrival == GameStateManager.Arrival.Finished &&
                    (gsm.WestUnlocked || gsm.HasElevatorKeycard || gsm.HasSolderingIron) &&
                    !gsm.ElevatorRepaired && !gsm.IsFloor2Unlocked;
                if (_objectiveTitleText) _objectiveTitleText.text = arrival switch
                {
                    GameStateManager.Arrival.Lobby => LocalizationDB.T("К ДИРЕКТОРУ", "FIND THE DIRECTOR", "去找总监"),
                    GameStateManager.Arrival.FindStairs => LocalizationDB.T("ЛИФТ НЕ РАБОТАЕТ", "LIFT OUT OF ORDER", "电梯故障"),
                    GameStateManager.Arrival.Climb => LocalizationDB.T("СЛУЖЕБНАЯ ЛЕСТНИЦА", "SERVICE STAIRS", "员工楼梯"),
                    GameStateManager.Arrival.Reception => LocalizationDB.T("ОТДЕЛ КАДРОВ", "HUMAN RESOURCES", "人事部"),
                    _ when gsm.CurrentFloor == 4 && Floor4.AuditFile.Offered(Floor4.Floor4Director.Instance) &&
                        !GameSaveSystem.DetachedGuest => Floor4.AuditFile.Heading,
                    _ when gsm.CurrentFloor == 2 && Floor2.RetroNotes.Offered(Floor2.Floor2Director.Instance) =>
                        Floor2.RetroNotes.Heading(Floor2.Floor2Director.Instance.CompletedNodes),
                    _ when gsm.CurrentFloor == 2 && Floor2.Floor2Director.Instance && Floor2.Floor2Director.Instance.ExitDeedOffered =>
                        Floor2.Floor2Director.Instance.DeedRequested
                            ? LocalizationDB.T("ЭТАЖ 2     [Tab] К ЛИФТУ", "FLOOR 2     [Tab] TO LIFT", "第 2 层     [Tab] 前往电梯")
                            : LocalizationDB.T("ЭТАЖ 2     [Tab] ЗА ВЫПИСКОЙ", "FLOOR 2     [Tab] GET DEED", "第 2 层     [Tab] 取股权证明"),
                    _ when gsm.CurrentFloor == 3 && Floor3.BatchNotes.Offered(Floor3.Floor3Director.Instance) =>
                        Floor3.BatchNotes.Heading,
                    _ when upperFloor => FloorLabel(),
                    _ when TicketSeventeen.Running(gsm) => TicketSeventeen.Heading,
                    _ when TicketSeventeen.Interrupted(gsm) => TicketSeventeen.PowerHeading,
                    _ when TicketSeventeen.Paused(gsm) && TicketSeventeen.Pending(gsm) &&
                        TicketSeventeen.Available(gsm) => TicketSeventeen.ShelvedHeading,
                    _ when TicketSeventeen.CanInvite(gsm) => TicketSeventeen.InviteHeading,
                    _ when firstHire && _officeStop == GameStateManager.ObjectiveStop.HireChoice =>
                        LocalizationDB.T("КУДА ОТНЕСТИ КОДЕРА?", "HR OR A DESK?", "送到哪里？"),
                    _ when firstHire || (!gsm.WestUnlocked && !checklist && !gsm.IsFloor2Unlocked) => LocalizationDB.T("ПЕРВАЯ СМЕНА", "FIRST SHIFT", "首次值班"),
                    _ => LocalizationDB.T("НА ВТОРОЙ ЭТАЖ", "REACH FLOOR 2", "前往二楼")
                };
                if (_objectiveCard)
                {
                    var equipment = _objectiveCard.transform.Find("EquipmentRow");
                    if (equipment) equipment.gameObject.SetActive(checklist);
                    var divider = _objectiveCard.transform.Find("ObjDivider");
                    if (divider) divider.gameObject.SetActive(checklist);
                    float height = compactJob ? 13f : checklist || upperFloor ? 118f : orient ? 114f : 91f;
                    bool hasJob = (timedJob || showReceipt) && showTask;
                    _contractClock.gameObject.SetActive(hasJob);
                    if (hasJob)
                    {
                        _contractClock.rectTransform.anchoredPosition = new Vector2(18f, 5f - height);
                        _contractClock.color = showReceipt ? IndieEmerald : IndieAmber;
                        _contractClock.text = showReceipt ? ReceiptText() : gsm.ContractProgress(compact: true,
                            seatsInObjective: !compactJob && _officeStop == GameStateManager.ObjectiveStop.Seat);
                        height += 26f;
                    }
                    ((RectTransform)_objectiveCard.transform).sizeDelta = new Vector2(436f, height);
                    if (_hudMetersPill) ((RectTransform)_hudMetersPill.transform).anchoredPosition =
                        new Vector2(24f, hideTask ? -22f : -30f - height);
                }
                _hudObjectiveText.rectTransform.anchoredPosition = new Vector2(18f, checklist ? -65f : -38f);
                _hudObjectiveText.rectTransform.sizeDelta = new Vector2(404f, upperFloor ? 72f : orient ? 32f : 46f);
            }

            if (_hudMetersPill != null && _meters != null)
            {
                if (gsm.InOutage)
                {
                    _hudMetersPill.SetActive(true);
                    _meters.color = new Color32(255, 96, 102, 255);
                    _meters.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, LocalizationDB.T("АВАРИЯ P1     ТЕХДОЛГ {0:0}%", "P1 OUTAGE     TECH DEBT {0:0}%", "P1 故障     技术债务 {0:0}%"), gsm.TechDebt);
                }
                else if (gsm.CurrentFloor == 1 && UrgentDailyAuraRing.IsSlowingPlayer)
                {
                    _hudMetersPill.SetActive(true);
                    _meters.color = IndieAmber;
                    _meters.text = LocalizationDB.T("ДЕЙЛИК: ВЫЙДИ ИЗ КРУГА", "DAILY: STEP OUT OF THE RING", "晨会：离开光圈");
                }
                else if (gsm.SecurityLevel >= 35f)
                {
                    _hudMetersPill.SetActive(true);
                    _meters.color = IndieAmber;
                    _meters.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, LocalizationDB.T("ТРЕВОГА СБ: {0:0}%   ДОЛГ: {1:0}%", "SEC ALERT: {0:0}%   DEBT: {1:0}%", "安保警报：{0:0}%   技术债务：{1:0}%"), Mathf.FloorToInt(gsm.SecurityLevel), Mathf.FloorToInt(gsm.TechDebt));
                }
                else if (gsm.TechDebt >= 30f || gsm.SeatedCodersCount > 0)
                {
                    _hudMetersPill.SetActive(true);
                    _meters.color = gsm.TechDebt >= 75f ? new Color32(255, 132, 92, 255) : IndieAmber;
                    _meters.text = gsm.CodersAsleep
                        ? string.Format(System.Globalization.CultureInfo.InvariantCulture, LocalizationDB.T("ТЕХДОЛГ: {0:0}% (КОДЕРЫ СПЯТ!)", "TECH DEBT: {0:0}% (CODERS ASLEEP!)", "技术债务：{0:0}%（程序员睡着了！）"), gsm.TechDebt)
                        : string.Format(System.Globalization.CultureInfo.InvariantCulture, LocalizationDB.T("ТЕХДОЛГ: {0:0}%   СТАБИЛЬНОСТЬ: {1:0}%", "TECH DEBT: {0:0}%   PROD: {1:0}%", "技术债务：{0:0}%   稳定性：{1:0}%"), gsm.TechDebt, gsm.ProdStability);
                }
                else
                {
                    _hudMetersPill.SetActive(false);
                }
                var cardRect = (RectTransform)_objectiveCard.transform;
                cardRect.anchoredPosition = new Vector2(24f, compactJob && _hudMetersPill.activeSelf ? -80f : -22f);
            }

            if (_hudStylePill != null && _hudStyleText != null)
            {
                float payoutMult = EconomyProgressionConfig.ComputeActivePayoutMultiplier(gsm.StyleMultiplier, gsm.SeatedCodersCount, gsm.InOutage);
                string rank = gsm.StyleRank;
                _hudStyleText.color = rank == "S+" || rank == "S"
                    ? IndieAmber
                    : (gsm.InOutage ? new Color32(255, 106, 106, 255) : IndieEmerald);
                _hudStyleText.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, LocalizationDB.T(
                    "СТИЛЬ {0} (×{1:0.00})   КЭШ ×{2:0.00}",
                    "STYLE {0} (×{1:0.00})   CASH ×{2:0.00}",
                    "风格 {0} (×{1:0.00})   现金 ×{2:0.00}"),
                    rank, gsm.StyleMultiplier, payoutMult);
            }

            if (_hudPagerPill != null && _hudPagerText != null)
            {
                bool hasPager = gsm.HasUpgrade(Sidegrade.Pager);
                _hudPagerPill.SetActive(hasPager);
                if (hasPager)
                {
                    float cd = player.PagerCooldownRemaining;
                    if (cd > 0.1f)
                    {
                        _hudPagerText.color = IndieAmber;
                        _hudPagerText.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, LocalizationDB.T("ПЕЙДЖЕР (P): {0} с", "PAGER (P): {0}s", "呼叫器 (P)：{0}秒"), Mathf.CeilToInt(cd));
                    }
                    else
                    {
                        _hudPagerText.color = IndieEmerald;
                        _hudPagerText.text = LocalizationDB.T("ПЕЙДЖЕР ГОТОВ (P)", "PAGER READY (P)", "呼叫器已就绪 (P)");
                    }
                }
            }

            UpdateTaskItems(gsm);

            // Conditional [F] Drop Coder hint when carrying a coder (ZERO "Лифт 1/9" spam!)
            if (_hudDropCoderRow != null)
            {
                _hudDropCoderRow.SetActive(gsm.CarriedCoder != null);
            }

            // Hotbar Sync Fix: when carrying a coder in BareHands or wielding the 3D Plunger, highlight NOTHING in slots 1–5!
            bool plungerOut = HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped;
            bool carryingBare = (ws != null && ws.EquippedWeapon == WeaponType.BareHands && gsm.CarriedCoder != null) || plungerOut;
            FitWeaponDock(gsm);
            for (int i = 0; i < _slotBgImages.Length; i++)
            {
                WeaponType slotWeapon = (WeaponType)(i + 1);
                bool owned = gsm.HasWeapon(slotWeapon);
                bool selectedSlot = !carryingBare && ws != null && (owned
                    ? ws.EquippedWeapon == slotWeapon
                    : (ws.EquippedWeapon == WeaponType.BareHands && ws.SelectedHotbarSlot == i));

                if (_slotBgImages[i] != null)
                    _slotBgImages[i].color = selectedSlot ? HotbarDockVisuals.SelectedSlotColor : HotbarDockVisuals.IdleSlotColor;
                if (_slotFrames[i] != null)
                    _slotFrames[i].color = selectedSlot ? HotbarDockVisuals.SelectionColor : Color.clear;
                if (_slotNumberLabels[i] != null)
                    _slotNumberLabels[i].color = selectedSlot ? HotbarDockVisuals.SelectedNumberColor
                        : owned ? HotbarDockVisuals.NumberColor : HotbarDockVisuals.EmptyNumberColor;
            }
            if (ws != null)
            {
                string wName = ws.EquippedWeapon switch
                {
                    WeaponType.CaptureNet => LocalizationDB.Tr("Сачок-ловушка"),
                    WeaponType.Belt => LocalizationDB.Tr("Ремень 90-х"),
                    WeaponType.SolderingIron => LocalizationDB.Tr("Паяльник 90-х"),
                    WeaponType.MicroUzi => LocalizationDB.Tr("Микро-Узи 90-х"),
                    WeaponType.SawedOff => LocalizationDB.Tr("Обрез 12-го калибра"),
                    _ => LocalizationDB.T("Голые руки", "Bare Hands", "空手")
                };
                string ammo = ws.GetAmmoDisplayString();
                if (_hudWeaponText != null)
                {
                    string label = plungerOut
                        ? LocalizationDB.T("Вантуз 90-х", "90s Plunger", "90年代皮搋子")
                        : gsm.CurrentFloor == 1 && carryingBare && gsm.CarriedCoder is VibeCoderNPC hire
                        ? (hire.IsShiny ? LocalizationDB.T("Сияющий кодер", "Shiny coder", "闪光程序员")
                            : LocalizationDB.T("Несу кодера", "Carrying a coder", "搬运程序员中"))
                        : (string.IsNullOrEmpty(ammo) ? wName : $"{wName}  {ammo}");
                    // The highlighted slot already identifies a held tool. Clear the
                    // sleeve after the draw, but never fade a gauge or an off-bar item.
                    bool transient = !plungerOut && (ws.EquippedWeapon == WeaponType.CaptureNet ||
                        ws.EquippedWeapon == WeaponType.Belt);
                    _itemLabelAge = transient && _hudWeaponText.text == label ? _itemLabelAge + Time.deltaTime : 0f;
                    _hudWeaponText.text = label;
                    _hudWeaponText.canvasRenderer.SetAlpha(1f - Mathf.InverseLerp(1.65f, 2f, _itemLabelAge));
                }

                if (_hitmarkerImg != null)
                {
                    Color hc = ws.LastHitWasCrit
                        ? new Color(1f, 0.78f, 0.25f, ws.HitmarkerAlpha)
                        : new Color(1f, 1f, 1f, ws.HitmarkerAlpha);
                    _hitmarkerImg.color = hc;
                }
            }

            if (_damageVignette != null)
            {
                _damageVignette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(player.DamageIndicatorAlpha) * 0.80f);
            }

            UpdateCoopHudStrip();
            UpdateDownedBanner(player);
            if (gsm.CurrentFloor is not (2 or 3)) RefreshHudMessages(player.CurrentPromptText);
        }

        // Recompute both rows together if the output changes between Update and rendering.
        public void RefreshHudMessages(string prompt)
        {
            if (!_hudPromptRow || !_hudPromptRow.parent.gameObject.activeInHierarchy) return;
            UpdateInteractionPrompt(prompt);
            var game = GameStateManager.Instance;
            if (game && game.CurrentFloor is 2 or 3)
                game.Offers.Presented(PlayerFPSController.Instance?.CurrentInteractable, prompt);
            AlignHudPromptAndDownedBanner();
        }

        private GameStateManager.ObjectiveStop _officeStop;

        private string GetCleanObjectiveCardText(GameStateManager gsm)
        {
            _officeStop = GameStateManager.ObjectiveStop.None;
            if (gsm == null) return string.Empty;
            if (gsm.CurrentFloor > 1) return CampaignHud.Source?.ObjectiveText ?? FloorLabel();
            return gsm.ResolveObjective(out _officeStop);
        }

        private void BuildCoopHudStrip(Transform parent)
        {
            var rootGo = new GameObject("HudCoopStrip");
            rootGo.transform.SetParent(parent, false);
            _hudCoopStripRoot = rootGo;
            _hudCoopStripRect = rootGo.AddComponent<RectTransform>();
            _hudCoopStripRect.anchorMin = _hudCoopStripRect.anchorMax = _hudCoopStripRect.pivot = Vector2.up;
            _hudCoopStripRect.anchoredPosition = new Vector2(24f, -148f);
            _hudCoopStripRect.sizeDelta = new Vector2(396f, 146f);

            // Compact local Voice status pill ([V] МИКРОФОН / ГОВОРЮ... / МУТ)
            var voicePill = CreateBox(rootGo.transform, "VoiceStatusPill", new Vector2(0f, 0f), new Vector2(396f, 32f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(22, 18, 17, 228));
            voicePill.GetComponent<Image>().raycastTarget = false;
            var vOut = voicePill.AddComponent<Outline>();
            vOut.effectColor = IndieInk;
            vOut.effectDistance = new Vector2(2f, -2f);

            var vDotGo = new GameObject("VoiceDot");
            vDotGo.transform.SetParent(voicePill.transform, false);
            _hudVoiceDot = vDotGo.AddComponent<Image>();
            _hudVoiceDot.sprite = _knobSprite;
            _hudVoiceDot.color = IndieEmerald;
            _hudVoiceDot.raycastTarget = false;
            var vdRt = _hudVoiceDot.rectTransform;
            vdRt.anchorMin = vdRt.anchorMax = vdRt.pivot = new Vector2(0f, 0.5f);
            vdRt.anchoredPosition = new Vector2(12f, 0f);
            vdRt.sizeDelta = new Vector2(12f, 12f);

            _hudVoiceStatusText = CreateIndieText(voicePill.transform, "VoiceLabel",
                LocalizationDB.T("[V] МИКРОФОН", "[V] MIC", "[V] 麦克风"),
                14, IndieCream, new Vector2(32f, 0f), new Vector2(226f, 26f),
                TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true);

            _hudVoiceTransportText = CreateIndieText(voicePill.transform, "VoiceTransport",
                "STEAM", 12, IndieAmber, new Vector2(-12f, 0f), new Vector2(130f, 24f),
                TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), heavy: true);

            // Up to 2 remote teammate cards below local Voice pill
            for (int i = 0; i < 2; i++)
            {
                var rowGo = CreateBox(rootGo.transform, $"TeammateRow_{i}", new Vector2(0f, -38f - i * 48f), new Vector2(396f, 42f),
                    Vector2.up, Vector2.up, Vector2.up, new Color32(24, 20, 18, 228));
                rowGo.GetComponent<Image>().raycastTarget = false;
                var rOut = rowGo.AddComponent<Outline>();
                rOut.effectColor = IndieInk;
                rOut.effectDistance = new Vector2(2f, -2f);

                var dotGo = new GameObject("SpeakDot");
                dotGo.transform.SetParent(rowGo.transform, false);
                var dotImg = dotGo.AddComponent<Image>();
                dotImg.sprite = _knobSprite;
                dotImg.color = new Color32(170, 160, 148, 255);
                dotImg.raycastTarget = false;
                var dRt = dotImg.rectTransform;
                dRt.anchorMin = dRt.anchorMax = dRt.pivot = new Vector2(0f, 0.5f);
                dRt.anchoredPosition = new Vector2(12f, 0f);
                dRt.sizeDelta = new Vector2(13f, 13f);

                var nameTxt = CreateIndieText(rowGo.transform, "TeammateName", "", 15, IndieCream,
                    new Vector2(32f, 0f), new Vector2(174f, 30f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true);
                nameTxt.supportRichText = false;
                FitLabelWithinCell(nameTxt, 12);

                var badgeGo = CreateBox(rowGo.transform, "StatusBadge", new Vector2(-8f, 0f), new Vector2(176f, 28f),
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Color32(26, 74, 42, 232));
                var badgeBg = badgeGo.GetComponent<Image>();
                badgeBg.raycastTarget = false;
                var bOut = badgeGo.AddComponent<Outline>();
                bOut.effectColor = IndieInk;
                bOut.effectDistance = new Vector2(1.4f, -1.4f);

                var badgeTxt = CreateIndieText(badgeGo.transform, "StatusLbl", "", 12, IndieEmerald,
                    Vector2.zero, new Vector2(168f, 24f), TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
                badgeTxt.resizeTextForBestFit = true;
                badgeTxt.resizeTextMinSize = 10;
                badgeTxt.resizeTextMaxSize = 12;

                _hudTeammateRows[i] = rowGo;
                _hudTeammateDots[i] = dotImg;
                _hudTeammateNames[i] = nameTxt;
                _hudTeammateBadgeBgs[i] = badgeBg;
                _hudTeammateBadgeTexts[i] = badgeTxt;
                rowGo.SetActive(false);
            }

            rootGo.SetActive(false);
        }

        private void BuildDownedBanner(Transform parent)
        {
            var mid = new Vector2(0.5f, 0.5f);
            _hudDownedBannerObj = CreateBox(parent, "HudDownedBanner", new Vector2(0f, 242f), new Vector2(880f, 78f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Color32(146, 18, 28, 248));
            _hudDownedBannerObj.GetComponent<Image>().raycastTarget = false;
            _hudDownedBannerOutline = _hudDownedBannerObj.AddComponent<Outline>();
            _hudDownedBannerOutline.effectColor = IndieAmber;
            _hudDownedBannerOutline.effectDistance = new Vector2(3f, -3f);

            var mainLbl = CreateIndieText(_hudDownedBannerObj.transform, "DownedTitle",
                LocalizationDB.T(
                    "ТЫ УПАЛ! ЖДИ НАПАРНИКА ([E] ПОДНЯТЬ / [R] НЕСТИ)",
                    "YOU'RE DOWN! WAIT FOR TEAMMATE ([E] REVIVE / [R] CARRY)",
                    "你倒地了！等待队友救援（[E] 扶起 / [R] 扛走）"),
                21, IndieWhite, new Vector2(0f, -8f), new Vector2(846f, 36f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), heavy: true);
            mainLbl.resizeTextForBestFit = true;
            mainLbl.resizeTextMinSize = 16;
            mainLbl.resizeTextMaxSize = 21;

            _hudDownedTimerText = CreateIndieText(_hudDownedBannerObj.transform, "DownedTimer",
                "", 18, new Color32(255, 207, 102, 255), new Vector2(0f, 6f), new Vector2(820f, 26f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), heavy: true);
            _hudDownedTimerText.font = GetLocalizedReadoutFont();

            _hudDownedBannerObj.SetActive(false);
        }

        private void UpdateCoopHudStrip()
        {
            if (_hudCoopStripRoot == null) return;
            var coop = LanCoopSession.Instance;
            bool showCoop = coop != null && coop.IsCoopActive;
            _hudCoopStripRoot.SetActive(showCoop);
            if (!showCoop) return;

            if (_hudCoopStripRect != null)
            {
                bool metersVisible = _hudMetersPill != null && _hudMetersPill.activeSelf;
                _hudCoopStripRect.anchoredPosition = new Vector2(24f, metersVisible ? -206f : -148f);
            }

            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8.5f);

            // Local Voice status pill
            var voice = SteamProximityVoice.Instance;
            bool muted = voice != null && voice.IsMuted;
            bool speaking = voice != null && !muted && voice.IsLocalSpeaking;

            if (_hudVoiceDot != null)
            {
                if (muted) _hudVoiceDot.color = new Color32(236, 56, 64, 255);
                else if (speaking) _hudVoiceDot.color = new Color(0.42f, 1f, 0.62f, pulse);
                else _hudVoiceDot.color = new Color32(214, 198, 168, 210);
                _hudVoiceDot.rectTransform.localScale = speaking ? Vector3.one * (1f + 0.25f * pulse) : Vector3.one;
            }
            if (_hudVoiceStatusText != null)
            {
                if (muted)
                {
                    _hudVoiceStatusText.text = LocalizationDB.T("[V] МУТ", "[V] MUTED", "[V] 已静音");
                    _hudVoiceStatusText.color = new Color32(255, 118, 118, 255);
                }
                else if (speaking)
                {
                    _hudVoiceStatusText.text = LocalizationDB.T("ГОВОРЮ...", "SPEAKING...", "正在说话...");
                    _hudVoiceStatusText.color = IndieEmerald;
                }
                else
                {
                    _hudVoiceStatusText.text = LocalizationDB.T("[V] МИКРОФОН", "[V] MIC", "[V] 麦克风");
                    _hudVoiceStatusText.color = IndieCream;
                }
            }
            if (_hudVoiceTransportText != null)
            {
                bool steamActive = SteamCoopTransport.Instance != null && SteamCoopTransport.Instance.InSteamLobby;
                _hudVoiceTransportText.text = steamActive ? "STEAM P2P" : "LAN / IP";
                _hudVoiceTransportText.color = steamActive ? IndieEmerald : IndieAmber;
            }

            // Up to 2 remote teammates
            var roster = coop.GetLobbyRoster();
            int slotIdx = 0;
            if (roster != null)
            {
                for (int i = 0; i < roster.Count && slotIdx < 2; i++)
                {
                    var m = roster[i];
                    if (m.IsLocal) continue;

                    var row = _hudTeammateRows[slotIdx];
                    if (row != null) row.SetActive(true);

                    if (_hudTeammateNames[slotIdx] != null)
                    {
                        string display = string.IsNullOrWhiteSpace(m.DisplayName) ? $"#{m.PlayerId}" : m.DisplayName;
                        _hudTeammateNames[slotIdx].text = m.IsHost ? display + LocalizationDB.T(" (хост)", " (host)", "（房主）") : display;
                    }

                    if (_hudTeammateDots[slotIdx] != null)
                    {
                        if (m.IsDowned)
                        {
                            _hudTeammateDots[slotIdx].color = new Color(1f, 0.22f, 0.26f, pulse);
                            _hudTeammateDots[slotIdx].rectTransform.localScale = Vector3.one * (1f + 0.25f * pulse);
                        }
                        else if (m.IsSpeaking)
                        {
                            _hudTeammateDots[slotIdx].color = new Color(0.42f, 1f, 0.62f, pulse);
                            _hudTeammateDots[slotIdx].rectTransform.localScale = Vector3.one * (1f + 0.25f * pulse);
                        }
                        else
                        {
                            _hudTeammateDots[slotIdx].color = new Color32(170, 160, 148, 255);
                            _hudTeammateDots[slotIdx].rectTransform.localScale = Vector3.one;
                        }
                    }

                    if (_hudTeammateBadgeBgs[slotIdx] != null && _hudTeammateBadgeTexts[slotIdx] != null)
                    {
                        if (m.IsDowned)
                        {
                            byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(158f, 228f, pulse));
                            _hudTeammateBadgeBgs[slotIdx].color = new Color32(r, 24, 34, 248);
                            _hudTeammateBadgeTexts[slotIdx].text = LocalizationDB.T("УПАЛ! [E] ПОДНЯТЬ", "DOWN! [E] REVIVE", "倒地！[E] 扶起");
                            _hudTeammateBadgeTexts[slotIdx].color = IndieWhite;
                        }
                        else if (m.IsSpeaking)
                        {
                            _hudTeammateBadgeBgs[slotIdx].color = new Color32(22, 92, 46, 236);
                            _hudTeammateBadgeTexts[slotIdx].text = LocalizationDB.T("ГОВОРИТ...", "TALKING...", "正在说话...");
                            _hudTeammateBadgeTexts[slotIdx].color = IndieEmerald;
                        }
                        else
                        {
                            _hudTeammateBadgeBgs[slotIdx].color = new Color32(36, 32, 30, 210);
                            _hudTeammateBadgeTexts[slotIdx].text = LocalizationDB.T("В СТРОЮ", "ACTIVE", "在线");
                            _hudTeammateBadgeTexts[slotIdx].color = IndieCream;
                        }
                    }

                    slotIdx++;
                }
            }

            for (int k = slotIdx; k < 2; k++)
            {
                if (_hudTeammateRows[k] != null) _hudTeammateRows[k].SetActive(false);
            }
        }

        private void UpdateDownedBanner(PlayerFPSController player)
        {
            if (_hudDownedBannerObj == null) return;
            bool downed = player != null && player.IsDowned;
            _hudDownedBannerObj.SetActive(downed);
            if (!downed) return;

            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 7.5f);
            if (_hudDownedBannerOutline != null)
            {
                _hudDownedBannerOutline.effectColor = Color.Lerp(IndieAmber, Color.white, pulse * 0.45f);
            }
            if (_hudDownedTimerText != null)
            {
                float rem = Mathf.Max(0f, player.DownedBleedoutTimer);
                _hudDownedTimerText.text = LocalizationDB.FormatT(
                    "ДО МЕДПУНКТА HR: {0:0.0} С",
                    "TIME UNTIL HR MEDICAL: {0:0.0}s",
                    rem);
            }
        }

        private void UpdateInteractionPrompt(string rawPrompt)
        {
            if (RefreshHudMessageViewport() && _hudBannerObj.activeSelf) FitHudBanner();
            if (string.IsNullOrWhiteSpace(rawPrompt))
            {
                _hudPromptRow.gameObject.SetActive(false);
                return;
            }

            _hudPromptRow.gameObject.SetActive(true);
            if (rawPrompt == _hudPromptRawText) return;
            _hudPromptRawText = rawPrompt;

            string body = rawPrompt.Trim();
            string key = string.Empty;
            int close = body.IndexOf(']');
            if (body[0] == '[' && close > 1 && close <= 8)
            {
                key = body.Substring(1, close - 1).Trim();
                if (key.Length > 0) body = body.Substring(close + 1).TrimStart();
            }

            const float padding = 14f;
            _hudPromptKeycap.gameObject.SetActive(key.Length > 0);
            _hudPromptKeycapText.text = key;
            float keyWidth = key.Length == 0 ? 0f : Mathf.Max(32f, Mathf.Ceil(_hudPromptKeycapText.preferredWidth) + 12f);
            _hudPromptKeycap.sizeDelta = new Vector2(keyWidth, 30f);
            _hudPromptKeycap.anchoredPosition = new Vector2(padding, 0f);

            _hudPromptText.text = body;
            float gap = key.Length > 0 && body.Length > 0 ? 10f : 0f;
            float chromeWidth = padding * 2f + keyWidth + gap;
            _hudPromptText.rectTransform.anchoredPosition = new Vector2(padding + keyWidth + gap, 0f);
            float rowWidthLimit = Mathf.Min(820f, _hudMessageViewport.x - 32f);
            var size = FitHudMessage(_hudPromptText, 0f, rowWidthLimit - chromeWidth, 12f);
            _hudPromptRow.sizeDelta = new Vector2(chromeWidth + size.x, Mathf.Max(44f, size.y + 12f));
        }

        private bool RefreshHudMessageViewport()
        {
            var viewport = ((RectTransform)_hudPromptRow.parent).rect.size;
            if (_hudMessageViewport == viewport && Mathf.Approximately(_hudMessageScale, _canvas.scaleFactor)) return false;
            _hudMessageViewport = viewport;
            _hudMessageScale = _canvas.scaleFactor;
            _hudPromptRawText = null;
            return true;
        }

        private Vector2 FitHudMessage(Text label, float minWidth, float maxWidth, float verticalPadding)
        {
            // Both messages may be visible together above the hotbar and below the downed notice.
            float noticeHeight = ((RectTransform)_hudDownedBannerObj.transform).rect.height;
            float maxRowHeight = (_hudMessageViewport.y - HudPromptBottom - HudMessageGap - HudDownedGap - noticeHeight - 16f) * 0.5f;
            float maxHeight = Mathf.Max(32f, maxRowHeight - verticalPadding);
            float scale = Mathf.Max(0.01f, _hudMessageScale);
            var rect = label.rectTransform;
            label.resizeTextForBestFit = false;
            maxWidth = Mathf.Max(1f, maxWidth);
            float width = Mathf.Clamp(Mathf.Ceil(label.preferredWidth * scale) / scale, Mathf.Min(minWidth, maxWidth), maxWidth);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            float height = Mathf.Ceil(label.preferredHeight * scale) / scale;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Clamp(height, 28f, maxHeight));
            if (height > maxHeight) FitLabelWithinCell(label, 16);
            return rect.rect.size;
        }

        private void FitHudBanner()
        {
            const float padX = 28f;
            const float padY = 12f;
            float maxWidth = Mathf.Min(884f, _hudMessageViewport.x - 32f - padX * 2f);
            var size = FitHudMessage(_hudBannerText, 200f, maxWidth, padY * 2f);
            _hudBannerRect.sizeDelta = size + new Vector2(padX * 2f, padY * 2f);
        }

        private void AlignHudPromptAndDownedBanner()
        {
            float top = _hudBannerObj.activeSelf ? _hudBannerRect.anchoredPosition.y + _hudBannerRect.rect.height : 0f;
            if (_hudPromptRow.gameObject.activeSelf)
            {
                float bottom = Mathf.Max(HudPromptBottom, top + HudMessageGap);
                _hudPromptRow.anchoredPosition = new Vector2(0f, bottom);
                top = bottom + _hudPromptRow.rect.height;
            }
            if (_hudDownedBannerObj.activeSelf)
            {
                var downedRect = (RectTransform)_hudDownedBannerObj.transform;
                downedRect.anchoredPosition = new Vector2(0f, Mathf.Max(242f, top + HudDownedGap));
            }
        }

        private void LateUpdate()
        {
            // Damage and phase callouts can arrive after this HUD's Update.
            // Sample the bar only once, after all gameplay Updates, before canvas rendering.
            var game = GameStateManager.Instance;
            if (!game) return;
            if (TicketSeventeen.Enabled) DispatchInput(game);
            if (!PointToReports(game))
            {
                if (_evidenceDesk) ReadEvidence(game);
                if (_agendaDesk) ReadAgenda(game);
                if (_batchDesk) ReadBatch(game);
            }
            if (game.CurrentScreen != GameScreen.Playing) return;
            UpdateBossBar();
            // Always sample department prices AFTER Player.Update has processed
            // E against the previous frame, regardless of component order.
            if (game.CurrentFloor is 2 or 3 && PlayerFPSController.Instance)
                RefreshHudMessages(PlayerFPSController.Instance.CurrentPromptText);
        }

        private VibeCoderNPC _seenGuru;
        private float _guruVisibleUntil;

        private VibeCoderNPC ActiveWingEncounter(GameStateManager game, PlayerFPSController player)
        {
            if (!game || game.CurrentFloor != 1 || !player || !player.PlayerCamera ||
                (ElevatorBossController.Instance?.IsActive ?? false)) return null;
            var director = FloorThreatDirector.Instance;
            var guru = director ? director.Guru : null;
            if (!guru || !guru.isActiveAndEnabled || guru.State != CoderAIState.Combat || guru.Health <= 0f) return null;
            Vector3 feet = player.transform.position;
            float distanceSq = (guru.transform.position - feet).sqrMagnitude;
            // Keep the bar in a close encounter on either side of the arch, not back at HR.
            bool remembered = guru == _seenGuru && Time.time < _guruVisibleUntil;
            if (distanceSq > (remembered ? 225f : 100f) || (feet.x > -9.6f && distanceSq > 4f)) return null;
            // Keep refreshing while visible. A clock checked only on expiry flickers
            // when the next sample happens to land behind a column.
            var target = guru.transform.position + Vector3.up * 1.48f;
            var view = player.PlayerCamera.WorldToViewportPoint(target);
            bool inFrame = view.z > 0 && view.x is >= 0f and <= 1f && view.y is >= 0f and <= 1f;
            var eye = player.PlayerCamera.transform.position;
            // Looking back at the exit doesn't end an encounter. Only a physical
            // obstruction or leaving range should relinquish an acquired target.
            if ((!remembered && !inFrame && distanceSq > 4f) ||
                (player.WorldRay(new Ray(eye, target - eye), Vector3.Distance(eye, target), out var hit, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(guru.transform))) return remembered ? guru : null;
            _seenGuru = guru;
            _guruVisibleUntil = Time.time + 1.25f;
            return guru;
        }

        // The panel remains an in-world interaction. This strip compares
        // outcomes; it never pauses combat, captures input or chooses an act.
        private GameObject _liftDecision;
        private Text _liftWindow, _liftRoute, _agentPremium, _cashAtRisk;
        private int _quotedCash, _quotedSeconds, _quotedLoss;
        private bool _quotedInside, _quotedCap;
        private string _quotedLocale;
        private float _nextRiskQuote;

        private void CreateLiftDecision()
        {
            var top = new Vector2(0f, 1f);
            _liftDecision = CreateBox(_bossBarRoot.transform, "LiftDecision", new Vector2(0, -68),
                new Vector2(820, 68), top, top, top, new Color32(16, 13, 14, 224));
            _liftDecision.GetComponent<Image>().raycastTarget = false;
            var mint = new Color32(123, 236, 206, 255);
            var gold = new Color32(255, 202, 105, 255);
            Text Column(string id, int x, int y, Color colour, int size) =>
                CreateText(_liftDecision.transform, id, "", size, colour, new Vector2(x, -y),
                    new Vector2(382, 30), TextAnchor.MiddleLeft, false);

            _liftWindow = Column("LiftExit", 16, 2, mint, 21);
            _liftRoute = Column("LiftPanel", 16, 33, ColIvory, 18);
            _agentPremium = Column("StopAgent", 426, 2, gold, 21);
            _cashAtRisk = Column("CashAtRisk", 426, 33, ColIvory, 18);
            var divider = CreateBox(_liftDecision.transform, "Divider", new Vector2(410, -10),
                new Vector2(1, 48), top, top, top, new Color32(255, 243, 217, 72));
            divider.GetComponent<Image>().raycastTarget = false;
            _liftDecision.SetActive(false);
        }

        private void ShowLiftDecision(ElevatorBossController encounter)
        {
            if (!encounter)
            {
                if (_liftDecision && _liftDecision.activeSelf) _liftDecision.SetActive(false);
                return;
            }
            if (!_liftDecision) CreateLiftDecision();
            var game = GameStateManager.Instance;
            bool inside = InteractableStation.InsideNorthCabin(PlayerFPSController.Instance.transform.position);
            int seconds = encounter.AtEscapeThreshold ? 0 : Mathf.Max(1, Mathf.CeilToInt(encounter.TimedAccess));
            string language = LocalizationDB.CurrentLanguage;
            bool first = !_liftDecision.activeSelf;
            if (first || game.Cash != _quotedCash || Time.unscaledTime >= _nextRiskQuote)
            {
                _nextRiskQuote = Time.unscaledTime + .5f;
                int loss = game.KnockoutQuote();
                bool capped = game.LiftPayoutCapped;
                if (loss != _quotedLoss || capped != _quotedCap) first = true;
                _quotedCap = capped;
                _quotedLoss = loss;
            }
            if (!first && _quotedCash == game.Cash && _quotedInside == inside &&
                _quotedSeconds == seconds && _quotedLocale == language) return;
            _quotedCash = game.Cash;
            _quotedInside = inside;
            _quotedSeconds = seconds;
            _quotedLocale = language;
            _liftDecision.SetActive(true);
            _liftWindow.text = seconds > 0
                ? LocalizationDB.T($"Лифт: {seconds} с. Унести ${game.Cash}", $"Lift: {seconds}s. Keep ${game.Cash}", $"电梯还剩 {seconds} 秒：带走 ${game.Cash}")
                : LocalizationDB.T($"Уехать с ${game.Cash}", $"Leave with ${game.Cash}", $"带走 ${game.Cash}");
            _liftRoute.text = inside
                ? LocalizationDB.T("Пульт у дверей", "Panel by the doors", "使用门旁的面板")
                : LocalizationDB.T("Лифт открыт. Пульт внутри справа.", "Lift open. Panel inside on the right.", "电梯已开，面板在里面右侧。");
            int bonus = GameStateManager.AgentStopPremium;
            _agentPremium.text = _quotedCap
                ? LocalizationDB.T("Премия: лимит кассы", "Bonus: wallet limit", "奖金受钱包限额限制")
                : LocalizationDB.T($"За победу ещё ${bonus}", $"Win: ${bonus} extra", $"击败特工额外获得 ${bonus}");
            _cashAtRisk.text = _quotedLoss > 0
                ? LocalizationDB.T($"Нокаут: минус ${_quotedLoss}", $"Knockout costs ${_quotedLoss}", $"倒下会损失 ${_quotedLoss}")
                : LocalizationDB.T("При нокауте касса цела", "No cash lost on knockout", "倒下不会损失现金");
        }

        private void UpdateBossBar()
        {
            if (_bossBarGroup == null) return;
            var campaign = GameStateManager.Instance != null && GameStateManager.Instance.CurrentFloor > 1 ? CampaignHud.Source : null;
            var boss = campaign == null ? ElevatorBossController.Instance : null;
            var guru = ActiveWingEncounter(GameStateManager.Instance, PlayerFPSController.Instance);
            if (campaign == null && !boss && !guru) { _bossBarGroup.alpha = 0f; return; }
            object source = (object)campaign ?? (object)guru ?? boss;
            float hp = campaign != null ? campaign.BossHp : guru ? guru.Health : boss.Hp;
            float maxHp = Mathf.Max(1f, campaign != null ? campaign.BossMaxHp : guru ? guru.MaxHealth : boss.MaxHp);
            float curHp = Mathf.Clamp(hp, 0f, maxHp);
            float fade = campaign != null || guru
                ? Mathf.MoveTowards(_bossBarGroup.alpha, guru || campaign.BossActive ? 1f : 0f, GameStateManager.UnscaledStep * 5f)
                : boss.HudOpacity;
            if (!ReferenceEquals(source, _lastBossHudSource))
            { _bossGhostHp = curHp; _bossLastHp = curHp; _bossGhostHold = 0f; _lastBossHudSource = source; }
            _bossBarGroup.alpha = fade;
            if (_bossTitleText)
            {
                _bossTitleText.text = campaign != null ? campaign.BossTitle : guru
                    ? LocalizationDB.T("ГУРУ ТАБСОРА", "TABSOR GURU", "Tabsor 大师")
                    : LocalizationDB.T("ИИ-АГЕНТ v0.1", "AI AGENT v0.1");
            }
            if (_campaignBossHint == null && _bossBarRoot != null)
            {
                var centerTop = new Vector2(.5f, 1f);
                _localHintShade = CreateBox(_bossBarRoot.transform, "LobbyHintBacking", new Vector2(0, -66f),
                    new Vector2(820f, 32f), centerTop, centerTop, centerTop, new Color32(16, 13, 14, 220)).GetComponent<RectTransform>();
                _localHintShade.GetComponent<Image>().raycastTarget = false;
                _campaignBossHint = CreateText(_bossBarRoot.transform, "CampaignBossHint", "", 18, ColIvory,
                    new Vector2(0f, -69f), new Vector2(820f, 48f), TextAnchor.UpperCenter, false);
                _campaignBossHint.horizontalOverflow = HorizontalWrapMode.Wrap;
                _campaignBossHint.verticalOverflow = VerticalWrapMode.Truncate;
                _campaignBossHint.resizeTextForBestFit = true;
                _campaignBossHint.resizeTextMinSize = 15;
                _campaignBossHint.resizeTextMaxSize = 18;
                AddTextKeyline(_campaignBossHint, IndieInk);
            }
            if (_campaignBossHint)
            {
                string hint = campaign?.BossHint ?? string.Empty;
                if (guru && !GameStateManager.Instance.HasElevatorKeycard)
                    hint = LocalizationDB.T("Чип Гуру вдвое снизит цену пропуска.", "The Guru’s chip halves the pass price.", "大师的芯片能让通行证价格减半。");
                else if (boss && boss.ShowWaterHint)
                    hint = boss.CoolerTipped
                        ? LocalizationDB.T("Замани Агента в воду. Лифт на время разблокируется.",
                            "Lure the Agent into the water to unlock the lift briefly.", "把特工引到水洼里，电梯就会短暂解锁。")
                        : LocalizationDB.T("Опрокинь кулер слева [E]. Замани Агента в воду.",
                            "Tip the cooler on the left [E]. Lure the Agent into the water.",
                            "按 [E] 推倒左侧饮水机，把特工引到水洼里。");
                bool decision = boss && !guru && boss.ShowCabinEscapeCue;
                ShowLiftDecision(decision ? boss : null);
                _campaignBossHint.text = hint;
                bool visibleHint = fade > .01f && !string.IsNullOrEmpty(hint);
                _campaignBossHint.gameObject.SetActive(visibleHint);
                bool localHint = visibleHint && campaign == null;
                _localHintShade.gameObject.SetActive(localHint);
                if (localHint)
                    _localHintShade.sizeDelta = new Vector2(Mathf.Min(844f, _campaignBossHint.preferredWidth + 32f),
                        Mathf.Clamp(_campaignBossHint.preferredHeight + 8f, 32f, 56f));
            }
            if (fade <= .01f) { _bossGhostHp = curHp; _bossLastHp = curHp; return; }
            float dt = Time.deltaTime;
            if (curHp < _bossLastHp - .1f) _bossGhostHold = .28f;
            _bossLastHp = curHp;
            if (_bossGhostHold > 0f) _bossGhostHold -= dt;
            else if (_bossGhostHp > curHp) _bossGhostHp = Mathf.MoveTowards(_bossGhostHp, curHp, maxHp * .35f * dt);
            else _bossGhostHp = curHp;
            const float fullW = 820f;
            _bossHpFill.sizeDelta = new Vector2(fullW * curHp / maxHp, 10f);
            _bossHpGhost.sizeDelta = new Vector2(fullW * Mathf.Clamp01(_bossGhostHp / maxHp), 10f);
            float shield = campaign != null ? campaign.BossShield : guru ? 0f : boss.ShieldHp;
            float maxShield = campaign != null ? campaign.BossMaxShield : ElevatorBossController.ShieldCapacity;
            bool showShield = shield > .1f && (campaign != null || boss.State != ElevatorBossState.Dying);
            _bossShieldRow.SetActive(showShield);
            if (showShield) _bossShieldFill.sizeDelta = new Vector2(fullW * Mathf.Clamp01(shield / Mathf.Max(1f, maxShield)), 4f);
            if (campaign != null) _bossWhisperText.text = campaign.BossPhaseText;
            else if (guru) _bossWhisperText.text = string.Empty;
            else if (boss.State == ElevatorBossState.Dying) _bossWhisperText.text = LocalizationDB.T("КРИТИЧЕСКИЙ ПЕРЕГРЕВ", "CORE MELTDOWN");
            else if (boss.State == ElevatorBossState.StunnedWallCrash) _bossWhisperText.text = showShield
                ? LocalizationDB.T("АГЕНТ ОГЛУШЁН", "AGENT STUNNED", "特工已眩晕")
                : LocalizationDB.T("ЯДРО ОТКРЫТО", "CORE EXPOSED", "核心已暴露");
            else _bossWhisperText.text = showShield ? LocalizationDB.T("ЭНЕРГОЩИТ", "ENERGY SHIELD") : string.Empty;
            if (_bossWhisperPill) _bossWhisperPill.SetActive(!string.IsNullOrEmpty(_bossWhisperText.text));
        }

        // ============================================================
        // 5. 2026 INDIE CHARACTER WARDROBE + WEAPON SKINS COLLECTION
        // ============================================================
        private static readonly WeaponType[] WardrobeSkinWeapons =
        {
            WeaponType.Belt,
            WeaponType.CaptureNet,
            WeaponType.SolderingIron,
            WeaponType.MicroUzi,
            WeaponType.SawedOff
        };

        // Share the existing rounded alpha mask. Keep input on the button,
        // never on the selection mat behind it.
        private static void FinishChip(Image image, bool interactive)
        {
            HotbarDockVisuals.Style(image);
            image.raycastTarget = interactive;
            image.pixelsPerUnitMultiplier = interactive ? 1.3f : 1f;
            var edge = image.gameObject.AddComponent<Outline>();
            edge.effectColor = IndieInk;
            edge.effectDistance = new Vector2(1.7f, -1.7f);
        }

        private void BuildWardrobeScreen()
        {
            var root = CreateFullScreenPanel("Screen_Wardrobe", Color.clear);
            _panels[GameScreen.Wardrobe] = root;

            // Right-half folder holder (leaves left half completely clear for the 3D Hero turntable!)
            var rightCenter = new Vector2(1f, 0.5f);
            var holder = CreateBox(root.transform, "WardrobeFolderHolder", new Vector2(-42f, 0f), new Vector2(716f, 896f),
                rightCenter, rightCenter, rightCenter, Color.clear);
            holder.GetComponent<Image>().raycastTarget = false;

            // Main 2026 Indie Cardstock Board (indie_panel_cream.png, thick #14110F ink border)
            var board = CreateIndieSliced(holder.transform, "WardrobeCardBoard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                new Vector2(0f, -46f), new Vector2(716f, 850f), Vector2.up, Vector2.up, Vector2.up);
            AddIndieTapeStrip(board.transform, "WardrobeTapeTR", new Vector2(-34f, -12f), new Vector2(1f, 1f), -22f, 126f);
            AddIndieTapeStrip(board.transform, "WardrobeTapeBL", new Vector2(36f, 16f), Vector2.zero, 20f, 118f);

            // Top Manila Folder Tabs: 1. LOOK | 2. WEAPON SKINS
            var tabStrip = CreateBox(holder.transform, "WardrobeTabsStrip", new Vector2(26f, 0f), new Vector2(664f, 74f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            tabStrip.GetComponent<Image>().raycastTarget = false;

            string[] tabTitles =
            {
                LocalizationDB.T("1. ВНЕШНОСТЬ", "1. LOOK", "1. 外观"),
                LocalizationDB.T("2. СКИНЫ ОРУЖИЯ", "2. WEAPON SKINS", "2. 武器皮肤")
            };
            float[] tabWidths = { 268f, 344f };
            float tx = 0f;
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var tabGo = CreateIndieSliced(tabStrip.transform, $"WardrobeTab_{i}", "indie_tab_inactive.png", new Vector4(26, 18, 26, 26),
                    new Vector2(tx, -4f), new Vector2(tabWidths[i], 53f), Vector2.up, Vector2.up, Vector2.up);
                var btn = tabGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.5f, 1.05f);
                    SelectWardrobeTab(idx);
                });
                var lbl = CreateIndieText(tabGo.transform, "TabLbl", tabTitles[i], 19, IndieInk,
                    Vector2.zero, new Vector2(tabWidths[i] - 32f, 36f), TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

                _wardrobeTabBgs[i] = tabGo.GetComponent<Image>();
                _wardrobeTabRects[i] = tabGo.GetComponent<RectTransform>();
                _wardrobeTabLabels[i] = lbl;
                tx += tabWidths[i] + 10f;
            }

            CreateIndieText(board.transform, "WTitle",
                LocalizationDB.T("АТЕЛЬЕ ПЕРСОНАЖА", "CHARACTER ATELIER", "角色衣橱"),
                30, IndieInk, new Vector2(34f, -26f), new Vector2(640f, 40f), TextAnchor.MiddleLeft, heavy: true);
            CreateIndieText(board.transform, "WHint",
                LocalizationDB.T("Крути мышью слева или клавишами A / D", "Drag on left or press A / D to rotate", "左侧拖动鼠标或按 A / D 旋转角色"),
                15, IndieMuted, new Vector2(34f, -68f), new Vector2(640f, 24f), TextAnchor.MiddleLeft, heavy: false);

            // ---- PAGE 0: LOOK (Skin, Blazer, Eyewear, Hat) ----
            var pageLook = CreateBox(board.transform, "Page_Look", new Vector2(32f, -102f), new Vector2(652f, 640f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pageLook.GetComponent<Image>().raycastTarget = false;
            _wardrobeTabPages[0] = pageLook;

            var skinCard = CreateIndieSliced(pageLook.transform, "SkinKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, 0f), new Vector2(646f, 126f), Vector2.up, Vector2.up, Vector2.up);
            skinCard.GetComponent<Image>().raycastTarget = false;
            _wardrobeSkinHeader = CreateIndieText(skinCard.transform, "SkinLbl",
                LocalizationDB.T("Тон кожи", "Skin Tone", "肤色"),
                18, IndieInk, new Vector2(20f, -14f), new Vector2(604f, 28f), TextAnchor.MiddleLeft, heavy: true);

            for (int i = 0; i < GameAppearance.SkinCount; i++)
            {
                int idx = i;
                Vector2 pos = new Vector2(20f + i * 102f, -50f);
                var ring = CreateBox(skinCard.transform, $"SkinRing_{i}", pos + new Vector2(-4f, 4f), new Vector2(96f, 64f),
                    Vector2.up, Vector2.up, Vector2.up, IndieAmber);
                var ringImg = ring.GetComponent<Image>();
                FinishChip(ringImg, false);
                _wardrobeSkinRings[i] = ringImg;

                var b = CreateButton(skinCard.transform, $"Skin_{i}", "", pos, new Vector2(88f, 56f),
                    GameAppearance.Skins[i].Swatch, IndieInk, () =>
                    {
                        StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.45f, 1.05f);
                        GameAppearance.Current.SkinIndex = idx;
                        GameAppearance.NotifyChanged();
                        RefreshWardrobeUI();
                    });
                FinishChip(b.GetComponent<Image>(), true);
            }

            var blazerCard = CreateIndieSliced(pageLook.transform, "BlazerKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -138f), new Vector2(646f, 202f), Vector2.up, Vector2.up, Vector2.up);
            blazerCard.GetComponent<Image>().raycastTarget = false;
            _wardrobeOutfitHeader = CreateIndieText(blazerCard.transform, "BlazerLbl",
                LocalizationDB.T("Пиджак 90-х", "90s Blazer", "90年代西装"),
                18, IndieInk, new Vector2(20f, -14f), new Vector2(604f, 28f), TextAnchor.MiddleLeft, heavy: true);

            for (int i = 0; i < GameAppearance.OutfitCount; i++)
            {
                int idx = i;
                int row = i / 4;
                int col = i % 4;
                Vector2 pos = new Vector2(20f + col * 154f, -50f - row * 70f);

                var ring = CreateBox(blazerCard.transform, $"OutfitRing_{i}", pos + new Vector2(-4f, 4f), new Vector2(148f, 64f),
                    Vector2.up, Vector2.up, Vector2.up, IndieAmber);
                var ringImg = ring.GetComponent<Image>();
                FinishChip(ringImg, false);
                _wardrobeOutfitRings[i] = ringImg;

                var b = CreateButton(blazerCard.transform, $"Outfit_{i}", "", pos, new Vector2(140f, 56f),
                    GameAppearance.Outfits[i].Swatch, IndieInk, () =>
                    {
                        StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.45f, 1.05f);
                        GameAppearance.Current.OutfitIndex = idx;
                        GameAppearance.NotifyChanged();
                        RefreshWardrobeUI();
                    });
                FinishChip(b.GetComponent<Image>(), true);
            }

            // Eyes & 3D Eyewear selector inside kraft card
            var accCard = CreateIndieSliced(pageLook.transform, "AccessoriesKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -352f), new Vector2(646f, 246f), Vector2.up, Vector2.up, Vector2.up);
            accCard.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(accCard.transform, "EyesLbl",
                LocalizationDB.T("Глаза и очки", "Eyes & Eyewear", "眼睛与眼镜"),
                18, IndieInk, new Vector2(20f, -16f), new Vector2(580f, 26f), TextAnchor.MiddleLeft, heavy: true);
            CreateIndieStickerButton(accCard.transform, "EyePrev", "‹", "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(20f, -48f), new Vector2(72f, 58f), () =>
                {
                    GameAppearance.Current.EyeIndex = (GameAppearance.Current.EyeIndex + GameAppearance.EyeCount - 1) % GameAppearance.EyeCount;
                    GameAppearance.NotifyChanged();
                    RefreshWardrobeUI();
                }, fontSize: 28, align: TextAnchor.MiddleCenter);

            var eyeWell = CreateIndieSliced(accCard.transform, "EyeValBox", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                new Vector2(102f, -48f), new Vector2(442f, 58f), Vector2.up, Vector2.up, Vector2.up);
            eyeWell.GetComponent<Image>().raycastTarget = false;
            _wardrobeEyeLabel = CreateIndieText(eyeWell.transform, "EyeVal", "", 20, IndieInk,
                Vector2.zero, new Vector2(402f, 42f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

            CreateIndieStickerButton(accCard.transform, "EyeNext", "›", "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(554f, -48f), new Vector2(72f, 58f), () =>
                {
                    GameAppearance.Current.EyeIndex = (GameAppearance.Current.EyeIndex + 1) % GameAppearance.EyeCount;
                    GameAppearance.NotifyChanged();
                    RefreshWardrobeUI();
                }, fontSize: 28, align: TextAnchor.MiddleCenter);

            CreateIndieText(accCard.transform, "HatLbl",
                LocalizationDB.T("Головной убор", "Headwear", "头饰"),
                18, IndieInk, new Vector2(20f, -124f), new Vector2(580f, 26f), TextAnchor.MiddleLeft, heavy: true);
            CreateIndieStickerButton(accCard.transform, "HatPrev", "‹", "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(20f, -156f), new Vector2(72f, 58f), () =>
                {
                    GameAppearance.Current.HatIndex = (GameAppearance.Current.HatIndex + GameAppearance.HatCount - 1) % GameAppearance.HatCount;
                    GameAppearance.NotifyChanged();
                    RefreshWardrobeUI();
                }, fontSize: 28, align: TextAnchor.MiddleCenter);

            var hatWell = CreateIndieSliced(accCard.transform, "HatValBox", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                new Vector2(102f, -156f), new Vector2(442f, 58f), Vector2.up, Vector2.up, Vector2.up);
            hatWell.GetComponent<Image>().raycastTarget = false;
            _wardrobeHatLabel = CreateIndieText(hatWell.transform, "HatVal", "", 20, IndieInk,
                Vector2.zero, new Vector2(402f, 42f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

            CreateIndieStickerButton(accCard.transform, "HatNext", "›", "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(554f, -156f), new Vector2(72f, 58f), () =>
                {
                    GameAppearance.Current.HatIndex = (GameAppearance.Current.HatIndex + 1) % GameAppearance.HatCount;
                    GameAppearance.NotifyChanged();
                    RefreshWardrobeUI();
                }, fontSize: 28, align: TextAnchor.MiddleCenter);

            var bottomCenter = new Vector2(0.5f, 0f);
            var footer = CreateBox(board.transform, "WardrobeFooter", new Vector2(0f, 28f), new Vector2(652f, 64f),
                bottomCenter, bottomCenter, bottomCenter, Color.clear);
            footer.GetComponent<Image>().raycastTarget = false;
            ConfigureCenteredButtonRow(footer, 20f);
            _wardrobeRandomButton = CreateIndieStickerButton(footer.transform, "BtnRandom",
                LocalizationDB.T("R — СЛУЧАЙНЫЙ", "R — RANDOM", "R — 随机造型"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                Vector2.zero, new Vector2(310f, 64f), () =>
                {
                    GameAppearance.Current.Randomize();
                    GameAppearance.NotifyChanged();
                    RefreshWardrobeUI();
                }, fontSize: 21, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            // ---- PAGE 1: WEAPON SKINS COLLECTION ----
            var pageSkins = CreateBox(board.transform, "Page_WeaponSkins", new Vector2(32f, -102f), new Vector2(652f, 640f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pageSkins.GetComponent<Image>().raycastTarget = false;
            _wardrobeTabPages[1] = pageSkins;

            var pillsGo = CreateBox(pageSkins.transform, "WeaponSelectorPills", Vector2.zero, new Vector2(646f, 56f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pillsGo.GetComponent<Image>().raycastTarget = false;
            _wardrobeWeaponPillsRoot = pillsGo.transform;

            _wardrobeSkinsCountText = CreateIndieText(pageSkins.transform, "SkinsCount", "", 16, IndieMuted,
                new Vector2(4f, -64f), new Vector2(640f, 26f), TextAnchor.MiddleLeft, heavy: true);
            FitLabelWithinCell(_wardrobeSkinsCountText, 13);

            // Scrollable Kraft Tray for Skin Cards (exact 3 full visible rows + tactile vertical scrollbar!)
            var skinsTray = CreateIndieSliced(pageSkins.transform, "SkinsScrollTray", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -96f), new Vector2(646f, 536f), Vector2.up, Vector2.up, Vector2.up);

            var vpGo = new GameObject("Viewport");
            vpGo.transform.SetParent(skinsTray.transform, false);
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.004f);
            var vpRt = vpImg.rectTransform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(14f, 15f);
            vpRt.offsetMax = new Vector2(-30f, -15f);
            vpGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("SkinsGridContent");
            contentGo.transform.SetParent(vpGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 640f);
            _wardrobeSkinsGridRoot = contentRt;

            // Crisp tactile vertical Scrollbar on right inner edge of tray
            var sbTrack = CreateBox(skinsTray.transform, "SkinsScrollbar", new Vector2(-12f, -18f), new Vector2(10f, 500f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Color32(20, 17, 15, 72));
            var sb = sbTrack.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            var slideArea = new GameObject("SlidingArea");
            slideArea.transform.SetParent(sbTrack.transform, false);
            var saRt = slideArea.AddComponent<RectTransform>();
            StretchFull(saRt, 1f);
            var sbHandle = CreateBox(slideArea.transform, "Handle", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), IndieAmber);
            var sbHandleOut = sbHandle.AddComponent<Outline>();
            sbHandleOut.effectColor = IndieInk;
            sbHandleOut.effectDistance = new Vector2(1.2f, -1.2f);
            sb.handleRect = sbHandle.GetComponent<RectTransform>();
            sb.targetGraphic = sbHandle.GetComponent<Image>();

            var scroll = skinsTray.AddComponent<ScrollRect>();
            scroll.viewport = vpRt;
            scroll.content = contentRt;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            CreateIndieStickerButton(footer.transform, "BtnDone",
                LocalizationDB.T("ГОТОВО", "DONE", "完成"),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                Vector2.zero, new Vector2(310f, 64f), () =>
                {
                    CharacterWardrobeStage.Instance?.SaveAndClose();
                }, fontSize: 23, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            SelectWardrobeTab(_wardrobeTab);
            RefreshWardrobeUI();
            ShellTheme.ConfigurePanelFocus(root);
        }

        private void RefreshWardrobeShell()
        {
            if (!_panels.TryGetValue(GameScreen.Wardrobe, out var panel) || !panel) return;
            ShellTheme.Apply(panel, GetIndieBoldFont());
            for (int i = 0; i < _wardrobeTabBgs.Length; i++)
                if (_wardrobeTabBgs[i]) ShellTheme.SetButton(_wardrobeTabBgs[i].GetComponent<Button>(), i == _wardrobeTab);
            if (_wardrobeWeaponPillsRoot)
                for (int i = 0; i < _wardrobeWeaponPillsRoot.childCount; i++)
                {
                    var pill = _wardrobeWeaponPillsRoot.GetChild(i);
                    if (pill.gameObject.activeSelf)
                        ShellTheme.SetButton(pill.GetComponent<Button>(), pill.name == "SkinWeaponPill_" + _wardrobeSkinWeaponIdx);
                }
            foreach (var image in panel.GetComponentsInChildren<Image>(true))
                if (image.name == "EquippedBadge") image.color = new Color32(38, 89, 62, 255);
        }

        private void SelectWardrobeTab(int tabIndex)
        {
            _wardrobeTab = Mathf.Clamp(tabIndex, 0, 1);
            _wardrobeRandomButton.gameObject.SetActive(_wardrobeTab == 0);
            for (int i = 0; i < 2; i++)
            {
                bool active = i == _wardrobeTab;
                if (_wardrobeTabPages[i] != null) _wardrobeTabPages[i].SetActive(active);
                if (_wardrobeTabRects[i] != null)
                {
                    var p = _wardrobeTabRects[i].anchoredPosition;
                    var s = _wardrobeTabRects[i].sizeDelta;
                    p.y = active ? 4f : -4f;
                    s.y = active ? 65f : 53f;
                    _wardrobeTabRects[i].anchoredPosition = p;
                    _wardrobeTabRects[i].sizeDelta = s;
                    if (active) _wardrobeTabRects[i].SetAsLastSibling();
                }
                if (_wardrobeTabLabels[i] != null)
                {
                    _wardrobeTabLabels[i].rectTransform.anchoredPosition = active ? new Vector2(0f, 3f) : new Vector2(0f, 1f);
                }
            }

            if (_wardrobeTab == 1)
            {
                RebuildWardrobeWeaponSkinsUI();
            }
            else
            {
                CharacterWardrobeStage.Instance?.ShowHeroPreview();
            }
            RefreshWardrobeShell();
        }

        private sealed class WardrobeSkinCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
            ISelectHandler, IDeselectHandler
        {
            private Image _bgImage;
            private Image _frameImage;
            private Color32 _baseBg;
            private Color32 _hoverBg;
            private Color32 _baseFrame;
            private Color32 _hoverFrame;
            private WeaponType _weapon;
            private int _previewSkinId;
            private int _equippedSkinId;
            private bool _isUnlocked;
            private bool _hovered;
            private bool _focused;

            public void Configure(
                Image bgImage, Image frameImage,
                Color32 baseBg, Color32 hoverBg,
                Color32 baseFrame, Color32 hoverFrame,
                WeaponType weapon, int previewSkinId, int equippedSkinId, bool isUnlocked)
            {
                _bgImage = bgImage;
                _frameImage = frameImage;
                _baseBg = baseBg;
                _hoverBg = hoverBg;
                _baseFrame = baseFrame;
                _hoverFrame = hoverFrame;
                _weapon = weapon;
                _previewSkinId = previewSkinId;
                _equippedSkinId = equippedSkinId;
                _isUnlocked = isUnlocked;
                _bgImage.color = _frameImage.color = Color.white;
                SetTint(0f);
            }

            private void OnEnable()
            {
                if (_bgImage != null) SetTint(0f);
            }

            private void OnDisable()
            {
                _hovered = _focused = false;
            }

            private void SetTint(float duration)
            {
                bool active = _hovered || _focused;
                _bgImage.CrossFadeColor(active ? _hoverBg : _baseBg, duration, true, true);
                _frameImage.CrossFadeColor(active ? _hoverFrame : _baseFrame, duration, true, true);
            }

            public void OnSelect(BaseEventData eventData)
            {
                _focused = _isUnlocked;
                SetTint(0.12f);
            }

            public void OnDeselect(BaseEventData eventData)
            {
                _focused = false;
                SetTint(0.12f);
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                SetTint(0.12f);
                if (_isUnlocked) StudioAudioSystem.Instance?.PlaySfx("ui_hover", 0.30f, 1.08f);
                CharacterWardrobeStage.Instance?.ShowWeaponPreview(_weapon, _previewSkinId);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                SetTint(0.12f);
                CharacterWardrobeStage.Instance?.ShowWeaponPreview(_weapon, _equippedSkinId);
            }
        }

        private void RebuildWardrobeWeaponSkinsUI()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || _wardrobeWeaponPillsRoot == null || _wardrobeSkinsGridRoot == null) return;

            // Rebuilding replaces the actual Buttons. Keep navigation on the same item, not an inactive copy.
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            string selectedPill = selected && selected.transform.parent == _wardrobeWeaponPillsRoot ? selected.name : null;
            string selectedSkin = selected && selected.transform.parent == _wardrobeSkinsGridRoot ? selected.name : null;
            ClearChildren(_wardrobeWeaponPillsRoot);
            ClearChildren(_wardrobeSkinsGridRoot);

            string[] shortNames =
            {
                LocalizationDB.T("Ремень", "Belt", "皮带"),
                LocalizationDB.T("Сачок", "Net", "捕网"),
                LocalizationDB.T("Паяльник", "Iron", "烙铁"),
                LocalizationDB.T("Узи", "Uzi", "乌兹"),
                LocalizationDB.T("Обрез", "Shotgun", "霰弹")
            };

            float pillW = 122f;
            float pillGap = 9f;
            for (int i = 0; i < WardrobeSkinWeapons.Length; i++)
            {
                int idx = i;
                bool active = i == _wardrobeSkinWeaponIdx;
                var pill = CreateIndieStickerButton(_wardrobeWeaponPillsRoot, $"SkinWeaponPill_{i}", shortNames[i],
                    active ? "indie_btn_amber.png" : "indie_btn_cream.png",
                    active ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28),
                    IndieInk, new Vector2(i * (pillW + pillGap), 0f), new Vector2(pillW, 52f),
                    () =>
                    {
                        _wardrobeSkinWeaponIdx = idx;
                        RebuildWardrobeWeaponSkinsUI();
                    }, fontSize: 17, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                if (selectedPill == pill.name)
                    pill.Select();
            }

            WeaponType selectedWeapon = WardrobeSkinWeapons[Mathf.Clamp(_wardrobeSkinWeaponIdx, 0, WardrobeSkinWeapons.Length - 1)];
            int equippedSkinId = gsm.EquippedWeaponSkins[(int)selectedWeapon];
            int weaponIconRow = (int)selectedWeapon - 1;

            var unlocked = new List<int>();
            var locked = new List<int>();
            int totalSkins = GameStateManager.WeaponSkinNamesRu.Length;
            for (int s = 0; s < totalSkins; s++)
            {
                if (gsm.HasWeaponSkin(selectedWeapon, s)) unlocked.Add(s);
                else locked.Add(s);
            }

            if (_wardrobeSkinsCountText != null)
            {
                _wardrobeSkinsCountText.text = LocalizationDB.FormatT(
                    "Открыто: {0} / {1} — наведите на скин для 3D-просмотра",
                    "Unlocked: {0} / {1} — hover any skin for live 3D preview",
                    unlocked.Count, totalSkins);
            }

            // Unlocked skins first (clickable), then locked skins cleanly below for collection preview
            var ordered = new List<int>(totalSkins);
            ordered.AddRange(unlocked);
            ordered.AddRange(locked);

            // Clean symmetric 3-column grid inside 602px viewport: 7 + 3*188 + 2*12 + 7 = 602px (zero overlap, zero tilt)
            const int cols = 3;
            const float cardW = 188f;
            const float cardH = 148f;
            const float gapX = 12f;
            const float gapY = 14f;

            for (int idx = 0; idx < ordered.Count; idx++)
            {
                int skinId = ordered[idx];
                bool isUnlocked = gsm.HasWeaponSkin(selectedWeapon, skinId);
                bool isEquipped = isUnlocked && equippedSkinId == skinId;
                int row = idx / cols;
                int col = idx % cols;
                Vector2 pos = new Vector2(7f + col * (cardW + gapX), -10f - row * (cardH + gapY));

                Color32 baseBg = isEquipped
                    ? new Color32(252, 246, 230, 255)
                    : (isUnlocked ? new Color32(244, 238, 226, 255) : new Color32(214, 206, 194, 220));
                Color32 hoverBg = isEquipped
                    ? new Color32(255, 250, 238, 255)
                    : (isUnlocked ? new Color32(252, 247, 236, 255) : new Color32(226, 218, 206, 235));
                Color32 baseFrame = isEquipped
                    ? new Color32(214, 158, 42, 255)
                    : (isUnlocked ? new Color32(146, 134, 118, 155) : new Color32(132, 122, 110, 115));
                Color32 hoverFrame = isEquipped
                    ? new Color32(236, 178, 52, 255)
                    : (isUnlocked ? new Color32(214, 158, 42, 240) : new Color32(168, 154, 134, 200));

                var cardGo = CreateBox(_wardrobeSkinsGridRoot, $"SkinCard_{skinId}", pos, new Vector2(cardW, cardH),
                    Vector2.up, Vector2.up, Vector2.up, baseBg);
                var cardRt = cardGo.GetComponent<RectTransform>();
                cardRt.localRotation = Quaternion.identity;
                cardRt.localScale = Vector3.one;

                var cardBgImg = cardGo.GetComponent<Image>();
                HotbarDockVisuals.Style(cardBgImg);
                cardBgImg.raycastTarget = true;

                // Clean rounded border frame (accented for active/equipped card)
                var frameGo = CreateBox(cardGo.transform, "CardFrame", Vector2.zero, Vector2.zero,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), baseFrame);
                var frameImg = frameGo.GetComponent<Image>();
                HotbarDockVisuals.Style(frameImg, edge: true);

                if (isEquipped)
                {
                    var innerFrame = CreateBox(cardGo.transform, "CardActiveInnerFrame", Vector2.zero, new Vector2(-3f, -3f),
                        Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Color32(214, 158, 42, 180));
                    HotbarDockVisuals.Style(innerFrame.GetComponent<Image>(), edge: true);
                }

                // Centered weapon silhouette tinted cleanly with the skin palette (no flat swatch squares, no cheap rarity stripes)
                Color swatchCol = GameStateManager.WeaponSkinSwatches[skinId];
                var wIconGo = new GameObject("WeaponThumb");
                wIconGo.transform.SetParent(cardGo.transform, false);
                var wIcon = wIconGo.AddComponent<RawImage>();
                wIcon.texture = GetCachedWeaponTexture(weaponIconRow);
                wIcon.color = isUnlocked
                    ? (skinId == 0 ? Color.white : Color.Lerp(Color.white, swatchCol, 0.58f))
                    : new Color(0.68f, 0.65f, 0.60f, 0.72f);
                wIcon.raycastTarget = false;
                var wRt = wIcon.rectTransform;
                wRt.anchorMin = wRt.anchorMax = wRt.pivot = new Vector2(0.5f, 1f);
                wRt.anchoredPosition = new Vector2(0f, -8f);
                wRt.sizeDelta = new Vector2(90f, 54f);

                // Clear centered skin name
                var nameGo = new GameObject("SkinName");
                nameGo.transform.SetParent(cardGo.transform, false);
                var nameTxt = nameGo.AddComponent<Text>();
                nameTxt.font = GetIndieHeavyFont();
                nameTxt.text = LocalizationDB.Tr(GameStateManager.WeaponSkinNamesRu[skinId]);
                nameTxt.fontSize = 15;
                nameTxt.resizeTextForBestFit = true;
                nameTxt.resizeTextMinSize = 13;
                nameTxt.resizeTextMaxSize = 15;
                nameTxt.color = isUnlocked ? IndieInk : IndieMuted;
                nameTxt.alignment = TextAnchor.MiddleCenter;
                nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                nameTxt.verticalOverflow = VerticalWrapMode.Truncate;
                nameTxt.raycastTarget = false;
                var nRt = nameTxt.rectTransform;
                nRt.anchorMin = nRt.anchorMax = nRt.pivot = new Vector2(0.5f, 0f);
                nRt.anchoredPosition = new Vector2(0f, 40f);
                nRt.sizeDelta = new Vector2(cardW - 24f, 42f);

                // Clean rounded status pill: «Надето» / «Надеть» / «Открыть в 777»
                if (isEquipped)
                {
                    var badge = CreateBox(cardGo.transform, "EquippedBadge", new Vector2(0f, 9f), new Vector2(cardW - 24f, 24f),
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Color32(38, 89, 62, 255));
                    HotbarDockVisuals.Style(badge.GetComponent<Image>());
                    CreateIndieText(badge.transform, "Lbl", LocalizationDB.T("Надето", "Equipped", "已装备"),
                        13, IndieWhite, Vector2.zero, new Vector2(cardW - 44f, 20f),
                        TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
                }
                else if (isUnlocked)
                {
                    var badge = CreateBox(cardGo.transform, "EquipHint", new Vector2(0f, 9f), new Vector2(cardW - 24f, 24f),
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Color32(38, 33, 29, 238));
                    HotbarDockVisuals.Style(badge.GetComponent<Image>());
                    CreateIndieText(badge.transform, "Lbl", LocalizationDB.T("Надеть", "Equip", "装备"),
                        13, new Color32(245, 204, 110, 255), Vector2.zero, new Vector2(cardW - 44f, 20f),
                        TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
                }
                else
                {
                    var badge = CreateBox(cardGo.transform, "LockBadge", new Vector2(0f, 9f), new Vector2(cardW - 24f, 24f),
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Color32(91, 80, 70, 245));
                    HotbarDockVisuals.Style(badge.GetComponent<Image>());
                    CreateIndieText(badge.transform, "Lbl", LocalizationDB.T("Открыть в 777", "Unlock in 777", "在777解锁"),
                        12, IndieCream, Vector2.zero, new Vector2(cardW - 44f, 20f),
                        TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
                }

                var btn = cardGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.interactable = isUnlocked;
                var hover = cardGo.AddComponent<WardrobeSkinCardHover>();
                hover.Configure(cardBgImg, frameImg, baseBg, hoverBg, baseFrame, hoverFrame,
                    selectedWeapon, skinId, equippedSkinId, isUnlocked);
                if (isUnlocked)
                {
                    MenuFocusOutline.Attach(btn);
                    if (selectedSkin == cardGo.name)
                        btn.Select();
                    int capturedSkin = skinId;
                    btn.onClick.AddListener(() =>
                    {
                        gsm.EquipWeaponSkin(selectedWeapon, capturedSkin);
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.72f, 1.15f);
                        CharacterWardrobeStage.Instance?.ShowWeaponPreview(selectedWeapon, capturedSkin);
                        RebuildWardrobeWeaponSkinsUI();
                    });
                }
            }

            int totalRows = Mathf.CeilToInt(ordered.Count / (float)cols);
            float contentHeight = Mathf.Max(520f, 20f + totalRows * (cardH + gapY));
            ((RectTransform)_wardrobeSkinsGridRoot).sizeDelta = new Vector2(0f, contentHeight);
            CharacterWardrobeStage.Instance?.ShowWeaponPreview(selectedWeapon, equippedSkinId);
            RefreshWardrobeShell();
        }

        private void RefreshWardrobeUI()
        {
            var cur = GameAppearance.Current;
            if (_wardrobeSkinHeader != null)
            {
                _wardrobeSkinHeader.text = $"{LocalizationDB.T("Тон кожи", "Skin Tone", "肤色")} — {GameAppearance.Skins[cur.SkinIndex].DisplayName}";
            }
            if (_wardrobeOutfitHeader != null)
            {
                _wardrobeOutfitHeader.text = $"{LocalizationDB.T("Пиджак 90-х", "90s Blazer", "90年代西装")} — {GameAppearance.Outfits[cur.OutfitIndex].DisplayName}";
            }
            if (_wardrobeEyeLabel != null)
            {
                _wardrobeEyeLabel.text = GameAppearance.Eyes[cur.EyeIndex].DisplayName;
            }
            if (_wardrobeHatLabel != null)
            {
                _wardrobeHatLabel.text = GameAppearance.Hats[cur.HatIndex].DisplayName;
            }
            for (int i = 0; i < _wardrobeSkinRings.Length; i++)
            {
                if (_wardrobeSkinRings[i] != null) _wardrobeSkinRings[i].enabled = (i == cur.SkinIndex);
            }
            for (int i = 0; i < _wardrobeOutfitRings.Length; i++)
            {
                if (_wardrobeOutfitRings[i] != null) _wardrobeOutfitRings[i].enabled = (i == cur.OutfitIndex);
            }
            if (_wardrobeTab == 1)
            {
                RebuildWardrobeWeaponSkinsUI();
            }
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                RetireUiElement(parent.GetChild(i).gameObject);
        }

        private static void RetireUiElement(GameObject element)
        {
            if (!element) return;
            element.SetActive(false);
            // Destroy is deferred during play. Same-frame lookups must only see the replacement.
            element.transform.SetParent(null, false);
            DestroyUiObject(element);
        }

        private static void DestroyUiObject(UnityEngine.Object owned)
        {
            if (!owned) return;
            if (Application.isPlaying) Destroy(owned);
            else DestroyImmediate(owned);
        }

        // ============================================================
        // 6. COMMERCIAL VERONIKA ARSENAL SHOP BRIEFCASE
        // ============================================================
        private void BuildShopScreen()
        {
            var root = CreateFullScreenPanel("Screen_Shop", new Color32(10, 8, 9, 202));
            _panels[GameScreen.Shop] = root;

            // Clean briefcase background with ZERO cheap AddBrassOutline box around it!
            var card = CreateBox(root.transform, "ShopBriefcase", Vector2.zero, new Vector2(1880f, 1058f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.clear);
            card.GetComponent<Image>().raycastTarget = true;
            AddSubtleCardTexture(card.transform, "UI", "shop_briefcase_bg.png", 1f);

            CreateIndieText(card.transform, "ShopTitle",
                LocalizationDB.T("АРСЕНАЛ ВЕРОНИКИ", "VERONIKA'S ARSENAL", "维罗妮卡军火箱"),
                34, IndieCream, new Vector2(152f, -92f), new Vector2(680f, 46f), TextAnchor.MiddleLeft, heavy: true);

            _shopGrant = CreateIndieText(card.transform, "GrantReceipt", "",
                24, IndieAmber, new Vector2(854f, -92f), new Vector2(475f, 46f), TextAnchor.MiddleRight, heavy: true);
            _shopCashHeader = CreateIndieText(card.transform, "ShopCash", "$0",
                36, IndieEmerald, new Vector2(-218f, -92f), new Vector2(320f, 46f),
                TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), overrideFont: LocalizationDB.GetMonoFont(), heavy: true);

            var closeGo = CreateIndieSliced(card.transform, "CloseShop", "indie_btn_crimson.png", new Vector4(28, 36, 32, 28),
                new Vector2(-132f, -112f), new Vector2(62f, 62f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            CreateIndieIcon(closeGo.transform, "CloseIcon", "indie_icon_close.png", new Vector2(-2f, 2f), 24f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(() => GameStateManager.Instance?.SetScreen(GameScreen.Playing));
            closeGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(2.5f);

            var listGo = new GameObject("ShopEntriesRoot");
            listGo.transform.SetParent(card.transform, false);
            var listRt = listGo.AddComponent<RectTransform>();
            listRt.anchorMin = new Vector2(0f, 0f);
            listRt.anchorMax = new Vector2(1f, 1f);
            listRt.offsetMin = new Vector2(130f, 115f);
            listRt.offsetMax = new Vector2(-115f, -195f);
            _shopListRoot = listRt;
        }

        private int _shopTab; // 0=Weapons, 1=Upgrades, 2=Levels & Overclocks, 3=Badges/Consumables/KPI-Pact/HubDecor
        private int _shopSelection = 2;
        private int _shopProgWeaponIndex = 1; // 0..4 in GameStateManager.WeaponOrder
        private int _shopBadgeSubTab; // 0=Badges, 1=Consumables, 2=KPI-Pact, 3=HubDecor
        private RectTransform _badgeCatalog;
        private int _catalogPage = -1;
        private bool _decorReadOnly;
        private const int PaidSlotSpinCost = 100;

        private void RefreshShopIfOpen()
        {
            if (GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Shop)
                RebuildShopEntries();
        }

        private RectTransform CreateUpgradeIllustration(GameObject host, Sidegrade item)
        {
            if (StockIllustration.Supports(item)) return StockIllustration.Create(host, item);

            int weaponRow = item switch
            {
                Sidegrade.Salt => 4,
                Sidegrade.Negotiator => 4,
                Sidegrade.Tape => 2,
                Sidegrade.Drum => 3,
                Sidegrade.DirectorBelt => 1,
                Sidegrade.NetReinforced => 0,
                Sidegrade.NetPro90s => 0,
                _ => -1
            };
            var art = host.AddComponent<RawImage>();
            art.texture = weaponRow >= 0 ? GetCachedWeaponTexture(weaponRow)
                : RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "indie_icon_char.png");
            art.raycastTarget = false;
            return art.rectTransform;
        }

        private void RebuildShopEntries()
        {
            var game = GameStateManager.Instance;
            if (!game || !_shopListRoot) return;
            if (_shopTab != 3 || _shopBadgeSubTab != 3 || _decorSummary) _holidayZoom = false;
            _holidayFocus = null;
            float badgeOffset = _badgeCatalog && _shopTab == 3 && _shopBadgeSubTab == _catalogPage
                ? _badgeCatalog.anchoredPosition.y : 0f;
            _badgeCatalog = null;
            ClearChildren(_shopListRoot);

            _shopCashHeader.text = "$" + game.Cash;
            _shopGrant.text = game.CurrentShopGrant > 0
                ? string.Format(LocalizationDB.T("ГРАНТ HR  +${0}", "HR GRANT  +${0}", "人事补贴  +${0}"), game.CurrentShopGrant)
                : string.Empty;
            var paper = new Color32(246, 236, 214, 255);
            var selectedPaper = new Color32(255, 226, 152, 255);

            // Chunky Indie catalog tabs (Weapons / Upgrades / Levels & Overclocks / Badges & KPI)
            string[] tabLabels =
            {
                LocalizationDB.T("ОРУЖИЕ", "WEAPONS", "武器装备"),
                LocalizationDB.T("АПГРЕЙДЫ", "UPGRADES", "装备升级"),
                LocalizationDB.T("УР. 1–10 И OC", "LV 1–10 & OC", "1–10 级与超频"),
                LocalizationDB.T("БЕЙДЖИ И KPI", "BADGES & KPI", "徽章与 KPI")
            };
            for (int tab = 0; tab < tabLabels.Length; tab++)
            {
                int tabIndex = tab;
                bool active = tabIndex == _shopTab;
                CreateIndieStickerButton(_shopListRoot, "CatalogTab_" + tab,
                    tabLabels[tab],
                    active ? "indie_btn_amber.png" : "indie_btn_cream.png",
                    active ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28),
                    IndieInk, new Vector2(36f + tab * 236f, 52f), new Vector2(224f, 46f),
                    () => { _shopTab = tabIndex; _shopSelection = 0; RebuildShopEntries(); },
                    fontSize: 16, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            }

            if (_shopTab == 2)
            {
                BuildShopProgressionTab(game, paper, selectedPaper);
                return;
            }
            if (_shopTab == 3)
            {
                BuildShopBadgesAndConsumablesTab(game, paper, selectedPaper, badgeOffset);
                return;
            }

            bool isUpgradesTab = _shopTab == 1;
            int weapons = GameStateManager.WeaponCatalog.Length;
            int count = isUpgradesTab ? GameStateManager.UpgradeCatalog.Length : weapons + 1;
            _shopSelection = Mathf.Clamp(_shopSelection, 0, Mathf.Max(0, count - 1));

            GearDef Product(int i) => isUpgradesTab
                ? GameStateManager.UpgradeCatalog[i]
                : (i == weapons ? GameStateManager.ElevatorKeycardDef : GameStateManager.WeaponCatalog[i]);
            bool IsOwned(int i) => isUpgradesTab
                ? game.HasUpgradeAtIndex(i)
                : (i == weapons ? game.HasElevatorKeycard : game.HasWeapon(GameStateManager.WeaponOrder[i]));
            int EffectivePrice(int i) => (!isUpgradesTab && i == weapons)
                ? game.CurrentKeycardPrice
                : game.GetEffectivePrice(Product(i));
            string Art(int i) => i == weapons ? "keycard_sb_icon" : SlotArt[(int)GameStateManager.WeaponOrder[i] - 1];

            void WeaponIllustration(Transform parent, int index, Vector2 pos, Vector2 size)
            {
                var raw = new GameObject("ProductArt").AddComponent<RawImage>();
                raw.transform.SetParent(parent, false);
                raw.texture = RuntimeModelLoader.LoadTextureFromDiskOrResources(index == weapons ? "UI" : "Icons", Art(index) + ".png");
                raw.raycastTarget = false;
                raw.rectTransform.anchoredPosition = pos;
                raw.rectTransform.sizeDelta = size;
            }

            void AddPriceOrOwnedBadge(Transform cardTf, bool itemOwned, int itemPrice, bool canAfford)
            {
                Color32 badgeBg = itemOwned
                    ? new Color32(24, 124, 58, 255)
                    : (canAfford ? IndieInk : new Color32(96, 32, 32, 238));
                Color32 badgeFg = itemOwned ? IndieWhite : (canAfford ? IndieAmber : new Color32(255, 188, 178, 255));
                string badgeText = itemOwned
                    ? LocalizationDB.T("КУПЛЕНО", "OWNED", "已拥有")
                    : $"${itemPrice}";

                var badge = CreateBox(cardTf, "StatusBadge", new Vector2(-8f, -8f), new Vector2(itemOwned ? 102f : 74f, 26f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), badgeBg);
                badge.GetComponent<Image>().raycastTarget = false;
                TicketEdge.Cut(badge, IndieInk, 8f, 1.4f);

                CreateIndieText(badge.transform, "BadgeLbl", badgeText, itemOwned ? 14 : 16, badgeFg,
                    Vector2.zero, new Vector2(itemOwned ? 86f : 58f, 22f),
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
            }

            if (!isUpgradesTab)
            {
                // WEAPONS TAB: 2-column grid with visible price / КУПЛЕНО badge on EVERY card
                for (int i = 0; i < count; i++)
                {
                    int index = i;
                    var product = Product(i);
                    bool cardOwned = IsOwned(i);
                    int cardPrice = EffectivePrice(i);
                    bool isSel = i == _shopSelection;
                    var pos = new Vector2(1006f + (i % 2) * 304f, -12f - (i / 2) * 222f);

                    var cardGo = CreateBox(_shopListRoot, "CatalogItem_" + i, pos, new Vector2(288f, 208f),
                        Vector2.up, Vector2.up, Vector2.up, isSel ? selectedPaper : paper);
                    TicketEdge.Cut(cardGo, isSel ? IndieAmber : IndieInk, 17f, isSel ? 3f : 2f);

                    WeaponIllustration(cardGo.transform, i, new Vector2(0f, 7f), new Vector2(116f, 116f));
                    AddPriceOrOwnedBadge(cardGo.transform, cardOwned, cardPrice, game.Cash >= cardPrice);

                    var lbl = CreateIndieText(cardGo.transform, "Label", LocalizationDB.Tr(product.TitleRu), 19, IndieInk,
                        new Vector2(0f, 12f), new Vector2(268f, 48f), TextAnchor.MiddleCenter,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), heavy: true);
                    lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    lbl.resizeTextForBestFit = true;
                    lbl.resizeTextMinSize = 14;
                    lbl.resizeTextMaxSize = 19;

                    var btn = cardGo.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => { _shopSelection = index; RebuildShopEntries(); });
                    cardGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(0f);
                }
            }
            else
            {
                // UPGRADES TAB: Dedicated ScrollRect inside right briefcase tray so ALL upgrades fit cleanly without overflowing brass rim!
                var trayGo = CreateBox(_shopListRoot, "UpgradesScrollTray", new Vector2(998f, -10f), new Vector2(616f, 696f),
                    Vector2.up, Vector2.up, Vector2.up, new Color32(18, 12, 11, 108));
                var vpGo = new GameObject("Viewport");
                vpGo.transform.SetParent(trayGo.transform, false);
                var vpImg = vpGo.AddComponent<Image>();
                vpImg.color = new Color(0f, 0f, 0f, 0.004f);
                StretchFull(vpImg.rectTransform, 6f);
                vpGo.AddComponent<RectMask2D>();

                var contentGo = new GameObject("UpgradesContent");
                contentGo.transform.SetParent(vpGo.transform, false);
                var contentRt = contentGo.AddComponent<RectTransform>();
                contentRt.anchorMin = new Vector2(0f, 1f);
                contentRt.anchorMax = new Vector2(1f, 1f);
                contentRt.pivot = new Vector2(0.5f, 1f);
                contentRt.anchoredPosition = Vector2.zero;

                const float uCardW = 282f;
                const float uCardH = 124f;
                const float uGapX = 14f;
                const float uGapY = 9f;

                for (int i = 0; i < count; i++)
                {
                    int index = i;
                    var product = Product(i);
                    bool cardOwned = IsOwned(i);
                    int cardPrice = game.GetEffectivePrice(product);
                    bool isSel = i == _shopSelection;
                    var pos = new Vector2(8f + (i % 2) * (uCardW + uGapX), -10f - (i / 2) * (uCardH + uGapY));

                    var cardGo = CreateBox(contentRt, "UpgradeItem_" + i, pos, new Vector2(uCardW, uCardH),
                        Vector2.up, Vector2.up, Vector2.up, isSel ? selectedPaper : paper);
                    TicketEdge.Cut(cardGo, isSel ? IndieAmber : IndieInk, 15f, isSel ? 3f : 2f);

                    // Mini weapon/gear icon on left
                    Sidegrade sg = game.GetUpgradeSidegrade(i);
                    var thumbGo = new GameObject("UpgradeThumb");
                    thumbGo.transform.SetParent(cardGo.transform, false);
                    var tRt = CreateUpgradeIllustration(thumbGo, sg);
                    tRt.anchorMin = tRt.anchorMax = tRt.pivot = new Vector2(0f, 0.5f);
                    tRt.anchoredPosition = new Vector2(10f, -15f);
                    tRt.sizeDelta = new Vector2(54f, 54f);

                    // Visible Price / КУПЛЕНО badge directly on card!
                    AddPriceOrOwnedBadge(cardGo.transform, cardOwned, cardPrice, game.Cash >= cardPrice);

                    // Upgrade title
                    var lbl = CreateIndieText(cardGo.transform, "Label", LocalizationDB.Tr(product.TitleRu), 17, IndieInk,
                        new Vector2(72f, -38f), new Vector2(198f, 78f), TextAnchor.MiddleLeft, heavy: true);
                    lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    lbl.resizeTextForBestFit = true;
                    lbl.resizeTextMinSize = 13;
                    lbl.resizeTextMaxSize = 18;

                    var btn = cardGo.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => { _shopSelection = index; RebuildShopEntries(); });
                    cardGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(0f);
                }

                int totalRows = Mathf.CeilToInt(count / 2f);
                contentRt.sizeDelta = new Vector2(0f, Mathf.Max(680f, 16f + totalRows * (uCardH + uGapY)));

                var scroll = trayGo.AddComponent<ScrollRect>();
                scroll.viewport = vpImg.rectTransform;
                scroll.content = contentRt;
                scroll.horizontal = false;
                scroll.vertical = true;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 36f;
            }

            // LEFT PREVIEW PANEL (rich visual showcase for BOTH Weapons AND Upgrades — ZERO dead void!)
            var item = Product(_shopSelection);
            bool owned = IsOwned(_shopSelection);
            int price = EffectivePrice(_shopSelection);

            if (!isUpgradesTab)
            {
                var exhibit = CreateBox(_shopListRoot, "Exhibit", new Vector2(70f, -20f), new Vector2(710f, 360f),
                    Vector2.up, Vector2.up, Vector2.up, Color.clear);
                exhibit.GetComponent<Image>().raycastTarget = false;
                WeaponIllustration(exhibit.transform, _shopSelection, Vector2.zero, new Vector2(348f, 348f));
            }
            else
            {
                Sidegrade selSg = game.GetUpgradeSidegrade(_shopSelection);
                var upCard = CreateIndieSliced(_shopListRoot, "UpgradeShowcaseCard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                    new Vector2(258f, -26f), new Vector2(344f, 326f), Vector2.up, Vector2.up, Vector2.up);
                upCard.GetComponent<Image>().raycastTarget = false;
                AddIndieTapeStrip(upCard.transform, "UpTapeTL", new Vector2(24f, -12f), Vector2.up, 24f, 108f);

                var tag = CreateIndieSliced(upCard.transform, "UpTag", "indie_btn_amber.png", new Vector4(28, 38, 34, 28),
                    new Vector2(0f, -26f), new Vector2(216f, 40f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
                tag.GetComponent<Image>().raycastTarget = false;
                CreateIndieText(tag.transform, "TagLbl", LocalizationDB.T("МОДИФИКАЦИЯ", "UPGRADE", "改装件"),
                    16, IndieInk, new Vector2(-2f, 2f), new Vector2(198f, 28f),
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

                var previewIconGo = new GameObject("UpgradeBigIcon");
                previewIconGo.transform.SetParent(upCard.transform, false);
                var prt = CreateUpgradeIllustration(previewIconGo, selSg);
                prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.44f);
                prt.anchoredPosition = Vector2.zero;
                prt.sizeDelta = new Vector2(196f, 196f);
            }

            var exTitle = CreateIndieText(_shopListRoot, "ExhibitTitle", LocalizationDB.Tr(item.TitleRu).ToUpperInvariant(),
                36, IndieCream, new Vector2(30f, -382f), new Vector2(810f, 64f), TextAnchor.MiddleCenter, heavy: true);
            exTitle.resizeTextForBestFit = true;
            exTitle.resizeTextMinSize = 24;
            exTitle.resizeTextMaxSize = 36;
            AddTextShadow(exTitle);

            string itemDescText = LocalizationDB.Tr(item.DetailRu);
            if (isUpgradesTab && game.CurrentFloor == 1 && !game.HasWeapon(WeaponType.CaptureNet))
            {
                var upgrade = game.GetUpgradeSidegrade(_shopSelection);
                if (upgrade == Sidegrade.NetReinforced || upgrade == Sidegrade.NetPro90s)
                    itemDescText += LocalizationDB.T("\nСачок продаётся отдельно во вкладке «Оружие».",
                        "\nNet sold separately under Weapons.", "\n捕网需在武器栏单独购买。");
            }
            if (!isUpgradesTab && _shopSelection == weapons && game.HasGuruAccessChip)
            {
                itemDescText += LocalizationDB.T("\n[ЧИП ГУРУ АКТИВЕН: СКИДКА 50%!]", "\n[GURU CHIP ACTIVE: 50% OFF!]", "\n［大师芯片已启用：享五折！］");
            }
            var desc = CreateIndieText(_shopListRoot, "Description", itemDescText,
                23, new Color32(236, 224, 198, 255), new Vector2(68f, -456f), new Vector2(734f, 120f), TextAnchor.MiddleCenter, heavy: false);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            desc.verticalOverflow = VerticalWrapMode.Truncate;
            desc.resizeTextForBestFit = true;
            desc.resizeTextMinSize = 17;
            desc.resizeTextMaxSize = 23;
            AddTextShadow(desc);

            bool canBuy = !owned && game.Cash >= price;
            string buyLabel = owned
                ? LocalizationDB.T("КУПЛЕНО", "OWNED", "已拥有")
                : $"{LocalizationDB.T("КУПИТЬ", "BUY", "购买")}   ${price}";
            string buySprite = owned ? "indie_btn_ink.png" : (canBuy ? "indie_btn_green.png" : "indie_btn_ink.png");
            Color buyTextCol = owned ? IndieEmerald : (canBuy ? IndieInk : new Color32(210, 148, 142, 255));

            var buyBtn = CreateIndieStickerButton(_shopListRoot, "Purchase", buyLabel,
                buySprite, new Vector4(28, 36, 32, 28), buyTextCol,
                new Vector2(218f, -616f), new Vector2(428f, 74f), () =>
                {
                    bool bought = isUpgradesTab
                        ? game.TryBuyUpgrade(_shopSelection)
                        : (_shopSelection == weapons ? game.TryBuyKeycard() : game.TryBuyWeapon(_shopSelection));
                    if (bought)
                    {
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.9f, 1.08f);
                        RebuildShopEntries();
                    }
                }, fontSize: 25, tiltDeg: -0.5f, align: TextAnchor.MiddleCenter);
            buyBtn.interactable = canBuy;
        }

        private void BuildShopProgressionTab(GameStateManager game, Color32 paper, Color32 selectedPaper)
        {
            var prog = WeaponProgressionState.EnsureInstance();
            _shopProgWeaponIndex = Mathf.Clamp(_shopProgWeaponIndex, 0, GameStateManager.WeaponOrder.Length - 1);
            WeaponType wt = GameStateManager.WeaponOrder[_shopProgWeaponIndex];
            bool weaponOwned = game.HasWeapon(wt);
            int level = prog.GetWeaponLevel(wt);
            int nextCost = prog.GetNextUpgradeCost(wt);
            var visualTier = OverclockCatalog.GetVisualTierForLevel(level);
            var stageDef = OverclockCatalog.GetVisualStageDef(level);

            // Weapon selector row across top-right
            for (int i = 0; i < GameStateManager.WeaponOrder.Length; i++)
            {
                int idx = i;
                WeaponType w = GameStateManager.WeaponOrder[i];
                bool sel = i == _shopProgWeaponIndex;
                int wLv = prog.GetWeaponLevel(w);
                string shortName = w switch
                {
                    WeaponType.CaptureNet => LocalizationDB.T("Сачок", "Net"),
                    WeaponType.Belt => LocalizationDB.T("Ремень", "Belt"),
                    WeaponType.SolderingIron => LocalizationDB.T("Паяльник", "Solder"),
                    WeaponType.MicroUzi => LocalizationDB.T("Узи", "Uzi"),
                    _ => LocalizationDB.T("Обрез", "Shotgun")
                };
                string weaponLevel = LocalizationDB.FormatT("Ур.{0}", "Lv.{0}", wLv);
                CreateIndieStickerButton(_shopListRoot, "ProgWeaponBtn_" + i,
                    $"{shortName}\n{weaponLevel}",
                    sel ? "indie_btn_amber.png" : "indie_btn_cream.png",
                    new Vector4(28, 36, 32, 28), IndieInk,
                    new Vector2(998f + i * 124f, -10f), new Vector2(118f, 64f),
                    () => { _shopProgWeaponIndex = idx; RebuildShopEntries(); },
                    fontSize: 14, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            }

            // LEFT PANEL: Weapon Level 1-10 + Visual Stage + Lv4 & Lv8 Mod Forks
            var leftCard = CreateBox(_shopListRoot, "ProgLeftCard", new Vector2(36f, -12f), new Vector2(880f, 692f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(22, 16, 15, 232));
            TicketEdge.Cut(leftCard, IndieInk, 19f, 2f);

            var iconGo = new GameObject("ProgWeaponIcon");
            iconGo.transform.SetParent(leftCard.transform, false);
            var iconRaw = iconGo.AddComponent<RawImage>();
            iconRaw.texture = GetCachedWeaponTexture(_shopProgWeaponIndex);
            iconRaw.raycastTarget = false;
            var irt = iconRaw.rectTransform;
            irt.anchorMin = irt.anchorMax = irt.pivot = Vector2.up;
            irt.anchoredPosition = new Vector2(24f, -18f);
            irt.sizeDelta = new Vector2(132f, 132f);

            string title = LocalizationDB.Tr(GameStateManager.WeaponCatalog[_shopProgWeaponIndex].TitleRu).ToUpperInvariant();
            string levelLabel = LocalizationDB.FormatT("УР. {0}/10", "LV {0}/10", level);
            CreateIndieText(leftCard.transform, "ProgTitle", $"{title}   {levelLabel}", 26, IndieCream,
                new Vector2(174f, -22f), new Vector2(680f, 40f), TextAnchor.MiddleLeft, heavy: true);

            string stageText = stageDef != null
                ? LocalizationDB.FormatT("Стадия {0}: {1}", "Stage {0}: {1}", (int)visualTier, stageDef.LocalizedName)
                : LocalizationDB.FormatT("Стадия {0}", "Tier {0}", (int)visualTier);
            CreateIndieText(leftCard.transform, "ProgStage", stageText, 17, stageDef != null ? Color.Lerp(stageDef.AccentColor, IndieCream, 0.4f) : IndieAmber,
                new Vector2(174f, -66f), new Vector2(680f, 30f), TextAnchor.MiddleLeft, heavy: true);

            var agg = prog.GetAggregatedWeaponStats(wt);
            string statLine = LocalizationDB.FormatT(
                "Урон ×{0:0.00}   Темп ×{1:0.00}   Отдача ×{2:0.00}   Перезарядка ×{3:0.00}",
                "DMG ×{0:0.00}   RATE ×{1:0.00}   RECOIL ×{2:0.00}   RELOAD ×{3:0.00}",
                agg.DamageMultiplier, agg.FireRateMultiplier, agg.RecoilMultiplier, agg.ReloadTimeMultiplier);
            CreateIndieText(leftCard.transform, "ProgStats", statLine, 15, new Color32(236, 224, 198, 255),
                new Vector2(174f, -100f), new Vector2(680f, 48f), TextAnchor.MiddleLeft, heavy: false);

            // Upgrade Button
            bool canUp = weaponOwned && level < WeaponProgressionState.MaxWeaponLevel && game.Cash >= nextCost;
            string upLabel = !weaponOwned
                ? LocalizationDB.T("СНАЧАЛА КУПИ СТВОЛ", "BUY WEAPON FIRST", "请先购买武器")
                : (level >= WeaponProgressionState.MaxWeaponLevel
                    ? LocalizationDB.T("МАКС. УРОВЕНЬ (10/10)", "MAX LEVEL (10/10)", "已满级（10/10）")
                    : LocalizationDB.FormatT("УЛУЧШИТЬ ДО УР. {0}  —  ${1}", "UPGRADE TO LV.{0}  —  ${1}", level + 1, nextCost));
            var upBtn = CreateIndieStickerButton(leftCard.transform, "UpgradeLevelBtn", upLabel,
                canUp ? "indie_btn_green.png" : "indie_btn_ink.png",
                new Vector4(28, 36, 32, 28), canUp ? IndieInk : IndieAmber,
                new Vector2(24f, -162f), new Vector2(832f, 62f), () =>
                {
                    if (prog.TryUpgradeWeapon(wt))
                    {
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.9f, 1.12f);
                        RebuildShopEntries();
                    }
                }, fontSize: 20, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            upBtn.interactable = canUp;

            // Level 4 & Level 8 Mod Forks
            BuildModForkRow(leftCard.transform, prog, wt, WeaponModTier.Level4, -244f, paper, selectedPaper);
            BuildModForkRow(leftCard.transform, prog, wt, WeaponModTier.Level8, -456f, paper, selectedPaper);

            // RIGHT PANEL: 3 Overclocks for selected weapon
            var trayGo = CreateBox(_shopListRoot, "OverclockScrollTray", new Vector2(998f, -84f), new Vector2(616f, 620f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(18, 12, 11, 130));
            var vpGo = new GameObject("Viewport");
            vpGo.transform.SetParent(trayGo.transform, false);
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.004f);
            StretchFull(vpImg.rectTransform, 6f);
            vpGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("OcContent");
            contentGo.transform.SetParent(vpGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            var ocs = OverclockCatalog.GetOverclocksForWeapon(wt);
            var equippedOc = prog.GetEquippedOverclock(wt);
            float ocTop = 8f;

            for (int i = 0; i < ocs.Count; i++)
            {
                var oc = ocs[i];
                bool unlocked = prog.IsOverclockUnlocked(oc.Id);
                bool equipped = equippedOc != null && equippedOc.Id == oc.Id;
                var cardGo = CreateBox(contentRt, "OcCard_" + oc.Id, new Vector2(8f, -ocTop), new Vector2(588f, 0f),
                    Vector2.up, Vector2.up, Vector2.up, equipped ? selectedPaper : paper);
                TicketEdge.Cut(cardGo, equipped ? IndieAmber : IndieInk, 14f, equipped ? 3f : 2f);

                // Tier badge
                var tierBox = CreateBox(cardGo.transform, "TierTag", new Vector2(10f, -10f), new Vector2(190f, 26f),
                    Vector2.up, Vector2.up, Vector2.up, oc.TierBadgeColor);
                TicketEdge.Cut(tierBox, IndieInk, 7f, 1.4f);
                tierBox.GetComponent<Image>().raycastTarget = false;
                CreateIndieText(tierBox.transform, "TierLbl", oc.LocalizedTierLabel, 13, IndieCream,
                    Vector2.zero, new Vector2(170f, 22f), TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

                CreateIndieText(cardGo.transform, "OcName", oc.LocalizedName, 19, IndieInk,
                    new Vector2(210f, -8f), new Vector2(364f, 30f), TextAnchor.MiddleLeft, heavy: true);

                string ocBody = FormatOverclockEffect(oc.LocalizedUpside, '+');
                string downside = FormatOverclockEffect(oc.LocalizedDownside, '-');
                if (downside.Length != 0)
                    ocBody += "\n" + downside;
                float actionTop = LayoutCatalogEffect(cardGo, "OcDesc", ocBody, 48f, 64f);

                bool canUnlock = weaponOwned && !unlocked && game.Cash >= oc.UnlockCost;
                string btnLbl = equipped
                    ? LocalizationDB.T("СНЯТЬ ОВЕРКЛОК", "UNEQUIP OVERCLOCK", "卸下超频")
                    : (unlocked
                        ? LocalizationDB.T("УСТАНОВИТЬ", "EQUIP", "装备")
                        : LocalizationDB.FormatT("КУПИТЬ OC — ${0}", "UNLOCK OC — ${0}", oc.UnlockCost));
                string btnSpr = equipped ? "indie_btn_amber.png" : (unlocked || canUnlock ? "indie_btn_green.png" : "indie_btn_ink.png");
                var ocBtn = CreateIndieStickerButton(cardGo.transform, "OcAction", btnLbl, btnSpr,
                    new Vector4(28, 36, 32, 28), (unlocked || canUnlock || equipped) ? IndieInk : IndieCream,
                    new Vector2(16f, -actionTop), new Vector2(556f, CatalogActionHeight), () =>
                    {
                        if (equipped) prog.EquipOverclock(wt, string.Empty);
                        else if (unlocked) prog.EquipOverclock(wt, oc.Id);
                        else if (prog.TryUnlockOverclock(oc.Id)) prog.EquipOverclock(wt, oc.Id);
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.1f);
                        RebuildShopEntries();
                    }, fontSize: 16, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                ocBtn.interactable = unlocked || canUnlock;
                ocTop += ((RectTransform)cardGo.transform).rect.height + 12f;
            }

            contentRt.sizeDelta = new Vector2(0f, Mathf.Max(608f, ocTop));
            var scroll = trayGo.AddComponent<ScrollRect>();
            scroll.viewport = vpImg.rectTransform;
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
        }

        private const float CatalogActionHeight = 44f;

        // Scrollable cards grow in the reading direction instead of shrinking effect text.
        private float LayoutCatalogEffect(GameObject card, string name, string content, float top,
            float minBodyHeight)
        {
            var cardRect = (RectTransform)card.transform;
            var body = CreateIndieText(cardRect, name, content, 16, new Color32(42, 34, 28, 255),
                new Vector2(16f, -top), new Vector2(cardRect.rect.width - 32f, minBodyHeight),
                TextAnchor.UpperLeft, heavy: false);
            body.resizeTextForBestFit = false;
            float bodyHeight = Mathf.Max(minBodyHeight, Mathf.Ceil(body.preferredHeight) + 8f);
            body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight);
            // Pixel rounding can rewrap one line when the player resizes the window.
            FitLabelWithinCell(body, 14);
            float actionTop = top + bodyHeight + 8f;
            cardRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, actionTop + CatalogActionHeight + 12f);
            return actionTop;
        }

        private static string FormatOverclockEffect(string description, char defaultSign)
        {
            // A benefit can reduce spread and a penalty can increase recoil.
            string prefix = defaultSign == '+' ? "+ " : "- ";
            if (description == null) return string.Empty;
            for (int i = 0; i < description.Length; i++)
            {
                char c = description[i];
                if (c == '+') prefix = "+ ";
                else if (c == '-' || c == '−') prefix = "- ";
                else if (!char.IsWhiteSpace(c)) return prefix + description.Substring(i);
            }
            return string.Empty;
        }

        private void BuildModForkRow(Transform parent, WeaponProgressionState prog, WeaponType wt, WeaponModTier tier, float yPos, Color32 paper, Color32 selectedPaper)
        {
            bool unlocked = prog.CanSelectModTier(wt, tier);
            ModBranchChoice current = prog.GetModChoice(wt, tier);
            string header = LocalizationDB.FormatT(
                "РАЗВИЛКА МОДОВ УР. {0} {1}",
                "LV.{0} MOD FORK {1}",
                (int)tier,
                unlocked ? LocalizationDB.T("(ДОСТУПНО)", "(UNLOCKED)", "（已解锁）") : LocalizationDB.T("(ЗАБЛОКИРОВАНО)", "(LOCKED)", "（未解锁）"));
            CreateIndieText(parent, $"ModHeader_{(int)tier}", header, 17, unlocked ? IndieAmber : new Color32(168, 158, 144, 255),
                new Vector2(24f, yPos), new Vector2(832f, 28f), TextAnchor.MiddleLeft, heavy: true);

            ModBranchChoice[] branches = { ModBranchChoice.BranchA, ModBranchChoice.BranchB };
            for (int b = 0; b < 2; b++)
            {
                ModBranchChoice branch = branches[b];
                var modDef = OverclockCatalog.GetMod(wt, tier, branch);
                if (modDef == null) continue;
                bool active = current == branch;
                var card = CreateBox(parent, $"ModCard_{(int)tier}_{b}", new Vector2(24f + b * 424f, yPos - 34f), new Vector2(408f, 156f),
                    Vector2.up, Vector2.up, Vector2.up, active ? selectedPaper : paper);
                TicketEdge.Cut(card, active ? IndieAmber : IndieInk, 13f, active ? 3f : 2f);

                CreateIndieText(card.transform, "ModName", (active ? "★ " : "") + modDef.LocalizedName, 17, IndieInk,
                    new Vector2(12f, -10f), new Vector2(384f, 30f), TextAnchor.MiddleLeft, heavy: true);
                CreateIndieText(card.transform, "ModDesc", modDef.LocalizedDescription, 15, new Color32(42, 34, 28, 255),
                    new Vector2(16f, -44f), new Vector2(376f, 58f), TextAnchor.UpperLeft, heavy: false);

                var btn = CreateIndieStickerButton(card.transform, "SelectMod",
                    active ? LocalizationDB.T("ВЫБРАНО", "ACTIVE") : (unlocked ? LocalizationDB.T("ВЫБРАТЬ", "SELECT", "选择") : LocalizationDB.FormatT("НУЖЕН УР. {0}", "NEED LV.{0}", (int)tier)),
                    active ? "indie_btn_amber.png" : (unlocked ? "indie_btn_green.png" : "indie_btn_ink.png"),
                    new Vector4(28, 36, 32, 28), active || unlocked ? IndieInk : new Color32(190, 170, 155, 255),
                    new Vector2(12f, -110f), new Vector2(384f, 36f), () =>
                    {
                        if (prog.SetModChoice(wt, tier, branch))
                        {
                            StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.8f, 1.15f);
                            RebuildShopEntries();
                        }
                    }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                btn.interactable = unlocked && !active;
            }
        }

        private static string ShredLabel(int value, int credited, bool stamped)
        {
            if (credited <= 0) return LocalizationDB.T("КАССА ПОЛНА", "WALLET FULL", "钱包已满");
            if (credited < value)
                return string.Format(LocalizationDB.T("ШРЕДЕР +${0} ИЗ ${1}", "SHRED +${0} OF ${1}", "粉碎 +${0}（原价 ${1}）"), credited, value);
            return string.Format(stamped
                ? LocalizationDB.T("ШРЕДЕР С ПЕЧАТЬЮ +${0}", "STAMPED SHRED +${0}", "盖章粉碎 +${0}")
                : LocalizationDB.T("ШРЕДЕР +${0}", "SHRED +${0}", "粉碎 +${0}"), credited);
        }

        private static string DecorTerms(bool shared)
        {
            if (shared) return LocalizationDB.T(
                "В гостях твой декор остаётся при тебе. Покупки и неон только в своей смене.",
                "Your decor travels with you. Buy and use neon in your own shift.",
                "做客时保留个人装饰。购买和霓虹灯重转仅限自己的班次。");
            return HubDecorProgression.InstantDecor
                ? LocalizationDB.T("Покупки остаются на следующие смены.", "Purchases carry over to future shifts.", "购买的装饰会保留到以后的班次。")
                : LocalizationDB.T("Бонус сразу. Чтобы оставить декор навсегда, сохрани смену в меню паузы.",
                    "Bonus active now. Save from the pause menu to keep the decor.",
                    "加成立即生效。请在暂停菜单保存班次，永久保留装饰。");
        }

        private static string DecorAction(HubDecorProgression decor, HubDecorDef def, bool owned, bool active, bool shared)
        {
            if (!owned) return shared
                ? LocalizationDB.T("В СВОЕЙ СМЕНЕ", "OWN SHIFT ONLY", "仅限自己的班次") + "  $" + def.Price
                : LocalizationDB.FormatT("КУПИТЬ — ${0}", "BUY — ${0}", def.Price);
            if (decor.NeedsSave(def.Id)) return LocalizationDB.T("УЖЕ РАБОТАЕТ. СОХРАНИ СМЕНУ", "ACTIVE. SAVE TO KEEP", "已生效，请保存班次");
            if (active && def.Id == HubDecorId.EntropicNeonSign)
            {
                if (shared) return LocalizationDB.T("БЕРЕЖЁМ ДЛЯ СВОЕЙ СМЕНЫ", "RESERVED FOR YOUR SHIFT", "已为自己的班次保留");
                return decor.FreeSlotRerollsRemaining > 0
                    ? LocalizationDB.T("ЖДЁТ ПЕРВОГО ДУБЛЯ", "READY FOR THE FIRST DUPLICATE", "等待首次重复")
                    : LocalizationDB.T("СРАБОТАЕТ В НОВОЙ СМЕНЕ", "RECHARGES NEXT SHIFT", "下个班次充能");
            }
            return LocalizationDB.T("УСТАНОВЛЕНО", "INSTALLED", "已安装");
        }

        private readonly FrogHoliday _holiday = new FrogHoliday();
        private bool _holidayZoom, _decorSummary;
        private Button _holidayFocus;
        private Vector2 _holidayPointer;
        private float _holidayPressUntil;
        private bool _knocked;

        // A new button can appear directly under the second release of a double click.
        // Leave keyboard input, distinct choices and two deliberate knocks responsive.
        private bool AcceptHolidayClick(bool knock = false)
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Mouse.current?.leftButton.wasReleasedThisFrame != true) return true;
#else
            if (!UnityEngine.Input.GetMouseButtonUp(0)) return true;
#endif
            Vector2 point = GameInput.MousePosition;
            if (Time.unscaledTime < _holidayPressUntil && (point - _holidayPointer).sqrMagnitude <= 144f &&
                !(knock && _knocked)) return false;
            _holidayPointer = point;
            _holidayPressUntil = Time.unscaledTime + .3f;
            _knocked = knock;
            return true;
        }

        private void RefreshHoliday()
        {
            RebuildShopEntries();
            if (_holidayFocus && _holidayFocus.IsInteractable()) _holidayFocus.Select();
        }

        private bool ExitHolidayZoom()
        {
            if (!_holidayZoom || _shopTab != 3 || _shopBadgeSubTab != 3 || _decorSummary) return false;
            _holidayZoom = false;
            RefreshHoliday();
            return true;
        }

        private bool HolidayVisible(GameObject panel, GameStateManager game) =>
            panel && panel.activeInHierarchy && game && game.CurrentScreen == GameScreen.Shop && _shopTab == 3;

        private void OpenHoliday(GameObject panel, GameStateManager game)
        {
            if (!HolidayVisible(panel, game) || !AcceptHolidayClick()) return;
            _shopBadgeSubTab = 3;
            _decorSummary = _holidayZoom = false;
            RefreshHoliday();
        }

        private void BuildHoliday(GameObject panel, GameStateManager game, Texture2D picture)
        {
            int page = _holiday.Page(game);
            int revision = _holiday.Revision;
            var root = panel.transform;
            bool Current(bool knock = false) => HolidayVisible(panel, game) && _shopBadgeSubTab == 3 &&
                !_decorSummary && revision == _holiday.Revision && AcceptHolidayClick(knock);
            void Zoom()
            {
                if (!Current()) return;
                _holidayZoom = !_holidayZoom;
                RefreshHoliday();
            }

            // This sheet never spends cash or changes ownership. Keep the 777 and
            // clear-all controls on the original sheet, not behind story buttons.
            _shopSpinStatus = null;
            CreateIndieText(root, "HolidayTitle", _holiday.Title, 27, IndieCream,
                new Vector2(26f, -16f), new Vector2(428f, 50f), TextAnchor.MiddleLeft);
            string counter = _holiday.Knocks > 0 ? LocalizationDB.T("БОНУС", "BONUS", "彩蛋") : $"{page + 1} / 6";
            CreateIndieText(root, "HolidayPage", counter, 20, IndieAmber,
                new Vector2(458f, -16f), new Vector2(112f, 50f), TextAnchor.MiddleRight);
            CreateIndieStickerButton(root, "ShowBuildSummary",
                LocalizationDB.T("СВОДКА И 777", "STATS & 777", "统计与777"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(602f, -16f), new Vector2(254f, 52f), () =>
                {
                    if (!Current()) return;
                    _decorSummary = true;
                    _holidayZoom = false;
                    RefreshHoliday();
                }, fontSize: 16, align: TextAnchor.MiddleCenter);

            var frame = CreateBox(root, "HolidayPrint", new Vector2(24f, -80f),
                _holidayZoom ? new Vector2(832f, 475f) : new Vector2(592f, 340f),
                Vector2.up, Vector2.up, Vector2.up, IndieCream);
            var art = new GameObject("HolidayScene");
            art.transform.SetParent(frame.transform, false);
            var image = art.AddComponent<RawImage>();
            image.texture = picture;
            image.raycastTarget = false;
            StretchFull(image.rectTransform, 8f);
            var photo = frame.AddComponent<Button>();
            photo.transition = Selectable.Transition.None;
            photo.onClick.AddListener(() => Zoom());

            if (_holidayZoom)
            {
                CreateIndieText(root, "HolidayCaption", _holiday.Question(page), 21, IndieCream,
                    new Vector2(26f, -576f), new Vector2(568f, 86f), TextAnchor.MiddleLeft);
                _holidayFocus = CreateIndieStickerButton(root, "HolidayBack",
                    LocalizationDB.T("К КОМИКСУ", "BACK TO COMIC", "返回漫画"),
                    "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                    new Vector2(606f, -588f), new Vector2(250f, 66f), Zoom,
                    fontSize: 18, align: TextAnchor.MiddleCenter);
                return;
            }

            var lines = _holiday.Lines(page);
            for (int i = 0; i < 2; ++i)
            {
                float y = -80f - i * 174f;
                bool first = i == 0;
                CreateIndieText(root, "HolidaySpeaker" + i, lines.Speaker(first), 17,
                    first == lines.PetrovichFirst ? IndieAmber : new Color32(140, 235, 199, 255),
                    new Vector2(636f, y), new Vector2(220f, 32f), TextAnchor.MiddleLeft);
                var quote = CreateIndieText(root, "HolidayLine" + i, first ? lines.First : lines.Second,
                    23, IndieCream, new Vector2(636f, y - 36f), new Vector2(220f, 130f),
                    TextAnchor.UpperLeft, heavy: false);
                FitLabelWithinCell(quote, 18);
            }

            CreateIndieText(root, "HolidayQuestion", _holiday.Question(page), 22, IndieCream,
                new Vector2(24f, -430f), new Vector2(832f, 62f), TextAnchor.MiddleLeft);
            if (page != 5)
            {
                for (int i = 0; i < HubDecorProgression.Catalog.Length; ++i)
                {
                    HubDecorId id = HubDecorProgression.Catalog[i].Id;
                    bool used = FrogHoliday.Used(page, id);
                    var answer = CreateIndieStickerButton(root, "HolidayPick" + (int)id, FrogHoliday.Item(id),
                        used ? "indie_btn_ink.png" : "indie_btn_amber.png",
                        new Vector4(28, 36, 32, 28), used ? IndieEmerald : IndieInk,
                        new Vector2(24f + i * 168f, -500f), new Vector2(160f, 70f), () =>
                        {
                            if (Current() && _holiday.Choose(game, revision, id)) RefreshHoliday();
                        }, fontSize: 18, align: TextAnchor.MiddleCenter);
                    answer.interactable = !used;
                    if (!used && !_holidayFocus) _holidayFocus = answer;
                }
            }
            else if (_holiday.Knocks < 2)
            {
                _holidayFocus = CreateIndieStickerButton(root, "HolidayKnock", _holiday.Notice, "indie_btn_green.png",
                    new Vector4(28, 36, 32, 28), IndieInk, new Vector2(24f, -500f), new Vector2(832f, 70f), () =>
                    {
                        if (Current(knock: true) && _holiday.Knock(game, revision)) RefreshHoliday();
                    }, fontSize: 18, align: TextAnchor.MiddleCenter);
            }
            else
            {
                var slip = CreateBox(root, "HolidayNotice", new Vector2(24f, -500f), new Vector2(832f, 70f),
                    Vector2.up, Vector2.up, Vector2.up, new Color32(27, 74, 63, 255));
                slip.GetComponent<Image>().raycastTarget = false;
                TicketEdge.Cut(slip, new Color32(117, 230, 177, 255), 12f, 2f);
                CreateIndieText(slip.transform, "HolidayDuty", _holiday.Notice, 21, IndieCream,
                    new Vector2(18f, -4f), new Vector2(796f, 62f), TextAnchor.MiddleCenter, heavy: false);
            }
            if (page == 5 || _holiday.Replaying)
            {
                string repeat = _holiday.Replaying || _holiday.Knocks > 0
                    ? LocalizationDB.T("К ОТКРЫТКЕ", "VIEW POSTCARD", "查看明信片")
                    : LocalizationDB.T("ЕЩЁ РАЗ", "PLAY AGAIN", "再玩一次");
                var replay = CreateIndieStickerButton(root, "HolidayReplay", repeat, "indie_btn_cream.png",
                    new Vector4(28, 36, 32, 28), IndieInk, new Vector2(24f, -596f), new Vector2(268f, 64f), () =>
                    {
                        if (Current() && _holiday.ToggleReplay(game, revision)) RefreshHoliday();
                    }, fontSize: 17, align: TextAnchor.MiddleCenter);
                if (!_holidayFocus) _holidayFocus = replay;
            }
            else
                CreateIndieText(root, "HolidayFree",
                    LocalizationDB.T("Выбор в комиксе бесплатный. Магазин справа.", "Free choices here. Shop on the right.",
                        "漫画选项全部免费。右侧为商店。"),
                    19, new Color32(236, 206, 160, 255), new Vector2(26f, -592f), new Vector2(544f, 72f),
                    TextAnchor.MiddleLeft, heavy: false);

            string view = page == 5 && _holiday.Knocks == 0
                ? LocalizationDB.T("ОТКРЫТКА", "POSTCARD", "明信片")
                : LocalizationDB.T("УВЕЛИЧИТЬ", "ENLARGE", "放大");
            CreateIndieStickerButton(root, "HolidayZoom", view,
                page == 5 ? "indie_btn_amber.png" : "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(604f, -596f), new Vector2(252f, 64f), Zoom, fontSize: 17, align: TextAnchor.MiddleCenter);
        }

        private void BuildShopSummary(GameObject summary, GameStateManager game, WeaponProgressionState prog, bool offerStory)
        {
            var passive = game.GetActivePassiveStats();
            CreateIndieText(summary.transform, "SumTitle",
                LocalizationDB.T("СВОДКА БИЛДА И ШРЕДЕРА", "BUILD & SHREDDER SUMMARY", "配装与粉碎统计"),
                26, IndieCream, new Vector2(24f, -22f), new Vector2(832f, 40f), TextAnchor.MiddleLeft, heavy: true);

            var sheet = CreateBox(summary.transform, "SumBody", new Vector2(24f, -80f),
                new Vector2(832f, 432f), Vector2.up, Vector2.up, Vector2.up, new Color32(54, 41, 32, 235));
            sheet.GetComponent<Image>().raycastTarget = false;
            TicketEdge.Cut(sheet, new Color32(132, 100, 66, 255), 12f, 1.6f);

            void SummaryRow(int row, string label, string value)
            {
                float y = -8f - 52f * row;
                if (row > 0)
                {
                    var rule = CreateBox(sheet.transform, "Rule_" + row, new Vector2(22f, y), new Vector2(788f, 1.5f),
                        Vector2.up, Vector2.up, Vector2.up, new Color32(229, 200, 150, 68));
                    rule.GetComponent<Image>().raycastTarget = false;
                }
                CreateIndieText(sheet.transform, "Metric_" + row, label, 21, IndieCream,
                    new Vector2(22f, y), new Vector2(510f, 52f), TextAnchor.MiddleLeft);
                var figure = CreateIndieText(sheet.transform, "Amount_" + row, value, 23, IndieAmber,
                    new Vector2(540f, y), new Vector2(270f, 52f), TextAnchor.MiddleRight, heavy: true);
                FitLabelWithinCell(figure, 17);
            }

            SummaryRow(0, LocalizationDB.T("Экипировано бейджей", "Equipped badges", "已装备徽章"),
                $"{prog.EquippedBadgeIds.Count} / {WeaponProgressionState.MaxEquippedBadges}");
            SummaryRow(1, LocalizationDB.T("Шредер: возврат, не доход", "Shredder: refund, not earnings", "粉碎机：退款不计入收入"),
                $"{prog.TotalBadgesShredded}  (+${prog.TotalShredCashEarned})");
            SummaryRow(2, LocalizationDB.T("Множитель наград KPI", "KPI reward multiplier", "KPI 奖励倍率"),
                $"×{passive.RewardMultiplier:0.00}");
            SummaryRow(3, LocalizationDB.T("Давление СБ", "Security pressure", "安保压力"), $"×{passive.SecurityMultiplier:0.00}");
            SummaryRow(4, LocalizationDB.T("Темп техдолга", "Tech debt rate", "技术债增长速度"), $"×{GameStateManager.DeskDebtMultiplier(passive.TechDebtMultiplier):0.00}");
            SummaryRow(5, LocalizationDB.T("Удержание при вайпе", "Soft-wipe cash retention", "重置时保留现金"),
                $"{passive.SoftWipeRetention * 100f:0}%");
            SummaryRow(6, LocalizationDB.T("Золотые скины", "Golden skins eligible", "可获得黄金皮肤"),
                passive.GoldenSkinsEligible ? LocalizationDB.T("ДА", "YES", "是") : LocalizationDB.T("НЕТ", "NO", "否"));
            SummaryRow(7, LocalizationDB.T("Купоны автомата 777", "777 slot coupons", "777 兑换券"), game.SlotCoupons.ToString());

            _shopSpinStatus = CreateIndieText(summary.transform, "SpinStatus", SpinTerms(game), 18,
                new Color32(255, 226, 177, 255), new Vector2(464f, -536f), new Vector2(386f, 56f),
                TextAnchor.MiddleLeft, heavy: false);
            FitLabelWithinCell(_shopSpinStatus, 16);
            string spin777Label = game.SlotCoupons > 0
                ? LocalizationDB.T("КРУТИТЬ ЗА КУПОН", "USE ONE COUPON", "使用一张兑换券")
                : LocalizationDB.T("КРУТИТЬ ЗА $", "SPIN FOR $", "转一次 $") + PaidSlotSpinCost;
            CreateIndieStickerButton(summary.transform, "Spin777FromShopBtn",
                spin777Label,
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(24f, -536f), new Vector2(420f, 56f), () =>
                {
                    TryTriggerPaidSlotSpin(game);
                }, fontSize: 17, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            if (prog.ActiveKpiPacts.Count > 0)
            {
                CreateIndieStickerButton(summary.transform, "ClearPactsBtn",
                    LocalizationDB.T("СБРОСИТЬ ВСЕ KPI-ПАКТЫ", "CLEAR ALL KPI-PACTS", "清除所有 KPI 契约"),
                    "indie_btn_crimson.png", new Vector4(28, 36, 32, 28), IndieWhite,
                    new Vector2(24f, -606f), new Vector2(420f, 56f), () =>
                    {
                        prog.ClearAllKpiPacts();
                        RebuildShopEntries();
                    }, fontSize: 17, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            }

            if (offerStory && FrogHoliday.Enabled)
            {
                _holidayFocus = CreateIndieStickerButton(summary.transform, "OpenHoliday",
                    LocalizationDB.T("КОМИКС: ОТПУСК ЖАБЫЧА", "COMIC: FROG ON LEAVE", "漫画：小蛙休假记"),
                    "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                    new Vector2(464f, -606f), new Vector2(390f, 56f),
                    () => OpenHoliday(summary, game), fontSize: 16, align: TextAnchor.MiddleCenter);
            }
        }

        private void BuildShopBadgesAndConsumablesTab(GameStateManager game, Color32 paper, Color32 selectedPaper, float badgeOffset)
        {
            var prog = WeaponProgressionState.EnsureInstance();

            // Sub-tab buttons on top-right: Badges / Consumables / KPI-Pact / Hub Decor
            string[] subLabels =
            {
                LocalizationDB.FormatT("БЕЙДЖИ ({0}/{1})", "BADGES ({0}/{1})", prog.EquippedBadgeIds.Count, WeaponProgressionState.MaxEquippedBadges),
                LocalizationDB.T("РАСХОДНИКИ", "CONSUMABLES", "消耗品"),
                LocalizationDB.FormatT("KPI ({0})", "KPI ({0})", prog.ActiveKpiPacts.Count),
                LocalizationDB.T("ДЕКОР ХАБА", "HUB DECOR", "大厅装饰")
            };
            for (int i = 0; i < subLabels.Length; i++)
            {
                int sub = i;
                bool active = sub == _shopBadgeSubTab;
                CreateIndieStickerButton(_shopListRoot, "BadgeSubTab_" + i, subLabels[i],
                    active ? "indie_btn_amber.png" : "indie_btn_cream.png",
                    new Vector4(28, 36, 32, 28), IndieInk,
                    new Vector2(998f + i * 156f, -10f), new Vector2(148f, 52f),
                    () =>
                    {
                        _shopBadgeSubTab = sub;
                        if (sub == 3 && !_decorSummary && FrogHoliday.Enabled) RefreshHoliday();
                        else RebuildShopEntries();
                    },
                    fontSize: 13, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            }

            // LEFT SUMMARY CARD
            var summary = CreateBox(_shopListRoot, "BuildSummaryCard", new Vector2(36f, -12f), new Vector2(880f, 692f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(22, 16, 15, 232));
            TicketEdge.Cut(summary, IndieInk, 19f, 2f);

            RememberSpinPrice(game);
            bool holiday = _shopBadgeSubTab == 3 && FrogHoliday.Enabled && !_decorSummary;
            var picture = holiday ? Resources.Load<Texture2D>("ShiftComic/leave_" + _holiday.Picture(game)) : null;
            if (picture)
                BuildHoliday(summary, game, picture);
            else
            {
                _holidayZoom = false;
                BuildShopSummary(summary, game, prog, !holiday);
            }

            // RIGHT SCROLL TRAY
            var trayGo = CreateBox(_shopListRoot, "BadgesScrollTray", new Vector2(998f, -72f), new Vector2(616f, 632f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(18, 12, 11, 130));
            var vpGo = new GameObject("Viewport");
            vpGo.transform.SetParent(trayGo.transform, false);
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.004f);
            StretchFull(vpImg.rectTransform, 6f);
            vpGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("BadgeContent");
            contentGo.transform.SetParent(vpGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            float y = -8f;
            if (_shopBadgeSubTab == 0)
            {
                // 15 CORPORATE BADGES + SHREDDER
                foreach (var badge in CorporateBadgeCatalog.Badges)
                {
                    var b = badge;
                    bool owned = prog.HasBadge(b.Id);
                    bool equipped = prog.IsBadgeEquipped(b.Id);
                    int value = prog.ShredValue(b);
                    var card = CreateBox(contentRt, "Badge_" + b.Id, new Vector2(8f, y), new Vector2(588f, 0f),
                        Vector2.up, Vector2.up, Vector2.up, equipped ? selectedPaper : paper);
                    TicketEdge.Cut(card, equipped ? IndieAmber : IndieInk, 14f, equipped ? 3f : 2f);

                    CreateIndieText(card.transform, "BName", (equipped ? "★ " : "") + b.LocalizedName, 18, IndieInk,
                        new Vector2(16f, -8f), new Vector2(556f, 32f), TextAnchor.MiddleLeft, heavy: true);
                    float actionTop = LayoutCatalogEffect(card, "BEff", b.LocalizedEffect, 46f, 42f);

                    if (!owned)
                    {
                        bool canAfford = game.Cash >= b.ShopPrice;
                        var buyBtn = CreateIndieStickerButton(card.transform, "BuyBadge",
                            LocalizationDB.FormatT("КУПИТЬ — ${0}", "BUY — ${0}", b.ShopPrice),
                            canAfford ? "indie_btn_green.png" : "indie_btn_ink.png",
                            new Vector4(28, 36, 32, 28), canAfford ? IndieInk : new Color32(210, 148, 142, 255),
                            new Vector2(16f, -actionTop), new Vector2(272f, CatalogActionHeight), () =>
                            {
                                if (prog.TryAcquireBadge(b.Id))
                                {
                                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.1f);
                                    RebuildShopEntries();
                                }
                            }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                        buyBtn.interactable = canAfford;
                        // Right side is read-only before purchase, so a second
                        // click in the same place cannot destroy a new badge.
                        var preview = CreateIndieText(card.transform, "ShredPreview",
                            string.Format(LocalizationDB.T("Шредер вернёт ${0}", "Shredder refunds ${0}", "粉碎可退 ${0}"), value),
                            16, IndieInk, new Vector2(300f, -actionTop), new Vector2(272f, CatalogActionHeight),
                            TextAnchor.MiddleCenter);
                        preview.raycastTarget = false;
                    }
                    else
                    {
                        bool canEquip = !equipped && prog.EquippedBadgeIds.Count < WeaponProgressionState.MaxEquippedBadges;
                        var eqBtn = CreateIndieStickerButton(card.transform, "EqBadge",
                            equipped ? LocalizationDB.T("СНЯТЬ", "UNEQUIP", "卸下") : LocalizationDB.T("НАДЕТЬ", "EQUIP"),
                            equipped ? "indie_btn_amber.png" : (canEquip ? "indie_btn_green.png" : "indie_btn_ink.png"),
                            new Vector4(28, 36, 32, 28), (equipped || canEquip) ? IndieInk : IndieCream,
                            new Vector2(16f, -actionTop), new Vector2(272f, CatalogActionHeight), () =>
                            {
                                if (equipped) prog.UnequipBadge(b.Id);
                                else prog.EquipBadge(b.Id);
                                RebuildShopEntries();
                            }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                        eqBtn.interactable = equipped || canEquip;

                        int credited = game.ReportCredit(value);
                        var shred = CreateIndieStickerButton(card.transform, "ShredBadge",
                            ShredLabel(value, credited, value > b.ShredCashValue),
                            "indie_btn_crimson.png", new Vector4(28, 36, 32, 28), IndieWhite,
                            new Vector2(300f, -actionTop), new Vector2(272f, CatalogActionHeight), () =>
                            {
                                if (value != prog.ShredValue(b) || credited != game.ReportCredit(value))
                                {
                                    RebuildShopEntries();
                                    return;
                                }
                                // CreditRefund already refreshes the open shop.
                                if (prog.ShredBadge(b.Id) > 0)
                                    StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.7f, 1.15f);
                            }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                        shred.interactable = credited > 0;
                    }
                    y -= ((RectTransform)card.transform).rect.height + 12f;
                }
            }
            else if (_shopBadgeSubTab == 1)
            {
                // 5 CONSUMABLES (PURCHASE ONLY — combat hotkeys [6]-[0])
                var hotkeyBanner = CreateBox(contentRt, "ConsHotkeyHint", new Vector2(8f, y), new Vector2(588f, 56f),
                    Vector2.up, Vector2.up, Vector2.up, new Color32(34, 24, 20, 235));
                TicketEdge.Cut(hotkeyBanner, IndieInk, 11f);
                CreateIndieText(hotkeyBanner.transform, "ConsHotkeyTxt",
                    LocalizationDB.T("Боевые хоткеи расходников: [6]–[0] (применяются в бою, не в магазине)",
                                     "Combat consumable hotkeys: [6]-[0] (use in combat, not in shop)", "消耗品快捷键：[6]–[0]（仅限战斗时使用）"),
                    14, IndieAmber, new Vector2(16f, -6f), new Vector2(556f, 44f), TextAnchor.MiddleLeft, heavy: true);
                y -= 68f;

                string[] hotkeyLabels = { "[6]", "[7]", "[8]", "[9]", "[0]" };
                for (int ci = 0; ci < CorporateBadgeCatalog.Consumables.Length; ci++)
                {
                    var c = CorporateBadgeCatalog.Consumables[ci];
                    int countHeld = prog.GetConsumableCount(c.Id);
                    int priceC = prog.GetConsumablePrice(c.Id);
                    bool canBuyC = countHeld < c.MaxCarry && game.Cash >= priceC;
                    string hk = ci < hotkeyLabels.Length ? hotkeyLabels[ci] : "[6-0]";

                    var card = CreateBox(contentRt, "Cons_" + c.Id, new Vector2(8f, y), new Vector2(588f, 0f),
                        Vector2.up, Vector2.up, Vector2.up, countHeld > 0 ? selectedPaper : paper);
                    TicketEdge.Cut(card, IndieInk, 14f, 2f);

                    CreateIndieText(card.transform, "CName", $"{hk} {c.LocalizedName}   [{countHeld}/{c.MaxCarry}]", 18, IndieInk,
                        new Vector2(16f, -8f), new Vector2(556f, 32f), TextAnchor.MiddleLeft, heavy: true);
                    float actionTop = LayoutCatalogEffect(card, "CEff", c.LocalizedEffect, 46f, 42f);

                    var buyC = CreateIndieStickerButton(card.transform, "BuyCons",
                        countHeld >= c.MaxCarry
                            ? LocalizationDB.T("МАКС. ЗАПАС", "MAX CARRIED", "携带量已满")
                            : LocalizationDB.FormatT("КУПИТЬ — ${0}", "BUY — ${0}", priceC),
                        canBuyC ? "indie_btn_green.png" : "indie_btn_ink.png",
                        new Vector4(28, 36, 32, 28), canBuyC ? IndieInk : new Color32(210, 148, 142, 255),
                        new Vector2(16f, -actionTop), new Vector2(304f, CatalogActionHeight), () =>
                        {
                            if (prog.TryBuyConsumable(c.Id))
                            {
                                StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.1f);
                                RebuildShopEntries();
                            }
                        }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                    buyC.interactable = canBuyC;

                    CreateIndieText(card.transform, "CHotkeyTag",
                        LocalizationDB.FormatT("В бою: клавиша {0}", "In combat: key {0}", hk),
                        14, IndieMuted, new Vector2(332f, -actionTop), new Vector2(240f, CatalogActionHeight), TextAnchor.MiddleRight, heavy: true);
                    y -= ((RectTransform)card.transform).rect.height + 12f;
                }
            }
            else if (_shopBadgeSubTab == 2)
            {
                // 6 KPI-PACT TOGGLES
                foreach (var pact in CorporateBadgeCatalog.KpiPacts)
                {
                    var p = pact;
                    bool on = prog.IsKpiPactActive(p.Id);
                    var card = CreateBox(contentRt, "Pact_" + p.Id, new Vector2(8f, y), new Vector2(588f, 0f),
                        Vector2.up, Vector2.up, Vector2.up, on ? selectedPaper : paper);
                    TicketEdge.Cut(card, on ? IndieAmber : IndieInk, 14f, on ? 3f : 2f);

                    CreateIndieText(card.transform, "PName", (on ? LocalizationDB.T("[ВКЛ] ", "[ON] ", "［已启用］") : "") + p.LocalizedName, 18, IndieInk,
                        new Vector2(16f, -8f), new Vector2(556f, 32f), TextAnchor.MiddleLeft, heavy: true);
                    float actionTop = LayoutCatalogEffect(card, "PDesc", p.LocalizedDescription, 46f, 42f);

                    CreateIndieStickerButton(card.transform, "TogglePact",
                        on ? LocalizationDB.T("ОТКЛЮЧИТЬ ПАКТ", "DISABLE PACT", "停用契约") : LocalizationDB.T("АКТИВИРОВАТЬ ПАКТ", "ACTIVATE PACT", "启用契约"),
                        on ? "indie_btn_crimson.png" : "indie_btn_amber.png",
                        new Vector4(28, 36, 32, 28), on ? IndieWhite : IndieInk,
                        new Vector2(16f, -actionTop), new Vector2(556f, CatalogActionHeight), () =>
                        {
                            prog.ToggleKpiPact(p.Id);
                            StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, on ? 0.9f : 1.15f);
                            RebuildShopEntries();
                        }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                    y -= ((RectTransform)card.transform).rect.height + 12f;
                }
            }
            else
            {
                // NATIVE UGUI HUB DECOR SECTION (5 items from HubDecorProgression.Instance — zero IMGUI!)
                var decor = HubDecorProgression.Instance;
                _decorReadOnly = GameSaveSystem.PersonalSlotProtected;
                var hdrBox = CreateBox(contentRt, "HubDecorHeader", new Vector2(8f, y), new Vector2(588f, 56f),
                    Vector2.up, Vector2.up, Vector2.up, new Color32(34, 24, 20, 235));
                TicketEdge.Cut(hdrBox, IndieInk, 11f);
                CreateIndieText(hdrBox.transform, "HubDecorHdrTxt",
                    DecorTerms(_decorReadOnly),
                    14, IndieAmber, new Vector2(16f, -6f), new Vector2(556f, 44f), TextAnchor.MiddleLeft, heavy: true);
                y -= 68f;

                for (int di = 0; di < HubDecorProgression.Catalog.Length; di++)
                {
                    HubDecorDef def = HubDecorProgression.Catalog[di];
                    bool ownedDecor = decor != null && decor.IsOwned(def.Id);
                    bool activeCycle = decor != null && decor.IsActiveForCurrentCycle(def.Id);
                    bool canBuyDecor = !_decorReadOnly && decor != null && !ownedDecor && game.Cash >= def.Price;

                    var card = CreateBox(contentRt, "HubDecor_" + def.Id, new Vector2(8f, y), new Vector2(588f, 0f),
                        Vector2.up, Vector2.up, Vector2.up, ownedDecor ? selectedPaper : paper);
                    TicketEdge.Cut(card, ownedDecor ? IndieAmber : IndieInk, 14f, ownedDecor ? 3f : 2f);

                    CreateIndieText(card.transform, "DName", (ownedDecor ? "★ " : "") + def.Title, 18, IndieInk,
                        new Vector2(16f, -8f), new Vector2(556f, 32f), TextAnchor.MiddleLeft, heavy: true);
                    float actionTop = LayoutCatalogEffect(card, "DBonus", def.Bonus, 46f, 42f);

                    string btnText = DecorAction(decor, def, ownedDecor, activeCycle, _decorReadOnly);
                    string btnSprite = ownedDecor ? "indie_btn_ink.png" : (canBuyDecor ? "indie_btn_green.png" : "indie_btn_ink.png");
                    Color btnColor = ownedDecor ? IndieEmerald : (canBuyDecor ? IndieInk : new Color32(210, 148, 142, 255));

                    var decorBtn = CreateIndieStickerButton(card.transform, "BuyDecor", btnText,
                        btnSprite, new Vector4(28, 36, 32, 28), btnColor,
                        new Vector2(16f, -actionTop), new Vector2(556f, CatalogActionHeight), () =>
                        {
                            if (HubDecorProgression.Instance == null || !HubDecorProgression.Instance.TryPurchaseDecor(def.Id))
                                RebuildShopEntries(); // Success already refreshed via OnEconomyChanged.
                        }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                    decorBtn.interactable = canBuyDecor;
                    y -= ((RectTransform)card.transform).rect.height + 12f;
                }
            }

            contentRt.sizeDelta = new Vector2(0f, Mathf.Max(610f, Mathf.Abs(y) + 16f));
            if (_shopBadgeSubTab == 0 || _shopBadgeSubTab == 3)
            {
                _catalogPage = _shopBadgeSubTab;
                _badgeCatalog = contentRt;
                float bottom = Mathf.Max(0f, contentRt.sizeDelta.y - vpImg.rectTransform.rect.height);
                contentRt.anchoredPosition = new Vector2(0f, Mathf.Clamp(badgeOffset, 0f, bottom));
            }
            var scroll = trayGo.AddComponent<ScrollRect>();
            scroll.viewport = vpImg.rectTransform;
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
        }

        private Texture2D GetCachedWeaponTexture(int wRow)
        {
            int idx = Mathf.Clamp(wRow, 0, SlotArt.Length - 1);
            if (_slotWeaponTextures[idx] == null)
            {
                _slotWeaponTextures[idx] = RuntimeModelLoader.LoadTextureFromDiskOrResources("Icons", SlotArt[idx] + ".png");
            }
            return _slotWeaponTextures[idx];
        }

        private static Color32 GetSkinRarityColor(int skinId)
        {
            if (skinId >= 10) return new Color32(255, 174, 26, 255); // Legendary #FFAE1A
            if (skinId >= 7) return new Color32(168, 77, 255, 255);  // Epic #A84DFF
            if (skinId >= 4) return new Color32(47, 134, 255, 255);  // Rare #2F86FF
            return new Color32(126, 134, 145, 255);                  // Common #7E8691
        }

        private void BuildSlotMachineScreen()
        {
            var root = CreateFullScreenPanel("Screen_SlotMachine", new Color32(10, 7, 9, 206));
            _panels[GameScreen.SlotMachine] = root;

            var mid = new Vector2(0.5f, 0.5f);
            // Physical 1990s mahogany & antique brass 777 casino slot cabinet (exact 934:756 aspect -> 1160x938)
            var cabinetGo = new GameObject("SlotCabinet");
            cabinetGo.transform.SetParent(root.transform, false);
            var cabinetRaw = cabinetGo.AddComponent<RawImage>();
            cabinetRaw.texture = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "slot_cabinet_777.png");
            cabinetRaw.color = cabinetRaw.texture ? Color.white : (Color)IndieInk;
            cabinetRaw.raycastTarget = true;
            var cabRt = cabinetRaw.rectTransform;
            cabRt.anchorMin = cabRt.anchorMax = mid;
            cabRt.pivot = new Vector2(0.48f, 0.5f); // Center the reel and controls, not the protruding lever.
            cabRt.anchoredPosition = new Vector2(0f, -4f);
            cabRt.sizeDelta = new Vector2(1160f, 938f);

            // Replace the baked lettering inside the existing brass badge with live type.
            var badge = CreateBox(cabinetGo.transform, "SlotBadgeFace", new Vector2(556f, -77f),
                new Vector2(108f, 58f), Vector2.up, Vector2.up, mid, new Color32(24, 19, 26, 255));
            badge.GetComponent<Image>().raycastTarget = false;
            CreateIndieText(badge.transform, "SlotBadgeLetters", "HR", 43,
                new Color32(249, 214, 126, 255), Vector2.zero, new Vector2(108f, 58f),
                TextAnchor.MiddleCenter, mid, mid, LocalizationDB.GetDisplayFont());

            // 1. TOP DARK PLUM VELVET HEADER PLATE (measured exact anchors inside slot_cabinet_777.png)
            var headerArea = new GameObject("SlotHeaderPlate");
            headerArea.transform.SetParent(cabinetGo.transform, false);
            var hRt = headerArea.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.165f, 0.722f);
            hRt.anchorMax = new Vector2(0.795f, 0.855f);
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;

            _slotHeadlineText = CreateIndieText(headerArea.transform, "SlotHeadline",
                LocalizationDB.T("АВТОМАТ ВЕРОНИКИ", "VERONIKA'S SLOT", "维罗妮卡老虎机"),
                28, new Color32(249, 214, 126, 255), new Vector2(0f, -14f), new Vector2(680f, 42f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), heavy: true);
            AddTextKeyline(_slotHeadlineText, IndieInk);
            FitLabelWithinCell(_slotHeadlineText, 22);

            _slotSubText = CreateIndieText(headerArea.transform, "SlotSub",
                LocalizationDB.T("Крутим подпольный барабан...", "Spinning the underground reel...", "地下老虎机飞速转动中…"),
                20, new Color32(252, 242, 220, 255), new Vector2(0f, 14f), new Vector2(690f, 36f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), heavy: false);
            AddTextShadow(_slotSubText);
            FitLabelWithinCell(_slotSubText, 16);

            _slotReceiptText = CreateIndieText(headerArea.transform, "SlotReceipt", string.Empty,
                18, new Color32(255, 215, 136, 255), new Vector2(0f, 4f), new Vector2(708f, 30f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), heavy: false);
            FitLabelWithinCell(_slotReceiptText, 15);

            // 2. RECESSED BEVELED BRASS REEL WINDOW (pixel-exact anchors inside slot_cabinet_777.png)
            var viewport = new GameObject("SlotReelViewport");
            viewport.transform.SetParent(cabinetGo.transform, false);
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color32(10, 8, 11, 255);
            vpImg.raycastTarget = false;
            var vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(0.205f, 0.330f);
            vpRt.anchorMax = new Vector2(0.755f, 0.625f);
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            viewport.AddComponent<RectMask2D>();

            // Subtle warm backlit drum highlight behind center winning zone
            var centerGlowGo = new GameObject("CenterDrumHighlight");
            centerGlowGo.transform.SetParent(viewport.transform, false);
            var centerGlow = centerGlowGo.AddComponent<Image>();
            centerGlow.color = new Color32(255, 198, 72, 24);
            centerGlow.raycastTarget = false;
            var cgRt = centerGlow.rectTransform;
            cgRt.anchorMin = new Vector2(0.5f, 0f);
            cgRt.anchorMax = new Vector2(0.5f, 1f);
            cgRt.pivot = mid;
            cgRt.anchoredPosition = Vector2.zero;
            cgRt.sizeDelta = new Vector2(182f, 0f);

            // Horizontal strip with the first ticket centered on the pointer.
            var stripGo = new GameObject("SlotStrip");
            stripGo.transform.SetParent(viewport.transform, false);
            _slotStripRoot = stripGo.AddComponent<RectTransform>();
            _slotStripRoot.anchorMin = _slotStripRoot.anchorMax = mid;
            _slotStripRoot.pivot = new Vector2(0f, 0.5f);
            _slotStripRoot.anchoredPosition = Vector2.zero;
            _slotStripRoot.sizeDelta = new Vector2(SlotCardCount * SlotCardStride, 246f);

            var foilTex = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "slot_card_foil_bg.png");
            var glowSprite = GetIndieSprite("slot_card_glow.png", Vector4.zero);
            var glassVignetteTex = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "slot_glass_vignette.png");

            // Pre-build 40 rich dark-obsidian collectible foil cards (tinted weapon + radial rarity spotlight!)
            for (int i = 0; i < SlotCardCount; i++)
            {
                // The last two tickets are beyond the glass even at the stop (35).
                // Wrap their views to the left of zero. Ticket indices and travel stay unchanged.
                int column = i >= SlotCardCount - 2 ? i - SlotCardCount : i;
                var cardRoot = CreateBox(_slotStripRoot, $"SlotCard_{i}", new Vector2(column * SlotCardStride, 0f),
                    new Vector2(174f, 242f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), mid, new Color32(95, 76, 46, 255));
                var borderImg = cardRoot.GetComponent<Image>();
                borderImg.raycastTarget = false;
                _slotCardRects[i] = cardRoot.GetComponent<RectTransform>();
                _slotCardBorders[i] = borderImg;

                // Dark obsidian foil card interior
                var foilGo = new GameObject("FoilBg");
                foilGo.transform.SetParent(cardRoot.transform, false);
                var foilRaw = foilGo.AddComponent<RawImage>();
                foilRaw.texture = foilTex;
                foilRaw.color = foilTex != null ? Color.white : new Color32(22, 18, 22, 255);
                foilRaw.raycastTarget = false;
                StretchFull(foilRaw.rectTransform, 3f);

                // Radial glowing aura spotlight behind weapon (tinted dynamically with skin swatch color!)
                var auraGo = new GameObject("SkinAura");
                auraGo.transform.SetParent(foilGo.transform, false);
                var auraImg = auraGo.AddComponent<Image>();
                auraImg.sprite = glowSprite;
                auraImg.color = new Color(1f, 0.72f, 0.2f, 0.58f);
                auraImg.raycastTarget = false;
                var auraRt = auraImg.rectTransform;
                auraRt.anchorMin = auraRt.anchorMax = auraRt.pivot = new Vector2(0.5f, 0.60f);
                auraRt.anchoredPosition = Vector2.zero;
                auraRt.sizeDelta = new Vector2(158f, 158f);
                _slotCardSwatches[i] = auraImg;

                // Glowing rarity top accent bar
                var stripe = CreateBox(foilGo.transform, "RarityStripe", new Vector2(0f, -2f),
                    new Vector2(158f, 7f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Color32(126, 134, 145, 255));
                var stripeImg = stripe.GetComponent<Image>();
                stripeImg.raycastTarget = false;
                _slotCardRarityStripes[i] = stripeImg;

                // Large bold weapon silhouette (tinted subtly toward the skin's actual metallic/neon finish!)
                var iconGo = new GameObject("WeaponIcon");
                iconGo.transform.SetParent(foilGo.transform, false);
                var iconRaw = iconGo.AddComponent<RawImage>();
                iconRaw.color = Color.white;
                iconRaw.raycastTarget = false;
                var iconRt = iconRaw.rectTransform;
                iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.60f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(128f, 106f);
                _slotCardWeaponIcons[i] = iconRaw;

                // Dark translucent title plate at bottom of foil card
                var labelPlate = CreateBox(foilGo.transform, "LabelPlate", new Vector2(0f, 4f),
                    new Vector2(160f, 52f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Color32(10, 8, 12, 204));
                labelPlate.GetComponent<Image>().raycastTarget = false;
                TicketEdge.Cut(labelPlate, new Color32(72, 53, 40, 235), 8f, 1.5f);

                var lblGo = new GameObject("SkinName");
                lblGo.transform.SetParent(labelPlate.transform, false);
                var lbl = lblGo.AddComponent<Text>();
                lbl.font = GetIndieHeavyFont();
                lbl.text = string.Empty;
                lbl.fontSize = 14;
                lbl.lineSpacing = 0.98f;
                lbl.color = new Color32(252, 242, 222, 255);
                lbl.alignment = TextAnchor.MiddleCenter;
                lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                lbl.verticalOverflow = VerticalWrapMode.Truncate;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 11;
                lbl.resizeTextMaxSize = 14;
                lbl.raycastTarget = false;
                StretchFull(lbl.rectTransform, 6f);
                AddTextShadow(lbl);
                _slotCardLabels[i] = lbl;
            }

            // 3D curved glass drum edge shadow + subtle top glass glare across viewport
            if (glassVignetteTex != null)
            {
                var vigGo = new GameObject("GlassCylinderVignette");
                vigGo.transform.SetParent(viewport.transform, false);
                var vigRaw = vigGo.AddComponent<RawImage>();
                vigRaw.texture = glassVignetteTex;
                vigRaw.color = Color.white;
                vigRaw.raycastTarget = false;
                StretchFull(vigRaw.rectTransform);
            }

            // Sleek antique-gold center pointer needles on top/bottom brass trim (never cuts across card text!)
            var topNeedleGo = new GameObject("TopPointerNeedle");
            topNeedleGo.transform.SetParent(cabinetGo.transform, false);
            var topNeedle = topNeedleGo.AddComponent<Image>();
            topNeedle.sprite = _slotNeedleDownSprite;
            topNeedle.color = new Color32(255, 206, 78, 255);
            topNeedle.raycastTarget = false;
            var tnRt = topNeedle.rectTransform;
            tnRt.anchorMin = tnRt.anchorMax = new Vector2(0.480f, 0.625f);
            tnRt.pivot = new Vector2(0.5f, 0.45f);
            tnRt.anchoredPosition = Vector2.zero;
            tnRt.sizeDelta = new Vector2(36f, 28f);

            var botNeedleGo = new GameObject("BottomPointerNeedle");
            botNeedleGo.transform.SetParent(cabinetGo.transform, false);
            var botNeedle = botNeedleGo.AddComponent<Image>();
            botNeedle.sprite = _slotNeedleUpSprite;
            botNeedle.color = new Color32(255, 206, 78, 255);
            botNeedle.raycastTarget = false;
            var bnRt = botNeedle.rectTransform;
            bnRt.anchorMin = bnRt.anchorMax = new Vector2(0.480f, 0.330f);
            bnRt.pivot = new Vector2(0.5f, 0.55f);
            bnRt.anchoredPosition = Vector2.zero;
            bnRt.sizeDelta = new Vector2(36f, 28f);

            // 3. LOWER BRASS CONTROL DECK TRAY (buttons sit cleanly on the physical console deck!)
            _slotButtonsRow = new GameObject("SlotButtons");
            _slotButtonsRow.transform.SetParent(cabinetGo.transform, false);
            var bRt = _slotButtonsRow.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.130f, 0.145f);
            bRt.anchorMax = new Vector2(0.830f, 0.242f);
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;

            ConfigureCenteredButtonRow(_slotButtonsRow, 16f);

            CreateIndieStickerButton(_slotButtonsRow.transform, "EquipPrize",
                LocalizationDB.T("НАДЕТЬ СКИН", "EQUIP SKIN", "装备皮肤"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                Vector2.zero, new Vector2(270f, 60f), () => FinishSlotMachine(true),
                iconFile: "indie_icon_play.png", fontSize: 21, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            var store = CreateIndieStickerButton(_slotButtonsRow.transform, "StorePrize",
                LocalizationDB.T("В КОЛЛЕКЦИЮ", "STORE IN COLLECTION", "收入图鉴"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                Vector2.zero, new Vector2(260f, 60f), () => FinishSlotMachine(false),
                iconFile: null, fontSize: 18, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            var again = CreateIndieStickerButton(_slotButtonsRow.transform, "SpinAgain777",
                LocalizationDB.FormatT("ЕЩЁ РАЗ (${0})", "SPIN AGAIN (${0})", PaidSlotSpinCost),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                Vector2.zero, new Vector2(220f, 60f), () => TryTriggerPaidSlotSpin(GameStateManager.Instance),
                iconFile: null, fontSize: 18, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            _slotStoreText = store.transform.Find("Label").GetComponent<Text>();
            FitLabelWithinCell(_slotStoreText, 15);
            _slotTerms = CreateIndieText(cabinetGo.transform, "SlotTerms", string.Empty,
                20, IndieCream, new Vector2(0f, 76f), new Vector2(812f, 48f),
                TextAnchor.MiddleCenter, new Vector2(0.48f, 0f), new Vector2(0.5f, 0.5f), heavy: false);
            _slotTerms.raycastTarget = false;
            AddTextShadow(_slotTerms);
            FitLabelWithinCell(_slotTerms, 16);

            _spinAgainText = again.transform.Find("Label").GetComponent<Text>();
            FitLabelWithinCell(_spinAgainText, 15);
            _slotButtonsRow.SetActive(false);
            _slotStripPopulated = false;
            _slotLastTickIndex = -1;
            _slotLastElapsed = -1f;
        }

        private static void ConfigureCenteredButtonRow(GameObject row, float spacing)
        {
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        }

        private void RememberSpinPrice(GameStateManager game)
        {
            _quotedCoupon = game.SlotCoupons > 0;
            _quotedGuest = GameSaveSystem.HostOwnsCheckpoint;
        }

        private bool SpinPriceChanged(GameStateManager game) =>
            _quotedCoupon != (game.SlotCoupons > 0) || _quotedGuest != GameSaveSystem.HostOwnsCheckpoint;

        private static bool OverSpinLimit(GameStateManager game) =>
            EconomyProgressionConfig.GetPlayerCount() > 1 && game.CoopSpinAllowance < PaidSlotSpinCost;

        private static string SpinLimitHint(GameStateManager game) => string.Format(LocalizationDB.T(
            "Лимит на этаже 20%. Осталось ${0} из нужных ${1}.",
            "20% floor limit. ${0} left, ${1} needed.",
            "本层限额为 20%。剩余 ${0}，需要 ${1}。"), game.CoopSpinAllowance, PaidSlotSpinCost);

        private static string SpinTerms(GameStateManager game)
        {
            // The shop always draws Rare or better. Count only those 45
            // designs, excluding the common designs on the passing cards.
            int owned = 0;
            for (int row = 0; row < 5; row++)
                for (int id = 4; id <= 12; id++)
                    if (game.HasWeaponSkin(GameStateManager.WeaponOrder[row], id)) owned++;
            string series = owned == 45
                ? LocalizationDB.T("Серия собрана. ", "Set complete. ", "已集齐。")
                : LocalizationDB.T("В серии ", "Set: ", "已收集 ") + owned + "/45. ";
            string stock = game.CoffeeCharges < game.MaxCoffeeCharges
                ? LocalizationDB.T("кофе", "coffee", "咖啡")
                : game.BaitStock < int.MaxValue
                    ? LocalizationDB.T("приманка Wi-Fi", "Wi-Fi bait", "Wi-Fi 诱饵")
                    : LocalizationDB.T("запас полон", "stock full", "库存已满");
            if (game.SlotCoupons > 0)
                return series + LocalizationDB.T("Дубль за купон: ", "Coupon duplicate: ", "用券重复：") + stock;
            if (GameSaveSystem.HostOwnsCheckpoint)
                return series + LocalizationDB.T("Платить может ведущий.", "Only the host can pay.", "仅房主可付款。");
            if (OverSpinLimit(game)) return SpinLimitHint(game);
            if (game.CoffeeCharges >= game.MaxCoffeeCharges && game.BaitStock == int.MaxValue)
                return series + LocalizationDB.T("Дубль: деньги и купон.", "Duplicate: cash and a coupon.", "重复：现金和兑换券。");
            return series + LocalizationDB.T("Дубль: деньги, купон и ", "Duplicate: cash, coupon & ", "重复：现金、券和") + stock;
        }

        private void ResetAndPopulateSlotStrip()
        {
            var gsm = GameStateManager.Instance;
            _slotLastTickIndex = -1;
            _slotLastElapsed = -1f;
            _slotStripPopulated = false;

            if (gsm == null || gsm.Slot == null || _slotStripRoot == null) return;

            _slotRefusalUntil = 0f;
            RememberSpinPrice(gsm);
            _slotOpenedFrame = Time.frameCount;
            _slotTerms.text = gsm.Slot.Active
                ? LocalizationDB.T("[Пробел] Сразу к результату", "[Space] Show result", "[空格] 查看结果")
                : LocalizationDB.T("[Esc] Назад", "[Esc] Back", "[Esc] 返回");
            _slotStoreText.text = gsm.Slot.Duplicate
                ? LocalizationDB.T("ГОТОВО", "DONE", "完成")
                : LocalizationDB.T("В КОЛЛЕКЦИЮ", "STORE IN COLLECTION", "收入图鉴");
            _slotReceiptText.text = string.Empty;
            _slotSubText.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            _spinAgainText.text = gsm.SlotCoupons > 0
                ? LocalizationDB.T("ЗА КУПОН", "USE COUPON", "使用兑换券")
                : string.Format(LocalizationDB.T("ЕЩЁ РАЗ (${0})", "SPIN AGAIN (${0})", "再转一次 (${0})"), PaidSlotSpinCost);

            for (int i = 0; i < SlotCardCount; i++)
            {
                int skinId = Mathf.Clamp(gsm.Slot.TicketSkinIds[i], 0, GameStateManager.WeaponSkinNamesRu.Length - 1);
                int wRow = Mathf.Clamp(gsm.Slot.TicketWeaponRows[i], 0, SlotArt.Length - 1);
                Color rarityCol = GetSkinRarityColor(skinId);
                Color skinSwatch = GameStateManager.WeaponSkinSwatches[skinId];

                if (_slotCardRects[i] != null) _slotCardRects[i].localScale = Vector3.one;
                if (_slotCardBorders[i] != null) _slotCardBorders[i].color = Color.Lerp(new Color32(82, 66, 44, 255), rarityCol, 0.55f);
                if (_slotCardRarityStripes[i] != null) _slotCardRarityStripes[i].color = rarityCol;
                if (_slotCardWeaponIcons[i] != null)
                {
                    _slotCardWeaponIcons[i].texture = GetCachedWeaponTexture(wRow);
                    // Tint weapon toward the actual skin color so every card visibly showcases that finish!
                    _slotCardWeaponIcons[i].color = skinId == 0 ? Color.white : Color.Lerp(Color.white, skinSwatch, 0.50f);
                }
                if (_slotCardSwatches[i] != null)
                {
                    // Radial spotlight behind weapon glows with the skin's color!
                    Color glowCol = skinId == 0 ? rarityCol : skinSwatch;
                    glowCol.a = 0.62f;
                    _slotCardSwatches[i].color = glowCol;
                }
                if (_slotCardLabels[i] != null) _slotCardLabels[i].text = LocalizationDB.Tr(GameStateManager.WeaponSkinNamesRu[skinId]);
            }

            _slotStripRoot.anchoredPosition = new Vector2(-gsm.Slot.Position * SlotCardStride, 0f);
            if (_slotButtonsRow != null) _slotButtonsRow.SetActive(false);
            _slotStripPopulated = true;
        }

        private void UpdateSlotMachine()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.SlotMachine) return;
            if (!gsm.Slot.Active)
            {
                if (GameInput.GetKeyDown(KeyCode.Escape)) gsm.SetScreen(GameScreen.Playing);
                return;
            }

            if (!_slotStripPopulated || gsm.Slot.Elapsed < _slotLastElapsed || SpinPriceChanged(gsm))
            {
                ResetAndPopulateSlotStrip();
            }

            bool wasRevealed = gsm.Slot.Revealed;
            if (!wasRevealed && _slotOpenedFrame != Time.frameCount && GameInput.GetKeyDown(KeyCode.Space))
                gsm.Slot.Elapsed = SlotRouletteState.SpinDuration;
            else gsm.Slot.Elapsed += HowToVibeCoder.Core.GameStateManager.UnscaledStep;
            _slotLastElapsed = gsm.Slot.Elapsed;

            float pos = gsm.Slot.Position;
            if (_slotStripRoot != null)
            {
                _slotStripRoot.anchoredPosition = new Vector2(-pos * SlotCardStride, 0f);
            }

            int tickIdx = Mathf.FloorToInt(pos);
            if (!gsm.Slot.Revealed && tickIdx > _slotLastTickIndex)
            {
                _slotLastTickIndex = tickIdx;
                StudioAudioSystem.Instance?.PlayRewardSfx("case_tick", 0.55f, 1.05f);
            }

            if (!gsm.Slot.Revealed)
            {
                int idx = Mathf.Clamp(Mathf.RoundToInt(pos), 0, SlotCardCount - 1);
                int skinId = Mathf.Clamp(gsm.Slot.TicketSkinIds[idx], 0, GameStateManager.WeaponSkinNamesRu.Length - 1);
                int wRow = Mathf.Clamp(gsm.Slot.TicketWeaponRows[idx], 0, GameStateManager.WeaponCatalog.Length - 1);
                _slotHeadlineText.text = gsm.PocketFrogCount > 0
                    ? LocalizationDB.T("ЖАБЫЧ, УБЕРИ ЛАПУ С КНОПКИ!", "FROG, PAWS OFF THE BUTTON!", "小蛙，爪子别碰按钮！")
                    : LocalizationDB.T("ВЕРОНИКА СВЕРЯЕТ ЗВЁЗДЫ", "VERONIKA IS CHECKING THE STARS", "维罗妮卡正在核对星象");
                _slotSubText.text = LocalizationDB.Tr(GameStateManager.WeaponCatalog[wRow].TitleRu)
                    + "  —  " + LocalizationDB.Tr(GameStateManager.WeaponSkinNamesRu[skinId]);
                _slotButtonsRow.SetActive(false);
            }
            else
            {
                if (!wasRevealed)
                {
                    StudioAudioSystem.Instance?.PlayRewardSfx(gsm.Slot.PrizeSkinId >= 7 ? "slot_win_jackpot" : "slot_win_fanfare", 0.95f);
                }
                int winIdx = SlotRouletteState.WinnerIndex;
                int skinId = Mathf.Clamp(gsm.Slot.PrizeSkinId, 0, GameStateManager.WeaponSkinNamesRu.Length - 1);
                int wRow = Mathf.Clamp(gsm.Slot.PrizeWeaponRow, 0, GameStateManager.WeaponCatalog.Length - 1);

                // Pulse/highlight the winning card with a golden border + juicy Balatro heartbeat
                float pulse = 0.5f + 0.5f * Mathf.Sin(gsm.Slot.RevealAge * 7.5f);
                if (_slotCardBorders[winIdx] != null)
                {
                    _slotCardBorders[winIdx].color = Color.Lerp(IndieAmber, new Color32(255, 232, 128, 255), pulse);
                }
                if (_slotCardRects[winIdx] != null)
                {
                    float scale = 1.03f + 0.035f * pulse;
                    _slotCardRects[winIdx].localScale = new Vector3(scale, scale, 1f);
                }

                bool duplicate = gsm.Slot.Duplicate;
                _slotHeadlineText.text = duplicate
                    ? LocalizationDB.T("ПОВТОРНЫЙ СКИН", "DUPLICATE SKIN", "重复皮肤")
                        + (gsm.Slot.Cashback > 0 ? "  +$" + gsm.Slot.Cashback : "")
                    : skinId >= 10
                        ? LocalizationDB.T("НОВЫЙ ЛЕГЕНДАРНЫЙ СКИН!", "NEW LEGENDARY SKIN!", "新传说皮肤！")
                        : LocalizationDB.T("НОВЫЙ СКИН В КОЛЛЕКЦИИ", "NEW SKIN IN YOUR COLLECTION", "已收集新皮肤");
                string skinName = LocalizationDB.Tr(GameStateManager.WeaponSkinNamesRu[skinId]);
                string weaponName = LocalizationDB.Tr(GameStateManager.WeaponCatalog[wRow].TitleRu);
                _slotSubText.text = $"{skinName} — {weaponName}";
                bool declined = Time.unscaledTime < _slotRefusalUntil;
                _slotReceiptText.text = declined ? _slotRefusal : gsm.Slot.CurrentReceiptCaption;
                _slotReceiptText.color = declined ? new Color32(255, 178, 166, 255) : new Color32(255, 215, 136, 255);
                _slotSubText.rectTransform.anchoredPosition = new Vector2(0f, _slotReceiptText.text.Length > 0 ? 33f : 14f);
                if (!_slotButtonsRow.activeSelf) _slotTerms.text = SpinTerms(gsm);
                _slotButtonsRow.SetActive(true);

                if (GameInput.GetKeyDown(KeyCode.Return) || GameInput.GetKeyDown(KeyCode.KeypadEnter)) FinishSlotMachine(true);
                else if (GameInput.GetKeyDown(KeyCode.Escape)) FinishSlotMachine(false);
            }
        }

        // The ordinary banner belongs to the hidden play HUD. Mirror refusals here too.
        private void ShowSpinRefusal(GameStateManager gsm, string reason, float seconds)
        {
            if (gsm.CurrentScreen == GameScreen.Shop && _shopSpinStatus)
                _shopSpinStatus.text = reason;
            else if (gsm.CurrentScreen == GameScreen.SlotMachine)
            {
                _slotRefusal = reason;
                _slotRefusalUntil = Time.unscaledTime + seconds;
            }
        }

        private bool TryTriggerPaidSlotSpin(GameStateManager gsm)
        {
            if (_chargingSpin || gsm == null) return false;
            if (gsm.CurrentScreen == GameScreen.SlotMachine)
            {
                // A stale click, a skip, or Enter on a selected button may
                // finish the current reveal, never pay for the next one.
                if (!gsm.Slot.Active || !gsm.Slot.Revealed || GameInput.GetKeyDown(KeyCode.Return) ||
                    GameInput.GetKeyDown(KeyCode.KeypadEnter) || GameInput.GetKeyDown(KeyCode.Escape) ||
                    GameInput.GetKeyDown(KeyCode.Space)) return false;
            }
            else if (gsm.CurrentScreen != GameScreen.Shop) return false;
            else if (gsm.Slot.Active)
            {
                gsm.SetScreen(GameScreen.SlotMachine);
                return true;
            }

            // Never silently switch the displayed coupon for a cash charge.
            if (SpinPriceChanged(gsm))
            {
                if (gsm.CurrentScreen == GameScreen.Shop) RebuildShopEntries();
                else ResetAndPopulateSlotStrip();
                return false;
            }
            _chargingSpin = true;
            try { return ChargeSpin(gsm); }
            finally { _chargingSpin = false; }
        }

        private bool ChargeSpin(GameStateManager gsm)
        {
            if (gsm.SlotCoupons > 0)
            {
                gsm.SlotCoupons--;
                gsm.Slot.StartShopRoll(gsm, coupon: true);
                if (gsm.CurrentScreen == GameScreen.SlotMachine) ResetAndPopulateSlotStrip();
                else gsm.SetScreen(GameScreen.SlotMachine);
                return true;
            }

            if (GameSaveSystem.HostOwnsCheckpoint)
            {
                ShowSpinRefusal(gsm, LocalizationDB.T("За деньги крутит ведущий. Можно за свой купон.",
                    "Only the host can pay. You can use your coupon.", "仅房主可付费。你可以用自己的兑换券。"), 3.4f);
                return false;
            }

            if (OverSpinLimit(gsm))
            {
                StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 0.72f);
                string reason = SpinLimitHint(gsm);
                gsm.RequestBanner(reason, 3.4f);
                ShowSpinRefusal(gsm, reason, 3.4f);
                return false;
            }

            if (!gsm.TrySpendForSpin(PaidSlotSpinCost))
            {
                StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 0.72f);
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Не хватает кэша для крутки 777 (нужно ${0}).",
                    "Not enough cash for 777 spin (need ${0}).", PaidSlotSpinCost), 2.4f);
                ShowSpinRefusal(gsm, string.Format(LocalizationDB.T(
                    "Недостаточно денег. Нужно ${0}", "Not enough cash. You need ${0}", "现金不足，需要 ${0}"), PaidSlotSpinCost), 2.4f);
                return false;
            }

            gsm.Slot.StartShopRoll(gsm, coupon: false);
            if (gsm.CurrentScreen == GameScreen.SlotMachine) ResetAndPopulateSlotStrip();
            else gsm.SetScreen(GameScreen.SlotMachine);
            return true;
        }

        private void FinishSlotMachine(bool equip)
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || _chargingSpin || gsm.CurrentScreen != GameScreen.SlotMachine || !gsm.Slot.Active) return;
            if (equip)
            {
                gsm.EquipWeaponSkin(GameStateManager.WeaponOrder[gsm.Slot.PrizeWeaponRow], gsm.Slot.PrizeSkinId);
            }
            gsm.Slot.Active = false;
            gsm.SetScreen(GameScreen.Playing);
            gsm.TryTriggerStoryBeat(1 << 3, gsm.PocketFrogCount > 0
                ? LocalizationDB.T("Петрович: Жабыч, дай и мне нажать.\nВероника: За сияющего кадра крутим бесплатно.",
                    "Petrovich: Frog, let me press it too.\nVeronika: Bring a shiny coder for a free spin.",
                    "彼得罗维奇：小蛙，也让我按一下。\n维罗妮卡：带个闪光程序员来，免费转一次。")
                : LocalizationDB.T("Петрович: А за спасибо?\nВероника: За сияющего кадра. Тогда бесплатно.",
                    "Petrovich: Will a thank-you do?\nVeronika: A shiny coder will. Then it’s free.",
                    "彼得罗维奇：说声谢谢能转吗？\n维罗妮卡：带个闪光程序员来就能免费转。"), 4.2f, queue: false);
        }

        // ============================================================
        // 8. ELEVATOR SOLDERING MINIGAME (TACTILE 0.45s SOLDER + SPARKS)
        // ============================================================
        private void BuildSolderingMinigameScreen()
        {
            var root = CreateFullScreenPanel("Screen_Soldering", new Color32(10, 9, 11, 214));
            _panels[GameScreen.SolderingMinigame] = root;

            var center = Vector2.one * 0.5f;
            var box = CreateBox(root.transform, "JunctionBox", Vector2.zero, new Vector2(1280f, 720f), center, center, center, Color.clear);
            AddSubtleCardTexture(box.transform, "UI", "elevator_box_bg.png", 1f);

            CreateIndieText(box.transform, "Nameplate",
                LocalizationDB.T("СЕВЕРНЫЙ ЛИФТ", "NORTH ELEVATOR", "北翼电梯"),
                24, ColSepiaInk, new Vector2(285f, -104f), new Vector2(313f, 66f), TextAnchor.MiddleCenter, heavy: true, keyline: IndieCream);

            // Center the back sticker inside the junction box art's upper-right readout.
            CreateIndieStickerButton(box.transform, "BtnSolderBack",
                LocalizationDB.T("ESC  НАЗАД", "ESC  BACK", "ESC  返回"),
                "indie_btn_crimson.png", new Vector4(28, 36, 32, 28), IndieWhite,
                new Vector2(880f, -138f), new Vector2(204f, 54f),
                CancelSoldering,
                fontSize: 18, align: TextAnchor.MiddleCenter);

            _solderStatusText = CreateIndieText(box.transform, "SolderStatus",
                LocalizationDB.T("Припаяй все 4 контакта (клик или клавиши 1–4).", "Solder all 4 pins (click or keys 1–4).", "焊接全部 4 个触点（点击或按 1–4）。"),
                20, IndieCream, new Vector2(228f, -562f), new Vector2(824f, 46f), TextAnchor.MiddleCenter, heavy: true);
            AddTextKeyline(_solderStatusText, IndieInk);

            for (int i = 0; i < _solderPinPositions.Length; i++)
            {
                int contact = i;
                Vector2 pinPos = _solderPinPositions[i];

                // Molten golden solder glow bead behind/around pad
                var glowGo = new GameObject("SolderGlow_" + i);
                glowGo.transform.SetParent(box.transform, false);
                var glowImg = glowGo.AddComponent<Image>();
                glowImg.sprite = _solderGlowSprite;
                glowImg.color = new Color(1f, 0.78f, 0.22f, 0f);
                glowImg.raycastTarget = false;
                var grt = glowImg.rectTransform;
                grt.anchorMin = grt.anchorMax = Vector2.up;
                grt.pivot = center;
                grt.anchoredPosition = pinPos;
                grt.sizeDelta = new Vector2(78f, 78f);
                _solderWireGlows[i] = glowImg;

                // Tactile pin button (46x46) centered on pinPos
                var pinGo = CreateBox(box.transform, "Wire_" + i, pinPos + new Vector2(-23f, 23f), new Vector2(46f, 46f),
                    Vector2.up, Vector2.up, Vector2.up, i == 2 ? new Color32(198, 146, 42, 255) : new Color32(92, 62, 38, 255));
                TicketEdge.Cut(pinGo, IndieInk, 16f, 2.4f, pin: true);

                var pinLbl = CreateIndieText(pinGo.transform, "Label", (i + 1).ToString(), 20, i == 2 ? IndieInk : IndieCream,
                    Vector2.zero, new Vector2(42f, 42f), TextAnchor.MiddleCenter, center, center, heavy: true);

                var button = pinGo.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => OnSolderPinClicked(contact));
                pinGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(0f);

                _solderWireButtons[i] = button;
                _solderWireBgs[i] = pinGo.GetComponent<Image>();
                _solderWireLabels[i] = pinLbl;
            }

            // Flying molten spark flecks (animated during 0.45s pin soldering!)
            for (int s = 0; s < _solderSparks.Length; s++)
            {
                var spGo = new GameObject("SolderSpark_" + s);
                spGo.transform.SetParent(box.transform, false);
                var spImg = spGo.AddComponent<Image>();
                spImg.sprite = _knobSprite;
                spImg.color = new Color(1f, 0.86f, 0.32f, 0f);
                spImg.raycastTarget = false;
                var srt = spImg.rectTransform;
                srt.anchorMin = srt.anchorMax = Vector2.up;
                srt.pivot = center;
                srt.sizeDelta = new Vector2(10f, 10f);
                _solderSparks[s] = srt;
                _solderSparkImgs[s] = spImg;
            }

            var iron = new GameObject("SolderingIron").AddComponent<RawImage>();
            iron.transform.SetParent(box.transform, false);
            iron.raycastTarget = false;
            iron.texture = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "soldering_iron_sprite.png");
            _solderIron = iron.rectTransform;
            _solderIron.sizeDelta = new Vector2(224f, 225f);
            _solderIron.pivot = new Vector2(0.9408f, 0.0193f);
            _solderIron.localRotation = Quaternion.Euler(0f, 0f, 24f);
            _solderIron.anchoredPosition = SolderRest;
        }

        // Rest on the open door, clear of the contacts, status strip and Back sticker.
        private static readonly Vector2 SolderRest = new Vector2(-411f, -125f);

        private void ResetSolderingPanel()
        {
            if (_solderIron != null) _solderIron.anchoredPosition = SolderRest;
            _activeSolderPin = -1;
            _solderAnimTimer = 0f;
            _solderCompleteDelay = 0f;
            for (int i = 0; i < 4; i++)
            {
                _solderedWires[i] = false;
                if (_solderWireButtons[i] != null) _solderWireButtons[i].interactable = true;
                if (_solderWireBgs[i] != null)
                    _solderWireBgs[i].color = i == 2 ? new Color32(198, 146, 42, 255) : new Color32(92, 62, 38, 255);
                if (_solderWireLabels[i] != null)
                {
                    _solderWireLabels[i].text = (i + 1).ToString();
                    _solderWireLabels[i].color = i == 2 ? IndieInk : IndieCream;
                }
                if (_solderWireGlows[i] != null)
                {
                    _solderWireGlows[i].color = new Color(1f, 0.78f, 0.22f, 0f);
                    _solderWireGlows[i].rectTransform.localScale = Vector3.one * 0.5f;
                }
            }
            for (int s = 0; s < _solderSparks.Length; s++)
            {
                if (_solderSparkImgs[s] != null) _solderSparkImgs[s].color = new Color(1f, 0.86f, 0.32f, 0f);
            }
            if (_solderStatusText != null)
            {
                _solderStatusText.text = LocalizationDB.T(
                    "Припаяй все 4 контакта (клик или клавиши 1–4).",
                    "Solder all 4 pins (click or keys 1–4).",
                    "焊接全部 4 个触点（点击或按 1–4）。");
            }
        }

        private void OnSolderPinClicked(int wireIdx)
        {
            if (wireIdx < 0 || wireIdx >= 4) return;
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.SolderingMinigame) return;
            if (_solderedWires[wireIdx] || _activeSolderPin >= 0 || _solderCompleteDelay > 0f) return;

            _activeSolderPin = wireIdx;
            _solderAnimTimer = 0f;
            if (_solderWireButtons[wireIdx] != null) _solderWireButtons[wireIdx].interactable = false;
            if (_solderWireBgs[wireIdx] != null) _solderWireBgs[wireIdx].color = IndieAmber;
            if (_solderWireLabels[wireIdx] != null) _solderWireLabels[wireIdx].color = IndieInk;

            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.95f, 0.95f + wireIdx * 0.08f);
            if (_solderStatusText != null)
            {
                _solderStatusText.text = LocalizationDB.FormatT(
                    "Пайка контакта #{0}...",
                    "Soldering pin #{0}...",
                    wireIdx + 1);
            }
        }

        private void CancelSoldering()
        {
            // The fourth green contact commits the repair. Back and Esc cannot undo it during the reveal.
            var gsm = GameStateManager.Instance;
            if (gsm && gsm.CurrentScreen == GameScreen.SolderingMinigame && _solderCompleteDelay <= 0f)
                gsm.SetScreen(GameScreen.Playing);
        }

        private void UpdateSolderingMinigame()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            float dt = GameStateManager.UnscaledStep;

            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                CancelSoldering();
                if (gsm.CurrentScreen != GameScreen.SolderingMinigame) return;
            }

            // Finish pause after 4th emerald completes so player sees the full soldered board!
            if (_solderCompleteDelay > 0f)
            {
                _solderCompleteDelay -= dt;
                if (_solderCompleteDelay <= 0f)
                {
                    int players = LanCoopSession.Instance != null ? LanCoopSession.Instance.ConnectedPlayerCount : 1;
                    gsm.SetScreen(GameScreen.Playing);
                    ElevatorBossController.Instance?.TriggerBossSequenceAfterSoldering(players);
                }
                return;
            }

            // Keys 1..4 trigger individual pins (NO SPACE auto-win cheat!)
            for (int pin = 0; pin < 4; pin++)
            {
                if (GameInput.GetKeyDown(KeyCode.Alpha1 + pin) || GameInput.GetKeyDown(KeyCode.Keypad1 + pin))
                {
                    OnSolderPinClicked(pin);
                }
            }

            if (_activeSolderPin >= 0)
            {
                _solderAnimTimer += dt;
                float effectivePinDuration = SolderPinDuration;
                var solderProg = WeaponProgressionState.Instance;
                if (solderProg != null)
                {
                    float speedMult = Mathf.Max(0.5f, solderProg.GetAggregatedPassiveStats().PanelRepairSpeedMultiplier);
                    var solderWeaponStats = solderProg.GetAggregatedWeaponStats(WeaponType.SolderingIron);
                    if ((solderWeaponStats.SpecialFlags & OverclockSpecialFlags.FastPanelBreach) != 0)
                    {
                        speedMult *= 1.45f;
                    }
                    effectivePinDuration = Mathf.Max(0.12f, SolderPinDuration / speedMult);
                }
                float p = Mathf.Clamp01(_solderAnimTimer / effectivePinDuration);
                Vector2 pinTopLeft = _solderPinPositions[_activeSolderPin];
                // Convert JunctionBox top-left (1280x720) to center-anchored iron tip coords + micro sizzle vibration
                Vector2 jitter = new Vector2(Mathf.Sin(_solderAnimTimer * 78f), Mathf.Cos(_solderAnimTimer * 92f)) * (2.6f * (1f - p * 0.5f));
                Vector2 targetIronPos = new Vector2(pinTopLeft.x - 640f, pinTopLeft.y + 360f) + jitter;

                if (_solderIron != null)
                {
                    _solderIron.anchoredPosition = Vector2.Lerp(_solderIron.anchoredPosition, targetIronPos, 1f - Mathf.Exp(-22f * dt));
                    _solderIron.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(24f, 16f, Mathf.Sin(p * Mathf.PI)));
                }

                // Golden molten-solder glow bead expanding on the active pad
                if (_solderWireGlows[_activeSolderPin] != null)
                {
                    float glowScale = Mathf.Lerp(0.45f, 1.35f, Mathf.Sin(p * Mathf.PI * 0.85f));
                    _solderWireGlows[_activeSolderPin].rectTransform.localScale = Vector3.one * glowScale;
                    _solderWireGlows[_activeSolderPin].color = Color.Lerp(
                        new Color(1f, 0.92f, 0.45f, 0.95f),
                        new Color(1f, 0.58f, 0.12f, 0.85f), p);
                }

                // Radial golden sparks bursting outward from the molten joint
                for (int s = 0; s < _solderSparks.Length; s++)
                {
                    if (_solderSparks[s] == null || _solderSparkImgs[s] == null) continue;
                    float ang = (s / (float)_solderSparks.Length) * Mathf.PI * 2f + _activeSolderPin * 0.7f;
                    float radius = Mathf.Lerp(8f, 54f + (s % 2) * 18f, p);
                    float grav = -26f * p * p;
                    _solderSparks[s].anchoredPosition = pinTopLeft + new Vector2(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius + grav);
                    float sparkAlpha = Mathf.Clamp01(1f - p * 1.15f);
                    float sparkSize = Mathf.Lerp(11f, 4f, p);
                    _solderSparks[s].sizeDelta = new Vector2(sparkSize, sparkSize);
                    _solderSparkImgs[s].color = new Color(1f, Mathf.Lerp(0.95f, 0.55f, p), 0.22f, sparkAlpha);
                }

                if (p >= 1f)
                {
                    int donePin = _activeSolderPin;
                    _solderedWires[donePin] = true;
                    _activeSolderPin = -1;

                    // Pad turns bright emerald with permanent warm molten-gold halo
                    if (_solderWireBgs[donePin] != null) _solderWireBgs[donePin].color = new Color32(42, 206, 102, 255);
                    if (_solderWireLabels[donePin] != null)
                    {
                        _solderWireLabels[donePin].text = "OK";
                        _solderWireLabels[donePin].color = IndieInk;
                    }
                    if (_solderWireGlows[donePin] != null)
                    {
                        _solderWireGlows[donePin].rectTransform.localScale = Vector3.one * 0.85f;
                        _solderWireGlows[donePin].color = new Color(0.42f, 1f, 0.62f, 0.55f);
                    }
                    for (int s = 0; s < _solderSparks.Length; s++)
                    {
                        if (_solderSparkImgs[s] != null) _solderSparkImgs[s].color = new Color(1f, 0.86f, 0.32f, 0f);
                    }

                    int solderedCount = 0;
                    for (int k = 0; k < 4; k++) if (_solderedWires[k]) solderedCount++;

                    if (solderedCount >= 4)
                    {
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.95f, 1.25f);
                        if (_solderStatusText != null)
                        {
                            _solderStatusText.text = LocalizationDB.T(
                                "ПИТАНИЕ ВОССТАНОВЛЕНО! ЗАПУСК СЕВЕРНОГО ЛИФТА...",
                                "POWER RESTORED! ENGAGING NORTH ELEVATOR...",
                                "电力已恢复！正在启动北翼电梯…");
                        }
                        _solderCompleteDelay = 0.35f;
                        gsm.TryTriggerStoryBeat(1 << 6, LiftStartLine, 4.2f, queue: false);
                    }
                    else if (_solderStatusText != null)
                    {
                        _solderStatusText.text = solderedCount == 3 && TicketSeventeen.Pending(gsm)
                            ? LocalizationDB.T("3/4. За заявку 17 платят $250, пока лифт стоит. [Esc] Отменить ремонт",
                                "3/4. Ticket 17 pays $250 while the lift is down. [Esc] Cancel repairs",
                                "3/4。电梯修好前可交 17 号工单领取 $250。[Esc] 取消维修")
                            : LocalizationDB.FormatT(
                                "Спаяно {0}/4 контактов — припаяй остальные!",
                                "Soldered {0}/4 pins — solder the rest!",
                                solderedCount);
                    }
                }
            }
            else if (_solderIron != null)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_solderIron.parent, GameInput.MousePosition, null, out var cursor))
                {
                    bool overBoard = cursor.x is >= -378f and <= 440f && cursor.y is >= -146f and <= 62f;
                    Vector2 target = overBoard ? cursor : SolderRest;
                    _solderIron.anchoredPosition = Vector2.Lerp(_solderIron.anchoredPosition, target, 1f - Mathf.Exp(-18f * dt));
                    _solderIron.localRotation = Quaternion.Lerp(_solderIron.localRotation, Quaternion.Euler(0f, 0f, 24f), 1f - Mathf.Exp(-14f * dt));
                }
            }
        }

        // ============================================================
        // 9. MANILA PAPER ESCAPE / DECOMMISSIONING DOSSIER
        // ============================================================
        private void BuildEscapeDossierScreen()
        {
            var root = CreateFullScreenPanel("Screen_EscapeDossier", new Color32(12, 10, 11, 205));
            _panels[GameScreen.EscapeDossier] = root;

            AddSubtleCardTexture(root.transform,"UI","archive_desk_bg.png",1);
            var folder = CreateBox(root.transform, "ManilaPaper", Vector2.zero, new Vector2(720,976),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.clear);
            AddSubtleCardTexture(folder.transform, "UI", "archive_folder_sheet.png", 1f, IndieCream);
            var paper = CreateBox(folder.transform, "DossierPage_0", Vector2.zero, new Vector2(720, 976),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            _dossierPages[0] = paper;

            CreateText(paper.transform, "DossierHeader", LocalizationDB.T("ЭТАЖ 01 — БАШНЯ «ЭНТРОПИК»", "FLOOR 01 — ENTROPIC TOWER"),
                19, new Color32(96, 78, 62, 255), new Vector2(102f, -60f), new Vector2(432f, 36f), TextAnchor.MiddleLeft, true, keyline: IndieCream);

            // Tilted wet-ink crimson rubber stamp
            var stampObj = CreateBox(paper.transform, "CrimsonStamp", new Vector2(-188f, -112f), new Vector2(310f, 48f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Color.clear);
            stampObj.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, 5.5f);
            var stOut = stampObj.AddComponent<Outline>();
            stOut.effectColor = ColStampRed;
            stOut.effectDistance = new Vector2(2.5f, -2.5f);
            _dossierStampText = CreateText(stampObj.transform, "StampLbl", "", 21, ColStampRed,
                Vector2.zero, new Vector2(290f, 42f), TextAnchor.MiddleCenter, true, anchorCenter: true, keyline: IndieCream);

            _dossierTitleText = CreateText(paper.transform, "DossierTitle", "", 34, ColSepiaInk,
                new Vector2(68f, -204f), new Vector2(544f, 100f), TextAnchor.UpperLeft, true, keyline: IndieCream);
            _dossierLeadText = CreateText(paper.transform, "DossierLead", "", 22, ColSepiaInk,
                new Vector2(68f, -316f), new Vector2(584f, 76f), TextAnchor.UpperLeft, false, keyline: IndieCream);

            var b1 = CreateKeycapActionButton(paper.transform, "DossierOpt1", "1", "",
                new Vector2(65,-480), new Vector2(590,150),
                new Color32(220, 206, 174, 255), ColSepiaInk,
                () => GameStateManager.Instance?.ApplyBossVerdict(AgentVerdict.Contained), out _dossierOpt1Text);

            var b2 = CreateKeycapActionButton(paper.transform, "DossierOpt2", "2", "",
                new Vector2(65,-660), new Vector2(590,150),
                new Color32(220, 206, 174, 255), ColSepiaInk,
                () => GameStateManager.Instance?.ApplyBossVerdict(AgentVerdict.Released), out _dossierOpt2Text);
            _dossierOpt1Payout = AddVerdictAmount(b1, _dossierOpt1Text);
            _dossierOpt2Payout = AddVerdictAmount(b2, _dossierOpt2Text);

            CreateText(paper.transform, "SignOff",
                LocalizationDB.T("О доле в заводе спросить Алису. Этаж 2.", "Ask Alice about my share of the factory. Floor 2.", "去二楼找爱丽丝，问问我在工厂的股份。"),
                21, ColSepiaInk, new Vector2(68f, -397f), new Vector2(584f, 68f), TextAnchor.UpperLeft, true, keyline: IndieCream);

            var left = new Vector2(0f, 0.5f);
            var tabs = CreateBox(folder.transform, "DossierTabs", new Vector2(-8f, 52f), new Vector2(226f, 400f),
                left, left, new Vector2(1f, 0.5f), Color.clear);
            string[] labels = { "Акт", "Переписка", "Досье HR", "Коллекция", "Словарь" };
            for (int i = 0; i < labels.Length; i++)
            {
                int tab = i;
                _dossierTabs[i] = CreateIndieStickerButton(tabs.transform, "DossierTab_" + i, LocalizationDB.Tr(labels[i]),
                    "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk, new Vector2(0f, -72f * i),
                    new Vector2(226f, 68f), () => SelectDossierTab(tab), fontSize: 20, align: TextAnchor.MiddleCenter);
            }

            BuildDossierPage(folder.transform, 1, "Переписка цеха", "Стойка B12 и кулер",
                "Петрович", "«В девяносто восьмом я для «ЭНТРОПИК» собрал отладчиков Jabba-98. Лапы приделал, чтобы по стойке лазили. Теперь как B12 перегреется — весь выводок у кулера.»",
                "@buhgalter (инвентаризация)", "«Я их со счёта списать не могу, Петрович. Сдавайте в Баг-трекер: он считывает номер платы и платит за возврат. Новая плата всё равно дороже.»");
            BuildDossierPage(folder.transform, 2, "Таро-досье HR", "Личный конверт Вероники",
                "Для внутреннего пользования", "Копию наверх не посылать.",
                "ЗАПИСЬ ВЕРОНИКИ", "Пока Босс был в отъезде, карты для собеседований раскладывала я. Типы MBTI вписаны моей рукой. Приказ о найме лежит в запечатанной папке под бархатом. За каждую освобождённую ставку наверху бухгалтерия начисляет мне премию.");
            BuildDossierPage(folder.transform, 3, "Картотека", "Джаба-жаба",
                "ИЗ ЛИЧНОГО ДЕЛА", "Отладчик Jabba-98. Сборка: Петрович. В цехе прозвали багом, когда первым сбежал с перегретой стойки.",
                "ТАКТИКА ОТЛОВА", "Лови на E. Для краш-жабычей и золотых нужен сачок. Сдавай в Баг-трекер по $1 за штуку.");
            BuildDossierPage(folder.transform, 4, "Словарь цеха", "Техдолг (Шкала TD)",
                "НА ЯЗЫКЕ ЦЕХА", "Косяки цеха в общаке",
                "Опенспейс", "Когда техдолг достигает 100%, на этаже начинается авария. Примени хотфикс в серверной.");
            SelectDossierTab(0);
        }

        private void BuildDossierPage(Transform folder, int tab, string title, string subject,
            string firstHeading, string firstBody, string secondHeading, string secondBody)
        {
            var page = CreateBox(folder, "DossierPage_" + tab, Vector2.zero, new Vector2(720f, 976f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            _dossierPages[tab] = page;
            CreateText(page.transform, "PageTitle", LocalizationDB.Tr(title), 25, ColStampRed,
                new Vector2(102f, -78f), new Vector2(432f, 62f), TextAnchor.MiddleLeft, true, keyline: IndieCream);
            CreateText(page.transform, "Subject", LocalizationDB.Tr(subject), 37, ColSepiaInk,
                new Vector2(68f, -176f), new Vector2(584f, 122f), TextAnchor.MiddleLeft, true, keyline: IndieCream);
            CreateText(page.transform, "FirstHeading", LocalizationDB.Tr(firstHeading), 22, ColStampRed,
                new Vector2(68f, -334f), new Vector2(584f, 54f), TextAnchor.MiddleLeft, true, keyline: IndieCream);
            // HR has a one-line confidentiality notice and a much longer second entry.
            float bringUp = tab == 2 ? 112f : 0f;
            CreateText(page.transform, "FirstBody", LocalizationDB.Tr(firstBody), 24, ColSepiaInk,
                new Vector2(68f, -396f), new Vector2(584f, 192f - bringUp), TextAnchor.UpperLeft, false, keyline: IndieCream);
            CreateText(page.transform, "SecondHeading", LocalizationDB.Tr(secondHeading), 22, ColStampRed,
                new Vector2(68f, -603f + bringUp), new Vector2(584f, 54f), TextAnchor.MiddleLeft, true, keyline: IndieCream);
            // Leave room for the Chinese glossary's closing punctuation at 720p.
            float secondBodyWidth = tab == 4 && LocalizationDB.IsZh ? 608f : 584f;
            CreateText(page.transform, "SecondBody", LocalizationDB.Tr(secondBody), 24, ColSepiaInk,
                new Vector2(68f, -666f + bringUp), new Vector2(secondBodyWidth, 244f), TextAnchor.UpperLeft, false, keyline: IndieCream);
        }

        public void SelectDossierTab(int tab)
        {
            if (tab < 0 || tab >= _dossierPages.Length) return;
            _dossierTab = tab;
            for (int i = 0; i < _dossierPages.Length; i++)
            {
                bool selected = i == tab;
                _dossierPages[i].SetActive(selected);
                ShellTheme.SetButton(_dossierTabs[i], selected);
            }
        }

        private Text AddVerdictAmount(Button button, Text label)
        {
            label.rectTransform.offsetMax = new Vector2(-168f, -12f);
            var right = new Vector2(1f, 0.5f);
            return CreateIndieText(button.transform, "VerdictAmount", "", 24, IndieInk,
                new Vector2(-28f, 2f), new Vector2(128f, 48f), TextAnchor.MiddleRight, right, right);
        }

        private static string VerdictOutcome(bool pursuit) => pursuit
            ? LocalizationDB.Tr("Двери закрыты. Агент остался в шахте.")
            : LocalizationDB.Tr("Агент остановлен у северного лифта.");

        private void RefreshDossierTexts()
        {
            var gsm = GameStateManager.Instance;
            bool pursuit = gsm != null && gsm.BossEscapedPursuit;

            if (_dossierStampText != null)
                _dossierStampText.text = pursuit ? LocalizationDB.T("ТРЕВОГА В ШАХТЕ", "SHAFT ALERT") : LocalizationDB.T("ЭКЗЕМПЛЯР 01", "COPY 01");
            if (_dossierTitleText != null)
                _dossierTitleText.text = pursuit
                    ? LocalizationDB.T("ЭКСТРЕННЫЙ ПРОРЫВ НА 2-Й ЭТАЖ", "EMERGENCY BREAKOUT TO FLOOR 2")
                    : LocalizationDB.T("АКТ УТИЛИЗАЦИИ ИИ-АГЕНТА", "AI AGENT DECOMMISSIONING ACT");
            bool shared = gsm && gsm.SharedLiftAct;
            if (_dossierLeadText != null) _dossierLeadText.text = shared
                ? LocalizationDB.T("Теперь ты ведущий. Выбери судьбу Агента.\nКасса общая, подпись без доплаты.",
                    "You’re the host now. Decide the Agent’s fate.\nShared balance. No extra payout.",
                    "现在你是房主。请决定特工的命运。\n余额共享，签字不会额外发钱。")
                : VerdictOutcome(pursuit);
            if (_dossierStampText && gsm && gsm.HasAgentPremium)
            {
                _dossierStampText.text = LocalizationDB.Tr(gsm.LiftPayoutCapped
                    ? "ЛИМИТ КАССЫ" : LocalizationDB.AgentStopStamp);
            }
            if (_dossierOpt1Text != null) _dossierOpt1Text.text = LocalizationDB.Tr("Изолировать агента");
            if (_dossierOpt2Text != null) _dossierOpt2Text.text = LocalizationDB.Tr("Отпустить агента в сеть");
            if (gsm && _dossierOpt1Payout) _dossierOpt1Payout.text = shared ? "" : "+$" + gsm.QuoteBossVerdict(AgentVerdict.Contained);
            if (gsm && _dossierOpt2Payout) _dossierOpt2Payout.text = shared ? "" : "+$" + gsm.QuoteBossVerdict(AgentVerdict.Released);
        }

        private void UpdateDossierHotkeys()
        {
            var game = GameStateManager.Instance;
            // Entering this page on a leadership change must not turn a
            // key pressed in the office into a signature before its first draw.
            if (!game || !game.CheckLiftAuthority() || _dossierTab != 0 || game.ScreenChangedFrame == Time.frameCount)
                return;
            if (GameInput.GetKeyDown(KeyCode.Alpha1) || GameInput.GetKeyDown(KeyCode.Keypad1))
                GameStateManager.Instance?.ApplyBossVerdict(AgentVerdict.Contained);
            else if (GameInput.GetKeyDown(KeyCode.Alpha2) || GameInput.GetKeyDown(KeyCode.Keypad2))
                GameStateManager.Instance?.ApplyBossVerdict(AgentVerdict.Released);
        }

        // ============================================================
        // 10. VIRAL 2026 STEAM INDIE PAUSE CARD & FOLDER SETTINGS
        // ============================================================
        private void BuildPauseScreen()
        {
            var root = CreateFullScreenPanel("Screen_Pause", new Color32(14, 11, 10, 152));
            _panels[GameScreen.Pause] = root;

            var mid = new Vector2(0.5f, 0.5f);
            var card = CreateIndieSliced(root.transform, "PauseCard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                Vector2.zero, new Vector2(544f, 616f), mid, mid, mid);

            // Real sawtooth torn translucent masking tape holding opposite corners
            AddIndieTapeStrip(card.transform, "TapeTL", new Vector2(26f, -16f), new Vector2(0f, 1f), 28f, 148f);
            AddIndieTapeStrip(card.transform, "TapeBR", new Vector2(-34f, 24f), new Vector2(1f, 0f), 26f, 144f);

            var hdr = CreateIndieText(card.transform, "PauseTitle",
                LocalizationDB.T("ПАУЗА", "PAUSED"),
                48, IndieInk, new Vector2(-4f, -34f), new Vector2(460f, 58f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), heavy: true);
            hdr.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.0f);

            // Roomy dark-ink telemetry pills (uppercase cohesive ExtraBold!)
            const float bx = 32f;
            const float bw = 472f;
            var metaRow = CreateBox(card.transform, "PauseMetaRow", new Vector2(bx, -106f), new Vector2(bw, 44f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            metaRow.GetComponent<Image>().raycastTarget = false;

            var pillFloor = CreateIndieSliced(metaRow.transform, "PillFloor", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(0f, 0f), new Vector2(156f, 44f), Vector2.up, Vector2.up, Vector2.up);
            pillFloor.GetComponent<Image>().raycastTarget = false;
            _pauseFloorCellText = CreateIndieText(pillFloor.transform, "Lbl", FloorLabel(),
                15, IndieCream, new Vector2(-2f, 2f), new Vector2(134f, 32f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

            var pillTime = CreateIndieSliced(metaRow.transform, "PillTime", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(162f, 0f), new Vector2(138f, 44f), Vector2.up, Vector2.up, Vector2.up);
            pillTime.GetComponent<Image>().raycastTarget = false;
            _pauseTimeCellText = CreateIndieText(pillTime.transform, "Lbl", LocalizationDB.Format("СМЕНА {0:00}:{1:00}", 0, 0),
                15, IndieAmber, new Vector2(-2f, 2f), new Vector2(118f, 32f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), overrideFont: GetLocalizedReadoutFont(), heavy: true);

            var pillCash = CreateIndieSliced(metaRow.transform, "PillCash", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(306f, 0f), new Vector2(166f, 44f), Vector2.up, Vector2.up, Vector2.up);
            pillCash.GetComponent<Image>().raycastTarget = false;
            _pauseCashCellText = CreateIndieText(pillCash.transform, "Lbl", LocalizationDB.Format("КАССА ${0}", 0),
                15, new Color32(108, 236, 146, 255), new Vector2(-2f, 2f), new Vector2(146f, 32f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), overrideFont: GetLocalizedReadoutFont(), heavy: true);
            FitLabelWithinCell(_pauseCashCellText, 12);

            float y = -168f;
            _pauseResumeButton = CreateIndieStickerButton(card.transform, "Btn_Resume",
                LocalizationDB.T("ПРОДОЛЖИТЬ", "RESUME"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(bx, y), new Vector2(bw, 72f),
                () => GameStateManager.Instance?.SetScreen(GameScreen.Playing),
                iconFile: "indie_icon_play.png", fontSize: 25, tiltDeg: -0.7f, align: TextAnchor.MiddleLeft);

            y -= 84f;
            _pauseSaveButton = CreateIndieStickerButton(card.transform, "Btn_PauseSave",
                LocalizationDB.T("СОХРАНИТЬ", "SAVE GAME", "保存游戏"),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(bx, y), new Vector2(bw, 64f), () =>
                {
                    bool ok = GameSaveSystem.SaveNow();
                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, ok ? 1.08f : 0.75f);
                    if (_pauseSaveBtnLabel != null)
                    {
                        _pauseSaveBtnLabel.text = ok ? LocalizationDB.T("СОХРАНЕНО", "SAVED", "已保存")
                            : LocalizationDB.T("НЕ УДАЛОСЬ СОХРАНИТЬ", "SAVE FAILED", "保存失败");
                        _pauseSaveFeedbackTimer = 2.2f;
                    }
                },
                fontSize: 22, tiltDeg: 0.6f, align: TextAnchor.MiddleLeft);
            _pauseSaveBtnLabel = _pauseSaveButton.transform.Find("Label")?.GetComponent<Text>();

            y -= 76f;
            CreateIndieStickerButton(card.transform, "Btn_PauseSettings",
                LocalizationDB.T("НАСТРОЙКИ", "SETTINGS"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(bx, y), new Vector2(bw, 64f), () =>
                {
                    _settingsTab = SettingsTabAudio;
                    _settingsReturnScreen = GameScreen.Pause;
                    GameStateManager.Instance?.SetScreen(GameScreen.Settings);
                },
                iconFile: "indie_icon_settings.png", fontSize: 22, tiltDeg: -0.5f, align: TextAnchor.MiddleLeft);

            y -= 76f;
            CreateIndieStickerButton(card.transform, "Btn_PauseChar",
                LocalizationDB.T("ПЕРСОНАЖ", "CHARACTER"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(bx, y), new Vector2(bw, 64f),
                () => GameStateManager.Instance?.SetScreen(GameScreen.Wardrobe),
                iconFile: "indie_icon_char.png", fontSize: 22, tiltDeg: 0.5f, align: TextAnchor.MiddleLeft);

            y -= 82f;
            CreateIndieStickerButton(card.transform, "Btn_PauseMainMenu",
                LocalizationDB.T("В ГЛАВНОЕ МЕНЮ", "MAIN MENU"),
                "indie_btn_crimson.png", new Vector4(28, 36, 32, 28), IndieWhite,
                new Vector2(bx, y), new Vector2(bw, 64f),
                () => GameStateManager.Instance?.SetScreen(GameScreen.MainMenu),
                iconFile: "indie_icon_exit.png", fontSize: 21, tiltDeg: -0.6f, align: TextAnchor.MiddleLeft);
            ShellTheme.ConfigurePanelFocus(root);
        }

        private void RefreshPauseMeta()
        {
            var gsm = GameStateManager.Instance;
            float shiftSec = gsm != null ? Mathf.Max(0f, gsm.ShiftTimer) : 0f;
            int mins = Mathf.FloorToInt(shiftSec / 60f);
            int secs = Mathf.FloorToInt(shiftSec % 60f);
            int cash = gsm != null ? gsm.Cash : 0;
            if (_pauseFloorCellText) _pauseFloorCellText.text = FloorLabel();
            if (_pauseTimeCellText != null)
                _pauseTimeCellText.text = LocalizationDB.Format("СМЕНА {0:00}:{1:00}", mins, secs);
            if (_pauseCashCellText != null)
                _pauseCashCellText.text = LocalizationDB.Format("КАССА ${0}", cash);
            RefreshSaveButton();
        }

        private void RefreshSaveButton()
        {
            _pauseSaveFeedbackTimer = 0f;
            bool blocked = GameSaveSystem.PersonalSlotProtected;
            _pauseSaveButton.interactable = !blocked;
            _pauseSaveButton.GetComponent<Image>().color = blocked ? new Color(.8f, .8f, .8f) : Color.white;
            _pauseDetachedGuest = GameSaveSystem.DetachedGuest;
            _pauseBorrowedHost = GameSaveSystem.BorrowedHost;
            _pauseSaveBtnLabel.text = _pauseDetachedGuest
                ? LocalizationDB.T("НЕТ СВЯЗИ С ВЕДУЩИМ", "HOST DISCONNECTED", "房主已断开连接")
                : _pauseBorrowedHost ? LocalizationDB.T("СМЕНА БЕЗ ЗАПИСИ", "SESSION ONLY", "仅限本次会话")
                : blocked ? LocalizationDB.T("СОХРАНЯЕТ ВЕДУЩИЙ", "HOST SAVES THE GAME", "由房主保存游戏")
                : LocalizationDB.T("СОХРАНИТЬ", "SAVE GAME", "保存游戏");
        }

        public void SelectSettingsTab(int tabIndex)
        {
            _settingsTab = Mathf.Clamp(tabIndex, 0, SettingsTabCount - 1);
            for (int i = 0; i < SettingsTabCount; i++)
            {
                bool active = i == _settingsTab;
                if (_settingsTabPages[i]) _settingsTabPages[i].SetActive(active);
                if (_settingsTabBgs[i]) ShellTheme.SetButton(_settingsTabBgs[i].GetComponent<Button>(), active);
                if (_settingsTabRects[i])
                {
                    var position = _settingsTabRects[i].anchoredPosition;
                    position.y = active ? 4f : -4f;
                    _settingsTabRects[i].anchoredPosition = position;
                    _settingsTabRects[i].sizeDelta = new Vector2(_settingsTabRects[i].sizeDelta.x, active ? 65f : 53f);
                }
                if (_settingsTabLabels[i]) _settingsTabLabels[i].rectTransform.anchoredPosition = active ? new Vector2(0f, 3f) : new Vector2(0f, 1f);
            }
            if (_settingsTab == SettingsTabVideo) RefreshVideoSettingsUI();
            else if (_settingsTab == SettingsTabCoop) RefreshCoopSettingsStatus();
        }

        private void RefreshCoopSettingsStatus()
        {
            if (!_coopStatusText) return;
            var session = LanCoopSession.Instance;
            string status = session ? session.StatusText : null;
            _coopStatusText.text = string.IsNullOrWhiteSpace(status)
                ? LocalizationDB.T("Статус: Одиночная смена", "Status: Solo Shift", "状态：单人班次")
                : status;
        }

        private void CloseSettingsReturn()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            GameScreen target = (_settingsReturnScreen == GameScreen.Pause && gsm.HasStartedShift)
                ? GameScreen.Pause
                : GameScreen.MainMenu;
            gsm.SetScreen(target);
        }

        private void StepVideoResolution(int direction)
        {
            var resolutions = GameVideoSettings.GetAvailableResolutions();
            int current = resolutions.IndexOf(new Vector2Int(Screen.width, Screen.height));
            int next = current + direction;
            if (current < 0 || next < 0 || next >= resolutions.Count) return;
            GameVideoSettings.SelectResolution(resolutions[next]);
            RefreshVideoSettingsUI();
        }

        private void RefreshVideoSettingsUI()
        {
            var resolutions = GameVideoSettings.GetAvailableResolutions();
            int active = resolutions.IndexOf(new Vector2Int(Screen.width, Screen.height));
            if (_videoResolutionLabel) _videoResolutionLabel.text = $"{Screen.width}×{Screen.height}";
            if (_videoResolutionPrevious) _videoResolutionPrevious.interactable = active > 0;
            if (_videoResolutionNext) _videoResolutionNext.interactable = active >= 0 && active < resolutions.Count - 1;
            for (int i = 0; i < _videoQualityBtnBgs.Length; i++)
                if (_videoQualityBtnBgs[i]) ShellTheme.SetButton(_videoQualityBtnBgs[i].GetComponent<Button>(), i == GameVideoSettings.QualityLevel);
            bool fullscreen = GameVideoSettings.IsFullscreen;
            if (_videoFullscreenBtnBg) ShellTheme.SetButton(_videoFullscreenBtnBg.GetComponent<Button>(), fullscreen);
            if (_videoFullscreenBtnLbl) _videoFullscreenBtnLbl.text = fullscreen ? LocalizationDB.T("ВКЛ", "ON", "开") : LocalizationDB.T("ВЫКЛ", "OFF", "关");
            bool vsync = PlayerPrefs.GetInt("HTVC_VSync", 1) != 0;
            if (_videoVsyncBtnBg) ShellTheme.SetButton(_videoVsyncBtnBg.GetComponent<Button>(), vsync);
            if (_videoVsyncBtnLbl) _videoVsyncBtnLbl.text = vsync ? LocalizationDB.T("ВКЛ", "ON", "开") : LocalizationDB.T("ВЫКЛ", "OFF", "关");
        }

        private static string FloorLabel()
        {
            int floor = GameStateManager.Instance != null ? Mathf.Max(1, GameStateManager.Instance.CurrentFloor) : 1;
            return LocalizationDB.FormatT("ЭТАЖ {0}", "FLOOR {0}", floor);
        }

        private void ApplyShellTheme(GameScreen screen)
        {
            // Menus share the main-menu artwork; only stateful selectors refresh.
            // Gameplay HUD is managed separately.
            if (screen == GameScreen.Playing) return;
            if (!_panels.TryGetValue(screen, out var panel) || !panel) return;
            ShellTheme.Apply(panel, GetIndieBoldFont());
            foreach (var button in panel.GetComponentsInChildren<Button>(true))
            {
                string prefix = button.name.StartsWith("LangSticker_", StringComparison.Ordinal) ? "LangSticker_" :
                    button.name.StartsWith("SettingsLang_", StringComparison.Ordinal) ? "SettingsLang_" : null;
                if (prefix != null) ShellTheme.SetButton(button,
                    string.Equals(button.name.Substring(prefix.Length), LocalizationDB.CurrentLanguage, StringComparison.OrdinalIgnoreCase));
            }
            if (screen == GameScreen.Settings) { SelectSettingsTab(_settingsTab); RefreshVideoSettingsUI(); }
            if (screen == GameScreen.Wardrobe) RefreshWardrobeShell();
        }

        private void CreateIndieSectionHeader(Transform parent, string name, string iconFile, string title, Vector2 pos)
        {
            CreateIndieIcon(parent, name + "_Icon", iconFile, new Vector2(pos.x, pos.y - 16f), 30f,
                Vector2.up, new Vector2(0f, 0.5f));
            CreateIndieText(parent, name + "_Text", title, 22, IndieInk,
                new Vector2(pos.x + 40f, pos.y - 2f), new Vector2(680f, 30f), TextAnchor.MiddleLeft, heavy: true);
        }

        private void BuildSettingsScreen()
        {
            var root = CreateFullScreenPanel("Screen_Settings", new Color32(14, 11, 10, 158));
            _panels[GameScreen.Settings] = root;

            var mid = new Vector2(0.5f, 0.5f);
            var holder = CreateBox(root.transform, "SettingsFolderHolder", new Vector2(0f, -14f), new Vector2(972f, 744f),
                mid, mid, mid, Color.clear);
            holder.GetComponent<Image>().raycastTarget = false;

            // Main tactile cream cardstock folder board
            var board = CreateIndieSliced(holder.transform, "SettingsCardBoard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                new Vector2(0f, -46f), new Vector2(972f, 698f), Vector2.up, Vector2.up, Vector2.up);

            // Physical Manila Folder Tabs along top edge: Audio | Video | Controls | LAN Co-op
            var tabStrip = CreateBox(holder.transform, "FolderTabsStrip", new Vector2(26f, 0f), new Vector2(860f, 76f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            tabStrip.GetComponent<Image>().raycastTarget = false;

            string[] tabTitles =
            {
                LocalizationDB.T("Звук", "Audio", "音频"),
                LocalizationDB.T("Видео", "Video", "画面"),
                LocalizationDB.T("Язык и упр.", "Controls", "语言与控制"),
                LocalizationDB.T("Сеть LAN", "LAN Co-op", "局域网联机")
            };
            float[] tabWidths = { 142f, 146f, 242f, 210f };
            float tabX = 0f;
            for (int i = 0; i < SettingsTabCount; i++)
            {
                int idx = i;
                var tabGo = CreateIndieSliced(tabStrip.transform, $"FolderTab_{i}", "indie_tab_inactive.png", new Vector4(26, 18, 26, 26),
                    new Vector2(tabX, -4f), new Vector2(tabWidths[i], 53f), Vector2.up, Vector2.up, Vector2.up);
                var btn = tabGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.5f, 1.05f);
                    SelectSettingsTab(idx);
                });

                var lbl = CreateIndieText(tabGo.transform, "TabLbl", tabTitles[i], 19, IndieInk,
                    Vector2.zero, new Vector2(tabWidths[i] - 32f, 36f), TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

                _settingsTabBgs[i] = tabGo.GetComponent<Image>();
                _settingsTabRects[i] = tabGo.GetComponent<RectTransform>();
                _settingsTabLabels[i] = lbl;
                tabX += tabWidths[i] + 8f;
            }

            // Bold crimson corner close [X] sticker button
            var closeGo = CreateIndieSliced(holder.transform, "CloseXSticker", "indie_btn_crimson.png", new Vector4(28, 36, 32, 28),
                new Vector2(932f, -48f), new Vector2(68f, 68f), Vector2.up, Vector2.up, new Vector2(0.5f, 0.5f));
            CreateIndieIcon(closeGo.transform, "CloseIcon", "indie_icon_close.png", new Vector2(-3f, 3f), 26f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(CloseSettingsReturn);
            closeGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(3.5f);

            // ---- TAB 0: AUDIO ----
            var pageAudio = CreateBox(board.transform, "Page_Audio", new Vector2(36f, -34f), new Vector2(886f, 554f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pageAudio.GetComponent<Image>().raycastTarget = false;
            _settingsTabPages[SettingsTabAudio] = pageAudio;

            CreateIndieSectionHeader(pageAudio.transform, "AudioHdr", "indie_icon_audio.png",
                LocalizationDB.T("ГРОМКОСТЬ", "VOLUME"), new Vector2(2f, 0f));

            var mixerCard = CreateIndieSliced(pageAudio.transform, "MixerKraftCard", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -44f), new Vector2(886f, 456f), Vector2.up, Vector2.up, Vector2.up);
            mixerCard.GetComponent<Image>().raycastTarget = false;

            var audio = StudioAudioSystem.Instance;
            CreateIndieSliderRow(mixerCard.transform, LocalizationDB.T("Общая громкость", "Master Volume"), -34f,
                audio != null ? audio.MasterVolume : 0.5f, 0f, 1f, false,
                v => { if (StudioAudioSystem.Instance != null) { StudioAudioSystem.Instance.MasterVolume = v; StudioAudioSystem.Instance.SaveVolumePrefs(); } });
            CreateIndieSliderRow(mixerCard.transform, LocalizationDB.T("Музыка", "Music"), -138f,
                audio != null ? audio.MusicVolume : 0.5f, 0f, 1f, false,
                v => { if (StudioAudioSystem.Instance != null) { StudioAudioSystem.Instance.MusicVolume = v; StudioAudioSystem.Instance.SaveVolumePrefs(); } });
            CreateIndieSliderRow(mixerCard.transform, LocalizationDB.T("Эффекты", "Effects"), -242f,
                audio != null ? audio.SfxVolume : 0.5f, 0f, 1f, false,
                v => { if (StudioAudioSystem.Instance != null) { StudioAudioSystem.Instance.SfxVolume = v; StudioAudioSystem.Instance.SaveVolumePrefs(); } });
            CreateIndieSliderRow(mixerCard.transform, LocalizationDB.T("Озвучка", "Voices"), -346f,
                audio != null ? audio.VoiceVolume : 0.5f, 0f, 1f, false,
                v => { if (StudioAudioSystem.Instance != null) { StudioAudioSystem.Instance.VoiceVolume = v; StudioAudioSystem.Instance.SaveVolumePrefs(); } });

            // ---- TAB 1: VIDEO (Resolution, Fullscreen, FOV 60-95, VSync) ----
            var pageVideo = CreateBox(board.transform, "Page_Video", new Vector2(36f, -34f), new Vector2(886f, 554f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pageVideo.GetComponent<Image>().raycastTarget = false;
            _settingsTabPages[SettingsTabVideo] = pageVideo;

            CreateIndieSectionHeader(pageVideo.transform, "VideoHdr", "indie_icon_settings.png",
                LocalizationDB.T("ЭКРАН И ГРАФИКА", "DISPLAY & VIDEO", "显示与画面"), new Vector2(2f, 0f));

            var videoCard = CreateIndieSliced(pageVideo.transform, "VideoKraftCard", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -44f), new Vector2(886f, 456f), Vector2.up, Vector2.up, Vector2.up);
            videoCard.GetComponent<Image>().raycastTarget = false;

            // 1. Monitor modes, deduplicated by size; the selector stays inside the existing cream row.
            CreateIndieText(videoCard.transform, "ResLbl",
                LocalizationDB.T("Разрешение", "Resolution", "分辨率"),
                21, IndieInk, new Vector2(26f, -32f), new Vector2(240f, 40f), TextAnchor.MiddleLeft, heavy: true);

            var previousResolution = CreateIndieStickerButton(videoCard.transform, "ResPrevious", "<",
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(276f, -24f), new Vector2(68f, 58f), () => StepVideoResolution(-1),
                fontSize: 22, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            _videoResolutionPrevious = previousResolution.GetComponent<Button>();
            var resolutionValue = CreateIndieSliced(videoCard.transform, "ResValue", "indie_btn_cream.png", new Vector4(28, 36, 32, 28),
                new Vector2(352f, -24f), new Vector2(424f, 58f), Vector2.up, Vector2.up, Vector2.up);
            resolutionValue.GetComponent<Image>().raycastTarget = false;
            _videoResolutionLabel = CreateIndieText(resolutionValue.transform, "ResolutionLabel", string.Empty, 20, IndieInk,
                Vector2.zero, new Vector2(380f, 40f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
            var nextResolution = CreateIndieStickerButton(videoCard.transform, "ResNext", ">",
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(784f, -24f), new Vector2(68f, 58f), () => StepVideoResolution(1),
                fontSize: 22, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            _videoResolutionNext = nextResolution.GetComponent<Button>();

            // 2. Fullscreen Toggle
            CreateIndieText(videoCard.transform, "FsLbl",
                LocalizationDB.T("Полный экран", "Fullscreen", "全屏模式"),
                21, IndieInk, new Vector2(26f, -124f), new Vector2(240f, 40f), TextAnchor.MiddleLeft, heavy: true);
            var fsBtn = CreateIndieStickerButton(videoCard.transform, "Btn_Fullscreen",
                LocalizationDB.T("ВКЛ", "ON", "开"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(276f, -116f), new Vector2(184f, 58f), () =>
                {
                    GameVideoSettings.SetFullscreen(!GameVideoSettings.IsFullscreen);
                    RefreshVideoSettingsUI();
                }, fontSize: 20, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            _videoFullscreenBtnBg = fsBtn.GetComponent<Image>();
            _videoFullscreenBtnLbl = fsBtn.transform.Find("Label")?.GetComponent<Text>();

            // 3. VSync Toggle
            CreateIndieText(videoCard.transform, "VsyncLbl",
                LocalizationDB.T("VSync", "VSync", "垂直同步"),
                21, IndieInk, new Vector2(510f, -124f), new Vector2(140f, 40f), TextAnchor.MiddleLeft, heavy: true);
            var vsBtn = CreateIndieStickerButton(videoCard.transform, "Btn_VSync",
                LocalizationDB.T("ВКЛ", "ON", "开"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(668f, -116f), new Vector2(184f, 58f), () =>
                {
                    int nextVsync = PlayerPrefs.GetInt("HTVC_VSync", 1) != 0 ? 0 : 1;
                    QualitySettings.vSyncCount = nextVsync;
                    PlayerPrefs.SetInt("HTVC_VSync", nextVsync);
                    PlayerPrefs.Save();
                    RefreshVideoSettingsUI();
                }, fontSize: 20, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
            _videoVsyncBtnBg = vsBtn.GetComponent<Image>();
            _videoVsyncBtnLbl = vsBtn.transform.Find("Label")?.GetComponent<Text>();

            // Same finite preference contract as the player, also when the menu has no player.
            float curFov = PlayerLookPreferences.ReadFov();
            CreateIndieSliderRow(videoCard.transform,
                LocalizationDB.T("Угол обзора (FOV)", "Field of View (FOV)", "视野角度 (FOV)"),
                -222f, curFov, PlayerLookPreferences.MinimumFov, PlayerLookPreferences.MaximumFov, false,
                v =>
                {
                    float rounded = Mathf.Round(v);
                    if (PlayerFPSController.Instance != null) PlayerFPSController.Instance.SetFov(rounded);
                    else PlayerLookPreferences.StoreFov(rounded);
                }, isDegrees: true);

            CreateIndieText(videoCard.transform, "QualityLbl",
                LocalizationDB.T("Качество", "Quality", "画质"),
                21, IndieInk, new Vector2(26f, -318f), new Vector2(240f, 40f), TextAnchor.MiddleLeft, heavy: true);
            string[] qualityLabels = {
                LocalizationDB.T("БЫСТРЕЕ", "FASTER", "流畅"),
                LocalizationDB.T("БАЛАНС", "BALANCED", "均衡"),
                LocalizationDB.T("ДЕТАЛЬНЕЕ", "DETAILED", "精细")
            };
            for (int i = 0; i < qualityLabels.Length; i++)
            {
                int quality = i;
                var button = CreateIndieStickerButton(videoCard.transform, $"QualityBtn_{i}", qualityLabels[i],
                    "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                    new Vector2(276f + i * 196f, -310f), new Vector2(184f, 58f), () =>
                    {
                        GameVideoSettings.SelectQuality(quality);
                        RefreshVideoSettingsUI();
                    }, fontSize: 16, tiltDeg: 0f, align: TextAnchor.MiddleCenter);
                _videoQualityBtnBgs[i] = button.GetComponent<Image>();
            }

            CreateIndieText(videoCard.transform, "VideoTip",
                LocalizationDB.T("Изменения дисплея и FOV применяются мгновенно и сохраняются.",
                                 "Display and FOV changes apply immediately and save automatically.",
                                 "画面与视野设置会立即生效并自动保存。"),
                16, IndieMuted, new Vector2(26f, -394f), new Vector2(830f, 44f), TextAnchor.MiddleLeft, heavy: false);

            // ---- TAB 2: LANGUAGE & CONTROLS ----
            var pageLang = CreateBox(board.transform, "Page_LangControls", new Vector2(36f, -26f), new Vector2(886f, 562f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pageLang.GetComponent<Image>().raycastTarget = false;
            _settingsTabPages[SettingsTabControls] = pageLang;

            CreateIndieSectionHeader(pageLang.transform, "LangHdr", "indie_icon_globe.png",
                LocalizationDB.T("ЯЗЫК ИНТЕРФЕЙСА", "INTERFACE LANGUAGE"), new Vector2(2f, 0f));

            CreateIndieLanguageButtonsRow(pageLang.transform, "SettingsLang", 0f, -40f, 886f, 60f, 14f, 21,
                ("Русский", LocalizationDB.LangRu, false),
                ("English", LocalizationDB.LangEn, false),
                ("简体中文", LocalizationDB.LangZh, true));

            CreateIndieText(pageLang.transform, "LangHint",
                LocalizationDB.T("Интерфейс, субтитры и голограммы обновляются сразу.", "UI, subtitles, and holograms update immediately."),
                15, IndieMuted, new Vector2(4f, -106f), new Vector2(860f, 24f), TextAnchor.MiddleLeft, heavy: false);

            var mouseCard = CreateIndieSliced(pageLang.transform, "MouseKraftCard", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -132f), new Vector2(886f, 134f), Vector2.up, Vector2.up, Vector2.up);
            mouseCard.GetComponent<Image>().raycastTarget = false;
            CreateIndieSliderRow(mouseCard.transform, LocalizationDB.T("Чувствительность мыши", "Mouse Sensitivity"), -8f,
                PlayerLookPreferences.ReadSensitivity(), PlayerLookPreferences.MinimumSensitivity, PlayerLookPreferences.MaximumSensitivity, true,
                v =>
                {
                    if (PlayerFPSController.Instance != null) PlayerFPSController.Instance.SetSensitivity(v);
                    else PlayerLookPreferences.StoreSensitivity(v);
                });

            // Developer Console toggle (~ / Ё) — OFF by default, persisted in PlayerPrefs (clear of 68px slider row!)
            CreateIndieText(mouseCard.transform, "DevConsoleLabel",
                LocalizationDB.T("Консоль разработчика (~ / Ё)", "Developer Console (~)", "开发者控制台 (~)"),
                17, IndieInk, new Vector2(24f, -84f), new Vector2(540f, 34f), TextAnchor.MiddleLeft, heavy: true);

            var devBtnGo = CreateBox(mouseCard.transform, "DevConsoleToggleBtn", new Vector2(676f, -82f), new Vector2(182f, 36f),
                Vector2.up, Vector2.up, Vector2.up,
                DeveloperConsoleController.IsConsoleEnabledInSettings ? ShellTheme.Online : new Color32(76, 80, 90, 255));
            var devBtnImg = devBtnGo.GetComponent<Image>();
            FinishChip(devBtnImg, true);
            var devBtnTxt = CreateIndieText(devBtnGo.transform, "Label",
                DeveloperConsoleController.IsConsoleEnabledInSettings
                    ? LocalizationDB.T("ВКЛ  (~)", "ON  (~)", "开 (~)")
                    : LocalizationDB.T("ВЫКЛ", "OFF", "关"),
                16, Color.white, Vector2.zero, new Vector2(158f, 28f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);
            var devBtn = devBtnGo.AddComponent<Button>();
            devBtn.targetGraphic = devBtnImg;
            devBtn.onClick.AddListener(() =>
            {
                bool next = !DeveloperConsoleController.IsConsoleEnabledInSettings;
                DeveloperConsoleController.IsConsoleEnabledInSettings = next;
                devBtnImg.color = next ? ShellTheme.Online : new Color32(76, 80, 90, 255);
                devBtnTxt.text = next
                    ? LocalizationDB.T("ВКЛ  (~)", "ON  (~)", "开 (~)")
                    : LocalizationDB.T("ВЫКЛ", "OFF", "关");
            });

            CreateIndieSectionHeader(pageLang.transform, "KeysHdr", "indie_icon_keys.png",
                LocalizationDB.T("КЛАВИШИ УПРАВЛЕНИЯ", "CONTROLS"), new Vector2(2f, -274f));

            var keysCard = CreateIndieSliced(pageLang.transform, "KeysKraftCard", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -314f), new Vector2(886f, 244f), Vector2.up, Vector2.up, Vector2.up);
            keysCard.GetComponent<Image>().raycastTarget = false;

            (string Key, string Label)[] binds =
            {
                ("WASD", LocalizationDB.T("Передвижение", "Move")),
                (LocalizationDB.T("ЛКМ", "LMB"), LocalizationDB.T("Удар / Огонь", "Attack / Fire")),
                ("E",    LocalizationDB.T("Взаимодействие", "Interact")),
                ("F",    LocalizationDB.T("Бросить кадра", "Drop Coder", "放下程序员")),
                ("G",    LocalizationDB.T("Поставить наживку", "Drop Bait")),
                ("H",    LocalizationDB.T("Выпить эспрессо", "Drink Espresso")),
                ("1–5 / B / Q", LocalizationDB.T("Оружие / Вантуз", "Weapons / Plunger", "武器 / 皮搋子")),
                ("6–0",  LocalizationDB.T("Расходники", "Consumables", "消耗品")),
                ("T",    LocalizationDB.T("Указка-пейджер", "Pointer Pager", "激光指示器")),
                ("J",    LocalizationDB.T("Ритуал «Синхронизация!»", "Ritual \"Sync!\"", "仪式「同步！」")),
                ("X",    LocalizationDB.T("Команда дрону-стажёру", "Intern Drone Command", "实习生无人机指令")),
                ("ESC",  LocalizationDB.T("Пауза", "Pause", "暂停"))
            };
            for (int b = 0; b < binds.Length; b++)
            {
                int colIdx = b % 2;
                int rowIdx = b / 2;
                float bx = 24f + colIdx * 428f;
                float by = -12f - rowIdx * 37f;
                var rowGo = CreateBox(keysCard.transform, $"Bind_{b}", new Vector2(bx, by), new Vector2(412f, 34f),
                    Vector2.up, Vector2.up, Vector2.up, Color.clear);
                rowGo.GetComponent<Image>().raycastTarget = false;

                var cap = CreateIndieKeycap(rowGo.transform, binds[b].Key, out float capW, height: 34f);
                var capRt = cap.GetComponent<RectTransform>();
                capRt.anchorMin = capRt.anchorMax = capRt.pivot = new Vector2(0f, 0.5f);
                capRt.anchoredPosition = new Vector2(0f, 0f);

                float labelX = colIdx == 0 ? Mathf.Max(156f, capW + 14f) : Mathf.Max(118f, capW + 14f);
                CreateIndieText(rowGo.transform, "Action", binds[b].Label, 16, IndieInk,
                    new Vector2(labelX, 1f), new Vector2(412f - labelX - 6f, 30f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: false);
            }

            // ---- TAB 3: LAN CO-OP ----
            var pageCoop = CreateBox(board.transform, "Page_Coop", new Vector2(36f, -34f), new Vector2(886f, 554f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            pageCoop.GetComponent<Image>().raycastTarget = false;
            _settingsTabPages[SettingsTabCoop] = pageCoop;

            CreateIndieSectionHeader(pageCoop.transform, "CoopHdr", "indie_icon_coop.png",
                LocalizationDB.T("СЕТЕВОЕ ОКРУЖЕНИЕ (ДО 3 ИГРОКОВ)", "LAN CO-OP (UP TO 3 PLAYERS)"), new Vector2(2f, 0f));

            var hostCard = CreateIndieSliced(pageCoop.transform, "CoopHostKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -44f), new Vector2(886f, 198f), Vector2.up, Vector2.up, Vector2.up);
            hostCard.GetComponent<Image>().raycastTarget = false;

            var statusBanner = CreateIndieSliced(hostCard.transform, "CoopStatusBanner", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(24f, -22f), new Vector2(834f, 60f), Vector2.up, Vector2.up, Vector2.up);
            statusBanner.GetComponent<Image>().raycastTarget = false;
            CreateIndieIcon(statusBanner.transform, "StatusDot", "indie_icon_dot_green.png", new Vector2(20f, 3f), 22f,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            _coopStatusText = CreateIndieText(statusBanner.transform, "CoopStatus",
                string.Empty,
                20, IndieCream, new Vector2(54f, 3f), new Vector2(760f, 36f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true);
            FitLabelWithinCell(_coopStatusText, 14);

            CreateIndieStickerButton(hostCard.transform, "HostLanBtn",
                LocalizationDB.T("Открыть лобби (Steam / LAN)", "Open Co-op Lobby (Steam / LAN)", "打开联机大厅 (Steam / LAN)"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(24f, -100f), new Vector2(834f, 70f), () =>
                {
                    GameStateManager.Instance?.OpenLobby();
                },
                iconFile: "indie_icon_coop.png", fontSize: 22, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            CreateIndieSectionHeader(pageCoop.transform, "JoinHdr", "indie_icon_play.png",
                LocalizationDB.T("ПОДКЛЮЧЕНИЕ К ХОСТУ", "CONNECT TO HOST"), new Vector2(2f, -264f));

            var joinCard = CreateIndieSliced(pageCoop.transform, "CoopJoinKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -308f), new Vector2(886f, 160f), Vector2.up, Vector2.up, Vector2.up);
            joinCard.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(joinCard.transform, "IpLabel",
                LocalizationDB.T("IP-адрес хоста:", "Host IP Address:"),
                19, IndieInk, new Vector2(24f, -20f), new Vector2(380f, 28f), TextAnchor.MiddleLeft, heavy: true);

            var ipBox = CreateIndieSliced(joinCard.transform, "CoopIpBox", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                new Vector2(24f, -56f), new Vector2(490f, 68f), Vector2.up, Vector2.up, Vector2.up);
            var ipText = CreateIndieText(ipBox.transform, "IpText", "127.0.0.1", 23, IndieInk,
                new Vector2(20f, 0f), new Vector2(450f, 44f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true, fitToCell: false);
            ipText.raycastTarget = true;
            _coopIpInput = ipBox.AddComponent<InputField>();
            _coopIpInput.textComponent = ipText;
            _coopIpInput.text = "127.0.0.1";

            CreateIndieStickerButton(joinCard.transform, "JoinLocalBtn",
                LocalizationDB.T("Подключиться", "Join Host"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(532f, -56f), new Vector2(326f, 68f), () =>
                {
                    string ip = _coopIpInput != null && !string.IsNullOrWhiteSpace(_coopIpInput.text) ? _coopIpInput.text : "127.0.0.1";
                    GameStateManager.Instance?.OpenLobby(ip);
                    RefreshCoopSettingsStatus();
                },
                iconFile: null, fontSize: 21, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            // Anchor both footer cells to the paper edge, independent of the active page.
            CreateIndieText(board.transform, "AutoSaveHint",
                LocalizationDB.T("Esc — закрыть. Настройки сохраняются автоматически.",
                    "Esc to close. Settings save automatically.", "Esc 关闭。设置会自动保存。"),
                17, IndieMuted, new Vector2(40f, 34f), new Vector2(640f, 64f),
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero, heavy: false);

            CreateIndieStickerButton(board.transform, "Btn_SettingsDone",
                LocalizationDB.T("ГОТОВО", "DONE"),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(-256f, 100f), new Vector2(206f, 66f), CloseSettingsReturn,
                fontSize: 23, tiltDeg: -0.7f, align: TextAnchor.MiddleCenter, anchor: Vector2.right);

            SelectSettingsTab(_settingsTab);
            RefreshVideoSettingsUI();
            ShellTheme.ConfigurePanelFocus(root);
        }

        // ============================================================
        // 10B. 2026 INDIE 3-PLAYER STEAM + LAN CO-OP LOBBY SCREEN
        // ============================================================
        private void BuildCoopLobbyScreen()
        {
            var root = CreateFullScreenPanel("Screen_CoopLobby", new Color32(12, 10, 9, 174));
            _panels[GameScreen.CoopLobby] = root;

            var mid = new Vector2(0.5f, 0.5f);
            var card = CreateIndieSliced(root.transform, "CoopLobbyCard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                Vector2.zero, new Vector2(1180f, 716f), mid, mid, mid);
            AddIndieTapeStrip(card.transform, "LobbyTapeTL", new Vector2(30f, -14f), new Vector2(0f, 1f), 26f, 148f);
            AddIndieTapeStrip(card.transform, "LobbyTapeBR", new Vector2(-34f, 20f), new Vector2(1f, 0f), 24f, 144f);

            // Bold crimson corner [X] close sticker button
            var closeGo = CreateIndieSliced(card.transform, "Btn_LobbyClose", "indie_btn_crimson.png", new Vector4(28, 36, 32, 28),
                new Vector2(1152f, -28f), new Vector2(64f, 64f), Vector2.up, Vector2.up, mid);
            CreateIndieIcon(closeGo.transform, "CloseIcon", "indie_icon_close.png", new Vector2(-2f, 2f), 24f, mid, mid);
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(CloseCoopLobbyToMenu);
            closeGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(3.2f);

            // Header: Icon + Title + Active Transport Badge (Steam P2P vs LAN Fallback)
            CreateIndieIcon(card.transform, "LobbyTitleIcon", "indie_icon_coop.png", new Vector2(40f, -50f), 36f,
                Vector2.up, new Vector2(0f, 0.5f));
            CreateIndieText(card.transform, "LobbyTitle",
                LocalizationDB.T("ЛОББИ СМЕНЫ (ДО 3 ИГРОКОВ)", "SHIFT LOBBY (UP TO 3 PLAYERS)", "联机大厅（最多3人）"),
                31, IndieInk, new Vector2(88f, -30f), new Vector2(640f, 44f), TextAnchor.MiddleLeft, heavy: true);

            var transportPill = CreateIndieSliced(card.transform, "TransportBadge", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(742f, -28f), new Vector2(360f, 48f), Vector2.up, Vector2.up, Vector2.up);
            transportPill.GetComponent<Image>().raycastTarget = false;

            _lobbyTransportBadgeText = CreateIndieText(transportPill.transform, "TransportLbl",
                LocalizationDB.T("ЛОКАЛЬНАЯ СЕТЬ", "LOCAL NETWORK", "局域网"),
                16, IndieAmber, new Vector2(42f, 2f), new Vector2(304f, 32f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true);
            _lobbyTransportBadgeText.resizeTextForBestFit = true;
            _lobbyTransportBadgeText.resizeTextMinSize = 12;
            _lobbyTransportBadgeText.resizeTextMaxSize = 16;

            // Live Session Status subtitle line
            _lobbyStatusLineText = CreateIndieText(card.transform, "LobbyStatusLine",
                LocalizationDB.T("Комната готова — пригласи до 2 друзей или нажми «Начать смену».",
                                 "Room ready — invite up to 2 friends or press Start Shift.",
                                 "房间已就绪 — 邀请最多 2 位好友或点击开始班次。"),
                16, IndieMuted, new Vector2(40f, -82f), new Vector2(1076f, 28f), TextAnchor.MiddleLeft, heavy: false);
            _lobbyStatusLineText.resizeTextForBestFit = true;
            _lobbyStatusLineText.resizeTextMinSize = 12;
            _lobbyStatusLineText.resizeTextMaxSize = 16;

            // ---- LEFT COLUMN (636 x 454): 3-SLOT SQUAD ROSTER + STEAM INVITE ----
            var leftCard = CreateIndieSliced(card.transform, "LobbySquadKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(40f, -122f), new Vector2(636f, 456f), Vector2.up, Vector2.up, Vector2.up);
            leftCard.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(leftCard.transform, "SquadHdr",
                LocalizationDB.T("ОТРЯД СМЕНЫ", "SHIFT SQUAD", "班次小队"),
                21, IndieInk, new Vector2(24f, -18f), new Vector2(360f, 32f), TextAnchor.MiddleLeft, heavy: true);

            var countPill = CreateIndieSliced(leftCard.transform, "SlotCountPill", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(512f, -14f), new Vector2(100f, 38f), Vector2.up, Vector2.up, Vector2.up);
            countPill.GetComponent<Image>().raycastTarget = false;
            _lobbySlotCountText = CreateIndieText(countPill.transform, "CountLbl", "1 / 3", 17, IndieAmber,
                new Vector2(-2f, 2f), new Vector2(88f, 26f), TextAnchor.MiddleCenter, mid, mid, heavy: true);

            // 3 Tactile Player Slots
            for (int i = 0; i < 3; i++)
            {
                var slotGo = CreateIndieSliced(leftCard.transform, $"PlayerSlot_{i}", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                    new Vector2(24f, -62f - i * 96f), new Vector2(588f, 86f), Vector2.up, Vector2.up, Vector2.up);
                var slotBg = slotGo.GetComponent<Image>();
                slotBg.raycastTarget = false;
                _lobbySlotCardBgs[i] = slotBg;

                // Left role badge (#1..#3 or ★ ХОСТ)
                var roleBox = CreateBox(slotGo.transform, "RoleBadge", new Vector2(14f, 0f), new Vector2(96f, 52f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), IndieInk);
                var roleBg = roleBox.GetComponent<Image>();
                FinishChip(roleBg, false);
                var roleTxt = CreateIndieText(roleBox.transform, "RoleLbl", $"#{i + 1}", 16, IndieCream,
                    Vector2.zero, new Vector2(88f, 40f), TextAnchor.MiddleCenter, mid, mid, heavy: true);
                roleTxt.resizeTextForBestFit = true;
                roleTxt.resizeTextMinSize = 12;
                roleTxt.resizeTextMaxSize = 16;

                // Center Name + Subline
                var nameTxt = CreateIndieText(slotGo.transform, "PlayerName", "", 21, IndieInk,
                    new Vector2(124f, -15f), new Vector2(308f, 30f), TextAnchor.MiddleLeft, heavy: true);
                nameTxt.supportRichText = false;
                FitLabelWithinCell(nameTxt, 15);

                var subTxt = CreateIndieText(slotGo.transform, "PlayerSub", "", 14, IndieMuted,
                    new Vector2(124f, -49f), new Vector2(308f, 24f), TextAnchor.MiddleLeft, heavy: false);
                subTxt.resizeTextForBestFit = true;
                subTxt.resizeTextMinSize = 11;
                subTxt.resizeTextMaxSize = 14;

                // Right Ready / Empty badge
                var readyBox = CreateBox(slotGo.transform, "ReadyBadge", new Vector2(-16f, 0f), new Vector2(134f, 38f),
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Color32(22, 124, 58, 255));
                var readyBg = readyBox.GetComponent<Image>();
                FinishChip(readyBg, false);
                var readyTxt = CreateIndieText(readyBox.transform, "ReadyLbl", "", 14, IndieWhite,
                    Vector2.zero, new Vector2(124f, 30f), TextAnchor.MiddleCenter, mid, mid, heavy: true);
                readyTxt.resizeTextForBestFit = true;
                readyTxt.resizeTextMinSize = 11;
                readyTxt.resizeTextMaxSize = 14;

                _lobbySlotBadgeBgs[i] = roleBg;
                _lobbySlotBadgeTexts[i] = roleTxt;
                _lobbySlotNameTexts[i] = nameTxt;
                _lobbySlotSubTexts[i] = subTxt;
                _lobbySlotReadyBgs[i] = readyBg;
                _lobbySlotReadyTexts[i] = readyTxt;
            }

            // Big Amber CTA: ПРИГЛАСИТЬ ДРУГА В STEAM
            CreateIndieStickerButton(leftCard.transform, "Btn_SteamInvite",
                LocalizationDB.T("ПРИГЛАСИТЬ ДРУГА В STEAM", "INVITE FRIEND IN STEAM", "邀请 STEAM 好友"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                new Vector2(24f, -362f), new Vector2(588f, 72f), () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 1.08f);
                    LanCoopSession.Instance?.OpenSteamInvite();
                    RefreshCoopLobbyScreen(forceLanRebuild: false);
                },
                iconFile: "indie_icon_coop.png", fontSize: 22, tiltDeg: -0.4f, align: TextAnchor.MiddleCenter);

            // ---- RIGHT COLUMN (444 x 456): COMPACT LAN / IP JOIN + LIVE ROOMS ----
            var rightCard = CreateIndieSliced(card.transform, "LobbyLanKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(696f, -122f), new Vector2(444f, 456f), Vector2.up, Vector2.up, Vector2.up);
            rightCard.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(rightCard.transform, "LanJoinHdr",
                LocalizationDB.T("ПОДКЛЮЧЕНИЕ ПО LAN / IP", "JOIN VIA LAN / IP", "LAN / IP 直连"),
                19, IndieInk, new Vector2(22f, -18f), new Vector2(400f, 30f), TextAnchor.MiddleLeft, heavy: true);

            var ipWell = CreateIndieSliced(rightCard.transform, "LobbyIpWell", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                new Vector2(22f, -56f), new Vector2(244f, 58f), Vector2.up, Vector2.up, Vector2.up);
            var ipTxt = CreateIndieText(ipWell.transform, "LobbyIpText", "127.0.0.1", 20, IndieInk,
                new Vector2(16f, 0f), new Vector2(212f, 38f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true, fitToCell: false);
            ipTxt.raycastTarget = true;
            _lobbyIpInput = ipWell.AddComponent<InputField>();
            _lobbyIpInput.textComponent = ipTxt;
            _lobbyIpInput.text = "127.0.0.1";
            MenuFocusOutline.Attach(_lobbyIpInput);

            CreateIndieStickerButton(rightCard.transform, "Btn_LobbyJoinIp",
                LocalizationDB.T("ВОЙТИ", "JOIN", "加入"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(276f, -56f), new Vector2(146f, 58f), () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.65f, 1.05f);
                    string ip = _lobbyIpInput != null && !string.IsNullOrWhiteSpace(_lobbyIpInput.text) ? _lobbyIpInput.text.Trim() : "127.0.0.1";
                    LanCoopSession.Instance?.JoinHost(ip);
                    RefreshCoopLobbyScreen(forceLanRebuild: true);
                }, fontSize: 19, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            var lanDiv = CreateBox(rightCard.transform, "LanDivider", new Vector2(22f, -126f), new Vector2(400f, 2f),
                Vector2.up, Vector2.up, Vector2.up, new Color32(20, 17, 15, 48));
            lanDiv.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(rightCard.transform, "LanRoomsHdr",
                LocalizationDB.T("КОМНАТЫ В СЕТИ LAN", "LAN ROOMS NEARBY", "附近局域网房间"),
                17, IndieInk, new Vector2(22f, -142f), new Vector2(280f, 28f), TextAnchor.MiddleLeft, heavy: true);

            CreateIndieStickerButton(rightCard.transform, "Btn_LobbyScan",
                LocalizationDB.T("ПОИСК", "SCAN", "扫描"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(314f, -134f), new Vector2(108f, 40f), () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.55f, 1.1f);
                    LanCoopSession.Instance?.StartLanDiscoveryScan();
                    _lobbyLastDiscoveredHash = -1;
                    RefreshCoopLobbyScreen(forceLanRebuild: true);
                }, fontSize: 15, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            var lanWell = CreateIndieSliced(rightCard.transform, "LanRoomsWell", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                new Vector2(22f, -184f), new Vector2(400f, 186f), Vector2.up, Vector2.up, Vector2.up);
            lanWell.GetComponent<Image>().raycastTarget = false;

            var lanListGo = new GameObject("LanRoomsList");
            lanListGo.transform.SetParent(lanWell.transform, false);
            var lanListRt = lanListGo.AddComponent<RectTransform>();
            StretchFull(lanListRt, 12f);
            _lobbyLanListRoot = lanListRt;

            _lobbyLanEmptyText = CreateIndieText(lanWell.transform, "LanEmptyHint",
                LocalizationDB.T("Поиск комнат в локальной сети...\nЗапусти комнату на другом ПК или введи IP выше.",
                                 "Finding local rooms...\nHost a room on another PC or enter an IP above.",
                                 "正在查找局域网房间…\n在另一台电脑创建房间或在上方输入 IP。"),
                15, IndieMuted, Vector2.zero, new Vector2(364f, 120f), TextAnchor.MiddleCenter, mid, mid, heavy: false);
            _lobbyLanEmptyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _lobbyLanEmptyText.lineSpacing = 1.18f;

            CreateIndieStickerButton(rightCard.transform, "Btn_LobbyHostRoom",
                LocalizationDB.T("СОЗДАТЬ / ОБНОВИТЬ ХОСТ", "CREATE / RESET HOST", "创建 / 重置主机"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(22f, -384f), new Vector2(400f, 52f), () =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.65f, 1.05f);
                    LanCoopSession.Instance?.StartCoopHost(true);
                    RefreshCoopLobbyScreen(forceLanRebuild: true);
                }, fontSize: 17, tiltDeg: 0f, align: TextAnchor.MiddleCenter);

            // ---- BOTTOM FOOTER: BACK + CO-OP CONTROLS HINT + BIG START SHIFT CTA ----
            var backBtn = CreateIndieStickerButton(card.transform, "Btn_LobbyBack",
                LocalizationDB.T("НАЗАД В МЕНЮ", "BACK TO MENU", "返回主菜单"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(40f, 116f), new Vector2(248f, 72f), CloseCoopLobbyToMenu,
                iconFile: "indie_icon_exit.png", fontSize: 19, tiltDeg: 0.5f, align: TextAnchor.MiddleCenter, anchor: Vector2.zero);

            _lobbyBackBtnLabel = backBtn.transform.Find("Label")?.GetComponent<Text>();

            var controlsHint = CreateIndieText(card.transform, "LobbyControlsHint",
                LocalizationDB.T(
                    "V — голос    E — поднять напарника    R — нести\nF — бросить кадра    F1–F4 — эмоции 90-х",
                    "V — voice    E — revive teammate    R — carry\nF — throw coder    F1–F4 — ’90s emotes",
                    "V 语音　 E 扶起队友　 R 扛起\nF 投掷程序员　 F1–F4 复古表情"),
                17, IndieMuted, new Vector2(304f, 40f), new Vector2(480f, 80f),
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, heavy: false);
            FitLabelWithinCell(controlsHint, 15);

            var startBtn = CreateIndieStickerButton(card.transform, "Btn_LobbyStartShift",
                LocalizationDB.T("НАЧАТЬ СМЕНУ", "START SHIFT", "开始班次"),
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                new Vector2(-380f, 118f), new Vector2(340f, 76f), StartFromLobby,
                iconFile: "indie_icon_play.png", fontSize: 21, tiltDeg: -0.6f, align: TextAnchor.MiddleLeft, anchor: Vector2.right);
            _lobbyStart = startBtn;
            _lobbyStartBtnBg = startBtn.GetComponent<Image>();
            _lobbyStartBtnLabel = startBtn.transform.Find("Label")?.GetComponent<Text>();
            // Keep the play icon in its own column. A shrink-wrapped shift
            // label loses the last glyph's overhang at fractional UI scales.
            _lobbyStartBtnLabel.alignment = TextAnchor.MiddleCenter;
            FitLabelWithinCell(_lobbyStartBtnLabel, 13);
        }

        private void StartFromLobby()
        {
            var gsm = GameStateManager.Instance;
            var coop = LanCoopSession.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.CoopLobby || GameSaveSystem.IsLoadPending ||
                CampaignLiftTransition.IsActive || (coop && coop.AwaitingLanHost)) return;
            StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.08f);
            if (gsm.CanResumeLobby) gsm.SetScreen(gsm.LobbyResumeTarget);
            else gsm.StartNewShift(coop && coop.Role == CoopRole.Guest);
        }

        private void CloseCoopLobbyToMenu()
        {
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.55f, 0.94f);
            var gsm = GameStateManager.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.CoopLobby) return;
            LanCoopSession.Instance?.CancelPendingLanJoin();
            gsm.SetScreen(gsm.LobbyReturnsToPause ? GameScreen.Pause : GameScreen.MainMenu);
        }

        private void UpdateCoopLobby()
        {
            if (GameInput.GetKeyDown(KeyCode.Escape) && (_lobbyIpInput == null || !_lobbyIpInput.isFocused))
            {
                CloseCoopLobbyToMenu();
                return;
            }

            _lobbyRefreshTimer -= GameStateManager.UnscaledStep;
            if (_lobbyRefreshTimer <= 0f)
            {
                _lobbyRefreshTimer = 0.25f;
                RefreshCoopLobbyScreen(forceLanRebuild: false);
            }
        }

        private void RefreshCoopLobbyScreen(bool forceLanRebuild)
        {
            var coop = LanCoopSession.Instance;
            var steam = SteamCoopTransport.Instance;

            bool steamMode = steam != null && (steam.InSteamLobby
                || (steam.IsSteamAvailable && coop != null && coop.IsCoopActive &&
                    !string.IsNullOrEmpty(coop.TransportModeLabel) &&
                    coop.TransportModeLabel.IndexOf("Steam", StringComparison.OrdinalIgnoreCase) >= 0));

            if (_lobbyTransportDot != null)
                _lobbyTransportDot.color = steamMode ? IndieEmerald : IndieAmber;

            if (_lobbyTransportBadgeText != null)
            {
                _lobbyTransportBadgeText.text = steamMode
                    ? LocalizationDB.T("STEAM P2P (ДРУЗЬЯ)", "STEAM P2P (FRIENDS)", "STEAM P2P (好友)")
                    : LocalizationDB.T("ЛОКАЛЬНАЯ СЕТЬ", "LOCAL NETWORK", "局域网");
                _lobbyTransportBadgeText.color = steamMode ? IndieEmerald : IndieAmber;
            }

            if (_lobbyStatusLineText != null)
            {
                string status = coop != null && !string.IsNullOrWhiteSpace(coop.StatusText)
                    ? coop.StatusText
                    : (steam != null && !string.IsNullOrWhiteSpace(steam.LastStatus)
                        ? steam.LastStatus
                        : LocalizationDB.T("Комната готова — пригласи друзей или начинай смену.", "Room ready — invite friends or start shift.", "房间已就绪 — 邀请好友或开始班次。"));
                _lobbyStatusLineText.text = status;
            }

            // Populate 3 Player Slots from LanCoopSession.GetLobbyRoster()
            var roster = coop != null ? coop.GetLobbyRoster() : null;
            int count = roster != null && roster.Count > 0
                ? Mathf.Clamp(roster.Count, 1, 3)
                : (coop != null ? Mathf.Clamp(coop.ConnectedPlayerCount, 1, 3) : 1);

            if (_lobbySlotCountText != null)
            {
                _lobbySlotCountText.text = $"{count} / 3";
            }

            for (int i = 0; i < 3; i++)
            {
                bool hasMember = roster != null && i < roster.Count;
                if (!hasMember && i == 0)
                {
                    // Fallback display for local player if roster wasn't populated yet
                    string fallbackName = LocalizationDB.T("Коммерс 90-х (Вы)", "90s Boss (You)", "90年代老板 (你)");
                    ApplyLobbySlotVisual(0, true, true, true, false, false, fallbackName);
                    continue;
                }

                if (hasMember)
                {
                    var m = roster[i];
                    string name = string.IsNullOrWhiteSpace(m.DisplayName) ? LocalizationDB.Format("Игрок №{0}", m.PlayerId) : m.DisplayName;
                    if (m.IsLocal) name += LocalizationDB.T(" (Вы)", " (You)", " (你)");
                    ApplyLobbySlotVisual(i, true, m.IsHost, m.IsLocal, m.IsSpeaking, m.IsDowned, name);
                }
                else
                {
                    ApplyLobbySlotVisual(i, false, false, false, false, false, string.Empty);
                }
            }

            // Host vs Guest start button state
            bool isGuest = coop != null && coop.Role == CoopRole.Guest;
            if (_lobbyStartBtnBg != null)
            {
                string face = isGuest ? "indie_btn_amber.png" : "indie_btn_green.png";
                _lobbyStartBtnBg.sprite = GetIndieSprite(face,
                    isGuest ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28));
                _lobbyStartBtnBg.color = ShellTheme.PaperColor(face, _lobbyStartBtnBg.sprite != null);
            }
            bool resume = GameStateManager.Instance && GameStateManager.Instance.CanResumeLobby;
            bool waiting = coop && coop.AwaitingLanHost;
            if (_lobbyStart) _lobbyStart.interactable = !waiting;
            if (_lobbyBackBtnLabel)
                _lobbyBackBtnLabel.text = GameStateManager.Instance && GameStateManager.Instance.LobbyReturnsToPause
                    ? LocalizationDB.T("К ПАУЗЕ", "TO PAUSE", "返回暂停菜单")
                    : LocalizationDB.T("НАЗАД В МЕНЮ", "BACK TO MENU", "返回主菜单");
            if (_lobbyStartBtnLabel)
                _lobbyStartBtnLabel.text = waiting
                    ? LocalizationDB.T("ПОДКЛЮЧЕНИЕ", "CONNECTING", "连接中")
                    : resume ? LocalizationDB.T("ПРОДОЛЖИТЬ", "RESUME SHIFT", "继续班次")
                    : isGuest ? LocalizationDB.T("ВОЙТИ В СМЕНУ", "JOIN SHIFT", "加入班次")
                    : LocalizationDB.T("НАЧАТЬ СМЕНУ", "START SHIFT", "开始班次");

            // Rebuild live discovered LAN rooms if changed
            RebuildLobbyLanRooms(coop, forceLanRebuild);
        }

        private void ApplyLobbySlotVisual(int slotIndex, bool occupied, bool isHost, bool isLocal, bool isSpeaking, bool isDowned, string displayName)
        {
            if (_lobbySlotCardBgs[slotIndex] != null)
            {
                _lobbySlotCardBgs[slotIndex].color = occupied ? Color.white : new Color(0.90f, 0.87f, 0.80f, 0.72f);
            }

            if (_lobbySlotBadgeBgs[slotIndex] != null && _lobbySlotBadgeTexts[slotIndex] != null)
            {
                if (occupied && isHost)
                {
                    _lobbySlotBadgeBgs[slotIndex].color = IndieAmber;
                    _lobbySlotBadgeTexts[slotIndex].text = LocalizationDB.T("ХОСТ", "HOST", "房主");
                    _lobbySlotBadgeTexts[slotIndex].color = IndieInk;
                }
                else if (occupied)
                {
                    _lobbySlotBadgeBgs[slotIndex].color = IndieInk;
                    _lobbySlotBadgeTexts[slotIndex].text = isLocal
                        ? LocalizationDB.T("ИГРОК", "PLAYER", "玩家")
                        : LocalizationDB.T("ДРУГ", "FRIEND", "好友");
                    _lobbySlotBadgeTexts[slotIndex].color = IndieEmerald;
                }
                else
                {
                    _lobbySlotBadgeBgs[slotIndex].color = IndieMuted;
                    _lobbySlotBadgeTexts[slotIndex].text = $"#{slotIndex + 1}";
                    _lobbySlotBadgeTexts[slotIndex].color = IndieCream;
                }
            }

            if (_lobbySlotNameTexts[slotIndex] != null)
            {
                _lobbySlotNameTexts[slotIndex].text = occupied
                    ? displayName
                    : LocalizationDB.T("Свободный слот", "Open slot", "空位");
                _lobbySlotNameTexts[slotIndex].color = occupied ? IndieInk : IndieMuted;
            }

            if (_lobbySlotSubTexts[slotIndex] != null)
            {
                if (!occupied)
                {
                    _lobbySlotSubTexts[slotIndex].text = LocalizationDB.T("Ожидание подключения (Steam P2P / LAN)", "Waiting for friend (Steam P2P / LAN)", "等待加入 (Steam P2P / LAN)");
                    _lobbySlotSubTexts[slotIndex].color = IndieMuted;
                }
                else if (isSpeaking)
                {
                    _lobbySlotSubTexts[slotIndex].text = LocalizationDB.T("Говорит в микрофон...", "Speaking on mic...", "正在语音说话…");
                    _lobbySlotSubTexts[slotIndex].color = ShellTheme.Online;
                }
                else
                {
                    _lobbySlotSubTexts[slotIndex].text = isHost
                        ? LocalizationDB.T("Лидер смены — Может запустить этаж", "Shift leader — Controls shift start", "房主 — 可启动班次")
                        : LocalizationDB.T("Подключён к смене — Микрофон [V]", "Connected to shift — Mic [V]", "已连接至班次 — 语音 [V]");
                    _lobbySlotSubTexts[slotIndex].color = IndieMuted;
                }
            }

            if (_lobbySlotReadyBgs[slotIndex] != null && _lobbySlotReadyTexts[slotIndex] != null)
            {
                if (occupied)
                {
                    _lobbySlotReadyBgs[slotIndex].color = isDowned
                        ? new Color32(182, 34, 46, 255)
                        : new Color32(22, 124, 58, 255);
                    _lobbySlotReadyTexts[slotIndex].text = isDowned
                        ? LocalizationDB.T("РАНЕН", "DOWNED", "倒地")
                        : LocalizationDB.T("ГОТОВ", "READY", "就绪");
                    _lobbySlotReadyTexts[slotIndex].color = IndieWhite;
                }
                else
                {
                    _lobbySlotReadyBgs[slotIndex].color = IndieMuted;
                    _lobbySlotReadyTexts[slotIndex].text = LocalizationDB.T("ПУСТО", "EMPTY", "空位");
                    _lobbySlotReadyTexts[slotIndex].color = IndieCream;
                }
            }
        }

        private void RebuildLobbyLanRooms(LanCoopSession coop, bool force)
        {
            if (_lobbyLanListRoot == null) return;
            var hosts = coop != null ? coop.DiscoveredHosts : null;
            int count = hosts != null ? hosts.Count : 0;

            int hash = count * 397;
            if (hosts != null)
            {
                for (int i = 0; i < hosts.Count; i++)
                {
                    var h = hosts[i];
                    if (h == null) continue;
                    hash = hash * 31 + (h.Address != null ? h.Address.GetHashCode() : 0) + h.Players * 17;
                    hash = hash * 31 + (h.HostName != null ? h.HostName.GetHashCode() : 0);
                }
            }

            if (!force && hash == _lobbyLastDiscoveredHash) return;
            _lobbyLastDiscoveredHash = hash;

            ClearChildren(_lobbyLanListRoot);

            if (_lobbyLanEmptyText != null)
            {
                _lobbyLanEmptyText.gameObject.SetActive(count == 0);
            }

            if (hosts == null || count == 0) return;

            int shown = Mathf.Min(count, 3);
            for (int i = 0; i < shown; i++)
            {
                var host = hosts[i];
                if (host == null) continue;
                string capturedIp = host.Address;
                string hostName = string.IsNullOrWhiteSpace(host.HostName) ? capturedIp : host.HostName;

                var rowGo = CreateBox(_lobbyLanListRoot, $"LanRoom_{i}", new Vector2(0f, -4f - i * 54f), new Vector2(376f, 48f),
                    Vector2.up, Vector2.up, Vector2.up, IndieCream);
                var rOut = rowGo.AddComponent<Outline>();
                rOut.effectColor = IndieInk;
                rOut.effectDistance = new Vector2(1.8f, -1.8f);

                var hostLabel = CreateIndieText(rowGo.transform, "HostLbl", $"{hostName} ({host.Players}/3)", 15, IndieInk,
                    new Vector2(12f, -4f), new Vector2(246f, 22f), TextAnchor.MiddleLeft, heavy: true);
                hostLabel.supportRichText = false;
                FitLabelWithinCell(hostLabel, 12);
                CreateIndieText(rowGo.transform, "IpSub", capturedIp, 12, IndieMuted,
                    new Vector2(12f, -25f), new Vector2(246f, 18f), TextAnchor.MiddleLeft, heavy: false);

                var joinPill = CreateBox(rowGo.transform, "JoinBadge", new Vector2(-8f, 0f), new Vector2(92f, 32f),
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), IndieAmber);
                joinPill.GetComponent<Image>().raycastTarget = false;
                var jOut = joinPill.AddComponent<Outline>();
                jOut.effectColor = IndieInk;
                jOut.effectDistance = new Vector2(1.4f, -1.4f);
                CreateIndieText(joinPill.transform, "Lbl", LocalizationDB.T("ВОЙТИ", "JOIN", "加入"), 13, IndieInk,
                    Vector2.zero, new Vector2(84f, 24f), TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), heavy: true);

                var btn = rowGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.65f, 1.08f);
                    if (_lobbyIpInput != null) _lobbyIpInput.text = capturedIp;
                    LanCoopSession.Instance?.JoinHost(capturedIp);
                    RefreshCoopLobbyScreen(forceLanRebuild: true);
                });
                rowGo.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(0f);
            }
        }

        private GameObject CreateIndieKeycap(Transform parent, string keyLabel, out float measuredWidth, float height = 44f)
        {
            var cap = CreateIndieSliced(parent, "Key_" + keyLabel, "indie_keycap.png", new Vector4(18, 28, 20, 18),
                Vector2.zero, new Vector2(54f, height), Vector2.up, Vector2.up, Vector2.up);
            cap.GetComponent<Image>().raycastTarget = false;

            var txtGo = new GameObject("KeyText");
            txtGo.transform.SetParent(cap.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.text = keyLabel;
            txt.font = GetIndieHeavyFont();
            txt.fontSize = 16;
            txt.color = IndieInk;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            float textW = Mathf.Ceil(txt.preferredWidth);
            measuredWidth = Mathf.Clamp(textW + 38f, 52f, 128f);
            cap.GetComponent<RectTransform>().sizeDelta = new Vector2(measuredWidth, height);

            var trt = txt.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(-1f, 5f * height / 44f);
            trt.sizeDelta = new Vector2(measuredWidth - 16f, height - 12f);
            FitLabelWithinCell(txt, 13);

            return cap;
        }

        private void CreateIndieSliderRow(Transform parent, string label, float yPos, float initialVal, float minVal, float maxVal, bool isMultiplier, Action<float> onChanged, bool isDegrees = false)
        {
            var row = CreateBox(parent, "IndieRow_" + label, new Vector2(26f, yPos), new Vector2(828f, 68f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            row.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(row.transform, "Lbl", label, 22, IndieInk,
                new Vector2(0f, 0f), new Vector2(345f, 40f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), overrideFont: GetIndieBoldFont());

            float sliderW = 346f;
            var sliderHost = CreateBox(row.transform, "IndieSlider", new Vector2(356f, 0f), new Vector2(sliderW, 48f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.clear);

            var track = CreateIndieSliced(sliderHost.transform, "Track", "indie_slider_track.png", new Vector4(18, 16, 18, 16),
                Vector2.zero, new Vector2(sliderW, 24f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            track.GetComponent<Image>().raycastTarget = false;

            var slider = sliderHost.AddComponent<Slider>();
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.transition = Selectable.Transition.None;

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderHost.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.sizeDelta = new Vector2(0f, 24f);
            faRt.anchoredPosition = Vector2.zero;

            var fill = CreateIndieSliced(fillArea.transform, "Fill", "indie_slider_fill.png", new Vector4(18, 16, 18, 16),
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fill.GetComponent<Image>().raycastTarget = false;
            slider.fillRect = fill.GetComponent<RectTransform>();

            // Fixed-height HandleArea (exact 46px) for matte tactile 46x46 grip thumb!
            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sliderHost.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = new Vector2(0f, 0.5f);
            haRt.anchorMax = new Vector2(1f, 0.5f);
            haRt.pivot = new Vector2(0.5f, 0.5f);
            haRt.offsetMin = new Vector2(20f, -23f);
            haRt.offsetMax = new Vector2(-20f, 23f);

            var handle = new GameObject("Thumb");
            handle.transform.SetParent(handleArea.transform, false);
            var handleImg = handle.AddComponent<Image>();
            handleImg.sprite = GetIndieSprite("indie_slider_thumb.png", Vector4.zero);
            handleImg.preserveAspect = true;
            handleImg.color = Color.white;
            var hrt = handleImg.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0.5f);
            hrt.anchorMax = new Vector2(0f, 0.5f);
            hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.sizeDelta = new Vector2(46f, 46f);
            slider.handleRect = hrt;
            slider.targetGraphic = handleImg;

            var valBox = CreateIndieSliced(row.transform, "ValSticker", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(0f, 0f), new Vector2(102f, 48f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            valBox.GetComponent<Image>().raycastTarget = false;

            var valTxt = CreateIndieText(valBox.transform, "Value", "", 21, IndieAmber,
                new Vector2(-2f, 2f), new Vector2(80f, 34f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), LocalizationDB.GetMonoFont(), heavy: true);

            void UpdateValLabel(float val)
            {
                if (isDegrees) valTxt.text = Mathf.RoundToInt(val) + "°";
                else if (isMultiplier) valTxt.text = val.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "×";
                else valTxt.text = Mathf.RoundToInt(val * 100f) + "%";
            }

            float clamped = Mathf.Clamp(initialVal, minVal, maxVal);
            slider.value = clamped;
            UpdateValLabel(clamped);
            slider.onValueChanged.AddListener(v =>
            {
                UpdateValLabel(v);
                onChanged?.Invoke(v);
            });
        }

        // ============================================================
        // 11. FLOOR CONTRACTS BOARD
        // ============================================================
        private void BuildContractsScreen()
        {
            var root = CreateFullScreenPanel("Screen_Contracts", new Color32(10, 8, 9, 196));
            _panels[GameScreen.Contracts] = root;
            var mid = new Vector2(0.5f, 0.5f);
            var card = CreateIndieSliced(root.transform, "ContractsCard", "indie_panel_cream.png",
                new Vector4(30, 42, 38, 30), Vector2.zero, new Vector2(1600f, 940f), mid, mid, mid);

            CreateIndieText(card.transform, "ContractsTitle",
                LocalizationDB.T("ДОСКА КОНТРАКТОВ", "CONTRACT BOARD", "合约公告板"),
                34, IndieInk, new Vector2(48f, -32f), new Vector2(1360f, 48f));
            CreateIndieText(card.transform, "ContractsHint",
                LocalizationDB.T("Один контракт за раз. Срок идёт с момента принятия. Сумма указана с текущими бонусами.",
                    "One contract at a time. The clock starts on acceptance. Estimates include current bonuses.",
                    "一次只能接取一个合约。接取后开始计时。预计报酬已计入当前加成。"),
                20, IndieMuted, new Vector2(48f, -88f), new Vector2(1400f, 32f), heavy: false);

            var close = CreateIndieSliced(card.transform, "CloseContracts", "indie_btn_crimson.png",
                new Vector4(28, 36, 32, 28), new Vector2(-60f, -56f), new Vector2(64f, 64f), Vector2.one, Vector2.one, mid);
            CreateIndieIcon(close.transform, "CloseIcon", "indie_icon_close.png", new Vector2(-2f, 2f), 24f, mid, mid);
            var closeButton = close.AddComponent<UnityEngine.UI.Button>();
            closeButton.transition = Selectable.Transition.None;
            closeButton.onClick.AddListener(() => GameStateManager.Instance?.SetScreen(GameScreen.Playing));
            close.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(2.5f);

            // Cork and authored paper remain the board's content, within the shared cream shell.
            var cork = CreateBox(card.transform, "ContractsCork", new Vector2(48f, -144f), new Vector2(1504f, 696f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            AddSubtleCardTexture(cork.transform, "UI", "contracts_corkboard.png", 1f);
            for (int i = 0; i < GameStateManager.Contracts.Length; i++)
            {
                int index = i;
                var contract = GameStateManager.Contracts[i];
                var note = CreateBox(cork.transform, $"ContractNote_{i}",
                    new Vector2(32f + i % 3 * 492f, -24f - i / 3 * 324f), new Vector2(456f, 300f),
                    Vector2.up, Vector2.up, Vector2.up, Color.clear);
                note.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
                AddSubtleCardTexture(note.transform, "UI", "contract_note_card.png", 1f, IndieCream);
                var title = CreateIndieText(note.transform, "Title", LocalizationDB.Tr(contract.TitleRu),
                    24, IndieInk, new Vector2(40f, -48f), new Vector2(376f, 56f), TextAnchor.UpperLeft);
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                var objective = CreateIndieText(note.transform, "Objective", LocalizationDB.Tr(contract.ObjectiveRu),
                    20, IndieInk, new Vector2(40f, -108f), new Vector2(376f, 64f), TextAnchor.UpperLeft, heavy: false);
                objective.horizontalOverflow = HorizontalWrapMode.Wrap;
                // The payout and clock change with the shift. Give the access
                // condition its own translated cell, independent of digit widths.
                var price = CreateIndieText(note.transform, "Reward", "", 20, IndieInk,
                    new Vector2(40f, -176f), new Vector2(154f, 32f));
                FitLabelWithinCell(price, 16);
                var access = CreateIndieText(note.transform, "Access", "", 18, IndieInk,
                    new Vector2(204f, -176f), new Vector2(216f, 32f), TextAnchor.MiddleCenter, heavy: false);
                FitLabelWithinCell(access, 15);
                CreateIndieStickerButton(note.transform, $"Contract_{i}", "", "indie_btn_cream.png",
                    new Vector4(28, 36, 32, 28), IndieInk, new Vector2(24f, -216f), new Vector2(408f, 60f), () =>
                    {
                        var gsm = GameStateManager.Instance;
                        if (gsm == null) return;
                        if (gsm.AcceptContract(index)) gsm.SetScreen(GameScreen.Playing);
                        else RefreshContractsScreen(); // State may have changed since the board opened.
                    }, fontSize: 20, align: TextAnchor.MiddleCenter);
            }
            if (TicketSeventeen.Enabled) BuildDispatchSlip(cork.transform);
            // The yellow slip is already pinned to the cork texture. Use its blank
            // face for the shift tally instead of covering the artwork with another panel.
            var slip = CreateBox(cork.transform, "ContractTally", new Vector2(1347f, -568f),
                new Vector2(136f, 90f), Vector2.up, Vector2.up, mid, Color.clear);
            slip.GetComponent<Image>().raycastTarget = false;
            slip.transform.localRotation = Quaternion.Euler(0f, 0f, -3f);
            CreateIndieText(slip.transform, "TallyTitle", LocalizationDB.Tr("ГОТОВО"), 19, IndieInk,
                new Vector2(0f, -8f), new Vector2(136f, 28f), TextAnchor.MiddleCenter);
            CreateIndieText(slip.transform, "TallyValue", "", 32, IndieInk, new Vector2(0f, -35f),
                new Vector2(136f, 42f), TextAnchor.MiddleCenter, overrideFont: LocalizationDB.GetMonoFont(), heavy: true);

            var progress = CreateIndieText(card.transform, "ContractsProgress", "", 23, IndieInk,
                new Vector2(48f, -856f), new Vector2(1504f, 56f), TextAnchor.MiddleLeft, heavy: false);
            progress.horizontalOverflow = HorizontalWrapMode.Wrap;
            RefreshContractsScreen();
        }

        private void RefreshContractsScreen()
        {
            if (!_panels.TryGetValue(GameScreen.Contracts, out var panel) || !panel) return;
            var gsm = GameStateManager.Instance;
            var card = panel.transform.Find("ContractsCard");
            if (!card) return;
            if (TicketSeventeen.Enabled) RefreshDispatchSlip(gsm);
            var progress = card.Find("ContractsProgress")?.GetComponent<UnityEngine.UI.Text>();
            if (progress) progress.text = gsm && gsm.ActiveContractIndex >= 0 ? gsm.ContractProgress() : "";
            int finished = 0;

            for (int i = 0; i < GameStateManager.Contracts.Length; i++)
            {
                var note = card.Find($"ContractsCork/ContractNote_{i}");
                if (!note) continue;
                var button = note.Find($"Contract_{i}")?.GetComponent<UnityEngine.UI.Button>();
                if (!button) continue;
                bool completed = gsm && (gsm.CompletedMask & (1 << i)) != 0;
                if (completed) ++finished;
                bool active = gsm && gsm.ActiveContractIndex == i;
                bool available = gsm && gsm.CanAcceptContract(i);
                button.interactable = available;
                string sprite = completed ? "indie_btn_green.png" : active ? "indie_btn_amber.png" : "indie_btn_cream.png";
                var image = button.GetComponent<UnityEngine.UI.Image>();
                image.sprite = GetIndieSprite(sprite, new Vector4(28, 36, 32, 28));
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.color = ShellTheme.PaperColor(sprite, image.sprite != null);
                if (!available && !active && !completed) image.color *= new Color32(215, 205, 190, 255);
                var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
                label.color = completed || active || available ? IndieInk : IndieMuted;
                label.text = completed ? LocalizationDB.T("ВЫПОЛНЕН", "COMPLETED", "已完成")
                    : active ? LocalizationDB.T("В РАБОТЕ", "IN PROGRESS", "进行中")
                    : available ? LocalizationDB.T("ВЗЯТЬ КОНТРАКТ", "ACCEPT CONTRACT", "接取合约")
                    : gsm && gsm.ActiveContractIndex >= 0 ? LocalizationDB.T("ДРУГОЙ КОНТРАКТ АКТИВЕН", "ANOTHER CONTRACT IS ACTIVE", "已有进行中的合约")
                    : LocalizationDB.T("НЕДОСТУПЕН", "UNAVAILABLE", "不可接取");
                label.fontSize = !available && !active && !completed ? 17 : 20;
                label.resizeTextMaxSize = label.fontSize;
                var reward = note.Find("Reward")?.GetComponent<UnityEngine.UI.Text>();
                if (reward)
                {
                    var job = GameStateManager.Contracts[i];
                    var access = note.Find("Access").GetComponent<UnityEngine.UI.Text>();
                    access.text = !available ? "" : i == 4 && !gsm.NorthUnlocked
                        ? LocalizationDB.Tr("Нужен допуск к лифту")
                        : (i == 0 || i == 3) && !gsm.WestUnlocked
                            ? LocalizationDB.Tr("Запад закрыт") : "";
                    int payout = gsm ? gsm.ContractRewardNow(i) : job.BaseReward;
                    int seconds = active ? Mathf.Max(0, Mathf.CeilToInt(gsm.ActiveContractTimer)) : job.DurationSeconds;
                    string clock = $"{seconds / 60}:{seconds % 60:00}";
                    reward.text = completed ? "" : active ? $"+${payout}" : $"+${payout}   {clock}";
                    access.color = active && seconds <= 10 ? ColStampRed : IndieInk;
                    if (active) access.text = string.Format(LocalizationDB.T(
                        "Осталось {0}", "{0} left", "剩余 {0}"), clock);
                }
            }
            var tally = card.Find("ContractsCork/ContractTally/TallyValue")?.GetComponent<Text>();
            if (tally) tally.text = $"{finished}/{GameStateManager.Contracts.Length}";
        }

        // ============================================================
        // 12. 2026 INDIE VICTORY ENDING POSTER + SHIFT SUMMARY & KNOCKOUT
        // ============================================================
        private void BuildVictoryScreen()
        {
            var root = CreateFullScreenPanel("Screen_Victory", new Color32(12, 10, 10, 204));
            _panels[GameScreen.Victory] = root;

            var mid = new Vector2(0.5f, 0.5f);
            // Ending poster and a taller shift receipt with the persistent result rank.
            var card = CreateIndieSliced(root.transform, "VictoryReceiptCard", "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                Vector2.zero, new Vector2(1160f, 800f), mid, mid, mid);
            AddIndieTapeStrip(card.transform, "VicTapeTL", new Vector2(30f, -14f), new Vector2(0f, 1f), 26f, 152f);
            AddIndieTapeStrip(card.transform, "VicTapeBR", new Vector2(-34f, 20f), new Vector2(1f, 0f), 24f, 144f);

            // ---- LEFT COLUMN (620 x 540): FRAMED ENDING ILLUSTRATION POSTER ----
            var leftCol = CreateIndieSliced(card.transform, "VictoryPosterColumn", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(32f, -68f), new Vector2(620f, 540f), Vector2.up, Vector2.up, Vector2.up);
            leftCol.GetComponent<Image>().raycastTarget = false;

            var archiveTag = CreateIndieSliced(leftCol.transform, "PosterArchiveTag", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(20f, -16f), new Vector2(288f, 36f), Vector2.up, Vector2.up, Vector2.up);
            archiveTag.GetComponent<Image>().raycastTarget = false;
            _victoryArchiveText = CreateIndieText(archiveTag.transform, "Lbl",
                LocalizationDB.T("КАДР ФИНАЛА — ЭТАЖ 1 → 2", "FINALE POSTER — FLOOR 1 → 2", "通关海报 — 第1层 → 第2层"),
                14, IndieAmber, new Vector2(-2f, 2f), new Vector2(272f, 24f), TextAnchor.MiddleCenter, mid, mid, heavy: true);

            // Crisp dark-ink poster frame (580 x 334, exact 16:9 fit via AspectRatioFitter)
            var posterFrame = CreateBox(leftCol.transform, "EndingPosterFrame", new Vector2(20f, -62f), new Vector2(580f, 336f),
                Vector2.up, Vector2.up, Vector2.up, IndieInk);
            posterFrame.GetComponent<Image>().raycastTarget = false;
            TicketEdge.Cut(posterFrame, new Color32(250, 243, 224, 215), 10f, 2.2f);

            var posterMat = new GameObject("PosterSafeArea");
            posterMat.transform.SetParent(posterFrame.transform, false);
            var pmRt = posterMat.AddComponent<RectTransform>();
            StretchFull(pmRt, 5f);

            var posterGo = new GameObject("EndingPosterArt");
            posterGo.transform.SetParent(posterMat.transform, false);
            _victoryPosterImage = posterGo.AddComponent<RawImage>();
            _victoryPosterImage.raycastTarget = false;
            StretchFull(_victoryPosterImage.rectTransform);
            _victoryPosterAspect = posterGo.AddComponent<AspectRatioFitter>();
            _victoryPosterAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            _victoryPosterAspect.aspectRatio = 16f / 9f;

            // Subtle warm masking tape corners holding the poster print
            AddIndieTapeStrip(posterFrame.transform, "PosterTapeTL", new Vector2(18f, -6f), new Vector2(0f, 1f), 28f, 92f);
            AddIndieTapeStrip(posterFrame.transform, "PosterTapeTR", new Vector2(-18f, -6f), new Vector2(1f, 1f), -26f, 92f);

            // Bottom poster caption plate
            var captionPlate = CreateIndieSliced(leftCol.transform, "PosterCaptionPlate", "indie_well_cream.png", new Vector4(22, 22, 22, 22),
                new Vector2(20f, -412f), new Vector2(580f, 108f), Vector2.up, Vector2.up, Vector2.up);
            captionPlate.GetComponent<Image>().raycastTarget = false;

            var captionTitle = _victoryCaptionText = CreateIndieText(captionPlate.transform, "PosterCaption",
                LocalizationDB.T("ПРОРЫВ НА 2-Й ЭТАЖ — БАШНЯ «ЭНТРОПИК»", "BREAKOUT TO FLOOR 2 — ENTROPIC TOWER", "突破至第2层 — 熵能大厦"),
                18, IndieInk, new Vector2(16f, -16f), new Vector2(548f, 34f), TextAnchor.MiddleCenter, heavy: true);
            captionTitle.resizeTextForBestFit = true;
            captionTitle.resizeTextMinSize = 14;
            captionTitle.resizeTextMaxSize = 18;

            var captionSub = _victoryCaptionSubText = CreateIndieText(captionPlate.transform, "PosterCaptionSub",
                LocalizationDB.T("Северный лифт запущен — впереди 2-й этаж и директор по кадрам.",
                                 "North Elevator engaged — Floor 2 and the HR Director await.",
                                 "北翼电梯已启动——前方是第2层与人事总监。"),
                14, IndieMuted, new Vector2(16f, -54f), new Vector2(548f, 40f), TextAnchor.MiddleCenter, heavy: false);
            captionSub.horizontalOverflow = HorizontalWrapMode.Wrap;
            captionSub.resizeTextForBestFit = true;
            captionSub.resizeTextMinSize = 14;
            captionSub.resizeTextMaxSize = 18;

            // ---- RIGHT COLUMN (460 x 540): STAMP + VERDICT + SHIFT RECEIPT + CTA BUTTONS ----
            var rightCol = CreateBox(card.transform, "VictoryRightColumn", new Vector2(668f, -68f), new Vector2(460f, 660f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            rightCol.GetComponent<Image>().raycastTarget = false;

            // Stamped corporate shift clearance banner
            var stampPill = CreateIndieSliced(rightCol.transform, "VictoryStamp", "indie_btn_crimson.png", new Vector4(28, 36, 32, 28),
                new Vector2(0f, 0f), new Vector2(452f, 64f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            stampPill.GetComponent<Image>().raycastTarget = false;
            stampPill.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -1.3f);
            var stampLbl = _victoryStampText = CreateIndieText(stampPill.transform, "StampLbl",
                LocalizationDB.T("ЭТАЖ 1 ЗАЧИЩЕН!", "FLOOR 1 CLEARED!", "第1层已清空！"),
                28, IndieWhite, new Vector2(-2f, 3f), new Vector2(424f, 44f),
                TextAnchor.MiddleCenter, mid, mid, heavy: true);
            stampLbl.resizeTextForBestFit = true;
            stampLbl.resizeTextMinSize = 20;
            stampLbl.resizeTextMaxSize = 28;

            _victoryVerdictSub = CreateIndieText(rightCol.transform, "VictorySub",
                LocalizationDB.T("КВИТАНЦИЯ СМЕНЫ — БАШНЯ «ЭНТРОПИК»", "SHIFT RECEIPT — ENTROPIC TOWER", "班次结算单 — 熵能大厦"),
                14, IndieMuted, new Vector2(0f, -72f), new Vector2(456f, 40f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), heavy: true);
            _victoryVerdictSub.horizontalOverflow = HorizontalWrapMode.Wrap;
            _victoryVerdictSub.resizeTextForBestFit = true;
            _victoryVerdictSub.resizeTextMinSize = 12;
            _victoryVerdictSub.resizeTextMaxSize = 15;

            // Warm kraft receipt summary tray
            var receipt = CreateIndieSliced(rightCol.transform, "ReceiptKraft", "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                new Vector2(0f, -118f), new Vector2(460f, 394f), Vector2.up, Vector2.up, Vector2.up);
            receipt.GetComponent<Image>().raycastTarget = false;

            CreateIndieText(receipt.transform, "ResultRankLabel",
                LocalizationDB.T("ИТОГОВЫЙ РАНГ", "FINAL RANK", "最终评级"),
                22, IndieInk, new Vector2(22f, -16f), new Vector2(306f, 32f), heavy: true);
            CreateIndieText(receipt.transform, "ResultRankValue", "D",
                48, IndieInk, new Vector2(338f, -12f), new Vector2(100f, 62f), TextAnchor.MiddleCenter, overrideFont: LocalizationDB.GetMonoFont(), heavy: true);
            CreateIndieText(receipt.transform, "ResultRankProgress", "",
                16, IndieMuted, new Vector2(22f, -50f), new Vector2(310f, 28f), overrideFont: GetLocalizedReadoutFont(), heavy: false);
            var rankCriteria = CreateIndieText(receipt.transform, "ResultRankCriteria",
                LocalizationDB.T("Каждые $100: +1. Кадр, сданный в HR: +4.\nСияющий кадр: +12.",
                    "Each $100: +1. Coder handed to HR: +4.\nShiny coder: +12.",
                    "每赚取$100：+1。交给HR的程序员：+4。\n闪光程序员：+12。"),
                15, IndieMuted, new Vector2(22f, -82f), new Vector2(416f, 48f), heavy: false);
            rankCriteria.horizontalOverflow = HorizontalWrapMode.Wrap;

            _victoryTimeValue = CreateVictoryStatRow(receipt.transform, "RowTime",
                LocalizationDB.T("ВРЕМЯ СМЕНЫ", "SHIFT TIME", "班次耗时"), "00:00", IndieAmber, -136f, 424f);
            _victoryCashValue = CreateVictoryStatRow(receipt.transform, "RowCash",
                LocalizationDB.T("ЗАРАБОТАНО КЭША", "CASH EARNED", "累计收入"), "$0", IndieEmerald, -198f, 424f);
            _victoryCodersValue = CreateVictoryStatRow(receipt.transform, "RowCoders",
                LocalizationDB.T("ПОЙМАНО КОДЕРОВ", "CODERS CAUGHT", "捕获程序员"), "0", IndieCream, -260f, 424f);
            _victoryShinyValue = CreateVictoryStatRow(receipt.transform, "RowShiny",
                LocalizationDB.T("СИЯЮЩИЕ КАДРЫ", "SHINY DROPS", "闪光稀有掉落"), "0", IndieAmber, -322f, 424f);

            // Move the mounts, not the animated buttons: each sticker keeps its local
            // press/hover origin both on the illustrated receipt and on the compact one.
            Transform Mount(string id)
            {
                var mount = CreateBox(rightCol.transform, id, Vector2.zero, new Vector2(460f, 62f),
                    Vector2.up, Vector2.up, Vector2.up, Color.clear);
                mount.GetComponent<Image>().raycastTarget = false;
                return mount.transform;
            }
            var continueButton = CreateIndieStickerButton(Mount("ContinueMount"), "Btn_VictoryFreeRoam",
                LocalizationDB.T("НА 2-Й ЭТАЖ", "TO FLOOR 2", "前往第2层"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                Vector2.zero, new Vector2(460f, 62f),
                ContinueCampaignFromVictory,
                iconFile: "indie_icon_play.png", fontSize: 21, tiltDeg: -0.6f, align: TextAnchor.MiddleCenter);
            _victoryContinueText = continueButton.GetComponentInChildren<Text>();

            var menuButton = CreateIndieStickerButton(Mount("MenuMount"), "Btn_VictoryMainMenu",
                LocalizationDB.T("В ГЛАВНОЕ МЕНЮ", "MAIN MENU", "返回主菜单"),
                "indie_btn_cream.png", new Vector4(28, 36, 32, 28), IndieInk,
                Vector2.zero, new Vector2(460f, 62f),
                ExitVictoryToMenu,
                iconFile: "indie_icon_exit.png", fontSize: 20, tiltDeg: 0.6f, align: TextAnchor.MiddleCenter);
            _victoryMenuText = menuButton.GetComponentInChildren<Text>();
        }

        private static bool CanSaveReport(GameStateManager gsm) =>
            gsm.ReportNeedsSave && !GameSaveSystem.PersonalSlotProtected;

        private void RefreshVictoryActions(GameStateManager gsm)
        {
            int floor = gsm.CurrentFloor;
            _victoryOfferSave = CanSaveReport(gsm);
            if (!_victoryOfferSave) _victoryRetry = false;
            else if (floor >= 4 && !_victoryRetry) BeginVictoryRetry();
            if (_victoryMenuText) _victoryMenuText.text = _victoryRetry
                ? LocalizationDB.T("В МЕНЮ БЕЗ СОХРАНЕНИЯ", "MENU WITHOUT SAVING", "不保存并返回菜单")
                : _victoryOfferSave ? LocalizationDB.T("СОХРАНИТЬ И В МЕНЮ", "SAVE AND EXIT TO MENU", "保存并返回菜单")
                : LocalizationDB.T("В ГЛАВНОЕ МЕНЮ", "MAIN MENU", "返回主菜单");
            if (_victoryContinueText) _victoryContinueText.text = _victoryRetry
                ? LocalizationDB.T("ПОВТОРИТЬ ЗАПИСЬ", "RETRY SAVE", "重试保存")
                : floor < 4
                ? LocalizationDB.FormatT("НА {0}-Й ЭТАЖ", "TO FLOOR {0}", floor + 1)
                : LocalizationDB.T("НОВАЯ ИГРА", "NEW GAME", "新游戏");
            if (_victoryStampText) _victoryStampText.text = _victoryRetry
                ? LocalizationDB.T("АКТ НЕ СОХРАНЁН", "REPORT NOT SAVED", "报告未保存")
                : floor >= 4
                ? LocalizationDB.T("БАШНЯ ПРОЙДЕНА!", "TOWER COMPLETE!", "大厦已通关！")
                : floor == 1 && gsm.BossEscapedPursuit
                    ? LocalizationDB.Tr("ЭТАЖ 1: ПРОРЫВ")
                    : LocalizationDB.FormatT("ЭТАЖ {0} ЗАКРЫТ", "FLOOR {0} CLEARED", floor);
        }

        private void BeginVictoryRetry()
        {
            _victoryRetry = true;
            // A double-click on Save must not accept the newly offered discard.
            _victorySkipAfter = Time.unscaledTime + .75f;
        }

        private bool VictoryActionReady(GameStateManager gsm)
        {
            if (!gsm || gsm.CurrentScreen != GameScreen.Victory ||
                CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending) return false;
            if (gsm.CurrentFloor == 1 && gsm.HasHostWorld && !gsm.CheckLiftAuthority()) return false;
            if (_victoryOfferSave == CanSaveReport(gsm)) return true;
            RefreshVictoryActions(gsm);
            return false;
        }

        private void ExitVictoryToMenu()
        {
            var gsm = GameStateManager.Instance;
            if (!VictoryActionReady(gsm)) return;
            if (_victoryRetry)
            {
                if (Time.unscaledTime < _victorySkipAfter) return;
                _victoryRetry = false;
            }
            else if (_victoryOfferSave && !GameSaveSystem.SaveNow())
            {
                BeginVictoryRetry();
                RefreshVictoryScreen();
                return;
            }
            gsm.SetScreen(GameScreen.MainMenu);
        }

        private void ContinueCampaignFromVictory()
        {
            var gsm = GameStateManager.Instance;
            if (!VictoryActionReady(gsm)) return;
            if (_victoryRetry)
            {
                if (!GameSaveSystem.SaveNow()) { BeginVictoryRetry(); return; }
                RefreshVictoryActions(gsm);
                if (gsm.CurrentFloor == 1) gsm.SetScreen(GameScreen.MainMenu);
                else _victorySkipAfter = Time.unscaledTime + .75f;
                return;
            }
            if (gsm.CurrentFloor >= 4)
            {
                // Retry and New Game share a position on the final receipt.
                if (Time.unscaledTime >= _victorySkipAfter) gsm.StartNewShift(false);
                return;
            }
            if (!GameSaveSystem.CanTravelToFloor(gsm.CurrentFloor + 1, out string reason))
            {
                if (_victoryVerdictSub) _victoryVerdictSub.text = reason;
                return;
            }
            RefreshVictoryScreen();
            _victoryLiftStarted = CampaignLiftTransition.TryBegin(gsm.CurrentFloor + 1);
            if (!_victoryLiftStarted && _victoryVerdictSub)
                _victoryVerdictSub.text = LocalizationDB.T("Лифт недоступен. Ты ещё на этом этаже.",
                    "Lift unavailable. You are still on this floor.", "电梯不可用。你仍在本层。");
        }

        private void UpdateVictoryActions(GameStateManager gsm)
        {
            if (CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending) return;
            if (_victoryOfferSave != CanSaveReport(gsm)) RefreshVictoryActions(gsm);
            if (_victoryLiftStarted)
            {
                // A successful journey destroys the old screen. Only a cancelled
                // ride returns to this receipt; its HUD is hidden here.
                _victoryLiftStarted = false;
                if (_victoryVerdictSub) _victoryVerdictSub.text = GameSaveSystem.TravelFailureReason ??
                    LocalizationDB.T("Поездка отменена. Ты ещё на этом этаже.",
                        "Trip cancelled. You are still on this floor.", "行程已取消。你仍在本层。");
            }
            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                _victoryRetry = false;
                RefreshVictoryScreen();
            }
        }

        private void LoadVictoryPosterTexture(bool escaped)
        {
            if (_victoryPosterImage == null) return;
            // This picture is the encounter, not the later choice of what to do with the AI.
            var tex = Resources.Load<Texture2D>(escaped ? "ShiftComic/shift_escape" : "ShiftComic/shift_win")
                   ?? RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "ending_floor1_poster.png")
                   ?? RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "session_01_card.png");
            if (tex != null)
            {
                _victoryPosterImage.texture = tex;
                _victoryPosterImage.color = Color.white;
                if (_victoryPosterAspect != null && tex.height > 0)
                {
                    _victoryPosterAspect.aspectRatio = tex.width / (float)tex.height;
                }
            }
            else
            {
                _victoryPosterImage.texture = null;
                _victoryPosterImage.color = new Color32(28, 22, 20, 255);
            }
        }

        private Text CreateVictoryStatRow(Transform parent, string name, string label, string initialValue, Color valueColor, float yPos, float rowWidth = 608f)
        {
            var row = CreateBox(parent, name, new Vector2(18f, yPos), new Vector2(rowWidth, 56f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            row.GetComponent<Image>().raycastTarget = false;

            float pillW = rowWidth < 500f ? 148f : 186f;
            float labelW = rowWidth - pillW - 14f;
            int labelSize = rowWidth < 500f ? 17 : 20;
            int valSize = rowWidth < 500f ? 20 : 23;

            var lbl = CreateIndieText(row.transform, "Label", label, labelSize, IndieInk,
                new Vector2(4f, 0f), new Vector2(labelW, 40f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), heavy: true);
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 13;
            lbl.resizeTextMaxSize = labelSize;

            var pill = CreateIndieSliced(row.transform, "ValPill", "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(0f, 0f), new Vector2(pillW, 46f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            pill.GetComponent<Image>().raycastTarget = false;

            return CreateIndieText(pill.transform, "Value", initialValue, valSize, valueColor,
                new Vector2(-2f, 2f), new Vector2(pillW - 16f, 34f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), overrideFont: LocalizationDB.GetMonoFont(), heavy: true);
        }

        private void RefreshVictoryScreen()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            if (gsm.CurrentFloor == 1) LoadVictoryPosterTexture(gsm.BossEscapedPursuit);

            float sec = Mathf.Max(0f, gsm.ShiftTimer);
            int mins = Mathf.FloorToInt(sec / 60f);
            int secs = Mathf.FloorToInt(sec % 60f);

            if (_victoryTimeValue != null) _victoryTimeValue.text = $"{mins:00}:{secs:00}";
            if (_victoryCashValue != null) _victoryCashValue.text = $"${gsm.TotalEarned}";
            if (_victoryCodersValue != null) _victoryCodersValue.text = gsm.CodersCaughtThisShift.ToString();
            if (_victoryShinyValue != null) _victoryShinyValue.text = gsm.ShinyCodersCaught.ToString();

            int floor = Mathf.Max(1, gsm.CurrentFloor);
            RefreshVictoryActions(gsm);
            if (_victoryArchiveText) _victoryArchiveText.text = LocalizationDB.FormatT("АКТ ЭТАЖА {0}", "FLOOR {0} REPORT", floor);
            if (_victoryCaptionText) _victoryCaptionText.text = LocalizationDB.T("БАШНЯ «ЭНТРОПИК»", "ENTROPIC TOWER");
            if (_victoryCaptionSubText) _victoryCaptionSubText.text = floor > 1
                ? CampaignHud.Source?.ObjectiveText ?? LocalizationDB.T("Результат смены сохранён.", "Shift result recorded.")
                : VerdictOutcome(gsm.BossEscapedPursuit);
            // Upper floors use a compact receipt; the first floor keeps its ending illustration.
            if (_panels.TryGetValue(GameScreen.Victory, out var victoryPanel))
            {
                var receipt = victoryPanel.transform.Find("VictoryReceiptCard/VictoryRightColumn/ReceiptKraft");
                if (receipt)
                {
                    var result = ShiftResultRank.Calculate(gsm.TotalEarned, gsm.TotalCodersSoldToHr,
                        gsm.ShinyCodersCaught);
                    var rankValue = receipt.Find("ResultRankValue")?.GetComponent<Text>();
                    var progress = receipt.Find("ResultRankProgress")?.GetComponent<Text>();
                    if (rankValue) rankValue.text = result.Rank;
                    if (progress) progress.text = result.NextRank == null
                        ? LocalizationDB.FormatT("Баллы: {0} — высший ранг", "Score: {0} — highest rank", result.Score)
                        : LocalizationDB.FormatT("Баллы: {0} — до {1}: {2}", "Score: {0} — to {1}: {2}",
                            result.Score, result.NextRank, result.PointsToNextRank);
                }
                var card = victoryPanel.transform.Find("VictoryReceiptCard") as RectTransform;
                if (card)
                {
                    bool spread = floor == 1;
                    card.sizeDelta = spread ? new Vector2(1160f, 756f) : new Vector2(524f, 800f);
                    var posterColumn = card.Find("VictoryPosterColumn");
                    if (posterColumn) posterColumn.gameObject.SetActive(floor == 1);
                    var receiptColumn = card.Find("VictoryRightColumn") as RectTransform;
                    if (receiptColumn)
                    {
                        receiptColumn.anchoredPosition = new Vector2(spread ? 668f : 32f, -68f);
                        ((RectTransform)receiptColumn.Find("ContinueMount")).anchoredPosition =
                            new Vector2(0f, spread ? -562f : -528f);
                        ((RectTransform)receiptColumn.Find("MenuMount")).anchoredPosition =
                            spread ? new Vector2(-556f, -562f) : new Vector2(0f, -598f);
                        ((RectTransform)receipt).anchoredPosition = new Vector2(0f, spread ? -146f : -118f);
                        _victoryVerdictSub.rectTransform.sizeDelta = new Vector2(456f, spread ? 66f : 40f);
                        _victoryVerdictSub.resizeTextMaxSize = spread ? 18 : 15;
                    }
                }
            }
            if (_victoryVerdictSub != null && floor == 4 && FactoryShare.HasCopy(gsm) &&
                HowToVibeCoder.Floor4.Floor4Director.Instance?.Verdict is 1 or 2)
                _victoryVerdictSub.text = FactoryShare.Receipt(HowToVibeCoder.Floor4.Floor4Director.Instance.Verdict == 1);
            else if (_victoryVerdictSub != null && floor >= 4)
                _victoryVerdictSub.text = HowToVibeCoder.Floor4.Floor4Director.Instance?.Verdict == 1
                    ? LocalizationDB.T("АРХИВ ОПЕЧАТАН.\nЧЕТЫРЕ ЭТАЖА — ФИНАЛЬНЫЙ АКТ ПОДПИСАН.", "ARCHIVE SEALED.\nFOUR FLOORS — FINAL REPORT SIGNED.", "档案已封存。\n四层全部完成，最终报告已签署。")
                    : LocalizationDB.T("АРХИВ ОТКРЫТ ДЛЯ АУДИТА.\nЧЕТЫРЕ ЭТАЖА — ФИНАЛЬНЫЙ АКТ ПОДПИСАН.", "ARCHIVE OPENED FOR AUDIT.\nFOUR FLOORS — FINAL REPORT SIGNED.", "档案已开放内部审计。\n四层全部完成，最终报告已签署。");
            else if (_victoryVerdictSub != null && floor > 1)
                _victoryVerdictSub.text = LocalizationDB.T("АКТ ПОДПИСАН — РЕЗУЛЬТАТ СМЕНЫ СОХРАНЁН", "REPORT SIGNED — SHIFT RESULT RECORDED");
            else if (_victoryVerdictSub != null)
            {
                string decision = gsm.Verdict switch
                {
                    AgentVerdict.Contained => LocalizationDB.Tr("АГЕНТ ИЗОЛИРОВАН"),
                    AgentVerdict.Released => LocalizationDB.Tr("АГЕНТ ОТПУЩЕН В СЕТЬ"),
                    _ => LocalizationDB.T("ДОСТУП НА 2-Й ЭТАЖ", "FLOOR 2 UNLOCKED", "第2层已解锁")
                };
                _victoryVerdictSub.text = gsm.VerdictPayout is int paid ? decision + "  +$" + paid : decision;
            }
        }

        private void BuildKnockoutScreen()
        {
            var medical = CreateFullScreenPanel("HRMedical", new Color32(16, 12, 12, 192));
            _panels[GameScreen.Knockout] = medical;
            var middle = Vector2.one * 0.5f;

            var clipboard = CreateBox(medical.transform, "Clipboard", Vector2.zero, new Vector2(780f, 638f), middle, middle, middle, Color.clear);
            clipboard.GetComponent<Image>().raycastTarget = true;
            AddSubtleCardTexture(clipboard.transform, "UI", "knockout_clipboard_bg.png", 1f, IndieCream);

            CreateIndieText(clipboard.transform, "MedicalStamp",
                LocalizationDB.T("МЕДПУНКТ HR", "HR MEDICAL", "HR 医务室"),
                34, ColStampRed, new Vector2(8f, 122f), new Vector2(480f, 48f),
                TextAnchor.MiddleCenter, middle, middle, heavy: true);

            _knockoutBodyText = CreateIndieText(clipboard.transform, "Recovery",
                LocalizationDB.FormatT(
                    "Привели в чувство в холле.\nУдержание за инцидент: ${0}.\nСнаряжение и пропуски сохранены.",
                    "Revived in the main lobby.\nIncident fine: ${0}.\nGear and keycards preserved.", 0),
                21, ColSepiaInk, new Vector2(8f, 10f), new Vector2(490f, 150f),
                TextAnchor.MiddleCenter, middle, middle, heavy: false);
            _knockoutBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Real clickable chunky Indie button (works by mouse click AND Space!)
            var btnAnchor = CreateBox(clipboard.transform, "RecoverBtnAnchor", new Vector2(8f, -138f), new Vector2(364f, 68f),
                middle, middle, middle, Color.clear);
            btnAnchor.GetComponent<Image>().raycastTarget = false;

            CreateIndieStickerButton(btnAnchor.transform, "Btn_KnockoutRecover",
                GameStateManager.Instance && GameStateManager.Instance.CurrentFloor == 1
                    ? LocalizationDB.T("ВСТАТЬ  [ПРОБЕЛ]", "GET UP  [SPACE]", "起身  [空格]")
                    : LocalizationDB.T("ПРОБЕЛ — ВСТАТЬ В СТРОЙ", "SPACE — GET BACK UP", "空格 — 重返岗位"),
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                Vector2.zero, new Vector2(364f, 68f), () =>
                {
                    if (PlayerFPSController.Instance != null)
                        PlayerFPSController.Instance.RecoverFromKnockout();
                    else
                        GameStateManager.Instance?.SetScreen(GameScreen.Playing);
                }, fontSize: 20, tiltDeg: -0.6f, align: TextAnchor.MiddleCenter);
        }

        private static string LiftStartLine => LocalizationDB.T(
            "Герой: Контакт есть! Северный лифт ожил... Слышь, а кто там в кабине топает?!",
            "Hero: Contact made! North Elevator is live... Wait, who's stomping inside that cab?!",
            "主角：通电了！北电梯启动了……等等，轿厢里谁在跺脚？！");

        private void RetireLiftStart(GameStateManager gsm)
        {
            // The first repair line is frozen behind the clipboard. The encounter
            // may already have reset the lift. Don't drop a replacement or a queued reply.
            if (!gsm || gsm.CurrentFloor != 1 || gsm.ElevatorRepaired) return;
            if (DismissBannerIfCurrent(LiftStartLine) && _bannerTimer <= 0f)
                DisplayBannerImmediate(LocalizationDB.T("Петрович: Контакт был. Короткий.",
                    "Petrovich: We had a connection. Briefly.", "彼得罗维奇：通电了。就一小会儿。"), 2.8f);
        }

        private void RefreshKnockoutScreen()
        {
            var gsm = GameStateManager.Instance;
            int fine = gsm != null ? gsm.LastKnockoutFine : 0;
            if (_knockoutBodyText != null)
            {
                if (gsm && gsm.CurrentFloor == 1)
                {
                    var next = !gsm.MetVeronika
                        ? LocalizationDB.T("Вернёшься ко входу.", "You’ll return to the entrance.", "将返回入口。")
                        // Recovery starts at HR, not at the position where the player fell.
                        : TicketSeventeen.Pending(gsm) && !TicketSeventeen.Paused(gsm)
                        ? TicketSeventeen.Goal(TicketSeventeen.Step(gsm), gate: true)
                        : gsm.NorthUnlocked && !gsm.ElevatorRepaired
                        ? LocalizationDB.T("От стойки HR вернись к северному лифту. Щиток нужно перепаять.",
                            "Return from HR to the north lift. The panel needs soldering.", "从人事部返回北侧电梯，重新焊接控制箱。")
                        : LocalizationDB.T("Продолжишь от стойки Вероники.", "Resume at Veronika’s desk.", "从维罗妮卡的柜台继续。");
                    _knockoutBodyText.text = string.Format(LocalizationDB.T(
                        "Штраф: ${0}. Осталось: ${1}.\nСнаряжение сохранено.\n{2}",
                        "Fine: ${0}. Cash left: ${1}.\nYou keep your gear.\n{2}",
                        "罚款：${0}。剩余：${1}。\n装备已保留。\n{2}"), fine, gsm.Cash, next);
                    return;
                }
                _knockoutBodyText.text = LocalizationDB.FormatT(
                    "Привели в чувство в холле.\nУдержание за инцидент: ${0}.\nСнаряжение и пропуски сохранены.",
                    "Revived in the main lobby.\nIncident fine: ${0}.\nGear and keycards preserved.",
                    fine);
            }
        }

        // A pager joke may replace the pager's own previous message,
        // never a conversation, a receipt or a queued follow-up.
        internal bool CanUseRadio(string lastRadioLine) =>
            _bannerQueue.Count == 0 && (_bannerTimer <= 0f || _hudBannerRawText == lastRadioLine);

        private void ShowBanner(string text, float duration)
        {
            _bannerQueue.Clear();
            DisplayBannerImmediate(text, duration);
        }

        internal bool BannerPending(string text)
        {
            if (string.IsNullOrEmpty(text) || !_hudBannerObj || !_hudBannerObj.activeSelf || _bannerTimer <= 0f)
                return false;
            foreach (var item in _bannerQueue)
                if (item.text == text) return true;
            return false;
        }

        // A follow-up interaction on the same station can answer immediately
        // without swallowing its next line. Never resurrect a dismissed line.
        internal bool ShowBeforeQueuedLine(string expected, string text, float duration)
        {
            if (_bannerQueue.Count == 0 || _bannerQueue.Peek().text != expected ||
                !_hudBannerObj || !_hudBannerText || !_hudBannerObj.activeSelf) return false;
            DisplayBannerImmediate(text, duration);
            return true;
        }

        // The clerk's second copy is on demand. Keep it with the signature
        // even if LateUpdate already queued a promotion behind that line.
        internal bool QueueFollowUp(string setup, string text, float duration)
        {
            if (!_hudBannerObj || !_hudBannerObj.activeSelf || _bannerTimer <= 0f) return false;
            if (_hudBannerRawText == text) return true;
            foreach (var pending in _bannerQueue)
                if (pending.text == text) return true;

            // Rotate the original entries once. If the signature has already
            // passed, finish the other messages before answering.
            int count = _bannerQueue.Count;
            bool placed = _hudBannerRawText == setup;
            if (placed) _bannerQueue.Enqueue((text, duration));
            for (int i = 0; i < count; i++)
            {
                var next = _bannerQueue.Dequeue();
                _bannerQueue.Enqueue(next);
                if (placed || next.text != setup) continue;
                _bannerQueue.Enqueue((text, duration));
                placed = true;
            }
            if (!placed) _bannerQueue.Enqueue((text, duration));
            return true;
        }

        // Release only the exact banner owned by a finished cinematic. Preserve replacements and queue.
        public bool DismissBannerIfCurrent(string expectedText)
        {
            if (_hudBannerObj == null || _hudBannerText == null || !_hudBannerObj.activeSelf) return false;
            if (_hudBannerRawText != expectedText && _hudBannerText.text != expectedText) return false;
            _bannerTimer = 0f;
            if (_bannerQueue.Count > 0)
            {
                var next = _bannerQueue.Dequeue();
                DisplayBannerImmediate(next.text, next.duration);
            }
            else
            {
                _hudBannerRawText = null;
                _hudBannerObj.SetActive(false);
            }
            return true;
        }

        private void EnqueueBanner(string text, float duration)
        {
            if (_hudBannerObj == null || _hudBannerText == null) return;
            if (_bannerTimer <= 0f || !_hudBannerObj.activeSelf)
            {
                DisplayBannerImmediate(text, duration);
            }
            else
            {
                _bannerQueue.Enqueue((text, duration));
            }
        }

        private void DisplayBannerImmediate(string text, float duration)
        {
            if (_hudBannerObj == null || _hudBannerText == null) return;
            _hudBannerRawText = text;
            _bannerTimer = Mathf.Max(1.2f, duration);
            RefreshHudBanner();
        }

        private void RefreshHudBanner()
        {
            _hudBannerText.supportRichText = true;
            _hudBannerText.text = FormatSubtitleRichText(_hudBannerRawText);
            _hudBannerObj.SetActive(true);

            if (_hudBannerObj.activeInHierarchy)
            {
                RefreshHudMessageViewport();
                FitHudBanner();
                AlignHudPromptAndDownedBanner();
            }
            else
            {
                // Hidden Text has no active Canvas for font metrics. Reflow when the HUD returns.
                _hudMessageScale = 0f;
            }
        }

        private static string FormatSubtitleRichText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            if (raw.IndexOf("<color=", StringComparison.OrdinalIgnoreCase) >= 0) return raw;

            if (raw.IndexOf('\n') < 0)
            {
                return FormatSubtitleLine(raw);
            }

            string[] lines = raw.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = FormatSubtitleLine(lines[i]);
            }
            return string.Join("\n", lines);
        }

        private static string FormatSubtitleLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return line;
            int colon = line.IndexOf(':');
            if (colon <= 0 || colon > 36 || colon >= line.Length - 1) return line;

            string speaker = line.Substring(0, colon).Trim();
            if (string.IsNullOrEmpty(speaker)) return line;

            // Ignore timestamps, currency readouts, or non-speaker prefixes
            char first = speaker[0];
            if (!char.IsLetter(first)) return line;

            string lower = speaker.ToLowerInvariant();

            // Skip system notification prefixes (not character dialogue)
            if (lower.StartsWith("куплено") || lower.StartsWith("purchased") ||
                lower.StartsWith("контракт") || lower.StartsWith("contract") ||
                lower.StartsWith("установлен") || lower.StartsWith("upgrade") ||
                lower.StartsWith("удержание") || lower.StartsWith("fine") ||
                lower.StartsWith("открыто") || lower.StartsWith("unlocked") ||
                lower.StartsWith("ошибка") || lower.StartsWith("error"))
            {
                return line;
            }

            string hex;
            if (lower.Contains("герой") || lower == "hero" || lower.Contains("игрок") ||
                lower == "player" || lower == "ты" || lower == "you" ||
                lower.Contains("протагонист") || lower.Contains("主角"))
            {
                hex = "#F5C451";
            }
            else if (lower.Contains("вероник") || lower.Contains("veronik") ||
                     lower == "hr" || lower.StartsWith("hr ") || lower.StartsWith("hr-") ||
                     lower.Contains("维罗妮卡"))
            {
                hex = "#62E5D6";
            }
            else if (lower == "сб" || lower.StartsWith("сб ") || lower.Contains("охран") ||
                     lower.Contains("босс") || lower.Contains("гуру") ||
                     lower.Contains("ии-агент") || lower.Contains("ии-директор") ||
                     lower == "ии" || lower.StartsWith("ии ") || lower.StartsWith("ии-") ||
                     lower.Contains("нулевой промпт") || lower.Contains("директор") ||
                     lower.Contains("security") || lower.Contains("boss") || lower.Contains("guru") ||
                     lower.Contains("warden") || lower.Contains("leviathan") ||
                     lower.Contains("director") || lower.StartsWith("ai ") || lower.StartsWith("ai-") ||
                     lower.Contains("安保") || lower.Contains("首领"))
            {
                hex = "#FF6B6B";
            }
            else
            {
                hex = "#9CC4FF";
            }

            string rest = line.Substring(colon + 1);
            return $"<color={hex}><b>{speaker}:</b></color>{rest}";
        }

        // ============================================================
        // PROCEDURAL VECTOR UI SPRITES (ZERO MISSING GLYPHS)
        // ============================================================
        private void BuildProceduralSprites()
        {
            _heartSprite = CreateHeartSprite(48);
            _boltSprite = CreateBoltSprite(48);
            _coffeeSprite = CreateCoffeeSprite(48);
            _tapeReelSprite = CreateTapeReelSprite(64);
            _checkBoxEmptySprite = CreateCheckboxSprite(32, false);
            _checkBoxCheckedSprite = CreateCheckboxSprite(32, true);
            _knobSprite = CreateCircleSprite(48);
            _slotNeedleDownSprite = CreateTrianglePointerSprite(48, pointDown: true);
            _slotNeedleUpSprite = CreateTrianglePointerSprite(48, pointDown: false);
            _hitmarkerSprite = CreateHitmarkerSprite(64);
            _damageVignetteSprite = CreateRadialVignetteSprite(256);
            _frogBadgeSprite = CreateFrogBadgeSprite(40);
            _solderGlowSprite = CreateRadialGlowSprite(64);
        }

        private static Sprite CreateHitmarkerSprite(int size)
        {
            // Real 4-tick '×' FPS hitmarker with dark ink outline for legibility over bright marble & dark walnut
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            Vector2[] starts =
            {
                new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.14f),
                new Vector2(0.14f, 0.86f), new Vector2(0.86f, 0.86f)
            };
            Vector2[] ends =
            {
                new Vector2(0.37f, 0.37f), new Vector2(0.63f, 0.37f),
                new Vector2(0.37f, 0.63f), new Vector2(0.63f, 0.63f)
            };

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float minD = 99f;
                    for (int s = 0; s < 4; s++)
                    {
                        float d = DistanceToSegment(nx, ny, starts[s].x, starts[s].y, ends[s].x, ends[s].y);
                        if (d < minD) minD = d;
                    }
                    float coreA = Mathf.Clamp01((0.036f - minD) * size * 0.9f + 0.5f);
                    float outlineA = Mathf.Clamp01((0.062f - minD) * size * 0.9f + 0.5f);
                    if (outlineA <= 0.01f)
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(20f, 255f, coreA));
                        px[y * size + x] = new Color32(rgb, rgb, rgb, (byte)Mathf.RoundToInt(outlineA * 255f));
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateRadialVignetteSprite(int size)
        {
            // Radial edge-only arterial crimson damage vignette (100% clear center, dramatic red edges)
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    // Elliptical distance weighted slightly stronger on screen corners/edges
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01((r - 0.54f) / 0.62f);
                    float smooth = edge * edge * (3f - 2f * edge);
                    byte a = (byte)Mathf.RoundToInt(smooth * 240f);
                    px[y * size + x] = new Color32(198, 18, 28, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateFrogBadgeSprite(int size)
        {
            // Crisp minimal Jaba-Frog head silhouette (two popped eyes + rounded frog head)
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float headDx = (nx - 0.50f) / 0.40f;
                    float headDy = (ny - 0.40f) / 0.28f;
                    bool inHead = headDx * headDx + headDy * headDy <= 1f;
                    float eyeL = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.28f, 0.72f));
                    float eyeR = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.72f, 0.72f));
                    bool inEyes = eyeL <= 0.16f || eyeR <= 0.16f;
                    bool inPupils = eyeL <= 0.065f || eyeR <= 0.065f;
                    bool inSmile = ny >= 0.30f && ny <= 0.35f && nx >= 0.28f && nx <= 0.72f;
                    bool solid = (inHead || inEyes) && !inPupils && !inSmile;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(solid ? 255 : 0));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateRadialGlowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    float glow = r * r;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(glow * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateTrianglePointerSprite(int size, bool pointDown)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            Vector2[] outer = pointDown
                ? new[] { new Vector2(0.06f, 0.94f), new Vector2(0.94f, 0.94f), new Vector2(0.50f, 0.08f) }
                : new[] { new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.06f), new Vector2(0.50f, 0.92f) };
            Vector2[] inner = pointDown
                ? new[] { new Vector2(0.20f, 0.84f), new Vector2(0.80f, 0.84f), new Vector2(0.50f, 0.24f) }
                : new[] { new Vector2(0.20f, 0.16f), new Vector2(0.80f, 0.16f), new Vector2(0.50f, 0.76f) };
            float halfStep = 0.5f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float outA = PointInPolygonSupersampled(nx, ny, outer, halfStep);
                    if (outA <= 0.01f)
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float inA = PointInPolygonSupersampled(nx, ny, inner, halfStep);
                    // Crisp #14110F ink outline + bright crimson/amber fill
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(20f, 245f, inA));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(17f, 72f, inA));
                    byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(15f, 44f, inA));
                    px[y * size + x] = new Color32(r, g, b, (byte)Mathf.RoundToInt(outA * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float r = size * 0.44f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((r - dist) * 0.85f + 0.5f);
                    // Subtle warm metallic rim shading inside circle
                    float rim = Mathf.Clamp01((dist - (r - 2.6f)) / 2.6f);
                    byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(255f, 214f, rim));
                    px[y * size + x] = new Color32(rgb, (byte)Mathf.RoundToInt(rgb * 0.96f), (byte)Mathf.RoundToInt(rgb * 0.88f), (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateCheckboxSprite(int size, bool checkedState)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    bool onBorder = nx >= 0.08f && nx <= 0.92f && ny >= 0.08f && ny <= 0.92f &&
                                    (nx <= 0.19f || nx >= 0.81f || ny <= 0.19f || ny >= 0.81f);
                    bool onCheck = false;
                    if (checkedState)
                    {
                        float d1 = DistanceToSegment(nx, ny, 0.24f, 0.50f, 0.43f, 0.30f);
                        float d2 = DistanceToSegment(nx, ny, 0.43f, 0.30f, 0.77f, 0.72f);
                        onCheck = Mathf.Min(d1, d2) <= 0.075f;
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)((onBorder || onCheck) ? 255 : 0));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float lenSq = dx * dx + dy * dy;
            float t = lenSq > 1e-6f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lenSq) : 0f;
            float cx = ax + t * dx;
            float cy = ay + t * dy;
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        }

        private Image CreateChecklistBox(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = _checkBoxEmptySprite;
            img.color = ColBrass;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(18f, 18f);
            return img;
        }

        private Text CreateChecklistLabel(Transform parent, string name, string text, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = LocalizationDB.GetGameplayFont();
            txt.text = text;
            txt.fontSize = 15;
            txt.color = IndieCream;
            txt.alignment = TextAnchor.MiddleLeft;
            FitLabelWithinCell(txt, 12);
            txt.raycastTarget = false;
            txt.rectTransform.sizeDelta = new Vector2(width, 22f);
            return txt;
        }

        private static Sprite CreateHeartSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / size - .5f);
                    // Rounded lobes over a tapered point; signed distances retain the notch at HUD size.
                    float lobe = Vector2.Distance(new Vector2(nx, ny), new Vector2(.22f, .67f)) - .24f;
                    float tip = Mathf.Max(ny - .65f, Mathf.Max(.06f - ny, nx * 1.34f - ny + .06f));
                    float alpha = Mathf.Clamp01(.5f - Mathf.Min(lobe, tip) * size);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateBoltSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            Vector2[] poly =
            {
                new Vector2(0.58f, 0.95f),
                new Vector2(0.20f, 0.46f),
                new Vector2(0.47f, 0.46f),
                new Vector2(0.36f, 0.05f),
                new Vector2(0.80f, 0.55f),
                new Vector2(0.53f, 0.55f)
            };

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float alpha = PointInPolygonSupersampled(nx, ny, poly, 0.5f / size);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCoffeeSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    bool on = false;

                    // Saucer base
                    if (ny >= 0.12f && ny <= 0.19f && nx >= 0.14f && nx <= 0.78f) on = true;
                    // Cup body (tapered slightly toward bottom)
                    float taper = Mathf.Lerp(0.06f, 0f, Mathf.Clamp01((ny - 0.21f) / 0.42f));
                    if (ny >= 0.21f && ny <= 0.63f && nx >= 0.18f + taper && nx <= 0.72f - taper) on = true;
                    // Cup handle (hollow ring on right)
                    float hx = (nx - 0.73f) / 0.14f;
                    float hy = (ny - 0.44f) / 0.14f;
                    float hr = Mathf.Sqrt(hx * hx + hy * hy);
                    if (nx >= 0.68f && hr <= 1.0f && hr >= 0.55f) on = true;
                    // Two subtle steam wisps above rim
                    if (ny >= 0.70f && ny <= 0.90f)
                    {
                        float wave = Mathf.Sin((ny - 0.70f) * 24f) * 0.03f;
                        if (Mathf.Abs(nx - (0.36f + wave)) < 0.032f || Mathf.Abs(nx - (0.54f - wave)) < 0.032f)
                            on = true;
                    }

                    px[y * size + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateTapeReelSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float alpha = 0f;

                    // Outer flange rim + inner hub + 3 spokes (real 1998 cassette reel silhouette)
                    if (r <= 0.94f && r >= 0.24f)
                    {
                        float spokeWave = Mathf.Cos(ang * 3f);
                        bool inOuterRim = r >= 0.76f;
                        bool inInnerHub = r <= 0.42f;
                        bool inSpoke = spokeWave > 0.52f;
                        if (inOuterRim || inInnerHub || inSpoke)
                        {
                            float outerEdge = Mathf.Clamp01((0.94f - r) * 24f);
                            float innerEdge = Mathf.Clamp01((r - 0.24f) * 24f);
                            alpha = Mathf.Min(outerEdge, innerEdge);
                        }
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static float PointInPolygonSupersampled(float x, float y, Vector2[] poly, float halfStep)
        {
            int hits = 0;
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    if (IsPointInPolygon(x + sx * halfStep * 0.5f, y + sy * halfStep * 0.5f, poly)) hits++;
                }
            }
            return hits * 0.25f;
        }

        private static bool IsPointInPolygon(float x, float y, Vector2[] poly)
        {
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((poly[i].y > y) != (poly[j].y > y)) &&
                    (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / ((poly[j].y - poly[i].y) + 1e-6f) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        // ============================================================
        // CLEAN UGUI HELPERS
        // ============================================================
        private void CreateHudIcon(Transform parent, string name, Sprite sprite, Color color, float w, float h)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(w, h);
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private Text CreateHudRowValue(Transform parent, string name, string initial, float width, Color color, int fontSize = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = LocalizationDB.GetMonoFont();
            txt.text = initial;
            txt.fontSize = fontSize > 0 ? fontSize : (name == "HudHpVal" || name == "HudStaminaVal" ? 26 : 20);
            txt.color = color;
            txt.alignment = TextAnchor.MiddleLeft;
            FitLabelWithinCell(txt, 12);
            txt.raycastTarget = false;
            txt.rectTransform.sizeDelta = new Vector2(width, 32f);
            return txt;
        }

        private static void CreateHudSpacer(Transform parent, float width)
        {
            var go = new GameObject("Spacer");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 10f);
        }

        private GameObject CreateKeycapBadge(Transform parent, string keyLabel, float width, float height)
        {
            return CreateKeycapBadge(parent, keyLabel, width, height, out _);
        }

        private GameObject CreateKeycapBadge(Transform parent, string keyLabel, float width, float height, out Text keyText)
        {
            var cap = new GameObject("Keycap_" + keyLabel);
            cap.transform.SetParent(parent, false);
            var bg = cap.AddComponent<Image>();
            bg.color = ColKeycapBg;
            bg.raycastTarget = false;
            bg.rectTransform.sizeDelta = new Vector2(width, height);

            // Physical beveled keycap underside edge + brass rim
            var bevel = cap.AddComponent<Shadow>();
            bevel.effectColor = ColKeycapEdge;
            bevel.effectDistance = new Vector2(0f, -2.5f);

            var rim = cap.AddComponent<Outline>();
            rim.effectColor = ColBrass;
            rim.effectDistance = new Vector2(1.2f, -1.2f);

            keyText = CreateText(cap.transform, "KeyLbl", keyLabel, keyLabel.Length > 2 ? 12 : 15, ColBrass,
                Vector2.zero, new Vector2(width - 4f, height - 2f), TextAnchor.MiddleCenter, true, anchorCenter: true);
            return cap;
        }

        private Button CreateKeycapActionButton(Transform parent, string name, string keyLabel, string label,
            Vector2 pos, Vector2 size, Color bgColor, Color textColor, Action onClick)
        {
            return CreateKeycapActionButton(parent, name, keyLabel, label, pos, size, bgColor, textColor, onClick, out _);
        }

        private Button CreateKeycapActionButton(Transform parent, string name, string keyLabel, string label,
            Vector2 pos, Vector2 size, Color bgColor, Color textColor, Action onClick, out Text labelText)
        {
            var box = CreateIndieSliced(parent, name, name == "DossierOpt1" ? "indie_btn_amber.png" : "indie_btn_cream.png",
                new Vector4(28, 38, 34, 28), pos, size, Vector2.up, Vector2.up, Vector2.up);
            var btn = box.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var cap = CreateIndieKeycap(box.transform, keyLabel, out float capW);
            var capRt = cap.GetComponent<RectTransform>();
            capRt.anchorMin = capRt.anchorMax = capRt.pivot = new Vector2(0f, 0.5f);
            capRt.anchoredPosition = new Vector2(20f, 0f);

            float textLeft = 32f + capW;
            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(box.transform, false);
            labelText = txtGo.AddComponent<Text>();
            labelText.font = GetIndieBoldFont();
            labelText.text = label;
            labelText.fontSize = 20;
            labelText.color = IndieInk;
            labelText.alignment = TextAnchor.MiddleLeft;
            FitLabelWithinCell(labelText, 16);
            labelText.raycastTarget = false;
            var trt = labelText.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(textLeft, 16f);
            trt.offsetMax = new Vector2(-24f, -12f);

            box.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(0f);
            return btn;
        }

        private static void AddSubtleCardTexture(Transform cardTransform, string subFolder, string fileName, float alpha, Color? fallback = null)
        {
            var tex = RuntimeModelLoader.LoadTextureFromDiskOrResources(subFolder, fileName);
            if (tex == null)
            {
                if (fallback.HasValue && cardTransform.TryGetComponent<Image>(out var surface))
                    surface.color = fallback.Value;
                return;
            }
            var bgGo = new GameObject("CardSurfaceArt");
            bgGo.transform.SetParent(cardTransform, false);
            var raw = bgGo.AddComponent<RawImage>();
            raw.texture = tex;
            raw.color = new Color(1f, 1f, 1f, alpha);
            raw.raycastTarget = false;
            StretchFull(raw.rectTransform, 4f);
        }

        private GameObject CreateFullScreenPanel(string name, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_canvas.transform, false);
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = bgColor.a > 0.01f;
            StretchFull(img.rectTransform);
            return go;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector2 pos, Vector2 size,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            var rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, Color color,
            Vector2 pos, Vector2 size, TextAnchor align, bool displayFont,
            bool anchorBottomLeft = false, bool anchorBottomRight = false, bool anchorTopRight = false, bool anchorCenter = false,
            Color? keyline = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = displayFont && DisplayFont != null ? DisplayFont : BodyFont;
            txt.text = content;
            if (IsGameplayText(parent)) txt.font = displayFont ? LocalizationDB.GetDisplayFont(DisplayFont) : LocalizationDB.GetGameplayFont();
            txt.fontSize = fontSize;
            txt.lineSpacing = 1.08f;
            txt.color = color;
            txt.alignment = align;
            FitLabelWithinCell(txt);
            txt.raycastTarget = false;

            var rt = txt.rectTransform;
            if (anchorBottomLeft) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f); }
            else if (anchorBottomRight) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f); }
            else if (anchorTopRight) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f); }
            else if (anchorCenter) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); }
            else { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); }
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            if (keyline.HasValue) AddTextKeyline(txt, keyline.Value);
            return txt;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
            Color bgColor, Color textColor, Action onClick, bool anchorTopRight = false)
        {
            Vector2 anchor = anchorTopRight ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            var box = CreateBox(parent, name, pos, size, anchor, anchor, anchor, bgColor);
            var btn = box.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(bgColor, Color.white, 0.16f);
            colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.18f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateText(box.transform, "Label", label, 20, textColor, Vector2.zero, size - new Vector2(20f, 8f),
                TextAnchor.MiddleCenter, true, anchorCenter: true);
            txt.raycastTarget = false;
            return btn;
        }

        private void CreateLabeledSlider(Transform parent, string label, float yPos, float initialVal, float minVal, float maxVal, Action<float> onChanged)
        {
            CreateText(parent, "Lbl_" + label, label, 19, ColIvory, new Vector2(62f, yPos), new Vector2(432f, 28f), TextAnchor.MiddleLeft, false);

            var sliderGo = CreateBox(parent, "Slider_" + label, new Vector2(62f, yPos - 32f), new Vector2(432f, 24f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Color32(16, 12, 12, 255));
            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = minVal;
            slider.maxValue = maxVal;

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.AddComponent<RectTransform>();
            StretchFull(fillAreaRt, 2f);

            var fill = CreateBox(fillArea.transform, "Fill", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), ColBrass);
            slider.fillRect = fill.GetComponent<RectTransform>();

            var handle = CreateBox(sliderGo.transform, "Handle", Vector2.zero, new Vector2(18f, 28f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), ColIvory);
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.value = Mathf.Clamp(initialVal, minVal, maxVal);
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        }

        private static Texture2D _menuShade;
        private static Sprite _edgeSprite;
        private static void AddBrassOutline(GameObject go, float thickness)
        {
            var frame=new GameObject("Frame").AddComponent<Image>();
            if(!_edgeSprite)
            {
                var tex=Texture2D.whiteTexture;
                _edgeSprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one);
            }
            frame.sprite=_edgeSprite; frame.type=Image.Type.Sliced;frame.fillCenter=false;
            frame.pixelsPerUnitMultiplier=1/Mathf.Max(1,thickness);

            frame.transform.SetParent(go.transform,false);
            frame.color=ColBrass;
            frame.raycastTarget=false;
            StretchFull(frame.rectTransform);
        }

        // A two-sided glyph edge keeps type readable over moving scenery and printed artwork.
        private static void AddTextKeyline(Text text, Color edge)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = edge;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void AddTextShadow(Text txt)
        {
            var sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(1.6f, -1.6f);
        }

        private static void StretchFull(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}

