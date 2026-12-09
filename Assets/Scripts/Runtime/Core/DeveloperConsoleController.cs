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
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Source-style drop-down Developer Console (~ / Ё), strictly gated by the Settings toggle
    /// (off by default for players, persisted in PlayerPrefs).
    /// Supports sv_cheats 1, noclip (3D fly-through), floor 1..4 instant teleport, god, money, speed, fov, fps, unlock_all, tp, pos, clear, help.
    /// </summary>
    public sealed class DeveloperConsoleController : MonoBehaviour
    {
        public const string PrefKeyEnabled = "htvc_dev_console_enabled";

        public static DeveloperConsoleController Instance { get; private set; }
        public static bool IsOpen { get; private set; }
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
                if (!value && Instance != null && IsOpen)
                {
                    Instance.SetConsoleOpen(false);
                }
            }
        }

        private static readonly string[] KnownCommands =
        {
            "help", "sv_cheats", "noclip", "floor", "god", "money",
            "speed", "fov", "fps", "unlock_all", "tp", "pos", "clear"
        };

        private Canvas _canvas;
        private GameObject _panelRoot;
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
        private bool _pendingStartPlayingOnLoad;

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
            if (!_pendingStartPlayingOnLoad) return;
            _pendingStartPlayingOnLoad = false;
            StartCoroutine(EnterPlayingAfterLoad());
        }

        private System.Collections.IEnumerator EnterPlayingAfterLoad()
        {
            yield return null;
            yield return null;
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentScreen != GameScreen.Playing)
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

            if (WasBackquotePressedThisFrame())
            {
                if (IsConsoleEnabledInSettings)
                {
                    SetConsoleOpen(!IsOpen);
                }
                return;
            }

            if (!IsOpen) return;

            if (_focusNextFrame && _inputField != null)
            {
                _focusNextFrame = false;
                _inputField.ActivateInputField();
                _inputField.MoveTextEnd(false);
            }

            if (WasEscapePressedThisFrame())
            {
                SetConsoleOpen(false);
                return;
            }

            if (WasTabPressedThisFrame())
            {
                AutocompleteInput();
            }
            else if (WasUpPressedThisFrame())
            {
                BrowseHistory(-1);
            }
            else if (WasDownPressedThisFrame())
            {
                BrowseHistory(+1);
            }
        }

        public void SetConsoleOpen(bool open)
        {
            if (open && !IsConsoleEnabledInSettings) return;
            if (IsOpen == open) return;

            IsOpen = open;
            if (_panelRoot != null) _panelRoot.SetActive(open);

            if (open)
            {
                _prevLockMode = Cursor.lockState;
                _prevCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RefreshStatusPill();
                if (_inputField != null)
                {
                    _inputField.text = string.Empty;
                    _focusNextFrame = true;
                }
            }
            else
            {
                if (_inputField != null) _inputField.DeactivateInputField();
                var gsm = GameStateManager.Instance;
                bool shouldLock = gsm != null && gsm.CurrentScreen == GameScreen.Playing;
                Cursor.lockState = shouldLock ? CursorLockMode.Locked : _prevLockMode;
                Cursor.visible = shouldLock ? false : _prevCursorVisible;
            }
        }

        private void OnSubmitCommand(string raw)
        {
            if (!IsOpen) return;
            string cmd = (raw ?? string.Empty).Trim();
            if (_inputField != null)
            {
                _inputField.text = string.Empty;
                _focusNextFrame = true;
            }
            if (string.IsNullOrEmpty(cmd)) return;

            _history.Add(cmd);
            _historyCursor = _history.Count;
            Log($"> <color=#FFFFFF>{cmd}</color>");
            ExecuteCommand(cmd);
            RefreshStatusPill();
        }

        public void ExecuteCommand(string raw)
        {
            string[] parts = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;

            string cmd = parts[0].ToLowerInvariant();
            switch (cmd)
            {
                case "help":
                    Log(LocalizationDB.T("<color=#E8B85C>Доступные команды:</color>", "<color=#E8B85C>Available commands:</color>", "<color=#E8B85C>可用命令：</color>"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>sv_cheats 1|0</color> — включить/выключить читы", "  <color=#8EE8FF>sv_cheats 1|0</color> — enable/disable cheats", "  <color=#8EE8FF>sv_cheats 1|0</color> — 启用/禁用作弊"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>noclip</color> — полёт сквозь стены (WASD + Space вверх + Ctrl/C вниз + Shift быстро)", "  <color=#8EE8FF>noclip</color> — fly through walls (WASD, Space up, Ctrl/C down, Shift faster)", "  <color=#8EE8FF>noclip</color> — 穿墙飞行（WASD 移动，Space 上升，Ctrl/C 下降，Shift 加速）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>floor 1|2|3|4</color> — мгновенный переход на Этаж 1 (Энтропик), 2 (HR), 3 (Финтех), 4 (СБ)", "  <color=#8EE8FF>floor 1|2|3|4</color> — instantly go to Floor 1 (Entropic), 2 (HR), 3 (Fintech), 4 (Security)", "  <color=#8EE8FF>floor 1|2|3|4</color> — 立即前往第1层（熵能）、第2层（人事）、第3层（金融科技）、第4层（安保）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>god</color> — режим бога (бессмертие + бесконечная стамина)", "  <color=#8EE8FF>god</color> — god mode (invincibility + unlimited stamina)", "  <color=#8EE8FF>god</color> — 无敌模式（无敌及无限体力）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>money amount</color> — выдать доллары (например: money 5000)", "  <color=#8EE8FF>money amount</color> — grant dollars (e.g. money 5000)", "  <color=#8EE8FF>money amount</color> — 获得美元（例如 money 5000）"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>speed 0.5..5</color> — множитель скорости ходьбы/полёта", "  <color=#8EE8FF>speed 0.5..5</color> — walking/flight speed multiplier", "  <color=#8EE8FF>speed 0.5..5</color> — 行走/飞行速度倍率"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>fov 60..110</color> — угол обзора камеры", "  <color=#8EE8FF>fov 60..110</color> — camera field of view", "  <color=#8EE8FF>fov 60..110</color> — 摄像机视野角度"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>fps 1|0</color> — счётчик FPS в углу экрана", "  <color=#8EE8FF>fps 1|0</color> — toggle FPS counter", "  <color=#8EE8FF>fps 1|0</color> — 显示/隐藏帧率计数器"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>unlock_all</color> — открыть всё оружие, моды и скины", "  <color=#8EE8FF>unlock_all</color> — unlock all weapons, mods and skins", "  <color=#8EE8FF>unlock_all</color> — 解锁所有武器、改装和皮肤"));
                    Log(LocalizationDB.T("  <color=#8EE8FF>tp x y z / pos</color> — телепорт / текущие координаты", "  <color=#8EE8FF>tp x y z / pos</color> — teleport / current coordinates", "  <color=#8EE8FF>tp x y z / pos</color> — 传送 / 当前位置"));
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
                    bool on = parts[1] == "1" || parts[1].Equals("true", StringComparison.OrdinalIgnoreCase) || parts[1].Equals("on", StringComparison.OrdinalIgnoreCase);
                    SvCheatsEnabled = on;
                    if (!on)
                    {
                        GodModeEnabled = false;
                        NoclipEnabled = false;
                        SpeedMultiplier = 1f;
                    }
                    Log(on
                        ? LocalizationDB.T("<color=#7CFF8B>sv_cheats 1 — ЧИТЫ ВКЛЮЧЕНЫ. Теперь работают noclip, floor 1..4, god, money.</color>", "<color=#7CFF8B>sv_cheats 1 — CHEATS ON. noclip, floor 1..4, god, money enabled.</color>", "<color=#7CFF8B>sv_cheats 1 — 作弊已开启。noclip、floor 1..4、god、money 可用。</color>")
                        : LocalizationDB.T("<color=#FF9C8A>sv_cheats 0 — читы выключены (god/noclip сброшены).</color>", "<color=#FF9C8A>sv_cheats 0 — cheats off (god/noclip reset).</color>", "<color=#FF9C8A>sv_cheats 0 — 作弊已关闭（god/noclip 已重置）。</color>"));
                    break;

                case "noclip":
                    if (!RequireCheats()) return;
                    NoclipEnabled = !NoclipEnabled;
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
                    string sub = parts.Length > 1 ? parts[1].ToLowerInvariant() : "menu";
                    switch (sub)
                    {
                        case "door": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.GiantDoor)); break;
                        case "frogs": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.MiniFrogSwarm)); break;
                        case "coffee": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.BerserkCoffeeMachine)); break;
                        case "boss": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.RenameBossNaN)); break;
                        case "gravity": Log(vc.TriggerHallucination(HowToVibeCoder.Floor2.VibeHallucinationKind.AntiGravityFurniture)); break;
                        default: vc.SetMenuOpen(true); Log(LocalizationDB.T("Открыт терминал «Вайбкод-промпт в прод» (1/2/3 или door/frogs/coffee/boss/gravity).", "Vibecode prompt terminal opened (1/2/3 or door/frogs/coffee/boss/gravity).", "氛围编程终端已打开（1/2/3 或 door/frogs/coffee/boss/gravity）。")); break;
                    }
                    break;

                case "god":
                    if (!RequireCheats()) return;
                    GodModeEnabled = !GodModeEnabled;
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
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int floorNum) || floorNum < 1 || floorNum > 4)
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>Использование: floor 1 | floor 2 | floor 3 | floor 4</color>", "<color=#FF9C8A>Usage: floor 1 | floor 2 | floor 3 | floor 4</color>", "<color=#FF9C8A>用法：floor 1 | floor 2 | floor 3 | floor 4</color>"));
                        return;
                    }
                    string sceneName = floorNum switch
                    {
                        1 => "Floor1_Entropic",
                        2 => "Floor2_HR",
                        3 => "Floor3_Fintech",
                        4 => "Floor4_Security",
                        _ => "Floor1_Entropic"
                    };
                    if (!Application.CanStreamedLevelBeLoaded(sceneName))
                    {
                        Log(LocalizationDB.T($"<color=#FF9C8A>Сцена {sceneName} не найдена в сборке.</color>", $"<color=#FF9C8A>Scene {sceneName} not found in build.</color>", $"<color=#FF9C8A>构建中找不到场景 {sceneName}。</color>"));
                        return;
                    }
                    Log(LocalizationDB.T($"<color=#7CFF8B>Переход на Этаж {floorNum} ({sceneName})...</color>", $"<color=#7CFF8B>Going to Floor {floorNum} ({sceneName})...</color>", $"<color=#7CFF8B>正在前往第 {floorNum} 层（{sceneName}）...</color>"));
                    SetConsoleOpen(false);
                    _pendingStartPlayingOnLoad = true;
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(sceneName);
                    break;

                case "money":
                case "give_money":
                    if (!RequireCheats()) return;
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int amount))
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
                    if (parts.Length < 2 || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float mult))
                    {
                        Log($"speed = {SpeedMultiplier:F2}");
                        return;
                    }
                    SpeedMultiplier = Mathf.Clamp(mult, 0.5f, 5.0f);
                    Log(LocalizationDB.T($"<color=#7CFF8B>Множитель скорости: {SpeedMultiplier:F2}x</color>", $"<color=#7CFF8B>Speed multiplier: {SpeedMultiplier:F2}x</color>", $"<color=#7CFF8B>速度倍率：{SpeedMultiplier:F2}x</color>"));
                    break;

                case "fov":
                    if (parts.Length < 2 || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float fovVal))
                    {
                        Log($"fov = {PlayerLookPreferences.ReadFov():F0}");
                        return;
                    }
                    fovVal = Mathf.Clamp(fovVal, 60f, 110f);
                    PlayerLookPreferences.StoreFov(fovVal);
                    if (PlayerFPSController.Instance != null)
                    {
                        PlayerFPSController.Instance.FieldOfView = fovVal;
                        if (PlayerFPSController.Instance.PlayerCamera != null)
                            PlayerFPSController.Instance.PlayerCamera.fieldOfView = fovVal;
                    }
                    Log(LocalizationDB.T($"<color=#7CFF8B>FOV установлен: {fovVal:F0}</color>", $"<color=#7CFF8B>FOV set to: {fovVal:F0}</color>", $"<color=#7CFF8B>视野已设为：{fovVal:F0}</color>"));
                    break;

                case "fps":
                    if (parts.Length < 2) ShowFpsCounter = !ShowFpsCounter;
                    else ShowFpsCounter = parts[1] == "1" || parts[1].Equals("true", StringComparison.OrdinalIgnoreCase);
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
                    if (parts.Length < 4 ||
                        !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float tx) ||
                        !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float ty) ||
                        !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float tz))
                    {
                        Log(LocalizationDB.T("<color=#FF9C8A>Использование: tp <x> <y> <z></color>", "<color=#FF9C8A>Usage: tp <x> <y> <z></color>", "<color=#FF9C8A>用法：tp <x> <y> <z></color>"));
                        return;
                    }
                    if (PlayerFPSController.Instance != null)
                    {
                        var cc = PlayerFPSController.Instance.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        PlayerFPSController.Instance.transform.position = new Vector3(tx, ty, tz);
                        if (cc != null) cc.enabled = true;
                        Log(LocalizationDB.T($"<color=#7CFF8B>Телепорт в ({tx:F1}, {ty:F1}, {tz:F1})</color>", $"<color=#7CFF8B>Teleported to ({tx:F1}, {ty:F1}, {tz:F1})</color>", $"<color=#7CFF8B>已传送至 ({tx:F1}, {ty:F1}, {tz:F1})</color>"));
                    }
                    break;

                default:
                    Log(LocalizationDB.T($"<color=#FF9C8A>Неизвестная команда: {cmd}. Введи help.</color>", $"<color=#FF9C8A>Unknown command: {cmd}. Enter help.</color>", $"<color=#FF9C8A>未知命令：{cmd}。请输入 help。</color>"));
                    break;
            }
            RefreshStatusPill();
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
            _inputField.placeholder = phTxt;
            _inputField.caretColor = new Color(0.95f, 0.78f, 0.42f, 1f);
            _inputField.onSubmit.AddListener(OnSubmitCommand);

            _panelRoot.SetActive(false);
        }

        private static bool WasBackquotePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.backquoteKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.BackQuote);
#endif
        }

        private static bool WasEscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static bool WasTabPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        private static bool WasUpPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.upArrowKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.UpArrow);
#endif
        }

        private static bool WasDownPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.downArrowKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.DownArrow);
#endif
        }
    }
}
