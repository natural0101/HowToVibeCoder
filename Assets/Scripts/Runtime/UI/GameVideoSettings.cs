using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.UI
{
    /// <summary>Player video preferences; quality changes use an in-memory URP copy.</summary>
    public static class GameVideoSettings
    {
        private static UniversalRenderPipelineAsset _runtimePipeline;
        public static int QualityLevel => Mathf.Clamp(PlayerPrefs.GetInt("HTVC_Quality", 2), 0, 2);

        public static void ApplySaved()
        {
            ApplyQuality(FrameBudgetController.AgentReview ? 1 : QualityLevel);
            QualitySettings.vSyncCount = Mathf.Clamp(PlayerPrefs.GetInt("HTVC_VSync", 1), 0, 1);
            if (!Application.isEditor && (PlayerPrefs.HasKey("HTVC_ResW") || PlayerPrefs.HasKey("HTVC_Fullscreen")))
                ApplyDisplay();
        }

        public static void ApplyDisplay()
        {
            int width = Mathf.Clamp(PlayerPrefs.GetInt("HTVC_ResW", Screen.width), 640, 7680);
            int height = Mathf.Clamp(PlayerPrefs.GetInt("HTVC_ResH", Screen.height), 480, 4320);
            bool fullscreen = PlayerPrefs.GetInt("HTVC_Fullscreen", Screen.fullScreen ? 1 : 0) != 0;
            Screen.SetResolution(width, height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public static void SelectQuality(int level)
        {
            level = Mathf.Clamp(level, 0, 2);
            PlayerPrefs.SetInt("HTVC_Quality", level);
            PlayerPrefs.Save();
            ApplyQuality(level);
        }

        private static void ApplyQuality(int level)
        {
            if (_runtimePipeline == null)
            {
                var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (source == null) return;
                _runtimePipeline = Object.Instantiate(source);
                _runtimePipeline.name = source.name + " (Player Settings)";
                _runtimePipeline.hideFlags = HideFlags.DontSave;
            }
            _runtimePipeline.renderScale = level == 0 ? 0.8f : 1f;
            _runtimePipeline.msaaSampleCount = level == 2 ? 4 : 2;
            _runtimePipeline.shadowDistance = level == 0 ? 30f : level == 1 ? 45f : 65f;
            _runtimePipeline.shadowCascadeCount = level == 0 ? 1 : level == 1 ? 2 : 4;
            _runtimePipeline.mainLightShadowmapResolution = level == 0 ? 1024 : 2048;
            _runtimePipeline.additionalLightsShadowmapResolution = level == 0 ? 512 : level == 1 ? 1024 : 2048;
            QualitySettings.renderPipeline = _runtimePipeline;
            QualitySettings.lodBias = level == 0 ? 0.8f : level == 1 ? 1f : 1.5f;
        }
    }
}
