// Opt-in runtime end-to-end walkthrough for the built Windows Standalone EXE.
// Run under an isolated OS profile or restore native display preferences after the Player exits.
// Runs ONLY when HTVC_AGENT_REVIEW=1 and CLI arg -reviewCampaignSuite <dir> is provided.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Entities;
using System.Reflection;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.UI;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using UnityEngine.SceneManagement;
using Arrival = HowToVibeCoder.Core.GameStateManager.Arrival;
using UnityEngine.UI;

namespace HowToVibeCoder.QA
{
    [DefaultExecutionOrder(32000)]
    public sealed partial class StandaloneCampaignAudit : MonoBehaviour
    {
        [Serializable]
        private sealed class Report
        {
            public string status = "RUNNING";
            public string error = "";
            public float audioListenerVolume;
            public bool audioListenerPaused;
            public bool silentOneShotCleanupVerified;
            public string introChatScreenName = "";
            public List<string> entryChecks = new List<string>();
            public List<string> languagesVerified = new List<string>();
            public List<string> nonCombatPagesVerified = new List<string>();
            public bool zhSettingsTabsVisited;
            public bool wardrobeSkinsTabVisited;
            public bool pauseResumeVerified;
            public bool realCombatHitVerified;
            public bool saveLoadRoundtripVerified;
            public List<int> floorsVisited = new List<int>();
            public bool northLiftDoorsOpen;
            public int victoryCoderCount;
            public List<string> floorSignsLanguagesVerified = new List<string>();
            public string auditModeNote = "Scene loads, lift rides and Floor 2 Claude-Crab pickup/pumps/crouch/Belt+SolderingIron combat run via Unity InputSystem queued Key.E, Key.LeftCtrl and MouseButton.Left events; other floor nodes/bosses are fast-forwarded and UI screens open directly. AudioListener stays muted at 0.0 per silent-PC policy.";
            public int liftTransitionsTested;
            public bool liftMotorValidBeforeTransitions;
            public bool liftMotorStillValidAfterTransitions;
            public List<bool> liftMotorHeardPerRide = new List<bool>();
            public List<float> liftRadioSeconds = new List<float>();
            public List<float> liftRideSeconds = new List<float>();
            public bool musicActive;
            public bool ambientActive;
            public string floor2ObjectiveTitle = "";
            public string floor2ObjectiveText = "";
            public string floor2ObjectiveAfterBriefing = "";
            public string floor2ObjectiveAfterNodes = "";
            public string floor2WeaponText = "";
            public string consoleStatusPillText = "";
            public bool toiletFlushed;
            public int toiletFlushCount;
            public bool toiletFlushAudioPlaying;
            public bool plungerRaycastTargeted;
            public bool plungerPickedUp;
            public bool plungerToolCombatVerified;
            public bool plungerAlpha6NoConsumableConflictVerified;
            public bool coffee3In1WithPlungerVerified;
            public bool plungerWheelAndQVerified;
            public bool plungerSavePersistenceVerified;
            public bool plungerOutsideRestroomVerified;
            public bool plungerRegularNpcHitVerified;
            public bool allStallsPlungeVerified;
            public bool toiletPlungeRaycastTargeted;
            public bool pump2FlushLockVerified;
            public bool postPump3FlushLockVerified;
            public bool postDefeatFlushVerified;
            public bool crabDamageAndHealVerified;
            public bool crabOnboardingDeliveryVerified;
            public bool claudeCrabAllWeaponsVerified;
            public bool claudeCrabInputSystemVerified;
            public bool claudeCrabSpawned;
            public bool claudeCrabBeltHitVerified;
            public bool claudeCrabSolderHitVerified;
            public bool claudeCrabSolderOnlyKillVerified;
            public bool claudeCrabPostDefeatCleanupVerified;
            public bool claudeCrabDefeated;
            public int claudeCrabCashDelta;
            public int claudeCrabPocketFrogDelta;
            public bool vacuumPresent;
            public bool vacuumMoved;
            public bool vacuumAudioPlaying;
            public List<string> verifiedLiveSfx = new List<string>();
            public bool consoleOpenedAndCommandsRun;
            public bool consoleTildeFloor2WarpVerified;
            public List<string> screenshots = new List<string>();
            public List<string> errors = new List<string>();
        }

        private const double SuiteDeadlineSeconds = 160.0 + 3 * CampaignLiftTransition.TravelSeconds;
        private string _folder;
        private readonly Report _report = new Report();
        private readonly StandaloneAuditLog _log = new StandaloneAuditLog();
        private bool _finished;
        private string _pendingCapture;
        private double _captureDeadline;
        private RectTransform _reviewIron;
        private Vector2 _reviewIronTip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (!GameProfile.IsCampaignAudit) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.FindIndex(args, a => a == "-reviewCampaignSuite");
            if (index < 0 || Array.Exists(args, GameProfile.IsMenuReviewArgument)) return;
            StudioAudioSystem.EnforceReviewSilence();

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
                audit._log.Start();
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
            if (_folder == null) return;
            GameSaveSystem.OnTravelArrived += CheckArrivalIncome;
            StartCoroutine(RunGuarded(RunRoutine()));
        }

        private void OnDestroy()
        {
            GameSaveSystem.OnTravelArrived -= CheckArrivalIncome;
            CloseReviewMix();
        }

        private void CheckArrivalIncome(int floor)
        {
            var state = GameStateManager.Instance;
            if (!_finished && state && state.LastCashGainAmount != 0)
                Fail($"F{floor} reported a phantom payment of ${state.LastCashGainAmount} before the arrival checkpoint");
        }

        // Unity drives nested iterators separately; catch failures at the step that raised them.
        private IEnumerator RunGuarded(IEnumerator step)
        {
            while (!_finished)
            {
                object next;
                try
                {
                    if (!step.MoveNext()) yield break;
                    next = step.Current;
                }
                catch (Exception ex)
                {
                    Fail(step + ": " + ex.GetBaseException());
                    yield break;
                }
                yield return next is IEnumerator nested ? RunGuarded(nested) : next;
            }
        }

        private void Update()
        {
            if (_folder != null) StudioAudioSystem.EnforceReviewSilence();
        }

        private void LateUpdate()
        {
            if (_folder == null) return;
            _report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
            if (_finished) return;
            if (_mixWriter != null)
            {
                try { RecordReviewFrame(); }
                catch (Exception ex) { Fail("Review recorder: " + ex.Message); return; }
            }
            // The idle tool follows the desktop pointer in Update, even in a background player.
            if (_reviewIron) _reviewIron.anchoredPosition = _reviewIronTip;
            // Independent of the coroutine: an exception or a missed end-of-frame must still produce a receipt.
            string error = CheckRunHealth();
            if (error != null) Fail(error);
        }

        private string CheckRunHealth()
        {
            if (_report.audioListenerVolume != 0f) return "AudioListener was unmuted during the silent campaign audit";
            string loggedError = _log.FirstError;
            if (loggedError != null) return loggedError;
            double elapsed = Time.realtimeSinceStartupAsDouble;
            if (elapsed >= SuiteDeadlineSeconds) return $"Campaign suite exceeded {SuiteDeadlineSeconds:0} seconds";
            if (_pendingCapture != null && elapsed >= _captureDeadline) return "Timed out waiting for the screenshot frame/write";
            return null;
        }

        private void OnApplicationQuit()
        {
            if (_finished || string.IsNullOrEmpty(_folder)) return;
            _report.errors.Add("Player quit before the audit completed");
            Finish(requestQuit: false);
        }

        private IEnumerator RunRoutine()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 90f;
            while (GameStateManager.Instance == null || GameUIManager.Instance == null)
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline) { Fail("Managers failed to initialize"); yield break; }
                yield return null;
            }

            _report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
            _report.audioListenerPaused = AudioListener.pause;
            if (_report.audioListenerVolume != 0f || _report.audioListenerPaused)
            {
                Fail("Expected muted AudioListener for silent audit");
                yield break;
            }

            if (_onlyShiftComic || _onlyClerk)
            {
                yield return _onlyShiftComic ? RunShiftComicReplay() : RunClerkReplay();
                if (!_finished) Finish();
                yield break;
            }

            if (_onlyAct || _onlyEntry)
            {
                yield return _onlyAct ? RunVerdictReplay() : RunEntryReplay();
                if (!_finished) Finish();
                yield break;
            }

            var registry = GameAssetRegistry.Instance;
            _report.liftMotorValidBeforeTransitions = registry != null && registry.GetAudio("SFX/lift_motor") != null;

            yield return CaptureNonCombatPages(GameStateManager.Instance);
            if (_finished) yield break;
            if (_onlyNonCombatPages)
            {
                Finish();
                yield break;
            }

            // The main menu has no competing glass impacts or gameplay pause.
            yield return VerifySilentOneShots();
            if (_finished) yield break;

            // 1. MainMenu RU + EN + ZH live language switching + ZH Settings + RU Settings + Wardrobe + Skins tab
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return WaitSeconds(1.2f);
            yield return CaptureFrame("exe_main_menu.png", GameScreen.MainMenu);
            if (_finished) yield break;
            _report.languagesVerified.Add("RU");

            var langEnBtn = FindUniqueActiveButton("LangSticker_EN");
            if (langEnBtn == null) { Fail("LangSticker_EN not found"); yield break; }
            langEnBtn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            yield return CaptureFrame("exe_menu_en.png", GameScreen.MainMenu, LocalizationDB.LangEn);
            if (_finished) yield break;
            _report.languagesVerified.Add("EN");

            var langZhBtn = FindUniqueActiveButton("LangSticker_ZH");
            if (langZhBtn == null) { Fail("LangSticker_ZH not found"); yield break; }
            langZhBtn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            yield return CaptureFrame("exe_menu_zh.png", GameScreen.MainMenu, LocalizationDB.LangZh);
            if (_finished) yield break;
            _report.languagesVerified.Add("ZH");

            // Open Settings in ZH and cycle all 4 tabs
            var settingsBtnZh = FindUniqueActiveButton("Btn_Settings");
            if (settingsBtnZh == null) { Fail("Chinese settings button missing"); yield break; }
            settingsBtnZh.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            string[] settingsPages = { "Page_Audio", "Page_Video", "Page_LangControls", "Page_Coop" };
            yield return CaptureAudioSettings("exe_settings_zh.png", LocalizationDB.LangZh);
            if (_finished) yield break;
            string[] zhSettingsFiles = { "exe_settings_video_zh.png", "exe_settings_controls_zh.png", "exe_settings_lan_zh.png" };
            for (int t = 1; t <= 3; t++)
            {
                var tab = FindUniqueActiveButton("FolderTab_" + t);
                if (tab == null) { Fail("Missing Chinese settings tab " + t); yield break; }
                tab.onClick.Invoke();
                yield return WaitSeconds(0.25f);
                yield return CaptureFrame(zhSettingsFiles[t - 1], GameScreen.Settings, LocalizationDB.LangZh, ActivePage(settingsPages[t]));
                if (_finished) yield break;
            }
            _report.zhSettingsTabsVisited = true;
            var settingsDoneZh = FindUniqueActiveButton("Btn_SettingsDone");
            Require(settingsDoneZh, "Chinese settings close button").onClick.Invoke();
            yield return WaitSeconds(0.4f);

            langEnBtn = FindUniqueActiveButton("LangSticker_EN");
            if (langEnBtn == null) { Fail("LangSticker_EN not found for settings"); yield break; }
            langEnBtn.onClick.Invoke();
            yield return WaitSeconds(0.4f);
            var settingsBtnEn = FindUniqueActiveButton("Btn_Settings");
            if (settingsBtnEn == null) { Fail("English settings button missing"); yield break; }
            settingsBtnEn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            yield return CaptureAudioSettings("exe_settings_en.png", LocalizationDB.LangEn);
            if (_finished) yield break;
            string[] enSettingsFiles = { "exe_settings_video_en.png", "exe_settings_controls_en.png", "exe_settings_lan_en.png" };
            for (int t = 1; t <= 3; t++)
            {
                var tab = FindUniqueActiveButton("FolderTab_" + t);
                if (tab == null) { Fail("Missing English settings tab " + t); yield break; }
                tab.onClick.Invoke();
                yield return WaitSeconds(0.3f);
                yield return CaptureFrame(enSettingsFiles[t - 1], GameScreen.Settings, LocalizationDB.LangEn, ActivePage(settingsPages[t]));
                if (_finished) yield break;
            }
            var settingsDoneEn = FindUniqueActiveButton("Btn_SettingsDone");
            if (settingsDoneEn == null) { Fail("English settings close button missing"); yield break; }
            settingsDoneEn.onClick.Invoke();
            yield return WaitSeconds(0.4f);

            var langRuBtn = FindUniqueActiveButton("LangSticker_RU");
            if (langRuBtn == null) { Fail("LangSticker_RU not found"); yield break; }
            langRuBtn.onClick.Invoke();
            yield return WaitSeconds(0.4f);

            var settingsBtn = FindUniqueActiveButton("Btn_Settings");
            if (settingsBtn == null) { Fail("Btn_Settings not found"); yield break; }
            settingsBtn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            yield return CaptureAudioSettings("exe_settings.png", LocalizationDB.LangRu);
            if (_finished) yield break;
            string[] settingsFiles = { "exe_settings_video.png", "exe_settings_controls.png", "exe_settings_lan.png" };
            for (int t = 1; t <= 3; t++)
            {
                var tab = FindUniqueActiveButton("FolderTab_" + t);
                if (tab == null) { Fail("Missing settings tab " + t); yield break; }
                tab.onClick.Invoke();
                yield return WaitSeconds(0.3f);
                yield return CaptureFrame(settingsFiles[t - 1], GameScreen.Settings, expectedPanel: ActivePage(settingsPages[t]));
                if (_finished) yield break;
            }
            var settingsDone = FindUniqueActiveButton("Btn_SettingsDone");
            Require(settingsDone, "Settings close button").onClick.Invoke();
            yield return WaitSeconds(0.4f);

            var wardrobeBtn = FindUniqueActiveButton("Btn_Character");
            if (wardrobeBtn == null) { Fail("Btn_Character not found"); yield break; }
            wardrobeBtn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            foreach (var entry in AuditLocales)
            {
                yield return CaptureWardrobeLocale(entry.lang, entry.suffix);
                if (_finished) yield break;
            }
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return WaitSeconds(0.3f);
            var wardrobeDone = FindUniqueActiveButton("BtnDone");
            Require(wardrobeDone, "Wardrobe close button").onClick.Invoke();
            yield return WaitSeconds(0.4f);

            // 2. Start in the playable hall, then open the optional correspondence from the board.
            var gsm = Require(GameStateManager.Instance, "Main menu state manager");
            var playBtn = FindUniqueActiveButton("Btn_Play");
            if (playBtn == null) { Fail("Btn_Play not found on MainMenu"); yield break; }
            playBtn.onClick.Invoke();

            double introWaitDeadline = Time.realtimeSinceStartupAsDouble + 8f;
            while (Require(gsm, "Intro state manager").CurrentScreen != GameScreen.Playing && Time.realtimeSinceStartupAsDouble < introWaitDeadline)
                yield return null;
            if (gsm.CurrentScreen != GameScreen.Playing || gsm.ArrivalStage != GameStateManager.Arrival.Lobby ||
                gsm.TriedLobbyLift || gsm.MetVeronika)
            {
                Fail("New shift did not hand control to a fresh visitor in the lift hall");
                yield break;
            }
            yield return WaitSeconds(.6f);
            CheckEntryCard(Arrival.Lobby, false);
            _report.entryChecks.Add("new visitor objective");
            var board = GameObject.Find("Floor1_GroundHallAndTechStairs/StairHallFinish/ShiftCorkboard");
            if (!board || !board.TryGetComponent<HowToVibeCoder.Narrative.FloorOneShiftNote>(out var archive))
            {
                Fail("Missing shift correspondence in the lift hall");
                yield break;
            }
            archive.Interact(PlayerFPSController.Instance.gameObject);
            _report.introChatScreenName = gsm.CurrentScreen.ToString();
            if (gsm.CurrentScreen != GameScreen.IntroComic)
            {
                Fail("Expected messages at the noticeboard, got " + gsm.CurrentScreen);
                yield break;
            }
            yield return WaitSeconds(1.8f);
            yield return CaptureScreenAcrossLocales("exe_intro_chat", GameScreen.IntroComic, 1.8f, "MsgRow_1");
            if (_finished) yield break;

            // 3. Enter live Playing state on Floor 1 + repair elevator + capture Pause modal + Resume
            gsm.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(0.8f);
            // Exercise a real weapon hit before any progression bypass or cheat commands.
            yield return TryVerifyRealCombatHit();
            if (_finished) yield break;

            // Save/load in the disposable campaign profile; wait for the new scene's deferred restore.
            int originalCash = gsm.Cash;
            int marker = 1234567;
            gsm.Cash = marker;
            if (!GameSaveSystem.SaveNow()) { Fail("Audit save failed"); yield break; }
            gsm.Cash = marker - 1;
            int oldScene = SceneManager.GetActiveScene().handle;
            if (!GameSaveSystem.LoadNow()) { Fail("Audit load failed"); yield break; }
            double loadDeadline = Time.realtimeSinceStartupAsDouble + 30f;
            while (Time.realtimeSinceStartupAsDouble < loadDeadline &&
                (SceneManager.GetActiveScene().handle == oldScene || GameStateManager.Instance == null || GameStateManager.Instance.Cash != marker))
                yield return null;
            gsm = GameStateManager.Instance;
            _report.saveLoadRoundtripVerified = gsm != null && SceneManager.GetActiveScene().handle != oldScene && gsm.Cash == marker;
            if (!_report.saveLoadRoundtripVerified) { Fail("Audit save/load restore failed"); yield break; }
            gsm.Cash = originalCash;
            yield return CaptureSign("ExitBlade", "ru", "F1:RU", "exe_floor1_signs_ru.png");
            if (_finished) yield break;
            yield return CaptureSign("ExitBlade", "zh", "F1:ZH", "exe_floor1_signs_zh.png");
            if (_finished) yield break;
            yield return CaptureSign("ExitBlade", "en", "F1:EN", "exe_floor1_signs_en.png");
            if (_finished) yield break;
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return CaptureShopAllTabsAndLocales(gsm);
            if (_finished) yield break;

            gsm.SetScreen(GameScreen.SlotMachine);
            yield return WaitSeconds(0.35f);
            yield return CaptureScreenAcrossLocales("exe_slots_777", GameScreen.SlotMachine, 0.35f);
            if (_finished) yield break;
            gsm.SetScreen(GameScreen.SolderingMinigame);
            foreach (var locale in AuditLocales)
            {
                LocalizationDB.SetLanguage(locale.lang);
                yield return null; // Resolve the new locale's board, not the retired canvas.
                yield return CaptureSolderBoard(locale.lang, locale.suffix);
                if (_finished) yield break;
            }
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            gsm.SetScreen(GameScreen.Playing);
            yield return null;
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SolderingIron);
            gsm.HasElevatorKeycard = true;
            gsm.OnElevatorRepair();
            Require(WeaponSystem.Instance, "Weapon system for lift repair").Equip(WeaponType.SolderingIron);
            var boss = ElevatorBossController.Instance;
            if (boss == null || boss.NorthDoorLeft == null || boss.NorthDoorRight == null)
            { Fail("North lift boss/doors missing"); yield break; }
            boss.TriggerBossSequenceAfterSoldering();
            var encounter = boss.CaptureState();
            encounter.State = ElevatorBossState.Defeated;
            encounter.Hp = 0f;
            boss.RestoreState(encounter);
            gsm.BossDefeated = true;
            gsm.ApplyBossVerdict(AgentVerdict.Contained);
            gsm.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(0.8f);
            RecordFloorVisit(1);
            yield return CaptureFrame("exe_floor1_playing.png", GameScreen.Playing);
            if (_finished) yield break;

            gsm.SetScreen(GameScreen.Pause);
            yield return WaitSeconds(0.4f);
            yield return CaptureScreenAcrossLocales("exe_pause", GameScreen.Pause, 0.35f);
            if (_finished) yield break;
            Require(FindUniqueActiveButton("Btn_Resume"), "Pause resume button").onClick.Invoke();
            yield return WaitSeconds(0.35f);
            _report.pauseResumeVerified = Require(gsm, "Resume state manager").CurrentScreen == GameScreen.Playing;
            if (!_report.pauseResumeVerified) { Fail("Resume did not return to Playing"); yield break; }

            var doorField = typeof(ElevatorBossController).GetField("_doorOpenT", BindingFlags.Instance | BindingFlags.NonPublic);
            if (doorField == null || doorField.FieldType != typeof(float))
            { Fail("Expected ElevatorBossController._doorOpenT (float)"); yield break; }
            double doorDeadline = Time.realtimeSinceStartupAsDouble + 5f;
            bool NorthDoorsOpen() => (float)doorField.GetValue(Require(boss, "North lift controller")) >= 0.9f;
            while (!NorthDoorsOpen())
            {
                if (Time.realtimeSinceStartupAsDouble >= doorDeadline) { Fail("North lift doors did not open within 5s"); yield break; }
                yield return null;
            }
            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (hall == null || HasLiftObstacles(hall.transform))
            { Fail("North lift did not open cleanly or repair obstacles remain"); yield break; }
            var lowerCall = Require(hall.GetComponentInChildren<LobbyLiftCall>(true), "Lower lift after repair");
            EntryCheck(!lowerCall.CanInteract() && gsm.ArrivalStage == Arrival.Finished &&
                !Array.Exists(lowerCall.GetComponents<Collider>(), hit => hit.enabled),
                "lower lift still offers a failed call after repair");
            CheckEntryLeds(false);
            _report.entryChecks.Add("lower call unavailable after repair");
            Vector3 doorCenter = (Require(boss.NorthDoorLeft, "North left door").position +
                Require(boss.NorthDoorRight, "North right door").position) * 0.5f;
            _report.northLiftDoorsOpen = true;
            AimPlayerAt(PlayerFPSController.Instance, new Vector3(doorCenter.x, 0.05f, doorCenter.z - 4.2f), new Vector3(doorCenter.x, 1.45f, doorCenter.z));
            yield return WaitSeconds(0.5f);
            yield return CaptureFrame("exe_floor1_north_lift_open.png", GameScreen.Playing);
            if (_finished) yield break;

            // Fixture: provide a subdued recruit, then use the real pickup and desk paths.
            // Active desks should not travel, but the employee must remain on the final receipt.
            var worker = new GameObject("AuditDeskWorker").AddComponent<VibeCoderNPC>();
            worker.Initialize(0, Vector3.zero);
            worker.State = CoderAIState.Subdued;
            worker.Interact(PlayerFPSController.Instance.gameObject);
            var desk = Require(GameObject.Find("GalleyDesk_0"), "Open-space desk").GetComponent<InteractableStation>();
            Require(desk, "Open-space station").Interact(PlayerFPSController.Instance.gameObject);
            if (!desk.IsOccupied || gsm.SeatedCodersCount != 1 || gsm.CodersCaughtThisShift != 1)
            { Fail("Expected one desk placement before leaving the first floor"); yield break; }

            // 4. Ride real CampaignLiftTransition to Floor 2 and verify lift motor audio plays
            yield return RideLiftToFloor(2);
            if (_finished) yield break;
            RecordFloorVisit(2);
            yield return WaitSeconds(1.2f);

            var floor2Ui = Require(GameUIManager.Instance, "Floor 2 HUD");
            _report.floor2ObjectiveTitle = ReadUiText(floor2Ui, "ObjTitle");
            _report.floor2ObjectiveText = ReadUiText(floor2Ui, "ObjNextStep");
            _report.floor2WeaponText = ReadUiText(floor2Ui, "HudWeapon");

            if (_report.floor2ObjectiveTitle.IndexOf("2", StringComparison.OrdinalIgnoreCase) < 0)
                _report.errors.Add("Floor 2 HUD title unexpected: " + _report.floor2ObjectiveTitle);

            yield return CaptureFrame("exe_floor2_playing.png", GameScreen.Playing);
            if (_finished) yield break;

            if (!_report.realCombatHitVerified)
            {
                yield return TryVerifyRealCombatHit();
                if (_finished) yield break;
                if (!_report.realCombatHitVerified)
                {
                    Fail("Real weapon damage check failed");
                    yield break;
                }
            }

            // 5. Floor 2 real progression (Briefing -> Nodes), live Music/Ambient check, Toilet + Vacuum + Key SFX
            var f2Dir = Require(Floor2Director.Instance, "Floor 2 director");
            f2Dir.Briefing();
            yield return WaitSeconds(0.25f);
            _report.floor2ObjectiveAfterBriefing = ReadUiText(floor2Ui, "ObjNextStep");

            f2Dir.CompleteNode(0);
            f2Dir.CompleteNode(1);
            f2Dir.CompleteNode(2);
            yield return WaitSeconds(0.25f);
            _report.floor2ObjectiveAfterNodes = ReadUiText(floor2Ui, "ObjNextStep");

            CheckMusicAndAmbientPlaying();

            var vacuum = FindFirstObjectByType<Floor2RobotVacuum>();
            _report.vacuumPresent = vacuum != null;
            if (vacuum != null)
            {
                Vector3 beforePos = vacuum.transform.position;
                vacuum.OnPlayerBumped(Vector3.forward, 4.8f);
                var vacuumTarget = vacuum.transform.position + Vector3.up * 0.12f;
                var vacuumFeet = vacuum.transform.position + new Vector3(0f, 0f, 2.5f);
                vacuumFeet.y = 0.05f;
                AimPlayerAt(PlayerFPSController.Instance, vacuumFeet, vacuumTarget);
                bool chirpClick = false, chirpHover = false;
                yield return WaitForAudioClip("SFX/ui_click", "ui_click", 0.35f, p => chirpClick = p);
                if (!chirpClick) yield return WaitForAudioClip("SFX/ui_hover", "ui_hover", 0.25f, p => chirpHover = p);
                _report.vacuumAudioPlaying = chirpClick || chirpHover;
                if (_report.vacuumAudioPlaying) _report.verifiedLiveSfx.Add(chirpClick ? "ui_click" : "ui_hover");
                yield return WaitSeconds(1.4f);
                _report.vacuumMoved = Vector3.Distance(beforePos, Require(vacuum, "Bumped vacuum").transform.position) > 0.01f;
                vacuumTarget = vacuum.transform.position + Vector3.up * 0.12f;
                vacuumFeet = vacuum.transform.position + new Vector3(0f, 0f, 2.5f);
                vacuumFeet.y = 0.05f;
                AimPlayerAt(PlayerFPSController.Instance, vacuumFeet, vacuumTarget);
                yield return null;
                yield return null;
                yield return CaptureFrame("exe_floor2_vacuum.png", GameScreen.Playing);
                if (_finished) yield break;
            }

            var middleBowl = GameObject.Find("WC_ToiletBowl_1");
            var flush = middleBowl != null ? middleBowl.GetComponent<Floor2ToiletFlush>() : null;
            var stallPivot = GameObject.Find("WC_StallDoorPivot_1");
            var stall = stallPivot != null ? stallPivot.GetComponentInChildren<Floor2StallDoor>() : null;
            if (flush == null || stall == null) { Fail("Middle restroom toilet or stall missing"); yield break; }
            var toiletPlayer = Require(PlayerFPSController.Instance, "Restroom player");
            if (!stall.IsOpen) stall.Interact(toiletPlayer.gameObject);
            yield return WaitSeconds(0.8f);
            if (Mathf.Abs(Mathf.DeltaAngle(0f, Require(stallPivot, "Stall door pivot").transform.localEulerAngles.y)) <= 75f)
            { Fail("Middle stall did not swing wide open"); yield break; }
            var bowlCollider = Require(middleBowl, "Toilet bowl").GetComponentInChildren<Collider>();
            if (bowlCollider == null) { Fail("Toilet collider missing"); yield break; }
            bool toiletVisible = false;
            Vector3[] toiletPositions =
            {
                new Vector3(-10.25f, 0.05f, -11.25f),
                new Vector3(-9.75f, 0.05f, -11.20f),
                new Vector3(-10.45f, 0.05f, -11.35f),
                new Vector3(-9.50f, 0.05f, -11.30f)
            };
            foreach (var toiletFeet in toiletPositions)
            {
                AimPlayerAt(toiletPlayer, toiletFeet, Require(bowlCollider, "Toilet collider").bounds.center);
                yield return null;
                yield return null;
                if (ReferenceEquals(Require(toiletPlayer, "Restroom player").CurrentInteractable, flush) &&
                    toiletPlayer.CurrentPromptText?.Contains("[E]") == true)
                { toiletVisible = true; break; }
            }
            if (!toiletVisible) { Fail("Toilet or flush prompt obstructed"); yield break; }
            // Test the flush prompt above; photograph the open door's inner lever and the bowl together.
            var lever = DetailMesh(stallPivot.transform, "WC_DoorHardware/ReturnLever_1");
            yield return CaptureDetail("exe_floor2_restroom.png", new Vector3(-9.58f, 0.05f, -11.38f),
                new Vector3(-11.09f, 0.72f, -11.54f), 48f, new[] { middleBowl.GetComponent<Renderer>(), lever });
            if (_finished) yield break;
            if (flush != null && toiletPlayer != null)
            {
                flush.Interact(toiletPlayer.gameObject);
                _report.toiletFlushed = flush.FlushCount > 0;
                _report.toiletFlushCount = flush.FlushCount;
                yield return WaitForAudioClip("SFX/toilet_flush", "toilet_flush", 0.5f, played => _report.toiletFlushAudioPlaying = played);
                if (_report.toiletFlushAudioPlaying) _report.verifiedLiveSfx.Add("toilet_flush");
            }

            yield return WaitSeconds(4f); // flush banner must expire before other frames

            var mirrors = stallPivot.transform.parent.GetComponentsInChildren<PlanarMirrorReflection>();
            if (mirrors.Length != 2) throw new InvalidOperationException("Expected both restroom vanity mirrors");
            var vanity = new List<Renderer>();
            foreach (var mirror in mirrors) vanity.Add(mirror.GetComponent<MeshRenderer>());
            var roomDetails = Require(GameObject.Find("F2_RoomDetails"), "Restroom detail pass").transform;
            vanity.Add(DetailMesh(roomDetails, "Quartz worktop with two cutouts"));
            yield return CaptureDetail("exe_floor2_restroom_vanity.png", new Vector3(-8.5f, 0.05f, -9.60f),
                new Vector3(-8.7f, 1.42f, -6.42f), 50f, vanity);
            if (_finished) yield break;

            yield return CaptureDetail("exe_floor2_restroom_se_corner.png", new Vector3(-8.4f, 0.05f, -9.8f),
                new Vector3(-5.8f, 1.05f, -13.4f), 62f, Array.Empty<Renderer>());
            if (_finished) yield break;

            // Verify full Floor 2 Plunger + Claude-Crab encounter via real raycasts & real WeaponSystem attacks
            yield return VerifyFloor2PlungerAndClaudeCrab(toiletPlayer, flush, bowlCollider);
            if (_finished) yield break;

            var sfxChecks = new[]
            {
                ("solder_zap", "solder_sizzle"),
                ("bait_deploy", "macbook_bait"),
                ("slot_win_fanfare", "slot_win_fanfare"),
                ("slot_win_jackpot", "slot_win_jackpot"),
                ("galley_whack", "galley_whack"),
                ("belt_whip", "belt_whip"),
                ("fist_punch", "fist_punch"),
                ("uzi_shot", "uzi_shot"),
                ("shotgun_blast", "shotgun_blast"),
                ("footstep_carpet_1", "footstep_carpet_1"),
                ("footstep_marble_1", "footstep_marble_1"),
                ("water_splash", "water_splash"),
                ("boss_impact", "boss_impact"),
                ("hitmarker", "hitmarker"),
                ("tarot_cash", "tarot_cash"),
                ("shiny_sparkle", "shiny_sparkle")
            };
            foreach (var (triggerKey, expectedClipName) in sfxChecks)
            {
                Require(StudioAudioSystem.Instance, "SFX audio system").PlaySfx(triggerKey, 0.45f, 1.0f);
                bool okSfx = false;
                yield return WaitForAudioClip("SFX/" + expectedClipName, expectedClipName, 0.5f, p => okSfx = p);
                if (okSfx) _report.verifiedLiveSfx.Add(triggerKey);
                else _report.errors.Add("Live AudioSource did not play " + triggerKey);
            }

            // Inspect the console on F2, but defer the destructive scene warps until after the final receipt.
            var dc = Require(DeveloperConsoleController.EnsureExists(), "Developer console");
            DeveloperConsoleController.IsConsoleEnabledInSettings = true;
