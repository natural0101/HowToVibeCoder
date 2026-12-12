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
#if UNITY_EDITOR
        private static RenderPipelineAsset _previousQualityPipeline;
        private static int _previousAntiAliasing;
#endif
        private static int _appliedQuality;
        private static readonly (float scale, int msaa, float shadowDistance, int cascades, int mainAtlas, int additionalAtlas)[] Presets =
        {
            (0.8f, 1, 30f, 1, 1024, 1024),
            (1f,   2, 45f, 2, 2048, 2048),
            (1f,   4, 65f, 4, 2048, 4096)
        };

        private static List<Vector2Int> _cachedSizes;
        private static (Vector2Int desktop, Vector2Int current, bool fullscreen) _sizesKey;
        private static double _refreshSizesAt;
        private static (Vector2Int size, bool fullscreen)? _lastObserved;
        private static (Vector2Int size, bool fullscreen)? _pendingDisplay;
        private static double _requestExpiresAt;
        private static double _displayStableAt;

        private static int SavedQuality => Mathf.Clamp(PlayerPrefs.GetInt("HTVC_Quality", 2), 0, 2);
        // The highlighted preset follows the active pipeline, including the review override.
        public static int QualityLevel => _runtimePipeline != null ? _appliedQuality : SavedQuality;
        private static (Vector2Int size, bool fullscreen) ObservedDisplay =>
            (new Vector2Int(Screen.width, Screen.height), Screen.fullScreenMode != FullScreenMode.Windowed);
        public static bool IsFullscreen => _pendingDisplay?.fullscreen ?? ObservedDisplay.fullscreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDisplay()
        {
            _lastObserved = null;
            _pendingDisplay = null;
            _displayStableAt = double.PositiveInfinity;
            _cachedSizes = null;
        }

        // Keep the public list caller-owned; the menu polls it four times a second.
        public static List<Vector2Int> GetAvailableResolutions() => new List<Vector2Int>(GetModes(IsFullscreen));

        private static Vector2Int DesktopSize()
        {
#if UNITY_STANDALONE_WIN
            var display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0) return new Vector2Int(display.width, display.height);
