using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HowToVibeCoder.Floor2
{
    public enum VibeHallucinationKind
    {
        GiantDoor = 0,
        MiniFrogSwarm = 1,
        BerserkCoffeeMachine = 2,
        RenameBossNaN = 3,
        AntiGravityFurniture = 4
    }

    /// <summary>
    /// Killer Feature #1: "Вайбкод-промпт в прод" (Floor 2 corporate AI assistant prototype).
    /// Use the meeting-room laptop to open the corporate AI prompt card ("Нулевой Промпт")
    /// and pick 1 of 3 short prompts ("Почини" / "Удали баг" / "Оптимизируй").
    /// Triggers 5 hilarious 3D hallucinations directly on existing Floor 2 geometry ($0 budget):
    /// 1. GiantDoor — scales nearest door portal 2.6x with floating "FIXED_DOOR_v99" badge.
    /// 2. MiniFrogSwarm — spawns 4 mini BugFrogNPCs (2x cash) tagged "hotfix_final_v3".
    /// 3. BerserkCoffeeMachine — rattles coffee machine & shoots 6 hot latte cups at nearby targets.
    /// 4. RenameBossNaN — renames Max to "NaN / undefined" & shaves 15% HP with floating 404 tag.
    /// 5. AntiGravityFurniture — floats nearby chairs/sofas for 7s ("гравитация признана legacy").
    /// </summary>
    public sealed class VibeCodePromptSystem : MonoBehaviour
    {
        public static VibeCodePromptSystem Instance { get; private set; }

        private const float CooldownSeconds = 4.5f;
        private const float PulseDuration = .38f;
        private const float HallucinationChance = 0.65f; // High fun rate in Floor 2 prototype

        // Indie cardstock palette (matches GameUIManager.cs)
        private static readonly Color32 ScrimColor  = new Color32(18, 15, 13, 108);
        private static readonly Color32 IndieInk    = new Color32(20, 17, 15, 255);
        private static readonly Color32 IndieMuted  = new Color32(82, 70, 58, 255);
        private static readonly Color32 IndieCream  = new Color32(250, 243, 224, 255);
        private static readonly Color32 IndieAmber  = new Color32(255, 174, 26, 255);
        private static readonly Color32 IndieDanger = new Color32(162, 42, 34, 255);

        private readonly Dictionary<string, Sprite> _indieSprites = new Dictionary<string, Sprite>();
        private Font _heavyFont;
        private Font _boldFont;
        private Font _bodyFont;

        private Canvas _canvas;
        private Floor2InteractableStation _station;
        private CanvasGroup _glitch;
        private float _pulseAge;
        private GameObject _menuRoot;
        private GameObject _hudChipRoot;
        private Text _headerTitle;
        private Text _targetLabel;
        private Text _statusLabel;
        private Text _hudChipText;
        private Text _execHintLabel;
        private Text _closeHintLabel;
        private readonly Text[] _promptBtnLabels = new Text[3];
        private string _lastLang;
        private int _lastChipCooldownDeci = -2;

        private bool _menuOpen;
        private float _cooldown;
        private int _hallucinationCounter;

        // Active timed 3D effects
        private sealed class CoffeeBarrageState
        {
            public Transform Machine;
            public Vector3 OrigPos;
            public float Remaining;
            public float ShotTimer;
            public int ShotsLeft;
        }

        private sealed class FloatingPropState
        {
            public Transform Target;
            public Vector3 OrigPos;
            public Quaternion OrigRot;
            public float Elapsed;
            public float Duration;
        }

        private readonly List<CoffeeBarrageState> _activeCoffee = new();
        private readonly List<FloatingPropState> _activeFloaters = new();
        private readonly Dictionary<Transform, Vector3> _origDoorScales = new();
        // A prompt can affect four props at once. The laptop has its own focus cue.
        private readonly TargetScan[] _resultScans = new TargetScan[4];
        private TargetScan _terminalScan;
        private bool _terminalFocused;

        public bool IsMenuOpen => _menuOpen;
        public static bool IsModalOpen => Instance != null && (Instance.IsMenuOpen ||
            (Instance._station != null && ClosedFrame == Time.frameCount));
        public static int ClosedFrame { get; private set; } = -1;
        public int HallucinationsTriggered => _hallucinationCounter;

        private void Awake()
        {
            TryGetComponent(out _station);
        }

        // While the laptop is idle, Q belongs to the weapon system.
        private void OnEnable() { if (!_station) Instance = this; }
        private void LateUpdate()
        {
            if (_station && !_menuOpen && Instance == this) Instance = null;
            bool playing = GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing;
            bool focused = playing && !_menuOpen && !DeveloperConsoleController.IsOpen && _station &&
                PlayerFPSController.Instance && ReferenceEquals(PlayerFPSController.Instance.CurrentInteractable, _station);
            if (focused && !_terminalFocused && _station.PromptSurface)
                StartScan(ref _terminalScan, _station.PromptSurface);
            else if (!focused && _terminalFocused)
                _terminalScan?.Hide();
            _terminalFocused = focused;
            float dt = Time.deltaTime;
            _terminalScan?.Tick(dt, playing, repeat: focused);
            foreach (var scan in _resultScans) scan?.Tick(dt, playing);
        }

        private void OnDisable()
        {
            if (_menuOpen) SetMenuOpen(false);
            if (_hudChipRoot != null) _hudChipRoot.SetActive(false);
            if (_glitch) _glitch.gameObject.SetActive(false);
            _terminalFocused = false;
            _terminalScan?.Hide();
            foreach (var scan in _resultScans) scan?.Hide();
            if (Instance == this) Instance = null;
            foreach (var state in _activeCoffee)
                if (state.Machine != null) state.Machine.position = state.OrigPos;
            foreach (var state in _activeFloaters)
                if (state.Target != null) state.Target.SetPositionAndRotation(state.OrigPos, state.OrigRot);
            foreach (var door in _origDoorScales)
                if (door.Key != null) door.Key.localScale = door.Value;
            _activeCoffee.Clear();
            _activeFloaters.Clear();
            _origDoorScales.Clear();
        }

        private void OnDestroy()
        {
            // Only the Sprite.Create wrappers belong to this UI, not the shared textures.
            foreach (var sprite in _indieSprites.Values)
            {
                if (Application.isPlaying) Destroy(sprite);
                else DestroyImmediate(sprite);
            }
        }

        private void Start()
        {
            if (!_station) BuildUi();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldown > 0f) _cooldown = Mathf.Max(0f, _cooldown - dt);

            TickCoffeeBarrages(dt);
            TickFloatingProps(dt);

            var gsm = GameStateManager.Instance;
            bool playing = gsm != null && gsm.CurrentScreen == GameScreen.Playing;
            if (_glitch && _glitch.gameObject.activeSelf)
            {
                _pulseAge += Time.unscaledDeltaTime;
                if (!playing || _menuOpen || _pulseAge >= PulseDuration) _glitch.gameObject.SetActive(false);
                else DrawExecutionPulse();
            }

            if (_hudChipRoot != null)
            {
                bool showChip = !_station && playing && !_menuOpen;
                if (_hudChipRoot.activeSelf != showChip)
                    _hudChipRoot.SetActive(showChip);

                string curLang = LocalizationDB.CurrentLanguage;
                int cdDeci = _cooldown > 0.05f ? Mathf.CeilToInt(_cooldown * 10f) : 0;
                if (curLang != _lastLang)
                {
                    RefreshLocalization();
                    _lastChipCooldownDeci = -2;
                }
                if (cdDeci != _lastChipCooldownDeci && _hudChipText != null)
                {
                    _lastChipCooldownDeci = cdDeci;
                    _hudChipText.font = GetHeavyFont();
                    _hudChipText.text = cdDeci > 0
                        ? string.Format(LocalizationDB.T("ИИ-промпт (кэш {0:0.0}с)", "AI Prompt (cache {0:0.0}s)", "AI提示词（冷却 {0:0.0}秒）"), cdDeci / 10f)
                        : LocalizationDB.T("Вайбкод-промпт в прод", "VibeCode Prompt to Prod", "一键AI提示词上生产");
                }
            }

            if (!playing)
            {
                if (_menuOpen) SetMenuOpen(false);
                return;
            }

            if (DeveloperConsoleController.IsOpen) return;

            if ((!_station || _menuOpen) && GameInput.GetKeyDown(KeyCode.Q))
            {
                SetMenuOpen(!_menuOpen);
                return;
            }

            if (!_menuOpen) return;

            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                SetMenuOpen(false);
                return;
            }

            if (GameInput.GetKeyDown(KeyCode.Alpha1) || GameInput.GetKeyDown(KeyCode.Keypad1))
                ExecutePrompt(0);
            else if (GameInput.GetKeyDown(KeyCode.Alpha2) || GameInput.GetKeyDown(KeyCode.Keypad2))
                ExecutePrompt(1);
            else if (GameInput.GetKeyDown(KeyCode.Alpha3) || GameInput.GetKeyDown(KeyCode.Keypad3))
                ExecutePrompt(2);
        }

        public void SetMenuOpen(bool open)
        {
            if (open && !isActiveAndEnabled) return;
            if (open && _menuRoot == null) BuildUi();
            bool wasOpen = _menuOpen;
            _menuOpen = open;
            if (!open && wasOpen)
            {
                ClosedFrame = Time.frameCount;
                var events = EventSystem.current;
                var selected = events != null ? events.currentSelectedGameObject : null;
                if (selected != null && _menuRoot != null && selected.transform.IsChildOf(_menuRoot.transform))
                    events.SetSelectedGameObject(null);
            }
            if (_menuRoot != null) _menuRoot.SetActive(open);
            var gsm = GameStateManager.Instance;
            bool playing = gsm != null && gsm.CurrentScreen == GameScreen.Playing;
            if (_hudChipRoot != null) _hudChipRoot.SetActive(!_station && isActiveAndEnabled && playing && !open);

            if (open)
            {
                Instance = this;
                RefreshLocalization();
                UpdateTargetReadout();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (playing && !DeveloperConsoleController.IsOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void ExecutePrompt(int promptIndex)
        {
            if (_cooldown > 0.05f)
            {
                if (_statusLabel != null)
                    _statusLabel.text = string.Format(LocalizationDB.T("Повтори через {0:0.0} с", "Retry in {0:0.0}s", "{0:0.0} 秒后可重试"), _cooldown);
                return;
            }

            _cooldown = CooldownSeconds;
            SetMenuOpen(false);

            // Decide hallucination based on context + prompt choice
            VibeHallucinationKind kind = PickHallucinationForContext(promptIndex);

            // Guarantee hallucination in prototype most of the time (or clean bonus cash otherwise)
            if (UnityEngine.Random.value <= HallucinationChance || _hallucinationCounter < 3)
            {
                TriggerHallucination(kind);
            }
            else
            {
                PlayExecutionFeedback();
                int bonus = 75;
                GameStateManager.Instance?.AddCash(bonus, LocalizationDB.T("ИИ-фикс без регрессий", "Clean AI hotfix", "AI 修复无回归"));
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T("ИИ: патч применён без регрессий. Премия: $75.",
                                     "AI: patch applied without regressions. $75 bonus.", "AI：补丁已生效，未引入新问题。奖金：75 美元。"), 4.2f);
                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.55f);
            }
        }

        public string TriggerHallucination(VibeHallucinationKind kind)
        {
            PlayExecutionFeedback();
            _hallucinationCounter++;
            switch (kind)
            {
                case VibeHallucinationKind.GiantDoor:
                    return TriggerGiantDoor();
                case VibeHallucinationKind.MiniFrogSwarm:
                    return TriggerMiniFrogSwarm();
                case VibeHallucinationKind.BerserkCoffeeMachine:
                    return TriggerBerserkCoffee();
                case VibeHallucinationKind.RenameBossNaN:
                    return TriggerRenameBossNaN();
                default:
                    return TriggerAntiGravityFurniture();
            }
        }

        private void PlayExecutionFeedback()
        {
            if (_station)
            {
                _station.PlayPromptJitter();
                if (_station.PromptSurface) StartScan(ref _terminalScan, _station.PromptSurface);
            }
            if (!_glitch)
            {
                if (!_canvas) BuildUi();
                var root = new GameObject("Prompt scanlines", typeof(RectTransform), typeof(CanvasGroup));
                root.transform.SetParent(_canvas.transform, false);
                _glitch = root.GetComponent<CanvasGroup>();
                _glitch.blocksRaycasts = _glitch.interactable = false;
                // Split scanlines bracket the reticle without covering the crosshair or the result banner.
                for (int i = 0; i < 4; i++)
                {
                    bool left = i < 2;
                    bool cyan = i % 2 == 0;
                    var line = new GameObject(cyan ? "Cyan scanline" : "Magenta scanline", typeof(Image)).GetComponent<Image>();
                    line.transform.SetParent(root.transform, false);
                    line.raycastTarget = false;
                    line.color = cyan ? new Color32(18, 242, 255, 255) : new Color32(255, 42, 168, 255);
                    line.rectTransform.sizeDelta = new Vector2(cyan ? 76f : 48f, cyan ? 5f : 3f);
                    line.rectTransform.anchoredPosition = new Vector2((left ? -1f : 1f) * (cyan ? 94f : 75f),
                        (left ? 16f : -16f) + (cyan ? 4f : -4f));
                }
            }
            _pulseAge = 0f;
            _glitch.gameObject.SetActive(true);
            DrawExecutionPulse();
        }

        private void DrawExecutionPulse()
        {
            float t = _pulseAge / PulseDuration;
            float decay = (1f - t) * (1f - t);
            // One sharp kick, a smaller reverse kick, then settle and fade.
            float kick = decay * Mathf.Cos(t * Mathf.PI * 3f);
            _glitch.alpha = (1f - t) * (t > .22f && t < .32f ? .22f : 1f);
            _glitch.transform.localScale = new Vector3(1f + .38f * kick, 1f - .22f * kick, 1f);
            _glitch.transform.localRotation = Quaternion.Euler(0f, 0f, -7f * kick);
        }

        private void StartScan(ref TargetScan scan, Transform target)
        {
            scan ??= new TargetScan(transform);
            scan.Begin(target);
        }

        private sealed class TargetScan
        {
            private const float Duration = .85f;
            private readonly List<Renderer> _surfaces = new();
            private readonly LineRenderer _line;
            private float _age;

            public TargetScan(Transform owner)
            {
                _line = new GameObject("Prompt target scan").AddComponent<LineRenderer>();
                _line.transform.SetParent(owner, false);
                _line.useWorldSpace = true;
                _line.loop = true;
                _line.positionCount = 6;
                _line.sharedMaterial = AttackWindupCue.Material;
                _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _line.receiveShadows = false;
            }

            public void Begin(Transform target)
            {
                target.GetComponentsInChildren(false, _surfaces);
                _surfaces.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponent<TextMesh>());
                _line.gameObject.layer = target.gameObject.layer;
                _age = 0f;
                _line.enabled = _surfaces.Count > 0;
            }

            public void Hide()
            {
                if (_line) _line.enabled = false;
                _surfaces.Clear();
            }

            public void Tick(float dt, bool playing, bool repeat = false)
            {
                if (_surfaces.Count == 0) return;
                _age += dt;
                // Leave the authored laptop unobstructed between focus sweeps.
                if (repeat) _age = Mathf.Repeat(_age, Duration + 1.2f);
                if (playing && repeat && _age >= Duration) { _line.enabled = false; return; }
                if (!playing || _age >= Duration) { Hide(); return; }
                _line.enabled = true;
                Bounds bounds = default;
                bool found = false;
                foreach (var surface in _surfaces)
                {
                    if (!surface || !surface.enabled || !surface.gameObject.activeInHierarchy) continue;
                    if (found) bounds.Encapsulate(surface.bounds);
                    else { bounds = surface.bounds; found = true; }
                }
                if (!found) { Hide(); return; }

                float t = _age / Duration;
                float width = Mathf.Clamp(bounds.size.y * .022f, .008f, .055f);
                bounds.Expand(width * 2f);
                var lo = bounds.min;
                var hi = bounds.max;
                float y = Mathf.Lerp(lo.y, hi.y, .08f + .84f * t);
                // One broken row slips ahead, snaps back, then the whole sweep fades.
                float slip = t > .32f && t < .48f ? width * 2.5f : 0f;
                float mid = bounds.center.x;
                _line.SetPosition(0, new Vector3(lo.x, y, lo.z));
                _line.SetPosition(1, new Vector3(mid, y, lo.z));
                _line.SetPosition(2, new Vector3(mid + width, y + slip, lo.z));
                _line.SetPosition(3, new Vector3(hi.x, y + slip, lo.z));
                _line.SetPosition(4, new Vector3(hi.x, y + slip, hi.z));
                _line.SetPosition(5, new Vector3(lo.x, y, hi.z));
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, 1f, t));
                _line.startWidth = _line.endWidth = width;
                _line.startColor = new Color(.07f, .95f, 1f, alpha);
                _line.endColor = new Color(1f, .16f, .66f, .8f * alpha);
            }
        }

        private VibeHallucinationKind PickHallucinationForContext(int promptIndex)
        {
            Transform cam = GetCameraTransform();

            // Check crosshair raycast first
            if (!_station && cam != null && Physics.Raycast(cam.position, cam.forward, out var hit, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                string nm = hit.collider.name.ToLowerInvariant();
                if (nm.Contains("door") || nm.Contains("portal") || nm.Contains("gate"))
                    return VibeHallucinationKind.GiantDoor;
                if (nm.Contains("coffee") || nm.Contains("microwave") || nm.Contains("matcha"))
                    return VibeHallucinationKind.BerserkCoffeeMachine;
                if (nm.Contains("frog") || nm.Contains("jaba"))
                    return VibeHallucinationKind.MiniFrogSwarm;
                if (nm.Contains("boss") || nm.Contains("director") || nm.Contains("max"))
                    return VibeHallucinationKind.RenameBossNaN;
                if (nm.Contains("sofa") || nm.Contains("chair") || nm.Contains("table") || nm.Contains("desk"))
                    return VibeHallucinationKind.AntiGravityFurniture;
            }

            // Otherwise map cleanly by prompt button + cycle so every prompt feels distinct
            return promptIndex switch
            {
                0 => (_hallucinationCounter % 2 == 0) ? VibeHallucinationKind.GiantDoor : VibeHallucinationKind.BerserkCoffeeMachine,
                1 => VibeHallucinationKind.MiniFrogSwarm,
                _ => (_hallucinationCounter % 2 == 0) ? VibeHallucinationKind.RenameBossNaN : VibeHallucinationKind.AntiGravityFurniture,
            };
        }

        private string TriggerGiantDoor()
        {
            Transform door = FindNearestProp(45f, "f2_door_portal", "door_portal");
            if (door != null)
            {
                if (!_origDoorScales.TryGetValue(door, out var origScale))
                {
                    origScale = door.localScale;
                    _origDoorScales[door] = origScale;
                }
                // Hard-capped comical growth so repeated triggers never explode the building
                Vector3 maxScale = Vector3.Scale(origScale, new Vector3(2.6f, 2.3f, 2.6f));
                Vector3 nextScale = door.localScale.x < origScale.x * 2.0f
                    ? Vector3.Scale(origScale, new Vector3(2.4f, 2.2f, 2.4f))
                    : Vector3.Scale(door.localScale, new Vector3(1.08f, 1.04f, 1.08f));
                door.localScale = new Vector3(
                    Mathf.Min(nextScale.x, maxScale.x),
                    Mathf.Min(nextScale.y, maxScale.y),
                    Mathf.Min(nextScale.z, maxScale.z));

                StartScan(ref _resultScans[0], door);
                SpawnFloatingTag(door.position + Vector3.up * 3.2f, "FIXED_DOOR_v99", new Color(1f, 0.78f, 0.25f));
            }

            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.75f, 0.68f);
            string msg = door
                ? LocalizationDB.T("ИИ: патч FIXED_DOOR_v99. Дверь теперь размера XXL.",
                    "AI: FIXED_DOOR_v99 applied. The door is now size XXL.", "AI：已应用 FIXED_DOOR_v99 补丁，门现在是 XXL 号。")
                : LocalizationDB.T("ИИ: патч не применён. Поблизости нет двери.",
                    "AI: patch skipped. No door nearby.", "AI：附近没有门，已跳过补丁。");
            GameStateManager.Instance?.RequestBanner(msg, 5.0f);
            return msg;
        }

        private string TriggerMiniFrogSwarm()
        {
            Vector3 origin = GetPlayerOrigin();
            Vector3 fwd = GetPlayerForward();
            Vector3 center = origin + fwd * 2.6f;

            for (int i = 0; i < 4; i++)
            {
                float angle = (i / 4f) * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 0.95f, 0f, Mathf.Sin(angle) * 0.95f);
                var go = new GameObject($"F2_HotfixMiniFrog_{i}");
                var frog = go.AddComponent<BugFrogNPC>();
                frog.Initialize(BugFrogTier.Syntax2Dollar, center + offset);
                frog.DollarValue = Mathf.Max(4, EconomyProgressionConfig.GetFrogValue(BugFrogTier.Syntax2Dollar) * 2);
                frog.RequiresNet = false;
                go.transform.localScale = Vector3.one * 0.65f;
                StartScan(ref _resultScans[i], go.transform);
            }

            SpawnFloatingTag(center + Vector3.up * 1.15f, "hotfix_final_v3 (x2 $)", new Color(0.35f, 0.95f, 0.55f));
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.7f, 1.35f);

            string msg = LocalizationDB.T(
                "ИИ: вместо одного бага — четыре мини-жабыча. Награда за поимку удвоена.",
                "AI: one bug became four mini-frogs. Double bounty per catch.", "AI：一个错误变成了四只迷你故障蛙。每只赏金翻倍。");
            GameStateManager.Instance?.RequestBanner(msg, 5.2f);
            return msg;
        }

        private string TriggerBerserkCoffee()
        {
            Transform machine = FindNearestProp(60f, "prop_coffee_automatic_countertop", "Kitchen_EspressoAuto", "prop_coffee_machine");
            Vector3 anchor = machine != null ? machine.position : GetPlayerOrigin() + GetPlayerForward() * 2.5f + Vector3.up * 1.0f;

            if (machine != null)
            {
                StartScan(ref _resultScans[0], machine);
                var state = _activeCoffee.Find(active => active.Machine == machine);
                if (state == null)
                {
                    state = new CoffeeBarrageState { Machine = machine, OrigPos = machine.position };
                    _activeCoffee.Add(state);
                }
                state.Remaining = 5.5f;
                state.ShotTimer = 0.1f;
                state.ShotsLeft = 6;
            }
            else
            {
                // Fallback launch from virtual coffee point if none found
                for (int i = 0; i < 4; i++) LaunchLatteCup(anchor + Vector3.up * 0.5f);
            }

            SpawnFloatingTag(anchor + Vector3.up * 1.4f, "ESPRESSO_TURBO_OVERCLOCK", new Color(1f, 0.45f, 0.2f));
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.8f, 1.45f);

            string msg = LocalizationDB.T(
                "ИИ: латте на разгон! Пригнись — стаканы уже летят.",
                "AI: latte overdrive! Duck, the cups are flying.", "AI：拿铁超频！快低头，小心飞来的杯子。");
            GameStateManager.Instance?.RequestBanner(msg, 5.0f);
            return msg;
        }

        private string TriggerRenameBossNaN()
        {
            var dir = Floor2Director.Instance;
            var boss = dir != null && dir.Boss != null ? dir.Boss : FindFirstObjectByType<HRDirectorBoss>();
            if (dir != null && (boss == null || !boss.Defeated))
            {
                dir.BossTitleOverride = LocalizationDB.T("NaN / undefined [Оптимизировано ИИ]", "NaN / undefined [AI Optimized]", "NaN / undefined [AI 已优化]");
            }

            if (boss != null && !boss.Defeated && boss.Health > 0f)
            {
                float removableHealth = Mathf.Max(0f, boss.Health - boss.MaxHealth * 0.25f);
                boss.Health -= Mathf.Min(boss.MaxHealth * 0.15f, removableHealth);
                StartScan(ref _resultScans[0], boss.VisualRoot ? boss.VisualRoot : boss.transform);
                SpawnFloatingTag(boss.transform.position + Vector3.up * 2.8f, "404: BOSS_NAME_NOT_FOUND", new Color(1f, 0.28f, 0.32f));
            }

            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.7f, 0.9f);
            string msg = dir && (boss == null || !boss.Defeated)
                ? LocalizationDB.T("ИИ: имя босса «оптимизировано». Новое значение: NaN / undefined.",
                    "AI: boss name optimized. New value: NaN / undefined.", "AI：首领名称已优化。新值：NaN / undefined。")
                : LocalizationDB.T("ИИ: нет записи босса для переименования.", "AI: no boss record to rename.", "AI：没有可重命名的首领记录。");
            GameStateManager.Instance?.RequestBanner(msg, 5.2f);
            return msg;
        }

        private string TriggerAntiGravityFurniture()
        {
            Vector3 origin = GetPlayerOrigin();
            var candidates = new List<Transform>();
            foreach (var prop in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if ((prop.position - origin).sqrMagnitude > 14f * 14f || !IsFurnitureRoot(prop.name)) continue;
                // Max's hover chair is part of his moving rig, not a loose office prop.
                if (prop.GetComponentInParent<HRDirectorBoss>() != null) continue;
                // Imported mesh and LOD children must move together with their prop.
                var parent = prop.parent;
                while (parent != null && !IsFurnitureRoot(parent.name)) parent = parent.parent;
                if (parent == null && prop.GetComponentInChildren<Renderer>() != null &&
                    !_activeFloaters.Exists(active => active.Target == prop))
                {
                    candidates.Add(prop);
                }
            }
            candidates.Sort((a, b) => (a.position - origin).sqrMagnitude.CompareTo((b.position - origin).sqrMagnitude));
            for (int i = 0; i < Mathf.Min(4, candidates.Count); i++)
            {
                var prop = candidates[i];
                StartScan(ref _resultScans[i], prop);
                _activeFloaters.Add(new FloatingPropState
                {
                    Target = prop,
                    OrigPos = prop.position,
                    OrigRot = prop.rotation,
                    Elapsed = -0.18f * i,
                    Duration = 7.0f
                });
            }

            if (candidates.Count > 0)
                SpawnFloatingTag(candidates[0].position + Vector3.up * 1.9f, "GRAVITY = DEPRECATED", new Color(0.55f, 0.85f, 1f));
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.65f, 0.85f);

            string msg = candidates.Count > 0
                ? LocalizationDB.T("ИИ: гравитация мебели отключена на 7 секунд.",
                    "AI: furniture gravity disabled for 7 seconds.", "AI：家具重力已关闭 7 秒。")
                : LocalizationDB.T("ИИ: поблизости нет мебели для подъёма.",
                    "AI: no nearby furniture available to lift.", "AI：附近没有可升起的家具。");
            GameStateManager.Instance?.RequestBanner(msg, 5.0f);
            return msg;
        }

        private static bool IsFurnitureRoot(string name)
        {
            if (name.EndsWith("_Col", StringComparison.Ordinal)) return false;
            return name == "f1_ergo_chair" || name == "f2_hover_chair" || name == "f2_lounge_sofa" ||
                   name == "f2_low_table" || name == "f2_cafe_table" || name == "Lounge_NorthCoffeeTable" ||
                   name.StartsWith("Lounge_NorthSofa", StringComparison.Ordinal) ||
                   name.StartsWith("Kitchen_DiningTable_", StringComparison.Ordinal) ||
                   name.StartsWith("Kitchen_Chair_", StringComparison.Ordinal) ||
                   name.StartsWith("Kitchen_BarStool_", StringComparison.Ordinal) ||
                   name.StartsWith("Meeting_Chair_", StringComparison.Ordinal) ||
                   name.StartsWith("TaxelleChair_", StringComparison.Ordinal) ||
                   name.StartsWith("Chair_", StringComparison.Ordinal);
        }

        private void TickCoffeeBarrages(float dt)
        {
            for (int i = _activeCoffee.Count - 1; i >= 0; i--)
            {
                var st = _activeCoffee[i];
                if (st.Machine == null) { _activeCoffee.RemoveAt(i); continue; }
                st.Remaining -= dt;
                st.ShotTimer -= dt;

                // A short mechanical recoil per cup; the motor settles after the last shot.
                float kick = Mathf.Clamp01(st.ShotTimer / 0.65f);
                float rattle = st.ShotsLeft > 0 ? 1f : kick;
                st.Machine.position = st.OrigPos + new Vector3(
                    Mathf.Sin(Time.time * 48f) * 0.012f * rattle,
                    kick * kick * 0.035f,
                    Mathf.Cos(Time.time * 42f) * 0.012f * rattle);

                if (st.ShotTimer <= 0f && st.ShotsLeft > 0)
                {
                    st.ShotTimer = 0.65f;
                    st.ShotsLeft--;
                    LaunchLatteCup(st.Machine.position + Vector3.up * 0.45f);
                }

                if (st.Remaining <= 0f)
                {
                    st.Machine.position = st.OrigPos;
                    _activeCoffee.RemoveAt(i);
                }
            }
        }

        private void LaunchLatteCup(Vector3 origin)
        {
            var cup = RuntimeModelLoader.TryInstantiateModel("Weapons", "proj_coffee_cup", transform);
            if (cup == null) return;
            cup.name = "VibeCode_HotLatteCup";
            cup.transform.position = origin;
            var shell = cup.AddComponent<CapsuleCollider>();
            shell.radius = 0.08f;
            shell.height = 0.245f;
            var rb = cup.AddComponent<Rigidbody>();
            rb.mass = 0.25f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Vector3 dir = (UnityEngine.Random.insideUnitSphere + Vector3.up * 0.7f).normalized;
            dir.y = Mathf.Clamp(dir.y, 0.35f, 0.85f);
            rb.linearVelocity = dir * 8.5f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 12f;

            if (Application.isPlaying) Destroy(cup, 6f);
        }

        private void TickFloatingProps(float dt)
        {
            for (int i = _activeFloaters.Count - 1; i >= 0; i--)
            {
                var fl = _activeFloaters[i];
                if (fl.Target == null) { _activeFloaters.RemoveAt(i); continue; }
                fl.Elapsed += dt;
                if (fl.Elapsed < 0f) continue;
                float t = Mathf.Clamp01(fl.Elapsed / fl.Duration);
                float envelope = Mathf.SmoothStep(0f, 1f, Mathf.Sin(t * Mathf.PI));
                float lift = envelope * 0.85f;
                fl.Target.position = fl.OrigPos + Vector3.up * lift;
                fl.Target.rotation = fl.OrigRot * Quaternion.Euler(0f,
                    Mathf.Sin(fl.Elapsed * 1.15f) * 32f * envelope,
                    Mathf.Sin(fl.Elapsed * 2.4f) * 8f * envelope);

                if (t >= 1f)
                {
                    fl.Target.position = fl.OrigPos;
                    fl.Target.rotation = fl.OrigRot;
                    _activeFloaters.RemoveAt(i);
                }
            }
        }

        private void SpawnFloatingTag(Vector3 worldPos, string text, Color color)
        {
            var go = new GameObject("VibeCode_FloatingTag");
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 36;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var bill = go.AddComponent<VibeTagBillboard>();
            bill.Lifetime = 7.5f;
        }

        private Transform FindNearestProp(float maxDist, params string[] names)
        {
            Vector3 origin = GetPlayerOrigin();
            Transform best = null;
            float bestDistSquared = maxDist * maxDist;
            foreach (var r in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                float distanceSquared = (r.position - origin).sqrMagnitude;
                if (distanceSquared >= bestDistSquared) continue;
                string candidate = r.name;
                foreach (string name in names)
                {
                    if (!candidate.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                    bestDistSquared = distanceSquared;
                    best = r;
                    break;
                }
            }
            return best;
        }

        private Vector3 GetPlayerOrigin()
        {
            if (PlayerFPSController.Instance != null) return PlayerFPSController.Instance.transform.position;
            if (Camera.main != null) return Camera.main.transform.position;
            return new Vector3(0f, 0f, 4f);
        }

        private Vector3 GetPlayerForward()
        {
            Transform cam = GetCameraTransform();
            if (cam != null)
            {
                Vector3 f = cam.forward;
                f.y = 0f;
                if (f.sqrMagnitude > 0.01f) return f.normalized;
            }
            return Vector3.forward;
        }

        private Transform GetCameraTransform()
        {
            if (PlayerFPSController.Instance != null && PlayerFPSController.Instance.PlayerCamera != null)
                return PlayerFPSController.Instance.PlayerCamera.transform;
            return Camera.main != null ? Camera.main.transform : null;
        }

        private void UpdateTargetReadout()
        {
            if (_targetLabel == null) return;
            Transform cam = GetCameraTransform();
            string targetName = LocalizationDB.T("Объект Этажа 2 (авто-поиск)", "Floor 2 Object (auto-target)", "第2层对象（自动搜索）");
            if (!_station && cam != null && Physics.Raycast(cam.position, cam.forward, out var hit, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                targetName = SanitizeTargetName(hit.collider.gameObject.name);
            }
            _targetLabel.font = GetBoldFont();
            _targetLabel.text = string.Format(LocalizationDB.T("Цель промпта: {0}", "Prompt target: {0}", "提示词目标：{0}"), targetName);
            if (_statusLabel != null)
            {
                _statusLabel.font = GetBoldFont();
                _statusLabel.text = LocalizationDB.T(
                    "Предупреждение: риск галлюцинации в проде 65%",
                    "Warning: 65% production hallucination risk",
                    "警告：生产环境幻觉风险 65%");
            }
        }

        private static string SanitizeTargetName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return "Object";
            string clean = rawName.Trim();
            const int maxLen = 34;
            if (clean.Length > maxLen)
                clean = clean.Substring(0, maxLen - 1) + "…";
            return clean;
        }

        public void RefreshLocalization()
        {
            _lastLang = LocalizationDB.CurrentLanguage;
            var heavy = GetHeavyFont();
            var bold = GetBoldFont();

            if (_headerTitle != null)
            {
                _headerTitle.font = heavy;
                _headerTitle.text = LocalizationDB.T(
                    "НУЛЕВОЙ ПРОМПТ — ИИ-АССИСТЕНТ",
                    "ZERO PROMPT — AI ASSISTANT",
                    "零号提示词 — AI 助手");
            }

            string[] btnTexts =
            {
                LocalizationDB.T("Почини объект (дверь / кофемашина)", "Fix object (door / coffee machine)", "修复对象（门 / 咖啡机）"),
                LocalizationDB.T("Удали баг (жабычи на этаже)", "Delete bug (floor bug-frogs)", "删除Bug（楼层青蛙Bug）"),
                LocalizationDB.T("Оптимизируй (босс / мебель)", "Optimize (boss / furniture)", "优化（Boss / 办公家具）")
            };
            for (int i = 0; i < _promptBtnLabels.Length; i++)
            {
                if (_promptBtnLabels[i] == null) continue;
                _promptBtnLabels[i].font = heavy;
                _promptBtnLabels[i].text = btnTexts[i];
            }

            if (_execHintLabel != null)
            {
                _execHintLabel.font = bold;
                _execHintLabel.text = LocalizationDB.T("выполнить", "execute", "执行");
                ResizeHintLabel(_execHintLabel);
            }
            if (_closeHintLabel != null)
            {
                _closeHintLabel.font = bold;
                _closeHintLabel.text = LocalizationDB.T("закрыть", "close", "关闭");
                ResizeHintLabel(_closeHintLabel);
            }
            if (_hudChipText != null)
            {
                _hudChipText.font = heavy;
                _hudChipText.text = _cooldown > 0.05f
                    ? string.Format(LocalizationDB.T("ИИ-промпт (кэш {0:0.0}с)", "AI Prompt (cache {0:0.0}s)", "AI提示词（冷却 {0:0.0}秒）"), _cooldown)
                    : LocalizationDB.T("Вайбкод-промпт в прод", "VibeCode Prompt to Prod", "一键AI提示词上生产");
            }
            if (_menuOpen)
                UpdateTargetReadout();
        }

        private void BuildUi()
        {
            if (_canvas != null) return;

            var canvasGo = new GameObject("VibeCodePrompt_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 140;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Corner HUD chip: indie_btn_amber.png + physical Q indie_keycap.png badge (zero flat dark boxes)
            _hudChipRoot = CreateIndieSliced(canvasGo.transform, "VibeCodeHudChip",
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28),
                new Vector2(-28f, 114f), new Vector2(378f, 58f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            _hudChipRoot.GetComponent<Image>().raycastTarget = false;
            _hudChipRoot.SetActive(!_station);

            var qCap = CreateIndieKeycap(_hudChipRoot.transform, "Q", 38f, out float qCapW);
            var qCapRt = qCap.GetComponent<RectTransform>();
            qCapRt.anchorMin = qCapRt.anchorMax = qCapRt.pivot = new Vector2(0f, 0.5f);
            qCapRt.anchoredPosition = new Vector2(16f, 3f);

            _hudChipText = MakeText(_hudChipRoot.transform, "ChipText",
                LocalizationDB.T("Вайбкод-промпт в прод", "VibeCode Prompt to Prod", "一键AI提示词上生产"),
                16, IndieInk, GetHeavyFont(), TextAnchor.MiddleLeft);
            _hudChipText.verticalOverflow = VerticalWrapMode.Truncate;
            SetRect(_hudChipText.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(24f + qCapW, 8f), new Vector2(-18f, -2f));

            // Full-screen translucent warm scrim holding the hand-crafted indie cardstock modal
            _menuRoot = new GameObject("VibeCodePromptMenu");
            _menuRoot.transform.SetParent(canvasGo.transform, false);
            var menuRt = _menuRoot.AddComponent<RectTransform>();
            menuRt.anchorMin = Vector2.zero;
            menuRt.anchorMax = Vector2.one;
            menuRt.offsetMin = Vector2.zero;
            menuRt.offsetMax = Vector2.zero;
            var scrimImg = _menuRoot.AddComponent<Image>();
            scrimImg.color = ScrimColor;
            scrimImg.raycastTarget = true;

            // Main 9-sliced cream cardstock modal card (740 x 524)
            var card = CreateIndieSliced(_menuRoot.transform, "VibeCodeCard",
                "indie_panel_cream.png", new Vector4(30, 42, 38, 30),
                new Vector2(0f, 10f), new Vector2(740f, 524f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            // Diagonal masking tape strips on top-left and bottom-right corners
            AddIndieTapeStrip(card.transform, "VibeTapeTL", new Vector2(32f, -12f), new Vector2(0f, 1f), 26f, 134f);
            AddIndieTapeStrip(card.transform, "VibeTapeBR", new Vector2(-34f, 18f), new Vector2(1f, 0f), 24f, 130f);

            // Top header ink pill (indie_btn_ink.png + IndieAmber bold title)
            var hdrPill = CreateIndieSliced(card.transform, "HeaderPill",
                "indie_btn_ink.png", new Vector4(26, 32, 30, 26),
                new Vector2(30f, -24f), new Vector2(540f, 52f),
                Vector2.up, Vector2.up, Vector2.up);
            _headerTitle = MakeText(hdrPill.transform, "Title",
                LocalizationDB.T("НУЛЕВОЙ ПРОМПТ — ИИ-АССИСТЕНТ", "ZERO PROMPT — AI ASSISTANT", "零号提示词 — AI 助手"),
                19, IndieAmber, GetHeavyFont(), TextAnchor.MiddleLeft);
            SetRect(_headerTitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 6f), new Vector2(-18f, -2f));

            // Target readout row with green online dot
            var targetRow = new GameObject("TargetRow");
            targetRow.transform.SetParent(card.transform, false);
            var targetRt = targetRow.AddComponent<RectTransform>();
            targetRt.anchorMin = new Vector2(0f, 1f);
            targetRt.anchorMax = new Vector2(1f, 1f);
            targetRt.pivot = new Vector2(0.5f, 1f);
            targetRt.offsetMin = new Vector2(34f, -110f);
            targetRt.offsetMax = new Vector2(-34f, -82f);

            CreateIndieIcon(targetRow.transform, "TargetDot", "indie_icon_dot_green.png",
                new Vector2(0f, 0f), 18f, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));

            _targetLabel = MakeText(targetRow.transform, "TargetLabel", "",
                16, IndieInk, GetBoldFont(), TextAnchor.MiddleLeft);
            _targetLabel.verticalOverflow = VerticalWrapMode.Truncate;
            SetRect(_targetLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(26f, 0f), Vector2.zero);

            // Kraft paper inset section wrapping the 3 tactile 9-sliced action buttons
            var actionsWell = CreateIndieSliced(card.transform, "ActionsKraftWell",
                "indie_section_kraft.png", new Vector4(22, 26, 26, 22),
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var wellRt = actionsWell.GetComponent<RectTransform>();
            SetRect(wellRt, Vector2.zero, Vector2.one, new Vector2(28f, 114f), new Vector2(-32f, -118f));

            CreatePromptButton(actionsWell.transform, 0, -18f, "1",
                "indie_btn_amber.png", new Vector4(28, 38, 34, 28), IndieInk,
                LocalizationDB.T("Почини объект (дверь / кофемашина)", "Fix object (door / coffee machine)"));
            CreatePromptButton(actionsWell.transform, 1, -104f, "2",
                "indie_btn_green.png", new Vector4(28, 36, 32, 28), IndieInk,
                LocalizationDB.T("Удали баг (жабычи на этаже)", "Delete bug (floor bug-frogs)"));
            CreatePromptButton(actionsWell.transform, 2, -190f, "3",
                "indie_btn_crimson.png", new Vector4(28, 36, 32, 28), IndieCream,
                LocalizationDB.T("Оптимизируй (босс / мебель)", "Optimize (boss / furniture)"));

            // Hallucination risk / cooldown status line
            _statusLabel = MakeText(card.transform, "StatusLabel", "",
                15, IndieDanger, GetBoldFont(), TextAnchor.MiddleCenter);
            _statusLabel.fontStyle = FontStyle.Italic;
            SetRect(_statusLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(30f, 76f), new Vector2(-30f, 104f));

            // Footer physical keycap hints bar (1-3 -> выполнить, ESC / Q -> закрыть)
            var footer = new GameObject("KeycapFooter");
            footer.transform.SetParent(card.transform, false);
            var footerRt = footer.AddComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.offsetMin = new Vector2(30f, 20f);
            footerRt.offsetMax = new Vector2(-34f, 68f);

            var footerHlg = footer.AddComponent<HorizontalLayoutGroup>();
            footerHlg.spacing = 12f;
            footerHlg.childAlignment = TextAnchor.MiddleCenter;
            footerHlg.childControlWidth = false;
            footerHlg.childControlHeight = false;
            footerHlg.childForceExpandWidth = false;
            footerHlg.childForceExpandHeight = false;

            CreateIndieKeycap(footer.transform, "1–3", 44f, out _);
            _execHintLabel = MakeFooterHintLabel(footer.transform, "ExecHint",
                LocalizationDB.T("выполнить", "execute", "执行"));

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(footer.transform, false);
            spacer.AddComponent<RectTransform>().sizeDelta = new Vector2(32f, 10f);

            CreateIndieKeycap(footer.transform, "ESC / Q", 44f, out _);
            _closeHintLabel = MakeFooterHintLabel(footer.transform, "CloseHint",
                LocalizationDB.T("закрыть", "close", "关闭"));

            RefreshLocalization();
            _menuRoot.SetActive(false);
        }

        private void CreatePromptButton(Transform parent, int idx, float topY, string keyLabel,
            string spriteFile, Vector4 border, Color32 textColor, string label)
        {
            var go = CreateIndieSliced(parent, $"PromptBtn_{idx}", spriteFile, border,
                new Vector2(0f, topY), new Vector2(-36f, 74f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var img = go.GetComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => ExecutePrompt(idx));
            go.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(0f);

            var cap = CreateIndieKeycap(go.transform, keyLabel, 44f, out float capW);
            var capRt = cap.GetComponent<RectTransform>();
            capRt.anchorMin = capRt.anchorMax = capRt.pivot = new Vector2(0f, 0.5f);
            capRt.anchoredPosition = new Vector2(20f, 3f);

            var txt = MakeText(go.transform, "Label", label, 18, textColor, GetHeavyFont(), TextAnchor.MiddleLeft);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(32f + capW, 10f), new Vector2(-22f, -4f));
            if (idx >= 0 && idx < _promptBtnLabels.Length)
                _promptBtnLabels[idx] = txt;
        }

        // ============================================================
        // Indie Cardstock Helpers (matching GameUIManager.cs)
        // ============================================================
        private Font GetHeavyFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_heavyFont == null)
                _heavyFont = LocalizationDB.GetDisplayFont();
            return _heavyFont;
        }

        private Font GetBoldFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_boldFont == null)
                _boldFont = LocalizationDB.GetGameplayFont() ?? GetHeavyFont();
            return _boldFont;
        }

        private Font GetBodyFont()
        {
            if (LocalizationDB.IsZh) return LocalizationDB.GetCjkDisplayFont();
            if (_bodyFont == null)
                _bodyFont = LocalizationDB.GetGameplayFont() ?? GetBoldFont();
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

        private GameObject CreateIndieKeycap(Transform parent, string keyLabel, float height, out float measuredWidth)
        {
            var cap = CreateIndieSliced(parent, "Key_" + keyLabel, "indie_keycap.png", new Vector4(18, 28, 20, 18),
                Vector2.zero, new Vector2(54f, height), Vector2.up, Vector2.up, new Vector2(0.5f, 0.5f));
            cap.GetComponent<Image>().raycastTarget = false;

            var txtGo = new GameObject("KeyText");
            txtGo.transform.SetParent(cap.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.text = keyLabel;
            txt.font = GetHeavyFont();
            txt.fontSize = height < 42f ? 15 : 16;
            txt.color = IndieInk;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            float textW = Mathf.Ceil(txt.preferredWidth);
            measuredWidth = Mathf.Clamp(textW + 34f, height + 6f, 136f);
            cap.GetComponent<RectTransform>().sizeDelta = new Vector2(measuredWidth, height);

            var trt = txt.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(-1f, 4f);
            trt.sizeDelta = new Vector2(measuredWidth - 12f, height - 14f);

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

    internal sealed class VibeTagBillboard : MonoBehaviour
    {
        public float Lifetime = 7.5f;
        private float _age;
        private TextMesh _label;
        private Color _ink;

        private void Awake()
        {
            _label = GetComponent<TextMesh>();
            _ink = _label.color;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            transform.position += Vector3.up * (0.12f * Time.deltaTime);
            // Stamp the result onto the affected prop: undershoot, rebound, then face the camera squarely.
            float t = Mathf.Clamp01(_age / .24f);
            float stamp = (1f - t) * (1f - t) * Mathf.Cos(2f * Mathf.PI * t);
            transform.localScale = Vector3.one * (1f - .42f * stamp);
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 look = transform.position - cam.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(0f, 0f, -10f * stamp);
            }
            float remaining = Lifetime - _age;
            if (remaining < 0.6f)
            {
                var ink = _ink;
                ink.a *= Mathf.SmoothStep(0f, 1f, remaining / 0.6f);
                _label.color = ink;
            }
            if (remaining <= 0f) Destroy(gameObject);
        }
    }
}
