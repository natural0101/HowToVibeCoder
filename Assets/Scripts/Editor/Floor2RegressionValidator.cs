#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Checks authored restroom fixtures and Floor 2 gameplay/save regressions; does not certify rendering or navigation.</summary>
    public static class Floor2RegressionValidator
    {
        [Serializable] private sealed class Report { public string utc, status = "RUNNING", failure; public int passed, exceptions; public List<string> checks = new(), errors = new(); }
        private static Report report;
        private static ReviewPlaySession loop;
        private static GameStateManager G => GameStateManager.Instance;
        private static PlayerFPSController P => PlayerFPSController.Instance;
        private static Floor2Director D => Floor2Director.Instance;
        private static HRDirectorBoss B => D.Boss;
        private static void Passed(string message) { report.checks.Add(message); report.passed++; }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); Passed(message); }
        private static DamageInfo Hit(float amount) => new DamageInfo { Amount = amount, Kind = DamageKind.SolderingIron, EgoBreakMultiplier = 1.8f, HitPoint = Vector3.up, HitDirection = Vector3.forward, Instigator = P.gameObject };
        private static Floor2Employee Employee(Floor2EmployeeRole role) => Object.FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None).First(n => n.Role == role);
        private static Floor2InteractableStation Station(Floor2StationKind kind) => Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None).First(s => s.Kind == kind);
        private static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Exception) report.exceptions++; if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        private static async Task Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Atomic save succeeds"); int previous = G.GetInstanceID();
            Check(GameSaveSystem.LoadNow(), "Save accepted for load"); await loop.Frames(6); Check(G.GetInstanceID() != previous, "Load recreates Floor 2 scene");
        }
        private static async Task CheckOfficeLife()
        {
            var coach = Employee(Floor2EmployeeRole.OfficeManager);
            var prior = coach.CaptureState();
            var idle = coach.CaptureState();
            idle.Position = new Vector3(-14f, 0f, 11.3f);
            idle.OfficeStop = 0;
            idle.OfficeWait = 20f;
            idle.AlertRemaining = 0f;
            var entrance = P.transform.position;
            var previous = WeaponSystem.Instance.EquippedWeapon;
            P.RestoreSavedPose(new Vector3(-10f, .05f, 6.65f), -40, 0, 100, 100);
            WeaponSystem.Instance.Equip(WeaponType.CaptureNet);
            coach.RestoreState(idle);
            // A frog hops in a random direction before the visitor greeting ends.
            // Isolate the sight-line check from that separate movement behaviour.
            var frog = Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None)
                .OrderBy(f => (f.transform.position - idle.Position).sqrMagnitude).First();
            var previousPosition = frog.transform.position;
            frog.enabled = false;
            // The coach must see the floor past the north end, not through the stone counter.
            frog.transform.position = new Vector3(-10.2f, .01f, 13.7f);
            Physics.SyncTransforms();
            bool noticed = false, returned = false;
            bool greetedFacingVisitor = false;
            for (int i = 0; i < 220 && !returned; i++)
            {
                await loop.Frames(1);
                if (coach.OfficeActivity == "Watching visitor" && coach.VisualRoot)
                {
                    Vector3 towardVisitor = P.transform.position - coach.transform.position;
                    towardVisitor.y = 0f;
                    greetedFacingVisitor |= Vector3.Dot(coach.VisualRoot.forward, towardVisitor.normalized) > .95f;
                }
                if (coach.OfficeActivity == "Watching bug-frog") noticed = true;
                if (noticed && coach.OfficeActivity == "Intake paperwork") returned = true;
                if (coach.OfficeActivity == "Encounter") break;
            }
            frog.transform.position = previousPosition;
            frog.enabled = true;
            Check(greetedFacingVisitor, "The model faces the visitor, not just its navigation root");
            Check(noticed && returned && coach.CaptureState().AlertRemaining == 0f,
                "Quiet collector can watch the coach notice a live frog and resume paperwork: " + coach.OfficeActivity + " noticed=" + noticed + " position=" + coach.transform.position);
            P.RestoreSavedPose(new Vector3(-10.53f, .08f, 9.85f), 270, 0, 100, 100);
            Physics.SyncTransforms();
            await loop.Frames(5);
            Check(coach.OfficeActivity != "Encounter" && coach.CaptureState().AlertRemaining == 0f,
                "A quiet visitor across the physical counter can listen to Alice");
            P.RestoreSavedPose(new Vector3(-11.231f, .08f, 12.674f), 210, 0, 100, 100);
            Physics.SyncTransforms();
            await loop.Frames(8);
            Check(coach.OfficeActivity != "Encounter" && coach.CaptureState().AlertRemaining == 0f,
                "The walk from the lift around the public corner does not provoke the coach");
            P.RestoreSavedPose(new Vector3(-13.72f, .08f, 12.96f), 180, 0, 100, 100);
            Physics.SyncTransforms();
            await loop.Frames(4);
            Check(coach.OfficeActivity == "Encounter", "Entering the workspace still provokes the coach");
            coach.RestoreState(idle);
            P.RestoreSavedPose(new Vector3(-10.53f, .08f, 9.85f), 270, 0, 100, 100);
            Physics.SyncTransforms();
            var eye = new Vector3(-9.45f, 1.65f, 10.66f);
            var front = new Vector3(-11.359f, .826f, 10.66f);
            var tray = D.EntryAnchor.parent.Find("f2_intake_tray");
            var badgeText = tray.Find("Onboarding");
            Check(badgeText && (badgeText.position - front).sqrMagnitude < .000001f &&
                Vector3.Dot(-badgeText.forward, Vector3.right) > .999f, "Onboarding lettering faces the visitor");
            var legend = tray.Find("Tray legend");
            Check(legend && Vector3.Distance(legend.position, new Vector3(-11.524f, 1.173f, 11.158f)) < .001f &&
                Vector3.Dot(-legend.forward, Vector3.right) > .999f, "Tray legend sits on the visitor edge");
            Check(Physics.Raycast(eye, (front - eye).normalized, out var badge, 3f, ~0, QueryTriggerInteraction.Collide)
                && badge.collider.GetComponentInParent<Floor2InteractableStation>() == Station(Floor2StationKind.Intake),
                "Looking at the onboarding badge addresses the real tray");
            P.RestoreSavedPose(new Vector3(-10f, .05f, 6.65f), -40, 0, 100, 100);
            WeaponSystem.Instance.Equip(WeaponType.Belt);
            await loop.Frames(3);
            Check(coach.OfficeActivity == "Encounter", "Visible disturbance interrupts the same desk routine");
            WeaponSystem.Instance.Equip(WeaponType.CaptureNet);
            await loop.Frames(2);
            Check(coach.OfficeActivity == "Encounter", "Switching back to the net does not cancel an encounter");
            P.RestoreSavedPose(entrance, 180f, 0, 100, 100);
            WeaponSystem.Instance.Equip(previous);
            coach.RestoreState(prior);
        }
        private static void CheckRestroomFixtures()
        {
            const string zonePath = "/Floor2_ArchitecturalOverhaul/Zone_02_RestroomWC";
            var zone = GameObject.Find(zonePath);
            Check(zone, "Restroom is active at " + zonePath);
            Transform Part(string path) => ArchOverhaulQA.RequireVisibleMesh(zone.transform, path);

            for (int stall = 0; stall < 3; stall++)
            {
                string bowlPath = $"WC_ToiletBowl_{stall}";
                var bowl = Part(bowlPath);
                Check(bowl.GetComponent<MeshFilter>().sharedMesh.name == "WC rolled rim and washdown basin",
                    $"{bowlPath} uses the sculpted washdown basin");
                Part($"WC_ToiletBase_{stall}");
                Part($"WC_ToiletTank_{stall}");
                Part($"{bowlPath}/WC_ToiletWater_{stall}");
                Part($"WC_StallFinish/ServiceShroud_{stall}");
                Part($"WC_StallFinish/SeatRing_{stall}");
                Part($"WC_StallFinish/OpenLid_{stall}");
                Part($"WC_StallFinish/CisternCap_{stall}");
                Part($"WC_FlushButton_{stall}/FullFlush");
                Part($"WC_FlushButton_{stall}/HalfFlush");
                Passed($"Stall {stall}: sculpted toilet, water and dual-flush fittings are present");

                string pivot = $"WC_StallDoorPivot_{stall}";
                var door = Part($"{pivot}/WC_StallDoor_{stall}");
                Check(door.TryGetComponent<Floor2StallDoor>(out var swing) && swing.isActiveAndEnabled,
                    $"Stall {stall}: door has an active swing component");
                string hardware = pivot + "/WC_DoorHardware";
                foreach (int side in new[] { -1, 1 })
                {
                    Part($"{hardware}/HandleRose_{side}");
                    Part($"{hardware}/ReturnLever_{side}");
                    Part($"{hardware}/DeadboltRose_{side}");
                }
                Part(hardware + "/ThumbTurnPaddle");
                Part(hardware + "/VacantWindow");
                const string leafPrefix = "HingeLeaf_";
                // Heights in baked names may use decimal commas. Match moving and fixed halves by the baked suffix.
                var heights = zone.transform.Find(hardware).Cast<Transform>()
                    .Where(part => part.name.StartsWith(leafPrefix, StringComparison.Ordinal))
                    .Select(part => part.name.Substring(leafPrefix.Length)).Distinct().ToArray();
                Check(heights.Length == 2, $"Stall {stall}: door has two separate hinge mounts");
                foreach (string height in heights)
                {
                    Part($"{hardware}/{leafPrefix}{height}");
                    Part($"{hardware}/HingeKnuckle_{height}_-1");
                    Part($"{hardware}/HingeKnuckle_{height}_1");
                    Part($"WC_StallFinish/FixedKnuckle_{stall}_{height}");
                    Part($"WC_StallFinish/HingeJambLeaf_{stall}_{height}");
                }
                Passed($"Stall {stall}: levers, lock and moving hinges follow the door pivot; fixed hinges remain on the jamb");
            }

            ArchOverhaulQA.ValidateFloor2Mirrors(zone.transform);
            Passed("Both restroom mirrors have active planar reflections");
        }
        private static async Task CheckCrabCheckpoint()
        {
            static Floor2ClaudeCrabToilet Stall(int index) =>
                GameObject.Find($"WC_ToiletBowl_{index}").GetComponent<Floor2ClaudeCrabToilet>();
            static Floor2ToiletFlush Flush(int index) => Stall(index).GetComponent<Floor2ToiletFlush>();
            static void Use(int index) => Flush(index).Interact(P.gameObject);

            int frogs = G.PocketFrogCount, cash = G.Cash;
            Floor2PlungerPickup.Instance.Interact(P.gameObject);
            Check(Floor2PlungerPickup.PlayerHasPlunger, "Restroom pickup available before checkpoint");
            var rest = Stall(1).transform.position;
            Use(0); Use(2); Use(1);
            await loop.Frames(12);
            Use(1); await loop.Frames(2);
            Check(Stall(1).PlungeStage == 2, "Two strokes reveal the claws");
            G.SetScreen(GameScreen.Pause); await Reload();
            Check(Floor2PlungerPickup.PlayerHasPlunger && !Floor2PlungerPickup.IsPlungerEquipped &&
                Stall(0).ClearPlungeCount == 1 && Stall(2).ClearPlungeCount == 1 &&
                Stall(1).PlungeStage == 2 && GameObject.Find("ClaudeCrabBowlClawsPeek"),
                "Both side stalls and middle claw reveal survive loading with the plunger stowed");

            Check(Vector3.Distance(Stall(1).transform.position, rest) < .001f, "Loading mid-rattle restores the bowl to rest");
            Use(1);
            Check(!Stall(1).IsEncounterCleared && Stall(1).SpawnedCrab && !Stall(1).SpawnedCrab.HasLanded, "Third stroke starts one eruption");
            Use(0); Use(2);
            Check(Floor2PlungerPickup.IsPlungerEquipped && Flush(0).FlushCount == 1 && Flush(2).FlushCount == 1,
                "Both cleared side stalls flush rather than plunging again with the tool equipped");
            G.SetScreen(GameScreen.Pause); await Reload();
            await loop.Frames(12);
            var crab = Stall(1).SpawnedCrab;
            Check(crab && crab.HasLanded && crab.ApplyDamage(Hit(1)) && crab.Health == 2,
                "Loading in flight finishes the eruption and leaves a live crab");
            G.SetScreen(GameScreen.Pause); await Reload();
            crab = Stall(1).SpawnedCrab;
            Check(crab && crab.HasLanded && crab.Health == 2 && !Stall(1).IsEncounterCleared &&
                Object.FindObjectsByType<ClaudeCrabNPC>(FindObjectsSortMode.None).Length == 1 &&
                G.PocketFrogCount == frogs,
                "Damaged crab resumes exactly once without an early reward");

            await loop.Frames(6);
            Check(crab.ApplyDamage(Hit(1)), "Resumed crab accepts the next hit");
            await loop.Frames(6);
            Check(crab.ApplyDamage(Hit(1)) && crab.IsDefeated, "Resumed encounter finishes normally");
            G.SetScreen(GameScreen.Pause); await Reload();
            Check(Stall(1).IsEncounterCleared && !Stall(1).SpawnedCrab &&
                G.PocketFrogCount == frogs + 1 && G.Cash == cash,
                "Loading during defeat preserves exactly one frog and no cash reward");
        }

        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var originals = new Dictionary<string, byte[]>();
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" }) originals[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var restorePreferences = DepartmentRegressionFixture.CapturePreferences();
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
                CheckRestroomFixtures();
                await using (loop = new ReviewPlaySession())
                {
                    await loop.Enter(); await loop.Frames(6);
                    Check(D && B && G.CurrentFloor == 2 && ReferenceEquals(CampaignHud.Source, D), "Floor 2 connects gameplay director, boss and HUD");
                    Check(G.HasWeapon(WeaponType.CaptureNet), "Required capture net is available without a resource dead-end");
                    Check(P.transform.position.y > -.5f && P.transform.position.z > 15, "Floor 2 begins at the department entrance");
                    Check(!D.BeginBoss() && !D.ChooseVerdict(1) && !D.CompleteFloor(), "Incomplete floor blocks boss, verdict and finish");
                    Check(!GameSaveSystem.CanTravelToFloor(3, out _), "Unsigned Floor 2 cannot travel");
                    await CheckOfficeLife();
                    Station(Floor2StationKind.Briefing).Interact(P.gameObject); Check(D.Briefed && G.BaitStock >= 2, "Alice briefing supplies renewable-loop bait");
                    for (int frame = 0; frame < 360 && G.PocketFrogCount < 3; frame++)
                    { foreach (var frog in Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None)) if (G.PocketFrogCount < 3) frog.Interact(P.gameObject); await loop.Frames(1); }
                    Check(G.PocketFrogCount >= 3, "Live renewable bug-frogs are catchable");
                    int beforeIntake = G.Cash;
                    var credits = new List<int>();
                    string receipt = null;
                    void Credit(int amount, string reason) => credits.Add(amount);
                    void Notice(string text, float duration) => receipt = text;
                    G.OnCashEarned += Credit;
                    G.OnBannerRequested += Notice;
                    try { Station(Floor2StationKind.Intake).Interact(P.gameObject); }
                    finally { G.OnCashEarned -= Credit; G.OnBannerRequested -= Notice; }
                    Check(D.FrogsDelivered == 3 && (D.CompletedNodes & 1) != 0, "Onboarding consumes three captured bug-frogs");
                    Check(credits.Count == 2 && credits[0] == 3 && credits[1] > 0 &&
                        receipt != null && receipt.Contains("+$3\n") && receipt.EndsWith("+$" + credits[1]) &&
                        G.LastCashGainAmount == credits.Sum() && G.Cash == beforeIntake + credits.Sum(),
                        "Three dollars and the one-time HR bonus are separate on a single receipt");
                    int cash = G.Cash;
                    Check(!D.SubmitFrogs() && G.Cash == cash, "Onboarding cannot pay twice");
                    var prompt = Object.FindFirstObjectByType<VibeCodePromptSystem>();
                    if (!prompt) prompt = new GameObject("MiniFrogProbe").AddComponent<VibeCodePromptSystem>();
                    prompt.TriggerHallucination(VibeHallucinationKind.MiniFrogSwarm);
                    var minis = Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None)
                        .Where(f => f.name.StartsWith("F2_HotfixMiniFrog_")).ToArray();
                    Check(minis.Length == 4, "Prompt created four mini-frogs");
                    foreach (var mini in minis) mini.Interact(P.gameObject);
                    Check(G.PocketFrogCount == 4 && G.PocketFrogPayout == 4 && D.SubmitFrogs() &&
                        G.Cash == cash + 4 && G.PocketFrogCount == 0 && !D.SubmitFrogs() && G.Cash == cash + 4,
                        "After 3/3 four mini-frogs pay exactly four dollars once");
                    Check(!D.SubmitArchive() && !D.SubmitInterview(), "Archive and interview require their own employee evidence");
                    var missing = Station(Floor2StationKind.Archive).GetPromptText();
                    var pending = Station(Floor2StationKind.Interview).GetPromptText();
                    Check(missing.Length > 0 && pending.Length > 0, "Unsigned stations offer help");
                    var coach = Employee(Floor2EmployeeRole.OfficeManager);
                    var breakTime = coach.CaptureState();
                    breakTime.OfficeStop = 1;
                    breakTime.OfficeWait = 8f;
                    coach.RestoreState(breakTime);
                    var firstHint = D.MissingRecordHint();
                    float fullHealth = coach.Health;
                    coach.ApplyCounter(Floor2Counter.Light, coach.transform.position);
                    Check(!coach.CanInteract(), "Generic distraction is not a signature");
                    Station(Floor2StationKind.Microwave).Interact(P.gameObject);
                    Check(coach.CanSign && coach.CanInteract() && !coach.Subdued, "Fish opens the coach's signing window");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    coach = Employee(Floor2EmployeeRole.OfficeManager);
                    var resumedBreak = coach.CaptureState();
                    Check(resumedBreak.OfficeStop == 1 && Mathf.Abs(resumedBreak.OfficeWait - 8f) < .1f,
                        "Loading resumes the interrupted coffee break rather than resetting to work");
                    Check(coach.CanSign && coach.CaptureState().Signing <= 12f, "Saving preserves the remaining signature window");
                    coach.Interact(P.gameObject);
                    int signedCash = G.Cash;
                    coach.Interact(P.gameObject);
                    Check(D.RecordCount == 1 && coach.Resolved && coach.Health == fullHealth && signedCash == G.Cash &&
                        D.MissingRecordHint() != firstHint, "Peaceful signature advances the register and pays once");
                    G.SetScreen(GameScreen.Pause); await Reload();
                    Check(D.RecordCount == 1 && Employee(Floor2EmployeeRole.OfficeManager).Resolved && D.FrogsDelivered == 3, "Employee state and partial objectives survive load");
                    var champion = Employee(Floor2EmployeeRole.FoosballChampion);
                    Station(Floor2StationKind.Foosball).Interact(P.gameObject);
                    Check(champion.CanSign, "Foosball opens champion signature window");
                    var expiring = champion.CaptureState(); expiring.Signing = .01f; champion.RestoreState(expiring);
                    await loop.Frames(3);
                    Check(!champion.CanInteract(), "Signing opportunity expires without processing the champion");
                    champion.ApplyDamage(Hit(200)); champion.Interact(P.gameObject);
                    var lead = Employee(Floor2EmployeeRole.PajamaSenior); lead.ApplyCounter(Floor2Counter.Blanket, lead.transform.position); lead.ApplyDamage(Hit(200)); lead.Interact(P.gameObject);
                    var filing = Station(Floor2StationKind.Archive);
                    Check(D.RecordCount == 3 && filing.GetComponents<BoxCollider>().Length == 4 &&
                        filing.CanInteract() && filing.GetPromptText() != missing, "Four filing fronts share one ready record set");
                    filing.Interact(P.gameObject);
                    Check((D.CompletedNodes & 2) != 0 && !filing.CanInteract(), "Three distinct employees unlock archive");
                    var remote = Employee(Floor2EmployeeRole.CameraOffRemote); float ego = remote.Ego;
                    Check(!remote.ApplyDamage(Hit(300)) && remote.Ego == ego, "Camera-off remote worker resists unrevealed attacks");
                    remote.ApplyCounter(Floor2Counter.Blanket, remote.transform.position);
                    Check(remote.CameraHidden && !remote.CanInteract() && remote.Ego == ego, "Blanket cannot bypass the camera");
                    var rings = Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None)
                        .Where(s => s.Kind == Floor2StationKind.RingLight).ToArray();
                    Check(rings.Length == 2 && rings.All(s => s.Lamp && s.Lamp.isActiveAndEnabled), "Both ring lights emit");
                    var arenaRing = rings.Single(s => s.StationId == "arena_light");
                    var interviewRing = rings.Single(s => s.StationId == "interview_light");
                    float rest = interviewRing.Lamp.intensity;
                    arenaRing.Flash();
                    Check(remote.CameraHidden && !remote.CanSign, "Pitch ring cannot reveal an employee through a partition");
                    interviewRing.Flash();
                    Check(interviewRing.Lamp.intensity > rest && !remote.CameraHidden && remote.CanSign,
                        "Interview lamp actually flashes and reveals the remote worker");
                    remote.ApplyDamage(Hit(300)); remote.Interact(P.gameObject);
                    var terminal = Station(Floor2StationKind.Interview);
                    Check(D.InterviewVerified && terminal.CanInteract() && terminal.GetPromptText() != pending,
                        "Interview kiosk offers confirmation only after the remote signature");
                    terminal.Interact(P.gameObject);
                    Check((D.CompletedNodes & 4) != 0 && !terminal.CanInteract(), "Revealed remote worker completes interview branch");
                    var cat = Employee(Floor2EmployeeRole.CatTeamLead);
                    for (int i = 0; i < 3; i++) cat.LureTo(cat.transform.position, 12);
                    cat.Interact(P.gameObject); Check(D.CatRecruited, "Optional cat can be recruited through bait counter");
                    Check(D.ReadyForDirector, "All three independent nodes unlock director");
                    P.Health = 15; G.CoffeeCharges = 0; Station(Floor2StationKind.Coffee).Interact(P.gameObject);
                    Check(P.Health == P.MaxHealth && G.CoffeeCharges == G.MaxCoffeeCharges, "Matcha refills health and coffee without cash");
                    G.BaitStock = 0; Station(Floor2StationKind.FoodBait).Interact(P.gameObject); Check(G.BaitStock >= 3, "Bait supply is renewable");
                    cash = G.Cash; D.SubmitArchive(); D.SubmitInterview(); Check(G.Cash == cash, "Completed branches remain idempotent");
                    G.SetScreen(GameScreen.Pause); await Reload(); Check(D.ReadyForDirector && D.CatRecruited && G.Cash == cash, "All nodes and optional cat survive load");
                    await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), D.Arena, Station(Floor2StationKind.BossStart), () => B.Active);
                    await loop.Frames(70);
                    float hp = B.Health; Check(!B.ApplyDamage(Hit(500)) && B.Health == hp, "Three monitors shield boss body");
                    float fullMonitor = B.MonitorHealth[0];
                    Check(B.DamageMonitor(0, Hit(100)) && B.MonitorHealth[0] < fullMonitor, "Exposed monitor takes damage while the core is shielded");
                    float monitor = B.MonitorHealth[0];
                    G.SetScreen(GameScreen.Pause); await Reload(); Check(B.Active && Mathf.Abs(B.MonitorHealth[0] - monitor) < .1f && B.Health == hp, "Active boss and individual monitor damage survive load");
                    float previousWing = B.MonitorHealth[1];
                    B.Flash(6);
                    Check(B.DamageMonitor(1, Hit(100)) && Mathf.Abs(previousWing - B.MonitorHealth[1] - 1.8f * (fullMonitor - monitor)) < .1f, "Lamp exposure amplifies the same hit on a fresh monitor");
                    P.TakeDamage(10000, B.transform.position); Check(G.CurrentScreen == GameScreen.Knockout && !B.Active && D.ReadyForDirector, "Knockout resets encounter but preserves solved nodes");
                    await loop.Frames(1);
                    Check(!D.Arena.IsSealed, "Knockout releases the arena gates");
                    P.RecoverFromKnockout(); Check(Vector3.Distance(P.transform.position, D.EntryPosition) < .5f && P.Health == P.MaxHealth, "Knockout returns to department checkpoint with health");
                    Check(B.MonitorHealth.All(value => value == HRDirectorBoss.MonitorMaxHealth), "Retry restores all three monitor wings");
                    await DepartmentRegressionFixture.StartArenaEncounterAsync(() => loop.Frames(1), D.Arena, Station(Floor2StationKind.BossStart), () => B.Active);
                    await loop.Frames(70);
                    B.DamageMonitor(0, Hit(10000)); await loop.Frames(2); Check(B.Phase == 2, "First monitor loss enters phase two");
                    B.DamageMonitor(1, Hit(10000)); await loop.Frames(2); Check(B.Phase == 3, "Second monitor loss enters phase three");
                    G.CoffeeCharges = 0;
                    B.DamageMonitor(2, Hit(10000)); await loop.Frames(2); Check(B.CoreExposed && G.CoffeeCharges == G.MaxCoffeeCharges, "All wings destroyed exposes body and replenishes coffee");
                    B.ApplyDamage(Hit(100000)); Check(B.Defeated && !B.Active, "Exposed Sprint Master can be defeated");
                    Check(!GameSaveSystem.CanTravelToFloor(3, out _), "Boss defeat alone cannot unlock the lift");
                    Station(Floor2StationKind.VerdictRelease).Interact(P.gameObject);
                    Check(D.Verdict == 2, "Release station signs the selected report");
                    cash = G.Cash;
                    Station(Floor2StationKind.VerdictContain).Interact(P.gameObject);
                    Check(D.Verdict == 2 && G.Cash == cash, "The other station cannot overwrite or pay the signed verdict again");
                    await CheckCrabCheckpoint();
                    Check(D.CompleteFloor(), "Signed report completes Floor 2"); G.SetScreen(GameScreen.Pause); await Reload();
                    Check(D.Finished && D.Verdict == 2 && B.Defeated && G.Cash == cash, "Completed Floor 2 and its reward survive load");
                    Check(!GameSaveSystem.CanTravelToFloor(4, out _), "Lift rejects skipping directly from Floor 2 to Floor 4");
                    G.StartNewShift(true); await loop.Frames(6); Check(G.CurrentFloor == 1 && !Floor2Director.Instance && P.transform.position.y < -3, "New game after Floor 2 returns to clean Floor 1 basement");
                    Check(GameSaveSystem.LoadNow(), "Finished Floor 2 checkpoint remains loadable from a new shift");
                    await loop.Frames(6);
                    Check(G.CurrentFloor == 2 && D && D.Finished && D.Verdict == 2, "Checkpoint restores the signed departure");
                    int arrivedFloor = 0;
                    void OnArrival(int floor) => arrivedFloor = floor;
                    CampaignLiftTransition.OnCompleted += OnArrival;
                    try
                    {
                        Station(Floor2StationKind.Exit).Interact(P.gameObject);
                        Check(CampaignLiftTransition.IsActive && CampaignLiftTransition.DestinationFloor == 3, "Floor 2 exit calls the Floor 3 lift");
                        for (int frame = 0; frame < CampaignLiftTransition.ReviewTimeout / Time.captureDeltaTime && CampaignLiftTransition.IsActive; frame++) await loop.Frames(1);
                    }
                    finally { CampaignLiftTransition.OnCompleted -= OnArrival; }
                    Check(arrivedFloor == 3 && !CampaignLiftTransition.IsActive && !D && G.CurrentFloor == 3 && G.CurrentScreen == GameScreen.Playing
                        && G.Cash == cash && G.HasWeapon(WeaponType.CaptureNet), "Floor 3 arrival releases the player with their earnings and capture net");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                AudioListener.volume = 0f;
                Application.logMessageReceived -= OnLog;
                foreach (var entry in originals) { if (entry.Value == null) { if (File.Exists(entry.Key)) File.Delete(entry.Key); } else File.WriteAllBytes(entry.Key, entry.Value); }
                restorePreferences();
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "floor2-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[Floor2Regression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
