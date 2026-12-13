using System;
using System.Collections.Generic;
using System.Globalization;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Source-style drop-down Developer Console (~ / Ё), strictly gated by the Settings toggle
    /// (off by default for players, persisted in PlayerPrefs).
    /// Supports sv_cheats 1, noclip (3D fly-through), floor 1..4 instant teleport, god, money, speed, fov, fps, unlock_all, tp, pos, clear, help.
    /// </summary>
    [DefaultExecutionOrder(-1000)] // Capture the console key before gameplay and the EventSystem poll it.
    public sealed class DeveloperConsoleController : MonoBehaviour
    {
        public const string PrefKeyEnabled = "htvc_dev_console_enabled";

        public static DeveloperConsoleController Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        internal static int InputTransitionFrame { get; private set; } = -1;
        internal static bool IsFloorChangePending { get; private set; }
        public static bool SvCheatsEnabled { get; private set; }
        public static bool GodModeEnabled { get; private set; }
        public static bool NoclipEnabled { get; private set; }
        public static float SpeedMultiplier { get; private set; } = 1f;
        public static bool ShowFpsCounter { get; private set; }

        public static bool IsConsoleEnabledInSettings
        {
            get => PlayerPrefs.GetInt(PrefKeyEnabled, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefKeyEnabled, value ? 1 : 0);
                PlayerPrefs.Save();
                if (!value)
                {
                    DisableCheats();
                    ShowFpsCounter = false;
                    if (Instance != null)
                    {
                        Instance.SetConsoleOpen(false);
                        if (Instance._fpsBadgeGo != null) Instance._fpsBadgeGo.SetActive(false);
                    }
                }
            }
        }

        private static readonly string[] KnownCommands =
        {
            "help", "sv_cheats", "noclip", "floor", "god", "money",
            "speed", "fov", "fps", "netgrip", "unlock_all", "tp", "pos", "clear"
        };

        private Canvas _canvas;
        private GameObject _panelRoot;
        private GameObject _pointerBlocker;
        private Text _logText;
        private ScrollRect _scrollRect;
        private InputField _inputField;
        private Text _statusPill;
        private Text _titleText;
        private Text _placeholderText;
        private GameObject _fpsBadgeGo;
        private Text _fpsBadgeText;

        private readonly List<string> _lines = new List<string>(128);
        private readonly List<string> _history = new List<string>(64);
        private int _historyCursor = -1;
        private float _fpsAccum;
        private int _fpsFrames;
        private float _fpsTimer;
        private CursorLockMode _prevLockMode = CursorLockMode.Locked;
        private bool _prevCursorVisible;
        private bool _focusNextFrame;
        private bool _closeAfterInput;
        private GameScreen? _screenUnderConsole;
        private GameObject _previousSelection;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureExists();
        }

        public static DeveloperConsoleController EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("DeveloperConsoleController");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            return go.AddComponent<DeveloperConsoleController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            BuildUI();
            LocalizationDB.OnLanguageChanged += OnLanguageChanged;
            RefreshLocalizedUI();
            LogWelcomeHint();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            LocalizationDB.OnLanguageChanged -= OnLanguageChanged;
            if (Instance == this)
            {
                IsOpen = false;
                IsFloorChangePending = false;
                InputTransitionFrame = -1;
                DisableCheats();
                ShowFpsCounter = false;
                Instance = null;
            }
        }

        private void OnLanguageChanged(string languageCode)
        {
            _lines.Clear();
            if (_logText != null) _logText.text = string.Empty;
            RefreshLocalizedUI();
            LogWelcomeHint();
        }

        private void LogWelcomeHint()
        {
            Log(LocalizationDB.T("<color=#E8B85C>How to Vibe Coder — Консоль разработчика</color>", "<color=#E8B85C>How to Vibe Coder — Developer Console</color>", "<color=#E8B85C>How to Vibe Coder — 开发者控制台</color>"));
            Log(LocalizationDB.T("Введи <color=#8EE8FF>help</color> для списка команд. Для полёта и этажей: <color=#8EE8FF>sv_cheats 1</color>, затем <color=#8EE8FF>noclip</color> или <color=#8EE8FF>floor 1..4</color>.", "Enter <color=#8EE8FF>help</color> for commands. For flight and floors, enter <color=#8EE8FF>sv_cheats 1</color>, then <color=#8EE8FF>noclip</color> or <color=#8EE8FF>floor 1..4</color>.", "输入 <color=#8EE8FF>help</color> 查看命令。飞行或切换楼层：先输入 <color=#8EE8FF>sv_cheats 1</color>，再输入 <color=#8EE8FF>noclip</color> 或 <color=#8EE8FF>floor 1..4</color>。"));
        }

        private void RefreshLocalizedUI()
        {
            var font = LocalizationDB.GetMonoFont();
            if (font != null)
            {
                if (_titleText != null) _titleText.font = font;
                if (_placeholderText != null) _placeholderText.font = font;
                if (_logText != null) _logText.font = font;
                if (_statusPill != null) _statusPill.font = font;
                if (_fpsBadgeText != null) _fpsBadgeText.font = font;
                if (_inputField != null && _inputField.textComponent != null) _inputField.textComponent.font = font;
            }
            if (_titleText != null) _titleText.text = LocalizationDB.T("КОНСОЛЬ  (~ / Esc — закрыть, Tab — автодополнение)", "DEV CONSOLE  (~ / Esc — close, Tab — autocomplete)", "开发者控制台  (~ / Esc — 关闭，Tab — 自动补全)");
            RefreshStatusPill();
            if (_placeholderText != null) _placeholderText.text = LocalizationDB.T("Введи команду (например: sv_cheats 1, noclip, floor 2, god)...", "Enter a command (e.g. sv_cheats 1, noclip, floor 2, god)...", "输入命令（例如 sv_cheats 1、noclip、floor 2、god）...");
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && IsOpen) SetConsoleOpen(false);
        }

        private System.Collections.IEnumerator EnterPlayingAfterLoad(AsyncOperation load, string sceneName)
        {
            yield return load;
            // Let the destination directors and GameStateManager.Start initialize the shift.
            yield return null;
            IsFloorChangePending = false;
            if (_pointerBlocker != null) _pointerBlocker.SetActive(false);
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.gameObject.scene.name == sceneName && gsm.CurrentScreen == GameScreen.MainMenu)
            {
                if (gsm.CurrentFloor == 1 && !gsm.HasStartedShift)
                    gsm.StartNewShift(true);
                else
                    gsm.SetScreen(GameScreen.Playing);
            }
            RefreshStatusPill();
        }

        private void Update()
        {
            UpdateFpsBadge();

            if (GameInput.GetRawKeyDown(KeyCode.BackQuote))
            {
                if (IsConsoleEnabledInSettings)
                {
                    if (IsOpen) _closeAfterInput = true;
                    else SetConsoleOpen(true);
                }
                return;
            }

            if (!IsOpen) return;

            if (GameInput.GetRawKeyDown(KeyCode.Escape))
            {
                _closeAfterInput = true;
                return;
            }

            if (_inputField != null && (_focusNextFrame || !_inputField.isFocused))
            {
                _focusNextFrame = false;
                _inputField.ActivateInputField();
                _inputField.MoveTextEnd(false);
            }

            if (GameInput.GetRawKeyDown(KeyCode.Tab))
            {
                AutocompleteInput();
            }
            else if (GameInput.GetRawKeyDown(KeyCode.UpArrow))
            {
                BrowseHistory(-1);
            }
            else if (GameInput.GetRawKeyDown(KeyCode.DownArrow))
            {
                BrowseHistory(+1);
            }
        }

        private void LateUpdate()
        {
            // Keep the raycast blocker and selection through EventSystem.Update on the closing frame.
            if (_closeAfterInput) SetConsoleOpen(false);
        }

        internal void SyncScreenUnderConsole(GameScreen screen)
        {
            if (_screenUnderConsole != screen)
            {
                _screenUnderConsole = screen;
                bool playing = screen == GameScreen.Playing;
                _prevLockMode = playing ? CursorLockMode.Locked : CursorLockMode.None;
                _prevCursorVisible = !playing;
                _previousSelection = null;
            }

            var events = EventSystem.current;
            if (_inputField == null || events == null || events.alreadySelecting ||
                events.currentSelectedGameObject == _inputField.gameObject) return;
            // Pause and Settings select a default button when their panel is shown.
            _previousSelection = events.currentSelectedGameObject;
            events.SetSelectedGameObject(_inputField.gameObject);
        }

        public void SetConsoleOpen(bool open)
        {
            if (open && (!IsConsoleEnabledInSettings || IsFloorChangePending || GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive)) return;
            _closeAfterInput = false;
            if (IsOpen == open) return;

            IsOpen = open;
            InputTransitionFrame = Time.frameCount;
            var events = EventSystem.current;
            if (open && events != null) _previousSelection = events.currentSelectedGameObject;
            if (_pointerBlocker != null) _pointerBlocker.SetActive(open || IsFloorChangePending);
            if (_panelRoot != null) _panelRoot.SetActive(open);

            var gsm = GameStateManager.Instance;
            if (open)
            {
                _screenUnderConsole = gsm != null ? gsm.CurrentScreen : (GameScreen?)null;
                _prevLockMode = Cursor.lockState;
                _prevCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RefreshStatusPill();
                if (_inputField != null)
                {
                    if (events != null && !events.alreadySelecting) events.SetSelectedGameObject(_inputField.gameObject);
                    _inputField.text = string.Empty;
                    _historyCursor = _history.Count;
                    _focusNextFrame = true;
                }
            }
            else
            {
                if (_inputField != null) _inputField.DeactivateInputField();
                _focusNextFrame = false;
                bool sameScreen = gsm == null || gsm.CurrentScreen == _screenUnderConsole;
                bool shouldLock = gsm != null && gsm.CurrentScreen == GameScreen.Playing;
                Cursor.lockState = sameScreen ? _prevLockMode : (shouldLock ? CursorLockMode.Locked : CursorLockMode.None);
                Cursor.visible = sameScreen ? _prevCursorVisible : !shouldLock;
                if (events != null && !events.alreadySelecting)
                    events.SetSelectedGameObject(!IsFloorChangePending && sameScreen && _previousSelection != null && _previousSelection.activeInHierarchy ? _previousSelection : null);
                _previousSelection = null;
            }
        }

        private void OnSubmitCommand(string raw)
        {
            if (!IsOpen || _closeAfterInput) return;
            string cmd = (raw ?? string.Empty).Trim();
            if (_inputField != null)
            {
                _inputField.text = string.Empty;
                _focusNextFrame = true;
            }
            if (string.IsNullOrEmpty(cmd)) return;

            if (_history.Count == 64) _history.RemoveAt(0);
            _history.Add(cmd);
            _historyCursor = _history.Count;
            Log($"> <color=#FFFFFF>{cmd}</color>");
            ExecuteCommand(cmd);
        }

        public void ExecuteCommand(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || !IsConsoleEnabledInSettings) return;
            string[] parts = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

            string cmd = parts[0].ToLowerInvariant();
            switch (cmd)
            {
                case "netgrip":
                    if (parts.Length == 2 && int.TryParse(parts[1], out int grip) && grip >= 1 && grip <= 4)
                        WeaponSystem.NetGripNumber = grip;
                    else if (parts.Length > 1)
                        Log("netgrip 1..4");
                    Log($"netgrip = {WeaponSystem.NetGripNumber}");
                    break;

                case "help":
                    Log(LocalizationDB.T("<color=#E8B85C>Доступные команды:</color>", "<color=#E8B85C>Available commands:</color>", "<color=#E8B85C>可用命令：</color>"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>sv_cheats 1|0</color> — включить/выключить читы", "  <color=#8EE8FF>sv_cheats 1|0</color> — enable/disable cheats", "  <color=#8EE8FF>sv_cheats 1|0</color> — 启用/禁用作弊"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>noclip</color> — полёт сквозь стены (WASD + Space вверх + Ctrl/C вниз + Shift быстро)", "  <color=#8EE8FF>noclip</color> — fly through walls (WASD, Space up, Ctrl/C down, Shift faster)", "  <color=#8EE8FF>noclip</color> — 穿墙飞行（WASD 移动，Space 上升，Ctrl/C 下降，Shift 加速）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>floor 1|2|3|4</color> — мгновенный переход на Этаж 1 (Энтропик), 2 (HR), 3 (Финтех), 4 (СБ)", "  <color=#8EE8FF>floor 1|2|3|4</color> — instantly go to Floor 1 (Entropic), 2 (HR), 3 (Fintech), 4 (Security)", "  <color=#8EE8FF>floor 1|2|3|4</color> — 立即前往第1层（熵能）、第2层（人事）、第3层（金融科技）、第4层（安保）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>god</color> — режим бога (бессмертие + бесконечная стамина)", "  <color=#8EE8FF>god</color> — god mode (invincibility + unlimited stamina)", "  <color=#8EE8FF>god</color> — 无敌模式（无敌及无限体力）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>money amount</color> — выдать доллары (например: money 5000)", "  <color=#8EE8FF>money amount</color> — grant dollars (e.g. money 5000)", "  <color=#8EE8FF>money amount</color> — 获得美元（例如 money 5000）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>speed 0.5..5</color> — множитель скорости ходьбы/полёта", "  <color=#8EE8FF>speed 0.5..5</color> — walking/flight speed multiplier", "  <color=#8EE8FF>speed 0.5..5</color> — 行走/飞行速度倍率"));
                    string fovRange = $"fov {PlayerLookPreferences.MinimumFov:0}..{PlayerLookPreferences.MaximumFov:0}";
                    Log(LocalizationDB.T("  <color=#8EE8FF>fov 60..110</color> — угол обзора камеры", "  <color=#8EE8FF>fov 60..110</color> — camera field of view", "  <color=#8EE8FF>fov 60..110</color> — 摄像机视野角度").Replace("fov 60..110", fovRange));
                    Log(LocalizationDB.T("  <color=#8EE8FF>fps 1|0</color> — счётчик FPS в углу экрана", "  <color=#8EE8FF>fps 1|0</color> — toggle FPS counter", "  <color=#8EE8FF>fps 1|0</color> — 显示/隐藏帧率计数器"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>unlock_all</color> — открыть всё оружие, моды и скины", "  <color=#8EE8FF>unlock_all</color> — unlock all weapons, mods and skins", "  <color=#8EE8FF>unlock_all</color> — 解锁所有武器、改装和皮肤"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>tp x y z / pos</color> — телепорт / текущие координаты", "  <color=#8EE8FF>tp x y z / pos</color> — teleport / current coordinates", "  <color=#8EE8FF>tp x y z / pos</color> — 传送 / 当前位置"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>netgrip 1..4</color> — хват сачка", "  <color=#8EE8FF>netgrip 1..4</color> — net grip", "  <color=#8EE8FF>netgrip 1..4</color> — 捕网握法"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>clear</color> — очистить консоль", "  <color=#8EE8FF>clear</color> — clear console", "  <color=#8EE8FF>clear</color> — 清空控制台"));
                    break;

                case "clear":
                    _lines.Clear();
                    if (_logText != null) _logText.text = string.Empty;
                    break;

                case "sv_cheats":
                    if (parts.Length < 2)
                    {
                        Log($"sv_cheats = {(SvCheatsEnabled ? 1 : 0)}");
                        return;
                    }
                    if (!TryReadSwitch(parts, out bool on)) return;
                    if (on) SvCheatsEnabled = true;
                    else DisableCheats();
                    Log(on
                        ? LocalizationDB.T("<color=#7CFF8B>sv_cheats 1 — ЧИТЫ ВКЛЮЧЕНЫ. Теперь работают noclip, floor 1..4, god, money.</color>", "<color=#7CFF8B>sv_cheats 1 — CHEATS ON. noclip, floor 1..4, god, money enabled.</color>", "<color=#7CFF8B>sv_cheats 1 — 作弊已开启。noclip、floor 1..4、god、money 可用。</color>")
                        : LocalizationDB.T("<color=#FF9C8A>sv_cheats 0 — читы выключены (god/noclip сброшены).</color>", "<color=#FF9C8A>sv_cheats 0 — cheats off (god/noclip reset).</color>", "<color=#FF9C8A>sv_cheats 0 — 作弊已关闭（god/noclip 已重置）。</color>"));
                    break;

                case "noclip":
                    if (!RequireCheats()) return;
                    bool fly = !NoclipEnabled;
                    if (parts.Length > 1 && !TryReadSwitch(parts, out fly)) return;
                    NoclipEnabled = fly;
                    Log(NoclipEnabled
                        ? LocalizationDB.T("<color=#7CFF8B>noclip ВКЛ — свободный полёт сквозь стены (WASD + Space/Ctrl + Shift).</color>", "<color=#7CFF8B>noclip ON — fly through walls (WASD + Space/Ctrl + Shift).</color>", "<color=#7CFF8B>noclip 开启 — 穿墙飞行（WASD + Space/Ctrl + Shift）。</color>")
                        : LocalizationDB.T("<color=#FFD27D>noclip ВЫКЛ — возврат к обычной физике.</color>", "<color=#FFD27D>noclip OFF — normal physics restored.</color>", "<color=#FFD27D>noclip 关闭 — 恢复正常物理。</color>"));
                    break;

                case "vibecode":
                    var vc = FindFirstObjectByType<HowToVibeCoder.Floor2.VibeCodePromptSystem>();
                    if (vc == null)
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>Вайбкод-промпт доступен на Этаже 2 (используй 'floor 2').</color>", "<color=#FF9C8A>Vibecode prompt is available on Floor 2 (use 'floor 2').</color>", "<color=#FF9C8A>氛围编程终端位于二楼（使用 floor 2）。</color>"));
                        return;
                    }
                    string sub = parts.Length == 1 ? "menu" : parts.Length == 2 ? parts[1].ToLowerInvariant() : null;
                    switch (sub)
                    {
                        case "door": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.GiantDoor)); break;
                        case "frogs": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.MiniFrogSwarm)); break;
                        case "coffee": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.BerserkCoffeeMachine)); break;
                        case "boss": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.RenameBossNaN)); break;
                        case "gravity": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.AntiGravityFurniture)); break;
                        case "menu":
                            if (GameStateManager.Instance == null || GameStateManager.Instance.CurrentScreen != GameScreen.Playing)
                            {
                                Log(LocalizationDB.T("Терминал доступен во время игры.", "Open the terminal during gameplay.", "请在游戏过程中打开终端。"));
                                return;
                            }
                            SetConsoleOpen(false);
                            vc.SetMenuOpen(true);
                            Log(LocalizationDB.T("Открыт терминал «Вайбкод-промпт в прод» (1/2/3 или door/frogs/coffee/boss/gravity).", "Vibecode prompt terminal opened (1/2/3 or door/frogs/coffee/boss/gravity).", "氛围编程终端已打开（1/2/3 或 door/frogs/coffee/boss/gravity）。"));
                            break;
                        default:
                            Log("vibecode [menu|door|frogs|coffee|boss|gravity]");
                            return;
                    }
                    break;

                case "god":
                    if (!RequireCheats()) return;
                    bool god = !GodModeEnabled;
                    if (parts.Length > 1 && !TryReadSwitch(parts, out god)) return;
                    GodModeEnabled = god;
                    if (GodModeEnabled && PlayerFPSController.Instance != null)
                    {
                        PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                        PlayerFPSController.Instance.Stamina = PlayerFPSController.Instance.MaxStamina;
                    }
                    Log(GodModeEnabled
                        ? LocalizationDB.T("<color=#7CFF8B>god ВКЛ — режим бога (HP и стамина не падают).</color>", "<color=#7CFF8B>god ON — health and stamina do not decrease.</color>", "<color=#7CFF8B>god 开启 — 生命和耐力不会下降。</color>")
                        : LocalizationDB.T("<color=#FFD27D>god ВЫКЛ.</color>", "<color=#FFD27D>god OFF.</color>", "<color=#FFD27D>god 关闭。</color>"));
                    break;

                case "floor":
                    if (!RequireCheats()) return;
                    string floorArg = parts.Length == 2 ? parts[1] : null;
                    string sceneName = int.TryParse(floorArg, NumberStyles.None, CultureInfo.InvariantCulture, out int floorNum)
                        ? GameSaveSystem.SceneForFloor(floorNum) : null;
                    if (sceneName == null)
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>Использование: floor 1 | floor 2 | floor 3 | floor 4</color>", "<color=#FF9C8A>Usage: floor 1 | floor 2 | floor 3 | floor 4</color>", "<color=#FF9C8A>用法：floor 1 | floor 2 | floor 3 | floor 4</color>"));
                        return;
                    }
                    if (IsFloorChangePending || GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive)
                    {
                        Log(LocalizationDB.T("Дождись окончания перехода.", "Wait for the current transition to finish.", "请等待当前切换完成。"));
                        return;
                    }
                    if (!Application.CanStreamedLevelBeLoaded(sceneName))
                    {
                        Log(LocalizationDB.T($"<color=#FF9C8A>Сцена {sceneName} не найдена в сборке.</color>", $"<color=#FF9C8A>Scene {sceneName} not found in build.</color>", $"<color=#FF9C8A>构建中找不到场景 {sceneName}。</color>"));
                        return;
                    }
                    AsyncOperation load;
                    try
                    {
                        load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[DeveloperConsole] Cannot load {sceneName}: {ex.Message}");
                        load = null;
                    }
                    if (load == null)
                    {
                        Log(LocalizationDB.T("Не удалось загрузить этаж.", "Could not load the floor.", "楼层加载失败。"));
                        return;
                    }
                    IsFloorChangePending = true;
                    Log(LocalizationDB.T($"<color=#7CFF8B>Переход на Этаж {floorNum} ({sceneName})...</color>", $"<color=#7CFF8B>Going to Floor {floorNum} ({sceneName})...</color>", $"<color=#7CFF8B>正在前往第 {floorNum} 层（{sceneName}）...</color>"));
                    SetConsoleOpen(false);
                    StartCoroutine(EnterPlayingAfterLoad(load, sceneName));
                    break;

                case "money":
                case "give_money":
                    if (!RequireCheats()) return;
                    if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int amount))
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>Использование: money 5000</color>", "<color=#FF9C8A>Usage: money 5000</color>", "<color=#FF9C8A>用法：money 5000</color>"));
                        return;
                    }
                    if (GameStateManager.Instance != null)
                    {
                        GameStateManager.Instance.AddCash(amount, "DevConsole");
                        Log(LocalizationDB.T($"<color=#7CFF8B>Выдано ${amount}. Баланс: ${GameStateManager.Instance.Cash}</color>", $"<color=#7CFF8B>Granted ${amount}. Balance: ${GameStateManager.Instance.Cash}</color>", $"<color=#7CFF8B>已获得 ${amount}。余额：${GameStateManager.Instance.Cash}</color>"));
                    }
                    else
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>GameStateManager не найден в этой сцене.</color>", "<color=#FF9C8A>GameStateManager not found in this scene.</color>", "<color=#FF9C8A>此场景中找不到 GameStateManager。</color>"));
                    }
                    break;

                case "speed":
                    if (!RequireCheats()) return;
                    if (parts.Length != 2 || !TryReadFinite(parts[1], out float mult))
                    {
                        Log($"speed = {SpeedMultiplier:F2}");
                        return;
                    }
                    SpeedMultiplier = Mathf.Clamp(mult, 0.5f, 5.0f);
                    Log(LocalizationDB.T($"<color=#7CFF8B>Множитель скорости: {SpeedMultiplier:F2}x</color>", $"<color=#7CFF8B>Speed multiplier: {SpeedMultiplier:F2}x</color>", $"<color=#7CFF8B>速度倍率：{SpeedMultiplier:F2}x</color>"));
                    break;

                case "fov":
                    if (parts.Length != 2 || !TryReadFinite(parts[1], out float fovVal))
                    {
                        Log($"fov = {PlayerLookPreferences.ReadFov():F0}");
                        return;
                    }
                    fovVal = PlayerLookPreferences.StoreFov(fovVal);
                    if (PlayerFPSController.Instance != null)
                    {
                        PlayerFPSController.Instance.FieldOfView = fovVal;
                        if (PlayerFPSController.Instance.PlayerCamera != null)
                            PlayerFPSController.Instance.PlayerCamera.fieldOfView = fovVal;
                    }
                    Log(LocalizationDB.T($"<color=#7CFF8B>FOV установлен: {fovVal:F0}</color>", $"<color=#7CFF8B>FOV set to: {fovVal:F0}</color>", $"<color=#7CFF8B>视野已设为：{fovVal:F0}</color>"));
                    break;

                case "fps":
                    bool showFps = !ShowFpsCounter;
                    if (parts.Length > 1 && !TryReadSwitch(parts, out showFps)) return;
                    ShowFpsCounter = showFps;
                    if (_fpsBadgeGo != null) _fpsBadgeGo.SetActive(ShowFpsCounter);
                    Log(LocalizationDB.T($"Счётчик FPS: {(ShowFpsCounter ? "ВКЛ" : "ВЫКЛ")}", $"FPS counter: {(ShowFpsCounter ? "ON" : "OFF")}", $"帧率计数器：{(ShowFpsCounter ? "开" : "关")}"));
                    break;

                case "unlock_all":
                    if (!RequireCheats()) return;
                    if (GameStateManager.Instance != null)
                    {
                        var gsm = GameStateManager.Instance;
                        gsm.AddCash(50000, "DevConsole");
                        for (int i = 0; i < GameStateManager.WeaponCatalog.Length; i++)
                        {
                            gsm.TryBuyWeapon(i);
                        }
                        gsm.TryBuyKeycard();
                        Log(LocalizationDB.T("<color=#7CFF8B>Открыто всё оружие, пропуск СБ + выдано $50,000.</color>", "<color=#7CFF8B>All weapons and security pass unlocked; $50,000 granted.</color>", "<color=#7CFF8B>已解锁全部武器和安保通行证，获得 $50,000。</color>"));
                    }
                    break;

                case "pos":
                    if (PlayerFPSController.Instance != null)
                    {
                        Vector3 p = PlayerFPSController.Instance.transform.position;
                        Log(LocalizationDB.T($"Позиция: X={p.x:F2}, Y={p.y:F2}, Z={p.z:F2} (сцена: {SceneManager.GetActiveScene().name})", $"Position: X={p.x:F2}, Y={p.y:F2}, Z={p.z:F2} (scene: {SceneManager.GetActiveScene().name})", $"位置：X={p.x:F2}, Y={p.y:F2}, Z={p.z:F2}（场景：{SceneManager.GetActiveScene().name}）"));
                    }
                    break;

                case "tp":
                    if (!RequireCheats()) return;
                    if (parts.Length != 4 || !TryReadFinite(parts[1], out float tx) ||
                        !TryReadFinite(parts[2], out float ty) || !TryReadFinite(parts[3], out float tz))
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>Использование: tp <x> <y> <z></color>", "<color=#FF9C8A>Usage: tp <x> <y> <z></color>", "<color=#FF9C8A>用法：tp <x> <y> <z></color>"));
                        return;
                    }
                    if (PlayerFPSController.Instance != null)
                    {
                        var cc = PlayerFPSController.Instance.GetComponent<CharacterController>();
                        bool wasEnabled = cc != null && cc.enabled;
                        if (wasEnabled) cc.enabled = false;
                        PlayerFPSController.Instance.transform.position = new Vector3(tx, ty, tz);
                        if (wasEnabled) cc.enabled = true;
                        Log(LocalizationDB.T($"<color=#7CFF8B>Телепорт в ({tx:F1}, {ty:F1}, {tz:F1})</color>", $"<color=#7CFF8B>Teleported to ({tx:F1}, {ty:F1}, {tz:F1})</color>", $"<color=#7CFF8B>已传送至 ({tx:F1}, {ty:F1}, {tz:F1})</color>"));
                    }
                    break;

                default:
                    Log(LocalizationDB.T($"<color=#FF9C8A>Неизвестная команда: {cmd}. Введи help.</color>", $"<color=#FF9C8A>Unknown command: {cmd}. Enter help.</color>", $"<color=#FF9C8A>未知命令：{cmd}。请输入 help。</color>"));
                    break;
            }
            RefreshStatusPill();
        }

        private static bool TryReadFinite(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !float.IsNaN(value) && !float.IsInfinity(value);

        private bool TryReadSwitch(string[] parts, out bool value)
        {
            if (parts.Length == 2)
            {
                switch (parts[1].ToLowerInvariant())
                {
                    case "1": case "true": case "on": value = true; return true;
                    case "0": case "false": case "off": value = false; return true;
                }
            }
            value = false;
            string usage = parts[0] + " 1|0";
            Log(LocalizationDB.T("Использование: " + usage, "Usage: " + usage, "用法：" + usage));
            return false;
        }

        private static void DisableCheats()
        {
            SvCheatsEnabled = false;
            GodModeEnabled = false;
            NoclipEnabled = false;
            SpeedMultiplier = 1f;
        }

        private bool RequireCheats()
        {
            if (SvCheatsEnabled) return true;
            Log(LocalizationDB.T("<color=#FF9C8A>Читы выключены. Сначала введи: sv_cheats 1</color>", "<color=#FF9C8A>Cheats are off. First enter: sv_cheats 1</color>", "<color=#FF9C8A>作弊已关闭。请先输入：sv_cheats 1</color>"));
            return false;
        }

        private void AutocompleteInput()
        {
            if (_inputField == null) return;
            string cur = (_inputField.text ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(cur)) return;
            for (int i = 0; i < KnownCommands.Length; i++)
            {
                if (KnownCommands[i].StartsWith(cur, StringComparison.OrdinalIgnoreCase))
                {
                    _inputField.text = KnownCommands[i] + " ";
                    _inputField.MoveTextEnd(false);
                    return;
                }
            }
        }

        private void BrowseHistory(int dir)
        {
            if (_history.Count == 0 || _inputField == null) return;
            _historyCursor = Mathf.Clamp(_historyCursor + dir, 0, _history.Count);
            _inputField.text = _historyCursor < _history.Count ? _history[_historyCursor] : string.Empty;
            _inputField.MoveTextEnd(false);
        }

        private void Log(string msg)
        {
            _lines.Add(msg);
            if (_lines.Count > 120) _lines.RemoveAt(0);
            if (_logText != null) _logText.text = string.Join("\n", _lines);
            if (_scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                _scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private static string GetLocalizedSceneLabel()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            return sceneName switch
            {
                "MainMenu" => LocalizationDB.T("Главное меню", "Main Menu", "主菜单"),
                "Floor1_Entropic" => LocalizationDB.T("Этаж 1: Энтропик", "Floor 1: Entropic", "第1层：熵能"),
                "Floor2_HR" => LocalizationDB.T("Этаж 2: HR", "Floor 2: HR", "第2层：人事"),
                "Floor3_Fintech" => LocalizationDB.T("Этаж 3: Финтех", "Floor 3: Fintech", "第3层：金融科技"),
                "Floor4_Security" => LocalizationDB.T("Этаж 4: СБ", "Floor 4: Security", "第4层：安保"),
                _ => sceneName
            };
        }

        private void RefreshStatusPill()
        {
            if (_statusPill == null) return;
            string sceneLabel = GetLocalizedSceneLabel();
            string flags = $"CHEATS:{(SvCheatsEnabled ? "ON" : "OFF")}  |  NOCLIP:{(NoclipEnabled ? "ON" : "OFF")}  |  GOD:{(GodModeEnabled ? "ON" : "OFF")}  |  SCENE:{sceneLabel}";
            _statusPill.text = LocalizationDB.T(
                $"ЧИТЫ:{(SvCheatsEnabled ? "ВКЛ" : "ВЫКЛ")}  |  ПОЛЁТ:{(NoclipEnabled ? "ВКЛ" : "ВЫКЛ")}  |  БОГ:{(GodModeEnabled ? "ВКЛ" : "ВЫКЛ")}  |  СЦЕНА:{sceneLabel}",
                flags,
                $"作弊:{(SvCheatsEnabled ? "开" : "关")}  |  穿墙:{(NoclipEnabled ? "开" : "关")}  |  无敌:{(GodModeEnabled ? "开" : "关")}  |  场景:{sceneLabel}");
        }

        private void UpdateFpsBadge()
        {
            if (!ShowFpsCounter || _fpsBadgeText == null) return;
            _fpsAccum += Time.unscaledDeltaTime;
            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.35f)
            {
                int fps = _fpsAccum > 0.0001f ? Mathf.RoundToInt(_fpsFrames / _fpsAccum) : 0;
                _fpsBadgeText.text = $"FPS: {fps}";
                _fpsAccum = 0f;
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }
        }

        private void BuildUI()
        {
            Font font = LocalizationDB.GetMonoFont();
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Consolas", 16);

            var canvasGo = new GameObject("DevConsoleCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9990;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // FPS Badge (top-right, hidden by default)
            _fpsBadgeGo = new GameObject("FpsBadge");
            _fpsBadgeGo.transform.SetParent(canvasGo.transform, false);
            var fpsBg = _fpsBadgeGo.AddComponent<Image>();
            fpsBg.color = new Color(0.06f, 0.08f, 0.11f, 0.78f);
            var fpsRt = _fpsBadgeGo.GetComponent<RectTransform>();
            fpsRt.anchorMin = fpsRt.anchorMax = fpsRt.pivot = new Vector2(1f, 1f);
            fpsRt.anchoredPosition = new Vector2(-18f, -18f);
            fpsRt.sizeDelta = new Vector2(124f, 34f);

            var fpsTxtGo = new GameObject("FpsText");
            fpsTxtGo.transform.SetParent(_fpsBadgeGo.transform, false);
            _fpsBadgeText = fpsTxtGo.AddComponent<Text>();
            _fpsBadgeText.font = font;
            _fpsBadgeText.fontSize = 18;
            _fpsBadgeText.color = new Color(0.55f, 0.96f, 0.65f, 1f);
            _fpsBadgeText.alignment = TextAnchor.MiddleCenter;
            _fpsBadgeText.text = "FPS: 60";
            var fpsTxtRt = fpsTxtGo.GetComponent<RectTransform>();
            fpsTxtRt.anchorMin = Vector2.zero; fpsTxtRt.anchorMax = Vector2.one;
            fpsTxtRt.offsetMin = fpsTxtRt.offsetMax = Vector2.zero;
            _fpsBadgeGo.SetActive(false);

            // The console is modal even below the drop-down. Keep the underlying menu visible, not clickable.
            _pointerBlocker = new GameObject("ConsolePointerBlocker", typeof(RectTransform), typeof(Image));
            _pointerBlocker.transform.SetParent(canvasGo.transform, false);
            var blockerRt = (RectTransform)_pointerBlocker.transform;
            blockerRt.anchorMin = Vector2.zero; blockerRt.anchorMax = Vector2.one;
            blockerRt.offsetMin = blockerRt.offsetMax = Vector2.zero;
            _pointerBlocker.GetComponent<Image>().color = Color.clear;
            _pointerBlocker.SetActive(false);

            // Drop-down console root (top 48% of screen)
            _panelRoot = new GameObject("ConsolePanel");
            _panelRoot.transform.SetParent(canvasGo.transform, false);
            var bgImg = _panelRoot.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.07f, 0.10f, 0.93f);
            var panelRt = _panelRoot.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0.52f);
            panelRt.anchorMax = new Vector2(1f, 1f);
            panelRt.offsetMin = panelRt.offsetMax = Vector2.zero;

            // Bottom amber accent hairline
            var borderGo = new GameObject("BottomBorder");
            borderGo.transform.SetParent(_panelRoot.transform, false);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.color = new Color(0.91f, 0.72f, 0.36f, 0.95f);
            var borderRt = borderGo.GetComponent<RectTransform>();
            borderRt.anchorMin = new Vector2(0f, 0f);
            borderRt.anchorMax = new Vector2(1f, 0f);
            borderRt.pivot = new Vector2(0.5f, 0f);
            borderRt.sizeDelta = new Vector2(0f, 3f);

            // Header bar
            var hdrGo = new GameObject("Header");
            hdrGo.transform.SetParent(_panelRoot.transform, false);
            var hdrImg = hdrGo.AddComponent<Image>();
            hdrImg.color = new Color(0.09f, 0.11f, 0.15f, 0.98f);
            var hdrRt = hdrGo.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.sizeDelta = new Vector2(0f, 40f);

            var titleGo = new GameObject("Title");
            titleGo.transform.SetParent(hdrGo.transform, false);
            var titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = font;
            titleTxt.fontSize = 18;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.color = new Color(0.94f, 0.78f, 0.44f, 1f);
            titleTxt.alignment = TextAnchor.MiddleLeft;
            _titleText = titleTxt;
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0f); titleRt.anchorMax = new Vector2(0.55f, 1f);
            titleRt.offsetMin = new Vector2(18f, 0f); titleRt.offsetMax = Vector2.zero;

            var statusGo = new GameObject("StatusPill");
            statusGo.transform.SetParent(hdrGo.transform, false);
            _statusPill = statusGo.AddComponent<Text>();
            _statusPill.font = font;
            _statusPill.fontSize = 15;
            _statusPill.color = new Color(0.66f, 0.76f, 0.88f, 1f);
            _statusPill.alignment = TextAnchor.MiddleRight;
            var statusRt = statusGo.GetComponent<RectTransform>();
            statusRt.anchorMin = new Vector2(0.45f, 0f); statusRt.anchorMax = new Vector2(1f, 1f);
            statusRt.offsetMin = Vector2.zero; statusRt.offsetMax = new Vector2(-18f, 0f);

            // Scrollable log area
            var scrollGo = new GameObject("LogScroll");
            scrollGo.transform.SetParent(_panelRoot.transform, false);
            var scrollImg = scrollGo.AddComponent<Image>();
            scrollImg.color = new Color(0.04f, 0.05f, 0.07f, 0.65f);
            scrollGo.AddComponent<Mask>().showMaskGraphic = true;
            _scrollRect = scrollGo.AddComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(16f, 62f);
            scrollRt.offsetMax = new Vector2(-16f, -48f);

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 0f);
            contentRt.anchorMax = new Vector2(1f, 0f);
            contentRt.pivot = new Vector2(0f, 0f);
            contentRt.offsetMin = new Vector2(10f, 6f);
            contentRt.offsetMax = new Vector2(-10f, 6f);
            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _logText = contentGo.AddComponent<Text>();
            _logText.font = font;
            _logText.fontSize = 17;
            _logText.lineSpacing = 1.18f;
            _logText.supportRichText = true;
            _logText.color = new Color(0.86f, 0.90f, 0.95f, 1f);
            _logText.alignment = TextAnchor.LowerLeft;
            _scrollRect.content = contentRt;

            // Input bar
            var inputGo = new GameObject("CommandInput");
            inputGo.transform.SetParent(_panelRoot.transform, false);
            var inputBg = inputGo.AddComponent<Image>();
            inputBg.color = new Color(0.11f, 0.13f, 0.18f, 0.98f);
            var inputRt = inputGo.GetComponent<RectTransform>();
            inputRt.anchorMin = new Vector2(0f, 0f);
            inputRt.anchorMax = new Vector2(1f, 0f);
            inputRt.pivot = new Vector2(0.5f, 0f);
            inputRt.anchoredPosition = new Vector2(0f, 12f);
            inputRt.sizeDelta = new Vector2(-32f, 42f);

            var phGo = new GameObject("Placeholder");
            phGo.transform.SetParent(inputGo.transform, false);
            var phTxt = phGo.AddComponent<Text>();
            phTxt.font = font;
            phTxt.fontSize = 18;
            phTxt.fontStyle = FontStyle.Italic;
            phTxt.color = new Color(0.50f, 0.56f, 0.65f, 0.85f);
            phTxt.alignment = TextAnchor.MiddleLeft;
            _placeholderText = phTxt;
            var phRt = phGo.GetComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(14f, 0f); phRt.offsetMax = new Vector2(-14f, 0f);

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(inputGo.transform, false);
            var inTxt = txtGo.AddComponent<Text>();
            inTxt.font = font;
            inTxt.fontSize = 18;
            inTxt.color = Color.white;
            inTxt.supportRichText = false;
            inTxt.alignment = TextAnchor.MiddleLeft;
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(14f, 0f); txtRt.offsetMax = new Vector2(-14f, 0f);

            _inputField = inputGo.AddComponent<InputField>();
            _inputField.textComponent = inTxt;
            _inputField.characterLimit = 256;
            _inputField.placeholder = phTxt;
            _inputField.navigation = new Navigation { mode = Navigation.Mode.None };
            _inputField.onValidateInput = (text, index, added) => InputTransitionFrame == Time.frameCount
                && (added == '`' || added == '~' || added == 'ё' || added == 'Ё') ? '\0' : added;
            _inputField.caretColor = new Color(0.95f, 0.78f, 0.42f, 1f);
            _inputField.onSubmit.AddListener(OnSubmitCommand);

            _panelRoot.SetActive(false);
        }

    }
}
