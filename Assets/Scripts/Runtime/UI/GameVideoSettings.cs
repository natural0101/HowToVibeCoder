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
        private static RenderPipelineAsset _previousQualityPipeline;
        private static int _appliedQuality;
        private static int SavedQuality => Mathf.Clamp(PlayerPrefs.GetInt("HTVC_Quality", 2), 0, 2);
        // The highlighted preset follows the active pipeline, including the review override.
        public static int QualityLevel => _runtimePipeline != null ? _appliedQuality : SavedQuality;
        public static bool IsFullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

        public static List<Vector2Int> GetAvailableResolutions() => GetAvailableResolutions(IsFullscreen);

        private static List<Vector2Int> GetAvailableResolutions(bool fullscreen, bool includeCurrentSize = true)
        {
            var sizes = new HashSet<Vector2Int>();
            var desktop = Screen.currentResolution;
            bool limitToDesktop = !fullscreen && desktop.width > 0 && desktop.height > 0;
            foreach (var resolution in Screen.resolutions)
            {
                if (!limitToDesktop || (resolution.width <= desktop.width && resolution.height <= desktop.height))
                    AddResolution(sizes, resolution.width, resolution.height);
            }
            AddResolution(sizes, desktop.width, desktop.height);
            if (includeCurrentSize) AddResolution(sizes, Screen.width, Screen.height);
            var result = new List<Vector2Int>(sizes);
            // Each step to the right should increase the pixel count, even across aspect ratios.
            result.Sort((left, right) =>
            {
                long leftPixels = (long)left.x * left.y;
                long rightPixels = (long)right.x * right.y;
                int byPixels = leftPixels.CompareTo(rightPixels);
                return byPixels != 0 ? byPixels : left.x.CompareTo(right.x);
            });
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
            ApplyQuality(FrameBudgetController.AgentReview ? 1 : SavedQuality);
            if (!Application.isEditor && (PlayerPrefs.HasKey("HTVC_ResW") || PlayerPrefs.HasKey("HTVC_Fullscreen")))
                ApplyDisplay();
        }

        public static void ApplyDisplay()
        {
            var resolution = new Vector2Int(Screen.width, Screen.height);
            if (PlayerPrefs.HasKey("HTVC_ResW") && PlayerPrefs.HasKey("HTVC_ResH"))
                resolution = new Vector2Int(PlayerPrefs.GetInt("HTVC_ResW", Screen.width), PlayerPrefs.GetInt("HTVC_ResH", Screen.height));
            bool fullscreen = PlayerPrefs.GetInt("HTVC_Fullscreen", IsFullscreen ? 1 : 0) != 0;
            var desktop = Screen.currentResolution;
            // Both windowed and borderless modes can restore a custom size that fits the desktop.
            bool fitsDesktop = resolution.x > 0 && resolution.y > 0 &&
                resolution.x <= desktop.width && resolution.y <= desktop.height;
            if (!fitsDesktop)
            {
                var modes = GetAvailableResolutions(fullscreen, includeCurrentSize: false);
                if (!modes.Contains(resolution))
                {
                    resolution = new Vector2Int(desktop.width, desktop.height);
                    if (resolution.x <= 0 || resolution.y <= 0) resolution = new Vector2Int(Screen.width, Screen.height);
                    if ((resolution.x <= 0 || resolution.y <= 0) && modes.Count > 0) resolution = modes[modes.Count - 1];
                }
            }
            if (resolution.x <= 0 || resolution.y <= 0) return;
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
                _previousQualityPipeline = QualitySettings.renderPipeline;
                _runtimePipeline = Object.Instantiate(source);
                _runtimePipeline.name = source.name + " (Player Settings)";
                _runtimePipeline.hideFlags = HideFlags.DontSave;
                Application.quitting += ReleaseQualityPipeline;
#if UNITY_EDITOR
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseQualityBeforeReload;
#endif
            }
            _runtimePipeline.renderScale = level == 0 ? 0.8f : 1f;
            _runtimePipeline.msaaSampleCount = level == 2 ? 4 : 2;
            _runtimePipeline.shadowDistance = level == 0 ? 30f : level == 1 ? 45f : 65f;
            _runtimePipeline.shadowCascadeCount = level == 0 ? 1 : level == 1 ? 2 : 4;
            _runtimePipeline.mainLightShadowmapResolution = level == 0 ? 1024 : 2048;
            _runtimePipeline.additionalLightsShadowmapResolution = level == 0 ? 512 : level == 1 ? 1024 : 2048;
            QualitySettings.renderPipeline = _runtimePipeline;
            QualitySettings.lodBias = level == 0 ? 0.8f : level == 1 ? 1f : 1.5f;
            _appliedQuality = level;
        }

#if UNITY_EDITOR
        private const string ReloadQualityKey = "HTVC.GameVideoSettings.ReloadQuality";

        private static void ReleaseQualityBeforeReload()
        {
            if (Application.isPlaying && _runtimePipeline && QualitySettings.renderPipeline == _runtimePipeline)
                UnityEditor.SessionState.SetInt(ReloadQualityKey, _appliedQuality);
            ReleaseQualityPipeline();
        }

        [UnityEditor.Callbacks.DidReloadScripts]
        private static void RestoreQualityAfterReload()
        {
            int level = UnityEditor.SessionState.GetInt(ReloadQualityKey, -1);
            UnityEditor.SessionState.EraseInt(ReloadQualityKey);
            if (Application.isPlaying && level >= 0) ApplyQuality(level);
        }
#endif

        private static void ReleaseQualityPipeline()
        {
            Application.quitting -= ReleaseQualityPipeline;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseQualityBeforeReload;
#endif
            if (_runtimePipeline != null)
            {
                if (QualitySettings.renderPipeline == _runtimePipeline)
                    QualitySettings.renderPipeline = _previousQualityPipeline;
#if UNITY_EDITOR
                Object.DestroyImmediate(_runtimePipeline);
#else
                Object.Destroy(_runtimePipeline);
#endif
            }
            _runtimePipeline = null;
            _previousQualityPipeline = null;
        }
    }
}