#if ENABLE_INPUT_SYSTEM
            var prevConsoleBg = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var consoleKb = Keyboard.current;
            if (consoleKb != null)
            {
                InputSystem.QueueStateEvent(consoleKb, new KeyboardState(Key.Backquote));
                yield return null;
                InputSystem.QueueStateEvent(consoleKb, new KeyboardState());
                yield return null;
            }
            else
            {
                dc.SetConsoleOpen(true);
            }
#else
            dc.SetConsoleOpen(true);
#endif
            if (!DeveloperConsoleController.IsOpen)
            {
                Fail("Console did not open on Key.Backquote (~)");
                yield break;
            }
            dc.ExecuteCommand("sv_cheats 1");
            dc.ExecuteCommand("noclip");
            dc.ExecuteCommand("god");
            _report.consoleOpenedAndCommandsRun = DeveloperConsoleController.IsOpen
                && DeveloperConsoleController.SvCheatsEnabled
                && DeveloperConsoleController.NoclipEnabled
                && DeveloperConsoleController.GodModeEnabled;
            yield return WaitSeconds(0.25f);
            _report.consoleStatusPillText = ReadConsolePillText(dc);
            yield return CaptureFrame("exe_floor2_hud_console.png", GameScreen.Playing);
            if (_finished) yield break;
            foreach (var language in new[] { LocalizationDB.LangEn, LocalizationDB.LangZh })
            {
                LocalizationDB.SetLanguage(language);
                dc.ExecuteCommand("help");
                dc.ExecuteCommand("sv_cheats 1");
                yield return WaitSeconds(0.3f);
                if (language == LocalizationDB.LangZh && !ReadConsolePillText(dc).Contains("第2层：人事"))
                    _report.errors.Add("ZH console status pill is missing 第2层：人事");
                yield return CaptureFrame(language == LocalizationDB.LangEn ? "exe_floor2_hud_console_en.png" : "exe_floor2_hud_console_zh.png", GameScreen.Playing, language);
                if (_finished) yield break;
            }
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            dc.ExecuteCommand("noclip");
            dc.ExecuteCommand("god");

            dc.ExecuteCommand("sv_cheats 0");
            dc.SetConsoleOpen(false);
#if ENABLE_INPUT_SYSTEM
            InputSystem.settings.backgroundBehavior = prevConsoleBg;
#endif
            yield return WaitSeconds(0.25f);

            var kitchen = Require(GameObject.Find("F2_KitchenVisuals"), "Kitchen detail pass").transform;
            // From the open end of the slat divider: oven door in front, shaker cabinets behind.
            yield return CaptureDetail("exe_floor2_kitchen.png", new Vector3(15.17f, 0.05f, 9.70f),
                new Vector3(17.72f, 1.42f, 12.31f), 48f, new[] {
                    DetailMesh(kitchen, "Island microwave/Smoked door window"), DetailMesh(kitchen, "Island microwave/Steel body, chamber and controls"),
                    DetailMesh(kitchen, "Upper shaker doors/Door 5") });
            if (_finished) yield break;
            yield return CaptureDetail("exe_floor2_kitchen_counter.png", new Vector3(18.55f, 0.05f, 14.6f),
                new Vector3(19.65f, 1.48f, 17.45f), 48f, new[] {
                    DetailMesh(kitchen, "Upper shaker doors/Door 5"), DetailMesh(kitchen.parent, "Kitchen_FaucetNeck"),
                    DetailMesh(kitchen.parent, "Kitchen_SinkRim") });
            if (_finished) yield break;

            yield return CaptureSign("F2_RetroPrompt", "en", "F2:EN", "exe_floor2_signs_en.png");
            if (_finished) yield break;
            yield return CaptureSign("F2_RetroPrompt", "zh", "F2:ZH", "exe_floor2_signs_zh.png");
            if (_finished) yield break;
            yield return CaptureSign("F2_PitchLabel", "ru", "F2:RU", "exe_floor2_pitch_ru.png");
            if (_finished) yield break;
            yield return CaptureDetail("exe_floor2_pitch_south.png", new Vector3(0.5f, 0.05f, -16.8f),
                new Vector3(-5.0f, 1.10f, -16.2f), 62f, Array.Empty<Renderer>());
            if (_finished) yield break;
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            // 6. Ride second lift to Floor 3
            var liveF2Dir = Require(Floor2Director.Instance, "Floor 2 director before lift");
            if (GameStateManager.Instance.CodersCaughtThisShift != 1)
            { Fail("The real F2 save/load lost the first-floor employee"); yield break; }
            liveF2Dir.Verdict = 1;
            yield return RideLiftToFloor(3);
            if (_finished) yield break;
            RecordFloorVisit(3);
            yield return WaitSeconds(1.2f);
            var station3 = FindFirstObjectByType<Floor3Station>();
            if (station3 == null || !station3.CanInteract()) { Fail("Floor 3 active station missing"); yield break; }
            // The suspended trading sign is a separate shot; photograph the two desk variants from their operator aisles.
            yield return CaptureTradingDesk("exe_floor3_trading_risk.png", "f3_trading_terminal_0", new Vector3(-20f, 0f, 13f));
            if (_finished) yield break;
            yield return CaptureTradingDesk("exe_floor3_trading_cooling.png", "f3_trading_terminal_1", new Vector3(-15f, 0f, 13f));
            if (_finished) yield break;
            yield return CaptureSign("F3_Trading", "ru", "F3:RU", "exe_floor3_playing.png");
            if (_finished) yield break;
            yield return CaptureSign("F3_Trading", "en", "F3:EN", "exe_floor3_signs_en.png");
            if (_finished) yield break;
            yield return CaptureSign("F3_Trading", "zh", "F3:ZH", "exe_floor3_signs_zh.png");
            if (_finished) yield break;
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            // 7. Ride third lift to Floor 4
            Require(Floor3Director.Instance, "Floor 3 director before lift").Verdict = 1;
            yield return RideLiftToFloor(4);
            if (_finished) yield break;
            RecordFloorVisit(4);
            yield return WaitSeconds(1.2f);
            var station4 = Require(GameObject.Find("F4_LaserNode_1"), "East laser node").GetComponent<Floor4Station>();
            var player4 = PlayerFPSController.Instance;
            var gate = Require(GameObject.Find("F4_LaserGate_1"), "East laser gate").transform;
            var lasers = gate.GetComponentsInChildren<F4LaserHazard>();
            if (!station4 || !station4.CanInteract() || lasers.Length != 3)
            { Fail("East laser station or its three beams missing"); yield break; }
            Transform kiosk = null;
            foreach (Transform prop in station4.transform.parent)
                if (prop.name == "f4_biometric_reader" && (prop.position - station4.transform.position).sqrMagnitude < 0.16f)
                { kiosk = prop; break; }
            var hardware = new List<Renderer> { DetailMesh(gate, "ReceiverHousing/ArmouredCase"),
                Require(kiosk, "East biometric kiosk").GetComponentInChildren<MeshRenderer>() };
            foreach (var beam in lasers)
            {
                hardware.Add(beam.EmitterLens);
                hardware.Add(beam.ReceiverLens);
            }
            yield return CaptureDetail("exe_floor4_playing.png", new Vector3(2.38f, 0.05f, 8.95f),
                new Vector3(6.55f, 0.97f, 10.30f), 56f, hardware, lasers);
            if (_finished) yield break;
            Require(station4, "Floor 4 station");
            AimPlayerAt(player4, station4.transform.position + new Vector3(0f, 0.05f, 1.5f), station4.transform.position + Vector3.up);
            if (!station4.CanInteract()) { Fail("Floor 4 station unavailable"); yield break; }
            station4.Interact(player4.gameObject);
            yield return CaptureSign("F4_PolygraphInscription", "ru", "F4:RU", "exe_floor4_signs_ru.png");
            if (_finished) yield break;
            yield return CaptureSign("F4_PolygraphInscription", "zh", "F4:ZH", "exe_floor4_signs_zh.png");
            if (_finished) yield break;
            yield return CaptureSign("F4_PolygraphInscription", "en", "F4:EN", "exe_floor4_signs_en.png");
            if (_finished) yield break;
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            gsm = Require(GameStateManager.Instance, "Victory state manager");
            gsm.SetScreen(GameScreen.Victory);
            yield return WaitSeconds(0.4f);
            var countLabel = Array.Find(GameUIManager.Instance.GetComponentsInChildren<Text>(), text =>
                text.name == "Value" && text.transform.parent && text.transform.parent.parent &&
                text.transform.parent.parent.name == "RowCoders");
            if (!countLabel || countLabel.text != "1")
            { Fail("Final receipt lost or duplicated the first-floor employee"); yield break; }
            _report.victoryCoderCount = gsm.CodersCaughtThisShift;
            yield return CaptureScreenAcrossLocales("exe_victory", GameScreen.Victory, 0.4f);
            if (_finished) yield break;
            gsm.SetScreen(GameScreen.Playing);
            yield return null;

            // Console jumps intentionally start fresh scenes. Do not silently substitute
            // that empty run for the tested campaign at the F2/F3 boundary.
            dc = Require(DeveloperConsoleController.EnsureExists(), "Developer console after campaign");
#if ENABLE_INPUT_SYSTEM
            prevConsoleBg = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#endif
            dc.SetConsoleOpen(true);
            dc.ExecuteCommand("sv_cheats 1");
            // Test real console warp sequence: floor 1 -> [~] -> sv_cheats 1 -> floor 2
            dc.ExecuteCommand("floor 1");
            double warpDeadline1 = Time.realtimeSinceStartupAsDouble + 25.0;
            while (Time.realtimeSinceStartupAsDouble < warpDeadline1 &&
                (SceneManager.GetActiveScene().name != "Floor1_Entropic" || GameStateManager.Instance == null || GameStateManager.Instance.CurrentScreen != GameScreen.Playing))
                yield return null;
            if (SceneManager.GetActiveScene().name != "Floor1_Entropic")
            {
                Fail("Console command 'floor 1' did not load Floor1_Entropic");
                yield break;
            }
            yield return null;
            yield return null;
#if ENABLE_INPUT_SYSTEM
            consoleKb = Keyboard.current;
            if (consoleKb != null)
            {
                InputSystem.QueueStateEvent(consoleKb, new KeyboardState(Key.Backquote));
                yield return null;
                InputSystem.QueueStateEvent(consoleKb, new KeyboardState());
                yield return null;
            }
            else
            {
                dc.SetConsoleOpen(true);
            }
#else
            dc.SetConsoleOpen(true);
#endif
            if (!DeveloperConsoleController.IsOpen)
            {
                Fail("Console did not open via Key.Backquote (~) on Floor 1");
                yield break;
            }
            dc.ExecuteCommand("sv_cheats 1");
            dc.ExecuteCommand("floor 2");
            double warpDeadline2 = Time.realtimeSinceStartupAsDouble + 25.0;
            while (Time.realtimeSinceStartupAsDouble < warpDeadline2 &&
                (SceneManager.GetActiveScene().name != "Floor2_HR" || GameStateManager.Instance == null || GameStateManager.Instance.CurrentFloor != 2 || GameStateManager.Instance.CurrentScreen != GameScreen.Playing))
                yield return null;
            if (SceneManager.GetActiveScene().name != "Floor2_HR")
            {
                Fail("Console command 'floor 2' did not load Floor2_HR from Floor 1");
                yield break;
            }
            yield return null;
            yield return null;
            _report.consoleTildeFloor2WarpVerified = GameStateManager.Instance != null
                && GameStateManager.Instance.CurrentFloor == 2
                && GameStateManager.Instance.CurrentScreen == GameScreen.Playing;
            dc.ExecuteCommand("sv_cheats 0");
            dc.SetConsoleOpen(false);
#if ENABLE_INPUT_SYSTEM
            InputSystem.settings.backgroundBehavior = prevConsoleBg;
