#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    public static class DepartmentDepthRegressionValidator
    {
        [Serializable] sealed class Report { public string utc, status = "RUNNING", failure; public int passed; public List<string> checks = new(), errors = new(); }
        static Report report;
        static ReviewPlaySession loop;
        static GameStateManager G => GameStateManager.Instance;
        // A fresh upper-floor scene grants emergency cash, which does not count as earned income.
        static bool OnlyStartupGrant => G.MicroGrantsIssued == 1 && G.Cash == EconomyProgressionConfig.MicroGrantUpperFloorAmount && G.TotalEarned == 0;
        static GameObject Player => PlayerFPSController.Instance.gameObject;
        static Floor3Director F3 => Floor3Director.Instance;
        static Floor4Director F4 => Floor4Director.Instance;
        static void Check(bool ok, string description) { if (!ok) throw new InvalidOperationException(description); report.passed++; report.checks.Add(description); }
        static void OnLog(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        static Floor3Station S3(Floor3StationKind kind, int index = 0) => Object.FindObjectsByType<Floor3Station>(FindObjectsSortMode.None).First(s => s.Kind == kind && s.Index == index);
        static Floor4Station S4(Floor4StationKind kind, int index = 0) => Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None).First(s => s.Kind == kind && s.Index == index);
        static Button B(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == name && b.isActiveAndEnabled);
        static void CheckReward(int baseAmount, Action interact, string label)
        {
            var progression = WeaponProgressionState.Instance;
            float pact = progression ? progression.GetAggregatedPassiveStats().RewardMultiplier : 1f;
            int scaled = Mathf.RoundToInt(baseAmount * EconomyProgressionConfig.GetCashFlowScale() * pact);
            int reward = G.ComputeActivePayout(scaled, false);
            int cash = G.Cash, earned = G.TotalEarned;
            interact();
            Check(reward > 0 && G.Cash == cash + reward && G.TotalEarned == earned + reward, label);
        }
        static async Task Reload()
        {
            var previous = G;
            int floor = G.CurrentFloor;
            Check(GameSaveSystem.SaveNow(), "Progress saves to disk");
            Check(GameSaveSystem.LoadNow(), "Progress reload accepted"); await loop.Frames(6);
            Check(G && G != previous && G.CurrentFloor == floor && G.CurrentScreen == GameScreen.Playing,
                "Disk reload recreated the playing department");
        }
        static async Task CheckArsenalDeposit(IInteractable station, string floor)
        {
            string empty = station.GetPromptText();
            Check(G.HasWeapon(WeaponType.CaptureNet) && G.PocketFrogCount == 0 &&
                empty == LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
                floor + " grants the net and keeps the original empty-pocket prompt");
            G.AddPocketFrog();
            G.AddPocketFrog();
            string prompt = station.GetPromptText();
            Check(prompt.StartsWith("[E]") && prompt.Contains("$2") && prompt.Contains(LocalizationDB.T("жабычей", "bug-frogs", "故障蛙")),
                floor + " arsenal discloses the frog payout before interacting");
            int cash = G.Cash, earned = G.TotalEarned, story = G.StoryBeatsMask;
            var onboarding = G.Onboarding;
            station.Interact(Player);
            Check(G.CurrentScreen == GameScreen.Shop && G.Cash == cash + 2 && G.TotalEarned == earned + 2 &&
                G.PocketFrogCount == 0 && G.Onboarding == onboarding && G.StoryBeatsMask == story,
                floor + " deposits at one dollar each and opens the shop immediately without F1 story effects");
            await loop.Frames(2);
            B("CloseShop").onClick.Invoke(); await loop.Frames(1);
            Check(station.GetPromptText() == empty, floor + " restores the empty-pocket prompt after turn-in");
            await BuyUpgrade(() =>
            {
                station.Interact(Player);
                Check(G.Cash == cash + 2 && G.TotalEarned == earned + 2, floor + " reopening cannot pay twice");
            }, floor);
        }
        static void CheckLockedArsenal(IInteractable station, string floor)
        {
            G.AddPocketFrog();
            int cash = G.Cash, earned = G.TotalEarned;
            string prompt = station.GetPromptText();
            station.Interact(Player);
            Check(G.CurrentScreen == GameScreen.Playing && G.Cash == cash && G.TotalEarned == earned &&
                G.PocketFrogCount == 1 && !prompt.Contains("$"),
                floor + " combat lock blocks both the shop and frog turn-in");
        }
        static async Task BuyUpgrade(Action open, string floor)
        {
            open(); await loop.Frames(2);
            Check(G.CurrentScreen == GameScreen.Shop && B("CatalogTab_1").gameObject.activeInHierarchy, floor + " physical terminal opens actual shop UI");
            B("CatalogTab_1").onClick.Invoke(); await loop.Frames(1);
            int belt = Array.IndexOf(GameStateManager.UpgradeOrder, Sidegrade.DirectorBelt);
            Check(belt >= 0 && belt < GameStateManager.UpgradeCatalog.Length, floor + " belt is in the upgrade catalog");
            B("UpgradeItem_" + belt).onClick.Invoke(); await loop.Frames(1);
            int before = G.Cash, price = G.GetEffectivePrice(GameStateManager.UpgradeCatalog[belt]);
            Check(price > 0 && before >= price && !G.HasUpgrade(Sidegrade.DirectorBelt) && B("Purchase").IsInteractable(), floor + " earned reward can afford belt upgrade");
            B("Purchase").onClick.Invoke(); await loop.Frames(1);
            Check(G.Cash == before - price && G.HasUpgrade(Sidegrade.DirectorBelt), floor + " actual purchase button spends earned cash and equips upgrade");
            Check(!B("Purchase").IsInteractable(), floor + " owned belt cannot be purchased again");
            B("CloseShop").onClick.Invoke(); await loop.Frames(1);
            Check(G.CurrentScreen == GameScreen.Playing, floor + " closing the shop resumes play");
            await Reload();
            Check(G.Cash == before - price && G.HasUpgrade(Sidegrade.DirectorBelt), floor + " purchase survives disk reload");
        }
        static void CheckSettlement(Floor3StationKind kind, int choice)
        {
            F3.RestoreProgressJson("{\"FlowVersion\":2,\"FeedOnline\":true,\"PowerOnline\":true,\"CoolingMask\":7,\"FuseMask\":7,\"Elapsed\":10,\"Boss\":{\"Defeated\":true}}");
            Check(F3.ObjectiveText.Contains(LocalizationDB.T("стоек", "desk", "柜台")),
                "F3 directs the player to the settlement desks after the boss");
            var station = S3(kind);
            int before = G.Cash;
            string prompt = station.GetPromptText();
            int baseAmount = choice == 1 ? 6000 : Mathf.RoundToInt(6000 * F3.TokenRate);
            CheckReward(baseAmount, () => station.Interact(Player), $"{kind} pays the scaled settlement");
            Check(F3.Verdict == choice && prompt.Contains("$" + (G.Cash - before)),
                $"{kind} advertises the actual payout with current modifiers");
        }
        static async Task StartPowerPanel()
        {
            var panel = S3(Floor3StationKind.PowerPanel);
            if (Array.Exists(Environment.GetCommandLineArgs(), flag =>
                string.Equals(flag, "-storyClassicPower", StringComparison.OrdinalIgnoreCase)))
            {
                CheckReward(1650, () => panel.Interact(Player), "Classic service panel pays its repair reward");
                return;
            }

            await loop.Frames(2);
            int cash = G.Cash, earned = G.TotalEarned;
            var keys = Object.FindObjectsByType<BatchControl>(FindObjectsSortMode.None).OrderBy(k => k.Index).ToArray();
            Check(keys.Length == 4 && keys.All(k => k.CanInteract()), "New solo shift has three columns and an enter key");
            var slips = Enumerable.Range(0, 3).Select(F3.ReadBuildSlip).ToArray();
            Check(slips.All(s => s >= 1 && s <= 9) && slips.Sum() % 2 == 0, "Three valid printed sums available");
            int all = slips.Sum() / 2;
            var digits = new[] { all - slips[1], all - slips[2], all - slips[0] };
            Check(digits.All(d => d >= 0 && d <= 5) && digits.Distinct().Count() == 3, "Printed sums yield a unique valid code");

            async Task Press(int index)
            {
                var key = Object.FindObjectsByType<BatchControl>(FindObjectsSortMode.None).Single(k => k.Index == index);
                if (!key.CanInteract()) throw new InvalidOperationException("Missing active key " + index);
                key.Interact(Player);
                await loop.Frames(1);
            }
            panel.Electrify(.2f);
            panel.Interact(Player);
            Check(!F3.PowerOnline && G.Cash == cash && G.TotalEarned == earned, "No automatic or single-press PIN bypass");
            await Press(2);
            await Press(0);
            await Reload();
            Check(slips.SequenceEqual(Enumerable.Range(0, 3).Select(F3.ReadBuildSlip)), "Printed clues survive a partial fit");
            await Press(1);
            await Press(2);
            await Press(3);
            Check(!F3.PowerOnline && G.Cash == cash && G.TotalEarned == earned, "All zero PIN rejected without charging");
            for (int i = 0; i < digits.Length; i++)
                for (int step = 0; step < digits[i]; step++) await Press(i);
            await Reload();
            S3(Floor3StationKind.PowerPanel).Electrify(.2f);
            Check(!F3.PowerOnline && G.Cash == cash && G.TotalEarned == earned, "No auto-confirm on load or electricity");
            var enter = Object.FindObjectsByType<BatchControl>(FindObjectsSortMode.None).Single(k => k.Index == 3);
            CheckReward(1650, () => enter.Interact(Player), "Service panel pays its repair reward after explicit PIN confirmation");
            cash = G.Cash;
            earned = G.TotalEarned;
            enter.Interact(Player);
            Check(F3.PowerOnline && G.Cash == cash && G.TotalEarned == earned, "Repeated confirmation cannot pay twice");
        }
        static async Task TestFloor3()
        {
            SceneManager.LoadScene("Floor3_Fintech"); await loop.Frames(6);
            F3.RestoreProgressJson("{\"Briefed\":true,\"PowerOnline\":true,\"CoolingMask\":1,\"FuseMask\":7,\"FrogsDelivered\":2}");
            Check(F3.CoolingMask == 2 && F3.PowerOnline && F3.FuseMask == 7 && OnlyStartupGrant, "Legacy partial F3 preserves one completed loop and normalizes it to new sequence without rewards");
            string migrated = F3.CaptureProgressJson(); F3.RestoreProgressJson(migrated);
            Check(F3.CoolingMask == 2 && F3.NextCoolingValve == 2, "Modern partial F3 save retains exact next valve");
            F3.RestoreProgressJson("{\"Briefed\":true,\"FeedOnline\":true,\"PowerOnline\":true,\"CoolingMask\":7,\"FuseMask\":7,\"Verdict\":2,\"Finished\":true}");
            Check(F3.ReadyForBoss && F3.Finished && F3.Verdict == 2 && OnlyStartupGrant, "Legacy completed F3 remains completed without double payout");
            CheckSettlement(Floor3StationKind.SettlementFixed, 1);
            G.TechDebt = 100f;
            CheckSettlement(Floor3StationKind.SettlementMarket, 2);
            SceneManager.LoadScene("Floor3_Fintech"); await loop.Frames(6);
            F3.RestoreProgressJson("{\"FlowVersion\":2,\"Briefed\":true,\"FuseMask\":7}");
            await Reload();
            CheckReward(1650, () => S3(Floor3StationKind.PowerPanel).Interact(Player), "Legacy ready-to-power save still accepts a single press");
            Check(F3.PowerOnline, "Legacy panel restores power without requiring the newly added slips");
            SceneManager.LoadScene("Floor3_Fintech"); await loop.Frames(6);
            S3(Floor3StationKind.ExchangeFeed).Interact(Player);
            S3(Floor3StationKind.CryoValve, 1).Interact(Player);
            Check(!F3.FeedOnline && F3.CoolingMask == 0, "Unpowered F3 rejects feed confirmation and valve sequence");
            for (int i = 0; i < 3; i++)
            {
                var fuse = S3(Floor3StationKind.GpuFuse, i);
                CheckReward(350, () => fuse.Interact(Player), $"Fuse {i + 1} pays its collection reward");
            }
            Check(!F3.Briefed && F3.ObjectiveText.Contains("3/3"), "F3 shows collected fuses even if Kristina was skipped");
            await StartPowerPanel();
            Check(F3.FuseMask == 7 && F3.PowerOnline, "Three actual fuses restore power");
            int powerCash = G.Cash;
            S3(Floor3StationKind.CryoValve, 1).Interact(Player);
            Check(F3.CoolingMask == 2, "Valve II begins synchronization");
            S3(Floor3StationKind.CryoValve, 0).Interact(Player);
            Check(F3.CoolingMask == 0 && F3.PowerOnline && G.Cash == powerCash, "Wrong valve resets only the sequence, retaining power and cash");
            await loop.Frames(45); S3(Floor3StationKind.CryoValve, 1).Interact(Player); await Reload();
            Check(F3.CoolingMask == 2 && F3.NextCoolingValve == 2, "Actual partial synchronization survives disk reload");
            S3(Floor3StationKind.CryoValve, 2).Interact(Player);
            Check(F3.CoolingMask == 6 && !F3.ReadyForBoss && G.Cash == powerCash, "Partial cooling neither pays nor unlocks the boss");
            CheckReward(1650, () => S3(Floor3StationKind.CryoValve, 0).Interact(Player), "Closing the cooling loop pays once");
            CheckReward(1650, () => S3(Floor3StationKind.ExchangeFeed).Interact(Player), "Confirming the exchange pays once");
            Check(F3.ReadyForBoss && G.PocketFrogCount == 0, "II III I and exchange confirmation unlock boss with zero frogs");
            string readyObjective = F3.ObjectiveText;
            Check(!F3.Briefed, "F3 direct route has not triggered a briefing");
            S3(Floor3StationKind.Briefing).Interact(Player);
            Check(F3.Briefed && F3.ObjectiveText == readyObjective, "A late briefing does not replace the farm launch objective");
            int syncedCash = G.Cash;
            S3(Floor3StationKind.PowerPanel).Interact(Player); S3(Floor3StationKind.ExchangeFeed).Interact(Player); F3.RegisterCooling(0);
            Check(G.Cash == syncedCash, "Repeated synchronization cannot duplicate rewards");
            await CheckArsenalDeposit(S3(Floor3StationKind.UpgradeTerminal), "F3");
            var start = S3(Floor3StationKind.BossStart);
            await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), F3.Arena, start, () => F3.BossActive);
            CheckLockedArsenal(S3(Floor3StationKind.UpgradeTerminal), "F3");
            Check(F3.BossActive && G.CurrentScreen == GameScreen.Playing, "F3 arsenal cannot interrupt a live boss encounter");
        }
        static async Task TestFloor4()
        {
            SceneManager.LoadScene("Floor4_Security"); await loop.Frames(6);
            F4.RestoreProgressJson("{\"Briefed\":true,\"FrogsDelivered\":2,\"KeyMask\":1,\"LaserMask\":3}");
            Check(F4.AuditCount == 2 && F4.KeyMask == 1 && F4.LaserMask == 3 && !F4.LeaksSealed && OnlyStartupGrant,
                "Legacy partial F4 converts two deliveries into two audited terminals and preserves other objectives");
            F4.RestoreProgressJson("{\"Briefed\":true,\"LeaksSealed\":true,\"IdentityVerified\":true,\"LaserMask\":7,\"Finished\":true,\"Verdict\":1}");
            Check(F4.ReadyForBoss && F4.Finished && F4.EvidenceChoice == 2 && F4.AuditMask == 7 && OnlyStartupGrant,
                "Legacy completed F4 retains completion and infers solved audit without double payout");
            SceneManager.LoadScene("Floor4_Security"); await loop.Frames(6);
            S4(Floor4StationKind.Briefing).Interact(Player); S4(Floor4StationKind.EvidenceReplay).Interact(Player);
            Check(!F4.LeaksSealed, "F4 evidence decision requires all three audit logs");
            CheckReward(450, () => S4(Floor4StationKind.AuditTerminal, 0).Interact(Player), "First audit log pays its reading reward");
            CheckReward(450, () => S4(Floor4StationKind.AuditTerminal, 1).Interact(Player), "Second audit log pays its reading reward");
            int partialCash = G.Cash;
            await Reload();
            S4(Floor4StationKind.AuditTerminal, 0).Interact(Player);
            Check(F4.AuditMask == 3 && G.Cash == partialCash, "Partial audit persists without paying again on reread");
            CheckReward(450, () => S4(Floor4StationKind.AuditTerminal, 2).Interact(Player), "Third audit log pays its reading reward");
            int auditCash = G.Cash;
            S4(Floor4StationKind.LeakIntake).Interact(Player);
            Check(F4.AuditMask == 7 && !F4.LeaksSealed && F4.EvidenceChoice == 0 && G.Cash == auditCash, "Incorrect personal-key conclusion gives no completion or reward");
            CheckReward(2450, () => S4(Floor4StationKind.EvidenceReplay).Interact(Player), "Resolving the evidence pays its completion reward");
            Check(F4.LeaksSealed && F4.EvidenceChoice == 2 && G.PocketFrogCount == 0,
                "Correct service-token evidence seals the leak with zero frogs");
            int sealedCash = G.Cash;
            S4(Floor4StationKind.EvidenceReplay).Interact(Player);
            Check(G.Cash == sealedCash, "Repeated evidence decision cannot duplicate rewards");
            await CheckArsenalDeposit(S4(Floor4StationKind.UpgradeTerminal), "F4");
            for (int i = 0; i < 2; i++) S4(Floor4StationKind.BiometricKey, i).Interact(Player);
            S4(Floor4StationKind.Polygraph).Interact(Player);
            for (int i = 0; i < 3; i++)
            {
                string landmark = i == 0 ? LocalizationDB.T("запад", "west", "西")
                    : i == 1 ? LocalizationDB.T("восточ", "east", "东") : LocalizationDB.T("архив", "archive", "档案");
                Check(F4.ObjectiveText.Contains(i + "/3") && F4.ObjectiveText.Contains(landmark),
                    $"F4 points to the remaining laser node {i} after the polygraph");
                S4(Floor4StationKind.LaserNode, i).Interact(Player);
            }
            Check(F4.ReadyForBoss, "Audit, polygraph and three laser nodes jointly unlock Warden");
            var progress = WeaponProgressionState.EnsureInstance();
            foreach (var id in new[] { ConsumableId.Coffee3In1, ConsumableId.AntiBugSpray, ConsumableId.BackupFloppy1998, ConsumableId.DeadlineBar })
                progress.AddConsumable(id, CorporateBadgeCatalog.GetConsumable(id).MaxCarry);
            var player = PlayerFPSController.Instance;
            player.Health = player.MaxHealth - 5f;
            int beforeKit = G.Cash;
            Check(beforeKit >= 2 * Floor4Director.TacticalPrepCost && F4.TryBuyTacticalPrepPackage() &&
                player.Health == player.MaxHealth && G.Cash == beforeKit - Floor4Director.TacticalPrepCost,
                "F4 kit can still restore health with all supplies at capacity");
            Check(!F4.TryBuyTacticalPrepPackage() && G.Cash == beforeKit - Floor4Director.TacticalPrepCost,
                "F4 kit cannot charge again when nothing can be restored or stocked");
            await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), F4.Arena,
                S4(Floor4StationKind.BossStart), () => F4.BossActive);
            CheckLockedArsenal(S4(Floor4StationKind.UpgradeTerminal), "F4");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio();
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
                    Floor2Director.Instance.CompleteNode(0); Floor2Director.Instance.CompleteNode(1);
                    await BuyUpgrade(() => Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None).First(s => s.Kind == Floor2StationKind.UpgradeTerminal).Interact(Player), "F2");
                    await TestFloor3(); await TestFloor4();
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
                File.WriteAllText(Path.Combine(dir, "department-depth-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentDepthRegression] {report.status}: {report.passed} checks");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }

    // Shared fixtures for the three silent, editor-only department regressions.
    internal static class DepartmentRegressionFixture
    {
        internal static void Frame(BatchPlayModeLoop loop)
        {
            loop.Frame();
            if (AudioListener.volume == 0f) return;
            AudioListener.volume = 0f;
            throw new InvalidOperationException("AudioListener volume changed during a silent department regression");
        }

        internal static Action CapturePreferences()
        {
            string[] floats = { "HTVC_FOV", "HTVC_MouseSens", "HTVC_Vol_Master", "HTVC_Vol_Music", "HTVC_Vol_Sfx", "HTVC_Vol_Voice" };
            string[] ints = { "HTVC_ResW", "HTVC_ResH", "HTVC_Fullscreen", "HTVC_VSync", "HTVC_Quality",
                "HTVC_HubDecor_CycleId", "HTVC_HubDecor_OwnedMask", "HTVC_HubDecor_LockedMask", "HTVC_HubDecor_RerollsUsed", "HTVC_HubDecor_Integrity" };
            var floatPrefs = floats.ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetFloat(k)));
            var intPrefs = ints.ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetInt(k)));
            const string languageKey = "HTVC_Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            string language = PlayerPrefs.GetString(languageKey);
            return () =>
            {
                LocalizationDB.SetLanguage(hadLanguage ? language : "ru");
                if (hadLanguage) PlayerPrefs.SetString(languageKey, language); else PlayerPrefs.DeleteKey(languageKey);
                foreach (var p in floatPrefs) { if (p.Value.exists) PlayerPrefs.SetFloat(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); }
                foreach (var p in intPrefs) { if (p.Value.exists) PlayerPrefs.SetInt(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); }
                PlayerPrefs.Save();
            };
        }

        internal static void StartArenaEncounter<T>(BatchPlayModeLoop loop, DepartmentArenaLock arena, T startStation,
            Func<bool> bossActive) where T : MonoBehaviour, IInteractable =>
            StartArenaEncounterAsync(() => { Frame(loop); return Task.CompletedTask; }, arena, startStation, bossActive)
                .GetAwaiter().GetResult();

        internal static async Task StartArenaEncounterAsync<T>(Func<Task> frame, DepartmentArenaLock arena, T startStation,
            Func<bool> bossActive) where T : MonoBehaviour, IInteractable
        {
            if (!arena || !startStation || bossActive())
                throw new InvalidOperationException("Expected an idle authored arena and start station");
            var player = PlayerFPSController.Instance;
            Vector3 position = startStation.transform.position + new Vector3(1f, .05f, 0f);
            player.RestoreSavedPose(position, player.CurrentYaw, player.CurrentPitch, player.Health, player.Stamina);
            Physics.SyncTransforms();
            if (!arena.Contains(player.transform.position))
                throw new InvalidOperationException("Start station is outside the arena: " + startStation.name);
            // The HR desk now needs a valid 15-minute booking before the
            // existing arena contract can be tested. Exercise the real magnets.
            if (startStation is Floor2InteractableStation hr && hr.Kind == Floor2StationKind.BossStart &&
                !Array.Exists(Environment.GetCommandLineArgs(), flag =>
                    string.Equals(flag, "-storyClassicAgenda", StringComparison.OrdinalIgnoreCase)))
            {
                var director = Floor2Director.Instance;
                var state = director.CaptureState();
                if (state.CompletedNodes != 7)
                    throw new InvalidOperationException("Three HR jobs must precede the booking");
                if (!state.AgendaSigned)
                {
                    if (state.AgendaCode % 1000 != 0 || state.AgendaCode < 1000 || state.AgendaCode > 6000)
                        throw new InvalidOperationException("Expected an empty three-topic agenda");
                    hr.Interact(player.gameObject);
                    if (arena.IsClosing || bossActive())
                        throw new InvalidOperationException("An empty agenda started the retro");
                    await frame();
                    var magnets = Object.FindObjectsByType<RetroMagnet>(FindObjectsSortMode.None);
                    if (magnets.Length != 3)
                        throw new InvalidOperationException("The three HR magnets were not delivered");
                    int edition = state.AgendaCode / 1000 - 1;
                    // The three bot transcripts have the opposite ordering.
                    int first = edition % 3, stride = edition < 3 ? 1 : 2;
                    for (int i = 0; i < 3; ++i)
                    {
                        var piece = magnets.Single(m => m.Topic == (first + stride * i) % 3);
                        for (int wait = 0; wait < 80 && !piece.CanInteract(); ++wait) await frame();
                        if (!piece.CanInteract()) throw new InvalidOperationException("Unreachable agenda piece " + piece.Topic);
                        piece.Interact(player.gameObject);
                    }
                    if (!director.CaptureState().AgendaSigned)
                        throw new InvalidOperationException("The conflict-free agenda was not filed");
                }
            }
            startStation.Interact(player.gameObject);
            if (!arena.IsClosing || bossActive())
                throw new InvalidOperationException("Start station did not initiate gate closure: " + startStation.name);
            for (int i = 0; i < 80 && !bossActive(); i++) await frame();
            if (!bossActive() || !arena.IsSealed)
                throw new InvalidOperationException("Boss did not activate behind sealed gates: " + startStation.name);
        }
    }
}
#endif
