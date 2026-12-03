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
                loop.Frame();
            }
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
                    var nests = new[] { new Vector3(-15, 0, -4), new Vector3(15, 0, -6), new Vector3(-12, 0, 9) };
                    var frogs = new BugFrogNPC[nests.Length]; var previous = new Vector3[nests.Length];
                    for (int i = 0; i < nests.Length; i++)
                    { frogs[i] = new GameObject("RegressionDepartmentFrog").AddComponent<BugFrogNPC>(); frogs[i].Initialize(BugFrogTier.Syntax2Dollar, nests[i]); previous[i] = frogs[i].transform.position; }
                    int airborne = 0;
                    for (int frame = 0; frame < 220; frame++)
                    {
                        Frames(1);
                        for (int i = 0; i < frogs.Length; i++)
                        {
                            var pos = frogs[i].transform.position; var step = pos - previous[i]; step.y = 0;
                            if (step.magnitude > .7f) throw new InvalidOperationException("Department frog teleported toward Floor 1 atrium");
                            if (Mathf.Abs(pos.x - nests[i].x) > 3.25f || Mathf.Abs(pos.z - nests[i].z) > 3.25f) throw new InvalidOperationException("Department frog escaped its local nest bounds");
                            if (pos.y > .1f) airborne++; previous[i] = pos;
                        }
                    }
                    Check(airborne > 30, "Three department frogs complete actual hops without atrium teleport or nest escape");
                    SceneManager.LoadScene("Floor4_Security"); Frames(8);
                    var p = PlayerFPSController.Instance; p.RestoreSavedPose(new Vector3(0, .05f, 20), 180, 0, 100, 100);
                    var root = new GameObject("RegressionHighLaser"); root.SetActive(false);
                    var laser = root.AddComponent<F4LaserHazard>(); laser.Index = 0;
                    var a = new GameObject("BeamStart").transform; var b = new GameObject("BeamEnd").transform;
                    a.SetParent(root.transform); b.SetParent(root.transform); a.position = new Vector3(-2, 1.5f, 20); b.position = new Vector3(2, 1.5f, 20);
                    laser.BeamStart = a; laser.BeamEnd = b;
                    holdControl = true; Frames(15); VerifyControlDelivery(true);
                    Check(p.IsCrouching && p.GetComponent<CharacterController>().height < 1.25f, "Actual Ctrl input lowers physical player capsule");
                    root.SetActive(true); float health = p.Health; Frames(105);
                    Check(Mathf.Abs(p.Health - health) < .1f, "Crouched player passes beneath live 1.5m beam without damage");
                    holdControl = false; Frames(15); VerifyControlDelivery(false); p.Health = p.MaxHealth; Frames(105);
                    Check(!p.IsCrouching && p.Health < p.MaxHealth, "Standing in the same live beam causes damage");
                    Floor4Director.Instance.DisableLaser(0); p.Health = p.MaxHealth; Frames(105);
                    Check(p.Health == p.MaxHealth, "Completing the laser node safely disables its beam");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                keyboard = null; holdControl = false;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
                InputSystem.settings.backgroundBehavior = oldBackground;
                Application.logMessageReceived -= OnLog;
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "department-hazards-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentHazardsRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
