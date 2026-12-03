#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
        static BatchPlayModeLoop loop;
        static GameStateManager G => GameStateManager.Instance;
        static PlayerFPSController P => PlayerFPSController.Instance;
        static Floor2Director D2 => Floor2Director.Instance;
        static Floor3Director D3 => Floor3Director.Instance;
        static Floor4Director D4 => Floor4Director.Instance;
        static void Frames(int n) { for (int i = 0; i < n; i++) loop.Frame(); }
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
        static void Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Atomic disk save succeeds");
            int previous = G.GetInstanceID();
            Check(GameSaveSystem.LoadNow(), "Disk save accepted for load"); Frames(6);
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
        static void Down(MonoBehaviour boss, Transform visual, Quaternion initial, string label)
        {
            // Hitstop uses WaitForSecondsRealtime: the batch pump can advance 32
            // captured frames before its 55 ms wall-clock wait has elapsed. Wait
            // on the actual pose, with a real deadline, without changing game time.
            var deadline = System.Diagnostics.Stopwatch.StartNew();
            while (visual && Quaternion.Angle(initial, visual.localRotation) < 70 && deadline.Elapsed.TotalSeconds < 5)
            {
                Frames(1);
                System.Threading.Thread.Sleep(1);
            }
            Check(visual && visual.gameObject.activeInHierarchy, label + " leaves a visible defeated body");
            Check(!boss.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), label + " disables all combat colliders");
            Check(!visual.GetComponentsInChildren<Animator>(true).Any(a => a.enabled)
                && !visual.GetComponentsInChildren<Animation>(true).Any(a => a.enabled), label + " stops character animation");
            Check(!boss.GetComponentsInChildren<Light>(true).Any(l => l.enabled), label + " switches off boss lights");
            Check(Quaternion.Angle(initial, visual.localRotation) > 45, label + $" reaches a fallen pose (angle={Quaternion.Angle(initial, visual.localRotation)}, delta={Time.deltaTime}, capture={Time.captureDeltaTime}, scale={Time.timeScale}, active={boss.isActiveAndEnabled}, screen={G.CurrentScreen})");
            var renderers = visual.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            Check(renderers.Length > 0 && renderers.Min(r => r.bounds.min.y) >= boss.transform.position.y - .1f,
                label + " keeps the defeated model above the floor");
        }
        static GameObject Panel(GameScreen screen)
        {
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            return ((Dictionary<GameScreen, GameObject>)typeof(GameUIManager).GetField("_panels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui))[screen];
        }
        static Button Button(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == name);
        static void Finale(int verdict)
        {
            var panel = Panel(GameScreen.Victory);
            Check(G.CurrentScreen == GameScreen.Victory && panel.activeInHierarchy, "F4 exit displays the actual finale panel");
            Check(!Panel(GameScreen.Playing).activeInHierarchy, "Finale hides gameplay HUD");
            var poster = panel.transform.Find("VictoryReceiptCard/VictoryPosterColumn");
            Check(poster && !poster.gameObject.activeInHierarchy, "Finale excludes the Floor 1 ending illustration");
            string text = string.Join(" ", panel.GetComponentsInChildren<Text>().Select(t => t.text)).ToLowerInvariant();
            Check(text.Contains(verdict == 1 ? "seal" : "audit"), "Finale recaps the selected archive verdict " + verdict);
            var next = Button("Btn_VictoryFreeRoam");
            Check(next.interactable && next.GetComponentInChildren<Text>().text == "NEW GAME", "Finale presents a working New Game button");
            Check(Button("Btn_VictoryMainMenu").interactable, "Finale presents a working Main Menu button");
        }
        static void Floor2()
        {
            var b = D2.Boss; var rest = b.VisualRoot.localRotation;
            Check(!b.Active && !b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled,
                "GP002/004 Max is hidden and noncolliding before his ceiling entrance");
            Feedback(() => S2(Floor2StationKind.VerdictContain).Interact(P.gameObject), "Premature Max verdict");
            Feedback(() => S2(Floor2StationKind.Exit).Interact(P.gameObject), "Premature Floor 2 exit");
            Check(!D2.Finished && D2.Verdict == 0 && !CampaignLiftTransition.IsActive, "Unsigned Floor 2 cannot leave");
            G.PocketFrogCount = 1; G.PocketFrogValue = 2;
            Feedback(() => S2(Floor2StationKind.Intake).Interact(P.gameObject), "Partial onboarding delivery");
            D2.Briefed = true;
            _ = D2.Objective; long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) _ = D2.Objective;
            report.idleObjectiveBytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(report.idleObjectiveBytes == 0, "PERF002 Unchanged Floor 2 objective allocates zero bytes over 1000 polls");
            string oldObjective = D2.Objective; D2.FrogsDelivered++;
            Check(D2.Objective != oldObjective, "Objective cache invalidates when delivery progress changes");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), true, "F2 precombat station"); Frames(25);
            // Fixture: independent objective progression is covered by Floor2RegressionValidator.
            D2.CompletedNodes = 7; S2(Floor2StationKind.BossStart).Interact(P.gameObject); Frames(70);
            Check(b.Active && b.VisualRoot.gameObject.activeInHierarchy, "Max emerges through his real entrance update");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), false, "F2 combat station");
            Reload(); b = D2.Boss;
            Check(b.Active, "F2 active encounter survives reload");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), false, "F2 combat station after load");
            for (int i = 0; i < 3; i++) b.DamageMonitor(i, Hit(10000)); Frames(3);
            Check(b.ApplyDamage(Hit(100000)) && b.Defeated, "Max is defeated through monitor and body damage gates"); Frames(32);
            Down(b, b.VisualRoot, rest, "Max"); Reload(); b = D2.Boss;
            Down(b, b.VisualRoot, rest, "Reloaded Max");
            Supply(() => S2(Floor2StationKind.Coffee).Interact(P.gameObject), true, "F2 postcombat station");
            b.ResetEncounter(); Check(!b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled, "Max reset returns hidden ceiling staging");
        }
        static void Floor3()
        {
            SceneManager.LoadScene("Floor3_Fintech"); Frames(6);
            var b = D3.Boss; var rest = b.VisualRoot.localRotation;
            Check(!b.Active && !b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled,
                "GP002 Leviathan starts hidden under the closed shaft");
            Feedback(() => S3(Floor3StationKind.SettlementFixed).Interact(P.gameObject), "Premature settlement");
            Feedback(() => S3(Floor3StationKind.Exit).Interact(P.gameObject), "Premature Floor 3 exit");
            Check(!D3.Finished && D3.Verdict == 0 && !CampaignLiftTransition.IsActive, "Unsigned Floor 3 cannot leave");
            G.PocketFrogCount = 1; G.PocketFrogValue = 2;
            Feedback(() => S3(Floor3StationKind.ExchangeFeed).Interact(P.gameObject), "Partial exchange delivery");
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), true, "F3 precombat station"); Frames(25);
            D3.FeedOnline = D3.PowerOnline = true; D3.CoolingMask = 7;
            Vector3 cover = b.ShaftCover.localPosition;
            S3(Floor3StationKind.BossStart).Interact(P.gameObject); Frames(3);
            Check(b.Active && !b.VisualRoot.gameObject.activeInHierarchy, "Leviathan stays hidden while shaft begins opening");
            Frames(16);
            Check(b.VisualRoot.gameObject.activeInHierarchy && Vector3.Distance(cover, b.ShaftCover.localPosition) > 7.5f,
                "Leviathan rises only after shaft cover has opened");
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), false, "F3 combat station");
            Reload(); b = D3.Boss;
            Check(b.Active && b.CaptureState().Intro > 0 && !b.GetComponent<Collider>().enabled,
                "Leviathan intro position and collision gate survive reload"); Frames(70);
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), false, "F3 combat station after load");
            // Fixture heat reaches the actual valve gate; no defeated flag or health bypass.
            b.Heat = 80; S3(Floor3StationKind.CryoValve).Interact(P.gameObject);
            Check(b.CoreExposed && b.DamageCore(Hit(100000)) && b.Defeated, "Leviathan defeated through station cryo and exposed core damage"); Frames(32);
            Down(b, b.VisualRoot, rest, "Leviathan"); Reload(); b = D3.Boss;
            Down(b, b.VisualRoot, rest, "Reloaded Leviathan");
            Supply(() => S3(Floor3StationKind.Coffee).Interact(P.gameObject), true, "F3 postcombat station");
            b.ResetEncounter(); Check(!b.VisualRoot.gameObject.activeInHierarchy && !b.GetComponent<Collider>().enabled, "Leviathan reset hides him beneath shaft");
        }
        static void Floor4(int verdict)
        {
            SceneManager.LoadScene("Floor4_Security"); Frames(6);
            var b = D4.Boss; var rest = b.VisualRoot.localRotation;
            Check(Vector3.Distance(b.transform.position, b.UpperAnchor.position) < .01f && !b.GetComponent<Collider>().enabled,
                "GP002 Warden waits at upper anchor with combat collision disabled");
            Feedback(() => S4(Floor4StationKind.VerdictSeal).Interact(P.gameObject), "Premature archive verdict");
            Feedback(() => S4(Floor4StationKind.Exit).Interact(P.gameObject), "Premature final exit");
            Check(!D4.Finished && D4.Verdict == 0 && G.CurrentScreen == GameScreen.Playing, "Unsigned final exit cannot end campaign");
            G.PocketFrogCount = 1; G.PocketFrogValue = 2;
            Feedback(() => S4(Floor4StationKind.LeakIntake).Interact(P.gameObject), "Partial leak delivery");
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), true, "F4 precombat station"); Frames(25);
            D4.LeaksSealed = D4.IdentityVerified = true; D4.LaserMask = 7;
            Vector3 staged = b.transform.position; S4(Floor4StationKind.BossStart).Interact(P.gameObject);
            Check(b.Active && Vector3.Distance(staged, b.transform.position) < .01f, "Starting Warden does not teleport visible body to balcony"); Frames(65);
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), false, "F4 combat station"); Reload(); b = D4.Boss;
            Check(b.Active, "F4 active encounter survives reload");
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), false, "F4 combat station after load");
            for (int i = 0; i < 4; i++) b.DamageDrone(i, Hit(10000)); Frames(45);
            Check(b.Grounded && b.ApplyDamage(Hit(100000)) && b.Defeated, "Warden defeated through all drones, landing and body damage"); Frames(32);
            Down(b, b.VisualRoot, rest, "Warden"); Reload(); b = D4.Boss;
            Down(b, b.VisualRoot, rest, "Reloaded Warden");
            Supply(() => S4(Floor4StationKind.Coffee).Interact(P.gameObject), true, "F4 postcombat station");
            S4(verdict == 1 ? Floor4StationKind.VerdictSeal : Floor4StationKind.VerdictPublish).Interact(P.gameObject);
            Feedback(() => S4(Floor4StationKind.Exit).Interact(P.gameObject), "Final campaign exit"); Frames(2);
            Check(D4.Finished && D4.Verdict == verdict, "Final exit records chosen verdict"); Finale(verdict);
            Button("Btn_VictoryMainMenu").onClick.Invoke(); Frames(2);
            Check(G.CurrentScreen == GameScreen.MainMenu && Panel(GameScreen.MainMenu).activeInHierarchy && !Panel(GameScreen.Victory).activeInHierarchy,
                "Actual finale Main Menu button displays main menu");
            // Load the exit's own autosave rather than overwriting it from Main Menu.
            Check(GameSaveSystem.LoadNow(), "Final exit autosave can be loaded"); Frames(6); Finale(verdict);
            Button("Btn_VictoryFreeRoam").onClick.Invoke(); Frames(6);
            Check(SceneManager.GetActiveScene().name == "Floor1_Entropic" && G.CurrentFloor == 1 && CampaignProgress.Active == null,
                "Actual finale New Game button loads fresh Floor 1");
            Check(G.Cash == 0 && G.TotalEarned == 0 && !G.BossDefeated && !G.IsFloor2Unlocked && G.Verdict == AgentVerdict.Pending,
                "New Game clears previous campaign rewards and progress");
            Check(G.CurrentScreen == GameScreen.Eyecatch && Panel(GameScreen.Eyecatch).activeInHierarchy,
                "New Game displays the actual Floor 1 introduction");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var files = new Dictionary<string, byte[]>();
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" }) files[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string[] floats = { "HTVC_FOV", "HTVC_MouseSens", "HTVC_Vol_Master", "HTVC_Vol_Music", "HTVC_Vol_Sfx", "HTVC_Vol_Voice" };
            string[] ints = { "HTVC_ResW", "HTVC_ResH", "HTVC_Fullscreen", "HTVC_VSync", "HTVC_Quality" };
            var floatPrefs = floats.ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetFloat(k)));
            var intPrefs = ints.ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetInt(k)));
            bool hadLanguage = PlayerPrefs.HasKey("HTVC_Language"); string language = PlayerPrefs.GetString("HTVC_Language");
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
                using (loop = new BatchPlayModeLoop())
                {
                    loop.Enter(); Frames(6); LocalizationDB.SetLanguage("en"); Frames(2);
                    Floor2(); Floor3(); Floor4(1); Floor4(2);
                }
                Check(report.errors.Count == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                Application.logMessageReceived -= OnLog;
                LocalizationDB.SetLanguage(hadLanguage ? language : "ru");
                if (!hadLanguage) PlayerPrefs.DeleteKey("HTVC_Language");
                foreach (var p in floatPrefs) { if (p.Value.exists) PlayerPrefs.SetFloat(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); }
                foreach (var p in intPrefs) { if (p.Value.exists) PlayerPrefs.SetInt(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); }
                PlayerPrefs.Save();
                foreach (var f in files) { if (f.Value != null) File.WriteAllBytes(f.Key, f.Value); else if (File.Exists(f.Key)) File.Delete(f.Key); }
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "department-review-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentReviewRegression] {report.status}: {report.passed} checks");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