#endif
            yield return WaitSeconds(0.25f);

            _report.liftMotorStillValidAfterTransitions =
                GameAssetRegistry.Instance != null && GameAssetRegistry.Instance.GetAudio("SFX/lift_motor") != null;

            if (!_report.liftMotorStillValidAfterTransitions)
                _report.errors.Add("SFX/lift_motor clip became null after lift transitions");
            if (_report.liftMotorHeardPerRide.Count != 3 || _report.liftMotorHeardPerRide.Contains(false))
                _report.errors.Add("Lift motor AudioSource was not heard playing on all 3 rides");
            if (!_report.toiletFlushed || !_report.toiletFlushAudioPlaying)
                _report.errors.Add("Floor2ToiletFlush or toilet_flush AudioSource did not play");
            if (!_report.vacuumMoved || !_report.vacuumAudioPlaying || !_report.screenshots.Contains(Path.Combine(_folder, "exe_floor2_vacuum.png")))
                _report.errors.Add("Floor2RobotVacuum bump, AudioSource, or close-up capture failed");
            if (!_report.consoleOpenedAndCommandsRun ||
                (_report.consoleStatusPillText.IndexOf("CHEATS:ON", StringComparison.OrdinalIgnoreCase) < 0 &&
                 _report.consoleStatusPillText.IndexOf("ЧИТЫ:ВКЛ", StringComparison.OrdinalIgnoreCase) < 0 &&
                 _report.consoleStatusPillText.IndexOf("作弊:开", StringComparison.OrdinalIgnoreCase) < 0))
                _report.errors.Add("Console status pill did not reflect cheats enabled (" + _report.consoleStatusPillText + ")");
            if (_report.floor2ObjectiveAfterBriefing == _report.floor2ObjectiveText)
                _report.errors.Add("Floor2Director.Briefing() did not advance HUD objective");
            Finish();
        }

        private static bool HasLiftObstacles(Transform hall)
        {
            foreach (Transform child in hall)
            {
                string n = child.name;
                if ((n == "f1_prop_stanchion_belt" || n == "f1_prop_safety_cone" || n == "f1_prop_aframe_repair" || n == "CautionBelt" || n == "BeltStripe" || n == "ServiceNotice" || n == "FaultIndicator") && child.gameObject.activeInHierarchy) return true;
                if (n == "lift_indicator_err")
                    foreach (var t in child.GetComponentsInChildren<Transform>(false))
                        if (t.name == "LED" || t.name.StartsWith("LED.", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private IEnumerator CaptureSign(string name, string language, string label, string file)
        {
            var sign = GameObject.Find(name);
            var player = PlayerFPSController.Instance;
            if (sign == null || player == null) { Fail("Missing sign or player: " + name); yield break; }
            var text = sign.GetComponentInChildren<TMPro.TextMeshPro>(true);
            if (text == null || !text.gameObject.activeInHierarchy) { Fail("Missing active sign text: " + name); yield break; }
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return WaitSeconds(0.3f);
            string original = Require(text, "Sign text: " + name).text;
            LocalizationDB.SetLanguage(language);
            yield return WaitSeconds(0.5f);
            if (!text || !player || string.IsNullOrWhiteSpace(text.text) || (language != LocalizationDB.LangRu && text.text == original))
            { Fail("Sign did not translate: " + label); yield break; }
            Vector3 target = text.transform.position;
            Vector3 front = -text.transform.forward;
            front.y = 0f;
            if (front.sqrMagnitude < 0.01f) front = Vector3.back;
            bool isExitBlade = string.Equals(name, "ExitBlade", StringComparison.Ordinal);
            float dist = string.Equals(name, "F2_PitchLabel", StringComparison.Ordinal)
                ? 5.2f
                : (isExitBlade ? 2.9f : (target.y > 2.3f ? 3.6f : 2.5f));
            Vector3 lateral = isExitBlade ? text.transform.right * 0.22f : Vector3.zero;
            Vector3 feet = target + front.normalized * dist + lateral;
            // ExitBlade hangs 2.66 m above the lower hall, not above the floor where the save restored the player.
            feet.y = isExitBlade ? target.y - 2.66f + 0.05f : 0.05f;
            Vector3 aimTarget = target - Vector3.up * (isExitBlade ? 0.08f : (target.y > 2.3f ? 0.20f : 0f));
            yield return CaptureDetail(file, feet, aimTarget, isExitBlade ? 30f : 43f, new[] { text.GetComponent<Renderer>() },
                language: language, panel: text.gameObject);
            if (!_finished) _report.floorSignsLanguagesVerified.Add(label);
        }

        private IEnumerator CaptureWardrobeLocale(string language, string suffix)
        {
            if (!string.Equals(LocalizationDB.CurrentLanguage, language, StringComparison.OrdinalIgnoreCase))
            {
                LocalizationDB.SetLanguage(language);
                yield return WaitSeconds(0.45f);
            }
            yield return CaptureFrame("exe_wardrobe" + suffix + ".png", GameScreen.Wardrobe, language, ActivePage("Page_Look"));
            if (_finished) yield break;

            var skinsTab = FindUniqueActiveButton("WardrobeTab_1");
            if (skinsTab == null) { Fail("WardrobeTab_1 not found" + suffix); yield break; }
            skinsTab.onClick.Invoke();
            yield return WaitSeconds(0.4f);
            yield return CaptureFrame("exe_wardrobe_skins" + suffix + ".png", GameScreen.Wardrobe, language, ActivePage("Page_WeaponSkins"));
            if (_finished) yield break;
            _report.wardrobeSkinsTabVisited = true;

            var lookTab = FindUniqueActiveButton("WardrobeTab_0");
            Require(lookTab, "Wardrobe look tab" + suffix).onClick.Invoke();
            yield return WaitSeconds(0.25f);
        }

        private static readonly (string lang, string suffix)[] AuditLocales =
        {
            (LocalizationDB.LangRu, ""),
            (LocalizationDB.LangEn, "_en"),
            (LocalizationDB.LangZh, "_zh")
        };

        // Optional quick replay of exactly these pages, including at the secondary 720p QA size.
        private readonly bool _onlyNonCombatPages =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewNonCombatUIOnly") >= 0;

        // The F1 replay deliberately loads synthetic pre-lift saves. It never mutates
        // the ordinary campaign walk or runs in a user profile.
        private readonly bool _onlyEntry =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewF1Entry") >= 0;

        private static void EntryCheck(bool ok, string issue)
        {
            if (!ok) throw new InvalidOperationException("F1 entry: " + issue);
        }

        private static void CheckEntryCard(Arrival stage, bool tried)
        {
            var g = Require(GameStateManager.Instance, "F1 state");
            EntryCheck(g.CurrentFloor == 1 && g.CurrentScreen == GameScreen.Playing &&
                g.ArrivalStage == stage && g.TriedLobbyLift == tried && g.MetVeronika == (stage == Arrival.Finished),
                $"expected {stage}, tried={tried}; got {g.ArrivalStage}, tried={g.TriedLobbyLift}, met={g.MetVeronika}");
            Canvas.ForceUpdateCanvases();
            var card = ActivePage("ObjectiveCard").transform;
            StandaloneMenuReview.CheckVisibleText(card, "ObjTitle");
            // CampaignReadout disables the raw Text. Its child renders the tinted keys.
            StandaloneMenuReview.CheckVisibleText(card, "ObjNextStep/Primary");
            string title = card.Find("ObjTitle").GetComponent<Text>().text;
            string task = card.Find("ObjNextStep").GetComponent<Text>().text;
            string displayed = card.Find("ObjNextStep/Primary").GetComponent<Text>().text;
            string expected = stage switch
            {
                Arrival.Lobby => LocalizationDB.T("К ДИРЕКТОРУ", "FIND THE DIRECTOR", "去找总监"),
                Arrival.FindStairs => LocalizationDB.T("ЛИФТ НЕ РАБОТАЕТ", "LIFT OUT OF ORDER", "电梯故障"),
                Arrival.Climb => LocalizationDB.T("СЛУЖЕБНАЯ ЛЕСТНИЦА", "SERVICE STAIRS", "员工楼梯"),
                Arrival.Reception => LocalizationDB.T("ОТДЕЛ КАДРОВ", "HUMAN RESOURCES", "人事部"),
                _ => LocalizationDB.T("ПЕРВАЯ СМЕНА", "FIRST SHIFT", "首次值班")
            };
            bool showControls = stage == Arrival.Lobby &&
                Vector3.Distance(PlayerFPSController.Instance.transform.position, PlayerFPSController.LobbyRespawn) < .3f;
            if (stage == Arrival.FindStairs)
                EntryCheck(task.Contains(LocalizationDB.T("лестниц", "stairs", "楼梯")), "wrong route after a call: " + task);
            EntryCheck(title == expected && task == g.GetCurrentObjectiveText() &&
                displayed == CampaignReadout.FormatObjective(task, out _) &&
                card.Find("ArrivalControls").gameObject.activeInHierarchy == showControls &&
                !card.Find("EquipmentRow").gameObject.activeInHierarchy,
                $"{stage} stale HUD: {title} / {task} / visible: {displayed}");
        }

        private static void CheckEntryLeds(bool lit)
        {
            var hall = Require(GameObject.Find("Floor1_GroundHallAndTechStairs"), "Lobby").transform;
            foreach (Transform child in hall)
            {
                if (!child.gameObject.activeInHierarchy) continue;
                switch (child.name)
                {
                    case "f1_prop_stanchion_belt": case "f1_prop_safety_cone":
                    case "f1_prop_aframe_repair": case "f1_prop_toolbox":
                    case "CautionBelt": case "BeltStripe": case "CoiledServiceLead": case "StairLintel":
                        EntryCheck(false, "obsolete lobby dressing: " + child.name); break;
                }
            }
            if (!FloorFixtureState.IsLiftReady(GameStateManager.Instance))
            {
                var ticket = Require(hall.Find("ServiceNotice"), "Lobby ticket");
                var label = Require(ticket.GetComponentInChildren<TMPro.TextMeshPro>(), "Ticket label");
                EntryCheck(ticket.gameObject.activeInHierarchy && ticket.GetComponent<BoxCollider>() is { isTrigger: true, enabled: true } &&
                    label.text == LocalizationDB.T("ЗАЯВКА 17", "TICKET 17", "工单 17"), "ticket missing or spoils the lift failure");
            }
            var display = Require(hall.Find("lift_indicator_err"), "Lift display");
            var station = Require(hall.Find("lift_call_station"), "Call station");
            var led = Require(Array.Find(display.GetComponentsInChildren<Transform>(true), t => t.name == "LED"), "ERR LED");
            var cross = Require(Array.Find(station.GetComponentsInChildren<Transform>(true), t => t.name == "Fault cross"), "Call cross");
            EntryCheck(led.gameObject.activeInHierarchy == lit && cross.gameObject.activeInHierarchy == lit,
                "fault display and call station should both be " + (lit ? "on" : "off"));
        }

        private static IEnumerator WaitForEntryScene(int previous, GameScreen expected = GameScreen.Playing)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (true)
            {
                var g = GameStateManager.Instance;
                if (g && g.gameObject.scene.handle != previous && g.gameObject.scene == SceneManager.GetActiveScene() &&
                    g.HasStartedShift && !GameSaveSystem.IsLoadPending && g.CurrentScreen == expected) break;
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    throw new TimeoutException("F1 entry did not resume in a fresh scene");
                yield return null;
            }
            yield return null; // Let the player ray and the HUD observe the restored pose.
            yield return null;
        }

        private IEnumerator ReloadEntry(bool legacy = false)
        {
            EntryCheck(GameProfile.IsCampaignAudit && _onlyEntry, "refusing to alter a normal profile");
            var g = GameStateManager.Instance;
            var stage = g.ArrivalStage;
            var pose = PlayerFPSController.Instance.transform.position;
            bool tried = g.TriedLobbyLift;
            var onboarding = g.Onboarding;
            int cash = g.Cash, frogs = g.PocketFrogCount, bait = g.BaitStock, story = g.StoryBeatsMask;
            bool perched = BugFrogManager.Instance.HasDeskFrog;
            // Do not let backup fallback produce a false pass for a missing legacy field.
            if (legacy) GameSaveSystem.ClearSave();
            EntryCheck(GameSaveSystem.SaveNow(), "save failed at " + stage);
            string file = Path.Combine(GameProfile.DataPath, "htvc_floor1_save.json");
            var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file));
            EntryCheck((bool?)json["TriedLobbyLift"] == tried, "missing or wrong lift flag in " + stage);
            if (legacy)
            {
                EntryCheck(!tried && !File.Exists(file + ".bak") && (int?)json["Version"] == 5 &&
                    json.Remove("TriedLobbyLift"), "invalid legacy v5 fixture");
                // Recreate a pre-demo hall save taken before the first vent spawn.
                // At reception the real E catch has already removed the demonstration frog.
                var floor = json["Floor1Frogs"];
                if (stage == Arrival.Lobby)
                {
                    floor["Issued"] = 0;
                    floor["SpawnDelay"] = .35f;
                    floor["Alive"] = new Newtonsoft.Json.Linq.JArray();
                }
                foreach (Newtonsoft.Json.Linq.JObject frog in floor["Alive"])
                {
                    EntryCheck((bool?)frog["OnCounter"] != true, "cannot put a live counter frog in a v5 fixture");
                    frog.Remove("OnCounter");
                }
                File.WriteAllText(file, json.ToString());
            }
            int scene = g.gameObject.scene.handle;
            EntryCheck(GameSaveSystem.LoadNow(), "load rejected at " + stage);
            yield return WaitForEntryScene(scene);
            g = GameStateManager.Instance;
            CheckEntryCard(stage, tried);
            CheckEntryLeds(tried);
            EntryCheck(Vector3.Distance(PlayerFPSController.Instance.transform.position, pose) < .35f &&
                g.Cash == cash && g.BaitStock == bait && g.PocketFrogCount == frogs && g.Onboarding == onboarding &&
                g.StoryBeatsMask == story && !g.HasElevatorKeycard && !g.ElevatorRepaired && !g.IsFloor2Unlocked,
                "load lost progress or relocated player at " + stage);
            if (!legacy || stage != Arrival.Lobby)
                EntryCheck(BugFrogManager.Instance.HasDeskFrog == perched, "lost or duplicated counter frog on Continue");
            _report.entryChecks.Add((legacy ? "legacy v5 " : "roundtrip ") + stage + ", tried=" + tried);
        }

        private IEnumerator RunEntryReplay()
        {
            EntryCheck(GameProfile.IsCampaignAudit && !_onlyNonCombatPages, "incompatible audit mode");
            _report.auditModeNote = "F1 only. Fixed poses, raycast and queued E, counter frog, prepaid HR visit, v5 checkpoints, first hire and pocket beacon. Staged price boundaries and knockout. No full campaign claim.";
#if ENABLE_INPUT_SYSTEM
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            IEnumerator PressE(IInteractable target)
            {
                var player = PlayerFPSController.Instance;
                EntryCheck(ReferenceEquals(player.CurrentInteractable, target) && target.CanInteract(),
                    $"missed {target} at {player.transform.position}: {player.CurrentPromptText}");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return new WaitForEndOfFrame(); // Consume CampaignReadout.LateUpdate.
            }
            try
            {
                yield return null;
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                yield return null;
                Require(FindUniqueActiveButton("Btn_Play"), "F1 Play").onClick.Invoke();
                yield return WaitForEntryScene(-1);
                RecordFloorVisit(1);
                yield return WaitSeconds(.8f);
                CheckEntryCard(Arrival.Lobby, false);
                yield return CaptureFrame("f1_spawn.png", GameScreen.Playing);
                var cli = Environment.GetCommandLineArgs();
                if (Array.IndexOf(cli, "-reviewTeamVitals") >= 0)
                {
                    yield return ReviewTeamVitals(PressE);
                    yield break;
                }
                int pace = Array.IndexOf(cli, "-reviewPacing");
                if (pace >= 0)
                {
                    if (pace + 1 >= cli.Length || !int.TryParse(cli[pace + 1], out int pacedFloor))
                        throw new ArgumentException("Expected pacing floor");
                    yield return ReviewPacing(pacedFloor, keyboard);
                    yield break;
                }
                int hud = Array.IndexOf(cli, "-reviewHud");
                if (hud >= 0)
                {
                    if (hud + 2 >= cli.Length || !int.TryParse(cli[hud + 1], out int hudFloor))
                        throw new ArgumentException("Expected HUD floor and language");
                    yield return ReviewHud(hudFloor, cli[hud + 2], keyboard, PressE);
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-audibleAudit") >= 0)
                {
                    string[] args = Environment.GetCommandLineArgs();
                    int request = Array.IndexOf(args, "-auditDepartment");
                    if (request < 0) yield return ReviewCounterMix(PressE);
                    else
                    {
                        if (request + 1 >= args.Length || !int.TryParse(args[request + 1], out int floor))
                            throw new ArgumentException("Expected department number");
                        yield return ReviewDepartment(floor);
                    }
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewOutage") >= 0)
                {
                    yield return InspectOutage(PressE);
                    yield break;
                }
                yield return ReloadEntry(legacy: true);

                var hall = Require(GameObject.Find("Floor1_GroundHallAndTechStairs"), "Lobby").transform;
                var call = Require(hall.GetComponentInChildren<LobbyLiftCall>(), "Lower lift");
                var station = Require(hall.Find("lift_call_station"), "Lower lift station");
                var key = Require(Array.Find(station.GetComponentsInChildren<Transform>(true), t => t.name == "Cylinder"), "UP cap");
                var rest = key.position;
                EntryCheck(!call.FaultVisible, "the lift reveals its fault before a call");
                var feet = new Vector3(key.position.x - 2.7f, PlayerFPSController.LobbyRespawn.y, key.position.z);
                AimPlayerAt(PlayerFPSController.Instance, feet, key.position);
                yield return null;
                yield return null;
                CheckEntryCard(Arrival.Lobby, false);
                var state = GameStateManager.Instance;
                int replies = 0;
                void Count(string text, float duration) { if (text.Contains("Пешком так пешком")) replies++; }
                state.OnBannerRequested += Count;
                try
                {
                    yield return PressE(call);
                    CheckEntryCard(call.FaultVisible ? Arrival.FindStairs : Arrival.Lobby, true);
                    EntryCheck(key.position.x > rest.x + .001f, "UP cap did not depress");
                    double faultDeadline = Time.realtimeSinceStartupAsDouble + 5;
                    while (!call.FaultVisible && Time.realtimeSinceStartupAsDouble < faultDeadline) yield return null;
                    yield return null;
                    EntryCheck(call.FaultVisible, "no fault after a real call");
                    CheckEntryLeds(true);
                    yield return CaptureFrame("f1_call.png", GameScreen.Playing,
                        checkFraming: () => CheckEntryCard(Arrival.FindStairs, true));
                    double deadline = Time.realtimeSinceStartupAsDouble + 5;
                    while (Vector3.Distance(rest, key.position) >= .001f && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    yield return new WaitForSecondsRealtime(1.3f);
                    EntryCheck(string.IsNullOrEmpty(call.GetPromptText()), "retry stole focus from the stairs");
                    AimPlayerAt(PlayerFPSController.Instance, feet, feet + Vector3.left * 10f);
                    yield return null;
                    yield return null;
                    EntryCheck(call.GetPromptText().Contains("ещё") && Vector3.Distance(rest, key.position) < .001f,
                        "button or retry prompt did not reset");
                    var leaf = Require(hall.Find("LiftLeaf"), "Lower lift door");
                    AimPlayerAt(PlayerFPSController.Instance, new Vector3(leaf.position.x - 2.9f, feet.y, leaf.position.z), leaf.position);
                    yield return null;
                    yield return null;
                    yield return PressE(call);
                    EntryCheck(replies == 1 && string.IsNullOrEmpty(call.GetPromptText()) &&
                        state.Cash == 0 && !state.ElevatorRepaired && !state.HasElevatorKeycard &&
                        !state.IsFloor2Unlocked && state.Onboarding == OnboardingStep.TalkToVeronika,
                        "retry missing, duplicate reply, reward or bypass");
                }
                finally { state.OnBannerRequested -= Count; }
                _report.entryChecks.Add("button and door share one refusal");
                yield return ReloadEntry();
                var restoredCall = Require(FindFirstObjectByType<LobbyLiftCall>(), "Reloaded lift");
                EntryCheck(restoredCall.FaultVisible && !string.IsNullOrEmpty(restoredCall.GetPromptText()),
                    "transient lift animation replayed after load");

                foreach (var locale in AuditLocales)
                {
                    LocalizationDB.SetLanguage(locale.lang);
                    yield return null;
                    yield return CaptureFrame("f1_status" + locale.suffix + ".png", GameScreen.Playing, locale.lang,
                        checkFraming: () => CheckEntryCard(Arrival.FindStairs, true));
                }
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                _report.entryChecks.Add("lift status RU EN ZH");
                var atDesk = new Vector3(0f, .05f, 12f);
                foreach (var (tried, prepaid) in new[] { (true, false), (false, true), (false, false) })
                {
                    if (!tried)
                    {
                        int old = SceneManager.GetActiveScene().handle;
                        GameStateManager.Instance.StartNewShift(true);
                        yield return WaitForEntryScene(old);
                        CheckEntryCard(Arrival.Lobby, false);
                        CheckEntryLeds(false);
                    }
                    AimPlayerAt(PlayerFPSController.Instance, new Vector3(-4.1f, -1.85f, 4.25f), new Vector3(-4.1f, .8f, 1f));
                    yield return null;
                    yield return null;
                    CheckEntryCard(Arrival.Climb, tried);
                    if (tried) yield return ReloadEntry();

                    var booth = Require(VeronikaBoothController.Instance, "Reception");
                    double spawnDeadline = Time.realtimeSinceStartupAsDouble + 5;
                    while (!BugFrogManager.Instance.HasDeskFrog && Time.realtimeSinceStartupAsDouble < spawnDeadline)
                        yield return null;
                    var frog = Require(BugFrogManager.Instance.DeskFrog, "Live counter frog");
                    var face = booth.transform.position + Vector3.up * 1.65f;
                    AimPlayerAt(PlayerFPSController.Instance, atDesk, face);
                    yield return null;
                    yield return null;
                    CheckEntryCard(Arrival.Reception, tried);
                    bool dutyCall = tried && Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewDutyCall") >= 0;
                    if (dutyCall)
                    {
                        var phone = Require(GameObject.Find("Bug_Tracker_Terminal"), "Duty tracker").GetComponent<InteractableStation>();
                        var center = phone.GetComponent<Collider>().bounds.center;
                        var player = PlayerFPSController.Instance;
                        int balance = GameStateManager.Instance.Cash;
                        int startingQuota = BugFrogManager.Instance.UncaughtOnFloor;
                        for (int ring = 1; ring <= 2; ring++)
                        {
                            AimPlayerAt(player, new Vector3(center.x, .05f, center.z - 1.5f), center);
                            string cue = ring == 1 ? "дежурного" : "старшего";
                            double ready = Time.realtimeSinceStartupAsDouble + 7;
                            while (!player.CurrentPromptText.Contains(cue) && Time.realtimeSinceStartupAsDouble < ready)
                                yield return null;
                            EntryCheck(player.CurrentPromptText.Contains(cue), "missing duty phone cue: " + player.CurrentPromptText);
                            yield return PressE(phone);
                            string reply = ring == 1 ? "Ква." : "КВА-КВА!";
                            yield return CaptureFrame("f1_duty_" + ring + ".png", GameScreen.Playing,
                                checkFraming: () => EntryCheck(player.CurrentPromptText.Contains(reply), "operator did not answer"));
                            if (ring != 2) continue;
                            AimPlayerAt(player, atDesk, frog.GetComponent<Collider>().bounds.center);
                            double end = Time.realtimeSinceStartupAsDouble + 5;
                            int jumps = 0;
                            bool high = false;
                            while (jumps < 2 && Time.realtimeSinceStartupAsDouble < end)
                            {
                                yield return null;
                                bool up = frog.InFlight && frog.transform.position.y > frog.SaveLanding.y + .05f;
                                if (up && !high)
                                {
                                    jumps++;
                                    yield return CaptureFrame("f1_duty_hop_" + jumps + ".png", GameScreen.Playing,
                                        checkFraming: () => EntryCheck(frog.InFlight, "operator landed before capture"));
                                }
                                high = up;
                            }
                            EntryCheck(jumps == 2, "supervisor must hop twice");
                        }
                        EntryCheck(!GameStateManager.Instance.MetVeronika && GameStateManager.Instance.Cash == balance &&
                            GameStateManager.Instance.PocketFrogCount == 0 && BugFrogManager.Instance.UncaughtOnFloor == startingQuota &&
                            BugFrogManager.Instance.DeskFrog == frog, "phone changed greeting, wallet or frog quota");
                        AimPlayerAt(player, atDesk, face);
                        yield return null;
                        yield return null;
                        _report.entryChecks.Add("Duty phone: two calls, same operator, two hops, zero payment");
                    }
                    if (!tried)
                    {
                        AimPlayerAt(PlayerFPSController.Instance, atDesk, frog.GetComponent<Collider>().bounds.center);
                        yield return null;
                        yield return null;
                        yield return CaptureFrame(prepaid ? "f1_prepaid_frog.png" : "f1_early_frog.png", GameScreen.Playing);
                        yield return PressE(frog);
                        EntryCheck(!BugFrogManager.Instance.HasDeskFrog && GameStateManager.Instance.PocketFrogPayout == 1 &&
                            !GameStateManager.Instance.MetVeronika, "early E did not catch one frog before HR");
                        AimPlayerAt(PlayerFPSController.Instance, atDesk, face);
                        yield return null;
                        yield return null;
                        yield return ReloadEntry(legacy: true);
                        booth = Require(VeronikaBoothController.Instance, "Legacy reception");
                        if (prepaid)
                        {
                            var terminal = Require(GameObject.Find("Bug_Tracker_Terminal"), "Bug tracker").GetComponent<InteractableStation>();
                            var counter = terminal.GetComponent<Collider>().bounds.center;
                            AimPlayerAt(PlayerFPSController.Instance, new Vector3(counter.x, .05f, counter.z - 1.5f), counter);
                            yield return null;
                            yield return null;
                            yield return PressE(terminal);
                            var paid = GameStateManager.Instance;
                            EntryCheck(!paid.MetVeronika && paid.Cash == 1 && paid.TotalEarned == 1 &&
                                paid.PocketFrogCount == 0 && paid.Onboarding == OnboardingStep.BuyNet,
                                "early tracker failed to settle one frog");
                            yield return ReloadEntry();
                            AimPlayerAt(PlayerFPSController.Instance, atDesk, face);
                            yield return null;
                            yield return null;
                            booth = Require(VeronikaBoothController.Instance, "Prepaid reception");
                            yield return PressE(booth);
                            yield return PressE(booth);
                            AimPlayerAt(PlayerFPSController.Instance, new Vector3(0f, .05f, 9f), Vector3.back);
                            yield return null;
                            yield return null;
                            EntryCheck(booth.ExplainingLift && !ReferenceEquals(PlayerFPSController.Instance.CurrentInteractable, booth),
                                "expected to leave during the briefing");
                            yield return CaptureFrame("f1_leave_briefing.png", GameScreen.Playing);
                            yield return ReloadEntry();
                            paid = GameStateManager.Instance;
                            booth = Require(VeronikaBoothController.Instance, "Interrupted reception");
                            EntryCheck(!booth.ExplainingLift && !paid.NeedsTrackerVisit && !BugFrogManager.Instance.HasDeskFrog &&
                                paid.WestUnlocked && paid.HasWeapon(WeaponType.CaptureNet) &&
                                paid.GetCurrentObjectiveText().Contains("Wi-Fi") && paid.Cash == 1 && paid.TotalEarned == 1,
                                "Continue lost the starter net or repeated the catch");
                            yield return CaptureFrame("f1_prepaid_continue.png", GameScreen.Playing);
                            // Old slots at the shop step must still support the paid net and a single grant.
                            WeaponSystem.Instance.Equip(WeaponType.Belt);
                            paid.OwnedWeaponsMask &= ~(1 << (int)WeaponType.CaptureNet);
                            paid.Onboarding = OnboardingStep.BuyNet;
                            yield return ReloadEntry();
                            paid = GameStateManager.Instance;
                            EntryCheck(!paid.WestUnlocked && !paid.HasWeapon(WeaponType.CaptureNet) &&
                                paid.GetCurrentObjectiveText().Contains("магазин") && paid.Cash == 1 && paid.TotalEarned == 1,
                                "legacy shop slot was auto-upgraded or lost its grant");
                            for (int visit = 0; visit < 2; visit++)
                            {
                                AimPlayerAt(PlayerFPSController.Instance, atDesk, face);
                                yield return null;
                                yield return null;
                                yield return PressE(VeronikaBoothController.Instance);
                                paid = GameStateManager.Instance;
                                int grant = EconomyProgressionConfig.MicroGrantFloor1Amount;
                                EntryCheck(paid.CurrentScreen == GameScreen.Shop && paid.CurrentShopGrant == (visit == 0 ? grant : 0) &&
                                    paid.Cash == 1 + grant && paid.TotalEarned == 1 && paid.PocketFrogCount == 0 &&
                                    paid.SuggestedShopItem == 0, "missing or repeated grant, visit " + visit);
                                if (visit == 0) yield return CaptureFrame("f1_prepaid_grant.png", GameScreen.Shop);
                                paid.SetScreen(GameScreen.Playing);
                                yield return null;
                                if (visit == 0) yield return ReloadEntry();
                            }
                            _report.entryChecks.Add("early tracker, skip, walk away, Continue mid-briefing, one dollar and one grant across two visits");
                            yield return AuditOfficeLesson(keyboard, PressE);
                            continue;
                        }
                    }
                    var g = GameStateManager.Instance;
                    EntryCheck(booth.GetPromptText().Contains("Поговорить"), "first visit advertised a shop");
                    yield return PressE(booth);
                    EntryCheck(g.HasWeapon(WeaponType.CaptureNet) && WeaponSystem.Instance.EquippedWeapon == WeaponType.CaptureNet &&
                        !g.TryBuyWeapon(0) && !g.IssueStarterNet(), "starter net missing, unequipped or issued twice");
                    var step = OnboardingStep.ActivateBait;
                    EntryCheck(g.Onboarding == step && g.BaitStock >= 1 && g.PocketFrogPayout == (tried ? 0 : 1) &&
                        g.Cash == 0 && g.TotalEarned == 0 && g.WestUnlocked && !g.EastUnlocked, "incorrect first-meeting progression");
                    var ui = GameUIManager.Instance;
                    string briefing = g.GetCurrentObjectiveText();
                    if (dutyCall)
                    {
                        string speaking = ui.VisibleBanner;
                        GameObject.Find("Bug_Tracker_Terminal").GetComponent<InteractableStation>().Interact(null);
                        EntryCheck(speaking == ui.VisibleBanner && booth.ExplainingLift, "empty tracker interrupted Veronika");
                    }
                    EntryCheck(briefing.Contains("Wi-Fi") && (ui.VisibleBanner ?? "").Contains(
                        tried ? "Лифт даже" : "Как наверх"), "wrong first line or objective for route");
                    yield return CaptureFrame(tried ? "f1_hr_call.png" : "f1_hr_walk.png", GameScreen.Playing,
                        checkFraming: () => CheckEntryCard(Arrival.Finished, tried));
                    var lines = new HashSet<string>();
                    for (int i = 0; i < 4; i++)
                    {
                        string text = ui.VisibleBanner;
                        EntryCheck(!string.IsNullOrEmpty(text) && lines.Add(text) && booth.GetPromptText().Contains("Дальше") &&
                            booth.ExplainingLift && g.GetCurrentObjectiveText() == briefing,
                            "unexpected dialogue state at line " + i);
                        if (i == 3)
                        {
                            EntryCheck(text.Contains("сачок") && text.Contains("Wi-Fi"), "wrong first hire directions");
                            yield return CaptureFrame(tried ? "f1_hr_counter.png" : "f1_hr_deposit.png",
                                GameScreen.Playing, checkFraming: () => CheckEntryCard(Arrival.Finished, tried));
                        }
                        yield return PressE(booth);
                    }
                    CheckEntryCard(Arrival.Finished, tried);
                    string objective = g.GetCurrentObjectiveText();
                    yield return CaptureFrame(tried ? "f1_hr_catch_ready.png" : "f1_hr_tracker_ready.png",
                        GameScreen.Playing, checkFraming: () => CheckEntryCard(Arrival.Finished, tried));
                    EntryCheck(!booth.ExplainingLift && objective != briefing && string.IsNullOrEmpty(booth.GetPromptText()) &&
                        objective.Contains("Wi-Fi") && !g.NeedsTrackerVisit, "shop obscured the next task");
                    yield return PressE(booth);
                    EntryCheck(g.CurrentScreen == GameScreen.Playing, "last reply double-tap opened the shop");
                    yield return ReloadEntry(legacy: !tried);
                    EntryCheck(!VeronikaBoothController.Instance.ExplainingLift &&
                        GameStateManager.Instance.GetCurrentObjectiveText() == objective, "briefing replayed on Continue");
                    yield return PressE(VeronikaBoothController.Instance);
                    EntryCheck(GameStateManager.Instance.CurrentScreen == GameScreen.Shop,
                        "repeat visit did not open shop after Continue");
                    _report.entryChecks.Add(tried ? "called lift, first meeting, Continue" : "stairs first, early frog, Continue");
                }
                // Continue the early catch fixture. One frog must be worth one dollar
                // on either side of the price boundary, independent of style or bonuses.
                var shift = GameStateManager.Instance;
                shift.SetScreen(GameScreen.Playing);
                yield return null;
                EntryCheck(!shift.NeedsTrackerVisit && shift.DepositPocketFrogs() == 1, "wrong initial deposit");
                shift.Cash = 200;
                EntryCheck(shift.SuggestedShopItem != 0 && shift.HasWeapon(WeaponType.CaptureNet) &&
                    !shift.TryBuyWeapon(0) && shift.Cash == 200, "starter net charged a second time");
                shift.TotalCodersSoldToHr = 1;
                shift.AddPocketFrog();
                EntryCheck(!shift.NeedsTrackerVisit && shift.SuggestedShopItem == 2, "optional frog obscured iron");
                shift.SetScreen(GameScreen.Shop);
                yield return null;
                EntryCheck(ActivePage("ExhibitTitle").GetComponent<Text>().text ==
                    LocalizationDB.Tr(GameStateManager.WeaponCatalog[2].TitleRu).ToUpperInvariant(), "shop did not select iron");
                shift.SetScreen(GameScreen.Playing);
                yield return null;
                EntryCheck(shift.TryBuyWeapon(2), "could not buy iron");
                shift.Cash = shift.CurrentKeycardPrice - 2;
                EntryCheck(!shift.NeedsTrackerVisit, "detour for insufficient change");
                shift.Cash++;
                EntryCheck(shift.NeedsTrackerVisit, "last dollar not offered");
                shift.Cash++;
                EntryCheck(!shift.NeedsTrackerVisit && shift.SuggestedShopItem == GameStateManager.WeaponCatalog.Length,
                    "optional catch obscured pass");
                shift.SetScreen(GameScreen.Shop);
                yield return null;
                EntryCheck(ActivePage("ExhibitTitle").GetComponent<Text>().text ==
                    LocalizationDB.Tr(GameStateManager.ElevatorKeycardDef.TitleRu).ToUpperInvariant(), "shop did not select pass");
                shift.SetScreen(GameScreen.Playing);
                yield return null;
                EntryCheck(shift.TryBuyKeycard() && shift.NorthUnlocked, "north access failed");
                _report.entryChecks.Add("one-dollar tracker boundary, net, iron, pass and actual shop selection");

                var patient = PlayerFPSController.Instance;
                float speed = patient.WalkSpeed;
                UrgentDailyAuraRing.Spawn(patient.transform.position);
                yield return null;
                yield return null;
                EntryCheck(UrgentDailyAuraRing.IsSlowingPlayer && patient.WalkSpeed < speed, "missed slow fixture");
                shift.Cash = 500;
                int gear = shift.OwnedWeaponsMask;
                patient.TakeDamage(patient.MaxHealth * 2f, Vector3.zero);
                yield return null;
                EntryCheck(shift.CurrentScreen == GameScreen.Knockout && shift.Cash + shift.LastKnockoutFine == 500 &&
                    !UrgentDailyAuraRing.IsSlowingPlayer && Mathf.Approximately(patient.WalkSpeed, speed),
                    "knockout kept a daily or lost the fine");
                int remaining = shift.Cash;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                EntryCheck(shift.CurrentScreen == GameScreen.Playing && patient.Health == patient.MaxHealth &&
                    Vector3.Distance(patient.transform.position, PlayerFPSController.ReceptionRecovery) < .35f &&
                    shift.NorthUnlocked && shift.Cash == remaining && gear == shift.OwnedWeaponsMask &&
                    shift.PocketFrogPayout == 1 && !shift.NeedsTrackerVisit, "unsafe return or repeated fee");
                _report.entryChecks.Add("HR recovery with Space, no residual slow, preserved inventory and access");
                _report.saveLoadRoundtripVerified = true;
            }
            finally
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.settings.backgroundBehavior = background;
            }
#else
            throw new InvalidOperationException("F1 input audit requires the Input System");
#endif
        }

        private readonly bool _onlyAct =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewF1Act") >= 0;

        private IEnumerator RunVerdictReplay()
        {
            EntryCheck(GameProfile.IsCampaignAudit && _onlyAct && !_onlyEntry && !_onlyNonCombatPages,
                "refusing to alter a normal profile or mix audit modes");
            _report.auditModeNote = "F1 only: staged encounter states, real dossier buttons, live rewards, isolated save/load.";
            string file = Path.Combine(GameProfile.DataPath, "htvc_floor1_save.json");
            string TextAt(string name) => ActivePage(name).GetComponent<Text>().text;
            string QuoteAt(string button) => ActivePage(button).transform.Find("VerdictAmount").GetComponent<Text>().text;
            yield return null;
            foreach (bool escape in new[] { false, true })
            {
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                yield return null;
                var g = GameStateManager.Instance;
                int previous = g.HasStartedShift ? g.gameObject.scene.handle : -1;
                g.StartNewShift(true);
                yield return WaitForEntryScene(previous);
                g = GameStateManager.Instance;
                var boss = Require(ElevatorBossController.Instance, "F1 boss");
                g.HasElevatorKeycard = true;
                g.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
                g.SetScreen(GameScreen.SolderingMinigame);
                yield return null;
                var back = Require(FindUniqueActiveButton("BtnSolderBack"), "panel back");
                back.onClick.Invoke();
                EntryCheck(!g.ElevatorRepaired && g.CurrentScreen == GameScreen.Playing, "cancel before soldering");
                g.SetScreen(GameScreen.SolderingMinigame);
                yield return null;
                for (int i = 0; i < 4; i++)
                {
                    var pin = Require(FindUniqueActiveButton("Wire_" + i), "contact");
                    var label = Require(pin.GetComponentInChildren<Text>(), "contact label");
                    pin.onClick.Invoke();
                    float deadline = Time.realtimeSinceStartup + 3f;
                    while (label.text != "OK" && Time.realtimeSinceStartup < deadline) yield return null;
                    EntryCheck(label.text == "OK", "pin not soldered: " + i);
                }
                EntryCheck(!g.ElevatorRepaired, "missed the final green contact interval");
                back.onClick.Invoke();
                EntryCheck(g.CurrentScreen == GameScreen.SolderingMinigame, "back discarded completed panel");
                yield return WaitSeconds(.55f);
                EntryCheck(g.ElevatorRepaired && boss.IsActive, "panel did not start the encounter");
                var encounter = boss.CaptureState();
                encounter.State = escape ? ElevatorBossState.Combat : ElevatorBossState.Defeated;
                if (escape)
                {
                    encounter.Hp = encounter.MaxHp * .50f + 1f;
                    boss.RestoreState(encounter);
                    boss.TriggerCleverElevatorEscape();
                    EntryCheck(!boss.CabinEscapeWindowOpen && !g.BossEscapedPursuit, "escaped before window");
                    boss.NotifyEnteredWaterPuddle(false);
                    var shorted = JsonUtility.FromJson<ElevatorBossController.SavedEncounter>(
                        JsonUtility.ToJson(boss.CaptureState()));
                    EntryCheck(Mathf.Abs(shorted.Remaining - 4.2f) < .01f && shorted.ShieldHp == 0f &&
                        shorted.RelayRemaining > shorted.Remaining + 3f, "short changed stun duration or lost relay");
                    shorted.Remaining = .08f;
                    shorted.RelayRemaining = 3.8f;
                    boss.RestoreState(shorted);
                    yield return WaitSeconds(.28f);
                    EntryCheck(boss.State == ElevatorBossState.Combat && boss.CabinEscapeWindowOpen,
                        "recovery should not immediately lock the cabin");
                    g.SetScreen(GameScreen.Pause);
                    float held = boss.TimedAccess;
                    yield return WaitSeconds(.22f);
                    EntryCheck(!boss.ShowCabinEscapeCue && Mathf.Abs(boss.TimedAccess - held) < .001f,
                        "paused relay leaked time or HUD");
                    g.SetScreen(GameScreen.Playing);
                    var closing = boss.CaptureState();
                    closing.RelayRemaining = .05f;
                    boss.RestoreState(closing);
                    yield return WaitSeconds(.18f);
                    EntryCheck(!boss.CabinEscapeWindowOpen, "relay did not reset");
                    encounter.State = ElevatorBossState.StunnedWallCrash;
                    boss.RestoreState(encounter);
                    EntryCheck(boss.CabinEscapeWindowOpen, "missing crash window");
                    encounter.State = ElevatorBossState.Combat;
                }
                encounter.Hp = escape ? encounter.MaxHp * .50f : 0f;
                boss.RestoreState(encounter);
                EntryCheck(boss.CabinEscapeWindowOpen == escape,
                    $"critical escape threshold: {boss.State} {boss.Hp:R}/{boss.MaxHp:R}");
                g.RegisterFinish(DamageKind.Bullet, true);
                g.RegisterFinish(DamageKind.Bullet, true);
                g.TechDebt = escape ? 100f : 12f;
                g.SecurityLevel = 60f;
                if (!escape)
                {
                    EntryCheck(g.AcceptContract(2), "could not start nested payout fixture");
                    g.AddCash(175);
                    g.BossDefeated = true;
                }
                int balance = g.Cash, total = g.TotalEarned;
                boss.TriggerCleverElevatorEscape();
                EntryCheck(g.CurrentScreen == GameScreen.EscapeDossier && g.BossEscapedPursuit == escape &&
                    g.BossDefeated != escape && g.Cash == balance && !g.VerdictPayout.HasValue,
                    "opening the act changed the balance or lost the outcome");
                string id = escape ? "escape" : "defeat";
                string outcome = escape ? "Двери закрыты. Агент остался в шахте." : "Агент остановлен у северного лифта.";
                int extra = escape ? 0 : 500;
                int a = g.ComputeActivePayout(1500, false) + extra;
                int b = g.ComputeActivePayout(900, false) + extra;
                int paid = escape ? b : a;
                EntryCheck(escape ? b < 900 : a > 2000, "missing style or outage fixture");
                GameSaveSystem.ClearSave();
                previous = g.gameObject.scene.handle;
                EntryCheck(GameSaveSystem.SaveNow() && GameSaveSystem.LoadNow(), "pending save rejected");
                yield return WaitForEntryScene(previous, GameScreen.EscapeDossier);
                g = GameStateManager.Instance;
                EntryCheck(g.Verdict == AgentVerdict.Pending && !g.VerdictPayout.HasValue && g.Cash == balance &&
                    g.TotalEarned == total && g.BossEscapedPursuit == escape && g.BossDefeated != escape &&
                    (!escape || g.IsFloor2Unlocked), "pending act paid early or lost the outcome");
                string pendingReceipt = File.ReadAllText(file);
                var labels = new Dictionary<string, string>();
                foreach (var locale in AuditLocales)
                {
                    LocalizationDB.SetLanguage(locale.lang);
                    yield return null;
                    yield return CaptureNonCombatPage(GameScreen.EscapeDossier, "act_" + id, locale.lang,
                        "DossierLead", LocalizationDB.Tr(outcome), labels, "DossierPage_0");
                    EntryCheck(QuoteAt("DossierOpt1") == "+$" + a && QuoteAt("DossierOpt2") == "+$" + b,
                        id + " wrong live quotes in " + locale.lang);
                }
                var choice = escape ? AgentVerdict.Released : AgentVerdict.Contained;
                var gains = new List<int>();
                int expectedBonus = escape ? 0 : Mathf.RoundToInt(g.ComputeActivePayout(GameStateManager.Contracts[2].BaseReward)
                    * g.GetActivePassiveStats().ContractPayoutMultiplier);
                int bonus = 0, contracts = 0;
                g.OnCashEarned += (amount, _) => gains.Add(amount);
                g.OnContractPaid += (index, amount) => { if (index == 2) { contracts++; bonus = amount; } };
                Require(FindUniqueActiveButton(escape ? "DossierOpt2" : "DossierOpt1"), "verdict").onClick.Invoke();
                EntryCheck(g.CurrentScreen == GameScreen.Victory && g.Verdict == choice && g.VerdictPayout == paid &&
                    gains.Count == (escape ? 1 : 2) && gains[0] == paid && bonus == expectedBonus &&
                    (escape ? g.SecurityLevel == 0f && contracts == 0 : contracts == 1 && bonus > 0 && gains[1] == bonus) &&
                    g.Cash == balance + paid + bonus && g.TotalEarned == total + paid + bonus, id + " incorrect cash events");

                string decision = escape ? "АГЕНТ ОТПУЩЕН В СЕТЬ" : "АГЕНТ ИЗОЛИРОВАН";
                foreach (var locale in AuditLocales)
                {
                    LocalizationDB.SetLanguage(locale.lang);
                    yield return WaitSeconds(.35f);
                    CheckComicFrame("EndingPosterArt", escape ? "shift_escape" : "shift_win");
                    EntryCheck(TextAt("PosterCaptionSub") == LocalizationDB.Tr(outcome) &&
                        TextAt("VictorySub") == LocalizationDB.Tr(decision) + "  +$" + paid, id + " wrong receipt");
                    yield return CaptureFrame("f1_receipt_" + id + locale.suffix + ".png", GameScreen.Victory,
                        locale.lang, ActivePage("VictorySub"));
                }
                // Exercise both real buttons. Leaving a restored receipt must not
                // rotate the only copy of the pre-signature checkpoint away.
                EntryCheck(g.ReportNeedsSave && !File.Exists(file + ".bak"), id + " display saved the act early");
                for (int visit = 0; visit < 2; visit++)
                {
                    previous = g.gameObject.scene.handle;
                    Require(FindUniqueActiveButton("Btn_VictoryMainMenu"), "receipt menu").onClick.Invoke();
                    EntryCheck(g.CurrentScreen == GameScreen.MainMenu && !g.ReportNeedsSave &&
                        File.ReadAllText(file + ".bak") == pendingReceipt, id + " menu lost the prior checkpoint");
                    Require(FindUniqueActiveButton("Btn_Continue"), "continue receipt").onClick.Invoke();
                    yield return WaitForEntryScene(previous, GameScreen.Victory);
                    g = GameStateManager.Instance;
                    EntryCheck(!g.ReportNeedsSave && g.Verdict == choice && g.VerdictPayout == paid &&
                        g.Cash == balance + paid + bonus && g.TotalEarned == total + paid + bonus &&
                        TextAt("VictorySub") == LocalizationDB.Tr(decision) + "  +$" + paid,
                        id + " menu lost or duplicated the payout");
                }
                // A receipt must not be re-priced at the restored multiplier, even after a language change.
                g.TechDebt = escape ? 12f : 100f;
                EntryCheck(g.ComputeActivePayout(escape ? 900 : 1500, false) + extra != paid, "fixture did not change payout");
                foreach (bool legacy in new[] { false, true })
                {
                    GameSaveSystem.ClearSave();
                    EntryCheck(GameSaveSystem.SaveNow() && !File.Exists(file + ".bak"), "save or backup isolation failed");
                    var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file));
                    EntryCheck((int?)json["VerdictPayout"] == paid, "receipt not persisted");
                    if (legacy)
                    {
                        EntryCheck((int?)json["Version"] == 5 && json.Remove("VerdictPayout"), "invalid legacy v5 act");
                        File.WriteAllText(file, json.ToString());
                    }
                    previous = g.gameObject.scene.handle;
                    EntryCheck(GameSaveSystem.LoadNow(), "verdict save rejected");
                    yield return WaitForEntryScene(previous, GameScreen.Victory);
                    g = GameStateManager.Instance;
                    g.ApplyBossVerdict(escape ? AgentVerdict.Contained : AgentVerdict.Released);
                    EntryCheck(g.Verdict == choice && g.BossEscapedPursuit == escape && g.BossDefeated != escape &&
                        g.Cash == balance + paid + bonus && g.TotalEarned == total + paid + bonus &&
                        g.VerdictPayout == (legacy ? (int?)null : paid) &&
                        TextAt("VictorySub") == LocalizationDB.Tr(decision) + (legacy ? "" : "  +$" + paid),
                        id + " receipt recalculated or paid twice, legacy=" + legacy);
                }
                _report.entryChecks.Add($"{id}: {choice} +${paid}, separate contract +${bonus}, RU/EN/ZH, v5 and legacy");
            }
            _report.saveLoadRoundtripVerified = true;
        }

        private IEnumerator CaptureNonCombatPages(GameStateManager gsm)
        {
            (string section, string heading, string titleKey)[] pages =
            {
                ("verdict", "DossierTitle", gsm.BossEscapedPursuit ? "ЭКСТРЕННЫЙ ПРОРЫВ НА 2-Й ЭТАЖ" : "АКТ УТИЛИЗАЦИИ ИИ-АГЕНТА"),
                ("chats", "PageTitle", "Переписка цеха"),
                ("tarot", "PageTitle", "Таро-досье HR"),
                ("codex", "PageTitle", "Картотека"),
                ("glossary", "PageTitle", "Словарь цеха")
            };
            var ruLabels = new Dictionary<string, string>();
            foreach (var locale in AuditLocales)
            {
                LocalizationDB.SetLanguage(locale.lang);
                // Language changes rebuild the canvas and defer destruction of its old panels.
                yield return null;
                gsm.SetScreen(GameScreen.CoopLobby);
                yield return CaptureNonCombatPage(GameScreen.CoopLobby, "coop_lobby", locale.lang,
                    "LobbyTitle", LocalizationDB.T("ЛОББИ СМЕНЫ (ДО 3 ИГРОКОВ)", "SHIFT LOBBY (UP TO 3 PLAYERS)", "联机大厅（最多3人）"), ruLabels);
                if (_finished) yield break;

                gsm.SetScreen(GameScreen.EscapeDossier);
                for (int i = 0; i < pages.Length; i++)
                {
                    var page = pages[i];
                    var tab = FindUniqueActiveButton("DossierTab_" + i);
                    if (tab == null || !tab.IsInteractable()) { Fail("Missing dossier control: " + page.section); yield break; }
                    tab.onClick.Invoke();
                    yield return CaptureNonCombatPage(GameScreen.EscapeDossier, "dossier_" + page.section, locale.lang,
                        page.heading, LocalizationDB.Tr(page.titleKey), ruLabels, "DossierPage_" + i);
                    if (_finished) yield break;
                }

                gsm.SetScreen(GameScreen.Contracts);
                yield return CaptureNonCombatPage(GameScreen.Contracts, "contracts", locale.lang,
                    "ContractsTitle", LocalizationDB.T("ДОСКА КОНТРАКТОВ", "CONTRACT BOARD", "合约公告板"), ruLabels);
                if (_finished) yield break;
            }
            gsm.SetScreen(GameScreen.MainMenu);
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return null;
        }

        private IEnumerator CaptureNonCombatPage(GameScreen screen, string page, string locale, string titleName,
            string title, Dictionary<string, string> ruLabels, string activePage = null)
        {
            yield return WaitSeconds(0.35f);
            Canvas.ForceUpdateCanvases();
            string id = page + "_" + locale;
            var panel = GameObject.Find("Screen_" + screen);
            var heading = panel != null ? Array.Find(panel.GetComponentsInChildren<Text>(), t => t.name == titleName) : null;
            var state = GameStateManager.Instance;
            if (!panel || !heading || heading.text != title || LocalizationDB.CurrentLanguage != locale ||
                !state || state.CurrentScreen != screen ||
                (activePage != null && (!heading.transform.parent || heading.transform.parent.name != activePage)))
            {
                Fail(id + ": expected active page and localized heading " + title);
                yield break;
            }
            int errorsBefore = _report.errors.Count;
            CheckPageText(panel.transform, page, locale, ruLabels);
            // Write evidence even for a rejected layout; never mark that page as verified.
            Action checkLobby = null;
            if (screen == GameScreen.CoopLobby) checkLobby = () => StandaloneMenuReview.CheckReviewPanel(panel);
            yield return CaptureFrame("exe_" + id + ".png", screen, locale, heading.gameObject, checkLobby);
            if (!_finished && errorsBefore == _report.errors.Count) _report.nonCombatPagesVerified.Add(id);
        }

        private void CheckPageText(Transform panel, string page, string locale, Dictionary<string, string> ruLabels)
        {
            var footprints = new List<(string name, Rect bounds)>();
            var visibleLabels = new HashSet<string>();
            using var uncut = new TextGenerator();
            foreach (var label in panel.GetComponentsInChildren<Text>())
            {
                if (!label.isActiveAndEnabled) continue;
                string path = label.name;
                if (label.transform != panel)
                    for (var node = label.transform.parent; node != null && node != panel; node = node.parent)
                        path = node.name + "/" + path;
                string key = page + "/" + path;
                string context = locale + "/" + key;
                visibleLabels.Add(key);
                if (locale == LocalizationDB.LangRu) ruLabels[key] = label.text;
                else if (!ruLabels.ContainsKey(key) && !IsLiveRoomLabel(key))
                    _report.errors.Add(context + ": unexpected locale-specific label");
                else if (ruLabels.TryGetValue(key, out string ru) && !string.IsNullOrWhiteSpace(ru))
                {
                    if (LocalizationDB.TryGetCurrentTranslation(ru, out var translation))
                    {
                        if (label.text != translation) _report.errors.Add(context + ": expected " + translation + ", got " + label.text);
                    }
                    // Player/host names and formatted network status include live data, not just a catalog key.
                    else if (HasCyrillic(ru) && label.name != "PlayerName" && label.name != "HostLbl" && label.name != "LobbyStatusLine")
                        _report.errors.Add(context + ": missing translation key: " + ru);
                    if (label.name == "PlayerName" && ru.EndsWith(" (Вы)", StringComparison.Ordinal) &&
                        !label.text.EndsWith(locale == LocalizationDB.LangZh ? " (你)" : " (You)", StringComparison.Ordinal))
                        _report.errors.Add(context + ": missing local player marker");
                    if (string.IsNullOrWhiteSpace(label.text)) _report.errors.Add(context + ": missing localized text");
                }
                if (string.IsNullOrWhiteSpace(label.text)) continue;

                var rt = label.rectTransform;
                var layout = label.cachedTextGenerator;
                var settings = label.GetGenerationSettings(rt.rect.size);
                if (settings.resizeTextForBestFit) settings.fontSize = layout.fontSizeUsedForBestFit;
                settings.resizeTextForBestFit = false;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                uncut.Populate(label.text, settings);
                if (uncut.characterCountVisible > layout.characterCountVisible)
                    _report.errors.Add(context + ": truncated text");

                Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                var vertices = layout.verts;
                for (int i = 0; i + 3 < vertices.Count; i += 4)
                {
                    if ((vertices[i + 2].position - vertices[i].position).sqrMagnitude < 0.01f) continue;
                    for (int j = 0; j < 4; j++)
                    {
                        Vector2 point = vertices[i + j].position / label.pixelsPerUnit;
                        min = Vector2.Min(min, point);
                        max = Vector2.Max(max, point);
                    }
                }
                if (max.x < min.x) { _report.errors.Add(context + ": no rendered glyphs"); continue; }
                // Fonts can legitimately draw the first glyph (e.g. a serif J) left of its pen.
                // Use the font's measured bearing, not a blanket margin that could hide overflow.
                float tolerance = 1f / label.pixelsPerUnit;
                Rect box = rt.rect;
                float leftBearing = 0f;
                if (min.x < box.xMin - tolerance)
                {
                    // Measure through the same generator: GetCharacterInfo can miss a dynamic fallback glyph.
                    settings.pivot = Vector2.up;
                    settings.textAnchor = TextAnchor.UpperLeft;
                    uncut.Populate(label.text.Substring(0, 1), settings);
                    var glyph = uncut.verts;
                    for (int i = 0; i < Mathf.Min(4, glyph.Count); i++)
                        leftBearing = Mathf.Min(leftBearing, glyph[i].position.x / label.pixelsPerUnit);
                }
                if (min.x < box.xMin + leftBearing - tolerance || max.x > box.xMax + tolerance ||
                    min.y < box.yMin - tolerance || max.y > box.yMax + tolerance)
                    _report.errors.Add(context + ": ink outside label (" + min + " .. " + max + " vs " + box + ")");

                // The canvas is ScreenSpaceOverlay. Project all four ink corners (buttons can be tilted).
                Vector2 a = rt.TransformPoint(min), b = rt.TransformPoint(max);
                Vector2 c = rt.TransformPoint(new Vector2(min.x, max.y)), d = rt.TransformPoint(new Vector2(max.x, min.y));
                min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
                max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
                var ink = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                if (min.x < -1f || min.y < -1f || max.x > Screen.width + 1f || max.y > Screen.height + 1f)
                    _report.errors.Add(context + ": offscreen");
                foreach (var prior in footprints)
                    if (ink.Overlaps(prior.bounds)) _report.errors.Add(context + ": overlaps " + prior.name);
                footprints.Add((path, ink));
            }
            if (locale != LocalizationDB.LangRu)
            {
                foreach (var original in ruLabels)
                    if (original.Key.StartsWith(page + "/", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(original.Value)
                        && !IsLiveRoomLabel(original.Key)
                        && !visibleLabels.Contains(original.Key))
                        _report.errors.Add(locale + "/" + original.Key + ": label disappeared");
            }
        }

        private static bool IsLiveRoomLabel(string path) =>
            path.Contains("/LanRoom_") || path.EndsWith("/LanEmptyHint", StringComparison.Ordinal);

        private static bool HasCyrillic(string text)
        {
            foreach (char c in text) if (c >= '\u0400' && c <= '\u04ff') return true;
            return false;
        }

        private IEnumerator CaptureAudioSettings(string file, string language)
        {
            var panel = ActivePage("Page_Audio");
            yield return CaptureFrame(file, GameScreen.Settings, language, panel,
                () => StandaloneMenuReview.CheckReviewPanel(panel));
        }

        private IEnumerator CaptureSolderBoard(string language, string suffix)
        {
            var board = (RectTransform)ActivePage("JunctionBox").transform;
            var scaler = board.GetComponentInParent<Canvas>().rootCanvas.GetComponent<CanvasScaler>();
            var iron = Require(board.Find("SolderingIron")?.GetComponent<RawImage>(), "Soldering iron");
            var art = Require(board.Find("CardSurfaceArt")?.GetComponent<RawImage>(), "Junction box artwork");
            var pins = new Button[4];
            for (int i = 0; i < pins.Length; i++)
                pins[i] = Require(board.Find("Wire_" + i)?.GetComponent<Button>(), "Solder contact " + (i + 1));

            var referenceSize = scaler.referenceResolution;
            var previousTip = iron.rectTransform.anchoredPosition;
            string file = "exe_solder_minigame" + suffix + ".png";
            try
            {
                Canvas.ForceUpdateCanvases();
                scaler.referenceResolution = StandaloneMenuReview.FramedReferenceSize(board, referenceSize);
                // Park the tip one pad width to the left of the leftmost contact. The handle
                // extends up and left, leaving all four numbers and the status line legible.
                var left = (RectTransform)pins[3].transform;
                _reviewIronTip = (Vector2)board.InverseTransformPoint(left.TransformPoint(left.rect.center))
                    - Vector2.right * left.rect.width;
                _reviewIron = iron.rectTransform;
                _reviewIron.anchoredPosition = _reviewIronTip;
                yield return null; // CanvasScaler applies the new type density on the next Update.
                void CheckBoard()
                {
                    if (!iron.texture || !art.texture || iron.canvasRenderer.cull || art.canvasRenderer.cull)
                        throw new InvalidOperationException(file + ": missing visible tool or junction box artwork");
                    var screen = new Rect(0f, 0f, Screen.width, Screen.height);
                    var toolBounds = StandaloneMenuReview.ScreenBounds(iron.rectTransform);
                    CheckContained(screen, StandaloneMenuReview.ScreenBounds(board), "JunctionBox");
                    CheckContained(screen, toolBounds, "SolderingIron");
                    StandaloneMenuReview.CheckVisibleText(board, "Nameplate");
                    StandaloneMenuReview.CheckVisibleText(board, "SolderStatus");
                    foreach (var pin in pins)
                    {
                        StandaloneMenuReview.CheckCenterHit(pin);
                        StandaloneMenuReview.CheckVisibleText(pin.transform, "Label");
                        if (toolBounds.Overlaps(StandaloneMenuReview.ScreenBounds((RectTransform)pin.transform)))
                            throw new InvalidOperationException(file + ": iron covers " + pin.name);
                    }
                }
                yield return CaptureFrame(file, GameScreen.SolderingMinigame, language, board.gameObject, CheckBoard);
            }
            finally
            {
                _reviewIron = null;
                if (iron) iron.rectTransform.anchoredPosition = previousTip;
                if (scaler) scaler.referenceResolution = referenceSize;
            }
            if (!_finished && language == LocalizationDB.LangRu)
            {
                string alias = Path.Combine(_folder, "exe_solder_minigame_ru.png");
                File.Copy(Path.Combine(_folder, file), alias, false);
                _report.screenshots.Add(alias);
            }
        }

        private static void CheckContained(Rect frame, Rect subject, string name)
        {
            if (subject.width <= 0f || subject.height <= 0f || subject.xMin < frame.xMin - 0.5f ||
                subject.yMin < frame.yMin - 0.5f || subject.xMax > frame.xMax + 0.5f || subject.yMax > frame.yMax + 0.5f)
                throw new InvalidOperationException("Clipped capture subject: " + name);
        }

        private IEnumerator CaptureShopAllTabsAndLocales(GameStateManager gsm)
        {
            (string suffix, string marker)[] shopTabs =
            {
                ("", "CatalogItem_0"), ("_upgrades", "UpgradesScrollTray"),
                ("_oc", "ProgLeftCard"), ("_badges", "BuildSummaryCard")
            };

            gsm.SetScreen(GameScreen.Shop);
            yield return WaitSeconds(0.35f);
            foreach (var entry in AuditLocales)
            {
                if (!string.Equals(LocalizationDB.CurrentLanguage, entry.lang, StringComparison.OrdinalIgnoreCase))
                {
                    LocalizationDB.SetLanguage(entry.lang);
                    yield return WaitSeconds(0.35f);
                }
                for (int tab = 0; tab < shopTabs.Length; tab++)
                {
                    var tabBtn = FindUniqueActiveButton("CatalogTab_" + tab);
                    if (tabBtn == null) { Fail("Missing CatalogTab_" + tab + entry.suffix); yield break; }
                    tabBtn.onClick.Invoke();
                    yield return WaitSeconds(0.3f);
                    string stem = "exe_arsenal" + shopTabs[tab].suffix;
                    if (tab >= 2)
                    {
                        bool badges = tab == 3;
                        if (badges) Require(FindUniqueActiveButton("BadgeSubTab_0"), "Badges sub-tab").onClick.Invoke();
                        var tray = ActivePage(badges ? "BadgesScrollTray" : "OverclockScrollTray").GetComponent<ScrollRect>();
                        var summary = ActivePage(shopTabs[tab].marker);
                        yield return CaptureCatalogEnd(stem + entry.suffix + ".png", entry.lang, summary, tray, badges, false);
                        if (_finished) yield break;
                        if (tray.content.rect.height > tray.viewport.rect.height + 1f)
                            yield return CaptureCatalogEnd(stem + "_bottom" + entry.suffix + ".png", entry.lang, summary, tray, badges, true);
                    }
                    else
                        yield return CaptureFrame(stem + entry.suffix + ".png", GameScreen.Shop, entry.lang, ActivePage(shopTabs[tab].marker));
                    if (_finished) yield break;
                }
            }
            var resetShopTab = FindUniqueActiveButton("CatalogTab_0");
            Require(resetShopTab, "Shop reset tab").onClick.Invoke();
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return WaitSeconds(0.2f);
            gsm.SetScreen(GameScreen.Playing);
            yield return null;
        }

        private IEnumerator CaptureCatalogEnd(string file, string language, GameObject summary, ScrollRect tray, bool badges, bool bottom)
        {
            Canvas.ForceUpdateCanvases();
            if (!tray || !tray.content || tray.content.childCount == 0) throw new InvalidOperationException(file + ": empty catalog");
            var item = (RectTransform)tray.content.GetChild(bottom ? tray.content.childCount - 1 : 0);
            tray.StopMovement();
            tray.verticalNormalizedPosition = bottom ? 0f : 1f;
            yield return null;
            void CheckCards()
            {
                var frame = new Rect(0f, 0f, Screen.width, Screen.height);
                var viewport = StandaloneMenuReview.ScreenBounds(tray.viewport);
                CheckContained(frame, StandaloneMenuReview.ScreenBounds((RectTransform)summary.transform), summary.name);
                CheckContained(frame, viewport, tray.name);
                CheckContained(viewport, StandaloneMenuReview.ScreenBounds(item), item.name);
                StandaloneMenuReview.CheckVisibleText(summary.transform, badges ? "SumTitle" : "ProgTitle");
                StandaloneMenuReview.CheckVisibleText(item, badges ? "BName" : "OcName");
                StandaloneMenuReview.CheckVisibleText(item, badges ? "BEff" : "OcDesc");
                StandaloneMenuReview.CheckCenterHit(Require(item.GetComponentInChildren<Button>(), item.name + " action"));
            }
            yield return CaptureFrame(file, GameScreen.Shop, language, summary, CheckCards);
        }

        private IEnumerator CaptureScreenAcrossLocales(string baseFileName, GameScreen screen, float settleSeconds, string marker = null)
        {
            foreach (var entry in AuditLocales)
            {
                if (!string.Equals(LocalizationDB.CurrentLanguage, entry.lang, StringComparison.OrdinalIgnoreCase))
                {
                    LocalizationDB.SetLanguage(entry.lang);
                    yield return WaitSeconds(settleSeconds);
                }
                string file = baseFileName + entry.suffix + ".png";
                yield return CaptureFrame(file, screen, entry.lang, marker != null ? ActivePage(marker) : null);
                if (_finished) yield break;
            }
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return WaitSeconds(0.25f);
        }

        private void CheckMusicAndAmbientPlaying()
        {
            var sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null || !src.isPlaying || src.clip == null) continue;
                string name = src.name ?? "";
                if (name.StartsWith("Music_", StringComparison.OrdinalIgnoreCase) && src.volume > 0f)
                    _report.musicActive = true;
                if (name.StartsWith("Ambient_", StringComparison.OrdinalIgnoreCase))
                    _report.ambientActive = true;
            }
        }

        private IEnumerator VerifySilentOneShots()
        {
            var studio = StudioAudioSystem.Instance;
            var registry = GameAssetRegistry.Instance;
            var clip = registry != null ? registry.GetAudio("SFX/glass_break") : null;
            if (studio == null || clip == null)
            {
                Fail("Missing studio or authored glass_break clip for silent one-shot check");
                yield break;
            }

            var sources = studio.GetComponentsInChildren<AudioSource>(true);
            foreach (var source in sources)
            {
                if (!source.ignoreListenerVolume) continue;
                source.mute = true;
                Fail("Studio source bypasses the muted listener: " + source.name);
                yield break;
            }

            // Use the real 2D/3D routes. Keep the listener muted and the source clocks running.
            studio.PlaySfx("glass_break");
            studio.PlaySfxAtPoint(clip, transform.position);
            var flat = Array.Find(sources, s => s.clip == clip && s.isPlaying && s.spatialBlend == 0f);
            var spatial = Array.Find(sources, s => s.clip == clip && s.isPlaying && s.spatialBlend == 1f);
            if (flat == null || spatial == null)
            {
                Fail("Muted listener did not preserve both authored one-shot playback paths");
                yield break;
            }

            spatial.Stop();
            yield return null;
            if (Require(spatial, "Spatial one-shot source").clip != null)
            {
                Fail("Stopped spatial one-shot retained its clip after the next update");
                yield break;
            }
            double deadline = Time.realtimeSinceStartupAsDouble + Require(clip, "Glass break clip").length + 1f;
            while (Require(flat, "2D one-shot source").clip != null && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (flat.clip != null)
            {
                Fail("Completed 2D one-shot retained its clip");
                yield break;
            }
            _report.silentOneShotCleanupVerified = true;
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
            bool heardThisRide = false;
            double started = Time.realtimeSinceStartupAsDouble;
            double timeout = started + CampaignLiftTransition.ReviewTimeout;
            var cabin = FindFirstObjectByType<CampaignLiftTransition>();
            var radio = cabin.transform.Find("CabinRadio").GetComponent<AudioSource>();
            if (!radio || !radio.clip || radio.clip != GameAssetRegistry.Instance.GetMusicAudio("music_lift_radio") ||
                radio.clip.length < CampaignLiftTransition.TravelSeconds)
            { Fail("Missing or short lift radio recording"); yield break; }
            float played = 0, peak = 0;
            bool midRide = false, fading = false, doors = false;
            while (CampaignLiftTransition.IsActive)
            {
                if (HowToVibeCoder.Soul.InternDroneCompanion.Instance &&
                    HowToVibeCoder.Soul.InternDroneCompanion.Instance.IsActiveInSolo && played > 1)
                { Fail("Follow trolley entered the landing before the passenger exited"); yield break; }
                if (radio.isPlaying)
                {
                    played = Mathf.Max(played, (float)radio.timeSamples / radio.clip.frequency);
                    peak = Mathf.Max(peak, radio.volume);
                    if (played > 19 && radio.volume < peak * .6f) fading = true;
                    if (!midRide && played > 9)
                    {
                        midRide = true;
                        var listeners = Array.FindAll(FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
                            l => l.isActiveAndEnabled);
                        if (listeners.Length != 1 || !listeners[0].transform.IsChildOf(cabin.transform) ||
                            !Array.TrueForAll(FindObjectsByType<AudioSource>(FindObjectsSortMode.None),
                                s => !s.name.StartsWith("Music_", StringComparison.Ordinal) || !s.isPlaying || s.volume == 0))
                        { Fail("Cabin listener or music isolation failed"); yield break; }
                        yield return CaptureFrame($"exe_lift_to_{targetFloor}.png", GameScreen.Playing, LocalizationDB.CurrentLanguage);
                    }
                }
                else if (midRide && !doors && targetFloor == 2 && Time.realtimeSinceStartupAsDouble - started > 21.8)
                {
                    doors = true;
                    yield return CaptureFrame("exe_lift_opening.png", GameScreen.Playing, LocalizationDB.CurrentLanguage);
                }
                if (liftClip != null && !heardThisRide)
                {
                    var sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
                    for (int i = 0; i < sources.Length; i++)
                    {
                        var src = sources[i];
                        if (src != null && src.clip == liftClip && src.isPlaying && src.volume > 0f)
                        {
                            heardThisRide = true;
                            break;
                        }
                    }
                }
                if (Time.realtimeSinceStartupAsDouble >= timeout)
                {
                    _report.liftMotorHeardPerRide.Add(heardThisRide);
                    Fail("Lift transition to Floor " + targetFloor + " timed out");
                    yield break;
                }
                yield return null;
            }
            _report.liftMotorHeardPerRide.Add(heardThisRide);
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - started);
            _report.liftRideSeconds.Add(elapsed);
            _report.liftRadioSeconds.Add(played);
            if (elapsed < CampaignLiftTransition.RideSeconds - .2f || !midRide || !fading ||
                played < CampaignLiftTransition.TravelSeconds - .4f || (radio && radio.isPlaying))
            { Fail($"Incomplete ascent or radio fade on F{targetFloor}: ride {elapsed:F2}s, playback {played:F2}s"); yield break; }
            yield return null;
            if (GameStateManager.Instance == null || GameStateManager.Instance.CurrentFloor != targetFloor)
            {
                Fail("Expected floor " + targetFloor + " after lift transition");
                yield break;
            }
            var arrival = GameStateManager.Instance;
            if (arrival.CodersCaughtThisShift != 1 || arrival.TotalCodersSoldToHr != 0 ||
                arrival.SeatedCodersCount != 0 || !Mathf.Approximately(arrival.CashMultiplier, 1f))
            {
                Fail("Desk history, HR count or floor bonus carried incorrectly to F" + targetFloor);
            }
        }

        private static IEnumerator WaitForAudioClip(string registryKey, string shortName, float maxSeconds, Action<bool> onResult)
        {
            var clip = GameAssetRegistry.Instance != null ? GameAssetRegistry.Instance.GetAudio(registryKey) : null;
            double until = Time.realtimeSinceStartupAsDouble + maxSeconds;
            while (Time.realtimeSinceStartupAsDouble < until)
            {
                var sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
                for (int i = 0; i < sources.Length; i++)
                {
                    var src = sources[i];
                    if (src == null || !src.isPlaying || src.volume <= 0f || src.clip == null) continue;
                    if ((clip != null && src.clip == clip) ||
                        (!string.IsNullOrEmpty(shortName) && src.clip.name.IndexOf(shortName, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        onResult(true);
                        yield break;
                    }
                }
                yield return null;
            }
            onResult(false);
        }

        private IEnumerator TryVerifyRealCombatHit()
        {
            var attacker = WeaponSystem.Instance;
            var player = PlayerFPSController.Instance;
            var gsm = GameStateManager.Instance;
            if (attacker == null || player == null || gsm == null) yield break;

            var method = typeof(WeaponSystem).GetMethod("ExecutePrimaryAttack", BindingFlags.NonPublic | BindingFlags.Instance,
                null, new[] { typeof(GameStateManager) }, null);
            if (method == null || method.ReturnType != typeof(void))
            { Fail("Expected WeaponSystem.ExecutePrimaryAttack(GameStateManager) returning void"); yield break; }
            // Calling the attack itself bypasses the input cooldown; do not mutate a private timer.
            var attack = (Action<GameStateManager>)method.CreateDelegate(typeof(Action<GameStateManager>), attacker);
            // Leave time for the existing second-floor fallback when no first-floor target can be hit.
            double deadline = Time.realtimeSinceStartupAsDouble + 8.0;

            foreach (var target in FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
            {
                if (target == null || !target.gameObject.activeInHierarchy || target.Health <= 1f || target.IsSlacking ||
                    target.State == CoderAIState.Subdued || target.State == CoderAIState.Carried || target.State == CoderAIState.SeatedAtDesk)
                    continue;

                yield return TryVerifyHitOnTarget(target, () => target.Health, attacker, attack, player, gsm, deadline);
                if (_finished || _report.realCombatHitVerified || Time.realtimeSinceStartupAsDouble >= deadline) yield break;
            }

            foreach (var emp in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
            {
                if (emp == null || !emp.gameObject.activeInHierarchy || emp.Resolved || emp.Subdued || emp.CameraHidden || emp.Health <= 1f)
                    continue;

                yield return TryVerifyHitOnTarget(emp, () => emp.Health, attacker, attack, player, gsm, deadline);
                if (_finished || _report.realCombatHitVerified || Time.realtimeSinceStartupAsDouble >= deadline) yield break;
            }
        }

        private IEnumerator TryVerifyHitOnTarget(
            Component target,
            Func<float> readHealth,
            WeaponSystem attacker,
            Action<GameStateManager> attack,
            PlayerFPSController player,
            GameStateManager gsm,
            double deadline)
        {
            if (target == null) yield break;

            Vector3[] offsets =
            {
                Vector3.right, Vector3.left, Vector3.forward, Vector3.back,
                (Vector3.right + Vector3.forward).normalized, (Vector3.right + Vector3.back).normalized,
                (Vector3.left + Vector3.forward).normalized, (Vector3.left + Vector3.back).normalized
            };

            foreach (var c in target.GetComponentsInChildren<Collider>())
            {
                if (c == null || c.isTrigger) continue;

                Vector3 center = c.bounds.center;
                for (int i = 0; i < offsets.Length; i++)
                {
                    if (!target || Time.realtimeSinceStartupAsDouble >= deadline) yield break;
                    if (!c) break;
                    Require(player, "Combat player");
                    Vector3 feet = center + offsets[i] * 1.35f;
                    feet.y = target.transform.position.y + 0.05f;
                    if (Vector3.Distance(feet, center) < 0.9f) continue;

                    Vector3 eyePos = feet + Vector3.up * 1.66f;
                    bool forwardClear = !Physics.Linecast(eyePos, center, out var hit, ~0, QueryTriggerInteraction.Ignore)
                        || hit.collider.GetComponentInParent<VibeCoderNPC>() == target
                        || hit.collider.transform.IsChildOf(target.transform);
                    bool reverseClear = !Physics.Linecast(center, eyePos, out var backHit, ~0, QueryTriggerInteraction.Ignore)
                        || backHit.collider.transform.IsChildOf(target.transform)
                        || backHit.collider.transform.IsChildOf(player.transform);
                    if (!forwardClear || !reverseClear) continue;

                    AimPlayerAt(player, feet, center);
                    Require(attacker, "Combat weapon system").Equip(WeaponType.BareHands);
                    yield return null;
                    yield return null;
                    if (!target || Time.realtimeSinceStartupAsDouble >= deadline) yield break;
                    if (!c) break;
                    if (!attacker || !player || !gsm) { Fail("Combat fixture disappeared before the attack"); yield break; }

                    float beforeHealth = readHealth();
                    attack(gsm);
                    yield return null;
                    if (target != null && readHealth() < beforeHealth)
                    {
                        _report.realCombatHitVerified = true;
                        yield break;
                    }
                }
            }
        }

        private static void AimPlayerAt(PlayerFPSController player, Vector3 feetPos, Vector3 lookTarget)
        {
            Require(player, "Player for camera positioning");
            float eyeH = player.IsCrouching ? player.CrouchEyeY : player.StandEyeY;
            Vector3 eyePos = feetPos + Vector3.up * eyeH;
            Vector3 dir = (lookTarget - eyePos).normalized;
            float yaw = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up).eulerAngles.y;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
            player.RestoreSavedPose(feetPos, yaw, pitch, player.Health, player.Stamina);
        }

        private IEnumerator VerifyFloor2PlungerAndClaudeCrab(PlayerFPSController player, Floor2ToiletFlush flush, Collider bowlCollider)
        {
            var gsm = Require(GameStateManager.Instance, "GameStateManager for Claude-Crab audit");
            var crabToilet = flush.GetComponent<Floor2ClaudeCrabToilet>();
            Floor2PlungerPickup.ResetForNewAttempt();
            if (crabToilet != null) crabToilet.ResetEncounter();
            yield return null;

            var pickup = Floor2PlungerPickup.Instance;
            if (pickup == null || crabToilet == null)
            { Fail("Floor2PlungerPickup or Floor2ClaudeCrabToilet missing"); yield break; }

#if ENABLE_INPUT_SYSTEM
            var prevBg = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            void ReleaseInputs()
            {
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
            }
            IEnumerator PressKeyE()
            {
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return null;
            }
            IEnumerator ClickBeltLmb()
            {
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
            }
#else
            void ReleaseInputs() { }
            IEnumerator PressKeyE()
            {
                player.CurrentInteractable?.Interact(player.gameObject);
                yield return null;
            }
            IEnumerator ClickBeltLmb()
            {
                var wsLocal = WeaponSystem.Instance;
                var m = typeof(WeaponSystem).GetMethod("ExecutePrimaryAttack", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(GameStateManager) }, null);
                m?.Invoke(wsLocal, new object[] { gsm });
                yield return null;
            }
#endif

            int prevFrogs = gsm.PocketFrogCount;
            int prevRare = gsm.PocketRareFrogs;

            // 1. Real raycast + InputSystem Key.E pickup (equips permanent 1P 3D Plunger tool)
            var pCol = pickup.GetComponentInChildren<Collider>();
            Vector3 pickupAim = pCol != null ? pCol.bounds.center : pickup.transform.position + Vector3.up * 0.34f;
            AimPlayerAt(player, new Vector3(-7.75f, 0.05f, -9.45f), pickupAim);
            yield return null;
            yield return null;
            if (!ReferenceEquals(player.CurrentInteractable, pickup))
            { ReleaseInputs(); Fail("Plunger pickup not targeted by CurrentInteractable raycast"); yield break; }
            _report.plungerRaycastTargeted = true;
            yield return PressKeyE();
            _report.plungerPickedUp = Floor2PlungerPickup.PlayerHasPlunger && Floor2PlungerPickup.IsPlungerEquipped;
            if (!_report.plungerPickedUp) { ReleaseInputs(); Fail("Plunger pickup failed to equip 3D plunger tool via InputSystem Key.E"); yield break; }

            // 1b. Open closed Stalls 0 & 2 and verify real LMB plunger thrusts clear both without locking flush
            var bowl0 = GameObject.Find("WC_ToiletBowl_0");
            var bowl2 = GameObject.Find("WC_ToiletBowl_2");
            var flush0 = bowl0 != null ? bowl0.GetComponent<Floor2ToiletFlush>() : null;
            var flush2 = bowl2 != null ? bowl2.GetComponent<Floor2ToiletFlush>() : null;
            var ct0 = bowl0 != null ? bowl0.GetComponent<Floor2ClaudeCrabToilet>() : null;
            var ct2 = bowl2 != null ? bowl2.GetComponent<Floor2ClaudeCrabToilet>() : null;
            var doorPivot0 = GameObject.Find("WC_StallDoorPivot_0");
            var doorPivot2 = GameObject.Find("WC_StallDoorPivot_2");
            var door0 = doorPivot0 != null ? doorPivot0.GetComponentInChildren<Floor2StallDoor>() : null;
            var door2 = doorPivot2 != null ? doorPivot2.GetComponentInChildren<Floor2StallDoor>() : null;
            if (door0 != null && !door0.IsOpen) door0.Interact(player.gameObject);
            if (door2 != null && !door2.IsOpen) door2.Interact(player.gameObject);
            yield return WaitSeconds(0.95f);

            bool stall0Ok = false;
            bool stall2Ok = false;
            if (bowl0 != null && flush0 != null && ct0 != null)
            {
                var col0 = bowl0.GetComponentInChildren<Collider>();
                Vector3 aim0 = col0 != null ? col0.bounds.center : bowl0.transform.position + Vector3.up * 0.3f;
                Vector3 feet0 = new Vector3(aim0.x + 1.45f, 0.05f, aim0.z);

                ct0.ResetEncounter();
                AimPlayerAt(player, feet0, aim0);
                yield return null;
                yield return null;
                bool stall0TargetedE = ReferenceEquals(player.CurrentInteractable, flush0);
                yield return PressKeyE();
                yield return WaitSeconds(0.55f);
                bool stall0PlungeE = stall0TargetedE && ct0.ClearPlungeCount >= 1 && flush0.CanInteract();

                ct0.ResetEncounter();
                AimPlayerAt(player, feet0, aim0);
                yield return null;
                yield return ClickBeltLmb();
                yield return WaitSeconds(0.55f);
                bool stall0PlungeLmb = ct0.ClearPlungeCount >= 1 && flush0.CanInteract();

                AimPlayerAt(player, feet0, aim0);
                yield return null;
                yield return null;
                bool stall0FlushTargeted = ReferenceEquals(player.CurrentInteractable, flush0);
                int f0Before = flush0.FlushCount;
                yield return PressKeyE();
                yield return WaitSeconds(0.20f);
                stall0Ok = stall0PlungeE && stall0PlungeLmb && stall0FlushTargeted && flush0.FlushCount > f0Before;
            }
            if (bowl2 != null && flush2 != null && ct2 != null)
            {
                var col2 = bowl2.GetComponentInChildren<Collider>();
                Vector3 aim2 = col2 != null ? col2.bounds.center : bowl2.transform.position + Vector3.up * 0.3f;
                Vector3 feet2 = new Vector3(aim2.x + 1.45f, 0.05f, aim2.z);

                ct2.ResetEncounter();
                AimPlayerAt(player, feet2, aim2);
                yield return null;
                yield return null;
                bool stall2TargetedE = ReferenceEquals(player.CurrentInteractable, flush2);
                yield return PressKeyE();
                yield return WaitSeconds(0.55f);
                bool stall2PlungeE = stall2TargetedE && ct2.ClearPlungeCount >= 1 && flush2.CanInteract();

                ct2.ResetEncounter();
                AimPlayerAt(player, feet2, aim2);
                yield return null;
                yield return ClickBeltLmb();
                yield return WaitSeconds(0.55f);
                bool stall2PlungeLmb = ct2.ClearPlungeCount >= 1 && flush2.CanInteract();

                AimPlayerAt(player, feet2, aim2);
                yield return null;
                yield return null;
                bool stall2FlushTargeted = ReferenceEquals(player.CurrentInteractable, flush2);
                int f2Before = flush2.FlushCount;
                yield return PressKeyE();
                yield return WaitSeconds(0.20f);
                stall2Ok = stall2PlungeE && stall2PlungeLmb && stall2FlushTargeted && flush2.FlushCount > f2Before;
            }
            _report.allStallsPlungeVerified = stall0Ok && stall2Ok;
            if (!_report.allStallsPlungeVerified)
            { ReleaseInputs(); Fail($"Stall 0 / Stall 2 E + LMB plunge & real E flush verification failed: stall0Ok={stall0Ok}, stall2Ok={stall2Ok}"); yield break; }

            // Ensure GodMode is OFF and player HP is full before live combat damage + heal checks
            if (DeveloperConsoleController.GodModeEnabled)
                DeveloperConsoleController.EnsureExists()?.ExecuteCommand("god");
            player.RestoreSavedPose(player.transform.position, player.CurrentYaw, player.CurrentPitch, 100f, 100f);

            // 2. Pump 1 via real InputSystem LMB 1P Plunger thrust on Stall 1
            Vector3 bowlAim = bowlCollider.bounds.center;
            Vector3 pumpFeet = new Vector3(-9.58f, 0.05f, -11.30f);
            AimPlayerAt(player, pumpFeet, bowlAim);
            yield return null;
            yield return null;
            if (!ReferenceEquals(player.CurrentInteractable, flush))
            { ReleaseInputs(); Fail("Pump 1 toilet not targeted by CurrentInteractable raycast"); yield break; }
            bool pump1Targeted = true;
            yield return ClickBeltLmb();
            yield return WaitSeconds(0.55f);

            // 3. Pump 2 via real InputSystem LMB 1P Plunger thrust; also press Key.E mid-animation to verify flush lock!
            AimPlayerAt(player, pumpFeet, bowlAim);
            yield return null;
            yield return null;
            if (!ReferenceEquals(player.CurrentInteractable, flush))
            { ReleaseInputs(); Fail("Pump 2 toilet not targeted by CurrentInteractable raycast"); yield break; }
            bool pump2Targeted = true;
            int flushBefore = flush.FlushCount;
            yield return ClickBeltLmb();
            yield return PressKeyE(); // Real [E] mid-animation must NOT fall through to normal flush!
            _report.pump2FlushLockVerified = !flush.CanInteract() && flush.FlushCount == flushBefore;
            if (!_report.pump2FlushLockVerified)
            { ReleaseInputs(); Fail("Pump 2 animation allowed premature normal flush fallthrough"); yield break; }
            yield return WaitSeconds(0.65f);

            // 4. Pump 3 via real InputSystem LMB 1P Plunger thrust -> ClaudeCrab spawns & player keeps 3D Plunger!
            AimPlayerAt(player, pumpFeet, bowlAim);
            yield return null;
            yield return null;
            if (!ReferenceEquals(player.CurrentInteractable, flush))
            { ReleaseInputs(); Fail("Pump 3 toilet not targeted by CurrentInteractable raycast"); yield break; }
            _report.toiletPlungeRaycastTargeted = pump1Targeted && pump2Targeted;
            yield return ClickBeltLmb();
            float waitLand = 0f;
            while (waitLand < 1.2f && (crabToilet.SpawnedCrab == null || !crabToilet.SpawnedCrab.HasLanded))
            {
                waitLand += Time.deltaTime;
                yield return null;
            }
            var crab = crabToilet.SpawnedCrab;
            _report.claudeCrabSpawned = crab != null && crab.HasLanded && Floor2PlungerPickup.IsPlungerEquipped;
            if (!_report.claudeCrabSpawned)
            { ReleaseInputs(); Fail("ClaudeCrab did not spawn/land or player lost 3D Plunger after Pump 3"); yield break; }

            // Wait for 1 real non-GodMode ClaudeCrab lunge hit to verify live player threat & later +15 HP heal!
            Vector3 threatPos = new Vector3(-7.75f, 0.05f, -11.35f);
            float threatWait = 0f;
            while (threatWait < 2.85f && player.Health >= 100f)
            {
                AimPlayerAt(player, threatPos, crab.transform.position + Vector3.up * 0.30f);
                threatWait += Time.deltaTime;
                yield return null;
            }
            float hpAfterCrabLunge = player.Health;
            if (hpAfterCrabLunge >= 100f)
            { ReleaseInputs(); Fail($"ClaudeCrab failed to deal live non-GodMode lunge damage within {threatWait:F2}s (hp={hpAfterCrabLunge})"); yield break; }

            int flushBeforeCombat = flush.FlushCount;
            flush.Interact(player.gameObject);
            _report.postPump3FlushLockVerified = !flush.CanInteract() && flush.FlushCount == flushBeforeCombat;
            if (!_report.postPump3FlushLockVerified)
            { ReleaseInputs(); Fail("Post-Pump-3 toilet flush unlocked while ClaudeCrab is still alive"); yield break; }

            // 5. Real combat: Plunger LMB hit -> Key.Digit2 Belt -> Key.Digit6 / Numpad6 Plunger re-equip (ZERO Coffee conflict!) -> Crouched Solder -> Belt finale (+1 PocketFrog, +15 HP, $0 cash)
            var ws = Require(WeaponSystem.Instance, "WeaponSystem for Claude-Crab combat audit");
            var prog = WeaponProgressionState.EnsureInstance();
            var prevMask = gsm.OwnedWeaponsMask;
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.Belt)
                | (1 << (int)WeaponType.SolderingIron)
                | (1 << (int)WeaponType.CaptureNet)
                | (1 << (int)WeaponType.MicroUzi)
                | (1 << (int)WeaponType.SawedOff);
            int cashBefore = gsm.Cash;
            int frogsBefore = gsm.PocketFrogCount;

            // Hit 1: Real 1P Plunger LMB bash (standing!)
            Vector3 plungerFeet = crab.transform.position + Vector3.right * 1.15f;
            plungerFeet.y = 0.05f;
            plungerFeet.x = Mathf.Clamp(plungerFeet.x, -9.4f, -6.5f);
            plungerFeet.z = Mathf.Clamp(plungerFeet.z, -12.8f, -8.0f);
            AimPlayerAt(player, plungerFeet, crab.transform.position + Vector3.up * 0.34f);
            yield return null;
            int hp0 = crab.Health;
            yield return ClickBeltLmb();
            yield return WaitSeconds(0.45f);
            _report.plungerToolCombatVerified = crab.Health < hp0;
            if (!_report.plungerToolCombatVerified)
            { ReleaseInputs(); Fail("InputSystem MouseButton.Left 1P Plunger bash failed to hit ClaudeCrab"); yield break; }

            // Test hotkey switching: Key.Digit2 equips Belt (stows Plunger), Key.B re-equips Plunger,
            // and ALL 5 Consumables [6..0] consume cleanly WITHOUT stowing Plunger or touching weapons!
            float hpBeforeHotkeys = player.Health;
            prog.AddConsumable(ConsumableId.Coffee3In1, 1);
            prog.AddConsumable(ConsumableId.AntiBugSpray, 1);
            prog.AddConsumable(ConsumableId.BackupFloppy1998, 1);
            prog.AddConsumable(ConsumableId.RosinFlux, 1);
            prog.AddConsumable(ConsumableId.DeadlineBar, 1);
            int coffeeBefore = prog.GetConsumableCount(ConsumableId.Coffee3In1);
            int sprayBefore = prog.GetConsumableCount(ConsumableId.AntiBugSpray);
            int floppyBefore = prog.GetConsumableCount(ConsumableId.BackupFloppy1998);
            int fluxBefore = prog.GetConsumableCount(ConsumableId.RosinFlux);
            int barBefore = prog.GetConsumableCount(ConsumableId.DeadlineBar);
#if ENABLE_INPUT_SYSTEM
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit2));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.15f);
#else
            ws.Equip(WeaponType.Belt);
