from pathlib import Path
import shutil

repo = Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
path = repo / 'Assets/Scripts/Editor/GlbTextureOptimizer.cs'
source = path.read_text(encoding='utf-8-sig')
backup = Path(__file__).parent / 'backups/scoped_textures/GlbTextureOptimizer.cs'
backup.parent.mkdir(parents=True, exist_ok=True)
assert not backup.exists(), 'Patch already applied; inspect before rerunning'
shutil.copy2(path, backup)

old = '''        private static void OptimizeAllGlbTextures()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] glbAssetPaths = FindAllGlbAssets();'''
new = '''        // Explicit scope keeps unrelated model materials and texture import settings untouched.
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
                string path = input?.Replace('\\\\', '/');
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
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));'''
assert source.count(old) == 1
source = source.replace(old,new)
replacements = {
'BuildExtractedTexturePath(origName, hash12, role, ext)': 'BuildExtractedTexturePath(origName, hash12, role, ext, textureRoot)',
'ConfigureCompressedTextureImporter(kv.Key, kv.Value)': 'ConfigureCompressedTextureImporter(kv.Key, kv.Value, maxTextureSize, scoped)',
'bool addRemapWorks = ProbeAddRemapSupport(plans[0]);': 'bool addRemapWorks = !scoped && ProbeAddRemapSupport(plans[0]);',
'ClearProbeRemap(plans[0].AssetPath);': 'if (!scoped) ClearProbeRemap(plans[0].AssetPath);',
'private static bool ConfigureCompressedTextureImporter(string assetPath, TextureRole role)': 'private static bool ConfigureCompressedTextureImporter(string assetPath, TextureRole role, int maxTextureSize, bool forceBc7)',
'int desiredMaxSize = role == TextureRole.LinearData ? 512 : 1024;': 'int desiredMaxSize = maxTextureSize > 0 ? maxTextureSize : (role == TextureRole.LinearData ? 512 : 1024);',
'TextureImporterCompression desiredCompression = role == TextureRole.Normal': 'TextureImporterCompression desiredCompression = forceBc7 || role == TextureRole.Normal',
'private static string BuildExtractedTexturePath(string originalName, string hash12, TextureRole role, string ext)': 'private static string BuildExtractedTexturePath(string originalName, string hash12, TextureRole role, string ext, string textureRoot)',
'string namedFolder = $"{CompressedTexturesRoot}/named_{hash12}";': 'string namedFolder = $"{textureRoot}/named_{hash12}";',
'return $"{CompressedTexturesRoot}/tex_{hash12}{roleSuffix}{ext}";': 'return $"{textureRoot}/tex_{hash12}{roleSuffix}{ext}";',
}
for before,after in replacements.items():
    assert source.count(before) == 1, before
    source = source.replace(before,after)
anchor = '''            if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
'''
assert source.count(anchor)==1
source=source.replace(anchor,anchor+'''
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
''')
path.write_text(source, encoding='utf-8')
print('Scoped optimizer added; original saved. No model imported yet.')
