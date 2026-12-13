// Opt-in 30fps silent video frame capture of the Floor 2 Plunger + Claude-Crab encounter.
// Runs ONLY when HTVC_AGENT_REVIEW=1 and CLI arg -captureClaudeCrabVideo <outDir> is provided.
// Strictly enforces AudioListener.volume = 0f; audio foley is mixed offline via ffmpeg.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.QA
{
    [DefaultExecutionOrder(32010)]
    public sealed class StandaloneClaudeCrabVideoCapture : MonoBehaviour
    {
        private string _outDir;
        private readonly List<(string tag, float sec)> _events = new List<(string, float)>();
        private int _frameIndex;
        private bool _recordingFrames;
        private bool _done;
        private const int CaptureFps = 30;
        private Texture2D _readTex;
#if ENABLE_INPUT_SYSTEM
        private InputSettings.BackgroundBehavior _prevBgBehavior;
        private bool _hasPrevBgBehavior;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1") return;
            var args = Environment.GetCommandLineArgs();
            int idx = Array.FindIndex(args, a => a == "-captureClaudeCrabVideo");
            if (idx < 0 || idx + 1 >= args.Length) return;

            StudioAudioSystem.EnforceReviewSilence();
            string outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(outDir);

            var go = new GameObject("StandaloneClaudeCrabVideoCapture");
            DontDestroyOnLoad(go);
            go.AddComponent<StandaloneClaudeCrabVideoCapture>()._outDir = outDir;
        }

        private void Start()
        {
            StudioAudioSystem.EnforceReviewSilence();
            StartCoroutine(RunRoutine());
        }

        private void OnDestroy()
        {
            Time.captureFramerate = 0;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState());
            if (_hasPrevBgBehavior) InputSystem.settings.backgroundBehavior = _prevBgBehavior;
#endif
            if (_readTex != null) Destroy(_readTex);
        }

        private IEnumerator RunRoutine()
        {
            yield return null;
            StudioAudioSystem.EnforceReviewSilence();
            LocalizationDB.SetLanguage("ru");

            var gsm = GameStateManager.Instance;
            float waitGsm = 0f;
            while (gsm == null && waitGsm < 5f)
            {
                waitGsm += Time.unscaledDeltaTime;
                gsm = GameStateManager.Instance;
                yield return null;
            }
            if (gsm == null)
            {
                Abort("GameStateManager missing");
                yield break;
            }

            gsm.StartNewShift(skipIntroComic: true);
            yield return WaitSeconds(0.30f);
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.Belt) | (1 << (int)WeaponType.SolderingIron);
            gsm.HasElevatorKeycard = true;
            gsm.OnElevatorRepair();
            var boss = HowToVibeCoder.Entities.ElevatorBossController.Instance;
            if (boss != null)
            {
                var enc = boss.CaptureState();
                enc.State = HowToVibeCoder.Entities.ElevatorBossState.Defeated;
                enc.Hp = 0f;
                boss.RestoreState(enc);
            }
            gsm.BossDefeated = true;
            gsm.IsFloor2Unlocked = true;
            gsm.ApplyBossVerdict(AgentVerdict.Contained);
            gsm.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(0.25f);

            if (!CampaignLiftTransition.TryBegin(2))
            {
                GameSaveSystem.CanTravelToFloor(2, out string reason);
                Abort("CampaignLiftTransition.TryBegin(2) returned false: " + (reason ?? GameSaveSystem.TravelFailureReason ?? "unknown"));
                yield break;
            }
            float loadWait = 0f;
            while (CampaignLiftTransition.IsActive && loadWait < CampaignLiftTransition.ReviewTimeout)
            {
                loadWait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return WaitSeconds(0.45f);
            StudioAudioSystem.EnforceReviewSilence();
            if (SceneManager.GetActiveScene().name != "Floor2_HR")
            {
                Abort("Expected Floor2_HR scene, got " + SceneManager.GetActiveScene().name + " reason=" + (GameSaveSystem.TravelFailureReason ?? "none"));
                yield break;
            }
            gsm = GameStateManager.Instance;
            if (gsm == null)
            {
                Abort("Floor 2 GameStateManager missing after scene load");
                yield break;
            }

            Floor2PlungerPickup.ResetForNewAttempt();
            var bowl = GameObject.Find("WC_ToiletBowl_1");
            var flush = bowl != null ? bowl.GetComponent<Floor2ToiletFlush>() : null;
            var crabToilet = bowl != null ? bowl.GetComponent<Floor2ClaudeCrabToilet>() : null;
            var stallPivot = GameObject.Find("WC_StallDoorPivot_1");
            var stallDoor = stallPivot != null ? stallPivot.GetComponentInChildren<Floor2StallDoor>() : null;
            var pickup = Floor2PlungerPickup.Instance;
            var player = PlayerFPSController.Instance;

            if (flush == null || crabToilet == null || stallDoor == null || pickup == null || player == null)
            {
                Abort("Missing Floor 2 restroom encounter objects");
                yield break;
            }

            var stallPivot0 = GameObject.Find("WC_StallDoorPivot_0");
            var stallDoor0 = stallPivot0 != null ? stallPivot0.GetComponentInChildren<Floor2StallDoor>() : null;
            var bowl0 = GameObject.Find("WC_ToiletBowl_0");
            var flush0 = bowl0 != null ? bowl0.GetComponent<Floor2ToiletFlush>() : null;

            // Ensure Stall 0 & Stall 1 doors swing wide open cleanly before recording starts
            if (stallDoor0 != null && !stallDoor0.IsOpen) stallDoor0.Interact(player.gameObject);
            if (!stallDoor.IsOpen) stallDoor.Interact(player.gameObject);
            yield return WaitSeconds(0.95f);

            var pickupCollider = pickup.GetComponentInChildren<Collider>();
            Vector3 pickupAim = pickupCollider != null ? pickupCollider.bounds.center : pickup.transform.position + Vector3.up * 0.34f;
            var bowlCollider = bowl.GetComponentInChildren<Collider>();
            Vector3 bowlAim = bowlCollider != null ? bowlCollider.bounds.center : bowl.transform.position + new Vector3(0.05f, 0.30f, 0f);

            // Prepare Belt weapon & InputSystem devices cleanly for the encounter
            var weaponSys = WeaponSystem.Instance;
            if (weaponSys == null)
            {
                Abort("WeaponSystem missing");
                yield break;
            }
            weaponSys.Equip(WeaponType.Belt);

#if ENABLE_INPUT_SYSTEM
            _prevBgBehavior = InputSystem.settings.backgroundBehavior;
            _hasPrevBgBehavior = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            void ReleaseInputs()
            {
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
            }
            IEnumerator ClickPrimary(string hitTag = null)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
                if (hitTag != null) LogEvent(hitTag, 1);
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
            }
