// External QA only. Load with Pipeline; do not copy into Assets or a release build.
// Every gameplay action uses synthetic Keyboard/Mouse input. No transform, inventory,
// health, quest, timer, collision, RNG or enemy-state mutation is performed here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class FullCampaignInputDriver : MonoBehaviour
{
    [Serializable] public sealed class StageRecord { public string name, result = "RUNNING", detail; public double started, ended; public int floor, cash; public float health; public Vector3 endPosition; }
    [Serializable] public sealed class Evidence
    {
        public string utc, status = "RUNNING", failure, output, unity, stage;
        public string parentCheckpointSha256, checkpointSha256, checkpointPath;
        public bool resumed, resumeStateMatched;
        public SavedProbe resumeExpected, resumeActual;
        public ResumeComparison resumeComparison;
        public List<ResumeSample> resumeTimeline = new();
        public List<GroundingRecord> grounding = new();
        public PostBossRefillRecord postBossRefill = new();
        public List<LiftVisualRecord> liftVisuals = new();
        public string method = "InputSystem Keyboard/Mouse events; physical controller movement; real interaction ray and weapon fire; no gameplay fixtures";
        public bool depthFlow;
        public int frames, replans, shots, fireFrames, interactions, unexpectedDisplacements, pauseCount, initialPlayCallbacks, defensiveShots, coffeeRefills, baitUses, routeRecoveries;
        public double elapsed, wallElapsed, pausedSeconds, maxFrameMs;
        public List<PlanRecord> plans = new();
        public double maxPlanWorkPerFrameMs;
        public int deferredFrogs;
        public int combatStepSelections, combatStepRecoveries, combatBlockedFrames;
        public double maxCombatQueryMs;
        public int combatPaddingEscapeChecks, combatSightRoutes, combatSightReacquired;
        public float f1BossHpAtFightStart, f1BossHpObserved, f1BossShieldObserved, f1MaxNoDamageSeconds;
        public List<int> floorTransitions = new();
        public List<StageRecord> stages = new();
        public List<string> errors = new(), screenshots = new(), banners = new(), cashAwards = new(), tactics = new();
    }
    [Serializable] public sealed class PlanRecord
    {
        public string target, outcome = "RUNNING";
        public int cells, slices, neighborChecks;
        public double started, wallMs, cpuMs, maxSliceMs;
    }
    public static FullCampaignInputDriver Instance;
    public Evidence report;
    Keyboard keyboard;
    Mouse mouse;
    readonly Stack<IEnumerator> stack = new();
    readonly HashSet<Key> manualKeys = new();
    readonly List<Key> inputKeys = new();
    readonly Dictionary<string, byte[]> saveBackup = new();
    readonly Collider[] overlap = new Collider[96];
    StreamWriter trace;
    Vector3 movement, look;
    Vector2 pointer;
    bool hasLook, fire, mouseClick, combat, closed, planning;
    bool suspended, injectedFire, checkpointing;
    bool postBossObservation;
    double checkpointWallDeadline = double.PositiveInfinity;
    bool walkNeedsReplan, frogNavigationReached;
    bool bossDefensiveFire, combatStepValid;
    Vector3 combatStepGoal, combatProgressAnchor;
    float combatProgressAt, combatNoStepSince = -1, nextCombatNote;
    int combatStrafeSign = 1, lastBossTargetId;
    float nextPaddingEscapeNote;
    float f1SightLostAt = -1, f1LastDamageAt, f1PreviousHp, f1PreviousShield;
    bool f1DamageTracking;
    readonly Dictionary<int, float> frogRetryAfter = new();
    PlanRecord activePlan;
    double planWorkThisFrameMs;
    const double PlanSliceBudgetMs = 4;
    const int PlanSliceNodeLimit = 120, PlanSliceNeighborLimit = 900;
    static double CpuMs => System.Diagnostics.Stopwatch.GetTimestamp() * (1000.0 / System.Diagnostics.Stopwatch.Frequency);
    float segmentSeconds; string parentHash;
    [Serializable] public sealed class SavedProbe { public int CurrentFloor, Cash, OwnedWeaponsMask; public float PlayerHp; public Vector3 PlayerPos; }
    [Serializable] public sealed class ResumeComparison
    {
        public bool floor, cash, ownedWeapons, health, position;
        public float healthDelta, positionDistance;
    }
    [Serializable] public sealed class ResumeSample
    {
        public int frame, sceneHandle, gameInstance;
        public double elapsed;
        public string scene, screen, phase;
        public bool pendingLoad;
        public SavedProbe actual;
    }
    bool observingResume;
    bool settlingForNavigation;
    [Serializable] public sealed class GroundingRecord
    {
        public string reason, result = "WAITING", collisionFlags;
        public double started, ended;
        public int startFrame, endFrame;
        public bool initialGrounded, finalGrounded;
        public Vector3 startPosition, endPosition;
        public string[] supports;
    }
    static readonly System.Reflection.FieldInfo PendingLoadField = typeof(GameSaveSystem).GetField("_pendingLoad", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    static bool NativeLoadPending()
    {
        if (PendingLoadField == null) throw new InvalidOperationException("Native save lifecycle field unavailable; resume cannot be verified");
        return PendingLoadField.GetValue(null) != null;
    }
    SavedProbe ReadLiveResume() => G && P ? new SavedProbe { CurrentFloor = G.CurrentFloor, Cash = G.Cash, OwnedWeaponsMask = G.OwnedWeaponsMask, PlayerHp = P.Health, PlayerPos = P.transform.position } : null;
    void RecordResume(string phase)
    {
        var scene = SceneManager.GetActiveScene();
        report.resumeActual = ReadLiveResume();
        report.resumeTimeline.Add(new ResumeSample { frame = Time.frameCount, elapsed = Wall - wallBegin, sceneHandle = scene.handle, scene = scene.name, screen = G ? G.CurrentScreen.ToString() : "missing", gameInstance = G ? G.GetInstanceID() : 0, pendingLoad = NativeLoadPending(), actual = report.resumeActual, phase = phase });
    }
    static string Hash(byte[] bytes) { using(var sha=System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
    bool economyDefense, handlingDefense;
    VibeCoderNPC[] fieldCoders = Array.Empty<VibeCoderNPC>();
    float nextThreatScan;
    float pauseStarted, pausedAccumulated, wallBegin, lastPauseFlush;
    GameScreen clickScreen;
    GameStateManager observedGame;
    WeaponSystem observedWeapon;
    float begin, stageDeadline, lastFlush, lastShot, nextJump, nextCoffee;
    int lastFloor, previousScene;
    Vector3 previousPosition;
    StageRecord current;
    InputSettings.BackgroundBehavior oldBackground;
#if UNITY_EDITOR
    InputSettings.EditorInputBehaviorInPlayMode oldRouting;
#endif
    List<Vector3> planned;
    string lastRouteFailure;
    F4LaserHazard[] routeLasers = Array.Empty<F4LaserHazard>();
    Floor3Hazard[] routeFarmHazards = Array.Empty<Floor3Hazard>();
    static GameStateManager G => GameStateManager.Instance;
    static PlayerFPSController P => PlayerFPSController.Instance;
    static WeaponSystem W => WeaponSystem.Instance;
    static Floor2Director D2 => Floor2Director.Instance;
    static Floor3Director D3 => Floor3Director.Instance;
    static Floor4Director D4 => Floor4Director.Instance;
    static T[] All<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
    static Component S1(StationKind kind) => All<InteractableStation>().First(s => s.Kind == kind);
    static Component S2(string kind) => All<Floor2InteractableStation>().First(s => s.Kind.ToString() == kind);
    static Component S3(string kind, int index = 0) => All<Floor3Station>().First(s => s.Kind.ToString() == kind && s.Index == index);
    static Component S4(string kind, int index = 0) => All<Floor4Station>().First(s => s.Kind.ToString() == kind && s.Index == index);
    static float Wall => Time.realtimeSinceStartup;
    static float Now => Wall - (Instance ? Instance.pausedAccumulated + (Instance.suspended ? Wall - Instance.pauseStarted : 0f) : 0f);
    static bool IsPaused => G && (G.CurrentScreen == GameScreen.Pause || G.CurrentScreen == GameScreen.Settings);
    static bool WorldInputAllowed => G && P && G.CurrentScreen == GameScreen.Playing && !CampaignLiftTransition.IsActive;

    public static string LaunchBounded(string output, float seconds = 70f, string parentCheckpointSha256 = "")
    {
        if (!Application.isPlaying || !G || !P) throw new InvalidOperationException("Launch in an already running Floor 1 Main Menu.");
        if (SceneManager.GetActiveScene().name != "Floor1_Entropic" || G.CurrentFloor != 1 || G.CurrentScreen != GameScreen.MainMenu || G.HasStartedShift)
            throw new InvalidOperationException("A fresh Floor 1 Main Menu is required; this driver does not reset or load scenes.");
        if (GameObject.Find("FullCampaignInputQA")) throw new InvalidOperationException("QA driver already exists. Stop it before another launch.");
        foreach (string scene in new[] { "Floor1_Entropic", "Floor2_HR", "Floor3_Fintech", "Floor4_Security" })
            if (!Application.CanStreamedLevelBeLoaded(scene)) throw new InvalidOperationException("Required campaign scene is not loadable: " + scene);
        if (typeof(Floor3Director).GetMethod("ConfirmMarketFeed") == null || !Enum.GetNames(typeof(Floor4StationKind)).Contains("EvidenceReplay"))
            throw new InvalidOperationException("GP006 runtime is required for the default depth-flow run");
        var root = new GameObject("FullCampaignInputQA"); Object.DontDestroyOnLoad(root);
        var runner = root.AddComponent<FullCampaignInputDriver>(); Instance = runner;
        runner.segmentSeconds = Mathf.Clamp(seconds, 25f, 100f); runner.parentHash = parentCheckpointSha256 ?? "";
        runner.Setup(output, true);
        return Path.Combine(runner.report.output, "campaign-input-report.json");
    }
    public static string Status() => Instance ? EvidenceJson(Instance.report) : "No active input driver";
    public void StopRun() { Finish("STOPPED", "Stopped by operator"); }
    void Setup(string output, bool depth)
    {
        report = new Evidence { utc = DateTime.UtcNow.ToString("o"), output = Path.GetFullPath(output), unity = Application.unityVersion, depthFlow = depth };
        Directory.CreateDirectory(report.output);
        trace = new StreamWriter(Path.Combine(report.output, "frames.csv"), false);
        trace.WriteLine("frame,realtime,frame_ms,scene,floor,screen,x,y,z,hp,cash,weapon,fire,keys,boss_hp,planning");
        string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
        foreach (string file in new[] { save, save + ".bak", save + ".tmp" }) saveBackup[file] = File.Exists(file) ? File.ReadAllBytes(file) : null;
        oldBackground = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
        InputSystem.EnableDevice(keyboard); InputSystem.EnableDevice(mouse); keyboard.MakeCurrent(); mouse.MakeCurrent();
        InputSystem.onBeforeUpdate += Inject;
        Application.logMessageReceived += OnLog;
        begin = Now; wallBegin = Wall; stageDeadline = Now + 30;
        report.resumed = !string.IsNullOrEmpty(parentHash); report.parentCheckpointSha256=parentHash;
        stack.Push(BoundedCampaign()); Save();
    }
    void OnLog(string message, string traceText, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            if (report.errors.Count < 40) report.errors.Add(message + "\n" + traceText);
    }
    void Observe()
    {
        if (observedGame != G)
        {
            if (observedGame) { observedGame.OnBannerRequested -= Banner; observedGame.OnCashEarned -= Cash; }
            observedGame = G;
            if (observedGame) { observedGame.OnBannerRequested += Banner; observedGame.OnCashEarned += Cash; }
        }
        if (observedWeapon != W)
        {
            if (observedWeapon) observedWeapon.OnWeaponFired -= Fired;
            observedWeapon = W;
            if (observedWeapon) observedWeapon.OnWeaponFired += Fired;
        }
    }
    void Banner(string text, float duration)
    { if (report.banners.Count < 400) report.banners.Add((Now - begin).ToString("F2", CultureInfo.InvariantCulture) + ": " + text); }
    void Cash(int amount, string reason)
    { report.cashAwards.Add((Now - begin).ToString("F2", CultureInfo.InvariantCulture) + ": " + amount + " " + reason); }
    void Fired(WeaponType weapon, Vector3 origin, Vector3 direction) { report.shots++; if (handlingDefense || bossDefensiveFire) report.defensiveShots++; }
    float BossHp() => G.CurrentFloor == 1 ? (ElevatorBossController.Instance ? ElevatorBossController.Instance.Hp : 0)
        : G.CurrentFloor == 2 ? (D2 && D2.Boss ? D2.Boss.Health : 0)
        : G.CurrentFloor == 3 ? (D3 && D3.Boss ? D3.Boss.Health : 0) : (D4 && D4.Boss ? D4.Boss.Health : 0);
    void Inject()
    {
        if (closed || keyboard == null || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        keyboard.MakeCurrent(); mouse.MakeCurrent(); inputKeys.Clear();
        bool worldInput = WorldInputAllowed;
        if (worldInput) inputKeys.AddRange(manualKeys);
        else if (checkpointing && IsPaused) inputKeys.AddRange(manualKeys.Where(k => k == Key.Escape));
        else if (G && !IsPaused && !CampaignLiftTransition.IsActive)
        {
            if (G.CurrentScreen == GameScreen.Eyecatch || G.CurrentScreen == GameScreen.IntroComic)
                inputKeys.AddRange(manualKeys.Where(k => k == Key.Space || k == Key.Escape));
            else if (G.CurrentScreen == GameScreen.SolderingMinigame)
                inputKeys.AddRange(manualKeys.Where(k => k >= Key.Digit1 && k <= Key.Digit4));
        }
        Vector2 delta = Vector2.zero;
        if (worldInput)
        {
            if (movement.sqrMagnitude > .001f)
            {
                Vector3 dir = movement.normalized;
                float forward = Vector3.Dot(dir, P.transform.forward), right = Vector3.Dot(dir, P.transform.right);
                if (forward > .3f) inputKeys.Add(Key.W); else if (forward < -.3f) inputKeys.Add(Key.S);
                if (right > .3f) inputKeys.Add(Key.D); else if (right < -.3f) inputKeys.Add(Key.A);
            }
            if (hasLook)
            {
                Vector3 dir = look - P.PlayerCamera.transform.position;
                float desiredYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                float desiredPitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
                float yaw = Mathf.DeltaAngle(P.transform.eulerAngles.y, desiredYaw);
                float pitch = Mathf.DeltaAngle(P.CameraPivot.localEulerAngles.x, desiredPitch);
                float scale = Mathf.Max(.03f, P.MouseSensitivity * .1f);
                delta = new Vector2(Mathf.Clamp(yaw, -12, 12), -Mathf.Clamp(pitch, -12, 12)) / scale;
            }
            if (!postBossObservation && P.Health < (economyDefense ? 79 : 68) && G.CoffeeCharges > 0 && Now > nextCoffee) { inputKeys.Add(Key.H); nextCoffee = Now + 1; }
            if (combat && !settlingForNavigation && P.IsGrounded && Now > nextJump) { inputKeys.Add(Key.Space); nextJump = Now + .9f; }
            if (fire && W && W.EquippedWeapon == WeaponType.MicroUzi && W.UziAmmo == 0 && !W.IsReloading) inputKeys.Add(Key.R);
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(inputKeys.ToArray()));
        bool uiClick = mouseClick && G && (!IsPaused || checkpointing) && !CampaignLiftTransition.IsActive && G.CurrentScreen == clickScreen;
        injectedFire = fire && worldInput;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = delta, position = pointer }.WithButton(MouseButton.Left, injectedFire || uiClick));
    }
    void Update()
    {
        if (closed || report == null) return;
        try
        {
            Observe();
            if (IsPaused && !suspended) { pauseStarted = Wall; suspended = true; report.pauseCount++; }
            else if (!IsPaused && suspended) { pausedAccumulated += Wall - pauseStarted; suspended = false; }
            report.frames++; report.elapsed = Now - begin; report.wallElapsed = Wall - wallBegin;
            report.pausedSeconds = pausedAccumulated + (suspended ? Wall - pauseStarted : 0);
            if (observingResume) RecordResume("Update");
            report.maxFrameMs = Math.Max(report.maxFrameMs, Time.unscaledDeltaTime * 1000);
            if (G && P)
            {
                int scene = SceneManager.GetActiveScene().handle;
                if (G.CurrentFloor != lastFloor && (!report.resumed || report.resumeStateMatched)) { lastFloor = G.CurrentFloor; report.floorTransitions.Add(lastFloor); Shot("arrival-" + lastFloor); }
                if ((!report.resumed || report.resumeStateMatched) && scene == previousScene && previousPosition != Vector3.zero && Vector3.Distance(previousPosition, P.transform.position) > 6 && G.CurrentScreen == GameScreen.Playing)
                    report.unexpectedDisplacements++;
                previousScene = scene; previousPosition = P.transform.position;
                var p = P.transform.position;
                trace.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:F3},{2:F3},{3},{4},{5},{6:F3},{7:F3},{8:F3},{9:F2},{10},{11},{12},{13},{14:F2},{15}",
                    Time.frameCount, Now - begin, Time.unscaledDeltaTime * 1000, scene, G.CurrentFloor, G.CurrentScreen, p.x, p.y, p.z, P.Health, G.Cash, W ? W.EquippedWeapon.ToString() : "", injectedFire ? 1 : 0, string.Join("+", inputKeys), BossHp(), planning ? 1 : 0));
                if (G.CurrentScreen == GameScreen.Knockout) throw new InvalidOperationException("Player was knocked out during " + report.stage + "; run is not silently restarted.");
            }
            if (report.errors.Count > 0) throw new InvalidOperationException("Runtime error: " + report.errors[0]);
            if (Now > stageDeadline) throw new TimeoutException("Stage deadline: " + report.stage);
            if (checkpointing && Wall > checkpointWallDeadline) throw new TimeoutException("Native Pause/Save wall deadline");
            if (Wall-wallBegin > segmentSeconds+18f) throw new TimeoutException("Bounded session could not reach a safe authored checkpoint");
            if (!checkpointing && Wall-wallBegin >= segmentSeconds && G && G.CurrentScreen==GameScreen.Playing && !CampaignLiftTransition.IsActive
                && (!BossIntroCutsceneController.Instance || !BossIntroCutsceneController.Instance.IsPlaying))
            {
                BeginCheckpoint();
                stack.Clear();stack.Push(Checkpoint());
            }
            if (Now > lastFlush + 1) { lastFlush = Now; Save(); trace.Flush(); }
            if (suspended && !checkpointing)
            {
                if (Wall > lastPauseFlush + 1) { lastPauseFlush = Wall; Save(); trace.Flush(); }
                return; // Neutral input, no coroutine or deadline advancement while paused.
            }
            planWorkThisFrameMs = 0;
            // Advance nested IEnumerator routines without Editor-only pumping or time overrides.
            for (int operations = 0; operations < 100 && stack.Count > 0; operations++)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                break;
            }
            if (stack.Count == 0 && !closed) Finish(G && G.CurrentFloor==4 && G.CurrentScreen==GameScreen.Victory ? "CAMPAIGN_FINAL_REACHED" : "FAIL", G && G.CurrentFloor==4 && G.CurrentScreen==GameScreen.Victory ? null : "Unexpected empty bounded driver stack");
        }
        catch (Exception ex) { Finish("FAIL", ex.ToString()); }
    }
    [Serializable] public sealed class LiftVisualRecord
    {
        public string phase, nativeStage, text, snapshotPath, captureSource;
        public int frame, floor;
        public float stageTime;
        public List<string> pngs = new();
        public List<int> widths = new(), heights = new();
        public double captureWallMs;
    }
    bool liftCaptureArmed;
    readonly HashSet<string> liftCapturedStages = new();
    static readonly System.Reflection.BindingFlags LiftReadFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    void LateUpdate()
    {
        if (!liftCaptureArmed || closed) return;
        try
        {
            var root = GameObject.Find("CampaignLiftTransition");
            if (!root) return;
            var lift = root.GetComponent<CampaignLiftTransition>();
            if (!lift || !CampaignLiftTransition.IsActive) throw new InvalidOperationException("Lift observation requires actual native component");
            string stage = typeof(CampaignLiftTransition).GetField("_stage", LiftReadFlags).GetValue(lift).ToString();
            float stageTime = (float)typeof(CampaignLiftTransition).GetField("_time", LiftReadFlags).GetValue(lift);
            string phase = stage == "Closing" && stageTime >= .2f ? "departure"
                : stage == "Moving" && stageTime >= 1f ? "moving"
                : stage == "Opening" && stageTime >= .25f ? "arrival" : null;
            if (phase == null || liftCapturedStages.Contains(phase)) return;
            var label = root.GetComponentsInChildren<TMPro.TextMeshPro>(true).Single(t => t.name == "CabinFloorIndicator");
            var camera = root.GetComponentsInChildren<Camera>(true).Single(t => t.name == "LiftPassengerCamera");
            string expected = phase == "departure" ? "02" : phase == "moving" ? "↑  03" : "03";
            if (label.text != expected || Mathf.Abs(label.transform.localPosition.z + 4.374f) > .0001f)
                throw new InvalidOperationException("Native lift indicator source/text differs from frozen review contract");
            // Read only: a genuine rendered TMP mesh must have reached this native frame already.
            var glyphText = new string(label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c => c.isVisible).Select(c => c.character).ToArray());
            if (glyphText != expected.Replace(" ", "")) return;
            var nativePanelSnapshot = ReadNativeIndicator();
            var record = new LiftVisualRecord { phase = phase, nativeStage = stage, frame = Time.frameCount, floor = G.CurrentFloor, stageTime = stageTime, text = label.text, captureSource = "native LiftPassengerCamera rendered by installed Pipeline at requested resolution; overlay=false; no scaled screenshot" };
            double started = CpuMs;
            var captureType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Pipeline.Editor.Commands.Capture.CaptureCommands")).FirstOrDefault(t => t != null);
            var method = captureType?.GetMethod("CaptureGameView", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (method == null || method.GetParameters().Length != 8) throw new InvalidOperationException("Installed Pipeline camera capture contract unavailable");
            var beforePosition = camera.transform.position; var beforeRotation = camera.transform.rotation; var beforeTarget = camera.targetTexture;
            foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(1280,720) })
            {
                string path = Path.Combine(report.output, "lift-" + phase + "-" + size.x + "x" + size.y + ".png");
                var result = method.Invoke(null, new object[] { size.x, size.y, "LiftPassengerCamera", path, false, 0, "camera", "false" });
                var type = result.GetType();
                if ((int)type.GetProperty("Width").GetValue(result) != size.x || (int)type.GetProperty("Height").GetValue(result) != size.y
                    || (string)type.GetProperty("Source").GetValue(result) != "camera:LiftPassengerCamera" || !File.Exists(path))
                    throw new InvalidOperationException("Native lift capture did not produce requested camera output");
                if (camera.targetTexture != beforeTarget || camera.transform.position != beforePosition || camera.transform.rotation != beforeRotation)
                    throw new InvalidOperationException("Pipeline review capture failed to restore native camera state");
                record.pngs.Add(path);record.widths.Add(size.x);record.heights.Add(size.y);report.screenshots.Add(path);
            }
            record.snapshotPath = Path.Combine(report.output,"lift-"+phase+"-read-indicator.json");
            File.WriteAllText(record.snapshotPath, Newtonsoft.Json.JsonConvert.SerializeObject(nativePanelSnapshot, Newtonsoft.Json.Formatting.Indented));
            record.captureWallMs = CpuMs-started;
            report.liftVisuals.Add(record);liftCapturedStages.Add(phase);Save();
        }
        catch (Exception ex) { Finish("FAIL", "Native lift visual observation: " + ex); }
    }

    object ReadNativeIndicator()
    {
var root = UnityEngine.GameObject.Find("CampaignLiftTransition");
if (!root) throw new System.InvalidOperationException("No native CampaignLiftTransition is active; do not construct a fixture");
var label = root.GetComponentsInChildren<TMPro.TextMeshPro>(true).Single(t => t.name == "CabinFloorIndicator");
var camera = root.GetComponentsInChildren<UnityEngine.Camera>(true).Single(t => t.name == "LiftPassengerCamera");
var panel = root.GetComponentsInChildren<UnityEngine.Transform>(true).Single(t => t.name == "CabinFloorDisplay");
var face = root.GetComponentsInChildren<UnityEngine.Transform>(true).Single(t => t.name == "CabinFloorDisplayFace");
var controls = root.transform.Find("prop_elevator_cabin_panel");
var facade = root.transform.Find("elevator_lobby_facade");
if (!controls || !facade) throw new System.InvalidOperationException("Native authored lift fixtures absent");
var frameMesh = panel.GetComponent<UnityEngine.MeshFilter>().sharedMesh;
var faceMesh = face.GetComponent<UnityEngine.MeshFilter>().sharedMesh;
var frameRenderer = panel.GetComponent<UnityEngine.MeshRenderer>();
var faceRenderer = face.GetComponent<UnityEngine.MeshRenderer>();
var sourceFace = facade.GetComponentsInChildren<UnityEngine.MeshFilter>(true).Single(f => f.name.EndsWith("_marquee", System.StringComparison.Ordinal)).sharedMesh;
var controlMaterials = controls.GetComponentsInChildren<UnityEngine.Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
UnityEngine.Material Finish(string name) => controlMaterials.Single(m => m.name.StartsWith(name, System.StringComparison.Ordinal));
float[] V(UnityEngine.Vector3 v) => new[] { v.x, v.y, v.z };
float[] Q(UnityEngine.Quaternion q) => new[] { q.x, q.y, q.z, q.w };
bool Near(UnityEngine.Vector3 a, UnityEngine.Vector3 b) => UnityEngine.Vector3.Distance(a,b)<.00015f;
void Require(bool condition, string message) { if (!condition) throw new System.InvalidOperationException("Native panel contract: "+message); }
Require(panel.parent == root.transform && face.parent == panel && label.transform.parent == root.transform, "fixture hierarchy");
Require(Near(panel.localPosition,new UnityEngine.Vector3(0,2.66f,-4.408f)) && Near(panel.localScale,UnityEngine.Vector3.one) && UnityEngine.Quaternion.Angle(panel.localRotation,UnityEngine.Quaternion.identity)<.001f, "panel mounting transform");
Require(Near(label.transform.localPosition,new UnityEngine.Vector3(0,2.66f,-4.374f)) && UnityEngine.Quaternion.Angle(label.transform.localRotation,UnityEngine.Quaternion.Euler(0,180,0))<.001f, "label transform");
Require(frameMesh && frameMesh.subMeshCount==2 && Near(frameMesh.bounds.size,new UnityEngine.Vector3(.72f,.20f,.032f)) && Near(frameMesh.bounds.center,new UnityEngine.Vector3(0,0,.016f)), "enclosure dimensions");
Require(frameMesh.GetIndexCount(0)+frameMesh.GetIndexCount(1)==144, "enclosure triangle count");
Require(faceMesh == sourceFace && UnityEngine.Quaternion.Angle(face.localRotation,UnityEngine.Quaternion.identity)<.001f, "authored face mesh identity/orientation");
var faceCenter = root.transform.InverseTransformPoint(face.TransformPoint(faceMesh.bounds.center));
var faceSize = UnityEngine.Vector3.Scale(faceMesh.bounds.size,face.localScale);
Require(Near(faceCenter,new UnityEngine.Vector3(0,2.66f,-4.378f)) && Near(faceSize,new UnityEngine.Vector3(.696f,.176f,0)), "recessed display face bounds");
Require(frameRenderer.enabled && faceRenderer.enabled && frameRenderer.sharedMaterials.Length==2 && frameRenderer.sharedMaterials[0]==Finish("mat_cabin_steel") && frameRenderer.sharedMaterials[1]==Finish("mat_cabin_brass") && faceRenderer.sharedMaterial==Finish("mat_cabin_dark"), "existing CAD material identity");
Require(root.GetComponentsInChildren<UnityEngine.Collider>(true).All(c=>!c.enabled), "cabinet collider remains disabled");
var font = label.font;
Require(font && font.name=="Lift Onest Bold" && font.faceInfo.familyName=="Onest" && UnityEngine.Mathf.Abs(font.faceInfo.scale-1)<.0001f, "explicit Onest font asset");
Require(font.atlasPopulationMode==TMPro.AtlasPopulationMode.Static && !font.isMultiAtlasTexturesEnabled && font.atlasTextures.Length==1 && font.atlasTextures[0].width==512 && font.atlasTextures[0].height==512, "single frozen 512 atlas");
Require(UnityEngine.Mathf.Abs(label.fontSize-1.4f)<.0001f && !label.isOrthographic && !label.enableAutoSizing && label.alignment==TMPro.TextAlignmentOptions.Midline && label.textWrappingMode==TMPro.TextWrappingModes.NoWrap, "world typography settings");
Require(Near(label.rectTransform.sizeDelta,new UnityEngine.Vector3(.64f,.148f,0)), "label rectangle");
var requiredGlyphs = new System.Collections.Generic.List<object>();
foreach (char character in "0123456789\u2191 ")
{
    Require(font.characterLookupTable.ContainsKey(character), "required glyph absent: U+"+((int)character).ToString("X4"));
    var entry=font.characterLookupTable[character]; var m=entry.glyph.metrics;
    requiredGlyphs.Add(new { unicode=(int)character, glyphIndex=entry.glyphIndex, metrics=new[]{m.width,m.height,m.horizontalBearingX,m.horizontalBearingY,m.horizontalAdvance}, atlasIndex=entry.glyph.atlasIndex });
}
var glyphs = new System.Collections.Generic.List<object>();
for (int i = 0; i < label.textInfo.characterCount; i++)
{
    var ch = label.textInfo.characterInfo[i];
    if (!ch.isVisible) continue;
    Require(ch.fontAsset==font && font.characterLookupTable.ContainsKey(ch.character) && ch.textElement.glyphIndex==font.characterLookupTable[ch.character].glyphIndex, "visible fallback glyph");
    var local = new[] { ch.bottomLeft, ch.topLeft, ch.topRight, ch.bottomRight };
    var inPanel=local.Select(v=>panel.InverseTransformPoint(label.transform.TransformPoint(v))).ToArray();
    Require(inPanel.All(v=>UnityEngine.Mathf.Abs(v.x)<.348f && UnityEngine.Mathf.Abs(v.y)<.088f && UnityEngine.Mathf.Abs(v.z-.034f)<.0002f), "glyph bounding quad leaves physical aperture");
    glyphs.Add(new { character = ch.character.ToString(), local = local.Select(V).ToArray(), panelLocal=inPanel.Select(V).ToArray(),
        screen = local.Select(v => V(camera.WorldToScreenPoint(label.transform.TransformPoint(v)))).ToArray(),
        viewport = local.Select(v => V(camera.WorldToViewportPoint(label.transform.TransformPoint(v)))).ToArray() });
}
Require(glyphs.Count>0,"TMP geometry not populated");
object MaterialRead(UnityEngine.Material m) => new { name=m.name, instance=m.GetInstanceID(), shader=m.shader.name,
    baseColor=m.HasProperty("_BaseColor")?new[]{m.GetColor("_BaseColor").r,m.GetColor("_BaseColor").g,m.GetColor("_BaseColor").b,m.GetColor("_BaseColor").a}:null,
    metallic=m.HasProperty("_Metallic")?(float?)m.GetFloat("_Metallic"):null,
    smoothness=m.HasProperty("_Smoothness")?(float?)m.GetFloat("_Smoothness"):null };
return new {
    status = "READ_ONLY_NATIVE_LIFT_PANEL_V2_CONTRACT_PASS", frame = UnityEngine.Time.frameCount,
    width = UnityEngine.Screen.width, height = UnityEngine.Screen.height,
    projectionContext="screen/viewport readback uses restored native camera aspect; six PNG captures use explicitly requested 16:9 targets",
    text = label.text, labelLocal = V(label.transform.localPosition), labelRotation = Q(label.transform.localRotation),
    fontSize = label.fontSize, rect = new[] { label.rectTransform.sizeDelta.x, label.rectTransform.sizeDelta.y },
    cameraLocal = V(camera.transform.localPosition), fov = camera.fieldOfView, cameraAspect=camera.aspect, glyphs,
    panel=new { local=V(panel.localPosition), dimensions=V(frameMesh.bounds.size), center=V(frameMesh.bounds.center), triangles=(frameMesh.GetIndexCount(0)+frameMesh.GetIndexCount(1))/3,
        materials=frameRenderer.sharedMaterials.Select(MaterialRead).ToArray(), backingClearanceGeometricPriorM=.002f },
    face=new { centerRootLocal=V(faceCenter), size=V(faceSize), sharedAuthoredMesh=faceMesh==sourceFace, material=MaterialRead(faceRenderer.sharedMaterial) },
    font=new { name=font.name, family=font.faceInfo.familyName, internalStyle=font.faceInfo.styleName, scale=font.faceInfo.scale,
        pointSize=font.faceInfo.pointSize, population=font.atlasPopulationMode.ToString(), atlasCount=font.atlasTextures.Length,
        atlasSizes=font.atlasTextures.Select(t=>new[]{t.width,t.height}).ToArray(), requiredGlyphs,
        sourceFile=font.sourceFontFile?font.sourceFontFile.name:null,
        sourceNote="Onest-Bold TTF has static weight700 and internal style Regular. Source SHA guarded externally. Static atlas clears sourceFontFile in Editor." },
    anchors = root.GetComponentsInChildren<UnityEngine.Transform>(true).Where(t => t.parent == root.transform)
        .Select(t => new { name = t.name, local = V(t.localPosition), rotation = Q(t.localRotation), scale = V(t.localScale) }).ToArray(),
    colliders = root.GetComponentsInChildren<UnityEngine.Collider>(true)
        .Select(c => new { name = c.name, type = c.GetType().Name, enabled = c.enabled, trigger = c.isTrigger,
            center = V(c.bounds.center), size = V(c.bounds.size) }).ToArray()
};

    }
    void Shot(string name, bool force = false)
    {
        if (!force && Now < lastShot + .3f) return; lastShot = Now;
        string file = Path.Combine(report.output, report.frames.ToString("D7") + "-" + name + ".png");
        ScreenCapture.CaptureScreenshot(file); report.screenshots.Add(file);
    }
    // Pipeline eval types live in a dynamic assembly. Unity's field serializer omits
    // nested DTO fields there; serialize the actual public data fields explicitly.
    public static string EvidenceJson(object value)
    {
        if (value == null) return "null";
        if (value is string text)
        {
            var escaped = new System.Text.StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '\"' || c == '\\') escaped.Append('\\').Append(c);
                else if (char.IsControl(c) || char.IsSurrogate(c)) escaped.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else escaped.Append(c);
            }
            return escaped.Append('\"').ToString();
        }
        if (value is bool flag) return flag ? "true" : "false";
        if (value is float f)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) throw new InvalidOperationException("Non-finite evidence float");
            return f.ToString("R", CultureInfo.InvariantCulture);
        }
        if (value is double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) throw new InvalidOperationException("Non-finite evidence double");
            return d.ToString("R", CultureInfo.InvariantCulture);
        }
        if (value is int || value is long || value is uint || value is ulong || value is short || value is ushort || value is byte || value is sbyte || value is decimal)
            return ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture);
        if (value is IEnumerable sequence)
        {
            var items = new List<string>();
            foreach (var item in sequence) items.Add(EvidenceJson(item));
            return "[" + string.Join(",", items) + "]";
        }
        var fields = value.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        if (fields.Length == 0) throw new InvalidOperationException("Unsupported evidence type: " + value.GetType().FullName);
        return "{" + string.Join(",", fields.Select(field => EvidenceJson(field.Name) + ":" + EvidenceJson(field.GetValue(value)))) + "}";
    }
    void Save() => File.WriteAllText(Path.Combine(report.output, "campaign-input-report.json"), EvidenceJson(report));
    void Finish(string status, string reason)
    {
        if (closed) return; closed = true; report.status = status; report.failure = reason;
        EndPlan("RUN_ENDED_" + status);
        if (current != null && current.result == "RUNNING") { current.result = status; current.detail = reason; current.ended = Now - begin; }
        movement = Vector3.zero; fire = combat = mouseClick = false; manualKeys.Clear();
        Shot(status.ToLowerInvariant()); InputSystem.onBeforeUpdate -= Inject; Application.logMessageReceived -= OnLog;
        if (observedGame) { observedGame.OnBannerRequested -= Banner; observedGame.OnCashEarned -= Cash; }
        if (observedWeapon) observedWeapon.OnWeaponFired -= Fired;
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
        if (mouse != null) InputSystem.RemoveDevice(mouse);
        InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
#endif
        foreach (var f in saveBackup) { if (f.Value != null) File.WriteAllBytes(f.Key, f.Value); else if (File.Exists(f.Key)) File.Delete(f.Key); }
        trace?.Flush(); trace?.Dispose(); Save();
        // Keep evidence component available for Status and the final world visible for inspection.
    }
    void OnDestroy() { if (!closed && report != null) Finish("STOPPED", "QA object destroyed"); }
    IEnumerator Stage(string name, float seconds, IEnumerator body)
    {
        report.stage = name; stageDeadline = Now + seconds;
        current = new StageRecord { name = name, started = Now - begin, floor = G ? G.CurrentFloor : 0 };
        report.stages.Add(current); Save(); Shot("stage-" + report.stages.Count);
        yield return body;
        movement = Vector3.zero; fire = combat = false;
        current.result = "PASS"; current.ended = Now - begin; current.cash = G.Cash; current.health = P.Health; current.endPosition = P.transform.position;
        Save(); Shot("done-" + report.stages.Count);
    }
    IEnumerator Wait(float seconds) { float end = Now + seconds; while (Now < end) yield return null; }
    IEnumerator SettleForNavigation(string reason)
    {
        var cc = P.GetComponent<CharacterController>();
        var record = new GroundingRecord { reason = reason, started = Now - begin, startFrame = Time.frameCount, initialGrounded = P.IsGrounded, startPosition = P.transform.position, collisionFlags = cc.collisionFlags.ToString(), supports = Physics.RaycastAll(P.transform.position + Vector3.up * .2f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore).Where(hit => !Own(hit.collider)).OrderBy(hit => hit.distance).Take(6).Select(hit => hit.collider.name + "@y=" + hit.point.y.ToString("R", CultureInfo.InvariantCulture)).ToArray() };
        report.grounding.Add(record);
        settlingForNavigation = true; movement = Vector3.zero; fire = false;
        float deadline = Now + 3f; int groundedFrames = 0;
        // A neutral frame first drains already-queued synthetic jump/movement input.
        yield return null;
        while (groundedFrames < 2)
        {
            record.finalGrounded = P.IsGrounded; record.endPosition = P.transform.position;
            record.endFrame = Time.frameCount; record.ended = Now - begin;
            if (Now > deadline)
            {
                record.result = "TIMEOUT"; settlingForNavigation = false;
                throw new TimeoutException("Native grounding did not settle within3s: " + reason + "; position=" + P.transform.position + "; grounded=" + P.IsGrounded);
            }
            groundedFrames = P.IsGrounded ? groundedFrames + 1 : 0;
            movement = Vector3.zero; fire = false;
            if (groundedFrames < 2) yield return null;
        }
        settlingForNavigation = false; record.result = "GROUNDED";
    }
    IEnumerator Until(Func<bool> condition, float timeout, string label)
    { float end = Now + timeout; while (!condition()) { if (Now > end) throw new TimeoutException(label); yield return null; } }
    IEnumerator Press(Key key)
    { manualKeys.Add(key); yield return null; manualKeys.Remove(key); yield return null; yield return null; }
    static Bounds BoundsOf(Component target)
    {
        var c = target.GetComponent<Collider>() ?? target.GetComponentInChildren<Collider>();
        if (c) return c.bounds;
        var r = target.GetComponentInChildren<Renderer>();
        return r ? r.bounds : new Bounds(target.transform.position + Vector3.up, Vector3.one);
    }
    IEnumerator Click(string name, bool initialPlay = false)
    {
        movement = Vector3.zero; fire = false; mouseClick = false;
        var button = All<Button>().FirstOrDefault(b => b.name == name && b.isActiveAndEnabled && b.interactable);
        if (!button) throw new InvalidOperationException("No usable UI button: " + name);
        if (initialPlay)
        {
            if (name != "Btn_Play" || report.initialPlayCallbacks != 0 || G.CurrentScreen != GameScreen.MainMenu || G.HasStartedShift)
                throw new InvalidOperationException("Only one initial fresh-menu Btn_Play callback is authorized");
            report.initialPlayCallbacks++; button.onClick.Invoke(); yield return null; yield break;
        }
        clickScreen = G.CurrentScreen;
        var rect = (RectTransform)button.transform; var canvas = button.GetComponentInParent<Canvas>();
        pointer = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center));
        mouseClick = false; yield return null; yield return null;
        mouseClick = true; yield return null;
        mouseClick = false; yield return null; yield return null;
    }
    bool Own(Collider c) => c.transform.IsChildOf(P.transform);
    bool Clear(Vector3 foot)
    {
        foreach (var laser in routeLasers)
        {
            if (!laser || !laser.isActiveAndEnabled || !D4 || (D4.LaserMask & (1 << laser.Index)) != 0 || !laser.BeamStart || !laser.BeamEnd) continue;
            Vector3 a = laser.BeamStart.position, b = laser.BeamEnd.position;
            if (Mathf.Max(a.y, b.y) < foot.y || Mathf.Min(a.y, b.y) > foot.y + P.StandHeight) continue;
            a.y = b.y = foot.y; Vector3 segment = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(foot - a, segment) / Mathf.Max(.001f, segment.sqrMagnitude));
            if ((foot - (a + segment * t)).sqrMagnitude < .58f * .58f) return false;
        }
        foreach (var hazard in routeFarmHazards)
        {
            if (!hazard || !hazard.isActiveAndEnabled || !hazard.Area || !D3) continue;
            bool active = hazard.Kind == Floor3HazardKind.LiveCable ? !D3.PowerOnline : (D3.CoolingMask & (1 << hazard.BranchIndex)) != 0;
            var bounds = hazard.Area.bounds; bounds.Expand(new Vector3(.8f, 0, .8f));
            if (active && bounds.Contains(foot + Vector3.up * .15f)) return false;
        }
        var cc = P.GetComponent<CharacterController>(); float r = cc.radius + .03f;
        int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * (r + .08f), foot + Vector3.up * (cc.height - r), r, overlap, ~0, QueryTriggerInteraction.Ignore);
        if (n == overlap.Length) return false;
        for (int i = 0; i < n; i++) if (!Own(overlap[i])) return false;
        return Physics.RaycastAll(foot + Vector3.up * .18f, Vector3.down, .45f, ~0, QueryTriggerInteraction.Ignore).Any(h => !Own(h.collider) && h.normal.y > .7f);
    }
    bool Edge(Vector3 from, Vector3 to)
    {
        var cc = P.GetComponent<CharacterController>(); float r = cc.radius + .015f; Vector3 delta = to - from; delta.y = 0;
        return !Physics.CapsuleCastAll(from + Vector3.up * (r + .08f), from + Vector3.up * (cc.height - r), r, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore).Any(h => !Own(h.collider));
    }
    bool Visible(Vector3 foot, Component target, float reach, out Vector3 focus, bool interaction = true)
    {
        var b = BoundsOf(target); Vector3 top = b.center; top.y = b.max.y - .04f;
        foreach (Vector3 point in new[] { b.center, top, top + Vector3.right * b.extents.x * .65f, top - Vector3.right * b.extents.x * .65f })
        {
            Vector3 eye = foot + Vector3.up * P.StandEyeY, delta = point - eye;
            if (delta.sqrMagnitude < reach * reach && P.WorldRay(new Ray(eye, delta.normalized), reach + .1f, out var hit,
                interaction ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(target.transform))
            { focus = point; return true; }
        }
        focus = b.center; return false;
    }
    void RecordPlanSlice(double started)
    {
        if (activePlan == null) return;
        double ms = CpuMs - started;
        activePlan.cpuMs += ms; activePlan.slices++;
        activePlan.maxSliceMs = Math.Max(activePlan.maxSliceMs, ms);
        planWorkThisFrameMs += ms;
        report.maxPlanWorkPerFrameMs = Math.Max(report.maxPlanWorkPerFrameMs, planWorkThisFrameMs);
    }
    void EndPlan(string outcome)
    {
        planning = false;
        if (activePlan == null) return;
        activePlan.outcome = outcome; activePlan.wallMs = (Now - begin - activePlan.started) * 1000;
        activePlan = null;
    }
    IEnumerator Plan(Component target, float reach, bool interaction, Vector3? pointGoal = null,
        int cellLimit = int.MaxValue, float deadline = float.PositiveInfinity, bool combatRoute = false)
    {
        if (planWorkThisFrameMs >= PlanSliceBudgetMs) yield return null;
        planning = true; planned = null;
        activePlan = new PlanRecord { target = target ? target.name : pointGoal.ToString(), started = Now - begin };
        report.plans.Add(activePlan);
        double sliceStarted = CpuMs; int sliceNodes = 0, sliceNeighbors = 0;
        routeLasers = All<F4LaserHazard>(); routeFarmHazards = All<Floor3Hazard>();
        const float cell = .45f; float level = P.transform.position.y > 2.5f ? 3.25f : .05f;
        Vector2Int Grid(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.z / cell));
        Vector3 World(Vector2Int p) => new Vector3(p.x * cell, level, p.y * cell);
        var start = Grid(P.transform.position); var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
        var parents = new Dictionary<Vector2Int, Vector2Int> { [start] = start }; var blocked = new HashSet<Vector2Int>();
        var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right, new Vector2Int(1,1), new Vector2Int(-1,1), new Vector2Int(1,-1), new Vector2Int(-1,-1) };
        int count = 0;
        while (queue.Count > 0)
        {
            if (!pointGoal.HasValue && !target) { RecordPlanSlice(sliceStarted); EndPlan("TARGET_GONE"); yield break; }
            if (count >= cellLimit || Now >= deadline)
            {
                lastRouteFailure = (combatRoute ? "Bounded combat route deferred: " : "Bounded frog route deferred: ") + (target ? target.name : pointGoal.ToString()) + "; cells=" + count;
                RecordPlanSlice(sliceStarted); EndPlan(combatRoute ? "COMBAT_BUDGET" : "FROG_BUDGET"); RecordTactic(lastRouteFailure); yield break;
            }
            var at = queue.Dequeue();
            Vector3 point = at == start ? (combatRoute ? new Vector3(P.transform.position.x, level, P.transform.position.z) : P.transform.position) : World(at);
            activePlan.cells = ++count; sliceNodes++;
            if (pointGoal.HasValue ? Vector3.Distance(point, pointGoal.Value) < .35f : Visible(point, target, reach, out _, interaction))
            {
                planned = new List<Vector3>();
                while (at != start) { planned.Add(World(at)); at = parents[at]; }
                planned.Reverse(); RecordPlanSlice(sliceStarted); EndPlan("FOUND"); yield break;
            }
            foreach (var d in directions)
            {
                // Budget inside the neighbor loop too: individual Physics calls remain indivisible.
                if (sliceNodes >= PlanSliceNodeLimit || sliceNeighbors >= PlanSliceNeighborLimit || planWorkThisFrameMs + CpuMs - sliceStarted >= PlanSliceBudgetMs)
                {
                    RecordPlanSlice(sliceStarted); yield return null;
                    sliceStarted = CpuMs; sliceNodes = sliceNeighbors = 0;
                    if (!pointGoal.HasValue && !target) { RecordPlanSlice(sliceStarted); EndPlan("TARGET_GONE"); yield break; }
                    if (Now >= deadline)
                    {
                        lastRouteFailure = (combatRoute ? "Bounded combat route deferred: " : "Bounded frog route deferred: ") + (target ? target.name : pointGoal.ToString()) + "; cells=" + count;
                        RecordPlanSlice(sliceStarted); EndPlan(combatRoute ? "COMBAT_BUDGET" : "FROG_BUDGET"); RecordTactic(lastRouteFailure); yield break;
                    }
                }
                sliceNeighbors++; activePlan.neighborChecks++;
                var next = at + d;
                if (Mathf.Abs(next.x * cell) > 37 || Mathf.Abs(next.y * cell) > 37 || parents.ContainsKey(next) || blocked.Contains(next)) continue;
                Vector3 pos = World(next);
                if (G.CurrentFloor == 1 && pos.x > -6.8f && pos.x < -3.2f && pos.z > .6f && pos.z < 4.8f) { blocked.Add(next); continue; }
                if (!Clear(pos)) { blocked.Add(next); continue; }
                if (!(combatRoute ? CombatEdge(point, pos) : Edge(point, pos))) continue;
                parents[next] = at; queue.Enqueue(next);
            }
        }
        lastRouteFailure = "No physical route to " + (target ? target.name : pointGoal.ToString()) + "; cells=" + count + "; from=" + P.transform.position;
        RecordPlanSlice(sliceStarted); EndPlan("NO_ROUTE"); RecordTactic(lastRouteFailure);
    }
    IEnumerator RecoverRouteBlockage(Vector3 toward, int attempt, bool preferSideStep = false)
    {
        report.routeRecoveries++; movement=Vector3.zero;fire=false;
        yield return Wait(.20f+Mathf.Min(attempt,5)*.10f);
        if(NeedsDefense()){yield return DefendNearby();yield break;}
        var start=P.transform.position;
        // Same strict actual-body and reverse-sweep proof used in combat; only QA padding may overlap at start.
        // Endpoint/intermediate floor, hazard and padded Clear checks remain mandatory; ordinary keyboard movement only.
        var candidates=new List<Vector3>();
        foreach(float distance in new[]{.45f,.75f,1.05f})for(int i=0;i<16;i++)
        {
            float angle=(i*22.5f+attempt*11.25f)*Mathf.Deg2Rad;
            var delta=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance;
            var endpoint=start+delta;
            if(!Clear(endpoint) || !CombatEdge(start,endpoint))continue;
            bool safe=true;
            for(float t=.25f;t<1;t+=.25f)if(!Clear(start+delta*t)){safe=false;break;}
            if(safe)candidates.Add(endpoint);
        }
        if(candidates.Count==0)
        {
            RecordTactic("route recovery found no physically safe escape; attempt="+attempt);
            yield return Wait(.45f);yield break;
        }
        var forward=toward-start;forward.y=0;forward.Normalize();
        var right=Vector3.Cross(Vector3.up,forward);
        // A stalled forward step must not select the same forward corridor again.
        // Alternate the preferred side; physical capsule/floor/hazard checks still decide safety.
        var destination=candidates.OrderBy(p=>
        {
            if(!preferSideStep)return (p-toward).sqrMagnitude;
            var delta=p-start;delta.y=0;var direction=delta.normalized;
            float forwardness=Vector3.Dot(direction,forward);
            return Mathf.Abs(forwardness)*2f+Mathf.Max(0,forwardness)*2f
                +Vector3.Dot(direction,right)*(attempt%2==0?.2f:-.2f)
                +Mathf.Abs(delta.magnitude-.75f)*.5f+(p-toward).sqrMagnitude*.1f;
        }).First();
        float endTime=Now+.65f;
        while(Now<endTime && Vector3.Distance(P.transform.position,destination)>.20f)
        {
            var delta=destination-P.transform.position;delta.y=0;
            if(!CombatEdge(P.transform.position,destination))break;
            movement=delta;look=P.PlayerCamera.transform.position+delta.normalized*5;hasLook=true;
            yield return null;
        }
        movement=Vector3.zero;yield return null;
        RecordTactic("route recovery physical step="+Vector3.Distance(start,P.transform.position).ToString("F2",CultureInfo.InvariantCulture)+"m attempt="+attempt);
    }
    void RecordRouteStall(Vector3 destination)
    {
        var cc=P.GetComponent<CharacterController>();float r=cc.radius+.015f;
        var from=P.transform.position;var delta=destination-from;delta.y=0;
        var blockers=Physics.CapsuleCastAll(from+Vector3.up*(r+.08f),from+Vector3.up*(cc.height-r),
            r,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
            .Where(h=>!Own(h.collider)).Select(h=>h.collider.name+"@"+h.distance.ToString("F2",CultureInfo.InvariantCulture)).Take(6);
        var nearby=All<VibeCoderNPC>().Where(n=>n && Vector3.Distance(n.transform.position,from)<1.8f)
            .Select(n=>n.name+"@"+Vector3.Distance(n.transform.position,from).ToString("F2",CultureInfo.InvariantCulture)).Take(6);
        RecordTactic("route stalled from="+from+" toward="+destination+" cc="+cc.collisionFlags
            +" enabled="+P.enabled+"/"+cc.enabled+" cast=["+string.Join(",",blockers)+"] nearbyNPC=["+string.Join(",",nearby)+"]");
        if(report.routeRecoveries<2)Shot("route-stall-"+report.routeRecoveries);
    }
    IEnumerator WalkPoint(Vector3 destination, float timeout = 15, bool allowReplan = false)
    {
        walkNeedsReplan=false;
        float end = Now + timeout, lastProgress = Now; Vector3 anchor = P.transform.position;
        while (true)
        {
            Vector3 delta = destination - P.transform.position; delta.y = 0;
            if (delta.magnitude < Mathf.Max(.18f, P.WalkSpeed * Time.unscaledDeltaTime * .7f))
            {
                if (Mathf.Abs(destination.y - P.transform.position.y) > .65f && !P.IsGrounded)
                    yield return SettleForNavigation("waypoint height: " + destination);
                if (Mathf.Abs(destination.y - P.transform.position.y) > .65f)
                    throw new InvalidOperationException("Waypoint reached on wrong floor height: " + destination + " from " + P.transform.position);
                break;
            }
            if (Now > end) throw new TimeoutException("Walking waypoint " + destination);
            if (Vector3.Distance(anchor, P.transform.position) > .12f) { anchor = P.transform.position; lastProgress = Now; }
            if (allowReplan && (Now-lastProgress>.8f || !Edge(P.transform.position,destination)))
            {
                movement=Vector3.zero;fire=false;
                RecordRouteStall(destination);
                yield return RecoverRouteBlockage(destination,report.routeRecoveries,true);
                walkNeedsReplan=true;
                yield break; // Caller abandons the stale route and plans around the current world.
            }
            if (Now - lastProgress > 2.2f) throw new InvalidOperationException("Physical route obstructed at " + P.transform.position + " toward " + destination);
            movement = delta; look = P.PlayerCamera.transform.position + delta.normalized * 5; hasLook = true;
            yield return null;
        }
        movement = Vector3.zero; yield return null;
    }
    IEnumerator NavigatePoint(Vector3 destination)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (Vector3.Distance(P.transform.position, destination) < .4f) { movement = Vector3.zero; yield break; }
            if (NeedsDefense()) yield return DefendNearby();
            report.replans++; movement = Vector3.zero; yield return Plan(null, 0, false, destination);
            if(planned==null){yield return RecoverRouteBlockage(destination,attempt);continue;}
            float routeStart = Now;
            foreach (var waypoint in planned)
            {
                if (Now - routeStart > 3) break;
                if (NeedsDefense()) { yield return DefendNearby(); break; } // Replan after any defensive movement.
                yield return WalkPoint(waypoint,15,true);
                if(walkNeedsReplan)break;
            }
        }
        throw new InvalidOperationException("Navigation attempts exhausted for waypoint " + destination);
    }
    IEnumerator Navigate(Component target, float reach = 3.1f, bool interaction = true, bool optionalFrog = false)
    {
        frogNavigationReached = false;
        float frogDeadline = optionalFrog ? Now + 5f : float.PositiveInfinity;
        for (int attempt = 0; attempt < (optionalFrog ? 2 : 8); attempt++)
        {
            if (!target) yield break;
            if (NeedsDefense()) yield return DefendNearby();
            if (Visible(P.transform.position, target, reach, out _, interaction)) { movement = Vector3.zero; frogNavigationReached = true; yield break; }
            if (Now >= frogDeadline) break;
            report.replans++; movement = Vector3.zero;
            yield return Plan(target, reach, interaction, null, optionalFrog ? 1800 : int.MaxValue,
                optionalFrog ? Mathf.Min(frogDeadline, Now + 1.8f) : float.PositiveInfinity);
            if (!target) yield break;
            if(planned==null)
            {
                if (!optionalFrog || (attempt == 0 && Now < frogDeadline)) yield return RecoverRouteBlockage(target.transform.position,attempt);
                continue;
            }
            float routeStart = Now;
            foreach (var waypoint in planned)
            {
                if (!target) yield break;
                if (Visible(P.transform.position, target, reach, out _, interaction)) break;
                if (Now - routeStart > 3 || Now >= frogDeadline) break; // Refresh moving targets and live obstacles.
                if (NeedsDefense()) { yield return DefendNearby(); break; }
                yield return WalkPoint(waypoint,15,true);
                if(walkNeedsReplan)break;
            }
        }
        frogNavigationReached = target && Visible(P.transform.position, target, reach, out _, interaction);
        movement = Vector3.zero;
        if (!optionalFrog && target && !frogNavigationReached) throw new InvalidOperationException("Navigation attempts exhausted: " + target.name + "; last=" + lastRouteFailure);
    }
    IEnumerator Use(Component target, Func<bool> success = null)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            if (success != null && success()) yield break;
            if (!target) { if (success == null || success()) yield break; throw new InvalidOperationException("Target vanished without expected result"); }
            yield return Navigate(target);
            float end = Now + 4;
            while (Now < end && target && !ReferenceEquals(P.CurrentInteractable, target))
            {
                if (NeedsDefense()) { yield return DefendNearby(); break; }
                Visible(P.transform.position, target, 3.3f, out look); hasLook = true; yield return null;
            }
            if (!target) continue;
            if (!ReferenceEquals(P.CurrentInteractable, target)) continue;
            report.interactions++; yield return Press(Key.E);
            if (success == null || success()) yield break;
            yield return Wait(.2f);
        }
        throw new InvalidOperationException("E interaction did not complete: " + (target ? target.name : "destroyed target"));
    }
    IEnumerator Equip(WeaponType weapon)
    {
        if (!G.HasWeapon(weapon)) throw new InvalidOperationException("Weapon not earned: " + weapon);
        RecordTactic("equip requested=" + weapon + " current=" + W.EquippedWeapon + " pEnabled=" + P.isActiveAndEnabled
            + " wEnabled=" + W.isActiveAndEnabled + " introPlaying=" + (BossIntroCutsceneController.Instance && BossIntroCutsceneController.Instance.IsPlaying));
        // The boss state can become Combat before its cinematic releases player controls.
        // Observe native readiness, then leave a neutral input frame before the real key pulse.
        Func<bool> ready = () => WorldInputAllowed && W && W.isActiveAndEnabled && P.isActiveAndEnabled
            && (!BossIntroCutsceneController.Instance || !BossIntroCutsceneController.Instance.IsPlaying);
        yield return Until(ready, 35, "Weapon controls ready for " + weapon);
        yield return null; yield return null;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (!ready()) yield return Until(ready, 35, "Weapon controls resumed for " + weapon);
            RecordTactic("equip key=" + weapon + " attempt=" + (attempt + 1) + " pEnabled=" + P.isActiveAndEnabled
                + " wEnabled=" + W.isActiveAndEnabled + " introPlaying=" + (BossIntroCutsceneController.Instance && BossIntroCutsceneController.Instance.IsPlaying));
            yield return Press((Key)((int)Key.Digit1 + (int)weapon - 1));
            float end = Now + .75f;
            while (W.EquippedWeapon != weapon && Now < end) yield return null;
            if (W.EquippedWeapon == weapon) yield break;
        }
        throw new TimeoutException("Equip " + weapon + " despite enabled player/weapon controls");
    }
    IEnumerator CatchBatch(int count)
    {
        float end = Now + 180;
        while (G.PocketFrogCount < count)
        {
            if (Now > end) throw new TimeoutException("Catch live frogs");
            if (economyDefense) yield return FieldSupplies();
            if (NeedsDefense()) yield return DefendNearby();
            var frog = All<BugFrogNPC>().Where(f => f.CanInteract() && (!f.RequiresNet || G.HasWeapon(WeaponType.CaptureNet))
                && (!frogRetryAfter.TryGetValue(f.GetInstanceID(), out var retry) || Now >= retry))
                .OrderBy(f => FrogRouteCost(f)).FirstOrDefault();
            if (!frog) { yield return Wait(.5f); continue; }
            int before = G.PocketFrogCount;
            yield return TryCatchFrog(frog, before);
            if (G.PocketFrogCount <= before && frog)
            {
                frogRetryAfter[frog.GetInstanceID()] = Now + 12f; report.deferredFrogs++;
                RecordTactic("deferred unreachable moving frog for 12s: " + frog.name + "; still need=" + (count - G.PocketFrogCount));
            }
        }
    }
    IEnumerator TryCatchFrog(BugFrogNPC frog, int before)
    {
        // Only a replaceable live frog uses the bounded route. Stations/quest targets still use strict Use.
        yield return Navigate(frog, 3.1f, true, true);
        if (!frog || G.PocketFrogCount > before || !frogNavigationReached) yield break;
        float end = Now + 1.2f;
        while (Now < end && frog && G.PocketFrogCount <= before)
        {
            if (NeedsDefense()) { yield return DefendNearby(); yield break; }
            Visible(P.transform.position, frog, 3.3f, out look); hasLook = true;
            if (ReferenceEquals(P.CurrentInteractable, frog))
            {
                report.interactions++; yield return Press(Key.E);
                if (G.PocketFrogCount > before) yield break;
                yield return Wait(.2f);
            }
            else yield return null;
        }
    }
    void RecordTactic(string text)
    {
        if (report.tactics.Count < 300) report.tactics.Add((Now - begin).ToString("F2", CultureInfo.InvariantCulture) + ": " + text);
    }
    VibeCoderNPC[] FieldCoders()
    {
        if (Now >= nextThreatScan) { fieldCoders = All<VibeCoderNPC>(); nextThreatScan = Now + .25f; }
        return fieldCoders;
    }
    VibeCoderNPC NearbyThreat()
    {
        if (!economyDefense || !WorldInputAllowed || G.CurrentFloor != 1) return null;
        return FieldCoders().Where(n => n && n.isActiveAndEnabled && n.State == CoderAIState.Combat && n.Health > 0 &&
                Vector3.Distance(n.transform.position, P.transform.position) < 14 && Visible(P.transform.position, n, 16, out _, false))
            .OrderBy(n => (n.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
    }
    bool NeedsDefense() => !handlingDefense && NearbyThreat();
    float FrogRouteCost(BugFrogNPC frog)
    {
        float score = (frog.transform.position - P.transform.position).sqrMagnitude;
        if (!economyDefense) return score;
        foreach (var npc in FieldCoders())
        {
            if (!npc || !npc.isActiveAndEnabled || npc.State != CoderAIState.Combat) continue;
            float distance = Vector3.Distance(npc.transform.position, frog.transform.position);
            if (distance < 7) score += (7 - distance) * 30;
        }
        return score;
    }
    IEnumerator RefillFieldCoffee()
    {
        fire = false; movement = Vector3.zero;
        yield return Use(S1(StationKind.CoffeeMachine));
        yield return Until(() => G.CoffeeCharges == G.MaxCoffeeCharges, 3, "Coffee station did not refill real charges");
        report.coffeeRefills++; RecordTactic("coffee station refill hp=" + P.Health + " charges=" + G.CoffeeCharges);
    }
    IEnumerator FieldSupplies()
    {
        // Visit while there is still reserve HP, rather than starting a long coffee trip on the final hit.
        if (P.Health < 86 || G.CoffeeCharges < 2) yield return RefillFieldCoffee();
        if (G.HasWeapon(WeaponType.CaptureNet) && (!G.FreeWifiBaitActive || G.FreeWifiBaitTimer < 8))
        {
            if (G.BaitStock > 0)
            {
                int before = G.BaitStock;
                yield return Press(Key.G);
                yield return Until(() => G.BaitStock < before && G.FreeWifiBaitActive, 2, "Real G bait deployment");
                report.baitUses++; RecordTactic("deployed real G bait; stock=" + G.BaitStock);
            }
            else
            {
                yield return Use(S1(StationKind.MacBookBaitDesk));
                yield return Until(() => G.BaitStock >= 2 && G.FreeWifiBaitActive, 2, "MacBook bait refill");
                report.baitUses++; RecordTactic("MacBook bait resupply");
            }
        }
    }
    IEnumerator DefendNearby()
    {
        handlingDefense = true;
        bool priorCombat = combat; float end = Now + 45;
        try
        {
            // Legitimate G control can de-escalate ordinary staff; enforcers remain a combat problem.
            var first = NearbyThreat();
            if (first && !first.IsEnforcer && !first.IsGuru && !G.FreeWifiBaitActive && G.BaitStock > 0)
            {
                int stock = G.BaitStock; yield return Press(Key.G); yield return Wait(.18f);
                if (G.BaitStock < stock) { report.baitUses++; RecordTactic("bait interrupted incoming staff attack"); }
            }
            while (Now < end)
            {
                var target = NearbyThreat(); if (!target) yield break;
                float distance = Vector3.Distance(P.transform.position, target.transform.position);
                var weapon = G.HasWeapon(WeaponType.MicroUzi) && (target.IsEnforcer || target.IsGuru || distance > 7)
                    ? WeaponType.MicroUzi : G.HasSolderingIron ? WeaponType.SolderingIron : WeaponType.Belt;
                if (W.EquippedWeapon != weapon) yield return Equip(weapon);
                RecordTactic("defend against " + target.name + " with " + weapon + " hp=" + P.Health);
                float reach = weapon == WeaponType.MicroUzi ? 16f : 3.15f;
                if (!Visible(P.transform.position, target, reach, out _, false)) yield return Navigate(target, reach - .2f, false);
                float targetEnd = Mathf.Min(end, Now + 12), nextAttack = 0;
                while (Now < targetEnd && target && target.isActiveAndEnabled && target.State == CoderAIState.Combat && target.Health > 0)
                {
                    if (!Visible(P.transform.position, target, reach, out look, false)) { fire = false; break; }
                    hasLook = true;
                    var to = target.transform.position - P.transform.position; to.y = 0;
                    var side = Vector3.Cross(Vector3.up, to.normalized) * Mathf.Sin(Now * 2.4f);
                    // Physical strafing through keyboard input, only when the capsule has room and floor support.
                    var candidate = P.transform.position + side * .65f;
                    movement = side.sqrMagnitude > .05f && Edge(P.transform.position, candidate) && Clear(candidate) ? side : Vector3.zero;
                    bool aimed = Vector3.Angle(P.PlayerCamera.transform.forward, look - P.PlayerCamera.transform.position) < 8;
                    if (weapon == WeaponType.MicroUzi) fire = aimed;
                    else { fire = aimed && Now >= nextAttack; if (fire) nextAttack = Now + .55f; }
                    if (fire) report.fireFrames++;
                    yield return null;
                }
                fire = false; movement = Vector3.zero; yield return null;
            }
            throw new TimeoutException("Staff defense did not clear a physical route within 45 seconds");
        }
        finally { handlingDefense = false; fire = false; combat = priorCombat; movement = Vector3.zero; }
    }
    IEnumerator BuyWeapon(int index)
    {
        yield return Use(VeronikaBoothController.Instance, () => G.CurrentScreen == GameScreen.Shop);
        yield return Click("CatalogTab_0"); yield return Click("CatalogItem_" + index);
        int before = G.Cash;
        RecordTactic("purchase item=" + index + " cash=" + before + " hp=" + P.Health);
        yield return Click("Purchase");
        yield return Until(() => G.Cash < before, 4, "Actual purchase failed: " + index);
        yield return Click("CloseShop");
    }
    bool CombatGroundFoot(out Vector3 foot)
    {
        // Read actual floor support, including while normal Space input has the player airborne.
        foot = P.transform.position;
        var support = Physics.RaycastAll(foot + Vector3.up * .02f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !Own(h.collider) && h.normal.y > .7f && !h.collider.GetComponentInParent<ElevatorBossController>()
                && !h.collider.GetComponentInParent<VibeCoderNPC>()).OrderBy(h => h.distance).FirstOrDefault();
        if (!support.collider) return false;
        foot.y = support.point.y + .08f;
        return true;
    }
    bool CombatEdge(Vector3 from, Vector3 to)
    {
        var cc = P.GetComponent<CharacterController>();
        float physicalRadius = cc.radius, paddedRadius = physicalRadius + .015f;
        var delta = to - from; delta.y = 0;
        float length = delta.magnitude;
        if (length < .001f) return true;
        var direction = delta / length;
        Vector3 Lower(Vector3 p, float radius) => p + Vector3.up * (radius + .08f);
        Vector3 Upper(Vector3 p, float radius) => p + Vector3.up * (cc.height - radius);
        var hits = Physics.CapsuleCastAll(Lower(from, paddedRadius), Upper(from, paddedRadius), paddedRadius,
            direction, length, ~0, QueryTriggerInteraction.Ignore).Where(h => !Own(h.collider)).ToArray();
        if (hits.Length == 0) return true;

        // A start-overlap caused only by the QA safety margin is not a wall in every direction.
        // Do not excuse a later hit, a real-body overlap, or any physical-radius sweep hit.
        var initial = Physics.OverlapCapsule(Lower(from, paddedRadius), Upper(from, paddedRadius), paddedRadius,
            ~0, QueryTriggerInteraction.Ignore).Where(c => !Own(c)).ToArray();
        if (initial.Length == 0 || hits.Any(h => h.distance > .001f || !initial.Contains(h.collider))) return false;
        if (Physics.OverlapCapsule(Lower(from, physicalRadius), Upper(from, physicalRadius), physicalRadius,
            ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))) return false;
        if (Physics.CapsuleCastAll(Lower(from, physicalRadius), Upper(from, physicalRadius), physicalRadius,
            direction, length, ~0, QueryTriggerInteraction.Ignore).Any(h => !Own(h.collider))) return false;
        if (Physics.OverlapCapsule(Lower(to, paddedRadius), Upper(to, paddedRadius), paddedRadius,
            ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))) return false;

        // Sweep from the clear endpoint back. Only the same initial padding contact is allowed,
        // confined to the final4.5cm; this rejects tangential contact and crossing a thin wall.
        var reverse = Physics.CapsuleCastAll(Lower(to, paddedRadius), Upper(to, paddedRadius), paddedRadius,
            -direction, length, ~0, QueryTriggerInteraction.Ignore).Where(h => !Own(h.collider)).ToArray();
        if (reverse.Any(h => !initial.Contains(h.collider) || h.distance < Mathf.Max(0, length - .045f))) return false;
        report.combatPaddingEscapeChecks++;
        if (Now >= nextPaddingEscapeNote)
        {
            nextPaddingEscapeNote = Now + 2f;
            RecordTactic("combat padding escape candidate from=" + from + " to=" + to + " initial=["
                + string.Join(",", initial.Select(c => c.name)) + "]; physical sweep clear; reverse clear until start margin");
        }
        return true;
    }
    bool SafeCombatStep(Vector3 from, Vector3 destination)
    {
        // Ground and actual-height sweeps, including narrowly verified escape from QA padding only.
        if (!CombatEdge(from, destination) || !CombatEdge(P.transform.position, P.transform.position + destination - from)) return false;
        for (int i = 1; i <= 3; i++) if (!Clear(Vector3.Lerp(from, destination, i / 3f))) return false;
        return true;
    }
    VibeCoderNPC VisibleBossThreat()
    {
        // Unlike economy defense, this never leaves the boss to visit coffee/bait stations.
        return FieldCoders().Where(n => n && n.isActiveAndEnabled && n.State == CoderAIState.Combat && n.Health > 0)
            .Where(n => Vector3.Distance(n.transform.position, P.transform.position) < (n.IsEnforcer ? 14f : 6f)
                && Visible(P.transform.position, n, 22f, out _, false))
            .OrderBy(n => (n.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
    }
    void F1CombatStep(ElevatorBossController boss, Component target)
    {
        double started = CpuMs;
        try
        {
            if (!CombatGroundFoot(out var foot))
            {
                movement = Vector3.zero; combatStepValid = false; report.combatBlockedFrames++;
                if (combatNoStepSince < 0) { combatNoStepSince = Now; RecordTactic("combat floor support unavailable at " + P.transform.position); }
                if (Now - combatNoStepSince > 2.5f) throw new InvalidOperationException("No physical F1 floor support for 2.5s");
                return;
            }
            var traveled = P.transform.position - combatProgressAnchor; traveled.y = 0;
            if (traveled.magnitude > .12f) { combatProgressAnchor = P.transform.position; combatProgressAt = Now; }
            else if (combatStepValid && Now - combatProgressAt > .7f)
            {
                report.combatStepRecoveries++; combatStrafeSign = -combatStrafeSign; combatStepValid = false;
                combatProgressAt = Now; RecordRouteStall(combatStepGoal);
            }
            var remaining = combatStepGoal - foot; remaining.y = 0;
            if (combatStepValid && (remaining.magnitude < .25f || !SafeCombatStep(foot, combatStepGoal))) combatStepValid = false;
            if (!combatStepValid)
            {
                var away = foot - boss.transform.position; away.y = 0;
                float distance = away.magnitude; away = distance > .01f ? away / distance : -P.transform.forward;
                var tangent = Vector3.Cross(Vector3.up, away) * combatStrafeSign;
                // Retreat from contact, then circle at ranged distance; never seek a point through the boss.
                var preferred = (tangent + away * Mathf.Clamp((9f - distance) * .5f, -.4f, 2f)).normalized;
                float bestScore = float.NegativeInfinity;
                foreach (float length in new[] { 1.05f, .60f })
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float angle = i * 22.5f * Mathf.Deg2Rad;
                        var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        var destination = foot + direction * length;
                        if (!SafeCombatStep(foot, destination)) continue;
                        var fromBoss = destination - boss.transform.position; fromBoss.y = 0;
                        float nextDistance = fromBoss.magnitude;
                        float score = Vector3.Dot(direction, preferred) * 3f
                            - Mathf.Abs(nextDistance - 9f) * .22f + length * .15f;
                        if (nextDistance < 6f) score += (nextDistance - distance) * 5f;
                        if (target && Visible(destination, target, 40f, out _, false)) score += 10f;
                        foreach (var threat in FieldCoders())
                        {
                            if (!threat || !threat.isActiveAndEnabled || threat.State != CoderAIState.Combat || threat.Health <= 0) continue;
                            float separation = Vector3.Distance(destination, threat.transform.position);
                            if (separation < 4f) score -= (4f - separation) * 2f;
                        }
                        if (score <= bestScore) continue;
                        bestScore = score; combatStepGoal = destination; combatStepValid = true;
                    }
                    if (combatStepValid) break; // Shorter step only if every longer sweep is blocked.
                }
                if (combatStepValid)
                {
                    report.combatStepSelections++;
                    if (Now >= nextCombatNote)
                    {
                        nextCombatNote = Now + 2f;
                        RecordTactic("combat physical step from=" + foot + " to=" + combatStepGoal + " bossDistance=" + distance.ToString("F2", CultureInfo.InvariantCulture));
                    }
                }
            }
            if (!combatStepValid)
            {
                movement = Vector3.zero; report.combatBlockedFrames++;
                if (combatNoStepSince < 0)
                {
                    combatNoStepSince = Now; combatStrafeSign = -combatStrafeSign;
                    RecordRouteStall(foot + (foot - boss.transform.position).normalized);
                }
                if (Now - combatNoStepSince > 2.5f) throw new InvalidOperationException("No safe physical F1 combat step for 2.5s at " + P.transform.position);
                return;
            }
            combatNoStepSince = -1;
            movement = combatStepGoal - foot; movement.y = 0;
        }
        finally { report.maxCombatQueryMs = Math.Max(report.maxCombatQueryMs, CpuMs - started); }
    }
    bool F1GroundSight(Component target, out Vector3 focus)
    {
        focus = target ? BoundsOf(target).center : Vector3.zero;
        return target && CombatGroundFoot(out var foot) && Visible(foot, target, 22f, out focus, false);
    }
    void ObserveF1Damage()
    {
        var boss = ElevatorBossController.Instance;
        if (!boss || !boss.IsInCombat) return;
        if (!f1DamageTracking)
        {
            f1DamageTracking = true; f1LastDamageAt = Now;
            report.f1BossHpAtFightStart = boss.Hp;
        }
        else if (boss.Hp < f1PreviousHp - .01f || boss.ShieldHp < f1PreviousShield - .01f) f1LastDamageAt = Now;
        f1PreviousHp = boss.Hp; f1PreviousShield = boss.ShieldHp;
        report.f1BossHpObserved = boss.Hp; report.f1BossShieldObserved = boss.ShieldHp;
        report.f1MaxNoDamageSeconds = Mathf.Max(report.f1MaxNoDamageSeconds, Now - f1LastDamageAt);
        if (Now - f1LastDamageAt > 25f)
            throw new TimeoutException("F1 combat made no observed boss/shield damage for25s; no successful combat progress claimed");
    }
    IEnumerator ReacquireF1Sight(Component target)
    {
        float deadline = Now + 18f;
        fire = false; movement = Vector3.zero; combatStepValid = false;
        RecordTactic("F1 sight lost; bounded physical route to " + target.name);
        for (int attempt = 0; attempt < 3 && Now < deadline; attempt++)
        {
            if (!target || !ElevatorBossController.Instance.IsInCombat) yield break;
            ObserveF1Damage();
            if (F1GroundSight(target, out look))
            {
                hasLook = true; report.combatSightReacquired++; f1SightLostAt = -1;
                RecordTactic("F1 grounded sight reacquired from=" + P.transform.position); yield break;
            }
            if (VisibleBossThreat()) { RecordTactic("F1 sight route yielded to visible nearby threat"); yield break; }
            report.replans++; report.combatSightRoutes++;
            movement = Vector3.zero; fire = false;
            yield return Plan(target, 22f, false, null, 6000, Mathf.Min(deadline, Now + 4f), true);
            if (planned == null) { yield return Wait(.15f); continue; }
            // Copy the path; later plans must not overwrite an in-flight route.
            var route = planned.ToArray(); bool replan = false;
            foreach (var waypoint in route)
            {
                float stepDeadline = Mathf.Min(deadline, Now + 1.5f), progressAt = Now;
                var anchor = P.transform.position;
                while (Now < stepDeadline)
                {
                    if (!target || !ElevatorBossController.Instance.IsInCombat) { movement = Vector3.zero; yield break; }
                    ObserveF1Damage();
                    if (F1GroundSight(target, out look))
                    {
                        movement = Vector3.zero; hasLook = true; report.combatSightReacquired++; f1SightLostAt = -1;
                        RecordTactic("F1 grounded sight reacquired from=" + P.transform.position); yield break;
                    }
                    if (VisibleBossThreat()) { movement = Vector3.zero; yield break; }
                    if (!CombatGroundFoot(out var foot)) { replan = true; break; }
                    var destination = new Vector3(waypoint.x, foot.y, waypoint.z);
                    var delta = destination - foot; delta.y = 0;
                    if (delta.magnitude < .23f) break;
                    var traveled = P.transform.position - anchor; traveled.y = 0;
                    if (traveled.magnitude > .12f) { anchor = P.transform.position; progressAt = Now; }
                    if (Now - progressAt > .65f || !SafeCombatStep(foot, destination))
                    {
                        report.combatStepRecoveries++; RecordRouteStall(destination); replan = true; break;
                    }
                    // Aim remains on target; input movement alone follows the verified route.
                    bool visible = Visible(P.transform.position, target, 40f, out look, false); hasLook = true;
                    fire = visible && Vector3.Angle(P.PlayerCamera.transform.forward, look - P.PlayerCamera.transform.position) < 8f;
                    if (fire) report.fireFrames++;
                    movement = delta; yield return null;
                }
                if (Now >= stepDeadline) replan = true;
                if (replan || Now >= deadline) break;
            }
            movement = Vector3.zero; fire = false;
        }
        throw new TimeoutException("F1 grounded firing sight not reacquired within3routes/18s; last=" + lastRouteFailure);
    }
    IEnumerator Fight(int floor, float timeout = 300)
    {
        yield return Equip(WeaponType.MicroUzi); combat = true; float end = Now + timeout;
        combatStepValid = false; combatNoStepSince = -1; combatProgressAnchor = P.transform.position; combatProgressAt = Now;
        if (floor == 1) { f1SightLostAt = -1; f1DamageTracking = false; ObserveF1Damage(); }
        while (true)
        {
            if (Now > end) throw new TimeoutException("Boss combat F" + floor);
            Component target;
            Vector3 center;
            if (floor == 1)
            {
                var b = ElevatorBossController.Instance; if (b.IsDefeated || b.State == ElevatorBossState.Dying) break;
                if (!b.IsInCombat) { fire = false; yield return null; continue; }
                var threat = VisibleBossThreat();
                var drone = All<BossHunterDrone>().Where(d => d && d.isActiveAndEnabled && Visible(P.transform.position, d, 40f, out _, false))
                    .OrderBy(d => (d.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
                target = threat ? (Component)threat : drone ? (Component)drone : b;
                bossDefensiveFire = threat; center = b.transform.position;
                if (target.GetInstanceID() != lastBossTargetId)
                {
                    lastBossTargetId = target.GetInstanceID();
                    RecordTactic("F1 combat target=" + target.name + " raidDefense=" + bossDefensiveFire + " hp=" + P.Health);
                }
            }
            else if (floor == 2)
            {
                var b = D2.Boss; if (b.Defeated) break;
                int i = Array.FindIndex(b.MonitorHealth, hp => hp > 0);
                target = i >= 0 ? b.MonitorAnchors[i] : b.transform; center = new Vector3(0, 0, -6.5f);
            }
            else if (floor == 3)
            {
                var b = D3.Boss; if (b.Defeated) break;
                if (b.Heat >= 75 && !b.CoreExposed)
                {
                    fire = false; movement = Vector3.zero; combat = false;
                    var valve = All<Floor3Station>().Where(s => s.Kind == Floor3StationKind.CryoValve).OrderBy(s => (s.transform.position - P.transform.position).sqrMagnitude).First();
                    yield return Use(valve); combat = true; continue;
                }
                target = b.CoreAnchor; center = new Vector3(0, 0, -5.5f);
            }
            else
            {
                var b = D4.Boss; if (b.Defeated) break;
                target = b.DroneAnchors.FirstOrDefault(t => t && t.gameObject.activeInHierarchy) ?? b.transform;
                center = P.transform.position.y > 2 ? new Vector3(10, 3.2f, -18) : new Vector3(0, 0, -7);
                if (b.RemainingDroneHealth <= 0 && P.transform.position.y > 2)
                { fire = false; yield return SecurityStairs(false); continue; }
            }
            if (!target || !target.gameObject.activeInHierarchy || !target.GetComponentsInChildren<Collider>().Any(c => c.enabled))
            { fire = false; movement = Vector3.zero; yield return null; continue; }
            if (floor == 1)
            {
                ObserveF1Damage();
                bool visible = Visible(P.transform.position, target, 40f, out look, false); hasLook = true;
                if (F1GroundSight(target, out _)) f1SightLostAt = -1;
                else
                {
                    if (f1SightLostAt < 0) f1SightLostAt = Now;
                    if (Now - f1SightLostAt > .6f)
                    {
                        yield return ReacquireF1Sight(target);
                        combatStepValid = false; combatProgressAnchor = P.transform.position; combatProgressAt = Now;
                        continue;
                    }
                }
                F1CombatStep(ElevatorBossController.Instance, target);
                // Movement selection never takes over look/fire. Keep shooting the visible target while retreating.
                fire = visible && Vector3.Angle(P.PlayerCamera.transform.forward, look - P.PlayerCamera.transform.position) < 8f;
                if (fire) report.fireFrames++;
                yield return null; continue;
            }
            look = BoundsOf(target).center; hasLook = true;
            if (!Visible(P.transform.position, target, 43, out _, false))
            { fire = false; movement = Vector3.zero; yield return Navigate(target, 22, false); continue; }
            Vector3 desired = center + Vector3.right * Mathf.Sin((Now - begin) * 1.7f) * (floor == 4 && P.transform.position.y > 2 ? .4f : 2.4f);
            if (floor == 4 && P.transform.position.y > 2) desired = center + Vector3.forward * Mathf.Sin((Now - begin) * 1.7f) * 1.3f;
            Vector3 to = desired - P.transform.position; to.y = 0;
            movement = to.magnitude > .25f && Edge(P.transform.position, P.transform.position + to.normalized * .6f) ? to : Vector3.zero;
            fire = floor != 3 || D3.Boss.CoreExposed;
            if (fire) report.fireFrames++;
            yield return null;
        }
        fire = combat = bossDefensiveFire = false; combatStepValid = false; movement = Vector3.zero; yield return Wait(1.5f);
        yield return SettleForNavigation("post-boss F" + floor);
    }
    IEnumerator SecurityStairs(bool up)
    {
        movement = Vector3.zero; fire = false; bool resumeCombat = combat; combat = false;
        if (up)
        {
            yield return NavigatePoint(new Vector3(11, .05f, -8.3f));
            yield return WalkPoint(new Vector3(11, 3.2f, -14.8f));
            yield return NavigatePoint(new Vector3(10, 3.25f, -18));
        }
        else
        {
            yield return NavigatePoint(new Vector3(11, 3.25f, -14.8f));
            yield return WalkPoint(new Vector3(11, 0, -8.3f));
        }
        combat = resumeCombat;
    }
    void BeginCheckpoint()
    {
        if (checkpointing) return;
        checkpointing=true; movement=Vector3.zero;fire=combat=mouseClick=hasLook=false;manualKeys.Clear();
        checkpointWallDeadline=Wall+16f;stageDeadline=Now+16f;
        EndPlan("CHECKPOINT_INTERRUPTED");
    }
    IEnumerator Checkpoint()
    {
        BeginCheckpoint();
        report.stage="Bounded native Pause and Save"; Save();
        yield return Press(Key.Escape);
        yield return Until(()=>G.CurrentScreen==GameScreen.Pause,3,"Native pause");
        yield return Click("Btn_PauseSave"); yield return null;
        string path=Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
        if(!File.Exists(path)) throw new InvalidOperationException("Native save produced no file");
        byte[] bytes=File.ReadAllBytes(path); var saved=JsonUtility.FromJson<SavedProbe>(System.Text.Encoding.UTF8.GetString(bytes));
        if(saved.CurrentFloor!=G.CurrentFloor || saved.Cash!=G.Cash || saved.OwnedWeaponsMask!=G.OwnedWeaponsMask || Mathf.Abs(saved.PlayerHp-P.Health)>.1f || Vector3.Distance(saved.PlayerPos,P.transform.position)>.1f)
            throw new InvalidOperationException("Authored checkpoint does not match paused live state");
        report.checkpointSha256=Hash(bytes); report.checkpointPath=Path.Combine(report.output,"genuine-checkpoint.json");
        File.WriteAllBytes(report.checkpointPath,bytes); Shot("native-pause-save", true);
        yield return null; // Allow native end-of-frame capture before publishing terminal status.
        Finish("CHECKPOINT_SAVED",null);
    }
    IEnumerator BoundedCampaign()
    {
        if (parentHash != "5294867d5433eb878e4353f1bafc39477ff5b81d65651f78261f27745b2d59a1") throw new InvalidOperationException("F2 prelift preparation requires exact genuine093303 parent");
        if(report.resumed)
        {
            string path=Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
            if(!File.Exists(path) || Hash(File.ReadAllBytes(path))!=parentHash) throw new InvalidOperationException("Installed checkpoint hash differs from parent receipt");
            var saved=JsonUtility.FromJson<SavedProbe>(File.ReadAllText(path));
            report.resumeExpected = saved;
            observingResume = true;
            RecordResume("before-native-continue");
            int scene=SceneManager.GetActiveScene().handle;
            yield return Click("Btn_Continue");
            // Upper-floor ConfigureScene can expose Playing before GameStateManager.Start
            // resumes after Update and applies the pending save. Observe that native boundary;
            // do not wait for expected values, which would hide an incorrect restore.
            yield return Until(()=>G && P && SceneManager.GetActiveScene().handle!=scene && G.CurrentScreen!=GameScreen.MainMenu && !NativeLoadPending(),15,"Native Continue completed pending restore");
            yield return null;
            RecordResume("strict-resume-comparison");
            var actual = report.resumeActual;
            report.resumeComparison = new ResumeComparison { floor = saved.CurrentFloor == actual.CurrentFloor, cash = saved.Cash == actual.Cash, ownedWeapons = saved.OwnedWeaponsMask == actual.OwnedWeaponsMask, health = Mathf.Abs(saved.PlayerHp - actual.PlayerHp) < 1f, position = Vector3.Distance(saved.PlayerPos, actual.PlayerPos) < .6f, healthDelta = actual.PlayerHp - saved.PlayerHp, positionDistance = Vector3.Distance(saved.PlayerPos, actual.PlayerPos) };
            report.resumeStateMatched=saved.CurrentFloor==G.CurrentFloor && saved.Cash==G.Cash && saved.OwnedWeaponsMask==G.OwnedWeaponsMask && Mathf.Abs(saved.PlayerHp-P.Health)<1f && Vector3.Distance(saved.PlayerPos,P.transform.position)<.6f;
            observingResume = false;
            Save();
            if(!report.resumeStateMatched) throw new InvalidOperationException("Continue differs from genuine checkpoint floor/inventory/health/position");
        }
        else throw new InvalidOperationException("Postboss probe requires native Continue");
        if (!D2 || !D2.Boss || D2.Boss.Active || !D2.Boss.Defeated || D2.Verdict == 0 || G.CurrentFloor != 2 || CampaignLiftTransition.IsActive)
            throw new InvalidOperationException("Lift visual acceptance requires genuine defeated/verdict F2 before departure");
        postBossObservation=true;
        liftCaptureArmed=true;
        yield return Stage("Native F2 to F3 lift indicator visual",55,Travel(3));
        liftCaptureArmed=false;
        if (report.liftVisuals.Count!=3 || !new[]{"departure","moving","arrival"}.All(p=>liftCapturedStages.Contains(p)))
            throw new InvalidOperationException("Native lift did not provide all three actual indicator phases");
        if (report.liftVisuals.Any(r=>r.pngs.Count!=2 || r.widths[0]!=1920 || r.heights[0]!=1080 || r.widths[1]!=1280 || r.heights[1]!=720))
            throw new InvalidOperationException("Lift visual evidence lacks both requested native render resolutions");
        Shot("lift-arrived-floor",true);yield return null;Finish("PASS",null);
    }
    [Serializable] public sealed class PostBossSnapshot
    {
        public string phase, screen, interactable;
        public int frame, charges, maxCharges, verdict, storyMask;
        public float health, maxHealth, bossHealth;
        public bool bossActive, bossDefeated, finished;
        public Vector3 position;
    }
    [Serializable] public sealed class PostBossRefillRecord
    {
        public string status = "NOT_RUN";
        public List<PostBossSnapshot> samples = new();
        public bool healthWasMissing, chargeWasMissing, healthRestored, chargesRestored;
        public int stationPresses;
    }
    PostBossSnapshot PostBossState(string phase)
    {
        var s = new PostBossSnapshot { phase=phase, screen=G.CurrentScreen.ToString(), frame=Time.frameCount, charges=G.CoffeeCharges, maxCharges=G.MaxCoffeeCharges,
            health=P.Health, maxHealth=P.MaxHealth, verdict=D4.Verdict, storyMask=G.StoryBeatsMask, bossHealth=D4.Boss.Health, bossActive=D4.Boss.Active,
            bossDefeated=D4.Boss.Defeated, finished=D4.Finished, position=P.transform.position, interactable=P.CurrentInteractable==null?"none":P.CurrentInteractable.ToString() };
        report.postBossRefill.samples.Add(s); Save(); return s;
    }
    IEnumerator ProbePostBossRefill()
    {
        var result=report.postBossRefill; result.status="RUNNING";
        movement=Vector3.zero;fire=combat=hasLook=false;manualKeys.Clear();
        var defeated=PostBossState("after-native-boss-defeat");
        if (defeated.bossActive || !defeated.bossDefeated || defeated.finished || defeated.verdict!=0 || (defeated.storyMask & 2048)!=0 || G.CurrentScreen!=GameScreen.Playing)
            throw new InvalidOperationException("Postboss refill must precede verdict and exit");
        if (P.transform.position.y>2f) yield return SecurityStairs(false);
        var station=S4("Coffee");yield return Navigate(station);
        float aimDeadline=Now+4f;
        while (!ReferenceEquals(P.CurrentInteractable,station))
        {
            if (Now>aimDeadline) throw new TimeoutException("Actual postboss station E prompt");
            Visible(P.transform.position,station,3.3f,out look);hasLook=true;yield return null;
        }
        var before=PostBossState("before-native-refill-E");
        result.healthWasMissing=before.health<before.maxHealth-.001f;
        result.chargeWasMissing=before.charges<before.maxCharges;
        if (!result.healthWasMissing && !result.chargeWasMissing) throw new InvalidOperationException("No genuine resource deficit to test refill; do not manufacture damage");
        report.interactions++;result.stationPresses++;yield return Press(Key.E);yield return Wait(.15f);
        var after=PostBossState("after-native-refill-E");
        result.healthRestored=Mathf.Abs(after.health-after.maxHealth)<.001f;
        result.chargesRestored=after.charges==after.maxCharges;
        if (!result.healthRestored || !result.chargesRestored || after.bossActive || !after.bossDefeated || after.finished || after.verdict!=0 || (after.storyMask & 2048)!=0 || G.CurrentScreen!=GameScreen.Playing)
            throw new InvalidOperationException("Native postboss station refill failed or exit advanced");
        result.status="PASS";Save();Shot("postboss-refill");yield return Wait(.5f);
    }
    IEnumerator ResumeFinishFloor1()
    {
        if(!G.ElevatorRepaired)
        {
            yield return Use(S1(StationKind.CoffeeMachine));
            yield return Use(S1(StationKind.NorthElevatorPanel),()=>G.CurrentScreen==GameScreen.SolderingMinigame);
            foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}) {yield return Press(key);yield return Wait(.6f);}
            yield return Until(()=>G.ElevatorRepaired,20,"Soldering minigame");
        }
        if(!G.BossDefeated && !G.BossEscapedPursuit)
        {
            yield return Until(()=>ElevatorBossController.Instance.IsInCombat,35,"Elevator boss intro");
            yield return Fight(1);
        }
        if(G.Verdict==AgentVerdict.Pending)
        {
            yield return Until(()=>G.CurrentScreen==GameScreen.EscapeDossier,20,"F1 dossier");
            yield return Click("DossierOpt1");yield return Until(()=>G.CurrentScreen==GameScreen.Victory,10,"F1 verdict");
        }
    }
    IEnumerator FinalPassage()
    {
        yield return Use(S4("Exit"));
        var door=D4.ExitPresentation;
        if(!door) throw new InvalidOperationException("Current F4 scene lacks authored exit presentation");
        yield return Until(()=>door.DoorOpen || G.CurrentScreen==GameScreen.Victory,18,"Real exit opening");
        if(G.CurrentScreen==GameScreen.Victory) throw new InvalidOperationException("Finale completed before physical cabin passage");
        yield return WalkPoint(door.Portal.TransformPoint(new Vector3(0,0,-1.2f)),8);
        yield return Until(()=>G.CurrentScreen==GameScreen.Victory,9,"Final campaign Victory");
        if(!All<Button>().Any(b=>b.name=="Btn_VictoryMainMenu" && b.isActiveAndEnabled)) throw new InvalidOperationException("Final Main Menu button absent");
        string save=Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
        byte[] bytes=File.ReadAllBytes(save);report.checkpointSha256=Hash(bytes);report.checkpointPath=Path.Combine(report.output,"genuine-checkpoint.json");File.WriteAllBytes(report.checkpointPath,bytes);
        Shot("final-victory");yield return Wait(1);
    }
    IEnumerator StartFloor1()
    {
        yield return Click("Btn_Play", true);
        while (G.CurrentScreen == GameScreen.Eyecatch || G.CurrentScreen == GameScreen.IntroComic) { yield return Press(Key.Space); yield return Wait(.35f); }
        yield return Until(() => G.CurrentScreen == GameScreen.Playing, 15, "Start intro");
        if (G.Cash != 0 || G.TotalEarned != 0 || G.HasWeapon(WeaponType.CaptureNet) || G.HasWeapon(WeaponType.MicroUzi) || G.HasSolderingIron || G.HasElevatorKeycard)
            throw new InvalidOperationException("Start is not a fresh earned-resource run");
        // The north jamb ends at z=.60; the .40m player capsule stops at z=1.08.
        // Leave the flight through its authored east exit instead of aiming inside the jamb.
        foreach (var point in new[] { new Vector3(-5.9f,-3.6f,-.15f), new Vector3(-5.9f,-1.8f,4.25f), new Vector3(-4.1f,-1.8f,4.25f), new Vector3(-4.1f,0,1.10f), new Vector3(-2.65f,0,1.35f) }) yield return WalkPoint(point, 20);
        if (P.transform.position.y < -.35f) throw new InvalidOperationException("Did not physically climb basement stairs");
    }
    IEnumerator EconomyFloor1()
    {
        economyDefense = true;
        yield return Use(VeronikaBoothController.Instance, () => G.MetVeronika);
        yield return RefillFieldCoffee();
        while (!G.HasWeapon(WeaponType.CaptureNet))
        {
            yield return CatchBatch(3); yield return Use(S1(StationKind.BugTerminal));
            if (G.Cash >= G.GetEffectivePrice(GameStateManager.WeaponCatalog[0])) yield return BuyWeapon(0);
        }
        // Purchasing unlocks the gate, but its physical leaves need their ordinary .8-second animation.
        // Observe their actual state before caching collision cells; never force open or disable colliders.
        var westGate = All<QuarantineGateController>().First(g => g.Zone == QuarantineZone.West);
        yield return Until(() => westGate.IsOpen, 5, "West gate did not finish its normal opening after net purchase");
        yield return null;
        RecordTactic("West gate physically open; net=" + G.HasWeapon(WeaponType.CaptureNet));
        // The real bait desk draws ordinary hostile staff away from reception.
        yield return Use(S1(StationKind.MacBookBaitDesk));
        report.baitUses++; RecordTactic("activated MacBook desk; bait stock=" + G.BaitStock);
        while (!G.NorthUnlocked || !G.HasWeapon(WeaponType.MicroUzi))
        {
            yield return FieldSupplies();
            if (!G.HasSolderingIron && G.Cash >= G.GetEffectivePrice(GameStateManager.WeaponCatalog[2]))
            { yield return BuyWeapon(2); yield return Equip(WeaponType.SolderingIron); }
            if (!G.HasWeapon(WeaponType.MicroUzi) && G.Cash >= G.GetEffectivePrice(GameStateManager.WeaponCatalog[3]))
                yield return BuyWeapon(3);
            if (G.HasSolderingIron && G.HasWeapon(WeaponType.MicroUzi) && !G.HasElevatorKeycard && G.Cash >= GameStateManager.ElevatorKeycardDef.Price)
                yield return BuyWeapon(GameStateManager.WeaponCatalog.Length);
            if (G.NorthUnlocked && G.HasWeapon(WeaponType.MicroUzi)) break;
            yield return CatchBatch(3); yield return Use(S1(StationKind.BugTerminal));
        }
        yield return RefillFieldCoffee();
        economyDefense = false;
        if (!G.NorthUnlocked) throw new InvalidOperationException("Earned loadout did not open northern gate");
    }
    IEnumerator FinishFloor1()
    {
        yield return Use(S1(StationKind.CoffeeMachine));
        yield return Use(S1(StationKind.NorthElevatorPanel), () => G.CurrentScreen == GameScreen.SolderingMinigame);
        foreach (var key in new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 }) { yield return Press(key); yield return Wait(.6f); }
        yield return Until(() => G.ElevatorRepaired, 20, "Soldering minigame");
        yield return Until(() => ElevatorBossController.Instance.IsInCombat, 35, "Elevator boss intro");
        yield return Fight(1);
        yield return Until(() => G.CurrentScreen == GameScreen.EscapeDossier, 20, "F1 verdict dossier");
        yield return Click("DossierOpt1"); yield return Until(() => G.CurrentScreen == GameScreen.Victory, 10, "F1 victory");
    }
    IEnumerator Travel(int floor)
    {
        int departureScene = SceneManager.GetActiveScene().handle;
        int departureFloor = G.CurrentFloor;
        if (departureFloor != floor - 1) throw new InvalidOperationException("Unexpected lift departure floor " + departureFloor);
        if (G.CurrentScreen == GameScreen.Victory) yield return Click("Btn_VictoryFreeRoam");
        else yield return Use(floor == 3 ? S2("Exit") : S3("Exit"));
        yield return Until(() => G && G.CurrentFloor == floor && !CampaignLiftTransition.IsActive && G.CurrentScreen == GameScreen.Playing, 50, "Lift arrival " + floor);
        string expected = floor == 2 ? "Floor2_HR" : floor == 3 ? "Floor3_Fintech" : "Floor4_Security";
        if (SceneManager.GetActiveScene().handle == departureScene || SceneManager.GetActiveScene().name != expected)
            throw new InvalidOperationException("Lift did not arrive in expected new scene " + expected);
    }
    IEnumerator ObjectivesFloor2()
    {
        if(!D2.Briefed) yield return Use(S2("Briefing"));
        if((D2.CompletedNodes&1)==0)
        {
            // CatchBatch expects the total pocket count, including frogs restored by Continue.
            yield return CatchBatch(Mathf.Max(0,3-D2.FrogsDelivered));
            yield return Use(S2("Intake"), () => (D2.CompletedNodes & 1) != 0);
        }
        foreach (var role in new[] { Floor2EmployeeRole.OfficeManager, Floor2EmployeeRole.FoosballChampion, Floor2EmployeeRole.PajamaSenior, Floor2EmployeeRole.CameraOffRemote })
        {
            var employee = All<Floor2Employee>().First(e => e.Role == role);
            if(employee.Resolved) continue;
            if (role == Floor2EmployeeRole.OfficeManager) yield return Use(S2("Microwave"));
            if (role == Floor2EmployeeRole.FoosballChampion) yield return Use(S2("Foosball"));
            if (role == Floor2EmployeeRole.PajamaSenior) yield return Use(S2("Blanket"));
            if (role == Floor2EmployeeRole.CameraOffRemote) yield return Use(All<Floor2InteractableStation>().Where(s => s.Kind == Floor2StationKind.RingLight).OrderBy(s => (s.transform.position - employee.transform.position).sqrMagnitude).First());
            yield return Equip(WeaponType.MicroUzi); yield return Navigate(employee, 12, false);
            float end = Now + 70;
            while (!employee.Subdued)
            {
                if (Now > end) throw new TimeoutException("Employee combat " + role);
                if (employee.CameraHidden)
                {
                    fire = false; movement = Vector3.zero;
                    var lamp = All<Floor2InteractableStation>().Where(s => s.Kind == Floor2StationKind.RingLight)
                        .OrderBy(s => (s.transform.position - employee.transform.position).sqrMagnitude).First();
                    yield return Use(lamp, () => !employee.CameraHidden);
                    yield return Navigate(employee, 10, false);
                    continue;
                }
                if (!Visible(P.transform.position, employee, 16, out _, false))
                { fire = false; yield return Navigate(employee, 10, false); continue; }
                look = BoundsOf(employee).center; hasLook = true; fire = true; yield return null;
            }
            fire = false; yield return Use(employee, () => employee.Resolved);
            if (P.Health < 80) yield return Use(S2("Coffee"));
        }
        if((D2.CompletedNodes&2)==0) yield return Use(S2("Archive")); if((D2.CompletedNodes&4)==0) yield return Use(S2("Interview"));
        if (!D2.ReadyForDirector) throw new InvalidOperationException("F2 objective gates unsolved");
    }
    IEnumerator FinishFloor2()
    { yield return Use(S2("Coffee")); yield return Use(S2("BossStart")); yield return Fight(2); yield return Use(S2("VerdictContain")); }
    IEnumerator ObjectivesFloor3()
    {
        yield return Use(S3("Briefing"));
        if (!report.depthFlow) { yield return CatchBatch(3); yield return Use(S3("ExchangeFeed")); }
        for (int i = 0; i < 3; i++) if((D3.FuseMask&(1<<i))==0) yield return Use(S3("GpuFuse", i));
        yield return Use(S3("PowerPanel"));
        while(D3.CoolingMask!=7) yield return Use(S3("CryoValve",D3.NextCoolingValve));
        if (report.depthFlow) yield return Use(S3("ExchangeFeed"));
        if (!D3.ReadyForBoss) throw new InvalidOperationException("F3 synchronization not complete");
    }
    IEnumerator FinishFloor3()
    { yield return Use(S3("Coffee")); yield return Use(S3("BossStart")); yield return Fight(3, 400); yield return Use(S3("SettlementFixed")); }
    IEnumerator ObjectivesFloor4()
    {
        RecordTactic("F4 resumed objectives briefed=" + D4.Briefed + " audit=" + D4.AuditMask
            + " leaks=" + D4.LeaksSealed + " evidence=" + D4.EvidenceChoice
            + " keys=" + D4.KeyMask + " identity=" + D4.IdentityVerified + " lasers=" + D4.LaserMask);
        if (!D4.Briefed) yield return Use(S4("Briefing"), () => D4.Briefed);
        // Current native F4 uses audit evidence; legacy LeakIntake now chooses the wrong cause.
        // Resume from actual individual bits, never replay a completed remote terminal.
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            if ((D4.AuditMask & (1 << index)) == 0)
                yield return Use(S4("AuditTerminal", index), () => (D4.AuditMask & (1 << index)) != 0);
        }
        // EvidenceChoice alone is not completion: ChooseEvidence accepts replay only after all logs.
        if (!D4.LeaksSealed) yield return Use(S4("EvidenceReplay"), () => D4.LeaksSealed);
        for (int i = 0; i < 2; i++) if((D4.KeyMask&(1<<i))==0) yield return Use(S4("BiometricKey", i));
        if (!D4.IdentityVerified) yield return Use(S4("Polygraph"), () => D4.IdentityVerified);
        for (int i = 0; i < 3; i++) if((D4.LaserMask&(1<<i))==0) yield return Use(S4("LaserNode", i));
        if (!D4.ReadyForBoss) throw new InvalidOperationException("F4 audit and security gates unsolved");
    }
    IEnumerator FinishFloor4()
    {
        yield return Use(S4("Coffee")); yield return Use(S4("BossStart")); yield return SecurityStairs(true);
        yield return Fight(4, 420); yield return Use(S4("VerdictSeal")); yield return Use(S4("Exit"));
        yield return Until(() => G.CurrentScreen == GameScreen.Victory, 10, "Final campaign Victory");
    }
}