#endif
            if (Floor2PlungerPickup.IsPlungerEquipped)
            { ReleaseInputs(); Fail("Pressing Digit2 did not stow 3D Plunger"); yield break; }
#if ENABLE_INPUT_SYSTEM
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.B));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.15f);
            bool reequippedViaB = Floor2PlungerPickup.IsPlungerEquipped;

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit6));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.12f);
            int coffeeAfter = prog.GetConsumableCount(ConsumableId.Coffee3In1);

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit7));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.12f);
            int sprayAfter = prog.GetConsumableCount(ConsumableId.AntiBugSpray);

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit8));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.12f);
            int floppyAfter = prog.GetConsumableCount(ConsumableId.BackupFloppy1998);

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit9));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.12f);
            int fluxAfter = prog.GetConsumableCount(ConsumableId.RosinFlux);

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit0));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.12f);
            int barAfter = prog.GetConsumableCount(ConsumableId.DeadlineBar);

            _report.coffee3In1WithPlungerVerified = coffeeBefore >= 1 && coffeeAfter == coffeeBefore - 1
                && sprayBefore >= 1 && sprayAfter == sprayBefore - 1
                && floppyBefore >= 1 && floppyAfter == floppyBefore - 1
                && fluxBefore >= 1 && fluxAfter == fluxBefore - 1
                && barBefore >= 1 && barAfter == barBefore - 1
                && Floor2PlungerPickup.IsPlungerEquipped;
            _report.plungerAlpha6NoConsumableConflictVerified = reequippedViaB && _report.coffee3In1WithPlungerVerified;
            if (!_report.plungerAlpha6NoConsumableConflictVerified)
            { ReleaseInputs(); Fail($"Key [B] / Consumables [6..0] check failed: reequippedViaB={reequippedViaB} 6={coffeeBefore}->{coffeeAfter} 7={sprayBefore}->{sprayAfter} 8={floppyBefore}->{floppyAfter} 9={fluxBefore}->{fluxAfter} 0={barBefore}->{barAfter} plunger={Floor2PlungerPickup.IsPlungerEquipped}"); yield break; }

            // Verify Key.Q toggles Plunger OFF and ON, and MouseScrollY cycles SawedOff (slot 4) -> Plunger (slot 5) -> CaptureNet (slot 0)
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Q));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.10f);
            bool stowedViaQ = !Floor2PlungerPickup.IsPlungerEquipped;

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Q));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.10f);
            bool reequippedViaQ = Floor2PlungerPickup.IsPlungerEquipped;

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit5));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.10f);
            bool onSawedOff5 = !Floor2PlungerPickup.IsPlungerEquipped && ws.EquippedWeapon == WeaponType.SawedOff;

            float scrollUnit = InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange
                ? 120f
                : 1f;
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, scrollUnit) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return WaitSeconds(0.10f);
            bool wheelToPlunger = Floor2PlungerPickup.IsPlungerEquipped;

            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, scrollUnit) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return WaitSeconds(0.10f);
            bool wheelWrapToNet = !Floor2PlungerPickup.IsPlungerEquipped && ws.EquippedWeapon == WeaponType.CaptureNet;

            _report.plungerWheelAndQVerified = stowedViaQ && reequippedViaQ && onSawedOff5 && wheelToPlunger && wheelWrapToNet;
            if (!_report.plungerWheelAndQVerified)
            {
                ReleaseInputs();
                Fail($"Plunger [Q]/Wheel failed: stowedViaQ={stowedViaQ}, reequippedViaQ={reequippedViaQ}, onSawedOff5={onSawedOff5}, wheelToPlunger={wheelToPlunger}, wheelWrapToNet={wheelWrapToNet}");
                yield break;
            }

            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit2));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return WaitSeconds(0.15f);
            player.Health = hpBeforeHotkeys;