#else
            void ReleaseInputs() { }
            IEnumerator ClickPrimary(string hitTag = null)
            {
                var m = typeof(WeaponSystem).GetMethod("ExecutePrimaryAttack", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(GameStateManager) }, null);
                if (hitTag != null) LogEvent(hitTag);
                m?.Invoke(weaponSys, new object[] { gsm });
                yield return null;
            }
#endif

            // Place player at restroom entry facing plunger pickup & open middle stall
            MovePlayerLookAt(player, new Vector3(-7.05f, 0.05f, -9.65f), pickupAim);
            yield return null;
            yield return null;

            // Begin deterministic 30fps frame recording
            Time.captureFramerate = CaptureFps;
            _recordingFrames = true;
            _events.Add(("start", 0f));

            StartCoroutine(RecordEveryFrameRoutine());

            // Phase 1 (0.0 -> 2.1s): Walk to plunger pickup, pause to show [E] badge, then equip 1P right-hand 3D Plunger tool via Key.E
            yield return GlideLook(player,
                new Vector3(-7.05f, 0.05f, -9.65f), new Vector3(-7.75f, 0.05f, -9.45f),
                pickupAim, pickupAim, 1.30f);
            yield return WaitSimSeconds(0.55f);
            bool pickedUp = false;
            yield return InteractViaRaycast(player, pickup, "plunger_pickup", ok => pickedUp = ok);
            if (!pickedUp || !Floor2PlungerPickup.IsPlungerEquipped) { ReleaseInputs(); yield break; }
            LogEvent("plunger_pickup");
            yield return WaitSimSeconds(0.55f);

            // Keep the entire lateral move in the aisle. Both doors swing into the stalls;
            // this line clears the pilasters and preserves a direct ray through each opening.
            float aisleX = stallPivot.transform.position.x + .73f;
            // Phase 1b: Briefly check clear Stall 0 with [E] ("Труба чиста! Засор булькает в средней кабинке.")
            if (bowl0 != null && flush0 != null)
            {
                var bowl0Col = bowl0.GetComponentInChildren<Collider>();
                Vector3 bowl0Aim = bowl0Col != null ? bowl0Col.bounds.center : bowl0.transform.position + Vector3.up * 0.30f;
                Vector3 stall0Cam = new Vector3(aisleX, 0.05f, bowl0Aim.z);
                yield return GlideLook(player, player.transform.position, stall0Cam, pickupAim, bowl0Aim, 1.75f);
                bool plunged0 = false;
                yield return InteractViaRaycast(player, flush0, "stall0_plunge", ok => plunged0 = ok);
                if (!plunged0) { ReleaseInputs(); yield break; }
                LogEvent("stall0_plunge");
                yield return WaitSimSeconds(0.45f);
                pickupAim = bowl0Aim;
            }

            // Phase 2: Carry 1P 3D Plunger (closed right fist!) into open middle stall -> Pump 1 via REAL InputSystem LMB thrust!
            Vector3 stallCamGround = new Vector3(aisleX, 0.05f, bowlAim.z);
            yield return GlideLook(player, player.transform.position, stallCamGround, pickupAim, bowlAim, 1.15f);
            yield return ClickPrimary();
            if (crabToilet.PlungeStage < 1) { ReleaseInputs(); Abort("LMB Plunger thrust failed Pump 1"); yield break; }
            LogEvent("pump_1");
            yield return WaitSimSeconds(0.80f);

            // Phase 3: Pump 2 via REAL InputSystem LMB thrust -> claws & holo-bubble burst out + tug-of-war rattle!
            yield return ClickPrimary();
            if (crabToilet.PlungeStage < 2) { ReleaseInputs(); Abort("LMB Plunger thrust failed Pump 2"); yield break; }
            LogEvent("pump_2_claws");
            yield return WaitSimSeconds(1.30f);

            // Phase 4: Pump 3 yank via REAL InputSystem LMB -> step back to watch leap & aggressive chase/lunge while keeping 3D Plunger in hand!
            Vector3 yankGround = new Vector3(-8.85f, 0.05f, -11.25f);
            yield return GlideLook(player, player.transform.position, yankGround, bowlAim, bowlAim, 0.48f);
            yield return ClickPrimary();
            if (crabToilet.PlungeStage < 3) { ReleaseInputs(); Abort("LMB Plunger thrust failed Pump 3"); yield break; }
            LogEvent("pump_3_erupt");

            Vector3 arenaViewGround = new Vector3(-7.75f, 0.05f, -11.35f);
            float emergeWait = 0f;
            while (crabToilet.SpawnedCrab != null && !crabToilet.SpawnedCrab.HasLanded && emergeWait < 1.2f)
            {
                float backT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(emergeWait / 0.35f));
                Vector3 camGround = Vector3.Lerp(yankGround, arenaViewGround, backT);
                AimPlayerAt(player, camGround, crabToilet.SpawnedCrab.transform.position + Vector3.up * 0.32f);
                emergeWait += Time.deltaTime;
                yield return null;
            }
            LogEvent("crab_land");

            // Watch Claude-Crab actively chase & lunge on the clean tiles (guarantee 1 visible lunge hit so HP dips & heals +15 HP!)
            float scuttleWatch = 0f;
            float hitSettledTime = -1f;
            while (crabToilet.SpawnedCrab != null && scuttleWatch < 2.95f)
            {
                if (player.Health < 100f)
                {
                    if (hitSettledTime < 0f)
                    {
                        hitSettledTime = scuttleWatch;
                        LogEvent("crab_lunge_hit");
                    }
                }
                else
                {
                    AimPlayerAt(player, arenaViewGround, crabToilet.SpawnedCrab.transform.position + Vector3.up * 0.30f);
                }
                if (hitSettledTime >= 0f && scuttleWatch - hitSettledTime >= 0.45f) break;
                scuttleWatch += Time.deltaTime;
                yield return null;
            }
            if (player.Health >= 100f)
            {
                ReleaseInputs();
                Abort("ClaudeCrab lunge did not hit player during video capture");
                yield break;
            }

            // Phase 5: Plunger bash -> Belt [2] -> [B] Plunger toggle -> Crouched Soldering Iron -> CaptureNet finale (+1 frog, +15 HP, $0 cash)!
            var crab = crabToilet.SpawnedCrab;
            if (crab == null || crab.IsDefeated)
            {
                ReleaseInputs();
                Abort("ClaudeCrab missing before combat phase");
                yield break;
            }

            // Hit 1: Direct standing bash with the held 3D Plunger (LMB!)
            Vector3 closePlunger = OffsetFromCrab(crab.transform.position, player.transform.position, 1.15f);
            yield return GlideLook(player, player.transform.position, closePlunger,
                crab.transform.position + Vector3.up * 0.32f, crab.transform.position + Vector3.up * 0.32f, 0.30f);
            int hpBefore1 = crab.Health;
            yield return ClickPrimary("crab_hit_1");
            yield return WaitSimSeconds(0.36f);
            if (crab.Health >= hpBefore1)
            {
                ReleaseInputs();
                Abort($"Plunger LMB Hit 1 did not damage ClaudeCrab (hp={crab.Health})");
                yield break;
            }

            // Show [2] Belt -> [B] back to Plunger -> [3] Soldering Iron + LeftCtrl crouched tick!
            if (!crab.IsDefeated)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit2));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return WaitSimSeconds(0.18f);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.B));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return WaitSimSeconds(0.18f);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit3));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return WaitSimSeconds(0.16f);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftCtrl));
