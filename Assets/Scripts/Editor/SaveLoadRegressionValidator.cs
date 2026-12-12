#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Separate persistence regression: real scene reloads and normal gameplay state APIs.</summary>
    public static class SaveLoadRegressionValidator
    {
        [Serializable] private sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public int passed, exceptions;
            public List<string> checks = new(), errors = new();
        }
        private static Report report;
        private static ReviewPlaySession loop;
        private static GameStateManager G => GameStateManager.Instance;
        private static PlayerFPSController P => PlayerFPSController.Instance;
        private static WeaponSystem W => WeaponSystem.Instance;
        private static ElevatorBossController B => ElevatorBossController.Instance;
        internal static string CheckpointPath => Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");

        internal static IDisposable PreserveCheckpointFiles() => new CheckpointScope();

        private sealed class CheckpointScope : IDisposable
        {
            private readonly string archive;
            private readonly FileStream guard;
            private readonly List<(string live, string original)> files = new();
            private bool disposed;

            internal CheckpointScope()
            {
                string save = CheckpointPath;
                string directory = Path.GetDirectoryName(save);
                Directory.CreateDirectory(directory);
                archive = Path.Combine(directory, "htvc-checkpoint-qa-" + Guid.NewGuid().ToString("N"));
                guard = new FileStream(save + ".qa-lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None, 4096, FileOptions.DeleteOnClose);
                try
                {
                    // Same-volume moves keep the original bytes recoverable even if the Editor is killed.
                    Directory.CreateDirectory(archive);
                    foreach (string path in new[] { save, save + ".bak", save + ".tmp" })
                    {
                        string original = Path.Combine(archive, Path.GetFileName(path));
                        try { File.Move(path, original); }
                        catch (FileNotFoundException) { original = null; }
                        files.Add((path, original));
                    }
                }
                catch
                {
                    Dispose(); // Only paths already isolated are eligible for restoration.
                    throw;
                }
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                var failures = new List<Exception>();
                try
                {
                    foreach (var file in files)
                    {
                        try
                        {
                            File.Delete(file.live);
                            if (file.original != null) File.Move(file.original, file.live);
                        }
                        catch (Exception ex) { failures.Add(ex); }
                    }
                    if (failures.Count != 0)
                        throw new AggregateException("Checkpoint restoration failed. Originals retained at " + archive, failures);
                    if (Directory.Exists(archive)) Directory.Delete(archive);
                }
                finally { guard.Dispose(); }
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            report.checks.Add(message);
            report.passed++;
        }
        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack);
        }
        private static async Task Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Checkpoint saved");
            var source = G;
            int floor = source.CurrentFloor;
            string scene = source.gameObject.scene.name;
            var restored = await LoadCheckpointAsync(() => loop.Frames(1));
            Check(restored.CurrentFloor == floor && restored.gameObject.scene.name == scene,
                "Loaded checkpoint resumed the shift on the saved floor and scene");
        }

        internal static GameStateManager LoadCheckpoint(BatchPlayModeLoop runner) =>
            LoadCheckpointAsync(() => { runner.Frame(); return Task.CompletedTask; }).GetAwaiter().GetResult();

        private static async Task<GameStateManager> LoadCheckpointAsync(Func<Task> frame)
        {
            var source = G;
            if (!GameSaveSystem.LoadNow())
                throw new InvalidOperationException("The QA checkpoint was rejected.");
            // LoadNow queues a scene change. Start applies the snapshot on a later frame.
            for (int i = 0; i < 120; i++)
            {
                await frame();
                var restored = G;
                if (restored && restored != source && restored.HasStartedShift) return restored;
            }
            throw new InvalidOperationException("The saved shift did not resume in a fresh scene.");
        }

        private static async Task VerifyCheckpointRecovery(string save, int victoryCash)
        {
            string backup = save + ".bak";
            byte[] victoryCheckpoint = File.ReadAllBytes(save);
            G.SetScreen(GameScreen.Pause);
            Check(GameSaveSystem.SaveNow() && File.ReadAllBytes(backup).SequenceEqual(victoryCheckpoint),
                "Saving the new shift leaves the completed shift available as a backup");

            var future = JObject.Parse(File.ReadAllText(save));
            future["Version"] = int.MaxValue;
            File.WriteAllText(save, future.ToString());
            byte[] futureBytes = File.ReadAllBytes(save);
            var pausedShift = G;
            Check(!GameSaveSystem.LoadNow(), "A newer checkpoint does not silently roll back to an older backup");
            Check(!GameSaveSystem.SaveNow(), "This build refuses to overwrite a newer checkpoint");
            await loop.Frames(2);
            Check(G == pausedShift && G.CurrentScreen == GameScreen.Pause && G.Cash == 0 &&
                File.ReadAllBytes(save).SequenceEqual(futureBytes) && File.ReadAllBytes(backup).SequenceEqual(victoryCheckpoint),
                "Rejecting a newer checkpoint preserves the paused shift and both files");

            File.WriteAllText(save, "{");
            var recovered = await LoadCheckpointAsync(() => loop.Frames(1));
            Check(recovered.CurrentScreen == GameScreen.Victory && recovered.Verdict == AgentVerdict.Contained &&
                recovered.Cash == victoryCash, "A truncated primary restores the completed shift from backup");
            Check(GameSaveSystem.SaveNow() && File.ReadAllBytes(backup).SequenceEqual(victoryCheckpoint),
                "Saving after recovery repairs the primary without rotating corrupt data into the backup");
            File.Delete(backup); // Prove the repaired primary loads without a fallback.
            var primary = await LoadCheckpointAsync(() => loop.Frames(1));
            Check(primary.CurrentScreen == GameScreen.Victory && primary.Verdict == AgentVerdict.Contained &&
                primary.Cash == victoryCash, "The repaired primary independently resumes the same verdict and reward");
        }

        private static async Task CheckLastFrog(string save)
        {
            G.StartNewShift(true);
            await loop.Frames(12);
            var frogs = BugFrogManager.Instance;
            int quota = EconomyProgressionConfig.GetMaxFrogsPerFloor();
            Check(frogs.UncaughtOnFloor == quota && frogs.TotalSpawnedOnFloor == 1,
                "The tracker counts both active frogs and future arrivals");
            Check(GameSaveSystem.SaveNow(), "Saved with a live frog");
            var snapshot = JObject.Parse(File.ReadAllText(save));
            snapshot["Floor1Frogs"]["Issued"] = quota;
            var sceneStations = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None);
            var coffee = sceneStations.Single(o => o.Kind == StationKind.CoffeeMachine);
            var tracker = sceneStations.Single(o => o.Kind == StationKind.BugTerminal);
            var coffeePosition = coffee.transform.position;
            var trackerFacing = tracker.transform.rotation;
            var fixtures = snapshot["Stations"];
            fixtures.Single(o => (string)o["Key"] == coffee.SaveKey)["Position"] =
                new JObject { ["x"] = 2.96f, ["y"] = 0f, ["z"] = 12.22f };
            fixtures.Single(o => (string)o["Key"] == tracker.SaveKey)["Rotation"] =
                new JObject { ["x"] = 0f, ["y"] = 0f, ["z"] = 0f, ["w"] = 1f };
            File.WriteAllText(save, snapshot.ToString());
            await LoadCheckpointAsync(() => loop.Frames(1));
            await loop.Frames(3);
            frogs = BugFrogManager.Instance;
            InteractableStation Tracker() => Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                .First(s => s.Kind == StationKind.BugTerminal);
            var terminal = Tracker();
            var machine = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                .Single(o => o.Kind == StationKind.CoffeeMachine);
            Check(Vector3.Distance(machine.transform.position, coffeePosition) < .001f &&
                Quaternion.Angle(terminal.transform.rotation, trackerFacing) < .1f,
                "Loading an earlier floor plan preserves the authored coffee and tracker placements");
            Check(frogs.RemainingFloorFrogs == 0 && frogs.UncaughtOnFloor == 1 && terminal.GetPromptText().Contains("1"),
                "Last live frog is still available after restoring the issued quota");
            var last = Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None).Single();
            const int amount = 1;
            Check(last.DollarValue == amount, "One dollar per frog");
            last.Interact(P.gameObject);
            Check(frogs.UncaughtOnFloor == 0 && G.PocketFrogCount == 1 && terminal.GetPromptText().Contains("$" + amount),
                "Final catch immediately changes the prompt to the actual deposit");
            Check(GameSaveSystem.SaveNow(), "Saved final catch before deposit");
            var legacyPocket = JObject.Parse(File.ReadAllText(save));
            legacyPocket["PocketFrogValue"] = 40;
            File.WriteAllText(save, legacyPocket.ToString());
            await LoadCheckpointAsync(() => loop.Frames(1));
            terminal = Tracker();
            Check(G.PocketFrogCount == 1 && G.PocketFrogValue == 1 && G.PocketFrogPayout == 1 &&
                terminal.GetPromptText().Contains("$1"), "Legacy $40 pocket is repriced, not the cash balance");
            int balance = G.Cash;
            terminal.Interact(P.gameObject);
            Check(G.Cash == balance + amount && G.PocketFrogCount == 0, "Final deposit pays once");
            await Reload();
            terminal = Tracker();
            string banner = null;
            void Observe(string message, float seconds) => banner = message;
            G.OnBannerRequested += Observe;
            terminal.Interact(P.gameObject);
            G.OnBannerRequested -= Observe;
            Check(BugFrogManager.Instance.UncaughtOnFloor == 0 && G.Cash == balance + amount &&
                terminal.GetPromptText().IndexOf('$') < 0 && banner == G.GetCurrentObjectiveText() && !string.IsNullOrEmpty(banner),
                "Exhausted tracker survives reload and offers the next objective without paying twice");

            G.MetVeronika = true;
            foreach (BugFrogTier tier in Enum.GetValues(typeof(BugFrogTier)))
            {
                var frog = new GameObject("PriceProbe").AddComponent<BugFrogNPC>();
                frog.Initialize(tier, P.transform.position + P.transform.forward);
                Check(frog.DollarValue == 1 && frog.GetPromptText().Contains("$1"), "Unit quote for " + tier);
                Object.Destroy(frog.gameObject);
                G.AddPocketFrog();
            }
            int batchSize = Enum.GetValues(typeof(BugFrogTier)).Length;
            int beforeBatch = G.Cash;
            Check(G.DepositPocketFrogs() == batchSize && G.Cash == beforeBatch + batchSize &&
                G.DepositPocketFrogs() == 0, "One dollar each without a batch bonus");
            await loop.Frames(6);
            Check(G.Cash == beforeBatch + batchSize, "No automatic grant overwrites the tracker receipt");
            int beforeShop = G.Cash;
            G.SetScreen(GameScreen.Shop);
            Check(G.Cash == beforeShop + EconomyProgressionConfig.MicroGrantFloor1Amount &&
                G.TryBuyWeapon(0) && G.Cash == beforeShop + EconomyProgressionConfig.MicroGrantFloor1Amount - 15,
                "The grant at HR separately covers the first net");
            G.SetScreen(GameScreen.Playing);
        }

        private static async Task CheckBaitArrivals(string save)
        {
            // Save while the floor is empty, both before and after the
            // first arrival. A population count cannot distinguish them.
            G.FreeWifiBaitActive = true;
            G.FreeWifiBaitTimer = 30f;
            G.ActiveBaitPosition = new Vector3(-3f, .05f, 6f);
            P.RestoreSavedPose(G.ActiveBaitPosition, 0, 0, 100, 100);
            await loop.Frames(2);
            G.SetScreen(GameScreen.Pause); await Reload();
            var pending = JObject.Parse(File.ReadAllText(save))["Floor1Arrivals"];
            Check((bool)pending["DistanceHintShown"] && !(bool)pending["WaveStarted"],
                "Nearby player saw the distance reminder before the first arrival");
            P.RestoreSavedPose(PlayerFPSController.LobbyRespawn, 0, 0, 100, 100);
            await loop.Frames(3);
            var wave = VibeCoderManager.Instance;
            Check(wave.ActiveCoders.Count == 1, "First bait arrival is immediate after stepping away");
            Object.Destroy(wave.ActiveCoders[0].gameObject);
            await loop.Frames(2);
            G.SetScreen(GameScreen.Pause); await Reload();
            await loop.Frames(3);
            Check(VibeCoderManager.Instance.ActiveCoders.Count == 0,
                "Reloading an emptied lure does not grant another immediate arrival");
            var beforeArrival = JObject.Parse(File.ReadAllText(save))["Floor1Arrivals"];
            Check((bool)beforeArrival["WaveStarted"] && (int)beforeArrival["NextSpecies"] == 1 &&
                (float)beforeArrival["Remaining"] > 0, "Empty lure retained queue and cooldown");
            G.SetScreen(GameScreen.Pause);
            Check(GameSaveSystem.SaveNow(), "Resumed lure saved again");
            var afterArrival = JObject.Parse(File.ReadAllText(save))["Floor1Arrivals"];
            Check((int)afterArrival["NextSpecies"] == 1 &&
                (float)afterArrival["Remaining"] <= (float)beforeArrival["Remaining"],
                "Continue never restarts the arrival clock or rewinds the species queue");
            G.FreeWifiBaitActive = false;
            G.FreeWifiBaitTimer = 0;
            G.SetScreen(GameScreen.Playing);
        }

        private static async Task CheckInternDelivery()
        {
            // Keep the player's coder in hand throughout the intern's separate pickup and delivery.
            var drone = HowToVibeCoder.Soul.InternDroneCompanion.Instance;
            var cargo = VibeCoderManager.Instance.SpawnNextCoder();
            Check(drone && cargo, "Solo intern and a separate delivery target are present");
            int handSpecies = ((VibeCoderNPC)G.CarriedCoder).SpeciesIndex, cargoSpecies = cargo.SpeciesIndex;
            int beforeSeats = G.SeatedCodersCount, beforeSales = G.TotalCodersSoldToHr;
            bool HandIntact() => G.CarriedCoder is VibeCoderNPC hand && hand.State == CoderAIState.Carried &&
                hand.SpeciesIndex == handSpecies;
            var command = drone.GetType().GetMethod("HandleCommandKey",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            void CommandIntern() => command.Invoke(drone, new object[] { P, G });
            P.RestoreSavedPose(new Vector3(-3f, .05f, 4f), 0, 0, 100, 100);
            cargo.DropFromCarry(new Vector3(-3f, .01f, 6f));
            var start = new Vector3(6f, .05f, 6f);
            drone.transform.position = start;
            CommandIntern();
            G.SetScreen(GameScreen.Pause); await Reload();
            drone = HowToVibeCoder.Soul.InternDroneCompanion.Instance;
            Check(drone.State == HowToVibeCoder.Soul.InternDroneState.MovingToCoder &&
                Vector3.Distance(drone.transform.position, start) < 1.5f && HandIntact(),
                "Intern resumes the pickup from the saved position without snapping back to the player");
            for (int i = 0; i < 80 && !drone.IsHaulingCoder; i++) await loop.Frames(1);
            Check(drone.IsHaulingCoder && drone.State == HowToVibeCoder.Soul.InternDroneState.HaulingToDesk,
                "Resumed pickup reaches its target and selects an open desk");
            var route = VibeCoderManager.CapturePopulation().Single(n => n.Delivery.IsHauling).Delivery;
            G.SetScreen(GameScreen.Pause); await Reload();
            drone = HowToVibeCoder.Soul.InternDroneCompanion.Instance;
            var loads = VibeCoderManager.CapturePopulation().Where(n => n.State == CoderAIState.Carried).ToArray();
            Check(HandIntact() && drone.IsHaulingCoder && loads.Length == 2 && !string.IsNullOrEmpty(route.DeskKey) &&
                loads.Count(n => n.SpeciesIndex == cargoSpecies && n.Delivery.State == route.State &&
                    n.Delivery.DeskKey == route.DeskKey) == 1 && G.SeatedCodersCount == beforeSeats,
                "Player and intern retained distinct cargo; the same desk is targeted without early credit");
            CommandIntern();
            G.SetScreen(GameScreen.Pause); await Reload();
            drone = HowToVibeCoder.Soul.InternDroneCompanion.Instance;
            Check(drone.IsHaulingCoder && drone.State == HowToVibeCoder.Soul.InternDroneState.HaulingToVeronika &&
                HandIntact() && G.TotalCodersSoldToHr == beforeSales,
                "Continue preserves the HR diversion without a premature sale");
            for (int i = 0; i < 160 && drone.IsHaulingCoder; i++) await loop.Frames(1);
            await loop.Frames(2);
            Check(!drone.IsHaulingCoder && HandIntact() && G.TotalCodersSoldToHr == beforeSales + 1 &&
                G.SeatedCodersCount == beforeSeats, "Only the intern's cargo was delivered to HR");
            G.SetScreen(GameScreen.Pause); await Reload();
            Check(HandIntact() && G.TotalCodersSoldToHr == beforeSales + 1 &&
                VibeCoderManager.CapturePopulation().Count(n => n.State == CoderAIState.Carried) == 1 &&
                !HowToVibeCoder.Soul.InternDroneCompanion.Instance.IsHaulingCoder,
                "Completed intern delivery does not replay or duplicate the cargo on Continue");
        }

        private static async Task CheckDeskReminder(string save)
        {
            VibeCoderNPC Worker() => Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None)
                .Single(n => n.State == CoderAIState.SeatedAtDesk);
            foreach (bool shiny in new[] { false, true })
            {
                var npc = Worker();
                npc.SeatAtWorkstation(npc.transform.position, npc.transform.rotation, .9f);
                G.SetScreen(GameScreen.Pause);
                Check(GameSaveSystem.SaveNow(), "Saved a worker just before a distraction");
                var file = JObject.Parse(File.ReadAllText(save));
                var desk = file["Coders"].Single(n => (int)n["State"] == (int)CoderAIState.SeatedAtDesk);
                Check(Math.Abs((float)desk["WorkSecondsLeft"] - .9f) < .001f, "Exact work timer captured");
                desk["Shiny"] = shiny;
                var station = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                    .Single(d => d.Kind == StationKind.GalleyWorkstation && d.IsOccupied);
                string key = station.SaveKey;
                Check((string)desk["DeskKey"] == key, "Workstation identity saved with its employee");
                if (!shiny)
                {
                    // Reproduce a pre-chair save on the back of the partition.
                    ((JObject)desk).Remove("DeskKey");
                    var legacy = station.transform.position + station.transform.forward * 1.05f;
                    desk["Position"] = new JObject { ["x"] = legacy.x, ["y"] = legacy.y, ["z"] = legacy.z };
                }
                File.WriteAllText(save, file.ToString());
                await LoadCheckpointAsync(() => loop.Frames(1));
                npc = Worker();
                station = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None).Single(d => d.SaveKey == key);
                Check(Vector3.Distance(npc.transform.position, station.SeatPosition) < .01f &&
                    Vector3.Dot(npc.transform.forward, station.transform.forward) > .99f,
                    "Worker faces the correct monitor from the chair, legacy=" + !shiny);
                for (int i = 0; i < 80 && !npc.IsSlacking; i++) await loop.Frames(1);
                Check(npc.IsSlacking && G.SlackingCount == 1, "The remaining work interval survives reload");
                G.SetScreen(GameScreen.Pause);
                await Reload();
                var savedBreak = JObject.Parse(File.ReadAllText(save))["Coders"]
                    .Single(n => (int)n["State"] == (int)CoderAIState.SeatedAtDesk);
                Check((float)savedBreak["BreakSecondsLeft"] >= 16f && (float)savedBreak["BreakSecondsLeft"] <= 24f &&
                    (float)savedBreak["WorkSecondsLeft"] == 0f, "Break time saved separately from work");
                npc = Worker();
                await loop.Frames(2);
                if (shiny)
                {
                    Check(!npc.transform.Find("ShinyAuraRing").gameObject.activeSelf &&
                        !npc.transform.Find("ShinySparkleParticles").gameObject.activeSelf &&
                        !npc.GetComponentsInChildren<LineRenderer>().Any(l => l.name.StartsWith("Shiny")),
                        "Seated rarity markers keep the keyboard and face clear");
                }
                Check(npc.IsShiny == shiny && npc.CanInteract() && G.SlackingCount == 1,
                    "A distracted worker stays distracted after Continue, shiny=" + shiny);
                int cash = G.Cash;
                npc.Interact(P.gameObject);
                npc.Interact(P.gameObject);
                Check(G.Cash == cash + 15 && !npc.CanInteract() && !npc.IsSlacking && G.SlackingCount == 0,
                    "One reminder consumes the distraction and pays exactly once");
                Check(npc.transform.Find("Status").gameObject.activeSelf == shiny, "Reminder restores original badge visibility");
                G.SetScreen(GameScreen.Pause);
                await Reload();
                Check(!Worker().IsSlacking && !Worker().CanInteract() && G.SlackingCount == 0,
                    "A completed reminder cannot be claimed again on Continue");
                var last = JObject.Parse(File.ReadAllText(save))["Coders"]
                    .Single(n => (int)n["State"] == (int)CoderAIState.SeatedAtDesk);
                Check((float)last["WorkSecondsLeft"] >= 32f && (float)last["WorkSecondsLeft"] <= 42f,
                    "The resumed work interval is saved");
            }

            // Give the worker a short remainder, not a fresh 16-24 second break after loading.
            var worker = Worker();
            worker.SeatAtWorkstation(worker.transform.position, worker.transform.rotation, .9f, distracted: true);
            G.SetScreen(GameScreen.Pause);
            await loop.Frames(3);
            await Reload();
            worker = Worker();
            var paused = JObject.Parse(File.ReadAllText(save))["Coders"]
                .Single(n => (int)n["State"] == (int)CoderAIState.SeatedAtDesk);
            Check(worker.IsSlacking && Math.Abs((float)paused["BreakSecondsLeft"] - .9f) < .001f,
                "Pause freezes a break and Continue preserves its remainder");
            int awards = 0;
            void CountAward(int amount, string reason) { if (amount == 15 && !string.IsNullOrEmpty(reason)) awards++; }
            G.OnCashEarned += CountAward;
            try
            {
                for (int i = 0; i < 80 && worker.IsSlacking; i++) await loop.Frames(1);
                Check(!worker.IsSlacking && !worker.CanInteract() && G.SlackingCount == 0,
                    "Worker resumes without player input when the saved break expires");
                worker.Interact(P.gameObject);
                Check(awards == 0, "Neither waiting nor a late reminder grants the bonus");
            }
            finally { G.OnCashEarned -= CountAward; }
        }

        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = CheckpointPath;
            Application.logMessageReceived += OnLog;
            try
            {
                using (PreserveCheckpointFiles())
                await using (loop = new ReviewPlaySession())
                {
                    string directory = Path.GetDirectoryName(save);
                    string temporaryPattern = Path.GetFileName(save) + ".*.tmp";
                    var existingTemporaries = new HashSet<string>(Directory.GetFiles(directory, temporaryPattern));
                    EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                    await loop.Enter(); await loop.Frames(3); G.StartNewShift(true); await loop.Frames(2);
                    G.AddCash(2000);
                    Check(G.TryBuyWeapon(0), "Net purchased through normal economy");
                    Check(G.AcceptContract(2), "Fintech contract accepted");
                    Check(GameSaveSystem.SaveNow(), "Initial contract checkpoint saved");
                    byte[] firstCheckpoint = File.ReadAllBytes(save);
                    G.AddCash(175);
                    const float savedYaw = 137f;
                    P.RestoreSavedPose(PlayerFPSController.LobbyRespawn, savedYaw, -12f, 64f, 73f);
                    G.SetScreen(GameScreen.Pause);
                    int savedCash = G.Cash;
                    float shift = G.ShiftTimer;
                    await Reload();
                    Check(firstCheckpoint.Length > 0 && File.Exists(save + ".bak") &&
                        File.ReadAllBytes(save + ".bak").SequenceEqual(firstCheckpoint),
                        "Replacing a checkpoint retained the previous bytes as backup");
                    Check(G.Cash == savedCash && G.HasWeapon(WeaponType.CaptureNet), "Cash and purchased inventory survived");
                    Check(P.transform.position.y < -3.2f && Mathf.Abs(Mathf.DeltaAngle(P.CurrentYaw, savedYaw)) < .1f &&
                        Mathf.Abs(P.CurrentPitch + 12f) < .1f, "Basement height, yaw and pitch survived");
                    Check(Mathf.Abs(P.Health - 64f) < .1f, "Health survived");
                    Check(G.ShiftTimer >= shift && G.ShiftTimer < shift + 1f, "Shift time resumed rather than resetting");
                    var contract = G.CaptureContracts();
                    Check(contract.ActiveIndex == 2 && contract.TotalEarned - contract.EarnedAtAcceptance == 175,
                        "Active contract retained exactly $175 in qualifying earnings");
                    G.AddCash(224);
                    Check(G.ActiveContractIndex == 2 && G.CompletedContracts == 0,
                        "Restored contract remains active one dollar below its target");
                    G.AddCash(1);
                    Check(G.CompletedMask == (1 << 2) && G.CompletedContracts == 1 && G.ActiveContractIndex == -1,
                        "Restored contract completed exactly once at its target");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(G.CompletedMask == (1 << 2) && G.CompletedContracts == 1 && !G.AcceptContract(2),
                        "Completed contract stayed complete and cannot pay out again after load");

                    await CheckBaitArrivals(save);
                    var station = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                        .Where(s => s.Kind == StationKind.GalleyWorkstation)
                        .OrderBy(s => s.SaveKey, StringComparer.Ordinal).First();
                    var desks = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                        .Where(d => d.Kind == StationKind.GalleyWorkstation).ToArray();
                    Check(desks.Length == 4 && desks.All(d => d.transform.Find(InteractableStation.WorkSeat) &&
                        d.transform.InverseTransformPoint(d.SeatPosition).z < -.6f &&
                        Vector3.Distance(d.SeatPosition, d.transform.Find("f1_keyboard_75").position) < 1f),
                        "All four chairs are on the keyboard side within reach");
                    var chairs = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                        .Where(m => m.name == "f1_ergo_chair").ToArray();
                    Check(desks.All(d => chairs.Count(m => Vector3.Distance(m.bounds.center,
                        d.SeatPosition + Vector3.up * .59f) < .6f) == 1), "Each desk has exactly one chair");
                    string stationKey = station.SaveKey;
                    var first = VibeCoderManager.Instance.SpawnNextCoder();
                    first.State = CoderAIState.Subdued; first.Interact(P.gameObject);
                    station.Interact(P.gameObject);
                    var second = VibeCoderManager.Instance.SpawnNextCoder();
                    second.State = CoderAIState.Subdued; second.Interact(P.gameObject);
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(G.SeatedCodersCount == 1 && Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None).Count(n => n.State == CoderAIState.SeatedAtDesk) == 1,
                        "Seated count matches a restored seated actor");
                    station = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None).First(s => s.SaveKey == stationKey);
                    Check(station.IsOccupied && !station.CanInteract(), "Occupied desk cannot grant another seating bonus");
                    Check(G.CarriedCoder is VibeCoderNPC carried && carried.State == CoderAIState.Carried, "Coder in hands survived scene reload");
                    await CheckInternDelivery();
                    G.CarriedCoder = null;
                    foreach (var npc in Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None).Where(n => n.State == CoderAIState.Carried))
                        npc.DropFromCarry(new Vector3(-15, 0, 7));
                    // Match PlayerFPSController's normal throw path before choosing another weapon.
                    W.RestoreWeaponAfterCarry();
                    await loop.Frames(2);

                    await CheckDeskReminder(save);
                    G.OwnedWeaponsMask |= (1 << (int)WeaponType.SolderingIron) | (1 << (int)WeaponType.MicroUzi);
                    G.HasElevatorKeycard = true;
                    W.Equip(WeaponType.MicroUzi); W.UziAmmo = 17;
                    P.RestoreSavedPose(new Vector3(3f, .05f, -7f), 180f, 0f, 100f, 100f);
                    B.TriggerBossSequenceAfterSoldering();
                    for (int i = 0; i < 160 && !B.IsInCombat; i++) await loop.Frames(1);
                    Check(B.IsInCombat, "Boss reached combat through repaired-panel sequence");
                    B.ApplyDamage(new DamageInfo { Amount = 600f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    B.ApplyDamage(new DamageInfo { Amount = 4500f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    float hp = B.Hp, shield = B.ShieldHp;
                    G.OwnedUpgradesMask |= (1 << (int)Sidegrade.Pager) | (1 << (int)Sidegrade.PortableCo2);
                    P.RestoreEquipmentCooldowns(84.5f, 9.5f);
                    Check(W.EquippedWeapon == WeaponType.MicroUzi && W.UziAmmo == 17,
                        $"Pre-save weapon is MicroUzi with 17 rounds (actual {W.EquippedWeapon}/{W.UziAmmo})");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(P.PagerCooldownRemaining > 83.5f && P.PagerCooldownRemaining <= 84.5f &&
                        P.Co2CooldownRemaining > 8.5f && P.Co2CooldownRemaining <= 9.5f,
                        "Loading during combat preserves both active equipment cooldowns");
                    Check(B.IsInCombat && B.Phase == 2 && Mathf.Abs(B.Hp - hp) < .1f && Mathf.Abs(B.ShieldHp - shield) < .1f,
                        "Boss phase, health and shield survived load");
                    Check(G.ElevatorRepaired && !B.DestructibleArenaWall.activeSelf, "Repaired arena is open after load");
                    Check(W.EquippedWeapon == WeaponType.MicroUzi && W.UziAmmo == 17,
                        $"Selected weapon and magazine survived (actual {W.EquippedWeapon}/{W.UziAmmo})");
                    B.ApplyDamage(new DamageInfo { Amount = 100000f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    B.ApplyDamage(new DamageInfo { Amount = 100000f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    for (int i = 0; i < 100 && !B.IsDefeated; i++) await loop.Frames(1);
                    Check(B.IsDefeated && G.BossDefeated, "Boss defeat reached dossier");
                    await Reload();
                    Check(B.IsDefeated && G.CurrentScreen == GameScreen.EscapeDossier, "Unchosen verdict survived load without a dead-end panel");
                    G.ApplyBossVerdict(AgentVerdict.Contained);
                    int finalCash = G.Cash;
                    await Reload();
                    Check(G.Verdict == AgentVerdict.Contained && G.IsFloor2Unlocked && G.Cash == finalCash && G.CurrentScreen == GameScreen.Victory,
                        "Chosen verdict and its single reward survived");
                    G.ApplyBossVerdict(AgentVerdict.Contained);
                    Check(G.Cash == finalCash, "Verdict reward remains idempotent");
                    G.StartNewShift(true); await loop.Frames(5);
                    Check(P.PagerCooldownRemaining == 0f && P.Co2CooldownRemaining == 0f,
                        "Fresh shifts do not inherit equipment cooldowns");
                    Check(G.Cash == 0 && !G.HasWeapon(WeaponType.CaptureNet) && G.CompletedMask == 0 && G.SeatedCodersCount == 0,
                        "New game resets money, inventory, contracts and desks");
                    Check(!G.BossDefeated && !G.ElevatorRepaired && B.State == ElevatorBossState.Inactive && P.transform.position.y < -3f,
                        "New game resets boss and returns to ground hall");
                    await VerifyCheckpointRecovery(save, finalCash);
                    await CheckLastFrog(save);
                    Check(existingTemporaries.SetEquals(Directory.GetFiles(directory, temporaryPattern)) && !File.Exists(save + ".tmp"),
                        "Successful, rejected and recovery saves left no temporary checkpoints behind");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions");
                report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                Application.logMessageReceived -= OnLog;
                string target = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/save-load-regression.json"));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllText(target, JsonUtility.ToJson(report, true));
                Debug.Log($"[SaveLoadRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