#endif

            // Hit 2: Crouched Soldering Iron driven via real InputSystem Key.LeftCtrl + held MouseButton.Left
            ws.Equip(WeaponType.SolderingIron);
#if ENABLE_INPUT_SYSTEM
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftCtrl));
#endif
            yield return WaitSeconds(0.28f);
            if (!player.IsCrouching)
            { ReleaseInputs(); Fail("InputSystem Key.LeftCtrl did not put player into crouch"); yield break; }
            int hp2 = crab.Health;
            float sTimer = 0f;
            float sSinceAim = 99f;
            while (!crab.IsDefeated && crab.Health >= hp2 && sTimer < 1.80f)
            {
                if (sSinceAim >= 0.28f)
                {
                    sSinceAim = 0f;
#if ENABLE_INPUT_SYSTEM
                    InputSystem.QueueStateEvent(mouse, new MouseState());
#endif
                    Vector3 sideOffset = (crab.transform.position.x > -8.0f ? Vector3.left : Vector3.right) * 0.68f;
                    Vector3 sFeetDyn = crab.transform.position + sideOffset;
                    sFeetDyn.y = 0.05f;
                    sFeetDyn.x = Mathf.Clamp(sFeetDyn.x, -9.4f, -6.5f);
                    sFeetDyn.z = Mathf.Clamp(sFeetDyn.z, -12.8f, -8.0f);
                    AimPlayerAt(player, sFeetDyn, crab.transform.position + Vector3.up * 0.30f);
                    yield return null;
#if ENABLE_INPUT_SYSTEM
                    InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftCtrl));
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
#endif
                }
                sSinceAim += Time.deltaTime;
                sTimer += Time.deltaTime;
                yield return null;
            }
            ReleaseInputs();
            yield return WaitSeconds(0.32f);
            _report.claudeCrabSolderHitVerified = crab.Health < hp2;
            if (!_report.claudeCrabSolderHitVerified)
            { ReleaseInputs(); Fail("InputSystem Key.LeftCtrl + MouseButton.Left TickSolderContact failed to hit ClaudeCrab"); yield break; }

            // Hit 3: Belt finale via InputSystem MouseButton.Left -> defeat + verify +1 PocketFrog, +15 HP heal, and ZERO fake cash!
            float hpBeforeDefeat = player.Health;
            ws.Equip(WeaponType.Belt);
            yield return null;
            Vector3 beltFeet3 = crab.transform.position + Vector3.right * 1.25f;
            beltFeet3.y = 0.05f;
            beltFeet3.x = Mathf.Clamp(beltFeet3.x, -9.4f, -6.5f);
            beltFeet3.z = Mathf.Clamp(beltFeet3.z, -12.8f, -8.0f);
            AimPlayerAt(player, beltFeet3, crab.transform.position + Vector3.up * 0.32f);
            yield return null;
            yield return ClickBeltLmb();
            float b3Wait = 0f;
            while (!crab.IsDefeated && b3Wait < 0.55f)
            {
                b3Wait += Time.deltaTime;
                yield return null;
            }
            _report.claudeCrabBeltHitVerified = true;
            _report.claudeCrabDefeated = crab.IsDefeated;
            _report.claudeCrabCashDelta = gsm.Cash - cashBefore;
            _report.claudeCrabPocketFrogDelta = gsm.PocketFrogCount - frogsBefore;
            _report.crabDamageAndHealVerified = hpBeforeDefeat < 100f && player.Health > hpBeforeDefeat;
            if (!_report.claudeCrabDefeated || _report.claudeCrabCashDelta != 0 || _report.claudeCrabPocketFrogDelta != 1 || !_report.crabDamageAndHealVerified)
            { ReleaseInputs(); Fail($"ClaudeCrab defeat/heal/reward failed: defeated={crab.IsDefeated} hpBefore={hpBeforeDefeat:F1} hpAfter={player.Health:F1} cashDelta={_report.claudeCrabCashDelta} frogDelta={_report.claudeCrabPocketFrogDelta}"); yield break; }

            // Verify the crab's +1 PocketFrog genuinely turns in at Floor 2 Onboarding Intake station via real raycast + Key.E
            // EVEN WHEN Node 0 (3 basic frogs) was already completed earlier (completeNode(0) ran on line 503)!
            var f2DirCheck = Floor2Director.Instance;
            Floor2InteractableStation intakeStation = null;
            foreach (var st in FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None))
                if (st != null && st.Kind == Floor2StationKind.Intake) { intakeStation = st; break; }
            if (f2DirCheck != null && intakeStation != null)
            {
                int prevDelivered = f2DirCheck.FrogsDelivered;
                int prevNodes = f2DirCheck.CompletedNodes;
                int prevDirCash = gsm.Cash;
                int prevFrogCountSnap = gsm.PocketFrogCount;
                int rareSnap = gsm.PocketRareFrogs;

                var intakeCol = intakeStation.GetComponent<Collider>() ?? intakeStation.GetComponentInChildren<Collider>();
                Vector3 intakeAim = intakeCol != null ? intakeCol.bounds.center : intakeStation.transform.position + Vector3.up * 0.6f;
                bool targetedIntake = false;
                foreach (Vector3 dir in new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left })
                {
                    Vector3 feet = intakeAim + dir * 1.35f;
                    feet.y = 0.05f;
                    AimPlayerAt(player, feet, intakeAim);
                    yield return null;
                    yield return null;
                    if (ReferenceEquals(player.CurrentInteractable, intakeStation))
                    { targetedIntake = true; break; }
                }
                if (targetedIntake)
                {
                    yield return PressKeyE();
                    yield return WaitSeconds(0.15f);
                }
                _report.crabOnboardingDeliveryVerified = targetedIntake
                    && (prevNodes & 1) != 0
                    && gsm.PocketFrogCount == frogsBefore
                    && rareSnap == 1 && gsm.PocketRareFrogs == 0
                    && gsm.Cash == prevDirCash + 1;
                f2DirCheck.FrogsDelivered = prevDelivered;
                f2DirCheck.CompletedNodes = prevNodes;
                gsm.Cash = prevDirCash;
                gsm.PocketFrogCount = prevFrogCountSnap;
                gsm.PocketRareFrogs = rareSnap;
            }
            if (!_report.crabOnboardingDeliveryVerified)
            { ReleaseInputs(); Fail("Onboarding Intake raycast + Key.E failed to accept crab rare bug-frog after Node 0 completion"); yield break; }

            // Wait past the 1.05s defeat spin so natural Destroy + OnDestroy() clear the victory bubble, and verify flush unlocks
            yield return WaitSeconds(1.25f);
            int remainingBubbles1 = FindObjectsByType<HowToVibeCoder.VFX.HologramSpeechBubbleEffect>(FindObjectsSortMode.None).Length;
            bool encounterReleased = !crabToilet.IsEncounterOwningToilet() && !crabToilet.CanShowPlungePrompt();
            bool flushUnlockedAfterFight = flush.CanInteract();
            if (remainingBubbles1 != 0 || !encounterReleased || !flushUnlockedAfterFight)
            {
                ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail($"Post-defeat cleanup failed: remainingBubbles={remainingBubbles1}, encounterReleased={encounterReleased}, flushUnlockedAfterFight={flushUnlockedAfterFight}");
                yield break;
            }

            // 5b. REAL Floor 2 GameSaveSystem.SaveNow() -> scene reload -> GameSaveSystem.LoadNow() roundtrip!
            int oldF2Scene = SceneManager.GetActiveScene().handle;
            if (!GameSaveSystem.SaveNow())
            {
                ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail("Floor 2 GameSaveSystem.SaveNow() failed");
                yield break;
            }
            if (!GameSaveSystem.LoadNow())
            {
                ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail("Floor 2 GameSaveSystem.LoadNow() failed");
                yield break;
            }
            double loadF2Deadline = Time.realtimeSinceStartupAsDouble + 30.0;
            while (Time.realtimeSinceStartupAsDouble < loadF2Deadline &&
                (SceneManager.GetActiveScene().handle == oldF2Scene
                    || GameStateManager.Instance == null
                    || GameStateManager.Instance.CurrentFloor != 2
                    || GameStateManager.Instance.CurrentScreen != GameScreen.Playing
                    || Floor2Director.Instance == null
                    || PlayerFPSController.Instance == null
                    || WeaponSystem.Instance == null
                    || !Floor2PlungerPickup.PlayerHasPlunger))
                yield return null;
            yield return null;
            yield return null;

            player = Require(PlayerFPSController.Instance, "Reloaded Floor 2 player");
            gsm = Require(GameStateManager.Instance, "Reloaded Floor 2 GameStateManager");
            ws = Require(WeaponSystem.Instance, "Reloaded Floor 2 WeaponSystem");
            f2DirCheck = Floor2Director.Instance;
            pickup = Floor2PlungerPickup.Instance;
            var reloadedBowl1 = GameObject.Find("WC_ToiletBowl_1");
            crabToilet = reloadedBowl1 != null ? reloadedBowl1.GetComponent<Floor2ClaudeCrabToilet>() : null;
            flush = reloadedBowl1 != null ? reloadedBowl1.GetComponent<Floor2ToiletFlush>() : null;
            bowlCollider = reloadedBowl1 != null ? reloadedBowl1.GetComponentInChildren<Collider>() : null;
            if (flush != null && bowlCollider != null)
            {
                bowlAim = bowlCollider.bounds.center;
                var stallPivotReloaded = GameObject.Find("WC_StallDoorPivot_1");
                var stallReloaded = stallPivotReloaded != null ? stallPivotReloaded.GetComponentInChildren<Floor2StallDoor>() : null;
                if (stallReloaded != null && !stallReloaded.IsOpen)
                {
                    stallReloaded.Interact(player.gameObject);
                    yield return WaitSeconds(0.85f);
                }
            }
            _report.plungerSavePersistenceVerified = SceneManager.GetActiveScene().handle != oldF2Scene
                && Floor2PlungerPickup.PlayerHasPlunger
                && crabToilet != null
                && crabToilet.IsEncounterCleared
                && !crabToilet.IsEncounterOwningToilet()
                && flush != null
                && flush.CanInteract();
            if (!_report.plungerSavePersistenceVerified)
            {
                ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail($"Real Floor 2 SaveNow/LoadNow failed: hasPlunger={Floor2PlungerPickup.PlayerHasPlunger}, cleared={crabToilet?.IsEncounterCleared}, canFlush={flush?.CanInteract()}");
                yield break;
            }
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.Belt)
                | (1 << (int)WeaponType.SolderingIron)
                | (1 << (int)WeaponType.CaptureNet)
                | (1 << (int)WeaponType.MicroUzi)
                | (1 << (int)WeaponType.SawedOff);
            int frogsAfterLoad = gsm.PocketFrogCount;
            int frogValAfterLoad = gsm.PocketFrogValue;
            int rareAfterLoad = gsm.PocketRareFrogs;
            if (rareAfterLoad != 1 || frogsAfterLoad < 1 || frogValAfterLoad != frogsAfterLoad)
            {
                ReleaseInputs();
                Fail("Crab reward lost its rarity on Floor 2 reload");
                yield break;
            }

            // Verify normal toilet flush is genuinely re-enabled via real InputSystem Key.E after defeating Claude-Crab & reloading save
            AimPlayerAt(player, pumpFeet, bowlAim);
            yield return null;
            yield return null;
            if (!ReferenceEquals(player.CurrentInteractable, flush))
            {
                ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail("Post-defeat toilet flush not targeted by CurrentInteractable raycast");
                yield break;
            }
            int flushBeforePost = flush.FlushCount;
            yield return PressKeyE();
            yield return WaitSeconds(0.25f);
            _report.toiletFlushCount = flush.FlushCount;
            _report.postDefeatFlushVerified = flush.FlushCount >= 1 && flush.FlushCount > flushBeforePost;
            if (!_report.postDefeatFlushVerified)
            {
                ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail($"Post-defeat flush failed: before={flushBeforePost}, after={flush.FlushCount}");
                yield break;
            }

            // 6. Verify 100% Crouched Soldering-Iron-only kill (3 -> 0 HP) via InputSystem Key.LeftCtrl + MouseButton.Left
            crabToilet.ResetEncounter();
            yield return null;
            var crabSolderOnly = ClaudeCrabNPC.SpawnFromBowl(
                bowlCollider.bounds.center + new Vector3(0.32f, 0.04f, 0f),
                new Vector3(-8.55f, 0.01f, -12.55f));
            float waitLand2 = 0f;
            while (waitLand2 < 1.2f && !crabSolderOnly.HasLanded)
            {
                waitLand2 += Time.deltaTime;
                yield return null;
            }
            ws.Equip(WeaponType.SolderingIron);
