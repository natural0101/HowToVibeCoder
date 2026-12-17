#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.IO;
using System.Text;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.QA
{
    // Private Win64 QA only. No Editor, capture-rate clock or persistent video settings.
    public sealed partial class StandaloneCampaignAudit
    {
        private struct FrameSample
        {
            public double Ms;
            public float Yaw;
            public Vector3 Position;
            public int Frame;
        }

        private IEnumerator ReviewPacing(int floor, Keyboard keyboard)
        {
            EntryCheck(Application.platform == RuntimePlatform.WindowsPlayer && !Application.isEditor &&
                Time.captureDeltaTime == 0 && OnDemandRendering.renderFrameInterval == 1, "real Win64 player required");
            yield return TravelForScore(floor);
            _report.auditModeNote = "Uncapped Windows Player. Fixed starts, recorded input, staged encounter. Not a speedrun.";
            var player = Require(PlayerFPSController.Instance, "route player");
            var game = Require(GameStateManager.Instance, "route game");
            var governor = Require(UnityEngine.Object.FindFirstObjectByType<FrameBudgetController>(), "pacer");
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            var samples = new FrameSample[8192];
            string marker = Path.Combine(_folder, "bench-zone.txt");
            int cap = Application.targetFrameRate, sync = QualitySettings.vSyncCount;
            EntryCheck(governor.enabled && player.MouseSensitivity > .01f && game.CurrentFloor == floor, "route start");
            var pipeline = Require(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset, "URP");
            var resolution = new Vector2Int(Screen.width, Screen.height);
            bool FullQuality() => pipeline == GraphicsSettings.currentRenderPipeline &&
                pipeline.renderScale == 1f && pipeline.msaaSampleCount == 4 && GameVideoSettings.QualityLevel == 2 &&
                Screen.width == resolution.x && Screen.height == resolution.y && Mathf.Approximately(QualitySettings.lodBias, 1.5f);

            void ResetInput()
            {
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            }

            IEnumerator Sample(string section, float seconds, float walk, float pan)
            {
                // Capture and format only after timing. The marker lets a host collector
                // discard samples spanning two scenes or a blocking readback.
                yield return WaitSeconds(.55f);
                float origin = player.CurrentYaw;
                Vector3 start = player.transform.position;
                string prefix = $"F{floor}_{section}";
                File.WriteAllText(marker, prefix);
                yield return null;
                int count = 0;
                float distance = 0, sweep = 0;
                double begin = Time.realtimeSinceStartupAsDouble, last = begin;
                while (last - begin < seconds)
                {
                    float t = (float)(last - begin);
                    float yaw = origin + pan * Mathf.Sin(t * (2 * Mathf.PI / seconds));
                    var delta = Mathf.DeltaAngle(player.CurrentYaw, yaw) / (.1f * player.MouseSensitivity);
                    InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(delta, 0) });
                    bool move = t < walk || (t > seconds * .5f && t < seconds * .5f + walk);
                    InputSystem.QueueStateEvent(keyboard, move ? new KeyboardState(t < walk ? Key.W : Key.S) : new KeyboardState());
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    EntryCheck(count < samples.Length && game.CurrentScreen == GameScreen.Playing && !player.IsDowned &&
                        QualitySettings.vSyncCount == 0 && Application.targetFrameRate == -1 && Time.captureDeltaTime == 0 &&
                        OnDemandRendering.renderFrameInterval == 1 && FullQuality(), "interrupted or degraded sample");
                    var pos = player.transform.position;
                    distance = Mathf.Max(distance, Vector3.Distance(pos, start));
                    sweep = Mathf.Max(sweep, Mathf.Abs(Mathf.DeltaAngle(origin, player.CurrentYaw)));
                    samples[count++] = new FrameSample { Ms = (now - last) * 1000, Yaw = player.CurrentYaw, Position = pos, Frame = Time.frameCount };
                    last = now;
                }
                File.WriteAllText(marker, "settling");
                ResetInput();
                EntryCheck((walk <= 0 || distance > 1f) && sweep >= pan * .96f, "missed route input: " + section);
                yield return CaptureFrame(prefix + ".png", GameScreen.Playing);
                var rows = new StringBuilder(64 * count);
                rows.AppendLine("frame\tms\tx\ty\tz\tyaw");
                for (int i = 0; i < count; ++i)
                {
                    var r = samples[i];
                    var p = r.Position;
                    rows.AppendLine(FormattableString.Invariant($"{r.Frame}\t{r.Ms:F5}\t{p.x:F4}\t{p.y:F4}\t{p.z:F4}\t{r.Yaw:F3}"));
                }
                File.WriteAllText(Path.Combine(_folder, prefix + ".tsv"), rows.ToString());
                _report.entryChecks.Add(FormattableString.Invariant(
                    $"{prefix} frames={count} time={last-begin:F4}s fps={count/(last-begin):F2} distance={distance:F2} yaw={sweep:F2}"));
            }

            yield return WaitSeconds(3.2f);
            var position = player.transform.position;
            AimPlayerAt(player, position, position + player.transform.forward * 7f + Vector3.up * 1.41f);
            try
            {
                // Loading and the private desktop's background cap can put the governor
                // under pressure. Re-enable once to apply the actual preset before freezing it.
                governor.enabled = false;
                governor.enabled = true;
                governor.enabled = false;
                EntryCheck(FullQuality(), "expected native high quality");
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                _report.entryChecks.Add(FormattableString.Invariant(
                    $"Win64 uncapped {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceType} {GraphicsSettings.currentRenderPipeline.name} native MSAA4 lod={QualitySettings.lodBias:F3}"));
                yield return Sample("entry", 6f, 1.16f, 15f);
                ScoreView(floor);
                yield return Sample("office", 6f, 0, 68f);
                StageEncounter(floor, 1);
                yield return WaitSeconds(4.05f);
                StageEncounter(floor, 2);
                yield return WaitSeconds(2.4f);
                StageEncounter(floor, 3);
                yield return Sample("boss", 5f, 0, 12f);
            }
            finally
            {
                ResetInput();
                if (governor) governor.enabled = true;
                Application.targetFrameRate = cap;
                QualitySettings.vSyncCount = sync;
            }
        }
    }
}
#endif
