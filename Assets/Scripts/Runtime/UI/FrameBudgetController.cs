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
                // An unknown display rate must leave targetFrameRate in control.
                if (refresh > 0 && refresh <= limit)
                    sync = 1;
                else
                {
                    double divisor = Math.Round(refresh / limit);
                    if (divisor >= 1 && divisor <= 4 && Math.Abs(refresh / divisor - limit) < 0.1)
                        sync = (int)divisor;
                }
            }
            if (QualitySettings.vSyncCount != sync) QualitySettings.vSyncCount = sync;
            if (Application.targetFrameRate != limit) Application.targetFrameRate = limit;
        }
    }
}