#if ENABLE_INPUT_SYSTEM
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftCtrl));
#endif
            yield return WaitSeconds(0.28f);
            int cashBefore2 = gsm.Cash;
            int frogsBefore2 = gsm.PocketFrogCount;
            float soTimer = 0f;
            float sinceAim = 99f;
            int lastHp = crabSolderOnly.Health;
            while (!crabSolderOnly.IsDefeated && soTimer < 4.0f)
            {
                if (crabSolderOnly.Health < lastHp)
                {
                    lastHp = crabSolderOnly.Health;
                    sinceAim = 99f;
                }
                if (sinceAim >= 0.34f)
                {
                    sinceAim = 0f;
#if ENABLE_INPUT_SYSTEM
                    InputSystem.QueueStateEvent(mouse, new MouseState());
#endif
                    Vector3 aimGround = crabSolderOnly.transform.position + Vector3.right * 0.72f;
                    aimGround.y = 0.05f;
                    aimGround.x = Mathf.Clamp(aimGround.x, -9.4f, -6.5f);
                    aimGround.z = Mathf.Clamp(aimGround.z, -12.8f, -8.0f);
                    AimPlayerAt(player, aimGround, crabSolderOnly.transform.position + Vector3.up * 0.32f);
                    yield return null;
#if ENABLE_INPUT_SYSTEM
                    InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftCtrl));
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
#endif
                }
                sinceAim += Time.deltaTime;
                soTimer += Time.deltaTime;
                yield return null;
            }
            ReleaseInputs();
            _report.claudeCrabSolderOnlyKillVerified = crabSolderOnly.IsDefeated && (gsm.Cash - cashBefore2 == 0) && (gsm.PocketFrogCount - frogsBefore2 == 1);
            if (!_report.claudeCrabSolderOnlyKillVerified)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail($"100% Crouched SolderingIron kill failed: defeated={crabSolderOnly.IsDefeated} hp={crabSolderOnly.Health} cashDelta={gsm.Cash - cashBefore2} frogDelta={gsm.PocketFrogCount - frogsBefore2}");
                yield break;
            }
            _report.claudeCrabInputSystemVerified = true;

            yield return WaitSeconds(1.25f);
            int remainingBubbles2 = FindObjectsByType<HowToVibeCoder.VFX.HologramSpeechBubbleEffect>(FindObjectsSortMode.None).Length;
            _report.claudeCrabPostDefeatCleanupVerified = remainingBubbles1 == 0 && remainingBubbles2 == 0 && encounterReleased && flushUnlockedAfterFight;
            if (remainingBubbles2 != 0)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail($"Post-defeat cleanup after solder-only kill failed: remainingBubbles={remainingBubbles2}");
                yield break;
            }

            // 6b. Verify Micro-Uzi (slot 4: 3->2), Sawed-Off Shotgun (slot 5: 2->1) & CaptureNet (slot 1: 1->0) all damage ClaudeCrabNPC via LMB
            var crabGunTest = ClaudeCrabNPC.SpawnFromBowl(
                bowlCollider.bounds.center + new Vector3(0.32f, 0.04f, 0f),
                new Vector3(-8.55f, 0.01f, -12.55f));
            float waitLand3 = 0f;
            while (waitLand3 < 1.2f && !crabGunTest.HasLanded)
            {
                waitLand3 += Time.deltaTime;
                yield return null;
            }
            ws.UziAmmo = Mathf.Max(ws.UziAmmo, 10);
            ws.SawedOffAmmo = Mathf.Max(ws.SawedOffAmmo, 2);

            Vector3 AimOffsetSide(float dist) => (crabGunTest.transform.position.x > -8.0f ? Vector3.left : Vector3.right) * dist;

            Vector3 uziFeet = crabGunTest.transform.position + AimOffsetSide(1.15f);
            uziFeet.y = 0.05f;
            uziFeet.x = Mathf.Clamp(uziFeet.x, -9.4f, -6.5f);
            uziFeet.z = Mathf.Clamp(uziFeet.z, -12.8f, -8.0f);
            ws.Equip(WeaponType.MicroUzi);
            yield return WaitSeconds(0.15f);
            AimPlayerAt(player, uziFeet, crabGunTest.transform.position + Vector3.up * 0.25f);
            yield return null;
            int uziHpBefore = crabGunTest.Health;
            yield return ClickBeltLmb();
            yield return WaitSeconds(0.32f);
            bool uziDamaged = crabGunTest.Health < uziHpBefore;

            bool shotgunDamaged = false;
            if (!crabGunTest.IsDefeated)
            {
                Vector3 sgFeet = crabGunTest.transform.position + AimOffsetSide(1.15f);
                sgFeet.y = 0.05f;
                sgFeet.x = Mathf.Clamp(sgFeet.x, -9.4f, -6.5f);
                sgFeet.z = Mathf.Clamp(sgFeet.z, -12.8f, -8.0f);
                ws.Equip(WeaponType.SawedOff);
                yield return WaitSeconds(0.20f);
                AimPlayerAt(player, sgFeet, crabGunTest.transform.position + Vector3.up * 0.25f);
                yield return null;
                int sgHpBefore = crabGunTest.Health;
                yield return ClickBeltLmb();
                yield return WaitSeconds(0.32f);
                shotgunDamaged = crabGunTest.IsDefeated || crabGunTest.Health < sgHpBefore;
            }

            bool netDamaged = false;
            if (!crabGunTest.IsDefeated)
            {
                Vector3 netFeet = crabGunTest.transform.position + AimOffsetSide(1.05f);
                netFeet.y = 0.05f;
                netFeet.x = Mathf.Clamp(netFeet.x, -9.4f, -6.5f);
                netFeet.z = Mathf.Clamp(netFeet.z, -12.8f, -8.0f);
                ws.Equip(WeaponType.CaptureNet);
                yield return WaitSeconds(0.18f);
                AimPlayerAt(player, netFeet, crabGunTest.transform.position + Vector3.up * 0.25f);
                yield return null;
                int netHpBefore = crabGunTest.Health;
                yield return ClickBeltLmb();
                yield return WaitSeconds(0.32f);
                netDamaged = crabGunTest.IsDefeated || crabGunTest.Health < netHpBefore;
            }
            if (crabGunTest != null) Destroy(crabGunTest.gameObject);
            foreach (var extraBubble in FindObjectsByType<HowToVibeCoder.VFX.HologramSpeechBubbleEffect>(FindObjectsSortMode.None))
                if (extraBubble != null) Destroy(extraBubble.gameObject);
            gsm.PocketFrogCount = frogsAfterLoad;
            gsm.PocketRareFrogs = rareAfterLoad;
            _report.claudeCrabAllWeaponsVerified = uziDamaged && shotgunDamaged && netDamaged;
            if (!_report.claudeCrabAllWeaponsVerified)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail($"ClaudeCrab weapons test failed: uziDamaged={uziDamaged}, shotgunDamaged={shotgunDamaged}, netDamaged={netDamaged}");
                yield break;
            }

            // 7. Outside-restroom Plunger persistence & regular Floor 2 NPC LMB Plunger melee test
