// Opt-in 30fps silent video frame capture of the Floor 2 Plunger + Claude-Crab encounter.
// Runs ONLY when HTVC_AGENT_REVIEW=1 and CLI arg -captureClaudeCrabVideo <outDir> is provided.
// Strictly enforces AudioListener.volume = 0f; audio foley is mixed offline via ffmpeg.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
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

            // Prepare Belt weapon cleanly for the finale smack
            WeaponSystem.Instance?.Equip(WeaponType.Belt);

            // Place player at restroom entry facing plunger pickup & open middle stall
            MovePlayerLookAt(player, new Vector3(-7.05f, 0.05f, -9.85f), pickup.transform.position + Vector3.up * 0.35f);
            yield return null;
            yield return null;

            // Begin deterministic 30fps frame recording
            Time.captureFramerate = 30;
            _recordStartTime = Time.time;
            _recordingFrames = true;
            _events.Add(("start", 0f));

            StartCoroutine(RecordEveryFrameRoutine());

            // Phase 1 (0.0 -> 1.5s): Move smoothly toward plunger & pick it up
            yield return GlideLook(player,
                new Vector3(-7.05f, 0.05f, -9.85f), new Vector3(-7.60f, 0.05f, -9.55f),
                pickup.transform.position + Vector3.up * 0.32f, new Vector3(-7.65f, 0.32f, -8.85f), 1.35f);
            pickup.Interact(player.gameObject);
            LogEvent("plunger_pickup");
            yield return WaitSimSeconds(0.65f);

            // Phase 2 (2.0 -> 3.8s): Glide into open stall framing sculpted porcelain toilet & interact -> Pump 1
            Vector3 stallCamGround = new Vector3(-9.52f, 0.05f, -11.32f);
            Vector3 bowlAim = bowl.transform.position + new Vector3(0.05f, 0.08f, 0f);
            yield return GlideLook(player, player.transform.position, stallCamGround, pickup.transform.position + Vector3.up * 0.25f, bowlAim, 1.35f);
            flush.Interact(player.gameObject);
            LogEvent("pump_1");
            yield return WaitSimSeconds(1.30f);

            // Phase 3 (5.1 -> 7.6s): Tight rim framing -> Pump 2 (terracotta claws burst out gripping plunger!)
            flush.Interact(player.gameObject);
            LogEvent("pump_2_claws");
            yield return WaitSimSeconds(1.90f);

            // Phase 4 (7.0 -> 10.6s): Step back to open tiled restroom floor so crab erupts in full frame -> Pump 3
            Vector3 arenaViewGround = new Vector3(-7.35f, 0.05f, -11.20f);
            yield return GlideLook(player, player.transform.position, arenaViewGround, bowlAim, bowlAim + Vector3.up * 0.15f, 0.85f);
            flush.Interact(player.gameObject);
            LogEvent("pump_3_erupt");

            float emergeWait = 0f;
            while (crabToilet.SpawnedCrab != null && !crabToilet.SpawnedCrab.HasLanded && emergeWait < 1.5f)
            {
                AimPlayerAt(player, arenaViewGround, crabToilet.SpawnedCrab.transform.position + Vector3.up * 0.28f);
                emergeWait += Time.deltaTime;
                yield return null;
            }
            LogEvent("crab_land");

            // Watch Claude-Crab scuttle & snap claws for 2.1s
            float scuttleWatch = 0f;
            while (crabToilet.SpawnedCrab != null && scuttleWatch < 2.1f)
            {
                AimPlayerAt(player, arenaViewGround, crabToilet.SpawnedCrab.transform.position + Vector3.up * 0.26f);
                scuttleWatch += Time.deltaTime;
                yield return null;
            }

            // Phase 5 (12.0 -> 15.6s): Close in and smack Claude-Crab 3 times for +$350 payoff
            for (int hit = 1; hit <= 3; hit++)
            {
                var crab = crabToilet.SpawnedCrab;
                if (crab == null || crab.IsDefeated) break;

                Vector3 closePos = crab.transform.position + (player.transform.position - crab.transform.position).normalized * 1.45f;
                closePos.y = 0.05f;
                closePos.x = Mathf.Clamp(closePos.x, -10.0f, -7.15f);
                closePos.z = Mathf.Clamp(closePos.z, -12.6f, -8.3f);
                yield return GlideLook(player, player.transform.position, closePos,
                    crab.transform.position + Vector3.up * 0.26f, crab.transform.position + Vector3.up * 0.24f, 0.38f);

                WeaponSystem.Instance?.SetSwingAnimForShowcase(0.85f);
                var cam = player.PlayerCamera;
                if (cam != null)
                {
                    HowToVibeCoder.VFX.CombatJuiceVFX.Instance?.SpawnBeltWhipTrail(
                        cam.transform.position + cam.transform.forward * 0.45f,
                        cam.transform.forward,
                        cam.transform.right,
                        2.15f);
                }
                if (!crab.IsDefeated)
                    crab.Interact(player.gameObject);
                LogEvent("crab_hit_" + hit);

                if (hit < 3)
                    yield return WaitSimSeconds(0.55f);
            }

            LogEvent("crab_defeat");
            yield return WaitSimSeconds(1.35f);

            _recordingFrames = false;
            Time.captureFramerate = 0;
            WriteEventsJson();
            _done = true;

            Debug.Log($"[ClaudeCrabVideo] Captured {_frameIndex} frames into {_outDir}");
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
            var eye = groundPos + Vector3.up * 1.60f;
            var dir = target - eye;
            var yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var flat = new Vector2(dir.x, dir.z).magnitude;
            var pitch = -Mathf.Atan2(dir.y, Mathf.Max(0.01f, flat)) * Mathf.Rad2Deg;
            player.RestoreSavedPose(groundPos, yaw, pitch, player.Health, player.Stamina);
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
