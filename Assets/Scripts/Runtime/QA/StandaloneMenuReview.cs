// Staging candidate. Root must deliberately include this file in a new player build.
// Callback and geometric hit-test coverage; never claims native device input.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HowToVibeCoder.QA
{
    [DefaultExecutionOrder(32000)]
    public sealed class StandaloneMenuReview : MonoBehaviour
    {
        [Serializable] private sealed class Row
        {
            public string name, action, screen, screenshot, hitTarget, captureIdentity;
            public int width, height, requestedFrame, completedFrame, captureAttempts;
            public float timeScale, captureWaitSeconds;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", error = "";
            public string coverage = "Real Button.onClick callbacks and center GraphicRaycaster checks; no native pointer/keyboard input. Playing/Pause/Lobby entry is an explicit fixture. Detail views are framed separately from native-layout rows.";
            public float audioListenerVolume;
            public bool graphicsStableOnQuit;
            public List<Row> rows = new List<Row>();
            public List<Row> detailViews = new List<Row>();
        }
        private sealed class Step
        {
            public string name, action, page, detailCard;
            public GameScreen expected;
            public Action run;
        }
        private readonly Queue<Step> steps = new Queue<Step>();
        private readonly Report report = new Report();
        private readonly StandaloneAuditLog playerLog = new StandaloneAuditLog();
        private const float StartupTimeout = 30f;
        private const float RouteTimeout = 85f;
        private const float SettleTimeout = 5f;
        private enum Phase { Action, Settle, Capture }
        private string folder, pendingShot, lastHit;
        private Step current;
        private double startTime, nextTime, settleDeadline;
        private Phase phase;
        private int minFrame;
        private bool finished, initialized;
        private StandalonePngWriteGate captureGate;
        private string captureAttempt1, captureAttempt2;
        private int captureFrame, captureAttempts;
        private double captureTime;
        private CanvasScaler detailScaler;
        private Vector2 originalReferenceSize;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (!GameProfile.IsCampaignAudit) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.FindIndex(args, GameProfile.IsMenuReviewArgument);
            if (index < 0) return;
            StudioAudioSystem.EnforceReviewSilence();
            try
            {
                if (index + 1 >= args.Length)
                    throw new InvalidOperationException("Missing menu review output directory");
                if (Array.Exists(args, a => a == "-reviewCampaignSuite" || string.Equals(a, "-captureMenuShot", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Menu review cannot run with a second capture suite");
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
                review.startTime = Time.realtimeSinceStartupAsDouble;
                review.playerLog.Start();
                Application.targetFrameRate = 20;
                QualitySettings.vSyncCount = 0;
                Application.runInBackground = true;
            }
            catch (Exception ex) { Debug.LogError("[MenuReview] Gate failed: " + ex); Application.Quit(11); }
        }

        private void Add(string name, GameScreen screen, Action run, string action, string page = null, string detailCard = null)
        {
            steps.Enqueue(new Step { name = name, expected = screen, run = run, action = action, page = page, detailCard = detailCard });
        }
        private void Settings(string prefix, string opener, GameScreen returnScreen)
        {
            Add(prefix + "_audio", GameScreen.Settings, () => Click(opener), "Button.onClick", "Page_Audio");
            if (returnScreen == GameScreen.MainMenu)
                Add("menu_audio_mixer_detail", GameScreen.Settings, () => { }, "Detail of active audio settings",
                    "Page_Audio", "SettingsFolderHolder");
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
            Add("menu_coop_lobby", GameScreen.CoopLobby, () => GameStateManager.Instance.SetScreen(GameScreen.CoopLobby),
                "FIXTURE: view real lobby without hosting a room", "CoopLobbyCard", "CoopLobbyCard");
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
        private Transform FindUniqueActive(string name, bool required = true)
        {
            var ui = GameUIManager.Instance;
            if (ui == null) throw new InvalidOperationException("Missing UI manager for target: " + name);
            Transform found = null;
            foreach (var t in ui.GetComponentsInChildren<Transform>(false))
                if (t != null && t.name == name)
                {
                    if (found != null) throw new InvalidOperationException("Ambiguous UI target: " + name);
                    found = t;
                }
            if (required && found == null) throw new InvalidOperationException("No active UI target: " + name);
            return found;
        }
        private void Click(string name)
        {
            Canvas.ForceUpdateCanvases();
            var t = FindUniqueActive(name);
            var button = t.GetComponent<Button>();
            if (button == null || !button.IsActive() || !button.IsInteractable()) throw new InvalidOperationException("Button disabled: " + name);
            lastHit = CheckCenterHit(button);
            button.onClick.Invoke();
        }

        internal static string CheckCenterHit(Selectable control)
        {
            var rt = (RectTransform)control.transform;
            var canvas = control.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rt.TransformPoint(rt.rect.center));
            if (point.x < 0 || point.y < 0 || point.x >= Screen.width || point.y >= Screen.height)
                throw new InvalidOperationException("Control center outside screen: " + control.name);
            var events = EventSystem.current;
            if (events == null || events.currentInputModule == null)
                throw new InvalidOperationException("Missing EventSystem/input module");
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = point }, hits);
            var first = hits.Count > 0 ? hits[0].gameObject : null;
            if (first == null || first.GetComponentInParent<Selectable>() != control)
                throw new InvalidOperationException("Control center blocked: " + control.name + "; first=" + (first != null ? first.name : "none"));
            return first.name;
        }

        internal static Rect ScreenBounds(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = min;
            foreach (var corner in corners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void FrameDetailCard()
        {
            Canvas.ForceUpdateCanvases();
            var card = (RectTransform)FindUniqueActive(current.detailCard);
            detailScaler = card.GetComponentInParent<Canvas>().rootCanvas.GetComponent<CanvasScaler>();
            originalReferenceSize = detailScaler.referenceResolution;
            detailScaler.referenceResolution = FramedReferenceSize(card, originalReferenceSize);
        }

        internal static Vector2 FramedReferenceSize(RectTransform card, Vector2 referenceSize)
        {
            var bounds = ScreenBounds(card);
            var half = new Vector2(Screen.width, Screen.height) * 0.5f;
            var extent = bounds.size * 0.5f + new Vector2(Mathf.Abs(bounds.center.x - half.x), Mathf.Abs(bounds.center.y - half.y));
            if (extent.x <= 0f || extent.y <= 0f)
                throw new InvalidOperationException("Empty detail card: " + card.name);
            // Render type at the new canvas density; enlarging the finished PNG would blur the mixer labels.
            float zoom = 0.90f * Mathf.Min(half.x / extent.x, half.y / extent.y);
            return referenceSize / zoom;
        }

        private void RestoreDetailFrame()
        {
            if (detailScaler) detailScaler.referenceResolution = originalReferenceSize;
            detailScaler = null;
        }

        internal static void CheckReviewPanel(GameObject panel)
        {
            if (!panel || !panel.activeInHierarchy) throw new InvalidOperationException("Inactive audio/lobby review panel");
            bool audio = panel.name == "Screen_Settings" || panel.name == "Page_Audio";
            Transform card;
            switch (panel.name)
            {
                case "Screen_Settings": card = panel.transform.Find("SettingsFolderHolder"); break;
                case "Page_Audio": card = panel.transform.parent.parent; break;
                case "Screen_CoopLobby": card = panel.transform.Find("CoopLobbyCard"); break;
                case "CoopLobbyCard": card = panel.transform; break;
                default: throw new InvalidOperationException("Unexpected review panel: " + panel.name);
            }
            if (!card || !card.gameObject.activeInHierarchy) throw new InvalidOperationException("Missing review card: " + panel.name);
            var bounds = ScreenBounds((RectTransform)card);
            if (bounds.width <= 0 || bounds.height <= 0 || bounds.xMin < 0 || bounds.yMin < 0 ||
                bounds.xMax > Screen.width || bounds.yMax > Screen.height)
                throw new InvalidOperationException("Review card clipped: " + card.name);
            if (audio)
            {
                var mixer = card.Find("SettingsCardBoard/Page_Audio/MixerKraftCard");
                var sliders = mixer ? mixer.GetComponentsInChildren<Slider>() : Array.Empty<Slider>();
                if (sliders.Length != 4) throw new InvalidOperationException("Expected four visible mixer channels");
                foreach (var slider in sliders)
                {
                    CheckCenterHit(slider);
                    CheckVisibleText(slider.transform.parent, "Lbl");
                    CheckVisibleText(slider.transform.parent, "ValSticker/Value");
                }
            }
            else
            {
                // These are view-only fixtures in both menu and campaign
                // reviews. A screenshot must not start Steam or LAN discovery.
                if (GameProfile.IsCampaignAudit && (SteamCoopTransport.Instance?.IsSteamAvailable == true ||
                    LanCoopSession.Instance?.HasOpenUdpSocket == true))
                    throw new InvalidOperationException("Offline lobby preview opened a network session");
                CheckVisibleText(card, "LobbyTitle");
                CheckVisibleText(card, "LobbySquadKraft/PlayerSlot_0/PlayerName");
                CheckVisibleText(card, "LobbyLanKraft/LanJoinHdr");
                foreach (var path in new[] { "LobbyLanKraft/Btn_LobbyJoinIp", "Btn_LobbyStartShift", "Btn_LobbyBack" })
                {
                    var target = card.Find(path);
                    if (!target || !target.gameObject.activeInHierarchy) throw new InvalidOperationException("Missing lobby control: " + path);
                    CheckCenterHit(target.GetComponent<Button>());
                }
            }
        }

        internal static void CheckVisibleText(Transform parent, string path)
        {
            var target = parent.Find(path);
            var label = target ? target.GetComponent<Text>() : null;
            if (!label || !label.isActiveAndEnabled || label.canvasRenderer.cull || label.color.a <= 0f ||
                string.IsNullOrWhiteSpace(label.text) || label.cachedTextGenerator.characterCountVisible == 0)
                throw new InvalidOperationException("Missing visible review text: " + path);
        }

        private void RequestScreenshot(string path)
        {
            Canvas.ForceUpdateCanvases();
            if (current.page == "Page_Audio" || current.expected == GameScreen.CoopLobby)
                CheckReviewPanel(FindUniqueActive(current.page).gameObject);
            if (StudioAudioSystem.EnforceReviewSilence() != 0f || AudioListener.volume != 0f)
                throw new InvalidOperationException("Cannot capture an unmuted menu frame");
            ScreenCapture.CaptureScreenshot(path);
        }
        private void Update()
        {
            if (folder != null) StudioAudioSystem.EnforceReviewSilence();
        }
        private void LateUpdate()
        {
            if (folder == null) return;
            report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
            if (finished) return;
            try
            {
                if (report.audioListenerVolume != 0f || playerLog.FirstError != null)
                {
                    Finish(false, "");
                    return;
                }
                double now = Time.realtimeSinceStartupAsDouble;
                double elapsed = now - startTime;
                if (elapsed >= RouteTimeout) throw new TimeoutException($"Menu route exceeded {RouteTimeout}s");
                var state = GameStateManager.Instance;
                var ui = GameUIManager.Instance;
                if (!initialized)
                {
                    if (elapsed >= StartupTimeout)
                        throw new TimeoutException($"MainMenu startup exceeded {StartupTimeout}s (UI={ui != null}, state={state != null})");
                    if (elapsed < 4f || ui == null || state == null || state.CurrentScreen != GameScreen.MainMenu)
                        return;
                    if (!((Screen.width == 1920 && Screen.height == 1080) || (Screen.width == 1280 && Screen.height == 720)))
                        throw new InvalidOperationException("Actual resolution must be 1920x1080 or 1280x720");
                    BuildRoute(); initialized = true;
                }
                if (state == null || ui == null) throw new InvalidOperationException("UI/state manager disappeared during menu route");
                if (phase == Phase.Settle && now >= settleDeadline)
                    throw new TimeoutException($"{current.name} did not settle on {current.expected}/{current.page} within {SettleTimeout}s");
                // Check identity every waiting frame, even before the next filesystem poll.
                if (phase == Phase.Capture) captureGate.CheckIdentity(CurrentCaptureIdentity());
                if (now < nextTime || Time.frameCount < minFrame) return;
                if (phase == Phase.Action)
                {
                    if (steps.Count == 0) { Finish(true, ""); return; }
                    current = steps.Dequeue(); lastHit = "";
                    settleDeadline = now + SettleTimeout;
                    current.run();
                    if (current.detailCard != null) FrameDetailCard();
                    report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
                    if (report.audioListenerVolume != 0f) { Finish(false, ""); return; }
                    phase = Phase.Settle;
                    nextTime = Time.realtimeSinceStartupAsDouble + 0.7; minFrame = Time.frameCount + 4;
                }
                else if (phase == Phase.Settle)
                {
                    Canvas.ForceUpdateCanvases();
                    string identity = CurrentCaptureIdentity(settling: true);
                    if (identity == null) return;
                    pendingShot = Path.Combine(folder, current.name + ".png");
                    if (File.Exists(pendingShot)) throw new InvalidOperationException("Screenshot already exists");
                    captureAttempt1 = Path.Combine(folder, current.name + ".attempt1.png");
                    captureAttempt2 = Path.Combine(folder, current.name + ".attempt2.png");
                    if (File.Exists(captureAttempt1) || File.Exists(captureAttempt2)) throw new InvalidOperationException("Capture attempt already exists");
                    captureTime = Time.realtimeSinceStartupAsDouble; captureFrame = Time.frameCount; captureAttempts = 1;
                    captureGate = new StandalonePngWriteGate(captureTime, identity, Screen.width, Screen.height, captureAttempt1, captureAttempt2);
                    RequestScreenshot(captureAttempt1);
                    Debug.Log("[MenuReviewCapture] Requested " + current.name + " frame=" + captureFrame + " identity=" + identity);
                    phase = Phase.Capture; nextTime = captureTime + 0.1; minFrame = Time.frameCount + 1;
                }
                else
                {
                    string identity = CurrentCaptureIdentity();
                    var decision = captureGate.Observe(now, Time.frameCount, identity);
                    if (decision == StandalonePngWriteGate.Decision.Retry)
                    {
                        RequestScreenshot(captureAttempt2); captureAttempts = 2;
                        Debug.Log("[MenuReviewCapture] Retry " + current.name + " with new attempt path");
                    }
                    if (decision != StandalonePngWriteGate.Decision.Ready)
                    {
                        nextTime = now + 0.1; minFrame = Time.frameCount + 1; return;
                    }
                    // Copy only a complete, stable, identity-bound request to its final name.
                    // A late first attempt can never overwrite this canonical evidence file.
                    captureGate.CheckIdentity(CurrentCaptureIdentity());
                    File.Copy(captureGate.ReadyPath, pendingShot, false);
                    if (current.name == "main_settings_audio")
                        File.Copy(pendingShot, Path.Combine(folder, "menu_main_settings_audio.png"), false);
                    var rows = current.detailCard == null ? report.rows : report.detailViews;
                    rows.Add(new Row { name = current.name, action = current.action, screen = GameStateManager.Instance.CurrentScreen.ToString(), screenshot = pendingShot,
                        width = Screen.width, height = Screen.height, timeScale = Time.timeScale, hitTarget = lastHit, captureIdentity = identity,
                        requestedFrame = captureFrame, completedFrame = Time.frameCount, captureAttempts = captureAttempts,
                        captureWaitSeconds = (float)(Time.realtimeSinceStartupAsDouble - captureTime) });
                    if (current.expected == GameScreen.CoopLobby) Click("Btn_LobbyBack");
                    RestoreDetailFrame();
                    File.WriteAllText(Path.Combine(folder, "menu-review.json"), JsonUtility.ToJson(report, true));
                    phase = Phase.Action;
                }
            }
            catch (Exception ex) { Finish(false, ex.ToString()); }
        }
        private string CurrentCaptureIdentity(bool settling = false)
        {
            var state = GameStateManager.Instance;
            var ui = GameUIManager.Instance;
            if (state == null || ui == null) throw new InvalidOperationException("UI/state manager disappeared during capture");
            if (state.CurrentScreen != current.expected)
            {
                if (settling) return null;
                throw new InvalidOperationException(current.name + " expected " + current.expected + ", got " + state.CurrentScreen);
            }
            Transform page = null;
            if (current.page != null)
            {
                page = FindUniqueActive(current.page, required: !settling);
                if (page == null) return null;
            }
            if (current.expected == GameScreen.Pause && Time.timeScale != 0f) throw new InvalidOperationException("Pause did not freeze time");
            if ((current.expected == GameScreen.Playing || current.expected == GameScreen.Eyecatch) && !state.HasStartedShift)
                throw new InvalidOperationException("Play did not start shift");
            return UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle + "/" + state.GetInstanceID() + "/" + ui.GetInstanceID()
                + "/" + state.CurrentScreen + "/" + state.ScreenChangedFrame + "/" + Screen.width + "x" + Screen.height
                + "/" + (current.page ?? "") + "/" + (page != null ? page.GetInstanceID() : 0);
        }
        private void Finish(bool pass, string error, bool requestQuit = true)
        {
            if (finished) return;
            finished = true;
            RestoreDetailFrame();
            report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
            try { GameProfile.ClearAuditData(); }
            catch (Exception ex) { error += "\nCould not clear temporary audit data: " + ex; }
            playerLog.Stop();
            if (playerLog.FirstError != null) error += "\n" + playerLog.FirstError;
            if (report.audioListenerVolume != 0f)
                error += "\nAudioListener was unmuted during the silent menu review: " + report.audioListenerVolume;
            pass = pass && string.IsNullOrEmpty(error);
            report.status = pass ? "CALLBACK_CAPTURE_PASS" : "FAIL";
            if (!pass)
            {
                var state = GameStateManager.Instance;
                string screen = state != null ? state.CurrentScreen.ToString() : "none";
                report.error = $"step={current?.name ?? "startup"}, phase={phase}, screen={screen}, " +
                    $"frame={Time.frameCount}, elapsed={Time.realtimeSinceStartupAsDouble - startTime:F1}s: {error.Trim()}";
                Debug.LogError("[MenuReview] FAIL " + report.error);
            }
            if (pass && requestQuit)
            {
                // Register last, after startup subscribers. A receipt cannot prove
                // native process termination; the launcher checks the exit code too.
                report.status = "AWAITING_QUIT";
                if (!WriteReceipt()) { Application.Quit(12); return; }
                var pipeline = QualitySettings.renderPipeline;
                int msaa = QualitySettings.antiAliasing;
                Application.quitting += VerifyShutdown;
                Application.Quit(0);
                return;

                void VerifyShutdown()
                {
                    Application.quitting -= VerifyShutdown;
                    report.graphicsStableOnQuit = pipeline && QualitySettings.renderPipeline == pipeline &&
                        QualitySettings.antiAliasing == msaa;
                    if (report.graphicsStableOnQuit) report.status = "CALLBACK_CAPTURE_PASS";
                    else
                    {
                        report.error = "Graphics pipeline or anti-aliasing changed during shutdown";
                        report.status = "FAIL";
                        Debug.LogError("[MenuReview] " + report.error);
                    }
                    WriteReceipt();
                }
            }
            WriteReceipt();
            if (requestQuit) Application.Quit(12);
        }

        private bool WriteReceipt()
        {
            try
            {
                File.WriteAllText(Path.Combine(folder, "menu-review.json"), JsonUtility.ToJson(report, true));
                if (report.status == "CALLBACK_CAPTURE_PASS") Debug.Log("[MenuReview] " + report.status);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[MenuReview] Could not write final receipt: " + ex);
                return false;
            }
        }

        private void OnApplicationQuit()
        {
            if (!finished && !string.IsNullOrEmpty(folder))
                Finish(false, "Player quit before the route completed", false);
        }
    }

    // Unity can report errors from worker threads. Only the main thread touches the receipt.
    internal sealed class StandaloneAuditLog
    {
        private string firstError;
        internal string FirstError => Volatile.Read(ref firstError);
        internal void Start() => Application.logMessageReceivedThreaded += OnLog;
        internal void Stop() => Application.logMessageReceivedThreaded -= OnLog;

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception) return;
            if (FirstError != null) return;
            Interlocked.CompareExchange(ref firstError, $"Player.log {type}: {condition}\n{stackTrace}", null);
        }
    }

    // Pure System.IO helper: exercised by CPU tests without a Unity/player launch.
    internal sealed class StandalonePngWriteGate
    {
        internal enum Decision { Pending, Retry, Ready }
        private readonly double started;
        private readonly string identity;
        private readonly int width, height;
        private readonly string[] paths;
        private readonly long[] lengths = { -1, -1 }, modified = { -1, -1 };
        private readonly double[] stableSince = { -1, -1 };
        private readonly int[] stableFrame = { -1, -1 };
        private bool retried;
        internal string ReadyPath { get; private set; }
        internal StandalonePngWriteGate(double now, string stamp, int w, int h, string first, string retry)
        { started = now; identity = stamp; width = w; height = h; paths = new[] { first, retry }; }
        internal void CheckIdentity(string current)
        { if (current != identity) throw new InvalidOperationException("Screen/page/scene/manager/resolution changed while screenshot was pending"); }
        internal Decision Observe(double now, int frame, string current)
        {
            CheckIdentity(current);
            if (now - started >= 5.0)
                throw new TimeoutException($"Screenshot {Path.GetFileName(paths[0])} did not stabilize within 5s " +
                    $"({width}x{height}, attempts={(retried ? 2 : 1)}, frame={frame})");
            for (int i = 0; i < (retried ? 2 : 1); i++)
            {
                long length, ticks;
                if (!TryCompletePng(paths[i], width, height, out length, out ticks))
                { lengths[i] = -1; modified[i] = -1; stableSince[i] = -1; stableFrame[i] = -1; continue; }
                if (lengths[i] != length || modified[i] != ticks)
                { lengths[i] = length; modified[i] = ticks; stableSince[i] = now; stableFrame[i] = frame; continue; }
                if (now - stableSince[i] >= 0.2 && frame - stableFrame[i] >= 2)
                { ReadyPath = paths[i]; return Decision.Ready; }
            }
            if (!retried && now - started >= 2.0) { retried = true; return Decision.Retry; }
            return Decision.Pending;
        }
        internal static bool TryCompletePng(string path, int width, int height, out long length, out long ticks)
        {
            length = ticks = -1;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    length = stream.Length;
                    if (length < 45) return false;
                    var head = new byte[24]; var tail = new byte[12];
                    if (stream.Read(head, 0, head.Length) != head.Length) return false;
                    stream.Seek(-12, SeekOrigin.End);
                    if (stream.Read(tail, 0, tail.Length) != tail.Length) return false;
                    byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
                    for (int i = 0; i < 8; i++) if (head[i] != signature[i]) return false;
                    if (head[8] != 0 || head[9] != 0 || head[10] != 0 || head[11] != 13 || head[12] != 73 || head[13] != 72 || head[14] != 68 || head[15] != 82) return false;
                    int w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                    int h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                    if (w != width || h != height) return false;
                    byte[] end = { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 };
                    for (int i = 0; i < 12; i++) if (tail[i] != end[i]) return false;
                    // A matching IHDR and IEND alone do not prove an image was written.
                    long endOffset = length - end.Length;
                    stream.Position = 33; // PNG signature and complete IHDR chunk
                    var chunk = new byte[8];
                    bool hasImageData = false;
                    while (stream.Position < endOffset)
                    {
                        if (endOffset - stream.Position < 12 || stream.Read(chunk, 0, chunk.Length) != chunk.Length) return false;
                        int size = (chunk[0] << 24) | (chunk[1] << 16) | (chunk[2] << 8) | chunk[3];
                        if (size < 0 || size > endOffset - stream.Position - 4) return false;
                        if (chunk[4] == 'I' && chunk[5] == 'E' && chunk[6] == 'N' && chunk[7] == 'D') return false;
                        if (chunk[4] == 'I' && chunk[5] == 'D' && chunk[6] == 'A' && chunk[7] == 'T' && size > 0) hasImageData = true;
                        stream.Seek((long)size + 4, SeekOrigin.Current); // skip payload and CRC
                    }
                    if (!hasImageData || stream.Length != length) return false;
                }
                ticks = File.GetLastWriteTimeUtc(path).Ticks;
                return true;
            }
            catch (IOException) { return false; }
        }
    }
}