#if ENABLE_INPUT_SYSTEM
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.B));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
#else
            Floor2PlungerPickup.SetPlungerEquipped(true);
#endif
            AimPlayerAt(player, new Vector3(-2.5f, 0.05f, -10.0f), new Vector3(0f, 1.2f, -10.0f));
            yield return WaitSeconds(0.15f);
            _report.plungerOutsideRestroomVerified = Floor2PlungerPickup.PlayerHasPlunger
                && Floor2PlungerPickup.IsPlungerEquipped
                && pickup.IsHeldViewPropActive;
            if (!_report.plungerOutsideRestroomVerified)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail("3D Plunger tool disappeared or unequipped outside restroom");
                yield break;
            }

            Floor2Employee targetEmp = null;
            foreach (var e in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
            {
                if (e != null && e.isActiveAndEnabled && !e.Resolved && !e.Subdued
                    && e.Role != Floor2EmployeeRole.CameraOffRemote && e.Health > 60f)
                {
                    targetEmp = e;
                    break;
                }
            }
            if (targetEmp != null)
            {
                float empPrevHp = targetEmp.Health;
                float empPrevEgo = targetEmp.Ego;
                Vector3 empChest = targetEmp.transform.position + Vector3.up * 1.15f;
                Vector3 chosenFeet = targetEmp.transform.position + Vector3.back * 1.15f;
                foreach (Vector3 dir in new[] { Vector3.back, Vector3.forward, Vector3.right, Vector3.left })
                {
                    Vector3 candidateEye = empChest + dir * 1.15f;
                    var rayHits = Physics.RaycastAll(candidateEye, -dir, 1.12f, ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int r = 0; r < rayHits.Length; r++)
                    {
                        var hc = rayHits[r].collider;
                        if (hc != null && !hc.transform.IsChildOf(targetEmp.transform) && !hc.transform.IsChildOf(player.transform))
                        { blocked = true; break; }
                    }
                    if (!blocked)
                    {
                        chosenFeet = targetEmp.transform.position + dir * 1.15f;
                        break;
                    }
                }
                chosenFeet.y = 0.05f;
                AimPlayerAt(player, chosenFeet, empChest);
                yield return null;
                yield return WaitSeconds(0.45f); // ensure _thrustCooldown expired
                yield return ClickBeltLmb();
                yield return WaitSeconds(0.18f);
                _report.plungerRegularNpcHitVerified = targetEmp.Health < empPrevHp && targetEmp.Ego < empPrevEgo;
                targetEmp.Health = empPrevHp;
                targetEmp.Ego = empPrevEgo;
            }
            if (!_report.plungerRegularNpcHitVerified)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.settings.backgroundBehavior = prevBg;
#endif
                Fail("3D Plunger LMB thrust failed to damage a regular Floor 2 employee NPC");
                yield break;
            }

            // Restore inventory, pocket frog count and encounter state cleanly before subsequent audit frames
            gsm.OwnedWeaponsMask = prevMask;
            gsm.PocketFrogCount = prevFrogs;
            gsm.PocketRareFrogs = prevRare;
            ws.Equip(WeaponType.Belt);
            player.RestoreSavedPose(player.transform.position, player.CurrentYaw, 0f, 100f, 100f);
            Floor2PlungerPickup.ResetForNewAttempt();
            crabToilet.ResetEncounter();
            ReleaseInputs();