#endif
            var desktop = Screen.currentResolution;
            return new Vector2Int(desktop.width, desktop.height);
        }

        private static List<Vector2Int> GetModes(bool fullscreen)
        {
            var desktop = DesktopSize();
            var current = ObservedDisplay.size;
            var key = (desktop, current, fullscreen);
            double now = Time.realtimeSinceStartupAsDouble;
            if (_cachedSizes != null && _sizesKey == key && now < _refreshSizesAt) return _cachedSizes;

            var sizes = new HashSet<Vector2Int>();
            bool limitToDesktop = !fullscreen && desktop.x > 0 && desktop.y > 0;
            foreach (var resolution in Screen.resolutions)
            {
                if (!limitToDesktop || (resolution.width <= desktop.x && resolution.height <= desktop.y))
                    AddResolution(sizes, resolution.width, resolution.height);
            }
            AddResolution(sizes, desktop.x, desktop.y);
            AddResolution(sizes, current.x, current.y);
            var result = new List<Vector2Int>(sizes);
            // Each step to the right should increase the pixel count, even across aspect ratios.
            result.Sort((left, right) =>
            {
                long leftPixels = (long)left.x * left.y;
                long rightPixels = (long)right.x * right.y;
                int byPixels = leftPixels.CompareTo(rightPixels);
                return byPixels != 0 ? byPixels : left.x.CompareTo(right.x);
            });
            _cachedSizes = result;
            _sizesKey = key;
            _refreshSizesAt = now + 5.0; // Recheck even if a different monitor has identical dimensions.
            return _cachedSizes;
        }

        private static void AddResolution(HashSet<Vector2Int> sizes, int width, int height)
        {
            if (width > 0 && height > 0) sizes.Add(new Vector2Int(width, height));
        }

        public static void SelectResolution(Vector2Int resolution)
        {
            if (GetModes(IsFullscreen).Contains(resolution)) RequestDisplay(resolution, IsFullscreen);
        }

        public static void SetFullscreen(bool fullscreen)
        {
            RequestDisplay(_pendingDisplay?.size ?? ObservedDisplay.size, fullscreen);
        }

        private static void StoreDisplay(Vector2Int size, bool fullscreen)
        {
            PlayerPrefs.SetInt("HTVC_ResW", size.x);
            PlayerPrefs.SetInt("HTVC_ResH", size.y);
            PlayerPrefs.SetInt("HTVC_Fullscreen", fullscreen ? 1 : 0);
        }

        public static void ApplySaved()
        {
            ApplyQuality(FrameBudgetController.AgentReview ? 1 : SavedQuality);
            if (_lastObserved.HasValue) return;
            _lastObserved = ObservedDisplay;
            _displayStableAt = double.PositiveInfinity;
            if (!Application.isEditor && (PlayerPrefs.HasKey("HTVC_ResW") || PlayerPrefs.HasKey("HTVC_Fullscreen")))
                ApplyDisplay();
        }

        public static void ApplyDisplay()
        {
            var actual = ObservedDisplay;
            var size = actual.size;
            if (PlayerPrefs.HasKey("HTVC_ResW") && PlayerPrefs.HasKey("HTVC_ResH"))
                size = new Vector2Int(PlayerPrefs.GetInt("HTVC_ResW", size.x), PlayerPrefs.GetInt("HTVC_ResH", size.y));
            bool fullscreen = PlayerPrefs.GetInt("HTVC_Fullscreen", actual.fullscreen ? 1 : 0) != 0;
            RequestDisplay(size, fullscreen);
        }

        private static void RequestDisplay(Vector2Int size, bool fullscreen)
        {
            var actual = ObservedDisplay;
            // An explicit choice can precede UI.Start (or follow an Editor script reload).
            _lastObserved ??= actual;
            size = ResolveSize(size, fullscreen, actual.size);
            if (size.x <= 0 || size.y <= 0) return;

            var request = (size, fullscreen);
            if (_pendingDisplay == request) return;
            // A second click may reverse an end-of-frame request before Screen reflects the first.
            if (request != actual || _pendingDisplay.HasValue)
            {
                _pendingDisplay = request;
                _requestExpiresAt = Time.realtimeSinceStartupAsDouble + 2.0;
                _displayStableAt = _requestExpiresAt;
                Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }

            if (PlayerPrefs.GetInt("HTVC_ResW", -1) != size.x || PlayerPrefs.GetInt("HTVC_ResH", -1) != size.y ||
                PlayerPrefs.GetInt("HTVC_Fullscreen", -1) != (fullscreen ? 1 : 0))
            {
                StoreDisplay(size, fullscreen);
                PlayerPrefs.Save();
            }
        }

        private static Vector2Int ResolveSize(Vector2Int size, bool fullscreen, Vector2Int current)
        {
            var desktop = DesktopSize();
            bool knownDesktop = desktop.x > 0 && desktop.y > 0;
            if (size.x > 0 && size.y > 0 && size.x <= desktop.x && size.y <= desktop.y) return size;
            // Beyond the desktop only trust modes advertised by the driver, not a stale window size.
            if (fullscreen || !knownDesktop)
            {
                foreach (var mode in Screen.resolutions)
                    if (mode.width > 0 && mode.height > 0 && mode.width == size.x && mode.height == size.y) return size;
            }
            if (knownDesktop) return desktop;
            if (current.x > 0 && current.y > 0) return current;
            var modes = GetModes(fullscreen);
            return modes.Count > 0 ? modes[modes.Count - 1] : Vector2Int.zero;
        }

        internal static void SyncDisplay()
        {
            if (!_lastObserved.HasValue || !Application.isFocused) return;
            var actual = ObservedDisplay;
            if (actual.size.x <= 0 || actual.size.y <= 0) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (_lastObserved != actual)
            {
                _lastObserved = actual;
                _displayStableAt = now + 0.75;
            }
            if (_pendingDisplay == actual)
            {
                _pendingDisplay = null;
                _displayStableAt = double.PositiveInfinity; // Requested mode was already saved.
            }
            if (now < _displayStableAt || (_pendingDisplay.HasValue && now < _requestExpiresAt)) return;

            // The OS may clamp a window, or the player may resize/Alt+Enter outside the menu.
            // Set dirty keys once, not a synchronous disk flush during gameplay or a window drag.
            if (!Application.isEditor) StoreDisplay(actual.size, actual.fullscreen);
            _pendingDisplay = null;
            _displayStableAt = double.PositiveInfinity;
        }

        public static void SelectQuality(int level)
        {
            level = Mathf.Clamp(level, 0, 2);
            if (PlayerPrefs.GetInt("HTVC_Quality", -1) != level)
            {
                PlayerPrefs.SetInt("HTVC_Quality", level);
                PlayerPrefs.Save();
            }
            ApplyQuality(level);
        }

        private static void ApplyQuality(int level)
        {
            if (_runtimePipeline && QualitySettings.renderPipeline == _runtimePipeline && _appliedQuality == level) return;
            if (_runtimePipeline == null)
            {
                var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (source == null) return;
#if UNITY_EDITOR
                _previousQualityPipeline = QualitySettings.renderPipeline;
                _previousAntiAliasing = QualitySettings.antiAliasing;
#endif
                _runtimePipeline = Object.Instantiate(source);
                _runtimePipeline.name = source.name + " (Player Settings)";
                _runtimePipeline.hideFlags = HideFlags.DontSave;
#if UNITY_EDITOR
                // Play mode returns to the editor, so restore its pipeline and MSAA.
                // A standalone session owns the copy until Unity tears down rendering.
                // Never swap the pipeline or reconfigure the backbuffer while quitting.
                Application.quitting += ReleaseQualityPipeline;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseQualityBeforeReload;
#endif
            }
            var preset = Presets[level];
            _runtimePipeline.renderScale = preset.scale;
            _runtimePipeline.upscalingFilter = preset.scale < 1f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
            _runtimePipeline.msaaSampleCount = preset.msaa;
            _runtimePipeline.shadowDistance = preset.shadowDistance;
            _runtimePipeline.shadowCascadeCount = preset.cascades;
            _runtimePipeline.mainLightShadowmapResolution = preset.mainAtlas;
            _runtimePipeline.additionalLightsShadowmapResolution = preset.additionalAtlas;
            // URP syncs the backbuffer on pipeline creation, not when this same asset changes.
            if (Mathf.Max(1, QualitySettings.antiAliasing) != preset.msaa)
                QualitySettings.antiAliasing = preset.msaa == 1 ? 0 : preset.msaa;
            if (QualitySettings.renderPipeline != _runtimePipeline) QualitySettings.renderPipeline = _runtimePipeline;
            FrameBudgetController.SetQualityBudget(level);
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
            if (Application.isPlaying && level >= 0 && level < Presets.Length) ApplyQuality(level);
        }

        private static void ReleaseQualityPipeline()
        {
            Application.quitting -= ReleaseQualityPipeline;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseQualityBeforeReload;
            if (_runtimePipeline != null)
            {
                if (QualitySettings.renderPipeline == _runtimePipeline)
                {
                    QualitySettings.renderPipeline = _previousQualityPipeline;
                    if (QualitySettings.antiAliasing != _previousAntiAliasing)
                        QualitySettings.antiAliasing = _previousAntiAliasing;
                }
                Object.DestroyImmediate(_runtimePipeline);
            }
            _runtimePipeline = null;
            _previousQualityPipeline = null;
            FrameBudgetController.ReleaseQualityBudget();
        }
#endif
    }
}
