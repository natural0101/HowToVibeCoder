// Staging candidate. Root must deliberately include this file in a new player build.
// Callback and geometric hit-test coverage; never claims native device input.
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HowToVibeCoder.QA
{
    public sealed class StandaloneMenuReview : MonoBehaviour
    {
        [Serializable] private sealed class Row
        {
            public string name, action, screen, screenshot, hitTarget;
            public int width, height;
            public float timeScale;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", error = "";
            public string coverage = "Real Button.onClick callbacks and center GraphicRaycaster checks; no native pointer/keyboard input. Playing/Pause entry is an explicit fixture.";
            public List<Row> rows = new List<Row>();
        }
        private sealed class Step
        {
            public string name, action, page;
            public GameScreen expected;
            public Action run;
        }
        private readonly Queue<Step> steps = new Queue<Step>();
        private readonly Report report = new Report();
        private string folder, pendingShot, lastHit;
        private Step current;
        private float startTime, nextTime;
        private int phase, minFrame;
        private bool finished, initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isEditor || Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1") return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.FindIndex(args, a => a == "-reviewMenuSuite");
            if (index < 0) return;
            try
            {
                if (index + 1 >= args.Length || Array.Exists(args, a => string.Equals(a, "-captureMenuShot", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Missing output directory or conflicting legacy capture hook");
                string allowed = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "teamon-codex-artifacts")) + Path.DirectorySeparatorChar;
                string output = Path.GetFullPath(args[index + 1]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!output.StartsWith(allowed, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(output))
                    throw new InvalidOperationException("Output must be an existing child of TEMP/teamon-codex-artifacts");
                for (var dir = new DirectoryInfo(output); dir != null; dir = dir.Parent)
                    if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidOperationException("Output directory cannot traverse a reparse point");
                if (File.Exists(Path.Combine(output, "menu-review.json"))) throw new InvalidOperationException("Receipt already exists");
                var go = new GameObject("StandaloneMenuReview_ExplicitOptIn");
                DontDestroyOnLoad(go);
                var review = go.AddComponent<StandaloneMenuReview>();
                review.folder = output;
                review.startTime = Time.realtimeSinceStartup;
                Application.targetFrameRate = 20;
                QualitySettings.vSyncCount = 0;
                Application.runInBackground = true;
            }
            catch (Exception ex) { Debug.LogError("[MenuReview] Gate failed: " + ex.Message); Application.Quit(11); }
        }

        private void Add(string name, GameScreen screen, Action run, string action, string page = null)
        {
            steps.Enqueue(new Step { name = name, expected = screen, run = run, action = action, page = page });
        }
        private void Settings(string prefix, string opener, GameScreen returnScreen)
        {
            Add(prefix + "_audio", GameScreen.Settings, () => Click(opener), "Button.onClick", "Page_Audio");
            string[] pages = { "Page_Audio", "Page_Video", "Page_LangControls", "Page_Coop" };
            for (int i = 1; i < 4; i++)
            {
                int tab = i;
                Add(prefix + "_" + i, GameScreen.Settings, () => Click("FolderTab_" + tab), "Button.onClick", pages[i]);
            }
            Add(prefix + "_return", returnScreen, () => Click("Btn_SettingsDone"), "Button.onClick");
        }
        private void Wardrobe(string prefix, string opener, GameScreen returnScreen)
        {
            Add(prefix + "_open", GameScreen.Wardrobe, () => Click(opener), "Button.onClick");
            Add(prefix + "_look", GameScreen.Wardrobe, () => Click("WardrobeTab_0"), "Button.onClick", "Page_Look");
            Add(prefix + "_skins", GameScreen.Wardrobe, () => Click("WardrobeTab_1"), "Button.onClick", "Page_WeaponSkins");
            Add(prefix + "_return", returnScreen, () => Click("BtnDone"), "Button.onClick");
        }
        private void BuildRoute()
        {
            Add("main_menu", GameScreen.MainMenu, () => { }, "Initial player state");
            Settings("main_settings", "Btn_Settings", GameScreen.MainMenu);
            Wardrobe("main_wardrobe", "Btn_Character", GameScreen.MainMenu);
            Add("play_callback", GameScreen.Eyecatch, () => Click("Btn_Play"), "Button.onClick");
            Add("playing_fixture", GameScreen.Playing, () => GameStateManager.Instance.SetScreen(GameScreen.Playing), "FIXTURE: skip intro for menu-only scope");
            Add("pause_fixture", GameScreen.Pause, () => GameStateManager.Instance.SetScreen(GameScreen.Pause), "FIXTURE: open Pause; Escape input untested");
            Settings("pause_settings", "Btn_PauseSettings", GameScreen.Pause);
            Wardrobe("pause_wardrobe", "Btn_PauseChar", GameScreen.Pause);
            Add("resume_callback", GameScreen.Playing, () => Click("Btn_Resume"), "Button.onClick");
            Add("pause_again_fixture", GameScreen.Pause, () => GameStateManager.Instance.SetScreen(GameScreen.Pause), "FIXTURE: open Pause");
            Add("back_to_main", GameScreen.MainMenu, () => Click("Btn_PauseMainMenu"), "Button.onClick");
        }
        private Transform FindUniqueActive(string name)
        {
            Transform found = null;
            foreach (var t in GameUIManager.Instance.GetComponentsInChildren<Transform>(false))
                if (t.name == name)
                {
                    if (found != null) throw new InvalidOperationException("Ambiguous UI target: " + name);
                    found = t;
                }
            if (found == null) throw new InvalidOperationException("No active UI target: " + name);
            return found;
        }
        private void Click(string name)
        {
            var t = FindUniqueActive(name);
            var button = t.GetComponent<UnityEngine.UI.Button>();
            if (button == null || !button.IsActive() || !button.IsInteractable()) throw new InvalidOperationException("Button disabled: " + name);
            var canvas = button.GetComponentInParent<Canvas>();
            var rt = button.GetComponent<RectTransform>();
            Canvas.ForceUpdateCanvases();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rt.TransformPoint(rt.rect.center));
            if (point.x < 0 || point.y < 0 || point.x >= Screen.width || point.y >= Screen.height)
                throw new InvalidOperationException("Button center outside screen: " + name);
            if (EventSystem.current == null || EventSystem.current.currentInputModule == null)
                throw new InvalidOperationException("Missing EventSystem/input module");
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>() != button)
                throw new InvalidOperationException("Button center blocked: " + name + "; first=" + (hits.Count > 0 ? hits[0].gameObject.name : "none"));
            lastHit = hits[0].gameObject.name;
            button.onClick.Invoke();
        }
        private void Update()
        {
            if (finished || string.IsNullOrEmpty(folder)) return;
            try
            {
                if (Time.realtimeSinceStartup - startTime > 85f) throw new TimeoutException("Menu route exceeded 85 seconds");
                if (!initialized)
                {
                    if (GameUIManager.Instance == null || GameStateManager.Instance == null || Time.realtimeSinceStartup - startTime < 4f) return;
                    if (GameStateManager.Instance.CurrentScreen != GameScreen.MainMenu) throw new InvalidOperationException("Expected initial MainMenu");
                    if (!((Screen.width == 1920 && Screen.height == 1080) || (Screen.width == 1280 && Screen.height == 720)))
                        throw new InvalidOperationException("Actual resolution must be 1920x1080 or 1280x720");
                    BuildRoute(); initialized = true;
                }
                if (Time.realtimeSinceStartup < nextTime || Time.frameCount < minFrame) return;
                if (phase == 0)
                {
                    if (steps.Count == 0) { Finish(true, ""); return; }
                    current = steps.Dequeue(); lastHit = "";
                    current.run(); phase = 1;
                    nextTime = Time.realtimeSinceStartup + 0.7f; minFrame = Time.frameCount + 4;
                }
                else if (phase == 1)
                {
                    var state = GameStateManager.Instance;
                    if (state.CurrentScreen != current.expected) throw new InvalidOperationException(current.name + " expected " + current.expected + ", got " + state.CurrentScreen);
                    if (current.page != null) FindUniqueActive(current.page);
                    if (current.expected == GameScreen.Pause && Time.timeScale != 0f) throw new InvalidOperationException("Pause did not freeze time");
                    if ((current.expected == GameScreen.Playing || current.expected == GameScreen.Eyecatch) && !state.HasStartedShift)
                        throw new InvalidOperationException("Play did not start shift");
                    Canvas.ForceUpdateCanvases();
                    pendingShot = Path.Combine(folder, current.name + ".png");
                    if (File.Exists(pendingShot)) throw new InvalidOperationException("Screenshot already exists");
                    ScreenCapture.CaptureScreenshot(pendingShot);
                    phase = 2; nextTime = Time.realtimeSinceStartup + 0.3f; minFrame = Time.frameCount + 3;
                }
                else
                {
                    if (!File.Exists(pendingShot) || new FileInfo(pendingShot).Length < 1000) throw new InvalidOperationException("Screenshot was not written: " + current.name);
                    report.rows.Add(new Row { name = current.name, action = current.action, screen = GameStateManager.Instance.CurrentScreen.ToString(), screenshot = pendingShot,
                        width = Screen.width, height = Screen.height, timeScale = Time.timeScale, hitTarget = lastHit });
                    File.WriteAllText(Path.Combine(folder, "menu-review.json"), JsonUtility.ToJson(report, true));
                    phase = 0;
                }
            }
            catch (Exception ex) { Finish(false, ex.ToString()); }
        }
        private void Finish(bool pass, string error)
        {
            finished = true; report.status = pass ? "CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING" : "FAIL"; report.error = error;
            File.WriteAllText(Path.Combine(folder, "menu-review.json"), JsonUtility.ToJson(report, true));
            Debug.Log("[MenuReview] " + report.status + " " + error);
            Application.Quit(pass ? 0 : 12);
        }
    }
}
