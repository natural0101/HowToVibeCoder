#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using HowToVibeCoder.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// CLI & Menu Windows x64 Standalone build pipeline exporting Builds/Win64/HowToVibeCoder.exe.
    /// Packages the campaign, its runtime shaders and external JSON configs.
    /// </summary>
    public static class WindowsBuildPipeline
    {
        public const string OutputExeRelative = "Builds/Win64/HowToVibeCoder.exe";
        private const string MirrorTemplatePath = "Assets/Materials/PBR_2026/PBR_PlanarMirrorTemplate.mat";
        private const string ConfigRoot = "Assets/Config";
        private static readonly string[] RuntimeVfxNames =
        {
            "HowToVibeCoder/VFX/BlackbodyExplosion", "HowToVibeCoder/VFX/ElectricArc",
            "HowToVibeCoder/VFX/HexEnergyShield", "HowToVibeCoder/VFX/HologramBubble",
            "HowToVibeCoder/VFX/RealisticFire"
        };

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

            GameAssetRegistryBuilder.RefreshShippingVoices();
            var configs = ReadRuntimeConfigs();
            var mirror = AssetDatabase.LoadAssetAtPath<Material>(MirrorTemplatePath);
            if (!mirror || !mirror.shader || mirror.shader.name != "Universal Render Pipeline/Unlit")
                throw new BuildFailedException("Missing URP/Unlit planar mirror template: " + MirrorTemplatePath);
            var vfxShaders = RuntimeVfxNames.Select(name => Shader.Find(name)
                ?? throw new BuildFailedException("Missing runtime VFX shader: " + name)).ToArray();
            // Normally the serialized material keeps precisely the opaque mirror variant.
            // If the scene relies on the component's Shader.Find fallback, pin URP/Unlit too.
            bool usesMirrorTemplate = AssetDatabase.GetDependencies(Floor2SceneBuilder.ScenePath).Contains(MirrorTemplatePath);
            var visualShaders = vfxShaders.Append(mirror.shader).ToArray();
            BuildReport report = BuildPagedPlayer(options, usesMirrorTemplate ? vfxShaders : visualShaders);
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
            foreach (string path in packedPaths)
                if (GameAssetRegistryBuilder.IsSourceOnlyArt(path))
                    throw new BuildFailedException($"Retired artwork found in player data: {path}");
            foreach (var track in new[] { "music_main_menu", "music_office_90s", "music_boss_fight", "music_lift_radio" })
            {
                string source = $"Assets/Audio/Music/{track}.wav";
                if (!packedPaths.Contains(source)) throw new BuildFailedException($"Missing soundtrack in player data: {source}");
                Debug.Log($"[WindowsBuildPipeline] Packed {source}");
            }
            foreach (var cue in new[]
            {
                "queue", "clearing", "signature", "agent_p2", "agent_p3",
                "review", "review_p2", "review_p3", "leviathan", "leviathan_p2", "leviathan_p3",
                "warden", "warden_p2", "warden_p3"
            })
            {
                string file = $"Assets/Resources/Audio/Music/music_{cue}.ogg";
                if (!packedPaths.Contains(file)) throw new BuildFailedException($"Missing department score: {file}");
            }
            foreach (var cue in new[] { "key_a", "key_b", "spacebar", "mouse_edge", "duplex", "steam", "rack_intake", "file_tray" })
            {
                string file = $"Assets/Resources/Audio/SFX/{cue}.wav";
                if (!packedPaths.Contains(file)) throw new BuildFailedException($"Missing room detail: {file}");
            }
            if (usesMirrorTemplate && !packedPaths.Contains(MirrorTemplatePath))
                throw new BuildFailedException("Missing packed planar mirror template: " + MirrorTemplatePath);
            foreach (string path in visualShaders.Select(shader => AssetDatabase.GetAssetPath(shader)))
                if (!packedPaths.Contains(path)) throw new BuildFailedException("Missing packed visual asset: " + path);
            if (!File.Exists(outputPath)) throw new BuildFailedException("Windows build did not produce the launcher: " + outputPath);
            string playerData = Path.GetFileNameWithoutExtension(outputPath) + "_Data";
            ShippingVoices.VerifyPlayer(Path.Combine(outputDir, playerData), packedPaths);
            StageRuntimeConfigs(configs, Path.Combine(outputDir, playerData, "StreamingAssets", "Config"));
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

        // Keep the editable catalog intact. A Resources asset loads its whole
        // reference graph even when only the list of voice languages is read.
        // Generate a second, lightweight entry point for the standalone player.
        private static BuildReport BuildPagedPlayer(BuildPlayerOptions options, Shader[] shaders)
        {
            const string root = "Assets/Resources/";
            const string directory = root + GameAssetPage.Folder;
            const string indexPath = root + GameAssetPage.Index + ".asset";
            if (Directory.Exists(directory) || File.Exists(directory) || File.Exists(directory + ".meta"))
                throw new BuildFailedException("Reserved catalog directory already exists: " + directory);
            var source = AssetDatabase.LoadAssetAtPath<GameAssetRegistry>(GameAssetRegistryBuilder.RegistryAssetPath);
            if (!source || source.ModelEntries.Count == 0 || source.TextureEntries.Count == 0)
                throw new BuildFailedException("Missing source catalog");
            var paths = new Dictionary<UnityEngine.Object, string>();
            var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var index = ScriptableObject.CreateInstance<GameAssetRegistry>();
            string Put(UnityEngine.Object asset)
            {
                if (!asset || !EditorUtility.IsPersistent(asset))
                    throw new BuildFailedException("Unresolved asset in source catalog");
                if (paths.TryGetValue(asset, out var address)) return address;
                address = GameAssetPage.Folder + "/P" + paths.Count;
                var page = ScriptableObject.CreateInstance<GameAssetPage>();
                page.Content = asset;
                string path = root + address + ".asset";
                owned.Add(path);
                AssetDatabase.CreateAsset(page, path);
                paths.Add(asset, address);
                return address;
            }

            var guid = AssetDatabase.CreateFolder("Assets/Resources", GameAssetPage.Folder);
            if (string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != directory)
                throw new BuildFailedException("Could not reserve " + directory);
            try
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var e in source.ModelEntries)
                        index.ModelEntries.Add(new() { Key = e.Key, Page = Put(e.Prefab) });
                    foreach (var e in source.TextureEntries)
                        index.TextureEntries.Add(new() { Key = e.Key, Page = Put(e.Texture) });
                    foreach (var e in source.FontEntries)
                        index.FontEntries.Add(new() { Key = e.Key, Page = Put(e.Font) });
                    foreach (var e in source.AudioEntries)
                        index.AudioEntries.Add(new() { Key = e.Key, Page = Put(e.Clip) });
                    index.ConfigEntries.AddRange(source.ConfigEntries);
                    index.BundledVoLanguages.AddRange(source.BundledVoLanguages);
                    owned.Add(indexPath);
                    AssetDatabase.CreateAsset(index, indexPath);
                }
                finally { AssetDatabase.StopAssetEditing(); }

                if (!AssetDatabase.LoadAssetAtPath<GameAssetRegistry>(indexPath))
                    throw new BuildFailedException("Catalog index was not imported");
                foreach (var pair in paths)
                {
                    var page = AssetDatabase.LoadAssetAtPath<GameAssetPage>(root + pair.Value + ".asset");
                    if (!page || page.Content != pair.Key)
                        throw new BuildFailedException("Invalid catalog page " + pair.Value);
                }
                Debug.Log($"[WindowsBuildPipeline] Indexed {paths.Count} on-demand assets");
                return BuildWithRuntimeShaders(options, shaders);
            }
            finally
            {
                // Only remove this invocation's generated assets. In particular,
                // never replace the source registry or delete an unknown file.
                if (AssetDatabase.GUIDToAssetPath(guid) != directory ||
                    Directory.EnumerateFileSystemEntries(directory).Select(p => p.Replace('\\', '/'))
                        .Any(p => !owned.Contains(p) && !(p.EndsWith(".meta", StringComparison.Ordinal) &&
                            owned.Contains(p.Substring(0, p.Length - 5)))) ||
                    !AssetDatabase.DeleteAsset(directory))
                    throw new BuildFailedException("Check temporary catalog folder " + directory);
            }
        }

        private static BuildReport BuildWithRuntimeShaders(BuildPlayerOptions options, Shader[] shaders)
        {
            // Fire and smoke enable _FLIPBOOKBLENDING_ON at runtime; packing just the
            // shader's default variant would leave the flipbooks visibly stepping.
            var graphics = GraphicsSettings.GetGraphicsSettings();
            using var settings = new SerializedObject(graphics);
            var included = settings.FindProperty("m_AlwaysIncludedShaders");
            if (included == null || !included.isArray)
                throw new BuildFailedException("Cannot read the always-included shader list.");
            int originalSize = included.arraySize;
            var existing = new HashSet<Shader>();
            for (int i = 0; i < originalSize; i++)
                existing.Add(included.GetArrayElementAtIndex(i).objectReferenceValue as Shader);
            foreach (var shader in shaders)
            {
                if (!existing.Add(shader)) continue;
                int index = included.arraySize;
                included.arraySize = index + 1;
                included.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            }
            if (included.arraySize == originalSize) return BuildPipeline.BuildPlayer(options);

            try
            {
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(graphics);
                return BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                settings.Update();
                included.arraySize = originalSize;
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(graphics);
            }
        }

        private static Dictionary<string, byte[]> ReadRuntimeConfigs()
        {
            var configs = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in AssetDatabase.FindAssets("t:TextAsset", new[] { ConfigRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                byte[] bytes = File.ReadAllBytes(path);
                try
                {
                    using var reader = new StreamReader(new MemoryStream(bytes));
                    JToken.Parse(reader.ReadToEnd());
                }
                catch (Newtonsoft.Json.JsonException error)
                {
                    throw new BuildFailedException($"Invalid runtime config {path}: {error.Message}");
                }
                configs.Add(Path.GetRelativePath(ConfigRoot, path), bytes);
            }
            if (configs.Count == 0) throw new BuildFailedException("No runtime JSON configs found in " + ConfigRoot);
            return configs;
        }

        private static void StageRuntimeConfigs(Dictionary<string, byte[]> configs, string destination)
        {
            // Replace only the exported Config directory. The tracked StreamingAssets
            // mirror and its Unity metadata must not be changed by packaging.
            string staging = destination + "." + Guid.NewGuid().ToString("N");
            string previous = staging + ".previous";
            Directory.CreateDirectory(staging);
            try
            {
                foreach (var config in configs)
                {
                    string path = Path.Combine(staging, config.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, config.Value);
                }
                if (Directory.Exists(destination)) Directory.Move(destination, previous);
                try
                {
                    Directory.Move(staging, destination);
                }
                catch
                {
                    if (Directory.Exists(previous)) Directory.Move(previous, destination);
                    throw;
                }
                if (Directory.Exists(previous)) Directory.Delete(previous, true);
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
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

    }
}
#endif