#else
                weaponSys.Equip(WeaponType.SolderingIron);
#endif
                yield return WaitSimSeconds(0.24f);
                Vector3 closeSolder = OffsetFromCrab(crab.transform.position, player.transform.position, 1.03f);
                // Relocate does not read held input. Preserve the stance entered via Ctrl
                // while sampling the dolly; otherwise every pose snaps the eye back to standing.
                bool previousCrouch = player.ReviewForceCrouch;
                player.ReviewForceCrouch = player.IsCrouching;
                yield return GlideLook(player, player.transform.position, closeSolder,
                    crab.transform.position + Vector3.up * 0.30f, crab.transform.position + Vector3.up * 0.30f, 0.24f);
                player.ReviewForceCrouch = previousCrouch;
                int hpBefore2 = crab.Health;
#if ENABLE_INPUT_SYSTEM
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
                LogEvent("crab_hit_2_solder", 1);
#endif
                float sWait = 0f;
                while (!crab.IsDefeated && crab.Health >= hpBefore2 && sWait < 0.70f)
                {
                    sWait += Time.deltaTime;
                    yield return null;
                }
                ReleaseInputs();
                yield return WaitSimSeconds(0.22f);
                if (crab.Health >= hpBefore2)
                {
                    Abort($"Crouched SolderingIron Hit 2 did not damage ClaudeCrab (hp={crab.Health})");
                    yield break;
                }
            }

            // Hit 3: Capture Net [1] finale (+1 rare bug-frog into pocket, +15 HP heal, ZERO fake cash!)
            if (!crab.IsDefeated)
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit1));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
#else
                weaponSys.Equip(WeaponType.CaptureNet);
