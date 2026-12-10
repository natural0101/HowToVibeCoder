#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    public static class DepartmentHazardsRegressionValidator
    {
        [Serializable] private sealed class Report { public string utc, status = "RUNNING", failure; public int passed, exceptions; public List<string> checks = new(), errors = new(); }
        private static Report report;
        private static BatchPlayModeLoop loop;
        private static Keyboard keyboard;
        private static bool holdControl;
        private static void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (keyboard != null)
                {
                    keyboard.MakeCurrent();
                    InputSystem.QueueStateEvent(keyboard, holdControl
                        ? new KeyboardState(Key.LeftCtrl) : new KeyboardState());
                }
                DepartmentRegressionFixture.Frame(loop);
            }
        }
        private static void VerifyBeamPulse(F4LaserHazard laser, PlayerFPSController player, bool crouched)
        {
            bool sawWarning = false, sawLive = false;
            int hits = 0;
            for (int frame = 0; frame < 150; frame++)
            {
                float health = player.Health;
                Frames(1);
                bool visible = laser.Line && laser.Line.enabled;
                // The same visible width boundary used by the standalone campaign audit.
                bool live = visible && laser.Line.startWidth >= .04f;
                if (player.IsCrouching != crouched)
                    throw new InvalidOperationException("Player stance changed during the beam probe");
                if (player.Health != health)
                {
                    if (crouched || !live || !(player.Health < health))
                        throw new InvalidOperationException("Unexpected health change outside standing live-beam contact");
                    hits++;
                }
                if (live && !sawWarning)
                    throw new InvalidOperationException("Beam became live without a visible warning");
                sawWarning |= visible && !live;
                sawLive |= live;
                if (sawLive && !visible)
                {
                    Check(hits == (crouched ? 0 : 1), crouched
                        ? "Crouched player remains unharmed through a complete high-beam pulse"
                        : "Standing in the same beam takes one hit per pulse");
                    return;
                }
            }
            throw new InvalidOperationException("Did not observe a complete warning, live beam and dark interval");
        }
        private static void VerifyControlDelivery(bool pressed)
        {
            var game = GameStateManager.Instance;
            if (!game || game.CurrentScreen != GameScreen.Playing || keyboard == null || !keyboard.enabled ||
                !ReferenceEquals(Keyboard.current, keyboard) || keyboard.leftCtrlKey.isPressed != pressed ||
                GameInput.GetKey(KeyCode.LeftControl) != pressed)
                throw new InvalidOperationException($"Ctrl input boundary: expected={pressed}, screen={game?.CurrentScreen}, " +
                    $"enabled={keyboard?.enabled}, current={ReferenceEquals(Keyboard.current, keyboard)}, " +
                    $"device={keyboard?.leftCtrlKey.isPressed}, GameInput={GameInput.GetKey(KeyCode.LeftControl)}");
        }
        private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); report.passed++; report.checks.Add(label); }
        private static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Exception) report.exceptions++; if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") }; keyboard = null; holdControl = false;
            var restorePreferences = DepartmentRegressionFixture.CapturePreferences();
            var oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
                using (loop = new BatchPlayModeLoop())
                {
                    loop.Enter();
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    keyboard = InputSystem.AddDevice<Keyboard>(); InputSystem.EnableDevice(keyboard); keyboard.MakeCurrent();
                    Frames(6);
                    Check(GameStateManager.Instance && GameStateManager.Instance.CurrentFloor == 2 &&
                        GameStateManager.Instance.CurrentScreen == GameScreen.Playing, "Frog probes run in the active HR department");
                    var nests = new[] { new Vector3(-15, 0, -4), new Vector3(15, 0, -6), new Vector3(-12, 0, 9) };
                    var frogs = new BugFrogNPC[nests.Length]; var previous = new Vector3[nests.Length];
                    for (int i = 0; i < nests.Length; i++)
                    { frogs[i] = new GameObject("RegressionDepartmentFrog").AddComponent<BugFrogNPC>(); frogs[i].Initialize(BugFrogTier.Syntax2Dollar, nests[i]); previous[i] = frogs[i].transform.position; }
                    var airborne = new bool[frogs.Length];
                    var landed = new bool[frogs.Length];
                    for (int frame = 0; frame < 220; frame++)
                    {
                        Frames(1);
                        for (int i = 0; i < frogs.Length; i++)
                        {
                            var pos = frogs[i].transform.position; var step = pos - previous[i]; step.y = 0;
                            if (!(step.magnitude <= .7f && Mathf.Abs(pos.x - nests[i].x) <= 3.25f && Mathf.Abs(pos.z - nests[i].z) <= 3.25f))
                                throw new InvalidOperationException($"Department frog {i + 1} teleported or escaped its nest");
                            if (!(pos.y >= -.05f && pos.y <= .8f))
                                throw new InvalidOperationException($"Department frog {i + 1} left its hop height range");
                            if (pos.y > .1f) airborne[i] = true;
                            if (airborne[i] && pos.y <= .03f) landed[i] = true;
                            previous[i] = pos;
                        }
                    }
                    for (int i = 0; i < frogs.Length; i++)
                        Check(landed[i], $"Department frog {i + 1} took off and landed inside its own nest bounds");
                    SceneManager.LoadScene("Floor4_Security"); Frames(8);
                    var p = PlayerFPSController.Instance;
                    var director = Floor4Director.Instance;
                    Check(p && director && (director.LaserMask & 1) == 0, "Security player and enabled laser bank are available");
                    p.RestoreSavedPose(new Vector3(0, .05f, 20), 180, 0, 100, 100);
                    var root = new GameObject("RegressionHighLaser"); root.SetActive(false);
                    var laser = root.AddComponent<F4LaserHazard>(); laser.Index = 0;
                    var a = new GameObject("BeamStart").transform; var b = new GameObject("BeamEnd").transform;
                    a.SetParent(root.transform); b.SetParent(root.transform); a.position = new Vector3(-2, 1.5f, 20); b.position = new Vector3(2, 1.5f, 20);
                    laser.BeamStart = a; laser.BeamEnd = b;
                    holdControl = true; Frames(15); VerifyControlDelivery(true);
                    Check(p.IsCrouching && p.GetComponent<CharacterController>().height < 1.25f, "Actual Ctrl input lowers physical player capsule");
                    root.SetActive(true);
                    VerifyBeamPulse(laser, p, true);
                    holdControl = false; Frames(15); VerifyControlDelivery(false);
                    VerifyBeamPulse(laser, p, false);
                    int oldMask = director.LaserMask;
                    director.DisableLaser(laser.Index);
                    Check(director.LaserMask == (oldMask | (1 << laser.Index)), "Only the completed laser node is disabled");
                    float health = p.Health;
                    bool stayedDark = true;
                    for (int frame = 0; frame < 130; frame++)
                    {
                        Frames(1);
                        stayedDark &= laser.Line && !laser.Line.enabled;
                        if (p.Health != health)
                            throw new InvalidOperationException("Player took damage after disabling the beam");
                    }
                    Check(stayedDark, "Disabled beam stays dark and harmless beyond a full pulse cycle");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                AudioListener.volume = 0f;
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                keyboard = null; holdControl = false;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
                InputSystem.settings.backgroundBehavior = oldBackground;
                Application.logMessageReceived -= OnLog;
                restorePreferences();
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "department-hazards-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentHazardsRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
