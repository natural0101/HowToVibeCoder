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
        private float _recordStartTime;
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
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.Belt) | (1 << (int)WeaponType.SolderingIron);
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
            while (CampaignLiftTransition.IsActive && loadWait < 25f)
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

            // Ensure middle stall door swings wide open cleanly before recording starts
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
            IEnumerator ClickBeltLmb()
            {
                var m = typeof(WeaponSystem).GetMethod("ExecutePrimaryAttack", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(GameStateManager) }, null);
                m?.Invoke(weaponSys, new object[] { gsm });
                yield return null;
            }
#endif

            // Place player at restroom entry facing plunger pickup & open middle stall
            MovePlayerLookAt(player, new Vector3(-7.05f, 0.05f, -9.85f), pickupAim);
            yield return null;
            yield return null;

            // Begin deterministic 30fps frame recording
            Time.captureFramerate = 30;
            _recordStartTime = Time.time;
            _recordingFrames = true;
            _events.Add(("start", 0f));

            StartCoroutine(RecordEveryFrameRoutine());

            // Phase 1 (0.0 -> 2.1s): Walk to plunger pickup, pause to show [E] keycap badge on floor plunger, then press InputSystem Key.E
            yield return GlideLook(player,
                new Vector3(-7.05f, 0.05f, -9.85f), new Vector3(-7.75f, 0.05f, -9.85f),
                pickupAim, pickupAim, 1.30f);
            yield return WaitSimSeconds(0.55f);
            bool pickedUp = false;
            yield return InteractViaRaycast(player, pickup, "plunger_pickup", ok => pickedUp = ok);
            if (!pickedUp) { ReleaseInputs(); yield break; }
            LogEvent("plunger_pickup");
            yield return WaitSimSeconds(0.55f);

            // Phase 2 (1.9 -> 3.8s): Carry 1P plunger (in left sleeve hand) into open stall -> Pump 1 via InputSystem Key.E
            Vector3 stallCamGround = new Vector3(-9.52f, 0.05f, -11.32f);
            yield return GlideLook(player, player.transform.position, stallCamGround, pickupAim, bowlAim, 1.25f);
            bool p1 = false;
            yield return InteractViaRaycast(player, flush, "pump_1", ok => p1 = ok);
            if (!p1) { ReleaseInputs(); yield break; }
            LogEvent("pump_1");
            yield return WaitSimSeconds(1.05f);

            // Phase 3 (4.8 -> 6.8s): Pump 2 -> giant claws & compact bubble burst out inside open stall!
            bool p2 = false;
            yield return InteractViaRaycast(player, flush, "pump_2_claws", ok => p2 = ok);
            if (!p2) { ReleaseInputs(); yield break; }
            LogEvent("pump_2_claws");
            yield return WaitSimSeconds(1.50f);

            // Phase 4 (6.3 -> 9.4s): Stand within InteractDistance (3.6m) for Pump 3 raycast, yank -> step back to watch leap & land
            Vector3 yankGround = new Vector3(-8.85f, 0.05f, -11.25f);
            yield return GlideLook(player, player.transform.position, yankGround, bowlAim, bowlAim, 0.55f);
            bool p3 = false;
            yield return InteractViaRaycast(player, flush, "pump_3_erupt", ok => p3 = ok);
            if (!p3) { ReleaseInputs(); yield break; }
            LogEvent("pump_3_erupt");

            Vector3 arenaViewGround = new Vector3(-7.50f, 0.05f, -11.20f);
            float emergeWait = 0f;
            while (crabToilet.SpawnedCrab != null && !crabToilet.SpawnedCrab.HasLanded && emergeWait < 1.2f)
            {
                float backT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(emergeWait / 0.35f));
                Vector3 camGround = Vector3.Lerp(yankGround, arenaViewGround, backT);
                AimPlayerAt(player, camGround, crabToilet.SpawnedCrab.transform.position + Vector3.up * 0.28f);
                emergeWait += Time.deltaTime;
                yield return null;
            }
            LogEvent("crab_land");

            // Watch Claude-Crab scuttle & snap claws cleanly across the restroom floor
            float scuttleWatch = 0f;
            while (crabToilet.SpawnedCrab != null && scuttleWatch < 1.65f)
            {
                AimPlayerAt(player, arenaViewGround, crabToilet.SpawnedCrab.transform.position + Vector3.up * 0.26f);
                scuttleWatch += Time.deltaTime;
                yield return null;
            }

            // Phase 5: Real InputSystem WeaponSystem combat — Belt LMB hit 1, LeftCtrl+LMB Soldering Iron hit 2, Belt LMB finale (+$350)
            var crab = crabToilet.SpawnedCrab;
            if (crab == null || crab.IsDefeated)
            {
                ReleaseInputs();
                Abort("ClaudeCrab missing before combat phase");
                yield break;
            }

            // Hit 1: Belt whip via real InputSystem MouseButton.Left -> BeginMeleeSwing
            Vector3 closeBelt1 = OffsetFromCrab(crab.transform.position, player.transform.position, 1.25f);
            yield return GlideLook(player, player.transform.position, closeBelt1,
                crab.transform.position + Vector3.up * 0.28f, crab.transform.position + Vector3.up * 0.28f, 0.36f);
            int hpBefore1 = crab.Health;
            yield return ClickBeltLmb();
            float hit1Wait = 0f;
            while (crab.Health >= hpBefore1 && hit1Wait < 0.55f)
            {
                hit1Wait += Time.deltaTime;
                yield return null;
            }
            if (crab.Health >= hpBefore1)
            {
                ReleaseInputs();
                Abort($"Belt Hit 1 MouseButton.Left did not damage ClaudeCrab (hp={crab.Health})");
                yield break;
            }
            LogEvent("crab_hit_1");
            yield return WaitSimSeconds(0.50f);

            // Hit 2: Crouched Soldering Iron driven by real InputSystem Key.LeftCtrl + held MouseButton.Left
            if (!crab.IsDefeated)
            {
                weaponSys.Equip(WeaponType.SolderingIron);
#if ENABLE_INPUT_SYSTEM
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftCtrl));
#endif
                yield return WaitSimSeconds(0.28f);

                Vector3 closeSolder = OffsetFromCrab(crab.transform.position, player.transform.position, 0.72f);
                yield return GlideLook(player, player.transform.position, closeSolder,
                    crab.transform.position + Vector3.up * 0.28f, crab.transform.position + Vector3.up * 0.28f, 0.28f);

                int hpBefore2 = crab.Health;
