using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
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
    /// Press Q to open the 2026 corporate AI prompt card ("Нулевой Промпт") on Floor 2 objects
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
        private const float HallucinationChance = 0.65f; // High fun rate in Floor 2 prototype

        private static readonly Color32 CardBg      = new Color32(16, 20, 28, 240);
        private static readonly Color32 HeaderBg    = new Color32(24, 31, 44, 255);
        private static readonly Color32 BtnBg       = new Color32(32, 42, 60, 255);
        private static readonly Color32 TextPrimary = new Color32(244, 246, 250, 255);
        private static readonly Color32 TextMuted   = new Color32(164, 176, 196, 255);
        private static readonly Color32 AccentGreen = new Color32(74, 222, 128, 255);
        private static readonly Color32 AccentAmber = new Color32(245, 194, 92, 255);

        private Canvas _canvas;
        private GameObject _menuRoot;
        private GameObject _hudChipRoot;
        private Text _targetLabel;
        private Text _statusLabel;
        private Text _hudChipText;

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
        private readonly List<(GameObject cup, float life)> _activeCups = new();
        private readonly Dictionary<Transform, Vector3> _origDoorScales = new();

        public bool IsMenuOpen => _menuOpen;
        public static bool IsModalOpen => Instance != null && Instance.IsMenuOpen;
        public static int ClosedFrame { get; private set; } = -1;
        public int HallucinationsTriggered => _hallucinationCounter;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            BuildUi();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldown > 0f) _cooldown = Mathf.Max(0f, _cooldown - dt);

            TickCoffeeBarrages(dt);
            TickFloatingProps(dt);
            TickLatteCups(dt);

            var gsm = GameStateManager.Instance;
            bool playing = gsm != null && gsm.CurrentScreen == GameScreen.Playing;

            if (_hudChipRoot != null)
            {
                _hudChipRoot.SetActive(playing && !_menuOpen);
                if (_hudChipText != null)
                {
                    _hudChipText.text = _cooldown > 0.05f
                        ? LocalizationDB.FormatT("Q — ИИ-промпт (кэш {0:0.0}с)", "Q — AI Prompt (cache {0:0.0}s)", _cooldown)
                        : LocalizationDB.T("Q — Вайбкод-промпт в прод", "Q — VibeCode Prompt to Prod");
                }
            }

            if (!playing)
            {
                if (_menuOpen) SetMenuOpen(false);
                return;
            }

            if (DeveloperConsoleController.IsOpen) return;

            if (GameInput.GetKeyDown(KeyCode.Q))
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
            if (_menuRoot == null) BuildUi();
            bool wasOpen = _menuOpen;
            _menuOpen = open;
            if (!open && wasOpen) ClosedFrame = Time.frameCount;
            if (_menuRoot != null) _menuRoot.SetActive(open);
            var gsm = GameStateManager.Instance;
            bool playing = gsm != null && gsm.CurrentScreen == GameScreen.Playing;
            if (_hudChipRoot != null) _hudChipRoot.SetActive(playing && !open);

            if (open)
            {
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
                    _statusLabel.text = LocalizationDB.FormatT("Токены остывают ({0:0.0}с)...", "Tokens cooling down ({0:0.0}s)...", _cooldown);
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
                int bonus = 75;
                GameStateManager.Instance?.AddCash(bonus, LocalizationDB.T("ИИ-фикс без регрессий", "Clean AI Hotfix"));
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T("НУЛЕВОЙ ПРОМПТ: «Патч зашёл чисто! Невероятно. +$75 премии за стабильность.»",
                                     "ZERO PROMPT: \"Patch landed cleanly! Unbelievable. +$75 stability bonus.\""), 4.2f);
                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.55f);
            }
        }

        public string TriggerHallucination(VibeHallucinationKind kind)
        {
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

        private VibeHallucinationKind PickHallucinationForContext(int promptIndex)
        {
            Transform cam = GetCameraTransform();
            Vector3 origin = cam != null ? cam.position : GetPlayerOrigin();

            // Check crosshair raycast first
            if (cam != null && Physics.Raycast(cam.position, cam.forward, out var hit, 14f, ~0, QueryTriggerInteraction.Ignore))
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
            Transform door = FindNearestByKeywords(new[] { "f2_door_portal", "door_portal", "door", "gate" }, 45f);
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

                SpawnFloatingTag(door.position + Vector3.up * 3.2f, "FIXED_DOOR_v99", new Color(1f, 0.78f, 0.25f));
            }

            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.75f, 0.68f);
            string msg = LocalizationDB.T(
                "ГАЛЛЮЦИНАЦИЯ ИИ: «Дверь починена — расширил проём на 240% (FIXED_DOOR_v99)!»",
                "AI HALLUCINATION: \"Door fixed — expanded doorway by 240% (FIXED_DOOR_v99)!\"");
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
            }

            SpawnFloatingTag(center + Vector3.up * 1.15f, "hotfix_final_v3 (x2 $)", new Color(0.35f, 0.95f, 0.55f));
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.7f, 1.35f);

            string msg = LocalizationDB.T(
                "ГАЛЛЮЦИНАЦИЯ ИИ: «Удалил 1 баг -> заспавнил 4 мини-жабыча hotfix_final_v3 (двойной кэш)!»",
                "AI HALLUCINATION: \"Deleted 1 bug -> spawned 4 mini-frogs hotfix_final_v3 (2x cash)!\"");
            GameStateManager.Instance?.RequestBanner(msg, 5.2f);
            return msg;
        }

        private string TriggerBerserkCoffee()
        {
            Transform machine = FindNearestByKeywords(new[] { "prop_coffee_automatic_countertop", "coffee", "f2_microwave", "microwave" }, 60f);
            Vector3 anchor = machine != null ? machine.position : GetPlayerOrigin() + GetPlayerForward() * 2.5f + Vector3.up * 1.0f;

            if (machine != null)
            {
                _activeCoffee.Add(new CoffeeBarrageState
                {
                    Machine = machine,
                    OrigPos = machine.position,
                    Remaining = 5.5f,
                    ShotTimer = 0.1f,
                    ShotsLeft = 6
                });
            }
            else
            {
                // Fallback launch from virtual coffee point if none found
                for (int i = 0; i < 4; i++) LaunchLatteCup(anchor + Vector3.up * 0.5f);
            }

            SpawnFloatingTag(anchor + Vector3.up * 1.4f, "ESPRESSO_TURBO_OVERCLOCK", new Color(1f, 0.45f, 0.2f));
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.8f, 1.45f);

            string msg = LocalizationDB.T(
                "ГАЛЛЮЦИНАЦИЯ ИИ: «Кофемашина разогнана до 9000 RPM — берегись горячих стаканов латте!»",
                "AI HALLUCINATION: \"Coffee machine overclocked to 9000 RPM — watch out for flying hot lattes!\"");
            GameStateManager.Instance?.RequestBanner(msg, 5.0f);
            return msg;
        }

        private string TriggerRenameBossNaN()
        {
            var dir = Floor2Director.Instance;
            if (dir != null)
            {
                dir.BossTitleOverride = LocalizationDB.T("NaN / undefined [Оптимизировано ИИ]", "NaN / undefined [AI Optimized]");
            }

            var boss = dir != null && dir.Boss != null ? dir.Boss : FindFirstObjectByType<HRDirectorBoss>();
            if (boss != null)
            {
                float shave = boss.MaxHealth * 0.15f;
                boss.Health = Mathf.Max(boss.MaxHealth * 0.25f, boss.Health - shave);
                SpawnFloatingTag(boss.transform.position + Vector3.up * 2.8f, "404: BOSS_NAME_NOT_FOUND", new Color(1f, 0.28f, 0.32f));
            }

            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.7f, 0.9f);
            string msg = LocalizationDB.T(
                "ГАЛЛЮЦИНАЦИЯ ИИ: «Оптимизировал босса: -15% HP, имя заменено на NaN / undefined!»",
                "AI HALLUCINATION: \"Optimized boss: -15% HP, boss name overwritten with NaN / undefined!\"");
            GameStateManager.Instance?.RequestBanner(msg, 5.2f);
            return msg;
        }

        private string TriggerAntiGravityFurniture()
        {
            Vector3 origin = GetPlayerOrigin();
            int lifted = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                string nm = r.name.ToLowerInvariant();
                if (!nm.Contains("sofa") && !nm.Contains("chair") && !nm.Contains("stool") && !nm.Contains("table")) continue;
                float dist = Vector3.Distance(r.transform.position, origin);
                if (dist > 14f) continue;

                // Avoid duplicating already-floating transform
                bool already = false;
                for (int i = 0; i < _activeFloaters.Count; i++)
                {
                    if (_activeFloaters[i].Target == r.transform) { already = true; break; }
                }
                if (already) continue;

                _activeFloaters.Add(new FloatingPropState
                {
                    Target = r.transform,
                    OrigPos = r.transform.position,
                    OrigRot = r.transform.rotation,
                    Elapsed = 0f,
                    Duration = 7.0f
                });
                lifted++;
                if (lifted >= 4) break;
            }

            SpawnFloatingTag(origin + GetPlayerForward() * 2.5f + Vector3.up * 1.9f, "GRAVITY = DEPRECATED", new Color(0.55f, 0.85f, 1f));
            StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", 0.65f, 0.85f);

            string msg = LocalizationDB.T(
                "ГАЛЛЮЦИНАЦИЯ ИИ: «Освободил 40% площади офиса — гравитация мебели признана legacy!»",
                "AI HALLUCINATION: \"Freed 40% floor space — furniture gravity marked as legacy!\"");
            GameStateManager.Instance?.RequestBanner(msg, 5.0f);
            return msg;
        }

        private void TickCoffeeBarrages(float dt)
        {
            for (int i = _activeCoffee.Count - 1; i >= 0; i--)
            {
                var st = _activeCoffee[i];
                if (st.Machine == null) { _activeCoffee.RemoveAt(i); continue; }
                st.Remaining -= dt;
                st.ShotTimer -= dt;

                // Chaotic espresso rattle
                st.Machine.position = st.OrigPos + new Vector3(
                    Mathf.Sin(Time.time * 48f) * 0.035f,
                    Mathf.Abs(Mathf.Sin(Time.time * 32f)) * 0.04f,
                    Mathf.Cos(Time.time * 42f) * 0.035f);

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
            var cup = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cup.name = "VibeCode_HotLatteCup";
            cup.transform.position = origin;
            cup.transform.localScale = new Vector3(0.11f, 0.14f, 0.11f);
            var mr = cup.GetComponent<MeshRenderer>();
            if (mr != null)
                mr.material = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(236, 224, 206, 255), 0.1f, 0.4f, new Color(0.35f, 0.18f, 0.06f));

            var rb = cup.AddComponent<Rigidbody>();
            rb.mass = 0.25f;
            Vector3 dir = (UnityEngine.Random.insideUnitSphere + Vector3.up * 0.7f).normalized;
            dir.y = Mathf.Clamp(dir.y, 0.35f, 0.85f);
            rb.linearVelocity = dir * 8.5f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 12f;

            _activeCups.Add((cup, 6.0f));
        }

        private void TickLatteCups(float dt)
        {
            for (int i = _activeCups.Count - 1; i >= 0; i--)
            {
                var entry = _activeCups[i];
                entry.life -= dt;
                if (entry.life <= 0f || entry.cup == null)
                {
                    if (entry.cup != null) Destroy(entry.cup);
                    _activeCups.RemoveAt(i);
                }
                else
                {
                    _activeCups[i] = entry;
                }
            }
        }

        private void TickFloatingProps(float dt)
        {
            for (int i = _activeFloaters.Count - 1; i >= 0; i--)
            {
                var fl = _activeFloaters[i];
                if (fl.Target == null) { _activeFloaters.RemoveAt(i); continue; }
                fl.Elapsed += dt;
                float t = Mathf.Clamp01(fl.Elapsed / fl.Duration);
                float lift = Mathf.Sin(t * Mathf.PI) * 0.85f;
                fl.Target.position = fl.OrigPos + Vector3.up * lift;
                fl.Target.rotation = fl.OrigRot * Quaternion.Euler(0f, fl.Elapsed * 42f, Mathf.Sin(fl.Elapsed * 3f) * 8f);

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

        private Transform FindNearestByKeywords(string[] keywords, float maxDist)
        {
            Vector3 origin = GetPlayerOrigin();
            Transform best = null;
            float bestDist = maxDist;
            foreach (var r in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                string nm = r.name.ToLowerInvariant();
                bool match = false;
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (nm.Contains(keywords[k])) { match = true; break; }
                }
                if (!match) continue;
                float d = Vector3.Distance(r.position, origin);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = r;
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
            string targetName = LocalizationDB.T("Объект Этажа 2 (авто-поиск)", "Floor 2 Object (auto-target)");
            if (cam != null && Physics.Raycast(cam.position, cam.forward, out var hit, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                targetName = hit.collider.gameObject.name;
            }
            _targetLabel.text = LocalizationDB.FormatT("Цель промпта: {0}", "Prompt target: {0}", targetName);
            if (_statusLabel != null)
                _statusLabel.text = LocalizationDB.T("Предупреждение: риск галлюцинации в проде 65%", "Warning: 65% production hallucination risk");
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

            // Subtle corner HUD chip (modern 2026 pill, zero AI-slop)
            _hudChipRoot = new GameObject("VibeCodeHudChip");
            _hudChipRoot.transform.SetParent(canvasGo.transform, false);
            var chipImg = _hudChipRoot.AddComponent<Image>();
            chipImg.color = new Color32(16, 20, 28, 210);
            var chipRt = _hudChipRoot.GetComponent<RectTransform>();
            chipRt.anchorMin = chipRt.anchorMax = new Vector2(1f, 0f);
            chipRt.pivot = new Vector2(1f, 0f);
            chipRt.anchoredPosition = new Vector2(-28f, 118f);
            chipRt.sizeDelta = new Vector2(316f, 44f);
            _hudChipText = MakeText(_hudChipRoot.transform, "ChipText",
                LocalizationDB.T("Q — Вайбкод-промпт в прод", "Q — VibeCode Prompt to Prod"),
                15, AccentGreen, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(_hudChipText.rectTransform, 12f, 4f);

            // Centered 2026 corporate AI prompt card (clean slate, zero Outline green-bleed)
            _menuRoot = new GameObject("VibeCodePromptMenu");
            _menuRoot.transform.SetParent(canvasGo.transform, false);
            var cardImg = _menuRoot.AddComponent<Image>();
            cardImg.color = new Color32(18, 22, 30, 248);
            var cardRt = _menuRoot.GetComponent<RectTransform>();
            cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = new Vector2(0f, 18f);
            cardRt.sizeDelta = new Vector2(640f, 396f);

            var topBar = new GameObject("TopAccentBar");
            topBar.transform.SetParent(_menuRoot.transform, false);
            topBar.AddComponent<Image>().color = AccentGreen;
            var barRt = topBar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(0f, 3f);

            var hdr = new GameObject("Header");
            hdr.transform.SetParent(_menuRoot.transform, false);
            hdr.AddComponent<Image>().color = HeaderBg;
            var hdrRt = hdr.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.anchoredPosition = new Vector2(0f, -3f);
            hdrRt.sizeDelta = new Vector2(0f, 62f);

            var title = MakeText(hdr.transform, "Title",
                LocalizationDB.T("НУЛЕВОЙ ПРОМПТ — ИИ-АССИСТЕНТ ЭНТРОПИК", "ZERO PROMPT — ENTROPIK AI ASSISTANT"),
                19, TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft);
            SetRect(title.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(22f, 0f), new Vector2(-22f, 0f));

            _targetLabel = MakeText(_menuRoot.transform, "TargetLabel", "",
                15, AccentGreen, FontStyle.Normal, TextAnchor.MiddleLeft);
            SetRect(_targetLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -104f), new Vector2(-22f, -72f));

            CreatePromptButton(_menuRoot.transform, 0, -118f,
                LocalizationDB.T("1 — Почини объект (дверь / кофемашина)", "1 — Fix object (door / coffee machine)"));
            CreatePromptButton(_menuRoot.transform, 1, -184f,
                LocalizationDB.T("2 — Удали баг (жабычи на этаже)", "2 — Delete bug (floor bug-frogs)"));
            CreatePromptButton(_menuRoot.transform, 2, -250f,
                LocalizationDB.T("3 — Оптимизируй (босс / мебель)", "3 — Optimize (boss / furniture)"));

            _statusLabel = MakeText(_menuRoot.transform, "StatusLabel", "",
                14, AccentAmber, FontStyle.Italic, TextAnchor.MiddleCenter);
            SetRect(_statusLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 40f), new Vector2(-20f, 68f));

            var hintLabel = MakeText(_menuRoot.transform, "HintLabel",
                LocalizationDB.T("1 / 2 / 3 или клик — выполнить    ESC / Q — закрыть", "1 / 2 / 3 or click — execute    ESC / Q — close"),
                13, TextMuted, FontStyle.Normal, TextAnchor.MiddleCenter);
            SetRect(hintLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 12f), new Vector2(-20f, 36f));

            _menuRoot.SetActive(false);
        }

        private void CreatePromptButton(Transform parent, int idx, float topY, string label)
        {
            var go = new GameObject($"PromptBtn_{idx}");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = BtnBg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => ExecutePrompt(idx));
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topY);
            rt.sizeDelta = new Vector2(-44f, 54f);

            var txt = MakeText(go.transform, "Label", label, 17, TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft);
            Stretch(txt.rectTransform, 18f, 4f);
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
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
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

        private void Update()
        {
            _age += Time.deltaTime;
            transform.position += Vector3.up * (0.12f * Time.deltaTime);
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 look = transform.position - cam.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look);
            }
            if (_age >= Lifetime) Destroy(gameObject);
        }
    }
}
