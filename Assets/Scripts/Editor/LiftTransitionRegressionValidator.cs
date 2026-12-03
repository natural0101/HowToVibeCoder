#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>Transition-only fixtures begin at signed reports; floor playthroughs are tested separately.</summary>
    public static class LiftTransitionRegressionValidator
    {
        [Serializable] private sealed class Report { public string utc, status = "RUNNING", failure; public int passed, exceptions; public List<string> checks = new(), errors = new(); }
        private static Report report;
        private static BatchPlayModeLoop loop;
        private static GameStateManager G => GameStateManager.Instance;
        private static PlayerFPSController P => PlayerFPSController.Instance;
        private static void Frames(int count) { for (int i = 0; i < count; i++) loop.Frame(); }
        private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); report.passed++; report.checks.Add(label); }
        private static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Exception) report.exceptions++; if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        private static void Ride(int next)
        {
            int departure = G.CurrentFloor, cash = G.Cash, inventory = G.OwnedWeaponsMask;
            float health = P.Health;
            Check(CampaignLiftTransition.TryBegin(next), $"Floor {departure} cabin starts");
            Check(CampaignLiftTransition.IsActive && !CampaignLiftTransition.TryBegin(next), "Second start request is rejected");
            Frames(10); Check(G.CurrentFloor == departure && !GameSaveSystem.IsTravelPending, "Scene remains at departure while doors close");
            Check(!P.enabled && !WeaponSystem.Instance.enabled, "Passenger controls and firing are suspended");
            int frames = 10;
            while (CampaignLiftTransition.IsActive && frames < 600) { Frames(1); frames++; }
            Check(!CampaignLiftTransition.IsActive && frames >= 125, "Complete physical ride takes at least six seconds and releases transition");
            Check(G.CurrentFloor == next && G.CurrentScreen == GameScreen.Playing && !GameSaveSystem.IsTravelPending, "Arrival reaches requested floor and commits checkpoint");
            Check(P.enabled && P.PlayerCamera.enabled && WeaponSystem.Instance.enabled && Time.timeScale == 1, "Arrival restores real player, camera and game clock");
            Check(Vector3.Distance(P.transform.position, new Vector3(0, .05f, 20)) < .5f, "Passenger exits at new floor entrance");
            Check(G.Cash == cash && G.OwnedWeaponsMask == inventory && Mathf.Abs(P.Health - health) < .1f, "Travel preserves cash, inventory and health");
            int before = G.GetInstanceID(); Check(GameSaveSystem.LoadNow(), "Arrival checkpoint loads"); Frames(6);
            Check(G.GetInstanceID() != before && G.CurrentFloor == next && !CampaignLiftTransition.IsActive, "Reload stays on arrived floor without replaying ride");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json"); var originals = new Dictionary<string, byte[]>();
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" }) originals[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            Application.logMessageReceived += OnLog;
            try
            {
                var registry = GameAssetRegistryBuilder.RebuildRegistry(); AssetDatabase.SaveAssets();
                foreach (string model in new[] { "elevator_cabin_interior", "elevator_cabin_upper_shell", "elevator_lobby_facade", "elevator_door_leaf", "prop_elevator_cabin_panel" })
                {
                    var prefab = registry.GetModel("Environment", model);
                    Check(prefab && prefab.GetComponentsInChildren<Renderer>(true).Length > 0,
                        "Standalone registry includes cabin geometry: " + model);
                }
                EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
                using (loop = new BatchPlayModeLoop())
                {
                    loop.Enter(); Frames(4); G.StartNewShift(true); Frames(2);
                    Check(!CampaignLiftTransition.TryBegin(2) && !CampaignLiftTransition.IsActive, "Unsigned floor cannot create a transition");
                    Check(!CampaignLiftTransition.TryBegin(4), "Skipping floors is rejected before mutation");
                    // Signed-report fixture. Boss combat and payout are certified in separate regressions.
                    G.IsFloor2Unlocked = true; G.Verdict = AgentVerdict.Contained; G.BossDefeated = true;
                    G.Cash = 731; G.OwnedWeaponsMask |= (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.SolderingIron); P.Health = 67;
                    Ride(2);
                    Check(!CampaignLiftTransition.TryBegin(3), "Unsigned Floor 2 cannot depart");
                    Floor2Director.Instance.Verdict = 1; Floor2Director.Instance.Finished = true;
                    Ride(3);
                    Check(!CampaignLiftTransition.TryBegin(4), "Unsigned Floor 3 cannot depart");
                    Floor3Director.Instance.Verdict = 1; Floor3Director.Instance.Finished = true;
                    Ride(4);
                    Check(!CampaignLiftTransition.TryBegin(5) && P.enabled, "Unbuilt route is rejected without locking controls");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                Application.logMessageReceived -= OnLog;
                foreach (var entry in originals) { if (entry.Value == null) { if (File.Exists(entry.Key)) File.Delete(entry.Key); } else File.WriteAllBytes(entry.Key, entry.Value); }
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "lift-transition-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[LiftTransitionRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