#endif
                yield return WaitSimSeconds(0.22f);
                Vector3 closeNet = OffsetFromCrab(crab.transform.position, player.transform.position, 1.35f);
                yield return GlideLook(player, player.transform.position, closeNet,
                    crab.transform.position + Vector3.up * 0.32f, crab.transform.position + Vector3.up * 0.32f, 0.28f);

                int cashBefore = gsm.Cash;
                int frogsBefore = gsm.PocketFrogCount;
                yield return ClickPrimary();
                float hit3Wait = 0f;
                while (!crab.IsDefeated && hit3Wait < 0.55f)
                {
                    hit3Wait += Time.deltaTime;
                    yield return null;
                }
                if (!crab.IsDefeated || gsm.Cash - cashBefore != 0 || gsm.PocketFrogCount - frogsBefore != 1)
                {
                    ReleaseInputs();
                    Abort($"CaptureNet finale failed: defeated={crab.IsDefeated}, cashDelta={gsm.Cash - cashBefore}, frogDelta={gsm.PocketFrogCount - frogsBefore}");
                    yield break;
                }
                LogEvent("crab_hit_3");
                LogEvent("crab_defeat");
            }
            Vector3 postCombatLookPos = crab != null ? crab.transform.position + Vector3.up * 0.28f : bowlAim;
            yield return WaitSimSeconds(1.55f);

            // Phase 6: Walk back to Stall 1, show "[E] Смыть унитаз" badge, and flush via real InputSystem Key.E
            yield return GlideLook(player, player.transform.position, stallCamGround, postCombatLookPos, bowlAim, 0.78f);
            yield return WaitSimSeconds(0.32f);
            if (crabToilet.IsEncounterOwningToilet() || !flush.CanInteract())
            {
                ReleaseInputs();
                Abort($"Post-defeat toilet flush locked: owning={crabToilet.IsEncounterOwningToilet()}, canInteract={flush.CanInteract()}");
                yield break;
            }
            bool postFlushed = false;
            yield return InteractViaRaycast(player, flush, "post_defeat_flush", ok => postFlushed = ok);
            if (!postFlushed || flush.FlushCount < 1)
            {
                ReleaseInputs();
                Abort($"Post-defeat flush Key.E failed: postFlushed={postFlushed}, flushCount={flush.FlushCount}");
                yield break;
            }
            LogEvent("post_defeat_flush");
            yield return WaitSimSeconds(0.75f);

            // Phase 7: match cut on the equipped plunger. The WC partition and the
            // glazed meeting room rule out a straight dolly into the central corridor.
