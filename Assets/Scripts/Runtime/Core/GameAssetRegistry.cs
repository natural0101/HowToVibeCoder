using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Standalone-safe master asset registry bundled at Assets/Resources/GameAssetRegistry.asset.
    /// Keeps model, texture, font, audio and configuration references available without AssetDatabase.
    /// </summary>
    [CreateAssetMenu(fileName = "GameAssetRegistry", menuName = "HowToVibeCoder/Game Asset Registry")]
    public sealed class GameAssetRegistry : ScriptableObject
    {
        public const string ResourcePath = "GameAssetRegistry";

        [Serializable]
        public struct ModelEntry
        {
            public string Key;
            public GameObject Prefab;
        }

        [Serializable]
        public struct TextureEntry
        {
            public string Key;
            public Texture2D Texture;
        }

        [Serializable]
        public struct FontEntry
        {
            public string Key;
            public Font Font;
        }

        [Serializable]
        public struct AudioEntry
        {
            public string Key;
            public AudioClip Clip;
        }

        [Serializable]
        public struct ConfigEntry
        {
            public string Key;
            public TextAsset TextAsset;
        }

        public List<ModelEntry> ModelEntries = new List<ModelEntry>();
        public List<TextureEntry> TextureEntries = new List<TextureEntry>();
        public List<FontEntry> FontEntries = new List<FontEntry>();
        public List<AudioEntry> AudioEntries = new List<AudioEntry>();
        public List<string> BundledVoLanguages = new List<string>();
        public List<ConfigEntry> ConfigEntries = new List<ConfigEntry>();

        private static GameAssetRegistry _instance;
        private static bool _loadAttempted;

        private Dictionary<string, GameObject> _modelMap;
        private Dictionary<string, GameObject> _modelAliases;
        private Dictionary<string, Texture2D> _textureMap;
        private readonly Dictionary<(string folder, string file), Texture2D> _scopedTextureHits =
            new Dictionary<(string, string), Texture2D>();
        private Dictionary<string, Font> _fontMap;
        private Dictionary<string, AudioClip> _audioMap;
        private Dictionary<string, TextAsset> _configMap;
        private bool _cachesBuilt;

        public static GameAssetRegistry Instance
        {
            get
            {
                if (_instance == null && !_loadAttempted)
                {
                    _loadAttempted = true;
                    _instance = Resources.Load<GameAssetRegistry>(ResourcePath);
                    if (_instance != null)
                    {
                        _instance.BuildCachesIfNeeded();
                    }
                }
                return _instance;
            }
        }

        public static void ResetCacheForEditor()
        {
            if (_instance != null)
            {
                _instance._cachesBuilt = false;
            }
            _instance = null;
            _loadAttempted = false;
        }

        private void OnEnable()
        {
            _cachesBuilt = false;
        }

        private void OnDisable()
        {
            // Unloading the registry must not turn a successful load into a cached miss.
            if (!ReferenceEquals(_instance, this)) return;
            _instance = null;
            _loadAttempted = false;
        }

        public void RebuildRuntimeCaches()
        {
            _cachesBuilt = false;
            BuildCachesIfNeeded();
        }

        private void BuildCachesIfNeeded()
        {
            if (_cachesBuilt) return;
            _modelMap = BuildMap(ModelEntries, e => NormalizeModelKey(e.Key), e => e.Prefab);
            _modelAliases = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _modelMap)
            {
                int slash = pair.Key.LastIndexOf('/');
                if (slash < 0) continue;
                string leaf = pair.Key.Substring(slash + 1);
                // Old registries may have only scoped entries. Derive a leaf alias only
                // when it identifies a single prefab across all the registered folders.
                if (_modelAliases.TryGetValue(leaf, out var previous) && previous != pair.Value)
                    _modelAliases[leaf] = null;
                else
                    _modelAliases[leaf] = pair.Value;
            }

            foreach (var pair in _modelMap)
            {
                if (pair.Key.IndexOf('/') >= 0) continue;
                if (!_modelAliases.TryGetValue(pair.Key, out var scoped) || scoped != null)
                    _modelAliases[pair.Key] = pair.Value;
            }

            _textureMap = BuildMap(TextureEntries, e => NormalizeKey(e.Key), e => e.Texture);
            _scopedTextureHits.Clear();
            _fontMap = BuildMap(FontEntries, e => NormalizeKey(e.Key), e => e.Font);
            _audioMap = BuildMap(AudioEntries, e => NormalizeKey(e.Key), e => e.Clip);
            _configMap = BuildMap(ConfigEntries, e => NormalizeKey(e.Key), e => e.TextAsset);
            _cachesBuilt = true;
        }

        private static Dictionary<string, TAsset> BuildMap<TEntry, TAsset>(
            List<TEntry> entries, Func<TEntry, string> keyOf, Func<TEntry, TAsset> assetOf)
            where TAsset : UnityEngine.Object
        {
            var map = new Dictionary<string, TAsset>(entries?.Count ?? 0, StringComparer.OrdinalIgnoreCase);
            if (entries == null) return map;
            foreach (var entry in entries)
            {
                var asset = assetOf(entry);
                var key = keyOf(entry);
                if (asset != null && key.Length != 0) map[key] = asset;
            }
            return map;
        }

        public GameObject GetModel(string subFolder, string assetName)
        {
            string key = NormalizeModelKey(assetName);
            if (key.Length == 0) return null;
            string folder = NormalizeKey(subFolder);
            string scoped = folder.Length == 0 ? key : folder + "/" + key;
            var candidate = GetModelForRepair(scoped);
            if (candidate != null && AaaGlbMeshFixer.IsModelReady(candidate)) return candidate;
            if (scoped.IndexOf('/') < 0) return null;

            var alias = GetModelForRepair(key.Substring(key.LastIndexOf('/') + 1));
            return alias != null && alias != candidate && AaaGlbMeshFixer.IsModelReady(alias) ? alias : null;
        }

        public GameObject GetModel(string key) => GetModel(null, key);

        // Only the loader may consume an unverified prefab; it repairs the instance
        // before exposing it. Direct GetModel callers instantiate without that step.
        internal GameObject GetModelForRepair(string normalizedKey)
        {
            BuildCachesIfNeeded();
            var map = normalizedKey.IndexOf('/') >= 0 ? _modelMap : _modelAliases;
            return map.TryGetValue(normalizedKey, out var prefab) ? prefab : null;
        }

        internal static string NormalizeModelKey(string raw)
        {
            string key = NormalizeKey(raw);
            if (key.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
                || key.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase)
                || key.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                || key.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return key.Substring(0, key.LastIndexOf('.'));
            return key;
        }

        public Texture2D GetTexture(string subFolder, string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            BuildCachesIfNeeded();

            // Rebuilding a menu repeatedly asks for the same folder and filename (including
            // its extension). A warm scoped hit needs neither a substring nor a joined path.
            bool hasFolder = !string.IsNullOrWhiteSpace(subFolder);
            var request = (subFolder, fileName);
            if (hasFolder && _scopedTextureHits.TryGetValue(request, out var cached) && cached != null)
                return cached;

            string clean = StripExtension(fileName);
            if (hasFolder)
            {
                string scoped = NormalizeKey(subFolder + "/" + clean);
                if (_textureMap.TryGetValue(scoped, out var scopedTex) && scopedTex != null)
                {
                    // Bound retained caller spellings; never memoize misses or fallback aliases.
                    if (_scopedTextureHits.Count < _textureMap.Count)
                        _scopedTextureHits[request] = scopedTex;
                    return scopedTex;
                }
            }

            string baseKey = NormalizeKey(clean);
            if (_textureMap.TryGetValue(baseKey, out var fallbackTex) && fallbackTex != null)
            {
                return fallbackTex;
            }

            string fileOnly = NormalizeKey(Path.GetFileName(clean));
            if (!string.IsNullOrEmpty(fileOnly) && _textureMap.TryGetValue(fileOnly, out var leafTex) && leafTex != null)
            {
                return leafTex;
            }

            return null;
        }

        public Texture2D GetTexture(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            BuildCachesIfNeeded();

            string norm = NormalizeKey(StripExtension(key));
            return _textureMap.TryGetValue(norm, out var tex) ? tex : null;
        }

        public Font GetFont(string fontName)
        {
            if (string.IsNullOrWhiteSpace(fontName)) return null;
            BuildCachesIfNeeded();

            string clean = NormalizeKey(StripExtension(fontName));
            if (_fontMap.TryGetValue(clean, out var font) && font != null)
            {
                return font;
            }

            string leaf = NormalizeKey(Path.GetFileName(clean));
            return _fontMap.TryGetValue(leaf, out var leafFont) ? leafFont : null;
        }

        public AudioClip GetAudio(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            BuildCachesIfNeeded();

            string norm = NormalizeKey(StripExtension(key));
            return _audioMap.TryGetValue(norm, out var clip) ? clip : null;
        }

        public AudioClip GetVoAudio(string langCode, string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName)) return null;
            string lang = string.IsNullOrWhiteSpace(langCode) ? "ru" : langCode.Trim().ToLowerInvariant();
            return GetAudio($"VO/{lang}/{StripExtension(clipName)}");
        }

        public AudioClip GetSfxAudio(string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName)) return null;
            return GetAudio($"SFX/{StripExtension(clipName)}");
        }

        public AudioClip GetMusicAudio(string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName)) return null;
            return GetAudio($"Music/{StripExtension(clipName)}");
        }

        public TextAsset GetConfig(string configName)
        {
            if (string.IsNullOrWhiteSpace(configName)) return null;
            BuildCachesIfNeeded();

            string clean = NormalizeKey(StripExtension(configName));
            if (_configMap.TryGetValue(clean, out var asset) && asset != null)
            {
                return asset;
            }

            string leaf = NormalizeKey(Path.GetFileName(clean));
            return _configMap.TryGetValue(leaf, out var leafAsset) ? leafAsset : null;
        }

        public string GetConfigText(string configName)
        {
            var asset = GetConfig(configName);
            return asset != null ? asset.text : null;
        }

        private static string NormalizeKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            return raw.Replace('\\', '/').Trim().Trim('/');
        }

        private static string StripExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string normalized = path.Replace('\\', '/').Trim();
            int lastSlash = normalized.LastIndexOf('/');
            int lastDot = normalized.LastIndexOf('.');
            if (lastDot > lastSlash)
            {
                return normalized.Substring(0, lastDot);
            }
            return normalized;
        }
    }
}
