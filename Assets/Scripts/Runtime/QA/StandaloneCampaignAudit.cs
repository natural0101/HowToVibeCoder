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
            public bool silentOneShotCleanupVerified;
            public string introChatScreenName = "";
            public List<string> languagesVerified = new List<string>();
            public List<string> nonCombatPagesVerified = new List<string>();
            public bool zhSettingsTabsVisited;
            public bool wardrobeSkinsTabVisited;
            public bool pauseResumeVerified;
            public bool realCombatHitVerified;
            public bool saveLoadRoundtripVerified;
            public List<int> floorsVisited = new List<int>();
            public bool northLiftDoorsOpen;
            public List<string> floorSignsLanguagesVerified = new List<string>();
            public string auditModeNote = "Scene loads, lift rides, interactions and screenshots are exercised directly; equipment, boss defeat, verdicts and floor nodes are fast-forwarded; combat invokes the weapon attack method without mouse input and UI screens are opened directly. Screenshots require visual review; this is not a full combat playthrough.";
            public int liftTransitionsTested;
            public bool liftMotorValidBeforeTransitions;
            public bool liftMotorStillValidAfterTransitions;
            public List<bool> liftMotorHeardPerRide = new List<bool>();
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
            public bool vacuumPresent;
            public bool vacuumMoved;
            public bool vacuumAudioPlaying;
            public List<string> verifiedLiveSfx = new List<string>();
            public bool consoleOpenedAndCommandsRun;
            public List<string> screenshots = new List<string>();
            public List<string> errors = new List<string>();
        }

        // Leave the standalone launcher's 180-second watchdog time to collect the receipt.
        private const double SuiteDeadlineSeconds = 170.0;
        private string _folder;
        private readonly Report _report = new Report();
        private readonly StandaloneAuditLog _log = new StandaloneAuditLog();
        private bool _finished;
        private string _pendingCapture;
        private double _captureDeadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (!GameProfile.IsCampaignAudit) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.FindIndex(args, a => a == "-reviewCampaignSuite");
            if (index < 0 || Array.Exists(args, GameProfile.IsMenuReviewArgument)) return;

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
            StartCoroutine(RunRoutine());
        }

        private void LateUpdate()
        {
            if (_finished) return;
            // Independent of the coroutine: an exception or a missed end-of-frame must still produce a receipt.
            string error = CheckRunHealth();
            if (error != null) Fail(error);
        }

        private string CheckRunHealth()
        {
            _report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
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
            float deadline = Time.realtimeSinceStartup + 90f;
            while (GameStateManager.Instance == null || GameUIManager.Instance == null)
            {
                if (Time.realtimeSinceStartup > deadline) { Fail("Managers failed to initialize"); yield break; }
                yield return null;
            }

            _report.audioListenerVolume = StudioAudioSystem.EnforceReviewSilence();
            _report.audioListenerPaused = AudioListener.pause;
            if (_report.audioListenerVolume != 0f || _report.audioListenerPaused)
            {
                Fail("Expected muted AudioListener for silent audit");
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
            _report.languagesVerified.Add("RU");
            yield return CaptureFrame("exe_main_menu.png", "main_menu");
            if (_finished) yield break;

            var langEnBtn = FindUniqueActiveButton("LangSticker_EN");
            if (langEnBtn == null) { Fail("LangSticker_EN not found"); yield break; }
            langEnBtn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            _report.languagesVerified.Add("EN");
            yield return CaptureFrame("exe_menu_en.png", "menu_en");
            if (_finished) yield break;

            var langZhBtn = FindUniqueActiveButton("LangSticker_ZH");
            if (langZhBtn == null) { Fail("LangSticker_ZH not found"); yield break; }
            langZhBtn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            _report.languagesVerified.Add("ZH");
            yield return CaptureFrame("exe_menu_zh.png", "menu_zh");
            if (_finished) yield break;

            // Open Settings in ZH and cycle all 4 tabs
            var settingsBtnZh = FindUniqueActiveButton("Btn_Settings");
            if (settingsBtnZh != null)
            {
                settingsBtnZh.onClick.Invoke();
                yield return WaitSeconds(0.5f);
                yield return CaptureFrame("exe_settings_zh.png", "settings_zh");
                if (_finished) yield break;
                string[] zhSettingsFiles = { "exe_settings_video_zh.png", "exe_settings_controls_zh.png", "exe_settings_lan_zh.png" };
                for (int t = 1; t <= 3; t++)
                {
                    var tab = FindUniqueActiveButton("FolderTab_" + t);
                    if (tab == null) { Fail("Missing Chinese settings tab " + t); yield break; }
                    tab.onClick.Invoke();
                    yield return WaitSeconds(0.25f);
                    yield return CaptureFrame(zhSettingsFiles[t - 1], "settings_zh_tab_" + t);
                    if (_finished) yield break;
                }
                _report.zhSettingsTabsVisited = true;
                var settingsDoneZh = FindUniqueActiveButton("Btn_SettingsDone");
                if (settingsDoneZh != null) settingsDoneZh.onClick.Invoke();
                yield return WaitSeconds(0.4f);
            }

            langEnBtn = FindUniqueActiveButton("LangSticker_EN");
            if (langEnBtn == null) { Fail("LangSticker_EN not found for settings"); yield break; }
            langEnBtn.onClick.Invoke();
            yield return WaitSeconds(0.4f);
            var settingsBtnEn = FindUniqueActiveButton("Btn_Settings");
            if (settingsBtnEn == null) { Fail("English settings button missing"); yield break; }
            settingsBtnEn.onClick.Invoke();
            yield return WaitSeconds(0.5f);
            yield return CaptureFrame("exe_settings_en.png", "settings_en");
            if (_finished) yield break;
            string[] enSettingsFiles = { "exe_settings_video_en.png", "exe_settings_controls_en.png", "exe_settings_lan_en.png" };
            for (int t = 1; t <= 3; t++)
            {
                var tab = FindUniqueActiveButton("FolderTab_" + t);
                if (tab == null) { Fail("Missing English settings tab " + t); yield break; }
                tab.onClick.Invoke();
                yield return WaitSeconds(0.3f);
                yield return CaptureFrame(enSettingsFiles[t - 1], "settings_en_tab_" + t);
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
            yield return CaptureFrame("exe_settings.png", "settings");
            if (_finished) yield break;
            string[] settingsFiles = { "exe_settings_video.png", "exe_settings_controls.png", "exe_settings_lan.png" };
            for (int t = 1; t <= 3; t++)
            {
                var tab = FindUniqueActiveButton("FolderTab_" + t);
                if (tab == null) { Fail("Missing settings tab " + t); yield break; }
                tab.onClick.Invoke();
                yield return WaitSeconds(0.3f);
                string[] pages = { "Page_Video", "Page_LangControls", "Page_Coop" };
                bool visible = false;
                foreach (var node in GameUIManager.Instance.GetComponentsInChildren<Transform>(false))
                    if (node.name == pages[t - 1]) { visible = true; break; }
                if (!visible) { Fail("Settings page not active: " + pages[t - 1]); yield break; }
                yield return CaptureFrame(settingsFiles[t - 1], "settings_tab_" + t);
                if (_finished) yield break;
            }
            var settingsDone = FindUniqueActiveButton("Btn_SettingsDone");
            if (settingsDone != null) settingsDone.onClick.Invoke();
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
            if (wardrobeDone != null) wardrobeDone.onClick.Invoke();
            yield return WaitSeconds(0.4f);

            // 2. Click real Btn_Play -> Wait past Eyecatch (2.2s) into real Screen_IntroComic
            var gsm = GameStateManager.Instance;
            var playBtn = FindUniqueActiveButton("Btn_Play");
            if (playBtn == null) { Fail("Btn_Play not found on MainMenu"); yield break; }
            playBtn.onClick.Invoke();

            float introWaitDeadline = Time.realtimeSinceStartup + 8f;
            while (gsm.CurrentScreen != GameScreen.IntroComic && Time.realtimeSinceStartup < introWaitDeadline)
                yield return null;
            _report.introChatScreenName = gsm.CurrentScreen.ToString();
            if (gsm.CurrentScreen != GameScreen.IntroComic)
            {
                Fail("Expected GameScreen.IntroComic after Eyecatch, got " + gsm.CurrentScreen);
                yield break;
            }
            yield return WaitSeconds(1.8f);
            yield return CaptureScreenAcrossLocales("exe_intro_chat", "intro_chat", 1.8f);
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
            float loadDeadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < loadDeadline &&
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

            var extraScreens = new[]
            {
                (screen: GameScreen.SlotMachine, baseName: "exe_slots_777", identity: "screen_SlotMachine"),
                (screen: GameScreen.SolderingMinigame, baseName: "exe_solder_minigame", identity: "screen_SolderingMinigame")
            };
            foreach (var item in extraScreens)
            {
                gsm.SetScreen(item.screen);
                yield return WaitSeconds(0.35f);
                yield return CaptureScreenAcrossLocales(item.baseName, item.identity, 0.35f);
                if (_finished) yield break;
                gsm.SetScreen(GameScreen.Playing);
                yield return null;
            }
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SolderingIron);
            gsm.HasElevatorKeycard = true;
            gsm.OnElevatorRepair();
            WeaponSystem.Instance?.Equip(WeaponType.SolderingIron);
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
            yield return CaptureFrame("exe_floor1_playing.png", "floor1_playing");
            if (_finished) yield break;

            gsm.SetScreen(GameScreen.Pause);
            yield return WaitSeconds(0.4f);
            yield return CaptureScreenAcrossLocales("exe_pause", "pause", 0.35f);
            if (_finished) yield break;
            var resumeBtn = FindUniqueActiveButton("Btn_Resume");
            if (resumeBtn != null)
            {
                resumeBtn.onClick.Invoke();
                yield return WaitSeconds(0.35f);
                _report.pauseResumeVerified = gsm.CurrentScreen == GameScreen.Playing;
            }

            var doorField = typeof(ElevatorBossController).GetField("_doorOpenT", BindingFlags.Instance | BindingFlags.NonPublic);
            float doorDeadline = Time.realtimeSinceStartup + 5f;
            while (doorField != null && (float)doorField.GetValue(boss) < 0.9f && Time.realtimeSinceStartup < doorDeadline)
                yield return null;
            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (doorField == null || (float)doorField.GetValue(boss) < 0.9f || hall == null || HasLiftObstacles(hall.transform))
            { Fail("North lift did not open cleanly or repair obstacles remain"); yield break; }
            _report.northLiftDoorsOpen = true;
            Vector3 doorCenter = (boss.NorthDoorLeft.position + boss.NorthDoorRight.position) * 0.5f;
            AimPlayerAt(PlayerFPSController.Instance, new Vector3(doorCenter.x, 0.05f, doorCenter.z - 4.2f), new Vector3(doorCenter.x, 1.45f, doorCenter.z));
            yield return WaitSeconds(0.5f);
            yield return CaptureFrame("exe_floor1_north_lift_open.png", "floor1_north_lift_open");
            if (_finished) yield break;

            // 4. Ride real CampaignLiftTransition to Floor 2 and verify lift motor audio plays
            yield return RideLiftToFloor(2);
            if (_finished) yield break;
            RecordFloorVisit(2);
            yield return WaitSeconds(1.2f);

            var floor2Ui = GameUIManager.Instance;
            _report.floor2ObjectiveTitle = ReadUiText(floor2Ui, "ObjTitle");
            _report.floor2ObjectiveText = ReadUiText(floor2Ui, "ObjNextStep");
            _report.floor2WeaponText = ReadUiText(floor2Ui, "HudWeapon");

            if (_report.floor2ObjectiveTitle.IndexOf("2", StringComparison.OrdinalIgnoreCase) < 0)
                _report.errors.Add("Floor 2 HUD title unexpected: " + _report.floor2ObjectiveTitle);

            yield return CaptureFrame("exe_floor2_playing.png", "floor2_playing");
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
            var f2Dir = Floor2Director.Instance;
            if (f2Dir != null)
            {
                f2Dir.Briefing();
                yield return WaitSeconds(0.25f);
                _report.floor2ObjectiveAfterBriefing = ReadUiText(floor2Ui, "ObjNextStep");

                f2Dir.CompleteNode(0);
                f2Dir.CompleteNode(1);
                f2Dir.CompleteNode(2);
                yield return WaitSeconds(0.25f);
                _report.floor2ObjectiveAfterNodes = ReadUiText(floor2Ui, "ObjNextStep");
            }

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
                _report.vacuumMoved = Vector3.Distance(beforePos, vacuum.transform.position) > 0.01f;
                vacuumTarget = vacuum.transform.position + Vector3.up * 0.12f;
                vacuumFeet = vacuum.transform.position + new Vector3(0f, 0f, 2.5f);
                vacuumFeet.y = 0.05f;
                AimPlayerAt(PlayerFPSController.Instance, vacuumFeet, vacuumTarget);
                yield return null;
                yield return null;
                yield return CaptureFrame("exe_floor2_vacuum.png", "floor2_vacuum");
                if (_finished) yield break;
            }

            var middleBowl = GameObject.Find("WC_ToiletBowl_1");
            var flush = middleBowl != null ? middleBowl.GetComponent<Floor2ToiletFlush>() : null;
            var stallPivot = GameObject.Find("WC_StallDoorPivot_1");
            var stall = stallPivot != null ? stallPivot.GetComponentInChildren<Floor2StallDoor>() : null;
            if (flush == null || stall == null) { Fail("Middle restroom toilet or stall missing"); yield break; }
            if (!stall.IsOpen) stall.Interact(PlayerFPSController.Instance.gameObject);
            yield return WaitSeconds(0.8f);
            if (Mathf.Abs(Mathf.DeltaAngle(0f, stallPivot.transform.localEulerAngles.y)) <= 75f)
            { Fail("Middle stall did not swing wide open"); yield break; }
            var toiletPlayer = PlayerFPSController.Instance;
            var bowlCollider = middleBowl.GetComponentInChildren<Collider>();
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
                AimPlayerAt(toiletPlayer, toiletFeet, bowlCollider.bounds.center);
                yield return null;
                yield return null;
                if (ReferenceEquals(toiletPlayer.CurrentInteractable, flush) && toiletPlayer.CurrentPromptText.Contains("[E]"))
                { toiletVisible = true; break; }
            }
            if (!toiletVisible) { Fail("Toilet or flush prompt obstructed"); yield break; }
            yield return CaptureFrame("exe_floor2_restroom.png", "floor2_restroom");
            if (_finished) yield break;
            if (flush != null && toiletPlayer != null)
            {
                flush.Interact(PlayerFPSController.Instance.gameObject);
                _report.toiletFlushed = flush.FlushCount > 0;
                _report.toiletFlushCount = flush.FlushCount;
                yield return WaitForAudioClip("SFX/toilet_flush", "toilet_flush", 0.5f, played => _report.toiletFlushAudioPlaying = played);
                if (_report.toiletFlushAudioPlaying) _report.verifiedLiveSfx.Add("toilet_flush");
            }

            yield return WaitSeconds(4f); // flush banner must expire before other frames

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
                ("footstep_marble_1", "footstep_marble_1")
            };
            foreach (var (triggerKey, expectedClipName) in sfxChecks)
            {
                StudioAudioSystem.Instance?.PlaySfx(triggerKey, 0.45f, 1.0f);
                bool okSfx = false;
                yield return WaitForAudioClip("SFX/" + expectedClipName, expectedClipName, 0.5f, p => okSfx = p);
                if (okSfx) _report.verifiedLiveSfx.Add(triggerKey);
                else _report.errors.Add("Live AudioSource did not play " + triggerKey);
            }

            // Isolated console capture -> turn cheats back OFF afterward!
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
            yield return WaitSeconds(0.25f);
            _report.consoleStatusPillText = ReadConsolePillText(dc);
            yield return CaptureFrame("exe_floor2_hud_console.png", "floor2_console");
            if (_finished) yield break;
            foreach (var language in new[] { LocalizationDB.LangEn, LocalizationDB.LangZh })
            {
                LocalizationDB.SetLanguage(language);
                dc.ExecuteCommand("help");
                dc.ExecuteCommand("sv_cheats 1");
                yield return WaitSeconds(0.3f);
                if (language == LocalizationDB.LangZh && !ReadConsolePillText(dc).Contains("第2层：人事"))
                    _report.errors.Add("ZH console status pill is missing 第2层：人事");
                yield return CaptureFrame(language == LocalizationDB.LangEn ? "exe_floor2_hud_console_en.png" : "exe_floor2_hud_console_zh.png", "floor2_console_" + language);
                if (_finished) yield break;
            }
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            dc.ExecuteCommand("noclip");
            dc.ExecuteCommand("god");
            dc.ExecuteCommand("sv_cheats 0");
            dc.SetConsoleOpen(false);
            yield return WaitSeconds(0.25f);

            // Live Floor 2 rooms with HUD
            if (PlayerFPSController.Instance != null)
            {
                yield return WaitSeconds(4f); // let the restroom banner expire before the kitchen frame
                AimPlayerAt(PlayerFPSController.Instance, new Vector3(14.3f, 0.05f, 9.9f), new Vector3(20.2f, 1.15f, 15.8f));
                yield return WaitSeconds(0.3f);
                yield return CaptureFrame("exe_floor2_kitchen.png", "floor2_kitchen");
                if (_finished) yield break;

            }

            yield return CaptureSign("F2_RetroPrompt", "en", "F2:EN", "exe_floor2_signs_en.png");
            if (_finished) yield break;
            yield return CaptureSign("F2_RetroPrompt", "zh", "F2:ZH", "exe_floor2_signs_zh.png");
            if (_finished) yield break;
            yield return CaptureSign("F2_PitchLabel", "ru", "F2:RU", "exe_floor2_pitch_ru.png");
            if (_finished) yield break;
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            // 6. Ride second lift to Floor 3
            if (f2Dir != null) f2Dir.Verdict = 1;
            yield return RideLiftToFloor(3);
            if (_finished) yield break;
            RecordFloorVisit(3);
            yield return WaitSeconds(1.2f);
            var station3 = FindFirstObjectByType<Floor3Station>();
            if (station3 == null || !station3.CanInteract()) { Fail("Floor 3 active station missing"); yield break; }
            yield return CaptureSign("F3_Trading", "ru", "F3:RU", "exe_floor3_playing.png");
            if (_finished) yield break;
            yield return CaptureSign("F3_Trading", "en", "F3:EN", "exe_floor3_signs_en.png");
            if (_finished) yield break;
            yield return CaptureSign("F3_Trading", "zh", "F3:ZH", "exe_floor3_signs_zh.png");
            if (_finished) yield break;
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            // 7. Ride third lift to Floor 4
            var f3Dir = Floor3Director.Instance;
            if (f3Dir != null) f3Dir.Verdict = 1;
            yield return RideLiftToFloor(4);
            if (_finished) yield break;
            RecordFloorVisit(4);
            yield return WaitSeconds(1.2f);
            var station4 = FindFirstObjectByType<Floor4Station>();
            var player4 = PlayerFPSController.Instance;
            F4LaserHazard laser = null;
            Vector3 beamMidpoint = default;
            Vector3 laserFeet = default;
            bool clearLaserView = false;
            bool anyBrightLaser = false;
            float laserDeadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < laserDeadline && !clearLaserView)
            {
                foreach (var candidate in FindObjectsByType<F4LaserHazard>(FindObjectsSortMode.None))
                {
                    if (candidate == null || candidate.Line == null || !candidate.Line.enabled || candidate.Line.startWidth < 0.04f
                        || candidate.BeamStart == null || candidate.BeamEnd == null)
                        continue;

                    anyBrightLaser = true;
                    Vector3 mid = (candidate.BeamStart.position + candidate.BeamEnd.position) * 0.5f;
                    Vector3 dir = candidate.BeamEnd.position - candidate.BeamStart.position;
                    Vector3 perp = Vector3.Cross(Vector3.up, dir).normalized;
                    if (perp.sqrMagnitude < 0.01f) perp = Vector3.forward;

                    foreach (float side in new[] { 1f, -1f })
                    {
                        foreach (float dist in new[] { 3.6f, 2.8f })
                        {
                            foreach (float lateral in new[] { 0f, 1.8f, -1.8f })
                            {
                                Vector3 feet = mid + perp * (side * dist) + dir.normalized * lateral;
                                feet.y = 0.05f;
                                Vector3 eyePos = feet + Vector3.up * 1.66f;
                                if (Physics.Linecast(eyePos, mid, ~0, QueryTriggerInteraction.Ignore)) continue;
                                laser = candidate;
                                beamMidpoint = mid;
                                laserFeet = feet;
                                clearLaserView = true;
                                break;
                            }
                            if (clearLaserView) break;
                        }
                        if (clearLaserView) break;
                    }
                    if (clearLaserView) break;
                }
                if (!clearLaserView) yield return null;
            }
            if (station4 == null || !station4.CanInteract() || !anyBrightLaser)
            { Fail("Floor 4 station or active laser missing"); yield break; }
            if (!clearLaserView) { Fail("No unobstructed Floor 4 laser viewpoint"); yield break; }
            AimPlayerAt(player4, laserFeet, beamMidpoint);
            yield return null;
            yield return CaptureFrame("exe_floor4_playing.png", "floor4_playing", laser);
            if (_finished) yield break;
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

            gsm = GameStateManager.Instance;
            gsm.SetScreen(GameScreen.Victory);
            yield return WaitSeconds(0.4f);
            yield return CaptureScreenAcrossLocales("exe_victory", "victory", 0.4f);
            if (_finished) yield break;
            gsm.SetScreen(GameScreen.Playing);
            yield return null;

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
            string original = text.text;
            LocalizationDB.SetLanguage(language);
            yield return WaitSeconds(0.5f);
            if (string.IsNullOrWhiteSpace(text.text) || (language != LocalizationDB.LangRu && text.text == original))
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
            feet.y = target.y < 0f ? player.transform.position.y : 0.05f;
            Vector3 aimTarget = target - Vector3.up * (isExitBlade ? 0.42f : (target.y > 2.3f ? 0.45f : 0f));
            AimPlayerAt(player, feet, aimTarget);
            yield return WaitSeconds(0.4f);
            yield return CaptureFrame(file, label);
            if (!_finished) _report.floorSignsLanguagesVerified.Add(label);
        }

        private IEnumerator CaptureWardrobeLocale(string language, string suffix)
        {
            if (!string.Equals(LocalizationDB.CurrentLanguage, language, StringComparison.OrdinalIgnoreCase))
            {
                LocalizationDB.SetLanguage(language);
                yield return WaitSeconds(0.45f);
            }
            yield return CaptureFrame("exe_wardrobe" + suffix + ".png", "wardrobe" + suffix);
            if (_finished) yield break;

            var skinsTab = FindUniqueActiveButton("WardrobeTab_1");
            if (skinsTab == null) { Fail("WardrobeTab_1 not found" + suffix); yield break; }
            skinsTab.onClick.Invoke();
            yield return WaitSeconds(0.4f);
            _report.wardrobeSkinsTabVisited = true;
            yield return CaptureFrame("exe_wardrobe_skins" + suffix + ".png", "wardrobe_skins" + suffix);
            if (_finished) yield break;

            var lookTab = FindUniqueActiveButton("WardrobeTab_0");
            if (lookTab != null) lookTab.onClick.Invoke();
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
            if (!panel || !heading || heading.text != title || LocalizationDB.CurrentLanguage != locale ||
                GameStateManager.Instance.CurrentScreen != screen || (activePage != null && heading.transform.parent.name != activePage))
            {
                Fail(id + ": expected active page and localized heading " + title);
                yield break;
            }
            int errorsBefore = _report.errors.Count;
            CheckPageText(panel.transform, page, locale, ruLabels);
            // Write evidence even for a rejected layout; never mark that page as verified.
            yield return CaptureFrame("exe_" + id + ".png", id, expectedPanel: heading.gameObject);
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
                for (var node = label.transform.parent; node != panel; node = node.parent)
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

        private IEnumerator CaptureShopAllTabsAndLocales(GameStateManager gsm)
        {
            string[] shopTabSuffixes = { "", "_upgrades", "_oc", "_badges" };

            gsm.SetScreen(GameScreen.Shop);
            yield return WaitSeconds(0.35f);
            foreach (var entry in AuditLocales)
            {
                if (!string.Equals(LocalizationDB.CurrentLanguage, entry.lang, StringComparison.OrdinalIgnoreCase))
                {
                    LocalizationDB.SetLanguage(entry.lang);
                    yield return WaitSeconds(0.35f);
                }
                for (int tab = 0; tab < shopTabSuffixes.Length; tab++)
                {
                    var tabBtn = FindUniqueActiveButton("CatalogTab_" + tab);
                    if (tabBtn == null) { Fail("Missing CatalogTab_" + tab + entry.suffix); yield break; }
                    tabBtn.onClick.Invoke();
                    yield return WaitSeconds(0.3f);
                    yield return CaptureFrame("exe_arsenal" + shopTabSuffixes[tab] + entry.suffix + ".png", "screen_Shop" + shopTabSuffixes[tab] + entry.suffix);
                    if (_finished) yield break;
                }
            }
            var resetShopTab = FindUniqueActiveButton("CatalogTab_0");
            if (resetShopTab != null) resetShopTab.onClick.Invoke();
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            yield return WaitSeconds(0.2f);
            gsm.SetScreen(GameScreen.Playing);
            yield return null;
        }

        private IEnumerator CaptureScreenAcrossLocales(string baseFileName, string identityPrefix, float settleSeconds)
        {
            foreach (var entry in AuditLocales)
            {
                if (!string.Equals(LocalizationDB.CurrentLanguage, entry.lang, StringComparison.OrdinalIgnoreCase))
                {
                    LocalizationDB.SetLanguage(entry.lang);
                    yield return WaitSeconds(settleSeconds);
                }
                yield return CaptureFrame(baseFileName + entry.suffix + ".png", identityPrefix + entry.suffix);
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
            var clip = GameAssetRegistry.Instance?.GetAudio("SFX/glass_break");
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
            if (spatial.clip != null)
            {
                Fail("Stopped spatial one-shot retained its clip after the next update");
                yield break;
            }
            float deadline = Time.realtimeSinceStartup + clip.length + 1f;
            while (flat.clip != null && Time.realtimeSinceStartup < deadline) yield return null;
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
            float timeout = Time.realtimeSinceStartup + 25f;
            while (CampaignLiftTransition.IsActive)
            {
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
                if (Time.realtimeSinceStartup > timeout)
                {
                    _report.liftMotorHeardPerRide.Add(heardThisRide);
                    Fail("Lift transition to Floor " + targetFloor + " timed out");
                    yield break;
                }
                yield return null;
            }
            _report.liftMotorHeardPerRide.Add(heardThisRide);
            yield return null;
            if (GameStateManager.Instance == null || GameStateManager.Instance.CurrentFloor != targetFloor)
            {
                Fail("Expected floor " + targetFloor + " after lift transition");
            }
        }

        private static IEnumerator WaitForAudioClip(string registryKey, string shortName, float maxSeconds, Action<bool> onResult)
        {
            var clip = GameAssetRegistry.Instance != null ? GameAssetRegistry.Instance.GetAudio(registryKey) : null;
            float until = Time.realtimeSinceStartup + maxSeconds;
            while (Time.realtimeSinceStartup < until)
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

            var attackMethod = typeof(WeaponSystem).GetMethod("ExecutePrimaryAttack", BindingFlags.NonPublic | BindingFlags.Instance);
            var cooldownField = typeof(WeaponSystem).GetField("_attackCooldown", BindingFlags.NonPublic | BindingFlags.Instance);
            if (attackMethod == null) yield break;

            foreach (var target in FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
            {
                if (target == null || !target.gameObject.activeInHierarchy || target.Health <= 1f || target.IsSlacking ||
                    target.State == CoderAIState.Subdued || target.State == CoderAIState.Carried || target.State == CoderAIState.SeatedAtDesk)
                    continue;

                yield return TryVerifyHitOnTarget(target, () => target != null ? target.Health : 0f, attacker, attackMethod, cooldownField, player, gsm);
                if (_report.realCombatHitVerified) yield break;
            }

            foreach (var emp in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
            {
                if (emp == null || !emp.gameObject.activeInHierarchy || emp.Resolved || emp.Subdued || emp.CameraHidden || emp.Health <= 1f)
                    continue;

                yield return TryVerifyHitOnTarget(emp, () => emp != null ? emp.Health : 0f, attacker, attackMethod, cooldownField, player, gsm);
                if (_report.realCombatHitVerified) yield break;
            }
        }

        private IEnumerator TryVerifyHitOnTarget(
            Component target,
            Func<float> readHealth,
            WeaponSystem attacker,
            MethodInfo attackMethod,
            FieldInfo cooldownField,
            PlayerFPSController player,
            GameStateManager gsm)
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
                    attacker.Equip(WeaponType.BareHands);
                    cooldownField?.SetValue(attacker, 0f);
                    yield return null;
                    yield return null;
                    if (target == null) yield break;

                    float beforeHealth = readHealth();
                    attackMethod.Invoke(attacker, new object[] { gsm });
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
            Vector3 eyePos = feetPos + Vector3.up * 1.66f;
            Vector3 dir = (lookTarget - eyePos).normalized;
            float yaw = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up).eulerAngles.y;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
            player.RestoreSavedPose(feetPos, yaw, pitch, player.Health, player.Stamina);
        }

        private IEnumerator CaptureFrame(string fileName, string identityPrefix, F4LaserHazard requiredBrightLaser = null, GameObject expectedPanel = null)
        {
            _pendingCapture = fileName;
            // Covers both end-of-frame yields, including the first one before the PNG gate starts.
            _captureDeadline = Time.realtimeSinceStartupAsDouble + 8.0;
            string first = Path.Combine(_folder, fileName);
            string retry = Path.Combine(_folder, "retry_" + fileName);
            int w = Screen.width;
            int h = Screen.height;
            if ((w != 1920 || h != 1080) && !(_onlyNonCombatPages && w == 1280 && h == 720))
            { Fail("Unexpected audit capture resolution: " + w + "x" + h); yield break; }
            if (File.Exists(first) || File.Exists(retry)) { Fail("Screenshot already exists: " + fileName); yield break; }
            string stamp = identityPrefix + "/" + SceneManager.GetActiveScene().handle + "/" + w + "x" + h;

            yield return new WaitForEndOfFrame();
            if (requiredBrightLaser != null && (requiredBrightLaser.Line == null || !requiredBrightLaser.Line.enabled || requiredBrightLaser.Line.startWidth < 0.04f))
            {
                Fail("Floor 4 laser left bright phase before capture");
                yield break;
            }
            ScreenCapture.CaptureScreenshot(first);
            var gate = new StandalonePngWriteGate(Time.realtimeSinceStartup, stamp, w, h, first, retry);
            while (true)
            {
                yield return null;
                if (!ReferenceEquals(expectedPanel, null) && (!expectedPanel || !expectedPanel.activeInHierarchy))
                { Fail("Page changed during capture: " + fileName); yield break; }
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
                    if (requiredBrightLaser != null && (requiredBrightLaser.Line == null || !requiredBrightLaser.Line.enabled || requiredBrightLaser.Line.startWidth < 0.04f))
                    {
                        Fail("Floor 4 laser left bright phase before retry capture");
                        yield break;
                    }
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
                    _pendingCapture = null;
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
            try { GameProfile.ClearAuditData(); }
            catch (Exception ex) { _report.errors.Add("Audit profile cleanup failed: " + ex); }
            _log.Stop();
            string healthError = CheckRunHealth();
            if (healthError != null && !_report.errors.Contains(healthError)) _report.errors.Add(healthError);
            string loggedError = _log.FirstError;
            if (loggedError != null && !_report.errors.Contains(loggedError)) _report.errors.Add(loggedError);
            bool pass = _report.errors.Count == 0;
            string suite = _onlyNonCombatPages ? "NON_COMBAT_UI_AUDIT" : "CAMPAIGN_AUDIT";
            _report.status = suite + (pass ? "_PASS" : "_FAIL");
            _report.error = pass ? "" : string.Join("; ", _report.errors) + $" [scene={SceneManager.GetActiveScene().name}, " +
                $"screen={GameStateManager.Instance?.CurrentScreen}, capture={_pendingCapture ?? "none"}, " +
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
