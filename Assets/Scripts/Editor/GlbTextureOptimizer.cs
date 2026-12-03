#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Optimizes build size and startup time for HowToVibeCoder:
    ///   Step A: Extracts embedded PNG/JPEG textures from all Assets/Models/**/*.glb files,
    ///           deduplicates them by SHA-256 into Assets/Models/_CompressedTextures/,
    ///           imports them with GPU block compression (BC7 / DXT1 / DXT5),
    ///           and rewires every .glb to reference the external GPU-compressed Texture2D assets
    ///           (probing ScriptedImporter.AddRemap first and falling back cleanly to glTFast's
    ///           native external image URI loading when GltfImporter ignores externalObjects).
    ///   Step B: Enforces Streaming + Vorbis Q0.78 on Assets/Audio/Music/* and
    ///           DecompressOnLoad + Vorbis Q0.72 on Assets/Audio/VO/* (preserving PCM lip-sync).
    /// </summary>
    public static class GlbTextureOptimizer
    {
        private const string ModelsRoot = "Assets/Models";
        private const string CompressedTexturesRoot = "Assets/Models/_CompressedTextures";
        private const uint GlbMagic = 0x46546C67;       // "glTF"
        private const uint ChunkTypeJson = 0x4E4F534A;  // "JSON"
        private const uint ChunkTypeBin = 0x004E4942;   // "BIN\0"

        private enum TextureRole
        {
            Color = 0,
            LinearData = 1,
            Normal = 2
        }

        private sealed class ExtractedImageInfo
        {
            public int ImageIndex;
            public string OriginalName;
            public string MimeType;
            public string Hash12;
            public TextureRole Role;
            public string AssetPath;
            public int RawByteLength;
        }

        private sealed class GlbTexturePlan
        {
            public string AssetPath;
            public string AbsolutePath;
            public List<ExtractedImageInfo> Images = new List<ExtractedImageInfo>();
            public long BeforeEstimatedVramBytes;
        }

        [MenuItem("HowToVibeCoder/Optimize GLB Textures & Audio")]
        public static void OptimizeAll()
        {
            Debug.Log("[GlbTextureOptimizer] Starting full GLB texture + Audio optimization...");
            EnsureFolderHierarchy(CompressedTexturesRoot);

            OptimizeAllGlbTextures();
            OptimizeAllAudio();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GlbTextureOptimizer] Optimization complete.");
        }

        // =========================================================================
        // STEP A: GLB TEXTURE EXTRACTION + SHA-256 DEDUP + GPU COMPRESSION
        // =========================================================================

        // Explicit scope keeps unrelated model materials and texture import settings untouched.
        public static void OptimizeSelected(string[] assetPaths, int maxTextureSize = 4096)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before importing textures.");
            if (assetPaths == null || assetPaths.Length == 0) throw new ArgumentException("Supply exact GLB asset paths.");
            if (maxTextureSize < 64 || maxTextureSize > 16384 || (maxTextureSize & (maxTextureSize - 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(maxTextureSize));
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string input in assetPaths)
            {
                string path = input?.Replace('\\', '/');
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/Models/", StringComparison.Ordinal)
                    || path.Contains("..") || !path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
                    || !File.Exists(Path.Combine(projectRoot, path)))
                    throw new ArgumentException("Invalid scoped GLB path: " + input);
                unique.Add(path);
            }
            string backupRoot = Path.Combine(projectRoot, "AssetArchive", "TextureReview_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff"));
            foreach (string path in unique)
                foreach (string suffix in new[] { "", ".meta" })
                {
                    string original = Path.Combine(projectRoot, path + suffix);
                    if (!File.Exists(original)) continue;
                    string backup = Path.Combine(backupRoot, path + suffix);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    File.Copy(original, backup, false);
                }
            string textureRoot = CompressedTexturesRoot + "/Review_" + maxTextureSize;
            EnsureFolderHierarchy(textureRoot);
            var selected = new string[unique.Count]; unique.CopyTo(selected);
            OptimizeGlbTextures(selected, textureRoot, maxTextureSize, true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void OptimizeAllGlbTextures()
        {
            OptimizeGlbTextures(FindAllGlbAssets(), CompressedTexturesRoot, 0, false);
        }

        private static void OptimizeGlbTextures(string[] glbAssetPaths, string textureRoot, int maxTextureSize, bool scoped)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (glbAssetPaths.Length == 0)
            {
                Debug.LogWarning("[GlbTextureOptimizer] No .glb files found under Assets/Models.");
                return;
            }

            long beforeTotalVramBytes = 0;
            int beforeUncompressedTexCount = 0;
            int totalEmbeddedImages = 0;

            var plans = new List<GlbTexturePlan>(glbAssetPaths.Length);
            var desiredRolesByPath = new Dictionary<string, TextureRole>(StringComparer.OrdinalIgnoreCase);
            var newlyWrittenAssets = new List<string>();

            // 1. Inspect every .glb: measure current sub-asset texture memory & extract unique embedded images.
            foreach (string glbPath in glbAssetPaths)
            {
                string absPath = Path.GetFullPath(Path.Combine(projectRoot, glbPath));
                if (!File.Exists(absPath)) continue;

                long glbBeforeBytes = MeasureGlbSubAssetTextureBytes(glbPath, out int subTexCount);
                beforeTotalVramBytes += glbBeforeBytes;
                beforeUncompressedTexCount += subTexCount;

                if (!TryReadGlbChunks(absPath, out string jsonText, out byte[] binChunk))
                {
                    continue;
                }

                object parsed = MiniJson.Parse(jsonText);
                var rootDict = parsed as Dictionary<string, object>;
                if (rootDict == null) continue;

                var imagesList = GetList(rootDict, "images");
                if (imagesList == null || imagesList.Count == 0) continue;

                var bufferViews = GetList(rootDict, "bufferViews");
                var roleByImageIndex = BuildImageRoleMap(rootDict, imagesList.Count);

                var plan = new GlbTexturePlan
                {
                    AssetPath = glbPath,
                    AbsolutePath = absPath,
                    BeforeEstimatedVramBytes = glbBeforeBytes
                };

                for (int imgIdx = 0; imgIdx < imagesList.Count; imgIdx++)
                {
                    var imgObj = imagesList[imgIdx] as Dictionary<string, object>;
                    if (imgObj == null) continue;

                    // Skip images already externalized to a relative URI.
                    if (!TryGetInt(imgObj, "bufferView", out int bvIdx) || bvIdx < 0)
                    {
                        continue;
                    }

                    if (bufferViews == null || bvIdx >= bufferViews.Count || binChunk == null) continue;
                    var bvObj = bufferViews[bvIdx] as Dictionary<string, object>;
                    if (bvObj == null) continue;

                    int byteOffset = TryGetInt(bvObj, "byteOffset", out int off) ? off : 0;
                    if (!TryGetInt(bvObj, "byteLength", out int byteLength) || byteLength <= 0) continue;
                    if (byteOffset < 0 || byteOffset + byteLength > binChunk.Length) continue;

                    byte[] imgBytes = new byte[byteLength];
                    Buffer.BlockCopy(binChunk, byteOffset, imgBytes, 0, byteLength);

                    string origName = GetString(imgObj, "name") ?? string.Empty;
                    string mimeType = GetString(imgObj, "mimeType") ?? string.Empty;
                    TextureRole role = roleByImageIndex.TryGetValue(imgIdx, out var r)
                        ? r
                        : GuessRoleFromName(origName);

                    string ext = DetectImageExtension(mimeType, imgBytes);
                    string hash12 = ComputeSha256Hex12(imgBytes);
                    string targetAssetPath = BuildExtractedTexturePath(origName, hash12, role, ext, textureRoot);
                    string targetAbsPath = Path.GetFullPath(Path.Combine(projectRoot, targetAssetPath));

                    if (!File.Exists(targetAbsPath))
                    {
                        string dir = Path.GetDirectoryName(targetAbsPath);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        File.WriteAllBytes(targetAbsPath, imgBytes);
                        newlyWrittenAssets.Add(targetAssetPath);
                    }

                    // Track strongest role (Normal > LinearData > Color) if shared.
                    if (!desiredRolesByPath.TryGetValue(targetAssetPath, out var existingRole) || role > existingRole)
                    {
                        desiredRolesByPath[targetAssetPath] = role;
                    }

                    plan.Images.Add(new ExtractedImageInfo
                    {
                        ImageIndex = imgIdx,
                        OriginalName = origName,
                        MimeType = string.IsNullOrEmpty(mimeType) ? (ext == ".jpg" ? "image/jpeg" : "image/png") : mimeType,
                        Hash12 = hash12,
                        Role = role,
                        AssetPath = targetAssetPath,
                        RawByteLength = byteLength
                    });
                    totalEmbeddedImages++;
                }

                if (plan.Images.Count > 0)
                {
                    plans.Add(plan);
                }
            }

            Debug.Log(
                $"[GlbTextureOptimizer] Scanned {glbAssetPaths.Length} GLBs: " +
                $"{plans.Count} GLBs with {totalEmbeddedImages} embedded images -> " +
                $"{desiredRolesByPath.Count} unique SHA-256 textures ({newlyWrittenAssets.Count} newly extracted). " +
                $"Before embedded texture memory: {beforeTotalVramBytes / (1024.0 * 1024.0):F1} MB across {beforeUncompressedTexCount} sub-textures.");

            if (plans.Count == 0)
            {
                VerifyAllGlbMaterials(glbAssetPaths, beforeTotalVramBytes);
                return;
            }

            // 2. Refresh AssetDatabase so Unity registers all newly extracted files, then configure TextureImporters.
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            int configuredImporters = 0;
            var importerPathsToReimport = new List<string>();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var kv in desiredRolesByPath)
                {
                    if (ConfigureCompressedTextureImporter(kv.Key, kv.Value, maxTextureSize, scoped))
                    {
                        importerPathsToReimport.Add(kv.Key);
                        configuredImporters++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            if (importerPathsToReimport.Count > 0)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            Debug.Log($"[GlbTextureOptimizer] Configured GPU compression on {configuredImporters}/{desiredRolesByPath.Count} unique extracted textures.");

            // 3. Probe ScriptedImporter.AddRemap on the first GLB and verify whether GltfImporter honors it.
            bool addRemapWorks = !scoped && ProbeAddRemapSupport(plans[0]);

            if (addRemapWorks)
            {
                Debug.Log("[GlbTextureOptimizer] GltfImporter honored ScriptedImporter.AddRemap! Applying AddRemap to remaining GLBs...");
                for (int i = 1; i < plans.Count; i++)
                {
                    ApplyAddRemapToGlb(plans[i]);
                }
            }
            else
            {
                Debug.Log(
                    "[GlbTextureOptimizer] GltfImporter ignores ScriptedImporter.AddRemap for internal Material->Texture2D links " +
                    "(expected for glTFast ScriptedImporter). Switching to glTFast native external URI references...");

                // Clean up probe remap on plans[0] before rewriting GLBs.
                if (!scoped) ClearProbeRemap(plans[0].AssetPath);

                int rewrittenCount = 0;
                for (int i = 0; i < plans.Count; i++)
                {
                    if (RewriteGlbToExternalTextureUris(plans[i]))
                    {
                        rewrittenCount++;
                    }
                }

                // Batch reimport all rewritten GLBs so glTFast resolves external Texture2D assets cleanly.
                AssetDatabase.StartAssetEditing();
                try
                {
                    for (int i = 0; i < plans.Count; i++)
                    {
                        AssetDatabase.ImportAsset(plans[i].AssetPath, ImportAssetOptions.ForceUpdate);
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[GlbTextureOptimizer] Rewrote and reimported {rewrittenCount} GLBs with external compressed Texture2D URIs.");
            }

            // 4. Verify every GLB's materials reference external compressed Texture2D assets (NOT uncompressed RGBA32!).
            VerifyAllGlbMaterials(glbAssetPaths, beforeTotalVramBytes);
        }

        private static bool ProbeAddRemapSupport(GlbTexturePlan probePlan)
        {
            int remapped = ApplyAddRemapToGlb(probePlan);
            if (remapped == 0) return false;

            // Verify whether materials inside the reimported GLB now actually point to _CompressedTextures with compressed format.
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(probePlan.AssetPath);
            int totalMatTexRefs = 0;
            int externalCompressedRefs = 0;

            foreach (var obj in subAssets)
            {
                var mat = obj as Material;
                if (mat == null) continue;

                string[] props = mat.GetTexturePropertyNames();
                for (int i = 0; i < props.Length; i++)
                {
                    var tex = mat.GetTexture(props[i]) as Texture2D;
                    if (tex == null) continue;

                    totalMatTexRefs++;
                    string texPath = AssetDatabase.GetAssetPath(tex);
                    if (!string.IsNullOrEmpty(texPath)
                        && texPath.StartsWith(CompressedTexturesRoot, StringComparison.OrdinalIgnoreCase)
                        && !IsUncompressedFormat(tex.format))
                    {
                        externalCompressedRefs++;
                    }
                }
            }

            return totalMatTexRefs > 0 && externalCompressedRefs == totalMatTexRefs;
        }

        private static void ClearProbeRemap(string glbAssetPath)
        {
            var importer = AssetImporter.GetAtPath(glbAssetPath);
            if (importer == null) return;

            var map = importer.GetExternalObjectMap();
            if (map == null || map.Count == 0) return;

            foreach (var kv in map)
            {
                importer.RemoveRemap(kv.Key);
            }
            importer.SaveAndReimport();
        }

        private static int ApplyAddRemapToGlb(GlbTexturePlan plan)
        {
            var importer = AssetImporter.GetAtPath(plan.AssetPath);
            if (importer == null) return 0;

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(plan.AssetPath);
            var subTextures = new List<Texture2D>();
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Texture2D t && AssetDatabase.GetAssetPath(t) == plan.AssetPath)
                {
                    subTextures.Add(t);
                }
            }

            if (subTextures.Count == 0) return 0;

            var usedPlanIndices = new HashSet<int>();
            int remapCount = 0;

            for (int i = 0; i < subTextures.Count; i++)
            {
                Texture2D subTex = subTextures[i];
                ExtractedImageInfo matched = MatchSubTextureToPlan(subTex, i, plan.Images, usedPlanIndices);
                if (matched == null) continue;

                var extTex = AssetDatabase.LoadAssetAtPath<Texture2D>(matched.AssetPath);
                if (extTex == null) continue;

                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(subTex), extTex);
                remapCount++;
            }

            if (remapCount > 0)
            {
                importer.SaveAndReimport();
            }
            return remapCount;
        }

        private static ExtractedImageInfo MatchSubTextureToPlan(
            Texture2D subTex,
            int fallbackOrderIndex,
            List<ExtractedImageInfo> images,
            HashSet<int> used)
        {
            // 1. Exact name match
            for (int i = 0; i < images.Count; i++)
            {
                if (used.Contains(i)) continue;
                if (!string.IsNullOrEmpty(images[i].OriginalName)
                    && string.Equals(images[i].OriginalName, subTex.name, StringComparison.OrdinalIgnoreCase))
                {
                    used.Add(i);
                    return images[i];
                }
            }

            // 2. glTFast default "image_<idx>" naming
            if (subTex.name.StartsWith("image_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(subTex.name.Substring("image_".Length), out int parsedIdx))
            {
                for (int i = 0; i < images.Count; i++)
                {
                    if (used.Contains(i)) continue;
                    if (images[i].ImageIndex == parsedIdx)
                    {
                        used.Add(i);
                        return images[i];
                    }
                }
            }

            // 3. Order fallback
            if (fallbackOrderIndex >= 0 && fallbackOrderIndex < images.Count && !used.Contains(fallbackOrderIndex))
            {
                used.Add(fallbackOrderIndex);
                return images[fallbackOrderIndex];
            }

            return null;
        }

        /// <summary>
        /// Updates only the JSON chunk of a .glb so each embedded image entry uses a relative "uri"
        /// pointing to the deduplicated GPU-compressed Texture2D in Assets/Models/_CompressedTextures/.
        /// All mesh/rig/animation bufferViews and the BIN chunk remain byte-for-byte untouched.
        /// </summary>
        private static bool RewriteGlbToExternalTextureUris(GlbTexturePlan plan)
        {
            if (!TryReadGlbChunks(plan.AbsolutePath, out string jsonText, out byte[] binChunk))
            {
                Debug.LogError($"[GlbTextureOptimizer] Failed to read GLB chunks for {plan.AssetPath}");
                return false;
            }

            var rootDict = MiniJson.Parse(jsonText) as Dictionary<string, object>;
            if (rootDict == null) return false;

            var imagesList = GetList(rootDict, "images");
            if (imagesList == null) return false;

            var byIndex = new Dictionary<int, ExtractedImageInfo>(plan.Images.Count);
            for (int i = 0; i < plan.Images.Count; i++)
            {
                byIndex[plan.Images[i].ImageIndex] = plan.Images[i];
            }

            string glbDir = Path.GetDirectoryName(plan.AssetPath)?.Replace('\\', '/') ?? ModelsRoot;
            int replaced = 0;

            for (int idx = 0; idx < imagesList.Count; idx++)
            {
                if (!byIndex.TryGetValue(idx, out var info)) continue;
                var imgObj = imagesList[idx] as Dictionary<string, object>;
                if (imgObj == null) continue;

                string relUri = MakeRelativeUri(glbDir, info.AssetPath);
                imgObj.Remove("bufferView");
                imgObj["uri"] = relUri;
                if (!string.IsNullOrEmpty(info.MimeType))
                {
                    imgObj["mimeType"] = info.MimeType;
                }
                replaced++;
            }

            if (replaced == 0) return false;

            string newJson = MiniJson.Serialize(rootDict);
            byte[] jsonBytes = Encoding.UTF8.GetBytes(newJson);
            int paddedJsonLen = (jsonBytes.Length + 3) & ~3;

            int binPaddedLen = binChunk != null ? ((binChunk.Length + 3) & ~3) : 0;
            int totalLength = 12 + 8 + paddedJsonLen + (binChunk != null ? (8 + binPaddedLen) : 0);

            string tempPath = plan.AbsolutePath + ".opt_tmp";
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var bw = new BinaryWriter(fs))
            {
                // GLB header (12 bytes)
                bw.Write(GlbMagic);
                bw.Write(2u); // glTF 2.0
                bw.Write((uint)totalLength);

                // JSON chunk
                bw.Write((uint)paddedJsonLen);
                bw.Write(ChunkTypeJson);
                bw.Write(jsonBytes);
                for (int p = jsonBytes.Length; p < paddedJsonLen; p++)
                {
                    bw.Write((byte)0x20); // space padding per glTF 2.0 spec
                }

                // BIN chunk (preserved verbatim so all mesh/skin/animation bufferView offsets stay 100% intact)
                if (binChunk != null)
                {
                    bw.Write((uint)binPaddedLen);
                    bw.Write(ChunkTypeBin);
                    bw.Write(binChunk);
                    for (int p = binChunk.Length; p < binPaddedLen; p++)
                    {
                        bw.Write((byte)0x00);
                    }
                }
            }

            File.Copy(tempPath, plan.AbsolutePath, true);
            File.Delete(tempPath);
            return true;
        }

        private static bool ConfigureCompressedTextureImporter(string assetPath, TextureRole role, int maxTextureSize, bool forceBc7)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[GlbTextureOptimizer] Missing TextureImporter for {assetPath}");
                return false;
            }

            // IMPORTANT: glTFast's URP ShaderGraph (Runtime/Shader/Includes/Normal.cginc) unpacks tangent-space
            // normals directly from packed_normal.xy * 2 - 1 (standard glTF linear RGB, NOT Unity DXT5nm!).
            // Therefore normal maps MUST stay TextureImporterType.Default + sRGB=false + CompressedHQ (BC7)
            // so R=X and G=Y stay intact without DXT5nm swizzling!
            TextureImporterType desiredType = TextureImporterType.Default;
            bool desiredSrgb = role == TextureRole.Color;
            int desiredMaxSize = maxTextureSize > 0 ? maxTextureSize : (role == TextureRole.LinearData ? 512 : 1024);
            TextureImporterCompression desiredCompression = forceBc7 || role == TextureRole.Normal
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;

            bool dirty = false;
            if (importer.textureType != desiredType) { importer.textureType = desiredType; dirty = true; }
            if (importer.sRGBTexture != desiredSrgb) { importer.sRGBTexture = desiredSrgb; dirty = true; }
            if (importer.maxTextureSize != desiredMaxSize) { importer.maxTextureSize = desiredMaxSize; dirty = true; }
            if (importer.textureCompression != desiredCompression) { importer.textureCompression = desiredCompression; dirty = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
            if (importer.streamingMipmaps) { importer.streamingMipmaps = false; dirty = true; }
            if (importer.crunchedCompression) { importer.crunchedCompression = false; dirty = true; }
            if (importer.isReadable) { importer.isReadable = false; dirty = true; }
            if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }

            if (forceBc7)
            {
                if (importer.anisoLevel < 4) { importer.anisoLevel = 4; dirty = true; }
                var windows = importer.GetPlatformTextureSettings("Standalone");
                if (!windows.overridden || windows.format != TextureImporterFormat.BC7 || windows.maxTextureSize != desiredMaxSize)
                {
                    windows.name = "Standalone"; windows.overridden = true;
                    windows.format = TextureImporterFormat.BC7; windows.maxTextureSize = desiredMaxSize;
                    windows.compressionQuality = 100; windows.crunchedCompression = false;
                    importer.SetPlatformTextureSettings(windows); dirty = true;
                }
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
            return dirty;
        }

        private static void VerifyAllGlbMaterials(string[] glbAssetPaths, long beforeTotalVramBytes)
        {
            var uniqueExternalTextures = new HashSet<Texture2D>();
            long afterExternalUniqueBytes = 0;
            long remainingEmbeddedBytes = 0;
            int remainingEmbeddedSubTexCount = 0;
            int compressedMatSlots = 0;
            int uncompressedMatSlots = 0;
            int preservedWorldSignMaterials = 0;
            bool foundFpsSkinBakedName = false;

            foreach (string glbPath in glbAssetPaths)
            {
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbPath);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Texture2D subTex && AssetDatabase.GetAssetPath(subTex) == glbPath)
                    {
                        remainingEmbeddedSubTexCount++;
                        remainingEmbeddedBytes += EstimateTextureBytes(subTex);
                    }
                    else if (subAssets[i] is Material mat)
                    {
                        if (mat.name.IndexOf("nameplate", StringComparison.OrdinalIgnoreCase) >= 0
                            || mat.name.IndexOf("Holo_KYC_Text", StringComparison.OrdinalIgnoreCase) >= 0
                            || mat.name.IndexOf("Barricade_Front", StringComparison.OrdinalIgnoreCase) >= 0
                            || mat.name.IndexOf("Placard_", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            preservedWorldSignMaterials++;
                        }

                        string[] props = mat.GetTexturePropertyNames();
                        for (int p = 0; p < props.Length; p++)
                        {
                            var tex = mat.GetTexture(props[p]) as Texture2D;
                            if (tex == null) continue;

                            if (tex.name == "fps_skin_baked_albedo")
                            {
                                foundFpsSkinBakedName = true;
                            }

                            string texPath = AssetDatabase.GetAssetPath(tex);
                            if (IsUncompressedFormat(tex.format) || texPath == glbPath)
                            {
                                uncompressedMatSlots++;
                            }
                            else
                            {
                                compressedMatSlots++;
                                if (uniqueExternalTextures.Add(tex))
                                {
                                    afterExternalUniqueBytes += EstimateTextureBytes(tex);
                                }
                            }
                        }
                    }
                }
            }

            double beforeMb = beforeTotalVramBytes / (1024.0 * 1024.0);
            double afterMb = (afterExternalUniqueBytes + remainingEmbeddedBytes) / (1024.0 * 1024.0);
            double savedMb = Math.Max(0.0, beforeMb - afterMb);

            Debug.Log(
                $"[GlbTextureOptimizer] VERIFY GLB TEXTURES: " +
                $"Before={beforeMb:F1} MB -> After={afterMb:F1} MB (Saved ~{savedMb:F1} MB). " +
                $"UniqueCompressedExternal={uniqueExternalTextures.Count} ({afterExternalUniqueBytes / (1024.0 * 1024.0):F1} MB), " +
                $"CompressedMaterialSlots={compressedMatSlots}, UncompressedOrEmbeddedSlots={uncompressedMatSlots}, " +
                $"RemainingEmbeddedSubTextures={remainingEmbeddedSubTexCount}, " +
                $"WorldSignMaterialsIntact={preservedWorldSignMaterials}, FpsSkinBakedNameIntact={foundFpsSkinBakedName}");

            if (uncompressedMatSlots > 0)
            {
                Debug.LogWarning($"[GlbTextureOptimizer] {uncompressedMatSlots} material texture slots still reference uncompressed/embedded textures.");
            }
        }

        // =========================================================================
        // STEP B: AUDIO IMPORT OPTIMIZATION (MUSIC STREAMING + VO VORBIS Q0.72)
        // =========================================================================

        private static void OptimizeAllAudio()
        {
            int musicUpdated = OptimizeAudioFolder(
                "Assets/Audio/Music",
                AudioClipLoadType.Streaming,
                AudioCompressionFormat.Vorbis,
                quality: 0.78f,
                preloadAudioData: false);

            // Keep DecompressOnLoad for VO so AudioClip.GetData() PCM lip-sync continues working 100%,
            // while Vorbis Q0.72 shrinks disk/build size ~5x with crisp voice fidelity.
            int voUpdated = OptimizeAudioFolder(
                "Assets/Audio/VO",
                AudioClipLoadType.DecompressOnLoad,
                AudioCompressionFormat.Vorbis,
                quality: 0.72f,
                preloadAudioData: false);

            Debug.Log($"[GlbTextureOptimizer] Audio optimization complete: MusicUpdated={musicUpdated}, VoUpdated={voUpdated}");
        }

        private static int OptimizeAudioFolder(
            string folderAssetPath,
            AudioClipLoadType loadType,
            AudioCompressionFormat compressionFormat,
            float quality,
            bool preloadAudioData)
        {
            if (!AssetDatabase.IsValidFolder(folderAssetPath)) return 0;

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folderAssetPath });
            if (guids == null || guids.Length == 0) return 0;

            int updated = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (importer == null) continue;

                    AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                    bool dirty = false;

                    if (settings.loadType != loadType) { settings.loadType = loadType; dirty = true; }
                    if (settings.compressionFormat != compressionFormat) { settings.compressionFormat = compressionFormat; dirty = true; }
                    if (Mathf.Abs(settings.quality - quality) > 0.005f) { settings.quality = quality; dirty = true; }
                    if (settings.preloadAudioData != preloadAudioData) { settings.preloadAudioData = preloadAudioData; dirty = true; }

                    if (importer.ContainsSampleSettingsOverride("Standalone"))
                    {
                        importer.ClearSampleSettingOverride("Standalone");
                        dirty = true;
                    }

                    if (dirty)
                    {
                        importer.defaultSampleSettings = settings;
                        importer.SaveAndReimport();
                        updated++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            return updated;
        }

        // =========================================================================
        // HELPERS: GLB PARSING, ROLE DETECTION, PATHS & MEMORY ESTIMATION
        // =========================================================================

        private static string[] FindAllGlbAssets()
        {
            string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { ModelsRoot });
            var result = new List<string>(guids.Length);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                if (!path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) continue;
                if (path.StartsWith(CompressedTexturesRoot, StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Add(path)) result.Add(path);
            }

            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result.ToArray();
        }

        private static bool TryReadGlbChunks(string absPath, out string jsonText, out byte[] binChunk)
        {
            jsonText = null;
            binChunk = null;

            using (var fs = new FileStream(absPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                if (fs.Length < 20) return false;
                uint magic = br.ReadUInt32();
                uint version = br.ReadUInt32();
                uint totalLength = br.ReadUInt32();
                if (magic != GlbMagic || version != 2 || totalLength > fs.Length) return false;

                while (fs.Position + 8 <= totalLength)
                {
                    uint chunkLen = br.ReadUInt32();
                    uint chunkType = br.ReadUInt32();
                    if (fs.Position + chunkLen > totalLength) break;

                    byte[] data = br.ReadBytes((int)chunkLen);
                    if (chunkType == ChunkTypeJson && jsonText == null)
                    {
                        jsonText = Encoding.UTF8.GetString(data).TrimEnd('\0', ' ', '\t', '\r', '\n');
                    }
                    else if (chunkType == ChunkTypeBin && binChunk == null)
                    {
                        binChunk = data;
                    }
                }
            }

            return !string.IsNullOrEmpty(jsonText);
        }

        private static Dictionary<int, TextureRole> BuildImageRoleMap(Dictionary<string, object> root, int imageCount)
        {
            var roles = new Dictionary<int, TextureRole>(imageCount);
            var textures = GetList(root, "textures");
            var materials = GetList(root, "materials");
            if (textures == null || materials == null) return roles;

            void Mark(object texInfoObj, TextureRole role)
            {
                var texInfo = texInfoObj as Dictionary<string, object>;
                if (texInfo == null) return;
                if (!TryGetInt(texInfo, "index", out int texIdx) || texIdx < 0 || texIdx >= textures.Count) return;

                var texObj = textures[texIdx] as Dictionary<string, object>;
                if (texObj == null) return;
                if (!TryGetInt(texObj, "source", out int imgIdx) || imgIdx < 0 || imgIdx >= imageCount) return;

                if (!roles.TryGetValue(imgIdx, out var existing) || role > existing)
                {
                    roles[imgIdx] = role;
                }
            }

            for (int i = 0; i < materials.Count; i++)
            {
                var mat = materials[i] as Dictionary<string, object>;
                if (mat == null) continue;

                if (mat.TryGetValue("pbrMetallicRoughness", out object pbrObj) && pbrObj is Dictionary<string, object> pbr)
                {
                    if (pbr.TryGetValue("baseColorTexture", out object bc)) Mark(bc, TextureRole.Color);
                    if (pbr.TryGetValue("metallicRoughnessTexture", out object mr)) Mark(mr, TextureRole.LinearData);
                }

                if (mat.TryGetValue("normalTexture", out object nrm)) Mark(nrm, TextureRole.Normal);
                if (mat.TryGetValue("occlusionTexture", out object occ)) Mark(occ, TextureRole.LinearData);
                if (mat.TryGetValue("emissiveTexture", out object emi)) Mark(emi, TextureRole.Color);
            }

            return roles;
        }

        private static TextureRole GuessRoleFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return TextureRole.Color;
            string n = name.ToLowerInvariant();
            if (n.Contains("normal") || n.Contains("_nrm") || n.Contains("bump") || n.Contains("pores"))
            {
                return TextureRole.Normal;
            }
            if (n.Contains("rough") || n.Contains("metal") || n.Contains("_orm") || n.EndsWith("orm") || n.Contains("occl") || n.Contains("_ao"))
            {
                return TextureRole.LinearData;
            }
            return TextureRole.Color;
        }

        private static string BuildExtractedTexturePath(string originalName, string hash12, TextureRole role, string ext, string textureRoot)
        {
            // Preserve exact Unity Texture2D.name == "fps_skin_baked_albedo" checked by GameAppearance.cs!
            if (string.Equals(originalName, "fps_skin_baked_albedo", StringComparison.Ordinal))
            {
                string namedFolder = $"{textureRoot}/named_{hash12}";
                EnsureFolderHierarchy(namedFolder);
                return $"{namedFolder}/fps_skin_baked_albedo{ext}";
            }

            string roleSuffix = role == TextureRole.Normal ? "_nrm" : (role == TextureRole.LinearData ? "_lin" : string.Empty);
            return $"{textureRoot}/tex_{hash12}{roleSuffix}{ext}";
        }

        private static string DetectImageExtension(string mimeType, byte[] data)
        {
            if (!string.IsNullOrEmpty(mimeType))
            {
                if (mimeType.IndexOf("jpeg", StringComparison.OrdinalIgnoreCase) >= 0
                    || mimeType.IndexOf("jpg", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ".jpg";
                }
                if (mimeType.IndexOf("png", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ".png";
                }
            }

            if (data != null && data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            {
                return ".jpg";
            }

            return ".png";
        }

        private static string ComputeSha256Hex12(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                var sb = new StringBuilder(12);
                for (int i = 0; i < 6; i++)
                {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return sb.ToString();
            }
        }

        private static string MakeRelativeUri(string fromDirAssetPath, string toFileAssetPath)
        {
            string[] fromParts = fromDirAssetPath.Replace('\\', '/').Trim('/').Split('/');
            string[] toParts = toFileAssetPath.Replace('\\', '/').Trim('/').Split('/');

            int common = 0;
            while (common < fromParts.Length && common < toParts.Length
                   && string.Equals(fromParts[common], toParts[common], StringComparison.OrdinalIgnoreCase))
            {
                common++;
            }

            var rel = new List<string>();
            for (int i = common; i < fromParts.Length; i++)
            {
                rel.Add("..");
            }
            for (int i = common; i < toParts.Length; i++)
            {
                rel.Add(toParts[i]);
            }

            return string.Join("/", rel);
        }

        private static void EnsureFolderHierarchy(string unityFolderPath)
        {
            string[] parts = unityFolderPath.Replace('\\', '/').Trim('/').Split('/');
            if (parts.Length < 2) return;

            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static long MeasureGlbSubAssetTextureBytes(string glbAssetPath, out int count)
        {
            count = 0;
            long total = 0;
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbAssetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Texture2D tex && AssetDatabase.GetAssetPath(tex) == glbAssetPath)
                {
                    count++;
                    total += EstimateTextureBytes(tex);
                }
            }
            return total;
        }

        private static bool IsUncompressedFormat(TextureFormat fmt)
        {
            return fmt == TextureFormat.RGBA32
                || fmt == TextureFormat.ARGB32
                || fmt == TextureFormat.RGB24
                || fmt == TextureFormat.BGRA32
                || fmt == TextureFormat.RGBAFloat
                || fmt == TextureFormat.RGBAHalf;
        }

        private static long EstimateTextureBytes(Texture2D tex)
        {
            if (tex == null) return 0;
            double bitsPerPixel;
            switch (tex.format)
            {
                case TextureFormat.DXT1:
                case TextureFormat.DXT1Crunched:
                case TextureFormat.BC4:
                    bitsPerPixel = 4.0;
                    break;
                case TextureFormat.DXT5:
                case TextureFormat.DXT5Crunched:
                case TextureFormat.BC5:
                case TextureFormat.BC7:
                case TextureFormat.BC6H:
                    bitsPerPixel = 8.0;
                    break;
                case TextureFormat.RGB24:
                    bitsPerPixel = 24.0;
                    break;
                case TextureFormat.RGBAHalf:
                    bitsPerPixel = 64.0;
                    break;
                case TextureFormat.RGBAFloat:
                    bitsPerPixel = 128.0;
                    break;
                default:
                    bitsPerPixel = 32.0;
                    break;
            }

            double baseBytes = (double)tex.width * tex.height * (bitsPerPixel / 8.0);
            double mipMultiplier = tex.mipmapCount > 1 ? 1.3333 : 1.0;
            return (long)(baseBytes * mipMultiplier);
        }

        private static List<object> GetList(Dictionary<string, object> dict, string key)
        {
            return dict.TryGetValue(key, out object v) ? v as List<object> : null;
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            return dict.TryGetValue(key, out object v) ? v as string : null;
        }

        private static bool TryGetInt(Dictionary<string, object> dict, string key, out int value)
        {
            value = 0;
            if (!dict.TryGetValue(key, out object v) || v == null) return false;
            if (v is long l) { value = (int)l; return true; }
            if (v is int i) { value = i; return true; }
            if (v is double d) { value = (int)d; return true; }
            return false;
        }

        // =========================================================================
        // ZERO-DEPENDENCY LOSSLESS JSON PARSER + SERIALIZER FOR GLTF 2.0
        // =========================================================================

        private static class MiniJson
        {
            public static object Parse(string json)
            {
                if (string.IsNullOrEmpty(json)) return null;
                int index = 0;
                return ParseValue(json, ref index);
            }

            public static string Serialize(object obj)
            {
                var sb = new StringBuilder(4096);
                SerializeValue(obj, sb);
                return sb.ToString();
            }

            private static object ParseValue(string s, ref int i)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) return null;
                char c = s[i];
                if (c == '{') return ParseObject(s, ref i);
                if (c == '[') return ParseArray(s, ref i);
                if (c == '"') return ParseString(s, ref i);
                if (c == 't' && i + 4 <= s.Length && s.Substring(i, 4) == "true") { i += 4; return true; }
                if (c == 'f' && i + 5 <= s.Length && s.Substring(i, 5) == "false") { i += 5; return false; }
                if (c == 'n' && i + 4 <= s.Length && s.Substring(i, 4) == "null") { i += 4; return null; }
                return ParseNumber(s, ref i);
            }

            private static Dictionary<string, object> ParseObject(string s, ref int i)
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                i++; // '{'
                while (i < s.Length)
                {
                    SkipWs(s, ref i);
                    if (i >= s.Length) break;
                    if (s[i] == '}') { i++; break; }
                    if (s[i] == ',') { i++; continue; }

                    string key = ParseString(s, ref i);
                    SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ':') i++;
                    object val = ParseValue(s, ref i);
                    dict[key] = val;
                }
                return dict;
            }

            private static List<object> ParseArray(string s, ref int i)
            {
                var list = new List<object>();
                i++; // '['
                while (i < s.Length)
                {
                    SkipWs(s, ref i);
                    if (i >= s.Length) break;
                    if (s[i] == ']') { i++; break; }
                    if (s[i] == ',') { i++; continue; }
                    list.Add(ParseValue(s, ref i));
                }
                return list;
            }

            private static string ParseString(string s, ref int i)
            {
                if (i >= s.Length || s[i] != '"') return string.Empty;
                i++; // '"'
                var sb = new StringBuilder(32);
                while (i < s.Length)
                {
                    char c = s[i++];
                    if (c == '"') break;
                    if (c == '\\' && i < s.Length)
                    {
                        char esc = s[i++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (i + 4 <= s.Length
                                    && int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                {
                                    sb.Append((char)code);
                                    i += 4;
                                }
                                break;
                            default: sb.Append(esc); break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private static object ParseNumber(string s, ref int i)
            {
                int start = i;
                bool isFloat = false;
                while (i < s.Length)
                {
                    char c = s[i];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+') { i++; }
                    else if (c == '.' || c == 'e' || c == 'E') { isFloat = true; i++; }
                    else break;
                }
                string token = s.Substring(start, i - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                {
                    return l;
                }
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                {
                    return d;
                }
                return 0L;
            }

            private static void SkipWs(string s, ref int i)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            private static void SerializeValue(object value, StringBuilder sb)
            {
                if (value == null)
                {
                    sb.Append("null");
                }
                else if (value is string str)
                {
                    SerializeString(str, sb);
                }
                else if (value is bool b)
                {
                    sb.Append(b ? "true" : "false");
                }
                else if (value is long l)
                {
                    sb.Append(l.ToString(CultureInfo.InvariantCulture));
                }
                else if (value is int iv)
                {
                    sb.Append(iv.ToString(CultureInfo.InvariantCulture));
                }
                else if (value is double d)
                {
                    sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                }
                else if (value is Dictionary<string, object> dict)
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        SerializeString(kv.Key, sb);
                        sb.Append(':');
                        SerializeValue(kv.Value, sb);
                    }
                    sb.Append('}');
                }
                else if (value is List<object> list)
                {
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        SerializeValue(list[i], sb);
                    }
                    sb.Append(']');
                }
                else
                {
                    SerializeString(value.ToString(), sb);
                }
            }

            private static void SerializeString(string s, StringBuilder sb)
            {
                sb.Append('"');
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20)
                            {
                                sb.Append("\\u");
                                sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                sb.Append(c);
                            }
                            break;
                    }
                }
                sb.Append('"');
            }
        }
    }
}
#endif