#if ENABLE_INPUT_SYSTEM
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.B));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
#else
            Floor2PlungerPickup.SetPlungerEquipped(true);
#endif
            yield return WaitSimSeconds(0.35f);
            MovePlayerLookAt(player, new Vector3(.35f, .05f, -7.25f), new Vector3(-.25f, 1.43f, 5.5f));
            LogEvent("corridor_exit");
            yield return WaitSimSeconds(1.35f);

            ReleaseInputs();
            _recordingFrames = false;
            Time.captureFramerate = 0;
            WriteEventsJson();
            _done = true;

            Debug.Log($"[ClaudeCrabVideo] Captured {_frameIndex} frames into {_outDir} audioListenerVolume={AudioListener.volume:0.0} paused={AudioListener.pause}");
            Application.Quit(0);
        }

        private IEnumerator RecordEveryFrameRoutine()
        {
            while (_recordingFrames && !_done)
            {
                yield return new WaitForEndOfFrame();
                if (!_recordingFrames || _done) yield break;
                int w = Screen.width;
                int h = Screen.height;
                if (_readTex == null || _readTex.width != w || _readTex.height != h)
                {
                    if (_readTex != null) Destroy(_readTex);
                    _readTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                }
                _readTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                _readTex.Apply(false, false);
                byte[] png = _readTex.EncodeToPNG();
                string path = Path.Combine(_outDir, $"frame_{_frameIndex:0000}.png");
                File.WriteAllBytes(path, png);
                _frameIndex++;
            }
        }

        // _frameIndex is the next PNG written at end of frame. Queued device input
        // is consumed in the following update, independently of hit stop / time scale.
        private void LogEvent(string tag, int frameOffset = 0)
        {
            _events.Add((tag, (_frameIndex + frameOffset) / (float)CaptureFps));
        }

        private void WriteEventsJson()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("{\n  \"fps\": ").Append(CaptureFps).Append(",\n  \"frames\": ").Append(_frameIndex).Append(",\n  \"events\": [\n");
            for (int i = 0; i < _events.Count; i++)
            {
                var (tag, sec) = _events[i];
                sb.Append("    {\"tag\": \"").Append(tag).Append("\", \"sec\": ")
                  .Append(sec.ToString("0.000", CultureInfo.InvariantCulture)).Append("}");
                sb.Append(i + 1 < _events.Count ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(_outDir, "events.json"), sb.ToString());
        }

        private static IEnumerator WaitSeconds(float s)
        {
            float e = 0f;
            while (e < s) { e += Time.unscaledDeltaTime; yield return null; }
        }

        private static IEnumerator WaitSimSeconds(float s)
        {
            float e = 0f;
            while (e < s) { e += Time.deltaTime; yield return null; }
        }

        private static void MovePlayerLookAt(PlayerFPSController player, Vector3 groundPos, Vector3 target)
        {
            AimPlayerAt(player, groundPos, target);
        }

        private static void AimPlayerAt(PlayerFPSController player, Vector3 groundPos, Vector3 target)
        {
            float eyeH = player.IsCrouching ? player.CrouchEyeY : player.StandEyeY;
            var eye = groundPos + Vector3.up * eyeH;
            var dir = target - eye;
            var yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var flat = new Vector2(dir.x, dir.z).magnitude;
            var pitch = -Mathf.Atan2(dir.y, Mathf.Max(0.01f, flat)) * Mathf.Rad2Deg;
            player.RestoreSavedPose(groundPos, yaw, pitch, player.Health, player.Stamina);
        }

        private static Vector3 OffsetFromCrab(Vector3 crabPos, Vector3 playerPos, float dist)
        {
            Vector3 away = playerPos - crabPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.right;
            Vector3 pos = crabPos + away.normalized * dist;
            pos.y = 0.05f;
            pos.x = Mathf.Clamp(pos.x, -9.34f, -6.25f);
            pos.z = Mathf.Clamp(pos.z, -13.35f, -8.3f);
            return pos;
        }

        private IEnumerator InteractViaRaycast(PlayerFPSController player, IInteractable expected, string label, Action<bool> result)
        {
            for (int f = 0; f < 4; f++)
            {
                yield return null;
                if (ReferenceEquals(player.CurrentInteractable, expected))
                {
#if ENABLE_INPUT_SYSTEM
                    var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                    InputSystem.QueueStateEvent(kb, new KeyboardState(Key.E));
                    yield return null;
                    InputSystem.QueueStateEvent(kb, new KeyboardState());
                    yield return null;
#else
                    player.CurrentInteractable.Interact(player.gameObject);
#endif
                    result(true);
                    yield break;
                }
            }
            Abort($"Raycast miss for {label}: CurrentInteractable={player.CurrentInteractable}");
            result(false);
        }

        private static IEnumerator GlideLook(PlayerFPSController player, Vector3 fromPos, Vector3 toPos, Vector3 fromTarget, Vector3 toTarget, float dur)
        {
            float e = 0f;
            while (e < dur)
            {
                e += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / dur));
                Vector3 pos = Vector3.Lerp(fromPos, toPos, u);
                Vector3 aim = Vector3.Lerp(fromTarget, toTarget, u);
                MovePlayerLookAt(player, pos, aim);
                yield return null;
            }
            MovePlayerLookAt(player, toPos, toTarget);
        }

        private void Abort(string msg)
        {
            Debug.LogError("[ClaudeCrabVideo] ABORT: " + msg);
            File.WriteAllText(Path.Combine(_outDir, "error.txt"), msg);
            Application.Quit(1);
        }
    }
}
