using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Loads imported models synchronously. Loose GLBs require the asynchronous entry point.
    /// A successful result always contains validated, instantiated geometry.
    /// </summary>
    public static class RuntimeModelLoader
    {
        private const string SimpleLitShaderName = "Universal Render Pipeline/Simple Lit";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static Shader _cachedUrpLit;
        private static Shader _cachedUrpUnlit;
        private static Shader _cachedParticleUnlit;

        static RuntimeModelLoader()
        {
            RenderPipelineManager.activeRenderPipelineTypeChanged += () =>
            {
                _cachedUrpLit = _cachedUrpUnlit = _cachedParticleUnlit = null;
            };
        }

        private static Shader FindSupportedShader(string name)
        {
            var shader = Shader.Find(name);
            return shader != null && shader.isSupported ? shader : null;
        }

        private static Shader ShaderFromMaterial(Material material)
        {
            var shader = material != null ? material.shader : null;
            return shader != null && shader.isSupported ? shader : null;
        }

        public static Shader UrpLitShader
        {
            get
            {
                if (_cachedUrpLit == null)
                {
                    var pipeline = GraphicsSettings.currentRenderPipeline;
                    _cachedUrpLit = pipeline != null
                        ? FindSupportedShader("Universal Render Pipeline/Lit")
                            ?? FindSupportedShader(SimpleLitShaderName)
                            ?? ShaderFromMaterial(pipeline.defaultMaterial)
                            ?? FindSupportedShader("Universal Render Pipeline/Unlit")
                        : FindSupportedShader("Standard");
                    if (_cachedUrpLit == null)
                        _cachedUrpLit = FindSupportedShader("Sprites/Default") ?? ShaderFromMaterial(Canvas.GetDefaultCanvasMaterial());
                }
                return _cachedUrpLit;
            }
        }

        public static Shader UrpUnlitShader
        {
            get
            {
                if (_cachedUrpUnlit == null)
                {
                    _cachedUrpUnlit = GraphicsSettings.currentRenderPipeline != null
                        ? FindSupportedShader("Universal Render Pipeline/Unlit")
                        : FindSupportedShader("Unlit/Color");
                    if (_cachedUrpUnlit == null) _cachedUrpUnlit = FindSupportedShader("Sprites/Default") ?? UrpLitShader;
                }
                return _cachedUrpUnlit;
            }
        }

        public static Shader UrpParticleShader
        {
            get
            {
                if (_cachedParticleUnlit == null)
                {
                    _cachedParticleUnlit = GraphicsSettings.currentRenderPipeline != null
                        ? FindSupportedShader("Universal Render Pipeline/Particles/Unlit")
                        : FindSupportedShader("Particles/Standard Unlit");
                    if (_cachedParticleUnlit == null) _cachedParticleUnlit = UrpUnlitShader;
                }
                return _cachedParticleUnlit;
            }
        }

        public static Material CreateUrpLitMaterial(Color baseColor, float metallic = 0.05f, float smoothness = 0.45f, Color? emission = null)
        {
            var shader = UrpLitShader;
            if (shader == null) return null;
            var mat = new Material(shader);
            metallic = Mathf.Clamp01(metallic);
            smoothness = Mathf.Clamp01(smoothness);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, baseColor);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, baseColor);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            else if (mat.HasProperty(GlossinessId)) mat.SetFloat(GlossinessId, smoothness);

            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, metallic);
            else if (shader.name == SimpleLitShaderName)
            {
                // Simple Lit reads the highlight width from specular alpha, not _Smoothness.
                var specular = Color.Lerp(new Color(0.22f, 0.22f, 0.22f), baseColor, metallic);
                specular.a = smoothness;
                mat.SetColor(SpecColorId, specular);
                mat.SetFloat(SpecularHighlightsId, 0f); // Simple Lit: SpecularTextureAndColor
                mat.EnableKeyword("_SPECULAR_COLOR");
            }

            if (emission.HasValue && mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emission.Value);
            }
            return mat;
        }

        public static Material CreateAdditiveHdrMaterial(Color hdrColor)
        {
            var shader = UrpParticleShader;
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, hdrColor);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, hdrColor);
            mat.renderQueue = 3000;
            return mat;
        }

        /// <summary>
        /// Returns a usable model now or null, so callers can immediately try their next model.
        /// Never returns a glTFast holder that will acquire renderers on a later frame.
        /// </summary>
        public static GameObject TryInstantiateModel(string subFolder, string assetName, Transform parent)
        {
            if (!ReferenceEquals(parent, null) && parent == null) return null;
            if (!TryNormalizeModelLocation(ref subFolder, ref assetName)) return null;
            HashSet<GameObject> rejected = null;
            foreach (var candidate in ModelCandidates(subFolder, assetName, includeLoose: false))
            {
                var model = TryInstantiatePrefab(candidate.prefab, assetName, parent, ref rejected);
                if (model != null) return model;
            }
            return null;
        }

        private static GameObject TryInstantiatePrefab(GameObject prefab, string key, Transform parent, ref HashSet<GameObject> rejected, Scene rootScene = default)
        {
            if (prefab == null || (rejected != null && rejected.Contains(prefab))) return null;
            GameObject instance = null;
            bool ready = false;
            try
            {
                instance = rootScene.IsValid()
                    ? UnityEngine.Object.Instantiate(prefab, new InstantiateParameters { scene = rootScene })
                    : UnityEngine.Object.Instantiate(prefab, parent, false);
                instance.name = Path.GetFileName(key);
                instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;
                ready = AaaGlbMeshFixer.TryPrepareModel(instance);
                if (ready) return instance;
                Debug.LogWarning($"[RuntimeModelLoader] Rejected incomplete model: {key}", prefab);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RuntimeModelLoader] Could not instantiate {key}: {ex.Message}", prefab);
            }
            finally
            {
                if (!ready && instance != null) DiscardInstance(instance);
            }
            (rejected ??= new HashSet<GameObject>()).Add(prefab);
            return null;
        }

        /// <summary>Also tries loose GLBs from disk, keeping partial imports out of the visible hierarchy.</summary>
        public static async Task<GameObject> TryInstantiateModelAsync(string subFolder, string assetName, Transform parent)
        {
            if (!TryNormalizeModelLocation(ref subFolder, ref assetName)) return null;
            HashSet<GameObject> rejected = null;
            bool needsParent = !ReferenceEquals(parent, null);
            if (needsParent && parent == null) return null;
            var rootScene = needsParent ? default : SceneManager.GetActiveScene();
            foreach (var candidate in ModelCandidates(subFolder, assetName, includeLoose: true))
            {
                if (needsParent ? parent == null : !rootScene.IsValid()) return null;
                if (candidate.path == null)
                {
                    var model = TryInstantiatePrefab(candidate.prefab, assetName, parent, ref rejected, rootScene);
                    if (model != null) return model;
                    continue;
                }
                string path = candidate.path;
                var holder = new GameObject(Path.GetFileName(assetName));
                RuntimeGltfAsset gltf = null;
                bool ready = false;
                try
                {
                    gltf = holder.AddComponent<RuntimeGltfAsset>();
                    gltf.LoadOnStartup = false;
                    holder.SetActive(false);
                    if (needsParent) holder.transform.SetParent(parent, false);
                    else if (holder.scene != rootScene) SceneManager.MoveGameObjectToScene(holder, rootScene);
                    // glTFast can instantiate a scene even after failing to decode a referenced texture.
                    var log = new GLTFast.Logging.CollectingLogger();
                    bool loaded = await gltf.LoadForHolder(new Uri(Path.GetFullPath(path)), log);
                    if (holder == null || (needsParent && parent == null)) return null;
                    if (log.Count != 0)
                    {
                        log.LogAll();
                        foreach (var item in log.Items)
                            if (item.Type == LogType.Error || item.Type == LogType.Exception) loaded = false;
                    }
                    if (!loaded) continue;
                    if (!AaaGlbMeshFixer.TryPrepareModel(holder))
                    {
                        Debug.LogWarning($"[RuntimeModelLoader] Rejected incomplete GLB: {path}");
                        continue;
                    }
                    holder.SetActive(true);
                    var animation = gltf.SceneInstance?.LegacyAnimation;
                    if (gltf.PlayAutomatically && animation != null && animation.isActiveAndEnabled && !animation.isPlaying)
                        animation.Play();
                    ready = true;
                    return holder;
                }
                catch (Exception ex)
                {
                    if (holder == null || (needsParent && parent == null)) return null;
                    Debug.LogWarning($"[RuntimeModelLoader] Could not load {path}: {ex.Message}");
                }
                finally
                {
                    if (!ready && holder != null)
                    {
                        if (gltf != null) gltf.Dispose();
                        DiscardInstance(holder);
                    }
                }
            }
            return null;
        }

        private static void DiscardInstance(GameObject instance)
        {
            instance.SetActive(false);
            instance.transform.SetParent(null, false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(instance);
            else UnityEngine.Object.DestroyImmediate(instance);
        }

        public static string FindGlbPath(string subFolder, string fileName)
        {
            if (!TryNormalizeLocation(ref subFolder, ref fileName)) return null;
            foreach (string location in ModelLocations(subFolder, fileName))
                foreach (string path in ModelPaths(location))
                    if (File.Exists(path)) return path;
            return null;
        }

        private static IEnumerable<(GameObject prefab, string path)> ModelCandidates(string folder, string key, bool includeLoose)
        {
            var registry = GameAssetRegistry.Instance;
            // Exhaust each requested location before considering a legacy short-name alias.
            foreach (string location in ModelLocations(folder, key))
            {
                var prefab = registry != null ? registry.GetModelForRepair(location) : null;
                if (prefab != null) yield return (prefab, null);
                var resource = Resources.Load<GameObject>("Models/" + location);
                if (resource != null) yield return (resource, null);
                if (!includeLoose) continue;
                foreach (string path in ModelPaths(location + ".glb"))
                    if (File.Exists(path)) yield return (null, path);
            }
            if (registry != null && key.IndexOf('/') >= 0)
            {
                var alias = registry.GetModelForRepair(Path.GetFileName(key));
                if (alias != null) yield return (alias, null);
            }
        }

        private static IEnumerable<string> ModelLocations(string folder, string key)
        {
            if (folder.Length != 0) yield return folder + "/" + key;
            yield return key;
        }

        private static IEnumerable<string> ModelPaths(string location)
        {
            yield return Path.Combine(Application.streamingAssetsPath, "Models", location);
            yield return Path.Combine(Application.dataPath, "Models", location);
        }

        private static bool TryNormalizeModelLocation(ref string folder, ref string fileName)
        {
            if (!TryNormalizeLocation(ref folder, ref fileName)) return false;
            fileName = GameAssetRegistry.NormalizeModelKey(fileName);
            string leaf = Path.GetFileName(fileName);
            return leaf.Length != 0 && leaf != "." && leaf != "..";
        }

        private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

        private static bool TryNormalizeLocation(ref string folder, ref string fileName)
        {
            folder = (folder ?? string.Empty).Trim().Replace('\\', '/');
            fileName = (fileName ?? string.Empty).Trim().Replace('\\', '/');
            if (folder.StartsWith("/", StringComparison.Ordinal)) return false;
            folder = folder.TrimEnd('/');
            string path = folder.Length == 0 ? fileName : folder + "/" + fileName;
            foreach (string part in path.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == ".." || part.IndexOf(':') >= 0
                    || part.IndexOfAny(InvalidNameChars) >= 0) return false;
            }
            return true;
        }

        public static Texture2D LoadTextureFromDiskOrResources(string subFolder, string fileName)
        {
            return LoadTextureFromDiskOrResources(subFolder, fileName, out _);
        }

        internal static Texture2D LoadTextureFromDiskOrResources(string subFolder, string fileName, out bool ownsTexture)
        {
            ownsTexture = false;
            if (!TryNormalizeLocation(ref subFolder, ref fileName)) return null;

            var registry = GameAssetRegistry.Instance;
            if (registry != null)
            {
                var regTex = registry.GetTexture(subFolder, fileName);
                if (regTex != null) return regTex;
            }

            string clean = Path.GetFileNameWithoutExtension(fileName);
            string relativeKey = Path.ChangeExtension(fileName, null);
            if (subFolder.Length != 0) relativeKey = subFolder + "/" + relativeKey;
            var res = Resources.Load<Texture2D>($"Art/{relativeKey}")
                ?? Resources.Load<Texture2D>($"Textures/{relativeKey}");
            if (res != null) return res;

            string[] paths =
            {
                Path.Combine(Application.streamingAssetsPath, "Art", subFolder, fileName),
                Path.Combine(Application.dataPath, "Art", subFolder, fileName),
                Path.Combine(Application.streamingAssetsPath, "Textures", subFolder, fileName),
                Path.Combine(Application.dataPath, "Textures", subFolder, fileName)
            };

            for (int i = 0; i < paths.Length; i++)
            {
                if (!File.Exists(paths[i])) continue;
                Texture2D texture = null;
                bool decoded = false;
                try
                {
                    byte[] bytes = File.ReadAllBytes(paths[i]);
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (!texture.LoadImage(bytes)) continue;
                    texture.name = clean;
                    texture.filterMode = FilterMode.Trilinear;
                    if (string.Equals(subFolder, "Decals", StringComparison.OrdinalIgnoreCase))
                        texture.anisoLevel = 4;
                    decoded = true;
                    ownsTexture = true;
                    return texture;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[RuntimeModelLoader] Failed loading texture {paths[i]}: {ex.Message}");
                }
                finally
                {
                    if (!decoded && texture != null)
                    {
                        if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
                        else UnityEngine.Object.DestroyImmediate(texture);
                    }
                }
            }
            return null;
        }

        private static readonly Dictionary<string, Font> FontCache =
            new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);

        public static Font LoadFontOrBuiltin(string preferredFileName = "03_Golos_Text.ttf")
        {
            if (string.IsNullOrWhiteSpace(preferredFileName)) preferredFileName = "03_Golos_Text.ttf";
            if (FontCache.TryGetValue(preferredFileName, out var cached) && cached != null)
            {
                return cached;
            }

            Font loaded = null;
            var registry = GameAssetRegistry.Instance;
            if (registry != null)
            {
                loaded = registry.GetFont(preferredFileName);
            }

            string clean = Path.GetFileNameWithoutExtension(preferredFileName);
            if (loaded == null)
            {
                loaded = Resources.Load<Font>($"Fonts/{clean}");
            }

#if UNITY_EDITOR
            if (loaded == null)
            {
                loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>($"Assets/Fonts/{preferredFileName}");
            }
#endif

            if (loaded == null && preferredFileName.IndexOf("CJK", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                loaded = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "WenQuanYi Micro Hei" },
                    28);
            }

            if (loaded == null)
            {
                loaded = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (loaded == null)
            {
                loaded = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans" }, 24);
            }

            if (loaded != null)
            {
                FontCache[preferredFileName] = loaded;
            }
            return loaded;
        }
    }

    internal sealed class RuntimeGltfAsset : GLTFast.GltfAsset
    {
        internal async Task<bool> LoadForHolder(Uri url, GLTFast.Logging.ICodeLogger logger)
        {
            var token = destroyCancellationToken;
            var pending = new GLTFast.GltfImport(logger: logger);
            try
            {
                if (!await pending.Load(url, ImportSettings, token)) return false;
                token.ThrowIfCancellationRequested();
                var scene = new GLTFast.GameObjectInstantiator(pending, transform, logger, InstantiationSettings);
                if (!await pending.InstantiateMainSceneAsync(scene, token)) return false;
                token.ThrowIfCancellationRequested();

                // GltfAsset.OnDestroy can now own disposal: no glTFast operation is in flight.
                Importer = pending;
                pending = null;
                SceneInstance = scene.SceneInstance;
                CurrentSceneId = Importer.DefaultSceneIndex;
                return true;
            }
            finally
            {
                pending?.Dispose();
            }
        }
    }
}
