using System;
using HowToVibeCoder.Core;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;

namespace HowToVibeCoder.UI
{
    /// <summary>Bound frame production without changing saved video preferences.</summary>
    public sealed class FrameBudgetController : MonoBehaviour
    {
        static readonly bool reviewRequested = Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1";
        public static bool AgentReview => Application.isEditor && reviewRequested;
        static FrameBudgetController instance;
        static int qualityTier = -1;
        static float originalLodBias;
        static int originalRaycasts;

        double nextCheck;
        float samplingFps, windowSeconds, pressure;
        int windowFrames, consecutiveWindows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            ReleaseQualityBudget();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var go = new GameObject("FrameBudget");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameBudgetController>();
        }

        void OnEnable()
        {
            instance = this;
            // After script reload the object survives, but its old samples describe the previous pipeline.
            pressure = 0f;
            ClearSamples();
            if (qualityTier >= 0) ApplyDetail(pressure);
            ApplyPacing(Application.isFocused, IsPlaying());
        }

        void OnDisable()
        {
            if (instance == this) instance = null;
        }

        internal static void SetQualityBudget(int level)
        {
            if (qualityTier == level) return;
            if (qualityTier < 0)
            {
                originalLodBias = QualitySettings.lodBias;
                originalRaycasts = QualitySettings.particleRaycastBudget;
            }
            qualityTier = level;
            if (instance)
            {
                instance.pressure = 0f;
                instance.ClearSamples();
            }
            ApplyDetail(0f);
        }

        internal static void ReleaseQualityBudget()
        {
            if (qualityTier < 0) return;
            QualitySettings.lodBias = originalLodBias;
            QualitySettings.particleRaycastBudget = originalRaycasts;
            qualityTier = -1;
        }

        static void ApplyDetail(float load)
        {
            float tierLod = qualityTier == 0 ? 0.8f : qualityTier == 1 ? 1f : 1.5f;
            float fxShare = qualityTier == 0 ? 0.5f : qualityTier == 1 ? 0.75f : 1f;
            QualitySettings.lodBias = tierLod * Mathf.Lerp(1f, 0.70f, load);
            // Sparks and shards use approximate world collisions. Thin their rays, not the hit cues.
            QualitySettings.particleRaycastBudget = Mathf.RoundToInt(originalRaycasts * fxShare * Mathf.Lerp(1f, 0.35f, load));
        }

        static bool IsPlaying()
        {
            var game = GameStateManager.Instance;
            return game && game.CurrentScreen == GameScreen.Playing;
        }

        void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            bool playing = IsPlaying();
            if (now >= nextCheck)
            {
                nextCheck = now + .25;
                GameVideoSettings.SyncDisplay();
                ApplyPacing(Application.isFocused, playing);
            }
            if (qualityTier < 0) return;
            if (playing && samplingFps > 0f && Time.timeScale > 0f)
            {
                SampleFrame(Time.unscaledDeltaTime);
                return;
            }
            // Hold scene detail behind overlays; paused/background frames are not load evidence.
            ClearSamples();
        }

        void ClearSamples()
        {
            windowSeconds = 0f;
            windowFrames = 0;
            consecutiveWindows = 0;
        }

        void SampleFrame(float delta)
        {
            if (delta <= 0f) return;
            // Cap one loading/OS stall's contribution, without ignoring sustained low frame rates.
            windowSeconds += Mathf.Min(delta, 3f / samplingFps);
            windowFrames++;
            if (windowSeconds < 0.5f) return;
            float frameCost = windowSeconds * samplingFps / windowFrames;
            windowSeconds = 0f;
            windowFrames = 0;
            // Capped frames cannot report spare headroom. Recover by probing slowly at target.
            if (frameCost > 1.12f)
                consecutiveWindows = Mathf.Min(2, Mathf.Max(0, consecutiveWindows) + 1);
            else if (frameCost <= 1.035f)
                consecutiveWindows = Mathf.Max(-8, Mathf.Min(0, consecutiveWindows) - 1);
            else
                consecutiveWindows = 0;

            float step = consecutiveWindows == 2 ? 0.125f : consecutiveWindows == -8 ? -0.05f : 0f;
            float next = Mathf.Clamp01(pressure + step);
            if (next == pressure) return;
            pressure = next;
            ApplyDetail(pressure);
        }

        void OnApplicationFocus(bool focused) => ApplyPacing(focused, IsPlaying());

        void ApplyPacing(bool focused, bool playing)
        {
            int limit = AgentReview ? 20 : !focused ? 15 : playing ? 60 : 30;
            int sync = 0;
            double refresh = 0;
            if (!AgentReview && focused && PlayerPrefs.GetInt("HTVC_VSync", 1) != 0)
            {
                var rate = Screen.currentResolution.refreshRateRatio;
                refresh = rate.denominator == 0 ? 0 : rate.value;
                // An unknown display rate must leave targetFrameRate in control.
                if (refresh > 0 && refresh <= limit)
                    sync = 1;
                else if (refresh > limit)
                {
                    double divisor = Math.Round(refresh / limit);
                    if (divisor >= 1 && divisor <= 4 && Math.Abs(refresh / divisor - limit) < 0.1)
                        sync = (int)divisor;
                }
            }
            if (QualitySettings.vSyncCount != sync) QualitySettings.vSyncCount = sync;
            if (Application.targetFrameRate != limit) Application.targetFrameRate = limit;
            float fps = playing && focused && !AgentReview ? (sync > 0 ? (float)(refresh / sync) : limit) : 0f;
            if (fps != samplingFps)
            {
                samplingFps = fps;
                ClearSamples();
            }
        }
    }
}
