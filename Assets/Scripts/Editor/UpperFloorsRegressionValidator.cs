#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Subsystem regression using actual scenes, gameplay APIs and scene reloads. Not a visual/navigation acceptance test.</summary>
    public static class UpperFloorsRegressionValidator
    {
        [Serializable] private sealed class Report { public string utc, status = "RUNNING", failure; public int passed, exceptions; public List<string> checks = new(), errors = new(); }
        private static Report report;
        private static ReviewPlaySession loop;
        private static GameStateManager G => GameStateManager.Instance;
        private static PlayerFPSController P => PlayerFPSController.Instance;
        private static Floor3Director F3 => Floor3Director.Instance;
        private static Floor4Director F4 => Floor4Director.Instance;
        private static DamageInfo Hit(float amount) => new DamageInfo { Amount = amount, Kind = DamageKind.SolderingIron, HitPoint = Vector3.up, HitDirection = Vector3.forward, Instigator = P.gameObject };
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); report.checks.Add(message); report.passed++; }
        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack);
        }
        private static async Task Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Atomic save succeeds");
            await LoadCheckpoint();
        }
        private static async Task LoadCheckpoint()
        {
            int previous = G.GetInstanceID();
            Check(GameSaveSystem.LoadNow(), "Load accepts current save"); await loop.Frames(6);
            Check(G.GetInstanceID() != previous, "Load recreates the scene");
        }
        private static async Task CheckSecurityReportRecovery(int cash, int earned)
        {
            string save = SaveLoadRegressionValidator.CheckpointPath;
            string backup = save + ".bak";
            byte[] victory = File.ReadAllBytes(save);
            Check(GameSaveSystem.SaveNow() && File.ReadAllBytes(backup).SequenceEqual(victory),
                "The original security finale autosave becomes the recovery checkpoint");
            foreach (bool missing in new[] { false, true })
            {
                string problem = missing ? "missing verdict" : "unsigned finale";
                var primary = JObject.Parse(File.ReadAllText(save));
                var progress = JObject.Parse((string)primary["UpperFloorProgress"]);
                Check((bool)progress["Finished"] && (int)progress["Verdict"] == 2,
                    "Valid signed primary before testing " + problem);
                if (missing) progress.Remove("Verdict");
                else progress["Verdict"] = 0;
                primary["UpperFloorProgress"] = progress.ToString(Newtonsoft.Json.Formatting.None);
                primary["Cash"] = cash + 1; // Distinguish backup recovery from silently fixing the primary.
                File.WriteAllText(save, primary.ToString());
                await LoadCheckpoint();
                Check(F4.Finished && F4.Verdict == 2 && F4.Boss.Defeated && G.CurrentScreen == GameScreen.Victory &&
                    G.Cash == cash && G.TotalEarned == earned, "Recovery preserves the original verdict and balance: " + problem);
                Check(GameSaveSystem.SaveNow() && File.ReadAllBytes(backup).SequenceEqual(victory),
                    "Repair leaves the original backup intact: " + problem);
            }
            File.Delete(backup); // Only this run's files exist inside PreserveCheckpointFiles.
            await LoadCheckpoint();
            Check(F4.Finished && F4.Verdict == 2 && G.CurrentScreen == GameScreen.Victory &&
                G.Cash == cash && G.TotalEarned == earned, "Repaired finale loads independently without a backup");
        }
        private static Floor3Station Station3(Floor3StationKind kind, int index = 0) => Object.FindObjectsByType<Floor3Station>(FindObjectsSortMode.None).First(s => s.Kind == kind && s.Index == index);
        private static Floor4Station Station4(Floor4StationKind kind, int index = 0) => Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None).First(s => s.Kind == kind && s.Index == index);
        private static async Task VerifyFarmPower()
        {
            var panel = Station3(Floor3StationKind.PowerPanel);
            int before = G.Cash, gross = G.TotalEarned;
            bool classic = Array.Exists(Environment.GetCommandLineArgs(), flag =>
                string.Equals(flag, "-storyClassicPower", StringComparison.OrdinalIgnoreCase));
            panel.Interact(P.gameObject);
            if (classic)
            {
                Check(F3.PowerOnline, "Classic panel accepts the complete set in one action");
            }
            else
            {
                await loop.Frames(2);
                var keys = Object.FindObjectsByType<BatchControl>(FindObjectsSortMode.None).OrderBy(k => k.Index).ToArray();
                Check(keys.Length == 4 && keys.All(k => k.CanInteract()), "Solo cabinet has three columns and an enter key");
                Check(!F3.PowerOnline && G.Cash == before && G.TotalEarned == gross, "Basic interaction cannot bypass the PIN");
                var sums = Enumerable.Range(0, 3).Select(F3.ReadBuildSlip).ToArray();
                Check(sums.All(n => n > 0) && sums.Sum() % 2 == 0, "One readable sum for each pair of racks");
                async Task Press(int index)
                {
                    if (!keys[index].CanInteract()) throw new InvalidOperationException("Inactive panel key " + index);
                    keys[index].Interact(P.gameObject);
                    await loop.Frames(1);
                }
                for (int i = 0; i < 3; i++) await Press(i);
                await Press(3);
                Check(!F3.PowerOnline && G.Cash == before && G.TotalEarned == gross, "Wrong PIN keeps the three fuses in place without pay");
                for (int i = 0; i < 3; i++)
                {
                    int digit = sums.Sum() / 2 - sums[(i + 1) % 3];
                    Check(digit >= 0 && digit < 6, "Slip yields a reachable dial position " + i);
                    for (int n = 0; n < digit + (i == 0 ? 6 : 0); n++) await Press(i);
                }
                panel.Electrify(.2f);
                Check(!F3.PowerOnline && G.Cash == before && G.TotalEarned == gross, "A full turn wraps and the correct PIN still requires confirmation");
                await Press(3);
            }
            Check(F3.PowerOnline && F3.FuseMask == 7 && G.Cash > before && G.Cash - before == G.TotalEarned - gross,
                "F3 power and exactly one matching wallet and earnings credit");
            int paid = G.Cash, earned = G.TotalEarned;
            panel.Interact(P.gameObject);
            Check(F3.PowerOnline && G.Cash == paid && G.TotalEarned == earned, "Power check cannot credit again");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            var restorePreferences = DepartmentRegressionFixture.CapturePreferences();
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Floor3_Fintech.unity");
                using (SaveLoadRegressionValidator.PreserveCheckpointFiles())
                await using (loop = new ReviewPlaySession())
                {
                    await loop.Enter(); await loop.Frames(6);
                    Check(G.CurrentFloor == 3 && F3 && F3.Boss && ReferenceEquals(CampaignProgress.Active, F3), "Floor 3 scene connects director, boss and campaign progress");
                    Check(P.transform.position.y > -.5f && P.transform.position.z > 15, "Floor 3 starts at its entrance, not the basement");
                    F3.BeginBoss(); Check(!F3.Boss.Active, "Incomplete farm cannot start boss");
                    string startLocked = Station3(Floor3StationKind.BossStart).GetPromptText();
                    string feedLocked = Station3(Floor3StationKind.ExchangeFeed).GetPromptText();
                    Check(startLocked.Length > 0 && feedLocked.Length > 0, "Offline consoles offer a diagnostic action");
                    Check(!GameSaveSystem.QueueTravelToFloor(4), "Unfinished floor 3 cannot travel to floor 4");
                    Station3(Floor3StationKind.Briefing).Interact(P.gameObject);
                    Station3(Floor3StationKind.PowerPanel).Interact(P.gameObject);
                    Check(!F3.PowerOnline, "Power panel requires the fuses");
                    for (int i = 0; i < 3; i++) Station3(Floor3StationKind.GpuFuse, i).Interact(P.gameObject);
                    await VerifyFarmPower();
                    Station3(Floor3StationKind.CryoValve, 1).Interact(P.gameObject);
                    Check(F3.CoolingMask == 2, "Valve II starts the cooling sequence");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(F3.CoolingMask == 2 && F3.NextCoolingValve == 2, "Reload resumes the unfinished sequence at valve III");
                    Station3(Floor3StationKind.CryoValve, 0).Interact(P.gameObject);
                    Station3(Floor3StationKind.ExchangeFeed).Interact(P.gameObject);
                    Check(F3.PowerOnline && F3.CoolingMask == 0 && !F3.FeedOnline, "Wrong valve resets only the sequence and leaves the exchange locked");
                    foreach (int i in new[] { 1, 2, 0 }) Station3(Floor3StationKind.CryoValve, i).Interact(P.gameObject);
                    string confirm = Station3(Floor3StationKind.ExchangeFeed).GetPromptText();
                    Check(confirm.Length > 0 && confirm != feedLocked && startLocked == Station3(Floor3StationKind.BossStart).GetPromptText(),
                        "Cooling opens quote confirmation but not the start console");
                    Station3(Floor3StationKind.ExchangeFeed).Interact(P.gameObject);
                    Check(F3.FeedOnline, "Exchange confirms the synchronized power and cooling circuits");
                    Check(F3.ReadyForBoss, "Three independent farm objectives unlock encounter");
                    string startReady = Station3(Floor3StationKind.BossStart).GetPromptText();
                    Check(startReady.Length > 0 && startReady != startLocked && Station3(Floor3StationKind.ExchangeFeed).GetPromptText() != confirm,
                        "Synchronized quotes enable startup and replace confirmation with comparison");
                    int cash = G.Cash; F3.SubmitFrogs(); F3.RepairPower(); F3.RegisterCooling(2);
                    Check(G.Cash == cash, "Repeated farm nodes cannot pay twice");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(F3.ReadyForBoss && F3.FuseMask == 7 && G.Cash == cash, "Farm objectives and cash survive reload");
                    Check(startReady == Station3(Floor3StationKind.BossStart).GetPromptText(), "Start prompt survives reload");
                    Check(!Object.FindObjectsByType<Floor3Station>(FindObjectsSortMode.None).Any(s => s.Kind == Floor3StationKind.GpuFuse), "Collected GPU fuses stay consumed");
                    P.Health = 21; G.CoffeeCharges = 0; Station3(Floor3StationKind.Coffee).Interact(P.gameObject);
                    Check(P.Health == P.MaxHealth && G.CoffeeCharges == G.MaxCoffeeCharges, "Farm supplies restore health and coffee without money");
                    await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), F3.Arena, Station3(Floor3StationKind.BossStart), () => F3.Boss.Active);
                    await loop.Frames(75);
                    float hp = F3.Boss.Health; F3.Boss.ApplyDamage(Hit(300));
                    Check(F3.Boss.Health == hp && !F3.Boss.VentCryo(Vector3.zero), "Cold armor blocks damage and premature cryo");
                    for (int frame = 0; frame < 360 && F3.Boss.Heat < 75; frame++) await loop.Frames(1);
                    Check(F3.Boss.Heat >= 75 && F3.Boss.VentCryo(new Vector3(-5, 0, -12)), "Natural overheating allows cryo opening");
                    Check(F3.Boss.ApplyDamage(Hit(10)), "Exposed body accepts damage");
                    float bodyDamage = hp - F3.Boss.Health;
                    hp = F3.Boss.Health;
                    Check(F3.Boss.DamageCore(Hit(10)) && bodyDamage > 0 && Mathf.Abs(hp - F3.Boss.Health - 3f * bodyDamage) < .1f,
                        "Exposed core takes three times the damage of an equal body hit");
                    hp = F3.Boss.Health;
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(F3.Boss.Active && F3.Boss.CoreExposed && Mathf.Abs(F3.Boss.Health - hp) < .1f, "Active Leviathan health and cryo exposure survive reload");
                    P.TakeDamage(10000, F3.Boss.transform.position);
                    Check(G.CurrentScreen == GameScreen.Knockout && !F3.Boss.Active && F3.ReadyForBoss, "Leviathan knockout resets encounter but preserves solved nodes");
                    await loop.Frames(1);
                    Check(!F3.Arena.IsSealed, "Knockout reopens the farm before retry");
                    P.RecoverFromKnockout(); Check(Vector3.Distance(P.transform.position, F3.RespawnPosition) < .5f, "Floor 3 knockout returns to its own checkpoint");
                    await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), F3.Arena, Station3(Floor3StationKind.BossStart), () => F3.Boss.Active);
                    await loop.Frames(75);
                    for (int frame = 0; frame < 360 && F3.Boss.Heat < 75; frame++) await loop.Frames(1);
                    Check(F3.Boss.VentCryo(Vector3.zero), "Leviathan retry remains winnable");
                    F3.Boss.DamageCore(Hit(100000)); Check(F3.Boss.Defeated, "Leviathan defeat unlocks settlement");
                    F3.Settle(1); cash = G.Cash; F3.Settle(2); Check(G.Cash == cash && F3.Verdict == 1, "Settlement choice pays exactly once");
                    F3.CompleteFloor(); G.SetScreen(GameScreen.Pause); await Reload();
                    Check(F3.Finished && F3.Verdict == 1 && G.Cash == cash, "Completed floor 3 and settlement survive reload");
                    Check(GameSaveSystem.QueueTravelToFloor(4), "Signed floor 3 permits real travel to floor 4"); await loop.Frames(8);
                    Check(G.CurrentFloor == 4 && F4 && F4.Boss && ReferenceEquals(CampaignProgress.Active, F4) && G.Cash == cash, "Floor 4 arrival carries cash and selects correct campaign director");
                    UpperFloorsNavigationValidator.VerifyFrogNestKioskClearance(F4, Check);
                    DepartmentHazardsRegressionValidator.VerifyLaserSightlines(F4.gameObject.scene, Check);
                    Check(!F4.ReadyForBoss && F4.Verdict == 0, "New floor does not inherit old encounter progress");
                    F4.BeginBoss(); Check(!F4.Boss.Active, "Incomplete security objectives block Warden");
                    Station4(Floor4StationKind.Briefing).Interact(P.gameObject);
                    Station4(Floor4StationKind.BiometricKey, 0).Interact(P.gameObject); F4.VerifyIdentity();
                    Check(!F4.IdentityVerified, "One biometric key cannot pass polygraph");
                    Station4(Floor4StationKind.AuditTerminal, 1).Interact(P.gameObject);
                    cash = G.Cash;
                    Station4(Floor4StationKind.AuditTerminal, 1).Interact(P.gameObject);
                    Station4(Floor4StationKind.EvidenceReplay).Interact(P.gameObject);
                    Check(F4.AuditMask == 2 && !F4.LeaksSealed && F4.EvidenceChoice == 0 && G.Cash == cash,
                        "Rereading one log cannot pay twice or authorize the replay conclusion");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(F4.AuditMask == 2 && !F4.LeaksSealed && G.Cash == cash, "Partial audit and its reward survive reload");
                    Check(F4.KeyMask == 1 && !Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None).Any(s => s.Kind == Floor4StationKind.BiometricKey && s.Index == 0), "Partial biometric progress and consumed key survive");
                    Station4(Floor4StationKind.BiometricKey, 1).Interact(P.gameObject); Station4(Floor4StationKind.Polygraph).Interact(P.gameObject);
                    Station4(Floor4StationKind.AuditTerminal, 0).Interact(P.gameObject);
                    Station4(Floor4StationKind.AuditTerminal, 2).Interact(P.gameObject);
                    cash = G.Cash;
                    Station4(Floor4StationKind.LeakIntake).Interact(P.gameObject);
                    Check(F4.AuditMask == 7 && !F4.LeaksSealed && F4.EvidenceChoice == 0 && G.Cash == cash,
                        "Incorrect conclusion leaves the completed audit retryable without reward");
                    Station4(Floor4StationKind.EvidenceReplay).Interact(P.gameObject);
                    for (int i = 0; i < 3; i++) Station4(Floor4StationKind.LaserNode, i).Interact(P.gameObject);
                    Check(F4.ReadyForBoss && F4.LaserMask == 7, "Security nodes unlock archive and disable laser network");
                    cash = G.Cash; F4.VerifyIdentity(); F4.SubmitFrogs(); F4.DisableLaser(2); Check(G.Cash == cash, "Security nodes cannot pay twice");
                    await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), F4.Arena, Station4(Floor4StationKind.BossStart), () => F4.Boss.Active);
                    await loop.Frames(65);
                    hp = F4.Boss.Health; F4.Boss.ApplyDamage(Hit(300)); Check(F4.Boss.Health == hp, "Camera shield blocks body damage");
                    Check(F4.Boss.DamageDrone(0, Hit(123)), "First Warden camera accepts damage behind the body shield");
                    var droneHealth = F4.Boss.CaptureState().DroneHealth;
                    Check(droneHealth[0] < F4.Boss.DroneMaxHealth && droneHealth.Skip(1).All(h => h == F4.Boss.DroneMaxHealth),
                        "Camera damage is confined to the targeted channel");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(F4.Boss.Active && droneHealth.SequenceEqual(F4.Boss.CaptureState().DroneHealth), "Active Warden and each camera's damage survive reload");
                    P.TakeDamage(10000, F4.Boss.transform.position);
                    Check(G.CurrentScreen == GameScreen.Knockout && !F4.Boss.Active && F4.ReadyForBoss, "Warden knockout resets fight but preserves objectives");
                    await loop.Frames(1);
                    Check(!F4.Arena.IsSealed, "Knockout reopens the archive before retry");
                    P.RecoverFromKnockout(); Check(Vector3.Distance(P.transform.position, F4.RespawnPosition) < .5f, "Floor 4 knockout returns to security checkpoint");
                    Check(F4.Boss.RemainingDroneHealth == F4.Boss.DroneMaxHealth * 4, "Retry restores all four cameras");
                    await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), F4.Arena, Station4(Floor4StationKind.BossStart), () => F4.Boss.Active);
                    await loop.Frames(65);
                    for (int i = 0; i < 4; i++)
                    {
                        Check(F4.BossHint.Contains($"{4 - i}/4"), $"Warden hint counts {4 - i} surviving cameras");
                        F4.Boss.DamageDrone(i, Hit(10000));
                    }
                    Check(!F4.BossHint.Contains("/4"), "Camera count disappears during landing");
                    await loop.Frames(45);
                    Check(F4.Boss.Grounded && F4.Boss.Phase == 2, "Destroying four cameras brings Warden to lower arena");
                    for (int i = 0; i < 50 && F4.Boss.Phase == 2; i++)
                        F4.Boss.ApplyDamage(Hit(F4.Boss.MaxHealth * .02f));
                    Check(F4.Boss.Active && F4.Boss.Phase == 3, "Low health enters charge phase before defeat");
                    F4.Boss.ApplyDamage(Hit(100000)); Check(F4.Boss.Defeated, "Ground combat can defeat Warden");
                    F4.SignVerdict(2);
                    cash = G.Cash;
                    int earned = G.TotalEarned;
                    await Reload();
                    Check(F4.Boss.Defeated && F4.Verdict == 2 && !F4.Finished && G.CurrentScreen == GameScreen.Playing &&
                        G.Cash == cash && G.TotalEarned == earned, "Signed report survives reload before the security exit");
                    F4.SignVerdict(1);
                    Check(G.Cash == cash && G.TotalEarned == earned && F4.Verdict == 2, "Reload cannot reopen the signed report or pay again");
                    F4.CompleteFloor();
                    Check(F4.Finished && G.CurrentScreen == GameScreen.Victory, "Signed final report opens the victory screen");
                    await LoadCheckpoint();
                    Check(F4.Finished && F4.Verdict == 2 && F4.Boss.Defeated && G.Cash == cash && G.CurrentScreen == GameScreen.Victory,
                        "Finale autosave restores victory, verdict and reward without a manual save");
                    await CheckSecurityReportRecovery(cash, earned);
                    Check(!GameSaveSystem.QueueTravelToFloor(5), "Unbuilt floor 5 is not entered");
                    G.StartNewShift(true); await loop.Frames(6); Check(G.CurrentFloor == 1 && CampaignProgress.Active == null && P.transform.position.y < -3, "New game after floor 4 returns cleanly to floor 1 basement");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                AudioListener.volume = 0f;
                Application.logMessageReceived -= OnLog;
                restorePreferences();
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "upper-floors-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[UpperFloorsRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