#if ENABLE_INPUT_SYSTEM
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
#endif
                float solderTimer = 0f;
                bool reaimedSolder = false;
                while (!crab.IsDefeated && crab.Health >= hpBefore2 && solderTimer < 0.75f)
                {
                    if (!reaimedSolder && solderTimer >= 0.28f)
                    {
                        reaimedSolder = true;
                        Vector3 sPos = OffsetFromCrab(crab.transform.position, player.transform.position, 0.72f);
                        AimPlayerAt(player, sPos, crab.transform.position + Vector3.up * 0.28f);
                    }
                    solderTimer += Time.deltaTime;
                    yield return null;
                }
                ReleaseInputs();
                if (crab.Health >= hpBefore2)
                {
                    Abort($"SolderingIron Key.LeftCtrl+MouseButton.Left did not damage ClaudeCrab (hp={crab.Health})");
                    yield break;
                }
                LogEvent("crab_solder_hit");
                yield return WaitSimSeconds(0.40f);
            }

            // Hit 3: Belt finale via real InputSystem MouseButton.Left + verify +$350 cash delta
            if (!crab.IsDefeated)
            {
                weaponSys.Equip(WeaponType.Belt);
                yield return WaitSimSeconds(0.18f);
                Vector3 closeBelt3 = OffsetFromCrab(crab.transform.position, player.transform.position, 1.25f);
                yield return GlideLook(player, player.transform.position, closeBelt3,
                    crab.transform.position + Vector3.up * 0.28f, crab.transform.position + Vector3.up * 0.28f, 0.32f);

                int cashBefore = gsm.Cash;
                yield return ClickBeltLmb();
                float hit3Wait = 0f;
                while (!crab.IsDefeated && hit3Wait < 0.55f)
                {
                    hit3Wait += Time.deltaTime;
                    yield return null;
                }
                if (!crab.IsDefeated || gsm.Cash - cashBefore != 350)
                {
                    ReleaseInputs();
                    Abort($"Belt finale failed: defeated={crab.IsDefeated}, cashDelta={gsm.Cash - cashBefore}");
                    yield break;
                }
                LogEvent("crab_hit_3");
                LogEvent("crab_defeat");
            }
            Vector3 postCombatLookPos = crab != null ? crab.transform.position + Vector3.up * 0.28f : bowlAim;
            yield return WaitSimSeconds(1.70f);

            // Phase 6: Walk back to Stall 1, show "[E] Смыть унитаз" badge, and flush via real InputSystem Key.E
            yield return GlideLook(player, player.transform.position, stallCamGround, postCombatLookPos, bowlAim, 0.85f);
            yield return WaitSimSeconds(0.35f);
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
            yield return WaitSimSeconds(1.20f);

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

        private void LogEvent(string tag)
        {
            _events.Add((tag, Mathf.Max(0f, Time.time - _recordStartTime)));
        }

        private void WriteEventsJson()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("{\n  \"fps\": 30,\n  \"frames\": ").Append(_frameIndex).Append(",\n  \"events\": [\n");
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
            pos.x = Mathf.Clamp(pos.x, -10.0f, -7.15f);
            pos.z = Mathf.Clamp(pos.z, -12.6f, -8.3f);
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
