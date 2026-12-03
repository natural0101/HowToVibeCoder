using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Clean runtime & editor GLB/Prefab loader with URP material safety.
    /// Uses glTFast when available (via compile define or reflection) or pre-imported Unity prefabs/Resources,
    /// falling back to clean stylized placeholder geometry so runtime never fails on missing assets.
    /// </summary>
    public static class RuntimeModelLoader
    {
        private static Shader _cachedUrpLit;
        private static Shader _cachedUrpUnlit;
        private static Shader _cachedParticleUnlit;

        public static Shader UrpLitShader
        {
            get
            {
                if (_cachedUrpLit == null)
                {
                    _cachedUrpLit = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Sprites/Default");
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
                    _cachedUrpUnlit = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Unlit/Color")
                        ?? Shader.Find("Sprites/Default");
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
                    _cachedParticleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Sprites/Default");
                }
                return _cachedParticleUnlit;
            }
        }

        public static Material CreateUrpLitMaterial(Color baseColor, float metallic = 0.05f, float smoothness = 0.35f, Color? emission = null)
        {
            var mat = new Material(UrpLitShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        public static Material CreateAdditiveHdrMaterial(Color hdrColor)
        {
            var mat = new Material(UrpParticleShader);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrColor);
            mat.renderQueue = 3000;
            return mat;
        }

        /// <summary>
        /// Tries to instantiate a model from GameAssetRegistry (standalone-safe), Resources/Models, or GLTFast disk fallback.
        /// Returns null if not found so caller can instantiate a tailored fallback mesh.
        /// </summary>
        public static GameObject TryInstantiateModel(string subFolder, string assetName, Transform parent)
        {
            if (string.IsNullOrEmpty(assetName)) return null;
            string cleanName = assetName;
            if (cleanName.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ||
                cleanName.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                cleanName = cleanName.Substring(0, cleanName.Length - 4);
            }

            GameObject prefab = null;
            var registry = GameAssetRegistry.Instance;
            if (registry != null)
            {
                prefab = registry.GetModel(subFolder, cleanName);
            }

            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>($"Models/{subFolder}/{cleanName}");
            }
            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>($"Models/{cleanName}");
            }

            if (prefab != null)
            {
                var inst = UnityEngine.Object.Instantiate(prefab, parent);
                inst.name = cleanName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                ReviewedSkinBoundsCatalog.Apply(inst,prefab);
                return inst;
            }

#if GLTFAST
            string glbPath = FindGlbPath(subFolder, cleanName + ".glb");
            if (!string.IsNullOrEmpty(glbPath))
            {
                var holder = new GameObject(cleanName);
                holder.transform.SetParent(parent, false);
                var gltf = holder.AddComponent<GLTFast.GltfAsset>();
                gltf.Url = "file://" + glbPath.Replace("\\", "/");
                return holder;
            }
#endif
            return null;
        }

        public static string FindGlbPath(string subFolder, string fileName)
        {
            string[] roots =
            {
                Path.Combine(Application.streamingAssetsPath, "Models", subFolder, fileName),
                Path.Combine(Application.dataPath, "Models", subFolder, fileName),
                Path.Combine(Application.streamingAssetsPath, "Models", fileName),
                Path.Combine(Application.dataPath, "Models", fileName)
            };
            for (int i = 0; i < roots.Length; i++)
            {
                if (File.Exists(roots[i])) return roots[i];
            }
            return null;
        }

        public static Texture2D LoadTextureFromDiskOrResources(string subFolder, string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;

            var registry = GameAssetRegistry.Instance;
            if (registry != null)
            {
                var regTex = registry.GetTexture(subFolder, fileName);
                if (regTex != null) return regTex;
            }

            string clean = Path.GetFileNameWithoutExtension(fileName);
            var res = Resources.Load<Texture2D>($"Art/{subFolder}/{clean}")
                ?? Resources.Load<Texture2D>($"Textures/{subFolder}/{clean}");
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
                try
                {
                    byte[] bytes = File.ReadAllBytes(paths[i]);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (tex.LoadImage(bytes))
                    {
                        tex.name = clean;
                        tex.filterMode = FilterMode.Trilinear;
                        return tex;
                    }
                    UnityEngine.Object.Destroy(tex);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[RuntimeModelLoader] Failed loading texture {paths[i]}: {ex.Message}");
                }
            }
            return null;
        }

        private static readonly Dictionary<string, Font> FontCache =
            new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);

        public static Font LoadFontOrBuiltin(string preferredFileName = "Onest-Bold.ttf")
        {
            if (string.IsNullOrWhiteSpace(preferredFileName)) preferredFileName = "Onest-Bold.ttf";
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
}
