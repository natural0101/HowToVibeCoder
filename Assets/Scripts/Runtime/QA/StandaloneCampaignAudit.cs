// Opt-in runtime end-to-end walkthrough for the built Windows Standalone EXE.
// Runs ONLY when HTVC_AGENT_REVIEW=1 and CLI arg -reviewCampaignSuite <dir> is provided.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HowToVibeCoder.QA
{
    public sealed class StandaloneCampaignAudit : MonoBehaviour
    {
        [Serializable]
        private sealed class Report
        {
            public string status = "RUNNING";
            public string error = "";
            public float audioListenerVolume;
            public bool audioListenerPaused;
            public List<int> floorsVisited = new List<int>();
            public int liftTransitionsTested;
            public bool liftMotorValidBeforeTransitions;
            public bool liftMotorStillValidAfterTransitions;
            public bool liftMotorHeardPlayingDuringRide;
            public string floor2ObjectiveTitle = "";
            public string floor2ObjectiveText = "";
            public string floor2WeaponText = "";
            public bool toiletFlushed;
            public int toiletFlushCount;
            public bool vacuumPresent;
            public bool consoleOpenedAndCommandsRun;
            public List<string> screenshots = new List<string>();
            public List<string> errors = new List<string>();
        }

        private string _folder;
        private readonly Report _report = new Report();
        private bool _finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isEditor || Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1") return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.FindIndex(args, a => a == "-reviewCampaignSuite");
            if (index < 0) return;

            try
            {
                if (index + 1 >= args.Length)
                    throw new InvalidOperationException("Missing -reviewCampaignSuite output directory");
                string allowed = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "teamon-codex-artifacts")) + Path.DirectorySeparatorChar;
                string output = Path.GetFullPath(args[index + 1]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!output.StartsWith(allowed, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(output))
                    throw new InvalidOperationException("Output must be an existing child of TEMP/teamon-codex-artifacts");
                for (var dir = new DirectoryInfo(output); dir != null; dir = dir.Parent)
                    if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidOperationException("Output directory cannot traverse a reparse point");
                if (File.Exists(Path.Combine(output, "campaign-audit.json")))
                    throw new InvalidOperationException("Receipt already exists");

                var go = new GameObject("StandaloneCampaignAudit_ExplicitOptIn");
                DontDestroyOnLoad(go);
                var audit = go.AddComponent<StandaloneCampaignAudit>();
                audit._folder = output;
                Application.targetFrameRate = 30;
                QualitySettings.vSyncCount = 0;
                Application.runInBackground = true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[CampaignAudit] Gate failed: " + ex.Message);
                Application.Quit(11);
            }
        }

        private void Start()
        {
            StartCoroutine(RunRoutine());
        }

        private IEnumerator RunRoutine()
        {
            float deadline = Time.realtimeSinceStartup + 90f;
            while (GameStateManager.Instance == null || GameUIManager.Instance == null)
            {
                if (Time.realtimeSinceStartup > deadline) { Fail("Managers failed to initialize"); yield break; }
                yield return null;
            }

            _report.audioListenerVolume = AudioListener.volume;
            _report.audioListenerPaused = AudioListener.pause;
            if (_report.audioListenerVolume <= 0.01f || _report.audioListenerPaused)
            {
                Fail("Expected unmuted AudioListener in standalone EXE");
                yield break;
            }

            var registry = GameAssetRegistry.Instance;
            _report.liftMotorValidBeforeTransitions = registry != null && registry.GetAudio("SFX/lift_motor") != null;

            yield return WaitSeconds(1.2f);
            yield return CaptureFrame("exe_main_menu.png", "main_menu");
            if (_finished) yield break;

            // 1. Click real Btn_Play -> Intro Chat
            var playBtn = FindUniqueActiveButton("Btn_Play");
            if (playBtn == null) { Fail("Btn_Play not found on MainMenu"); yield break; }
            playBtn.onClick.Invoke();
            yield return WaitSeconds(1.8f);
            yield return CaptureFrame("exe_intro_chat.png", "intro_chat");
            if (_finished) yield break;

            // 2. Enter live Playing state on Floor 1
            var gsm = GameStateManager.Instance;
            gsm.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(0.8f);

            // Unlock soldering iron + keycard + verdict to test real lift transition cleanly
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SolderingIron);
            gsm.HasElevatorKeycard = true;
            WeaponSystem.Instance?.Equip(WeaponType.SolderingIron);
            gsm.BossDefeated = true;
            gsm.ApplyBossVerdict(AgentVerdict.Contained);
            gsm.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(0.8f);
            RecordFloorVisit(1);
            yield return CaptureFrame("exe_floor1_playing.png", "floor1_playing");
            if (_finished) yield break;

            // 3. Ride real CampaignLiftTransition to Floor 2 and verify lift motor audio plays
            yield return RideLiftToFloor(2);
            if (_finished) yield break;
            RecordFloorVisit(2);
            yield return WaitSeconds(1.2f);

            var floor2Ui = GameUIManager.Instance;
            _report.floor2ObjectiveTitle = ReadUiText(floor2Ui, "ObjTitle");
            _report.floor2ObjectiveText = ReadUiText(floor2Ui, "ObjNextStep");
            _report.floor2WeaponText = ReadUiText(floor2Ui, "HudWeapon");

            if (_report.floor2ObjectiveTitle.IndexOf("2", StringComparison.OrdinalIgnoreCase) < 0)
            {
                _report.errors.Add("Floor 2 HUD title unexpected: " + _report.floor2ObjectiveTitle);
            }
            yield return CaptureFrame("exe_floor2_playing.png", "floor2_playing");
            if (_finished) yield break;

            // Exercise real Floor 2 props: toilet flush + robot vacuum + weapon SFX + console ~
            var flush = FindFirstObjectByType<Floor2ToiletFlush>();
            if (flush != null && PlayerFPSController.Instance != null)
            {
                flush.Interact(PlayerFPSController.Instance.gameObject);
                _report.toiletFlushed = flush.FlushCount > 0;
                _report.toiletFlushCount = flush.FlushCount;
            }
            var vacuum = FindFirstObjectByType<Floor2RobotVacuum>();
            _report.vacuumPresent = vacuum != null;

            StudioAudioSystem.Instance?.PlaySfx("shotgun_blast", 0.7f, 1.0f);
            yield return WaitSeconds(0.25f);

            var dc = DeveloperConsoleController.EnsureExists();
            DeveloperConsoleController.IsConsoleEnabledInSettings = true;
            dc.SetConsoleOpen(true);
            dc.ExecuteCommand("sv_cheats 1");
            dc.ExecuteCommand("noclip");
            dc.ExecuteCommand("god");
            _report.consoleOpenedAndCommandsRun = DeveloperConsoleController.IsOpen
                && DeveloperConsoleController.SvCheatsEnabled
                && DeveloperConsoleController.NoclipEnabled
                && DeveloperConsoleController.GodModeEnabled;
            yield return WaitSeconds(0.35f);
            yield return CaptureFrame("exe_floor2_hud_console.png", "floor2_console");
            if (_finished) yield break;
            dc.ExecuteCommand("noclip");
            dc.SetConsoleOpen(false);
            yield return WaitSeconds(0.25f);

            // 4. Ride second lift to Floor 3 -> verifies shared lift_motor AudioClip survived OnDestroy!
            var f2Dir = Floor2Director.Instance;
            if (f2Dir != null) f2Dir.Verdict = 1;
            yield return RideLiftToFloor(3);
            if (_finished) yield break;
            RecordFloorVisit(3);
            yield return WaitSeconds(1.2f);
            yield return CaptureFrame("exe_floor3_playing.png", "floor3_playing");
            if (_finished) yield break;

            // 5. Ride third lift to Floor 4
            var f3Dir = Floor3Director.Instance;
            if (f3Dir != null) f3Dir.Verdict = 1;
            yield return RideLiftToFloor(4);
            if (_finished) yield break;
            RecordFloorVisit(4);
            yield return WaitSeconds(1.2f);
            yield return CaptureFrame("exe_floor4_playing.png", "floor4_playing");
            if (_finished) yield break;

            _report.liftMotorStillValidAfterTransitions =
                GameAssetRegistry.Instance != null && GameAssetRegistry.Instance.GetAudio("SFX/lift_motor") != null;

            if (!_report.liftMotorStillValidAfterTransitions)
                _report.errors.Add("SFX/lift_motor clip became null after lift transitions");
            if (!_report.toiletFlushed)
                _report.errors.Add("Floor2ToiletFlush did not flush");
            if (!_report.consoleOpenedAndCommandsRun)
                _report.errors.Add("DeveloperConsoleController commands failed");
            if (_report.errors.Count > 0)
            {
                Fail(string.Join("; ", _report.errors));
                yield break;
            }

            Finish(true, "");
        }

        private IEnumerator RideLiftToFloor(int targetFloor)
        {
            if (!CampaignLiftTransition.TryBegin(targetFloor))
            {
                Fail("CampaignLiftTransition.TryBegin(" + targetFloor + ") returned false");
                yield break;
            }
            _report.liftTransitionsTested++;

            var liftClip = GameAssetRegistry.Instance != null ? GameAssetRegistry.Instance.GetAudio("SFX/lift_motor") : null;
            float timeout = Time.realtimeSinceStartup + 25f;
            while (CampaignLiftTransition.IsActive)
            {
                if (liftClip != null && !_report.liftMotorHeardPlayingDuringRide)
                {
                    var sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
                    for (int i = 0; i < sources.Length; i++)
                    {
                        var src = sources[i];
                        if (src != null && src.clip == liftClip && src.isPlaying && src.volume > 0f)
                        {
                            _report.liftMotorHeardPlayingDuringRide = true;
                            break;
                        }
                    }
                }
                if (Time.realtimeSinceStartup > timeout)
                {
                    Fail("Lift transition to Floor " + targetFloor + " timed out");
                    yield break;
                }
                yield return null;
            }
            yield return null;
            if (GameStateManager.Instance == null || GameStateManager.Instance.CurrentFloor != targetFloor)
            {
                Fail("Expected floor " + targetFloor + " after lift transition");
            }
        }

        private IEnumerator CaptureFrame(string fileName, string identityPrefix)
        {
            string first = Path.Combine(_folder, fileName);
            string retry = Path.Combine(_folder, "retry_" + fileName);
            int w = Screen.width;
            int h = Screen.height;
            string stamp = identityPrefix + "/" + SceneManager.GetActiveScene().handle + "/" + w + "x" + h;

            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(first);
            var gate = new StandalonePngWriteGate(Time.realtimeSinceStartup, stamp, w, h, first, retry);
            while (true)
            {
                yield return null;
                string nowStamp = identityPrefix + "/" + SceneManager.GetActiveScene().handle + "/" + Screen.width + "x" + Screen.height;
                StandalonePngWriteGate.Decision decision;
                try
                {
                    decision = gate.Observe(Time.realtimeSinceStartup, Time.frameCount, nowStamp);
                }
                catch (Exception ex)
                {
                    Fail(fileName + ": " + ex.Message);
                    yield break;
                }
                if (decision == StandalonePngWriteGate.Decision.Retry)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(retry);
                }
                else if (decision == StandalonePngWriteGate.Decision.Ready)
                {
                    if (!string.Equals(gate.ReadyPath, first, StringComparison.OrdinalIgnoreCase) && File.Exists(gate.ReadyPath))
                    {
                        File.Copy(gate.ReadyPath, first, true);
                        File.Delete(gate.ReadyPath);
                    }
                    _report.screenshots.Add(first);
                    yield break;
                }
            }
        }

        private void RecordFloorVisit(int floor)
        {
            if (!_report.floorsVisited.Contains(floor)) _report.floorsVisited.Add(floor);
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static Button FindUniqueActiveButton(string name)
        {
            if (GameUIManager.Instance == null) return null;
            foreach (var btn in GameUIManager.Instance.GetComponentsInChildren<Button>(false))
                if (btn.name == name) return btn;
            return null;
        }

        private static string ReadUiText(GameUIManager ui, string objectName)
        {
            if (ui == null) return "";
            foreach (var txt in ui.GetComponentsInChildren<Text>(true))
                if (txt.name == objectName) return txt.text ?? "";
            return "";
        }

        private void Fail(string error)
        {
            if (_finished) return;
            _report.errors.Add(error);
            Finish(false, error);
        }

        private void Finish(bool pass, string error)
        {
            if (_finished) return;
            _finished = true;
            _report.status = pass ? "CAMPAIGN_AUDIT_PASS" : "CAMPAIGN_AUDIT_FAIL";
            _report.error = error ?? "";
            File.WriteAllText(Path.Combine(_folder, "campaign-audit.json"), JsonUtility.ToJson(_report, true));
            Debug.Log("[CampaignAudit] " + _report.status + " " + _report.error);
            Application.Quit(pass ? 0 : 12);
        }
    }
}
