using System;
using HowToVibeCoder.Core;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;

namespace HowToVibeCoder.UI
{
    /// <summary>Bound frame production without changing saved video preferences.</summary>
    public sealed class FrameBudgetController : MonoBehaviour
    {
        public static bool AgentReview => Application.isEditor &&
            Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1";
        static FrameBudgetController instance;
        float nextCheck;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var go = new GameObject("FrameBudget");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FrameBudgetController>();
            instance.Apply();
        }
        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .25f;
            Apply();
        }
        void OnApplicationFocus(bool focused) { Apply(); }
        void Apply()
        {
            var game = GameStateManager.Instance;
            int limit = AgentReview ? 20 : !Application.isFocused ? 15 :
                game && game.CurrentScreen == GameScreen.Playing ? 60 : 30;
            int sync = 0;
            if (!AgentReview && Application.isFocused && PlayerPrefs.GetInt("HTVC_VSync", 1) != 0)
            {
                double refresh = Screen.currentResolution.refreshRateRatio.value;
                if (double.IsNaN(refresh) || double.IsInfinity(refresh) || refresh <= 0) refresh = 60;
                int divisor = Mathf.Max(1, Mathf.RoundToInt((float)(refresh / limit)));
                // Use hardware pacing only if it can deliver the budget (allow e.g. 59.94 Hz).
                // Rounding 165 Hz up to three refreshes would cap gameplay at 55 FPS.
                if (refresh <= limit || (divisor <= 4 && Math.Abs(refresh / divisor - limit) < 0.1))
                    sync = divisor;
            }
            if (QualitySettings.vSyncCount != sync) QualitySettings.vSyncCount = sync;
            if (Application.targetFrameRate != limit) Application.targetFrameRate = limit;
        }
    }
}
