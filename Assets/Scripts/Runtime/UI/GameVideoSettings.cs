using System.Collections.Generic;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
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
        public static bool IsFullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

        public static List<Vector2Int> GetAvailableResolutions()
        {
            var sizes = new HashSet<Vector2Int>();
            foreach (var resolution in Screen.resolutions)
                AddResolution(sizes, resolution.width, resolution.height);
            var desktop = Screen.currentResolution;
            AddResolution(sizes, desktop.width, desktop.height);
            AddResolution(sizes, Screen.width, Screen.height);
            var result = new List<Vector2Int>(sizes);
            result.Sort((left, right) => left.x != right.x ? left.x.CompareTo(right.x) : left.y.CompareTo(right.y));
            return result;
        }

        private static void AddResolution(HashSet<Vector2Int> sizes, int width, int height)
        {
            if (width > 0 && height > 0) sizes.Add(new Vector2Int(width, height));
        }

        public static void SelectResolution(Vector2Int resolution)
        {
            if (!GetAvailableResolutions().Contains(resolution)) return;
            StoreDisplay(resolution.x, resolution.y, IsFullscreen);
            ApplyDisplay();
        }

        public static void SetFullscreen(bool fullscreen)
        {
            StoreDisplay(Screen.width, Screen.height, fullscreen);
            ApplyDisplay();
        }

        private static void StoreDisplay(int width, int height, bool fullscreen)
        {
            PlayerPrefs.SetInt("HTVC_ResW", width);
            PlayerPrefs.SetInt("HTVC_ResH", height);
            PlayerPrefs.SetInt("HTVC_Fullscreen", fullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void ApplySaved()
        {
            ApplyQuality(FrameBudgetController.AgentReview ? 1 : QualityLevel);
            QualitySettings.vSyncCount = Mathf.Clamp(PlayerPrefs.GetInt("HTVC_VSync", 1), 0, 1);
            if (!Application.isEditor && (PlayerPrefs.HasKey("HTVC_ResW") || PlayerPrefs.HasKey("HTVC_Fullscreen")))
                ApplyDisplay();
        }

        public static void ApplyDisplay()
        {
            var resolution = new Vector2Int(PlayerPrefs.GetInt("HTVC_ResW", Screen.width), PlayerPrefs.GetInt("HTVC_ResH", Screen.height));
            var available = GetAvailableResolutions();
            if (!available.Contains(resolution))
            {
                // A saved mode can disappear after changing monitors. Use this display's desktop size.
                var desktop = Screen.currentResolution;
                resolution = new Vector2Int(desktop.width, desktop.height);
                if (!available.Contains(resolution)) resolution = new Vector2Int(Screen.width, Screen.height);
            }
            if (resolution.x <= 0 || resolution.y <= 0) return;
            bool fullscreen = PlayerPrefs.GetInt("HTVC_Fullscreen", IsFullscreen ? 1 : 0) != 0;
            Screen.SetResolution(resolution.x, resolution.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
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
