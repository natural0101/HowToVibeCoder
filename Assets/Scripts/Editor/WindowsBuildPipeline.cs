#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// CLI & Menu Windows x64 Standalone build pipeline exporting Builds/Win64/HowToVibeCoder.exe.
    /// Automatically stages runtime Config/Audio/Art into StreamingAssets so RU/EN VO, Localization,
    /// Eyecatch, and Comic Panels work identically in both Editor Play Mode and Standalone EXE.
    /// </summary>
    public static class WindowsBuildPipeline
    {
        public const string OutputExeRelative = "Builds/Win64/HowToVibeCoder.exe";

        [MenuItem("HowToVibeCoder/Build Windows x64 Standalone")]
        public static void BuildWindowsStandalone()
        {
            try
            {
                bool wasPaused = AudioListener.pause;
                try
                {
                    BatchPlayModeLoop.MuteAudio();
                    string summary = BuildWindowsPlayer();
                    Debug.Log(summary);
                }
                finally
                {
                    AudioListener.volume = 0f;
                    AudioListener.pause = wasPaused;
                }
            }
            catch (Exception exception) when (Application.isBatchMode)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static string BuildWindowsPlayer()
        {
            Debug.Log("[WindowsBuildPipeline] Preparing Windows x64 Standalone build...");

            if (!File.Exists(Floor1SceneBuilder.ScenePath))
            {
                Floor1SceneBuilder.BuildAll();
            }

            var campaignScenes = new[]
            {
                Floor1SceneBuilder.ScenePath,
                Floor2SceneBuilder.ScenePath,
                "Assets/Scenes/Floor3_Fintech.unity",
                "Assets/Scenes/Floor4_Security.unity"
            };
            foreach (string scene in campaignScenes)
                if (!File.Exists(scene)) throw new BuildFailedException("Missing campaign scene: " + scene);
            EditorBuildSettings.scenes = campaignScenes.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();

            SyncStreamingAssetsRuntimeData();
            ConfigurePlayerSettings();

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputPath = Path.Combine(projectRoot, OutputExeRelative);
            string outputDir = Path.GetDirectoryName(outputPath);
            if (string.IsNullOrEmpty(outputDir)) throw new BuildFailedException("Missing Win64 output directory.");
            Directory.CreateDirectory(outputDir);

            var options = new BuildPlayerOptions
            {
                scenes = campaignScenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CleanBuildCache | BuildOptions.DetailedBuildReport
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null) throw new BuildFailedException("Windows build returned no report.");
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded || summary.totalErrors != 0)
            {
                throw new BuildFailedException($"[WindowsBuildPipeline] BUILD FAILED: {summary.result} (errors={summary.totalErrors})");
            }

            var packs = report.packedAssets;
            if (packs == null) throw new BuildFailedException("Windows build report contains no packed asset list.");
            var packedPaths = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                var contents = pack != null ? pack.contents : null;
                if (contents == null) throw new BuildFailedException("Incomplete packed asset entry in Windows build report.");
                foreach (var asset in contents) packedPaths.Add(asset.sourceAssetPath);
            }
            foreach (var track in new[] { "music_main_menu", "music_office_90s", "music_boss_fight" })
            {
                string source = $"Assets/Audio/Music/{track}.wav";
                if (!packedPaths.Contains(source)) throw new BuildFailedException($"Missing soundtrack in player data: {source}");
                Debug.Log($"[WindowsBuildPipeline] Packed {source}");
            }
            if (!File.Exists(outputPath)) throw new BuildFailedException("Windows build did not produce the launcher: " + outputPath);
            CopySteamRuntimeArtifacts(projectRoot, outputDir);
            // Unity retains the template launcher timestamp during incremental exports.
            File.SetLastWriteTimeUtc(outputPath, DateTime.UtcNow);
            return $"[WindowsBuildPipeline] BUILD SUCCEEDED: {outputPath} ({summary.totalSize / (1024f * 1024f):F2} MB, {summary.totalTime.TotalSeconds:F1}s)";
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "EntropicStudio";
            PlayerSettings.productName = "How to Vibe Coder";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/ui_app_icon_512.png");
            if (icon != null)
            {
                var target = NamedBuildTarget.Standalone;
                var sizes = PlayerSettings.GetIconSizes(target, IconKind.Application);
                if (sizes == null || sizes.Length == 0) return;
                var icons = new Texture2D[sizes.Length];
                Array.Fill(icons, icon);
                PlayerSettings.SetIcons(target, icons, IconKind.Application);
            }
        }

        private static void SyncStreamingAssetsRuntimeData()
        {
            string streamingRoot = Path.Combine(Application.dataPath, "StreamingAssets");
            CopyFolderIfPresent(Path.Combine(Application.dataPath, "Config"), Path.Combine(streamingRoot, "Config"));
            AssetDatabase.Refresh();
        }

        private static void CopySteamRuntimeArtifacts(string projectRoot, string outputDir)
        {
            string steamDllSrc = Path.Combine(Application.dataPath, "Plugins", "x86_64", "steam_api64.dll");
            string steamDllDst = Path.Combine(outputDir, "steam_api64.dll");
            if (File.Exists(steamDllSrc))
            {
                File.Copy(steamDllSrc, steamDllDst, true);
                Debug.Log($"[WindowsBuildPipeline] Staged steam_api64.dll -> {steamDllDst}");
            }
            else
            {
                Debug.LogWarning($"[WindowsBuildPipeline] steam_api64.dll missing at {steamDllSrc}");
            }

            string appIdSrc = Path.Combine(projectRoot, "steam_appid.txt");
            if (!File.Exists(appIdSrc))
            {
                File.WriteAllText(appIdSrc, "480", new UTF8Encoding(false));
                Debug.Log($"[WindowsBuildPipeline] Created default steam_appid.txt (480) at {appIdSrc}");
            }

            string appIdDst = Path.Combine(outputDir, "steam_appid.txt");
            File.Copy(appIdSrc, appIdDst, true);
            Debug.Log($"[WindowsBuildPipeline] Staged steam_appid.txt -> {appIdDst}");
        }

        private static void CopyFolderIfPresent(string srcDir, string dstDir)
        {
            if (!Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);

            foreach (string file in Directory.GetFiles(srcDir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string dstFile = Path.Combine(dstDir, Path.GetFileName(file));
                File.Copy(file, dstFile, true);
            }

            foreach (string sub in Directory.GetDirectories(srcDir))
            {
                CopyFolderIfPresent(sub, Path.Combine(dstDir, Path.GetFileName(sub)));
            }
        }
    }
}
#endif
