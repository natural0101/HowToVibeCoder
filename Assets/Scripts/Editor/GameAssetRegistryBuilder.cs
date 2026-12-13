#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Scans all project Models, Art/Textures, Fonts, Audio (VO/SFX/Music), and Configs,
    /// enforces DecompressOnLoad on shipped VO WAVs for standalone PCM lip-sync (AudioClip.GetData),
    /// prefers native glTFast URP .glb over .fbx for Hero models, syncs Config JSONs to StreamingAssets,
    /// and writes Assets/Resources/GameAssetRegistry.asset.
    /// </summary>
    public static class GameAssetRegistryBuilder
    {
        public const string RegistryAssetPath = "Assets/Resources/GameAssetRegistry.asset";

        private static readonly string[] ModelFolders =
        {
            "Hero",
            "Characters",
            "Cosmetics",
            "Weapons",
            "Environment",
            "Floor2_CAD",
            "Floor1_AAA"
        };

        [MenuItem("HowToVibeCoder/Rebuild Asset Registry")]
        public static GameAssetRegistry RebuildRegistry()
        {
            EnsureResourcesFolder();

            var occupant = AssetDatabase.LoadMainAssetAtPath(RegistryAssetPath);
            var registry = occupant as GameAssetRegistry;
            string registryFile = Path.Combine(Application.dataPath, RegistryAssetPath.Substring("Assets/".Length));
            if (registry == null && (occupant != null || File.Exists(registryFile) || File.Exists(registryFile + ".meta")))
                throw new InvalidOperationException($"Refusing to overwrite an unreadable or unrelated asset at {RegistryAssetPath}.");

            var candidate = ScriptableObject.CreateInstance<GameAssetRegistry>();
            int reimportedVo;
            int addedVfxShaders;
            try
            {
                PopulateModels(candidate);
                PopulateTextures(candidate);
                PopulateFonts(candidate);
                reimportedVo = PopulateAudio(candidate);
                PopulateConfigs(candidate);
                if (candidate.ModelEntries.Count == 0 || candidate.TextureEntries.Count == 0 ||
                    candidate.FontEntries.Count == 0 || candidate.AudioEntries.Count == 0 || candidate.ConfigEntries.Count == 0)
                    throw new InvalidOperationException("Registry scan returned an empty asset category; the registry was not replaced.");

                addedVfxShaders = EnsureVfxShadersAlwaysIncluded();
                if (registry == null)
                {
                    AssetDatabase.CreateAsset(candidate, RegistryAssetPath);
                    registry = AssetDatabase.LoadMainAssetAtPath(RegistryAssetPath) as GameAssetRegistry;
                    if (registry != candidate)
                        throw new IOException($"Could not create the registry at {RegistryAssetPath}.");
                }
                else
                {
                    var previous = UnityEngine.Object.Instantiate(registry);
                    try
                    {
                        EditorUtility.CopySerializedManagedFieldsOnly(candidate, registry);
                        EditorUtility.SetDirty(registry);
                        AssetDatabase.SaveAssetIfDirty(registry);
                        if (EditorUtility.IsDirty(registry))
                            throw new IOException($"Could not save the registry at {RegistryAssetPath}.");
                    }
                    catch
                    {
                        EditorUtility.CopySerializedManagedFieldsOnly(previous, registry);
                        registry.RebuildRuntimeCaches();
                        EditorUtility.SetDirty(registry);
                        throw;
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(previous);
                    }
                }
            }
            finally
            {
                if (!EditorUtility.IsPersistent(candidate))
                    UnityEngine.Object.DestroyImmediate(candidate);
            }

            GameAssetRegistry.ResetCacheForEditor();
            registry.RebuildRuntimeCaches();

            Debug.Log(
                $"[GameAssetRegistryBuilder] Rebuilt {RegistryAssetPath}: " +
                $"Models={registry.ModelEntries.Count}, Textures={registry.TextureEntries.Count}, " +
                $"Fonts={registry.FontEntries.Count}, Audio={registry.AudioEntries.Count} " +
                $"(VO langs=[{string.Join(",", registry.BundledVoLanguages)}], VO reimported={reimportedVo}), " +
                $"Configs={registry.ConfigEntries.Count}, AddedAlwaysIncludedVfxShaders={addedVfxShaders}");

            return registry;
        }

        private static void EnsureResourcesFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }
        }

        private static T LoadRequired<T>(string unityPath) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(unityPath);
            if (asset == null)
                throw new InvalidOperationException($"Could not load {unityPath} as {typeof(T).Name}; registry rebuild aborted.");
            return asset;
        }

        private static void PopulateModels(GameAssetRegistry registry)
        {
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int excludedStaticCount = 0;
            int modelCount = 0;

            foreach (string subFolder in ModelFolders)
            {
                string absDir = Path.Combine(Application.dataPath, "Models", subFolder);
                if (!Directory.Exists(absDir)) continue;

                // Group by baseName so .glb is always preferred over .fbx when both exist (e.g. Hero90s_Unity.glb > .fbx).
                var bestByBase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] files = Directory.GetFiles(absDir, "*.*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;

                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".glb" && ext != ".fbx" && ext != ".prefab") continue;

                    string baseName = Path.GetFileNameWithoutExtension(file);
                    if (!IsRuntimeModelIncluded(subFolder, baseName))
                    {
                        excludedStaticCount++;
                        continue;
                    }

                    if (!bestByBase.TryGetValue(baseName, out string existing))
                    {
                        bestByBase[baseName] = file;
                    }
                    else
                    {
                        int newPrio = GetModelExtensionPriority(ext);
                        int oldPrio = GetModelExtensionPriority(Path.GetExtension(existing).ToLowerInvariant());
                        if (newPrio > oldPrio)
                        {
                            bestByBase[baseName] = file;
                        }
                    }
                }

                var sortedNames = new List<string>(bestByBase.Keys);
                sortedNames.Sort(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < sortedNames.Count; i++)
                {
                    string baseName = sortedNames[i];
                    string unityPath = ToUnityAssetPath(bestByBase[baseName]);
                    var prefab = LoadRequired<GameObject>(unityPath);
                    ValidateModelBindings(prefab, unityPath);

                    // Keep the shipped short keys, and let callers address the selected sculpt by
                    // its authored path (e.g. Floor1_AAA/Arch_Detail/porcelain_cup) in a player.
                    string relativeModel = StripExtension(GetRelativeSubPath(absDir, bestByBase[baseName]));
                    AddModelKey(registry, seenKeys, $"{subFolder}/{relativeModel}", prefab);
                    AddModelKey(registry, seenKeys, $"{subFolder}/{baseName}", prefab);
                    AddModelKey(registry, seenKeys, baseName, prefab);
                    modelCount++;
                }
            }

            // These gameplay paths fall back to primitives or omit the prop entirely on a miss.
            // Check scoped keys, not a leaf lookup that could resolve a different folder.
            foreach (string key in GameStateManager.WeaponModelNames.Select(name => "Weapons/" + name).Concat(new[]
            {
                "Floor1_AAA/intake_folders", "Floor1_AAA/porcelain_cup", "Floor2_CAD/f2_laptop",
                "Floor2_CAD/prop_plunger_90s", "Characters/char_claude_crab",
                "Weapons/fps_hands_bare", "Weapons/fps_hands_net", "Weapons/fps_hands_belt",
                "Weapons/fps_hands_solder", "Weapons/fps_hands_uzi", "Weapons/fps_hands_shotgun"
            }))
                if (!seenKeys.Contains(key)) throw new InvalidOperationException($"Missing runtime model: {key}.");

            Debug.Log($"[GameAssetRegistryBuilder] PopulateModels: kept {modelCount} runtime models, excluded {excludedStaticCount} static/unused models.");
        }

        private static void ValidateModelBindings(GameObject prefab, string path)
        {
            // Materials and scripts travel with the prefab, not as loose Resources entries.
            foreach (var node in prefab.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) != 0)
                    throw new InvalidOperationException($"{path}: missing script on {node.name}.");

            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skin) mesh = skin.sharedMesh;
                else if (renderer is MeshRenderer) mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                else continue;
                if (!mesh && !renderer.enabled) continue; // Unbound socket/helper, not a surface.
                if (!mesh) throw new InvalidOperationException($"{path}: missing mesh on {renderer.name}.");

                var slots = renderer.sharedMaterials;
                if (slots.Length < mesh.subMeshCount)
                    throw new InvalidOperationException($"{path}: {renderer.name} has {mesh.subMeshCount} submeshes but only {slots.Length} material slots.");
                for (int i = 0; i < slots.Length; i++)
                {
                    var material = slots[i];
                    if (!material || !material.shader || material.shader.name == "Hidden/InternalErrorShader")
                        throw new InvalidOperationException($"{path}: broken material or shader on {renderer.name}, slot {i}.");
                }
            }
        }

        /// <summary>
        /// Only registers models actually instantiated at runtime via RuntimeModelLoader / GameAssetRegistry.
        /// Excludes static scene-baked environment architecture & Veronika booth parts so they are not
        /// synchronously loaded into RAM via resources.assets at startup.
        /// </summary>
        private static bool IsRuntimeModelIncluded(string subFolder, string baseName)
        {
            if (string.IsNullOrEmpty(baseName)) return false;
            // Portable Wi-Fi bait & toilet plunger are runtime-spawned. Other Floor2 CAD stays scene-baked.
            if (string.Equals(subFolder, "Floor2_CAD", StringComparison.OrdinalIgnoreCase))
                return string.Equals(baseName, "f2_laptop", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "prop_plunger_90s", StringComparison.OrdinalIgnoreCase);

            if (string.Equals(subFolder, "Hero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(subFolder, "Cosmetics", StringComparison.OrdinalIgnoreCase)
                || string.Equals(subFolder, "Weapons", StringComparison.OrdinalIgnoreCase)
                || string.Equals(subFolder, "Floor1_AAA", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(subFolder, "Characters", StringComparison.OrdinalIgnoreCase))
            {
                return baseName.StartsWith("vc_", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "char_vibe_coder", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "char_vibe_coder_seated", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "char_partner_90s", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "escaped_ai_boss", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "prop_bug_frog", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "prop_frog_jaba", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "char_claude_crab", StringComparison.OrdinalIgnoreCase);
            }

            if (string.Equals(subFolder, "Environment", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(baseName, "elevator_cabin_interior", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "elevator_cabin_upper_shell", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "elevator_lobby_facade", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "elevator_door_leaf", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "prop_elevator_cabin_panel", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "prop_token_missile", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseName, "prop_frog_jaba", StringComparison.OrdinalIgnoreCase)
                    || baseName.StartsWith("proj_", StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }

        private static int GetModelExtensionPriority(string extLower)
        {
            switch (extLower)
            {
                case ".glb": return 3;
                case ".prefab": return 2;
                case ".fbx": return 1;
                default: return 0;
            }
        }

        private static void AddModelKey(GameAssetRegistry registry, HashSet<string> seen, string key, GameObject prefab)
        {
            if (seen.Add(key))
            {
                registry.ModelEntries.Add(new GameAssetRegistry.ModelEntry { Key = key, Prefab = prefab });
            }
        }

        // The intro now renders a chat. These exact panels and retired UI sprites
        // stay editable in Assets, but must not enter the player via Resources.
        private static readonly HashSet<string> SourceOnlyArt = new HashSet<string>(StringComparer.Ordinal)
        {
            "Assets/TextMesh Pro/Sprites/EmojiOne.png",
            "Assets/TextMesh Pro/Sprites/Sprite Assets/EmojiOne.asset",
            "Assets/Art/Comic/comic_p1.png",
            "Assets/Art/Comic/comic_p2.png",
            "Assets/Art/Comic/comic_p3.png",
            "Assets/Art/Comic/comic_p4.png",
            "Assets/Art/Comic/comic_p5.png",
            "Assets/Art/Comic/comic_p6.png",
            "Assets/Art/Comic/comic_p7.png",
            "Assets/Art/Comic/comic_p8.png",
            "Assets/Art/UI/app_icon.png",
            "Assets/Art/UI/fx_explosion_burst.png",
            "Assets/Art/UI/fx_fire_flames.png",
            "Assets/Art/UI/menu_banner.png",
            "Assets/Art/UI/title_logo_htvc.png",
            "Assets/Art/UI/ui_manila_dossier_bg.png",
            "Assets/Art/UI/ui_walnut_panel_9slice.png",
        };

        internal static bool IsSourceOnlyArt(string unityPath) => SourceOnlyArt.Contains(unityPath);

        private static void PopulateTextures(GameAssetRegistry registry)
        {
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ScanTextureFolder(registry, seenKeys, Path.Combine(Application.dataPath, "Art", "Icons"), "Icons", addComicPanelAliases: false);
            ScanTextureFolder(registry, seenKeys, Path.Combine(Application.dataPath, "Art", "Decals"), "Decals", addComicPanelAliases: false);
            ScanTextureFolder(registry, seenKeys, Path.Combine(Application.dataPath, "Art", "Comic"), "Comic", addComicPanelAliases: true);
            ScanTextureFolder(registry, seenKeys, Path.Combine(Application.dataPath, "Art", "UI"), "UI", addComicPanelAliases: false);
            ScanTextureFolder(registry, seenKeys, Path.Combine(Application.dataPath, "Art", "VFX"), "VFX", addComicPanelAliases: false, configureVfxImport: true);
            ScanTextureFolder(registry, seenKeys, Path.Combine(Application.dataPath, "Textures", "Weapons"), "Weapons", addComicPanelAliases: false);
        }

        private static void ScanTextureFolder(
            GameAssetRegistry registry,
            HashSet<string> seenKeys,
            string absRoot,
            string logicalSubFolder,
            bool addComicPanelAliases,
            bool configureVfxImport = false)
        {
            if (!Directory.Exists(absRoot)) return;

            string[] files = Directory.GetFiles(absRoot, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;

                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga") continue;

                string baseName = Path.GetFileNameWithoutExtension(file);
                if (IsExcludedTexture(logicalSubFolder, baseName)) continue;

                string unityPath = ToUnityAssetPath(file);
                if (IsSourceOnlyArt(unityPath)) continue;
                if (configureVfxImport)
                {
                    EnsureVfxTextureImportSettings(unityPath, baseName);
                }
                else if (string.Equals(logicalSubFolder, "UI", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(baseName, "ending_floor1_poster", StringComparison.OrdinalIgnoreCase))
                {
                    EnsureUiPosterImportSettings(unityPath);
                }

                var tex = LoadRequired<Texture2D>(unityPath);

                string relInside = GetRelativeSubPath(absRoot, file);
                string relNoExt = StripExtension(relInside);

                AddTextureKey(registry, seenKeys, $"{logicalSubFolder}/{relNoExt}", tex);
                AddTextureKey(registry, seenKeys, $"{logicalSubFolder}/{baseName}", tex);
                AddTextureKey(registry, seenKeys, relNoExt, tex);
                AddTextureKey(registry, seenKeys, baseName, tex);

                // Register comic_panel_01..08 aliases alongside comic_p1..8 so either lookup convention resolves.
                if (addComicPanelAliases && baseName.StartsWith("comic_p", StringComparison.OrdinalIgnoreCase))
                {
                    string suffix = baseName.Substring("comic_p".Length);
                    if (int.TryParse(suffix, out int panelNum) && panelNum >= 1 && panelNum <= 99)
                    {
                        string alias = $"comic_panel_{panelNum:00}";
                        AddTextureKey(registry, seenKeys, $"{logicalSubFolder}/{alias}", tex);
                        AddTextureKey(registry, seenKeys, alias, tex);
                    }
                }
            }
        }

        private static bool IsExcludedTexture(string logicalSubFolder, string baseName)
        {
            if (string.IsNullOrEmpty(baseName)) return true;

            // Confirmed zero runtime references in Assets/Scripts/Runtime/
            if (baseName.StartsWith("win98_", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, "mixer_console", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, "pause_clipboard", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, "comic_page1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, "comic_page2", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // The legacy UI copies must not reintroduce the retired comic through their short keys.
            if (string.Equals(logicalSubFolder, "UI", StringComparison.OrdinalIgnoreCase)
                && baseName.StartsWith("comic_p", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static void EnsureVfxTextureImportSettings(string unityAssetPath, string baseName)
        {
            var importer = AssetImporter.GetAtPath(unityAssetPath) as TextureImporter;
            if (importer == null) return;

            bool isNoise = string.Equals(baseName, "vfx_lightning_noise", StringComparison.OrdinalIgnoreCase);
            bool isPackedLinear = isNoise
                || string.Equals(baseName, "vfx_explosion_smoke_4x4", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, "vfx_fire_tongues_4x4", StringComparison.OrdinalIgnoreCase);

            TextureWrapMode desiredWrap = isNoise ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            bool desiredSrgb = !isPackedLinear;
            bool desiredAlphaTrans = !isPackedLinear;
            int desiredMaxSize = string.Equals(baseName, "vfx_explosion_smoke_4x4", StringComparison.OrdinalIgnoreCase) ? 2048 : 1024;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
            if (importer.sRGBTexture != desiredSrgb) { importer.sRGBTexture = desiredSrgb; dirty = true; }
            if (importer.alphaIsTransparency != desiredAlphaTrans) { importer.alphaIsTransparency = desiredAlphaTrans; dirty = true; }
            if (importer.wrapMode != desiredWrap) { importer.wrapMode = desiredWrap; dirty = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
            if (importer.maxTextureSize < desiredMaxSize) { importer.maxTextureSize = desiredMaxSize; dirty = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static void EnsureUiPosterImportSettings(string unityAssetPath)
        {
            var importer = AssetImporter.GetAtPath(unityAssetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
            if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; dirty = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static int EnsureVfxShadersAlwaysIncluded()
        {
            string vfxShadersDir = Path.Combine(Application.dataPath, "Shaders", "VFX");

            // These shaders are bundled by Resources: do not force their variants into GraphicsSettings.
            foreach (var (key, name) in new[]
            {
                ("FpsSkin", "Floor1/FPS Skin"),
                ("Shaders/AtriumParticles", "NorthLift/Atmosphere"),
                ("Shaders/BossFresnelShield", "HowToVibeCoder/Boss Fresnel Shield"),
                ("Shaders/WorldFontDepth", "HowToVibeCoder/WorldFontDepth"),
                ("Shaders/AviationBeacon", "HowToVibeCoder/AviationBeacon"),
                ("Shaders/MoscowTwilight", "Skybox/Moscow City Twilight")
            })
            {
                var shader = Resources.Load<Shader>(key);
                if (!shader || shader.name != name || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException($"Missing or invalid shader {name} at Resources/{key}.");
            }
            // The window shaft and dust use scene-baked materials, not Resources or Shader.Find.
            const string godrayPath = "Assets/Shaders/SunsetGodray.shader";
            if (ShaderUtil.ShaderHasError(LoadRequired<Shader>(godrayPath)))
                throw new InvalidOperationException("Shader import error: " + godrayPath);

            var graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets == null || graphicsAssets.Length == 0)
                throw new InvalidOperationException("Cannot verify standalone shader inclusion: GraphicsSettings is unavailable.");

            var serialized = new SerializedObject(graphicsAssets[0]);
            var arrayProp = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (arrayProp == null || !arrayProp.isArray)
                throw new InvalidOperationException("Cannot verify the always-included shader list in GraphicsSettings.");

            var existing = new HashSet<Shader>();
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                var shaderRef = arrayProp.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (shaderRef != null) existing.Add(shaderRef);
            }

            int added = 0;
            var requiredNames = new HashSet<string>(StringComparer.Ordinal)
            {
                "HowToVibeCoder/VFX/BlackbodyExplosion", "HowToVibeCoder/VFX/RealisticFire",
                "HowToVibeCoder/VFX/ElectricArc", "HowToVibeCoder/VFX/HexEnergyShield",
                "HowToVibeCoder/VFX/HologramBubble"
            };
            string[] shaderFiles = Directory.GetFiles(vfxShadersDir, "*.shader", SearchOption.AllDirectories);
            Array.Sort(shaderFiles, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < shaderFiles.Length; i++)
            {
                string unityPath = ToUnityAssetPath(shaderFiles[i]);
                var shader = LoadRequired<Shader>(unityPath);
                if (ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException("Shader import error: " + unityPath);
                requiredNames.Remove(shader.name);
                if (existing.Contains(shader)) continue;

                int idx = arrayProp.arraySize;
                arrayProp.InsertArrayElementAtIndex(idx);
                arrayProp.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                existing.Add(shader);
                added++;
            }

            if (requiredNames.Count != 0)
                throw new InvalidOperationException("Missing shaders requested by runtime effects: " + string.Join(", ", requiredNames));

            if (added > 0)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(graphicsAssets[0]);
            }
            return added;
        }

        private static void AddTextureKey(GameAssetRegistry registry, HashSet<string> seen, string key, Texture2D tex)
        {
            if (seen.Add(key))
            {
                registry.TextureEntries.Add(new GameAssetRegistry.TextureEntry { Key = key, Texture = tex });
            }
        }

        private static void PopulateFonts(GameAssetRegistry registry)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Prefer the same font object that Resources.Load uses in a player build.
            PopulateFontsFromFolder(registry, Path.Combine(Application.dataPath, "Resources", "Fonts"), seen);
            PopulateFontsFromFolder(registry, Path.Combine(Application.dataPath, "Fonts"), seen);
        }

        private static void PopulateFontsFromFolder(GameAssetRegistry registry, string fontsDir, HashSet<string> seen)
        {
            if (!Directory.Exists(fontsDir)) return;

            string[] files = Directory.GetFiles(fontsDir, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;

                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".ttf" && ext != ".otf") continue;

                string unityPath = ToUnityAssetPath(file);
                var font = LoadRequired<Font>(unityPath);

                string baseName = Path.GetFileNameWithoutExtension(file);
                if (seen.Add(baseName))
                {
                    registry.FontEntries.Add(new GameAssetRegistry.FontEntry { Key = baseName, Font = font });
                }
            }
        }

        // Can be run without rebuilding scenes, unrelated art or config mirrors.
        [MenuItem("HowToVibeCoder/Refresh Shipping Voices")]
        public static void RefreshShippingVoices()
        {
            var registry = LoadRequired<GameAssetRegistry>(RegistryAssetPath);
            var voices = CollectVoices(out _);
            var entries = voices.Concat(registry.AudioEntries.Where(e =>
                !e.Key.StartsWith("VO/", StringComparison.OrdinalIgnoreCase))).ToList();
            if (registry.AudioEntries.SequenceEqual(entries) &&
                registry.BundledVoLanguages.SequenceEqual(ShippingVoices.Languages)) return;

            registry.AudioEntries = entries;
            registry.BundledVoLanguages = ShippingVoices.Languages.ToList();
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssetIfDirty(registry);
            if (EditorUtility.IsDirty(registry))
                throw new IOException("Could not save shipping voice references.");
            GameAssetRegistry.ResetCacheForEditor();
            registry.RebuildRuntimeCaches();
        }

        private static List<GameAssetRegistry.AudioEntry> CollectVoices(out int reimported)
        {
            reimported = 0;
            var voices = new List<GameAssetRegistry.AudioEntry>();
            var ids = ShippingVoices.ReadIds();
            foreach (string lang in ShippingVoices.Languages)
            foreach (string id in ids)
            {
                string key = $"VO/{lang}/{id}";
                string path = $"Assets/Audio/{key}.wav";
                if (EnsureDecompressOnLoad(path)) reimported++;
                voices.Add(new GameAssetRegistry.AudioEntry { Key = key, Clip = LoadRequired<AudioClip>(path) });
            }
            return voices;
        }

        private static int PopulateAudio(GameAssetRegistry registry)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            registry.AudioEntries.AddRange(CollectVoices(out int reimportedVoCount));
            registry.BundledVoLanguages.AddRange(ShippingVoices.Languages);

            // 2. SFX (Assets/Audio/SFX/*)
            ScanFlatAudioFolder(registry, seen, Path.Combine(Application.dataPath, "Audio", "SFX"), "SFX");

            // 3. Music (Assets/Audio/Music/*)
            ScanFlatAudioFolder(registry, seen, Path.Combine(Application.dataPath, "Audio", "Music"), "Music");

            return reimportedVoCount;
        }

        private static void ScanFlatAudioFolder(GameAssetRegistry registry, HashSet<string> seen, string absDir, string category)
        {
            if (!Directory.Exists(absDir)) return;

            string[] files = Directory.GetFiles(absDir, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (!IsAudioFile(file)) continue;

                string unityPath = ToUnityAssetPath(file);
                var clip = LoadRequired<AudioClip>(unityPath);

                string baseName = Path.GetFileNameWithoutExtension(file);
                string key = $"{category}/{baseName}";
                if (seen.Add(key))
                {
                    registry.AudioEntries.Add(new GameAssetRegistry.AudioEntry { Key = key, Clip = clip });
                }
            }
        }

        private static bool EnsureDecompressOnLoad(string unityAssetPath)
        {
            var importer = AssetImporter.GetAtPath(unityAssetPath) as AudioImporter;
            if (importer == null) return false;

            var settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                return true;
            }

            return false;
        }

        private static bool IsAudioFile(string file)
        {
            if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) return false;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            return ext == ".wav" || ext == ".ogg" || ext == ".mp3";
        }

        private static void PopulateConfigs(GameAssetRegistry registry)
        {
            string configDir = Path.Combine(Application.dataPath, "Config");
            if (!Directory.Exists(configDir)) return;

            string streamingConfigDir = Path.Combine(Application.streamingAssetsPath, "Config");
            Directory.CreateDirectory(streamingConfigDir);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] files = Directory.GetFiles(configDir, "*.json", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;

                string unityPath = ToUnityAssetPath(file);
                var textAsset = LoadRequired<TextAsset>(unityPath);
                string baseName = Path.GetFileNameWithoutExtension(file);
                if (seen.Add(baseName))
                {
                    registry.ConfigEntries.Add(new GameAssetRegistry.ConfigEntry { Key = baseName, TextAsset = textAsset });
                }

                // Sync to StreamingAssets/Config/ for external config override support
                string dstPath = Path.Combine(streamingConfigDir, Path.GetFileName(file));
                CopyFileIfChanged(file, dstPath);
            }
        }

        private static void CopyFileIfChanged(string src, string dst)
        {
            byte[] content = File.ReadAllBytes(src);
            if (File.Exists(dst) && content.SequenceEqual(File.ReadAllBytes(dst))) return;

            string temporary = dst + "." + Guid.NewGuid().ToString("N") + "~";
            try
            {
                File.WriteAllBytes(temporary, content);
                if (File.Exists(dst)) File.Replace(temporary, dst, null);
                else File.Move(temporary, dst);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private static string ToUnityAssetPath(string absolutePath)
        {
            string normAbs = Path.GetFullPath(absolutePath).Replace('\\', '/');
            string normData = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            if (normAbs.StartsWith(normData, StringComparison.OrdinalIgnoreCase))
            {
                return "Assets" + normAbs.Substring(normData.Length);
            }
            return normAbs;
        }

        private static string GetRelativeSubPath(string rootDir, string filePath)
        {
            string normRoot = Path.GetFullPath(rootDir).Replace('\\', '/').TrimEnd('/') + "/";
            string normFile = Path.GetFullPath(filePath).Replace('\\', '/');
            if (normFile.StartsWith(normRoot, StringComparison.OrdinalIgnoreCase))
            {
                return normFile.Substring(normRoot.Length);
            }
            return Path.GetFileName(normFile);
        }

        private static string StripExtension(string relPath)
        {
            int lastSlash = relPath.LastIndexOf('/');
            int lastDot = relPath.LastIndexOf('.');
            return lastDot > lastSlash ? relPath.Substring(0, lastDot) : relPath;
        }
    }
}
#endif