#if ENABLE_INPUT_SYSTEM
            InputSystem.settings.backgroundBehavior = prevBg;
#endif
            yield return null;
        }

        private static GameObject ActivePage(string name)
        {
            var ui = Require(GameUIManager.Instance, "Page UI");
            foreach (var node in ui.GetComponentsInChildren<Transform>(false))
                if (node.name == name) return node.gameObject;
            throw new InvalidOperationException("Expected active page: " + name);
        }

        private static Renderer DetailMesh(Transform parent, string path) =>
            Require(Require(parent.Find(path), path).GetComponent<MeshRenderer>(), path);

        private IEnumerator CaptureTradingDesk(string file, string model, Vector3 position)
        {
            var props = Require(GameObject.Find("Floor3_Props"), "Trading floor props").transform;
            Transform desk = null;
            foreach (Transform prop in props)
                if (prop.name == model && (prop.position - position).sqrMagnitude < 0.04f) { desk = prop; break; }
            Require(desk, "Trading desk " + model);
            // The desktop, keyboard and three LCDs share a mesh. Checking its centre would
            // approve a picture of the frame or chair even with a display out of shot.
            var panels = new List<(MeshRenderer renderer, Bounds bounds)>();
            foreach (var renderer in desk.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i] || !materials[i].name.StartsWith("LCD market_", StringComparison.Ordinal)) continue;
                    var mesh = Require(Require(renderer.GetComponent<MeshFilter>(), model + " display filter").sharedMesh,
                        model + " display mesh");
                    panels.Add((renderer, mesh.GetSubMesh(i).bounds));
                }
            }
            if (panels.Count != 3) throw new InvalidOperationException(file + ": expected three trading displays");
            string CheckDisplays(Camera camera)
            {
                foreach (var panel in panels)
                {
                    string issue = FixtureFramingIssue(camera, panel.renderer, panel.bounds, panel.renderer.localToWorldMatrix, true);
                    if (issue != null) return issue;
                }
                return null;
            }
            yield return CaptureDetail(file, desk.TransformPoint(new Vector3(0.65f, 0.05f, 2.72f)),
                desk.TransformPoint(new Vector3(0f, 1.18f, 0f)), 42f, Array.Empty<Renderer>(), checkDetails: CheckDisplays);
        }

        private static Collider FirstWorldObstruction(Camera camera, Vector3 point, Renderer subject = null)
        {
            Vector3 origin = camera.transform.position;
            Vector3 delta = point - origin;
            float dist = delta.magnitude;
            if (dist <= 0.001f) return null;

            var hits = Physics.RaycastAll(origin, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var viewerRoot = camera.transform.root;
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.transform.IsChildOf(viewerRoot)) continue;
                if (subject != null && (subject.transform.IsChildOf(hit.transform) || hit.transform.IsChildOf(subject.transform))) continue;
                return hit.collider;
            }
            return null;
        }

        private static string FixtureFramingIssue(Camera camera, Renderer renderer, Bounds bounds, Matrix4x4 toWorld, bool checkFace = false)
        {
            if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) return "missing visible fixture";
            string Obstruction(Vector3 point)
            {
                var blocking = FirstWorldObstruction(camera, point, renderer);
                return blocking != null ? renderer.name + " obscured by " + blocking.name : null;
            }
            Vector3 center = toWorld.MultiplyPoint3x4(bounds.center);
            string issue = Obstruction(center);
            if (issue != null) return issue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                var world = toWorld.MultiplyPoint3x4(corner);
                var view = camera.WorldToViewportPoint(world);
                if (view.z <= camera.nearClipPlane || view.z >= camera.farClipPlane ||
                    view.x < .025f || view.x > .975f || view.y < .025f || view.y > .975f)
                    return renderer.name + " clipped at frame edge";
                if (checkFace && (issue = Obstruction(Vector3.Lerp(center, world, .85f))) != null) return issue;
            }
            return null;
        }

        private IEnumerator CaptureDetail(string file, Vector3 feet, Vector3 target, float fov,
            IEnumerable<Renderer> subjects, F4LaserHazard[] lasers = null, string language = LocalizationDB.LangRu,
            GameObject panel = null, Func<Camera, string> checkDetails = null)
        {
            var player = Require(PlayerFPSController.Instance, "Detail camera owner");
            var camera = Require(player.PlayerCamera, "Detail camera");
            var weapon = Require(Require(WeaponSystem.Instance, "Detail weapon system").ViewmodelAnchor, "Weapon viewmodel").gameObject;
            bool weaponVisible = weapon.activeSelf;
            float previousFov = player.FieldOfView;
            var overlays = Array.FindAll(FindObjectsByType<Canvas>(FindObjectsSortMode.None),
                canvas => canvas.isActiveAndEnabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace);
            string FramingIssue()
            {
                foreach (var subject in subjects)
                {
                    if (!subject) return "missing fixture";
                    string issue = FixtureFramingIssue(camera, subject, subject.bounds, Matrix4x4.identity);
                    if (issue != null) return issue;
                }
                if (lasers != null)
                    foreach (var beam in lasers)
                        for (int i = 1; i <= 3; i++)
                        {
                            Vector3 point = Vector3.Lerp(beam.BeamStart.position, beam.BeamEnd.position, i * .25f);
                            var blocking = FirstWorldObstruction(camera, point);
                            if (blocking != null)
                                return beam.name + " obscured by " + blocking.name;
                        }
                return checkDetails?.Invoke(camera);
            }
            void CheckFraming()
            {
                string issue = FramingIssue();
                if (issue != null) throw new InvalidOperationException(file + ": " + issue);
            }
            try
            {
                player.FieldOfView = fov;
                weapon.SetActive(false);
                foreach (var canvas in overlays) canvas.enabled = false;
                Vector3 forward = Vector3.ProjectOnPlane(target - feet, Vector3.up).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                foreach (Vector3 offset in new[] { Vector3.zero, .45f * side, -.45f * side, -.65f * forward })
                {
                    AimPlayerAt(player, feet + offset, target);
                    yield return null; // let the controller, mirrors and localized text update from this pose
                    if (FramingIssue() == null) break;
                }
                CheckFraming();
                yield return CaptureFrame(file, GameScreen.Playing, language, panel, CheckFraming, lasers);
            }
            finally
            {
                foreach (var canvas in overlays) if (canvas) canvas.enabled = true;
                if (weapon) weapon.SetActive(weaponVisible);
                if (player) player.FieldOfView = previousFov;
                if (camera) camera.fieldOfView = previousFov;
            }
        }

        private IEnumerator CaptureFrame(string fileName, GameScreen expectedScreen, string expectedLanguage = LocalizationDB.LangRu,
            GameObject expectedPanel = null, Action checkFraming = null, F4LaserHazard[] requiredBrightLasers = null)
        {
            _pendingCapture = fileName;
            // Covers both end-of-frame yields, including the first one before the PNG gate starts.
            _captureDeadline = Time.realtimeSinceStartupAsDouble + 8.0;
            string final = Path.Combine(_folder, fileName);
            string first = Path.Combine(_folder, "attempt1_" + fileName);
            string retry = Path.Combine(_folder, "retry_" + fileName);
            int w = Screen.width;
            int h = Screen.height;
            if ((w != 1920 || h != 1080) && !((_onlyNonCombatPages || _onlyEntry || _onlyAct || _onlyClerk || _onlyShiftComic) && w == 1280 && h == 720))
            { Fail("Unexpected audit capture resolution: " + w + "x" + h); yield break; }
            if (File.Exists(final) || File.Exists(first) || File.Exists(retry)) { Fail("Screenshot already exists: " + fileName); yield break; }

            string CaptureIdentity()
            {
                if (StudioAudioSystem.EnforceReviewSilence() != 0f || AudioListener.volume != 0f)
                    throw new InvalidOperationException(fileName + ": cannot capture an unmuted frame");
                var state = Require(GameStateManager.Instance, "Capture state manager");
                var ui = Require(GameUIManager.Instance, "Capture UI");
                string language = LocalizationDB.CurrentLanguage;
                if (state.CurrentScreen != expectedScreen || language != expectedLanguage)
                    throw new InvalidOperationException($"{fileName}: expected {expectedScreen}/{expectedLanguage}, got {state.CurrentScreen}/{language}");
                if (!ReferenceEquals(expectedPanel, null) && (!expectedPanel || !expectedPanel.activeInHierarchy))
                    throw new InvalidOperationException("Page changed during capture: " + fileName);
                return $"{SceneManager.GetActiveScene().handle}/{state.GetInstanceID()}/{ui.GetInstanceID()}/{state.ScreenChangedFrame}/{Screen.width}x{Screen.height}";
            }

            string stamp = CaptureIdentity();
            bool LasersBright() => Array.TrueForAll(requiredBrightLasers,
                beam => beam && beam.Line && beam.Line.enabled && beam.Line.startWidth >= 0.04f);
            void CheckCaptureMoment()
            {
                if (Time.realtimeSinceStartupAsDouble >= _captureDeadline)
                    throw new TimeoutException("Timed out waiting for the screenshot frame: " + fileName);
                if (CaptureIdentity() != stamp) throw new InvalidOperationException(fileName + ": capture identity changed");
            }
            var endOfFrame = new WaitForEndOfFrame();
            do { yield return endOfFrame; } while (requiredBrightLasers != null && !LasersBright());
            CheckCaptureMoment();
            if (checkFraming != null)
            {
                // Inspect and read the SAME completed frame; async CaptureScreenshot can take a later one.
                checkFraming();
                var frame = Require(ScreenCapture.CaptureScreenshotAsTexture(), fileName + " framebuffer");
                try { File.WriteAllBytes(first, frame.EncodeToPNG()); }
                finally { Destroy(frame); }
                // This was a synchronous write; no second frame or retry is needed for stability.
                if (!StandalonePngWriteGate.TryCompletePng(first, w, h, out _, out _))
                    throw new InvalidOperationException(fileName + ": incomplete framebuffer capture");
                File.Move(first, final);
                _report.screenshots.Add(final);
                _pendingCapture = null;
                yield break;
            }
            var gate = new StandalonePngWriteGate(Time.realtimeSinceStartupAsDouble, stamp, w, h, first, retry);
            ScreenCapture.CaptureScreenshot(first);
            yield return null;
            while (Time.realtimeSinceStartupAsDouble < _captureDeadline)
            {
                var decision = gate.Observe(Time.realtimeSinceStartupAsDouble, Time.frameCount, CaptureIdentity());
                if (decision == StandalonePngWriteGate.Decision.Retry)
                {
                    yield return endOfFrame;
                    CheckCaptureMoment();
                    ScreenCapture.CaptureScreenshot(retry);
                }
                else if (decision == StandalonePngWriteGate.Decision.Ready)
                {
                    // Neither asynchronous request writes to the published evidence path.
                    File.Move(gate.ReadyPath, final);
                    _report.screenshots.Add(final);
                    _pendingCapture = null;
                    yield break;
                }
                yield return null;
            }
            Fail("Screenshot did not complete before its deadline: " + fileName);
        }

        private void RecordFloorVisit(int floor)
        {
            if (!_report.floorsVisited.Contains(floor)) _report.floorsVisited.Add(floor);
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
        }

        private static Button FindUniqueActiveButton(string name)
        {
            if (GameUIManager.Instance == null) return null;
            Button found = null;
            foreach (var btn in GameUIManager.Instance.GetComponentsInChildren<Button>(false))
            {
                if (!btn || btn.name != name) continue;
                if (found != null) throw new InvalidOperationException("Ambiguous active button: " + name);
                found = btn;
            }
            return found;
        }

        private static T Require<T>(T value, string name) where T : UnityEngine.Object
        {
            if (!value) throw new InvalidOperationException(name + " is missing or was destroyed");
            return value;
        }

        private static string ReadUiText(GameUIManager ui, string objectName)
        {
            if (ui == null) return "";
            foreach (var txt in ui.GetComponentsInChildren<Text>(true))
                if (txt.name == objectName) return txt.text ?? "";
            return "";
        }

        private static string ReadConsolePillText(DeveloperConsoleController dc)
        {
            if (dc == null) return "";
            foreach (var txt in dc.GetComponentsInChildren<Text>(true))
                if (txt.text != null && (txt.text.IndexOf("CHEATS:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         txt.text.IndexOf("ЧИТЫ:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         txt.text.IndexOf("作弊:", StringComparison.OrdinalIgnoreCase) >= 0))
                    return txt.text;
            return "";
        }

        private void Fail(string error)
        {
            if (_finished) return;
            _report.errors.Add(error);
            Finish();
        }

        private void Finish(bool requestQuit = true)
        {
            if (_finished) return;
            _finished = true;
            StopAllCoroutines();
            CloseReviewMix();
            try { GameProfile.ClearAuditData(); }
            catch (Exception ex) { _report.errors.Add("Audit profile cleanup failed: " + ex); }
            _log.Stop();
            _report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
            string healthError = CheckRunHealth();
            if (healthError != null && !_report.errors.Contains(healthError)) _report.errors.Add(healthError);
            string loggedError = _log.FirstError;
            if (loggedError != null && !_report.errors.Contains(loggedError)) _report.errors.Add(loggedError);
            bool pass = _report.errors.Count == 0;
            string suite = _onlyShiftComic ? "SHIFT_COMIC_AUDIT" : _onlyClerk ? "CLERK_AUDIT" : _onlyAct ? "F1_ACT_AUDIT" : _onlyEntry ? "F1_ENTRY_AUDIT" :
                _onlyNonCombatPages ? "NON_COMBAT_UI_AUDIT" : "CAMPAIGN_AUDIT";
            _report.status = suite + (pass ? "_PASS" : "_FAIL");
            var state = GameStateManager.Instance;
            string screen = state != null ? state.CurrentScreen.ToString() : "none";
            _report.error = pass ? "" : string.Join("; ", _report.errors) + $" [scene={SceneManager.GetActiveScene().name}, " +
                $"screen={screen}, capture={_pendingCapture ?? "none"}, " +
                $"screenshots={_report.screenshots.Count}, elapsed={Time.realtimeSinceStartupAsDouble:F1}s]";
            if (!pass) Debug.LogError("[CampaignAudit] " + _report.status + " " + _report.error);
            try
            {
                File.WriteAllText(Path.Combine(_folder, "campaign-audit.json"), JsonUtility.ToJson(_report, true));
                if (pass) Debug.Log("[CampaignAudit] " + _report.status);
            }
            catch (Exception ex)
            {
                pass = false;
                Debug.LogError("[CampaignAudit] Could not write receipt: " + ex.Message);
            }
            if (requestQuit) Application.Quit(pass ? 0 : 12);
        }
    }
}
