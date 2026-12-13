#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    // Review repair regression. Objective setup is an explicit fixture; station callbacks,
    // damage gates, scene lifecycle, disk saves and actual finale buttons are production code.
    // Does not certify visual quality, navigation or audible output.
    public static class DepartmentReviewRegressionValidator
    {
        [Serializable] sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public int passed;
            public List<string> checks = new(), errors = new();
            public long idleObjectiveBytes;
        }
        static Report report;
        static ReviewPlaySession loop;
        static GameStateManager G => GameStateManager.Instance;
        static PlayerFPSController P => PlayerFPSController.Instance;
        static Floor2Director D2 => Floor2Director.Instance;
        static Floor3Director D3 => Floor3Director.Instance;
        static Floor4Director D4 => Floor4Director.Instance;
        static void Check(bool ok, string description)
        { if (!ok) throw new InvalidOperationException(description); report.passed++; report.checks.Add(description); }
        static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        static DamageInfo Hit(float amount) => new DamageInfo { Amount = amount, Kind = DamageKind.SolderingIron, HitPoint = Vector3.up, HitDirection = Vector3.forward, Instigator = P.gameObject };
        static Floor2InteractableStation S2(Floor2StationKind kind) => Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None).First(s => s.Kind == kind);
        static Floor3Station S3(Floor3StationKind kind) => Object.FindObjectsByType<Floor3Station>(FindObjectsSortMode.None).First(s => s.Kind == kind);
        static Floor4Station S4(Floor4StationKind kind) => Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None).First(s => s.Kind == kind);
        static void Feedback(Action action, string label)
        {
            string text = null;
            void Handler(string value, float duration) { if (duration > 0) text = value; }
            G.OnBannerRequested += Handler;
            try { action(); } finally { G.OnBannerRequested -= Handler; }
            Check(!string.IsNullOrWhiteSpace(text), label + " emits visible feedback");
        }
        static async Task Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Atomic disk save succeeds");
            int previous = G.GetInstanceID();
            Check(GameSaveSystem.LoadNow(), "Disk save accepted for load"); await loop.Frames(6);
            Check(G.GetInstanceID() != previous, "Load recreates gameplay scene");
        }
        static void Supply(Action action, bool available, string label)
        {
            P.Health = 21; G.CoffeeCharges = 0;
            if (available) action(); else Feedback(action, label);
            Check(available ? P.Health == P.MaxHealth && G.CoffeeCharges == G.MaxCoffeeCharges
                : P.Health == 21 && G.CoffeeCharges == 0, label + (available ? " restores supplies" : " cannot heal or refill"));
            P.Health = P.MaxHealth;
        }
        static async Task Down(MonoBehaviour boss, Transform visual, Quaternion initial, string label)
        {
            // Hitstop uses unscaled wall time. Yield real editor frames until the
            // pose settles, retaining the deadline without blocking the main thread.
            var deadline = System.Diagnostics.Stopwatch.StartNew();
            while (visual && Quaternion.Angle(initial, visual.localRotation) < 70 && deadline.Elapsed.TotalSeconds < 5)
                await loop.Frames(1);
            Check(visual && visual.gameObject.activeInHierarchy, label + " leaves a visible defeated body");
            Check(!boss.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), label + " disables all combat colliders");
            Check(!visual.GetComponentsInChildren<Animator>(true).Any(a => a.enabled)
                && !visual.GetComponentsInChildren<Animation>(true).Any(a => a.enabled), label + " stops character animation");
            Check(!boss.GetComponentsInChildren<Light>(true).Any(l => l.enabled), label + " switches off boss lights");
            Check(Quaternion.Angle(initial, visual.localRotation) > 45, label + $" reaches a fallen pose (angle={Quaternion.Angle(initial, visual.localRotation)}, delta={Time.deltaTime}, capture={Time.captureDeltaTime}, scale={Time.timeScale}, active={boss.isActiveAndEnabled}, screen={G.CurrentScreen})");
            var renderers = visual.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();
            Check(renderers.Length > 0 && renderers.Min(r => r.bounds.min.y) >= boss.transform.position.y - .1f,
                label + " keeps the defeated model above the floor");
        }
        static GameObject Panel(GameScreen screen)
        {
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            return ((Dictionary<GameScreen, GameObject>)typeof(GameUIManager).GetField("_panels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui))[screen];
        }
        static Button FinaleButton(string name) => Panel(GameScreen.Victory).GetComponentsInChildren<Button>()
            .Single(b => b.name == name && b.isActiveAndEnabled && b.IsInteractable());
        static void Finale(int verdict)
        {
            var panel = Panel(GameScreen.Victory);
            Check(G.CurrentScreen == GameScreen.Victory && panel.activeInHierarchy, "F4 exit displays the actual finale panel");
            Check(!Panel(GameScreen.Playing).activeInHierarchy, "Finale hides gameplay HUD");
            var poster = panel.transform.Find("VictoryReceiptCard/VictoryPosterColumn");
            Check(poster && !poster.gameObject.activeInHierarchy, "Finale excludes the Floor 1 ending illustration");
            Check(D4.Finished && D4.Verdict == verdict, "Finale retains the chosen archive verdict " + verdict);
            var recap = panel.GetComponentsInChildren<Text>().Single(t => t.name == "VictorySub");
            string expected = verdict == 1 ? "ARCHIVE SEALED." : "ARCHIVE OPENED FOR AUDIT.";
            Check(recap.isActiveAndEnabled && recap.text.Split('\n')[0] == expected, "Finale shows the selected verdict on the receipt");
            Check(FinaleButton("Btn_VictoryFreeRoam").GetComponentInChildren<Text>().text == "NEW GAME", "Finale presents the New Game button");
            Check(FinaleButton("Btn_VictoryMainMenu").GetComponentInChildren<Text>().text == "MAIN MENU", "Finale presents the Main Menu button");
        }
        static async Task Floor2()
        {
            var b = D2.Boss; var rest = b.VisualRoot.localRotation;
            Check(!b.Active && !b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled,
                "GP002/004 Max is hidden and noncolliding before his ceiling entrance");
            Feedback(() => S2(Floor2StationKind.VerdictContain).Interact(P.gameObject), "Premature Max verdict");
            Feedback(() => S2(Floor2StationKind.Exit).Interact(P.gameObject), "Premature Floor 2 exit");
            Check(!D2.Finished && D2.Verdict == 0 && !CampaignLiftTransition.IsActive, "Unsigned Floor 2 cannot leave");
            G.PocketFrogCount = 1;
            int beforeFrog = G.Cash;
            Feedback(() => S2(Floor2StationKind.Intake).Interact(P.gameObject), "Partial onboarding delivery");
            Check(G.Cash == beforeFrog + 1 && D2.FrogsDelivered == 1 && (D2.CompletedNodes & 1) == 0 && G.PocketFrogCount == 0 && G.PocketFrogValue == 0,
                "Onboarding credits only the delivered frog and consumes its inventory value");
            D2.Briefed = true;
            _ = D2.Objective; long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) _ = D2.Objective;
            report.idleObjectiveBytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(report.idleObjectiveBytes == 0, "PERF002 Unchanged Floor 2 objective allocates zero bytes over 1000 polls");
            string oldObjective = D2.Objective; D2.FrogsDelivered++;
            Check(D2.Objective != oldObjective, "Objective cache invalidates when delivery progress changes");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), true, "F2 precombat station"); await loop.Frames(25);
            // Fixture: independent objective progression is covered by Floor2RegressionValidator.
            D2.CompletedNodes = 7;
            var start = S2(Floor2StationKind.BossStart);
            await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), D2.Arena, start, () => b.Active);
            await loop.Frames(70);
            Check(b.Active && b.VisualRoot.gameObject.activeInHierarchy, "Max emerges through his real entrance update");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), false, "F2 combat station");
            await Reload(); b = D2.Boss;
            Check(b.Active, "F2 active encounter survives reload");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), false, "F2 combat station after load");
            float protectedHealth = b.Health;
            Check(!b.CoreExposed && !b.ApplyDamage(Hit(100000)) && b.Health == protectedHealth, "Max rejects body damage while monitors are intact");
            for (int i = 0; i < 3; i++)
                Check(b.DamageMonitor(i, Hit(10000)) && b.MonitorsRemaining == 2 - i, $"Destroying Max monitor {i} removes exactly one shield");
            await loop.Frames(3);
            Check(b.ApplyDamage(Hit(100000)) && b.Defeated, "Max is defeated through monitor and body damage gates"); await loop.Frames(32);
            await Down(b, b.VisualRoot, rest, "Max"); await Reload(); b = D2.Boss;
            await Down(b, b.VisualRoot, rest, "Reloaded Max");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), true, "F2 postcombat station");
            b.ResetEncounter(); Check(!b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled, "Max reset returns hidden ceiling staging");
        }
        static async Task Floor3()
        {
            SceneManager.LoadScene("Floor3_Fintech"); await loop.Frames(6);
            var b = D3.Boss; var rest = b.VisualRoot.localRotation;
            Check(!b.Active && !b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled,
                "GP002 Leviathan starts hidden under the closed shaft");
            Feedback(() => S3(Floor3StationKind.SettlementFixed).Interact(P.gameObject), "Premature settlement");
            Feedback(() => S3(Floor3StationKind.Exit).Interact(P.gameObject), "Premature Floor 3 exit");
            Check(!D3.Finished && D3.Verdict == 0 && !CampaignLiftTransition.IsActive, "Unsigned Floor 3 cannot leave");
            G.PocketFrogCount = 1;
            Feedback(() => S3(Floor3StationKind.ExchangeFeed).Interact(P.gameObject), "Exchange before power and cooling");
            Check(!D3.FeedOnline && G.PocketFrogCount == 1 && G.PocketFrogValue == 1, "Unpowered exchange rejects synchronization without consuming frogs");
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), true, "F3 precombat station"); await loop.Frames(25);
            D3.FeedOnline = D3.PowerOnline = true; D3.CoolingMask = 7;
            var hatch = b.ShaftHatch;
            Check(hatch && hatch.isActiveAndEnabled && hatch.Left && hatch.Right &&
                hatch.Left.localPosition == hatch.LeftClosed && hatch.Right.localPosition == hatch.RightClosed,
                "Both shaft leaves start in their closed positions");
            var start = S3(Floor3StationKind.BossStart);
            await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), D3.Arena, start, () => b.Active);
            await loop.Frames(3);
            Check(b.Active && !b.VisualRoot.gameObject.activeInHierarchy, "Leviathan stays hidden while shaft begins opening");
            await loop.Frames(16);
            Check(b.VisualRoot.gameObject.activeInHierarchy &&
                hatch.LeftClosed.x - hatch.Left.localPosition.x >= 4f && hatch.Right.localPosition.x - hatch.RightClosed.x >= 4f,
                "Leviathan rises after both shaft leaves clear the four-metre half-opening");
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), false, "F3 combat station");
            await Reload(); b = D3.Boss;
            Check(b.Active && b.CaptureState().Intro > 0 && !b.GetComponent<Collider>().enabled,
                "Leviathan intro position and collision gate survive reload"); await loop.Frames(70);
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), false, "F3 combat station after load");
            // Fixture heat reaches the actual valve gate; no defeated flag or health bypass.
            float protectedHealth = b.Health;
            Check(!b.CoreExposed && !b.DamageCore(Hit(100000)) && b.Health == protectedHealth, "Leviathan rejects damage to the armored core");
            b.Heat = 80; S3(Floor3StationKind.CryoValve).Interact(P.gameObject);
            Check(b.CoreExposed && b.DamageCore(Hit(100000)) && b.Defeated, "Leviathan defeated through station cryo and exposed core damage"); await loop.Frames(32);
            await Down(b, b.VisualRoot, rest, "Leviathan"); await Reload(); b = D3.Boss;
            await Down(b, b.VisualRoot, rest, "Reloaded Leviathan");
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), true, "F3 postcombat station");
            b.ResetEncounter(); Check(!b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled, "Leviathan reset hides him beneath shaft");
        }
        static async Task Floor4(int verdict)
        {
            SceneManager.LoadScene("Floor4_Security"); await loop.Frames(6);
            var b = D4.Boss; var rest = b.VisualRoot.localRotation;
            Check(Vector3.Distance(b.transform.position, b.UpperAnchor.position) < .01f && !b.GetComponent<Collider>().enabled,
                "GP002 Warden waits at upper anchor with combat collision disabled");
            Feedback(() => S4(Floor4StationKind.VerdictSeal).Interact(P.gameObject), "Premature archive verdict");
            Feedback(() => S4(Floor4StationKind.Exit).Interact(P.gameObject), "Premature final exit");
            Check(!D4.Finished && D4.Verdict == 0 && G.CurrentScreen == GameScreen.Playing, "Unsigned final exit cannot end campaign");
            G.PocketFrogCount = 1;
            Feedback(() => S4(Floor4StationKind.LeakIntake).Interact(P.gameObject), "Archive conclusion without evidence");
            Check(!D4.LeaksSealed && D4.EvidenceChoice == 0 && G.PocketFrogCount == 1 && G.PocketFrogValue == 1,
                "Incomplete audit cannot seal the leak or consume frogs");
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), true, "F4 precombat station"); await loop.Frames(25);
            D4.LeaksSealed = D4.IdentityVerified = true; D4.LaserMask = 7;
            Vector3 staged = b.transform.position;
            var start = S4(Floor4StationKind.BossStart);
            await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), D4.Arena, start, () => b.Active);
            Check(b.Active && Vector3.Distance(staged, b.transform.position) < .01f, "Starting Warden does not teleport visible body to balcony"); await loop.Frames(65);
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), false, "F4 combat station"); await Reload(); b = D4.Boss;
            Check(b.Active, "F4 active encounter survives reload");
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), false, "F4 combat station after load");
            float protectedHealth = b.Health;
            Check(!b.Grounded && !b.ApplyDamage(Hit(100000)) && b.Health == protectedHealth, "Airborne Warden rejects body damage");
            for (int i = 0; i < 4; i++)
                Check(b.DamageDrone(i, Hit(10000)), $"Warden drone {i} accepts its disabling hit");
            await loop.Frames(45);
            Check(b.Grounded && b.ApplyDamage(Hit(100000)) && b.Defeated, "Warden defeated through all drones, landing and body damage"); await loop.Frames(32);
            await Down(b, b.VisualRoot, rest, "Warden"); await Reload(); b = D4.Boss;
            await Down(b, b.VisualRoot, rest, "Reloaded Warden");
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), true, "F4 postcombat station");
            S4(verdict == 1 ? Floor4StationKind.VerdictSeal : Floor4StationKind.VerdictPublish).Interact(P.gameObject);
            Check(D4.Verdict == verdict && !D4.Finished, "Signing alone does not exit the tower");
            var exit = S4(Floor4StationKind.Exit);
            var door = D4.ExitPresentation;
            Check(door && door.isActiveAndEnabled && door.Portal, "The emergency exit has a physical doorway");
            Feedback(() => exit.Interact(P.gameObject), "Final campaign exit");
            for (int i = 0; i < 360 && !door.DoorOpen && !D4.Finished; i++) await loop.Frames(1);
            Check(door.DoorOpen && !D4.Finished && G.CurrentScreen == GameScreen.Playing,
                "The leaves open before passage, without triggering Victory");
            // Use the accessible second interaction at the open door. The input
            // campaign separately walks across the threshold with the keyboard.
            exit.Interact(P.gameObject);
            for (int i = 0; i < 180 && !D4.Finished; i++) await loop.Frames(1);
            await loop.Frames(2);
            Check(D4.Finished && D4.Verdict == verdict, "Final exit records chosen verdict"); Finale(verdict);
            FinaleButton("Btn_VictoryMainMenu").onClick.Invoke(); await loop.Frames(2);
            Check(G.CurrentScreen == GameScreen.MainMenu && Panel(GameScreen.MainMenu).activeInHierarchy && !Panel(GameScreen.Victory).activeInHierarchy,
                "Actual finale Main Menu button displays main menu");
            // Load the exit's own autosave rather than overwriting it from Main Menu.
            Check(GameSaveSystem.LoadNow(), "Final exit autosave can be loaded"); await loop.Frames(6); Finale(verdict);
            FinaleButton("Btn_VictoryFreeRoam").onClick.Invoke(); await loop.Frames(6);
            Check(SceneManager.GetActiveScene().name == "Floor1_Entropic" && G.CurrentFloor == 1 && CampaignProgress.Active == null,
                "Actual finale New Game button loads fresh Floor 1");
            Check(G.Cash == 0 && G.TotalEarned == 0 && !G.BossDefeated && !G.IsFloor2Unlocked && G.Verdict == AgentVerdict.Pending,
                "New Game clears previous campaign rewards and progress");
            Check(G.CurrentScreen == GameScreen.Eyecatch && Panel(GameScreen.Eyecatch).activeInHierarchy,
                "New Game displays the actual Floor 1 introduction");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var files = new Dictionary<string, byte[]>();
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" }) files[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var restorePreferences = DepartmentRegressionFixture.CapturePreferences();
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
                await using (loop = new ReviewPlaySession())
                {
                    await loop.Enter(); await loop.Frames(6);
                    LocalizationDB.SetLanguage("en"); await loop.Frames(2);
                    await Floor2(); await Floor3(); await Floor4(1); await Floor4(2);
                }
                Check(report.errors.Count == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                AudioListener.volume = 0f;
                Application.logMessageReceived -= OnLog;
                foreach (var f in files) { if (f.Value != null) File.WriteAllBytes(f.Key, f.Value); else if (File.Exists(f.Key)) File.Delete(f.Key); }
                restorePreferences();
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "department-review-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentReviewRegression] {report.status}: {report.passed} checks");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
