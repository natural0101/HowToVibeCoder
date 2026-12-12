#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        private static void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                loop.Frame();
                if (AudioListener.volume != 0f)
                {
                    AudioListener.volume = 0f;
                    throw new InvalidOperationException("The listener was unmuted during the lift regression");
                }
            }
        }
        private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); report.passed++; report.checks.Add(label); }
        private static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Exception) report.exceptions++; if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        private static void CheckRejected(int destination, string label)
        {
            var scene = SceneManager.GetActiveScene();
            int floor = G.CurrentFloor;
            var screen = G.CurrentScreen;
            Check(!CampaignLiftTransition.TryBegin(destination), label);
            Frames(1); // Let a mistakenly queued scene load become observable.
            Check(!CampaignLiftTransition.IsActive && CampaignLiftTransition.DestinationFloor == 0 &&
                !GameSaveSystem.IsTravelPending && SceneManager.GetActiveScene() == scene &&
                G.CurrentFloor == floor && G.CurrentScreen == screen && Time.timeScale == 1f &&
                P.enabled && P.PlayerCamera.enabled && WeaponSystem.Instance.enabled,
                label + ": departure scene and controls remain intact");
        }

        private static void CheckAbortedDeparture(string save)
        {
            var scene = SceneManager.GetActiveScene();
            var passenger = P;
            var screen = G.CurrentScreen;
            var verdict = G.Verdict;
            Check(GameSaveSystem.SaveNow(), "Signed departure checkpoint is available before boarding");
            byte[] checkpoint = File.ReadAllBytes(save);
            int notifications = 0;
            void UnexpectedArrival(int floor) => notifications++;
            GameSaveSystem.OnTravelArrived += UnexpectedArrival;
            CampaignLiftTransition.OnCompleted += UnexpectedArrival;
            try
            {
                Check(CampaignLiftTransition.TryBegin(2), "Cabin accepts the signed departure");
                // Invalidate the permit between boarding and the second check at door closure.
                G.Verdict = AgentVerdict.Pending;
                Check(!GameSaveSystem.LoadNow(), "Manual load cannot replace a passenger's scene mid-ride");
                for (int i = 0; CampaignLiftTransition.IsActive && i < 80; i++) Frames(1);
                Check(!CampaignLiftTransition.IsActive && CampaignLiftTransition.DestinationFloor == 0 &&
                    !GameSaveSystem.IsTravelPending && !string.IsNullOrEmpty(GameSaveSystem.TravelFailureReason),
                    "Revoked departure cancels the cabin and clears the travel request");
                Frames(1);
                Check(notifications == 0 && SceneManager.GetActiveScene() == scene && P == passenger &&
                    G.CurrentFloor == 1 && G.CurrentScreen == screen && P.enabled && P.PlayerCamera.enabled &&
                    WeaponSystem.Instance.enabled && Time.timeScale == 1f,
                    "Cancelled departure restores controls without replacing the passenger or announcing arrival");
                Check(checkpoint.SequenceEqual(File.ReadAllBytes(save)), "Cancelled departure leaves the signed checkpoint unchanged");
            }
            finally
            {
                G.Verdict = verdict;
                GameSaveSystem.OnTravelArrived -= UnexpectedArrival;
                CampaignLiftTransition.OnCompleted -= UnexpectedArrival;
            }
        }

        private static void Ride(int next, string destinationScene)
        {
            int departure = G.CurrentFloor, cash = G.Cash, inventory = G.OwnedWeaponsMask;
            var sourceScene = SceneManager.GetActiveScene();
            float health = P.Health;
            var events = new List<(string phase, int floor)>();
            void Committed(int floor) => events.Add(("committed", floor));
            void Completed(int floor) => events.Add(("completed", floor));
            GameSaveSystem.OnTravelArrived += Committed;
            CampaignLiftTransition.OnCompleted += Completed;
            try
            {
                Check(CampaignLiftTransition.TryBegin(next), $"Floor {departure} cabin starts");
                Check(!CampaignLiftTransition.TryBegin(next) && CampaignLiftTransition.IsActive &&
                    CampaignLiftTransition.DestinationFloor == next, "Duplicate request leaves original ride in progress");
                Frames(10);
                Check(G.CurrentFloor == departure && SceneManager.GetActiveScene() == sourceScene &&
                    !GameSaveSystem.IsTravelPending && events.Count == 0, "Scene remains at departure while doors close");
                Check(!P.enabled && !P.PlayerCamera.enabled && !WeaponSystem.Instance.enabled && Time.timeScale == 0f,
                    "Passenger controls, game camera and clock are suspended");
                var cabin = UnityEngine.Object.FindFirstObjectByType<CampaignLiftTransition>();
                var cabinCamera = cabin.GetComponentInChildren<Camera>();
                Check(cabinCamera && cabinCamera.isActiveAndEnabled && !cabinCamera.targetTexture,
                    "Cabin camera supplies the passenger view while the gameplay camera is suspended");
                int frames = 10;
                while (events.Count == 0 && CampaignLiftTransition.IsActive && frames < 600) { Frames(1); frames++; }
                Check(events.Count == 1 && events[0] == ("committed", next) &&
                    SceneManager.GetActiveScene().name == destinationScene && CampaignLiftTransition.IsActive &&
                    cabinCamera && cabinCamera.isActiveAndEnabled && !P.enabled && !P.PlayerCamera.enabled &&
                    !WeaponSystem.Instance.enabled && !GameSaveSystem.LoadNow(),
                    "Destination checkpoint commits behind closed doors without returning input or allowing reload");
                while (CampaignLiftTransition.IsActive && frames < 600) { Frames(1); frames++; }
                Check(!CampaignLiftTransition.IsActive && frames * Time.captureDeltaTime >= CampaignLiftTransition.RideSeconds - .1f,
                    "Complete physical ride includes full ascent, doors and exit");
                Check(events.Count == 2 && events[0] == ("committed", next) && events[1] == ("completed", next),
                    $"Floor {next}: exactly one arrival checkpoint precedes exactly one ride completion");
                Check(SceneManager.GetActiveScene().name == destinationScene && G.CurrentFloor == next &&
                    G.CurrentScreen == GameScreen.Playing && !GameSaveSystem.IsTravelPending && CampaignLiftTransition.DestinationFloor == 0,
                    "Arrival reaches requested scene and releases destination");
                Check(P.enabled && P.PlayerCamera.enabled && WeaponSystem.Instance.enabled && Time.timeScale == 1, "Arrival restores real player, camera and game clock");
                Check(Vector3.Distance(P.transform.position, new Vector3(0, .05f, 20)) < .5f, "Passenger exits at new floor entrance");
                Check(G.Cash == cash && G.OwnedWeaponsMask == inventory && Mathf.Abs(P.Health - health) < .1f, "Travel preserves cash, inventory and health");
                Frames(1); // Destroy is deferred; the cabin must not keep rendering over the released player.
                Check(!cabinCamera && !cabin, "Completed trip removes its temporary cabin and camera");
                SaveLoadRegressionValidator.LoadCheckpoint(loop);
                Check(SceneManager.GetActiveScene().name == destinationScene &&
                    G.CurrentFloor == next && !CampaignLiftTransition.IsActive && !GameSaveSystem.IsTravelPending && events.Count == 2,
                    "Checkpoint reload stays on arrived floor without replaying ride or arrival events");
                Check(G.Cash == cash && G.OwnedWeaponsMask == inventory && Mathf.Abs(P.Health - health) < .1f,
                    "Reloaded checkpoint retains passenger cash, inventory and health");
            }
            finally
            {
                GameSaveSystem.OnTravelArrived -= Committed;
                CampaignLiftTransition.OnCompleted -= Completed;
            }
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            Application.logMessageReceived += OnLog;
            try
            {
                var registry = GameAssetRegistry.Instance;
                Check(registry, "Bundled cabin registry loads without rebuilding it");
                foreach (string model in new[] { "elevator_cabin_interior", "elevator_cabin_upper_shell", "elevator_lobby_facade", "elevator_door_leaf", "prop_elevator_cabin_panel" })
                {
                    var prefab = registry.GetModel("Environment", model);
                    Check(prefab && prefab.GetComponentsInChildren<Renderer>(true).Length > 0,
                        "Standalone registry includes cabin geometry: " + model);
                }
                using (SaveLoadRegressionValidator.PreserveCheckpointFiles())
                using (loop = new BatchPlayModeLoop())
                {
                    EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                    loop.Enter(); Frames(4); G.StartNewShift(true); Frames(2);
                    CheckRejected(2, "Unsigned Floor 1 cannot depart");
                    // Signed-report fixture. Boss combat and payout are certified in separate regressions.
                    G.IsFloor2Unlocked = true; G.Verdict = AgentVerdict.Contained; G.BossDefeated = true;
                    G.Cash = 731; G.OwnedWeaponsMask |= (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.SolderingIron); P.Health = 67;
                    CheckRejected(4, "Even a signed report cannot skip floors");
                    CheckAbortedDeparture(SaveLoadRegressionValidator.CheckpointPath);
                    Ride(2, "Floor2_HR");
                    CheckRejected(3, "Unsigned Floor 2 cannot depart");
                    Floor2Director.Instance.Verdict = 1; Floor2Director.Instance.Finished = true;
                    Ride(3, "Floor3_Fintech");
                    CheckRejected(4, "Unsigned Floor 3 cannot depart");
                    Floor3Director.Instance.Verdict = 1; Floor3Director.Instance.Finished = true;
                    Ride(4, "Floor4_Security");
                    CheckRejected(5, "Unbuilt route is rejected");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                AudioListener.volume = 0f;
                Application.logMessageReceived -= OnLog;
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "lift-transition-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[LiftTransitionRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
