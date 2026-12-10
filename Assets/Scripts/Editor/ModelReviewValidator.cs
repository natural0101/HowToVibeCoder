#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    public static partial class ModelReviewValidator
    {
        [Serializable] public sealed class MatrixRow { public string assetId, floor, path, decision, acceptance; }
        [Serializable] public sealed class TextureRow
        {
            public string key, name, path, format, dimension;
            public int width, height, mipCount, aniso;
            public long runtimeMemoryBytes, gpuPayloadBytes;
            public bool gpuPayloadKnown;
        }
        [Serializable] public sealed class MaterialRow
        {
            public string key, name, path, shader, cullObservation;
            public bool opaque, cullKnown, doubleSided, doubleSidedGI;
            public List<string> textures = new();
        }
        [Serializable] public sealed class MeshRow
        {
            public string key, name, path, weightsError;
            public int vertices, submeshes, boneCount, bindposeCount, missingBones, unweightedVertices, invalidWeights, nonNormalizedVertices;
            public long triangles;
            public bool skinned, readable, weightsRead, updateWhenOffscreen, boundsValid;
            public Bounds localBounds;
        }
        [Serializable] public sealed class AssetRow
        {
            public MatrixRow matrix;
            public bool loaded;
            public string error;
            public long fileBytes, triangles, uniqueTextureRuntimeBytes, uniqueTextureGpuBytes;
            public int rendererCount, uniqueBones, importerAniso = -1;
            public bool importerOffscreen, hasImporterOffscreen;
            public List<MeshRow> meshes = new();
            public List<string> materials = new(), textures = new();
            public List<string> serializedDependencyOwners = new();
        }
        [Serializable] public sealed class RendererRow
        {
            public MeshRow mesh;
            public string hierarchy, meshKey, meshPath, assetPath;
            public long triangles;
            public bool active, enabled, skinned, updateWhenOffscreen;
            public int lodGroupId, lodLevel = -1;
            public List<string> materials = new(), textures = new();
        }
        [Serializable] public sealed class LodLevelRow
        {
            public float screenRelativeTransitionHeight, fadeTransitionWidth;
            public long triangles;
            public List<string> renderers = new(), textures = new();
        }
        [Serializable] public sealed class LodGroupRow
        {
            public string hierarchy, fadeMode;
            public int instanceId;
            public bool enabled;
            public float size;
            public List<LodLevelRow> levels = new();
            public long lod1AdditionalGpuBytes;
        }
        [Serializable] public sealed class SceneRow
        {
            public string scene, path;
            public int lodGroupCount, skinnedCount;
            public long allRendererTriangles, uniqueMeshTriangles, uniqueTextureRuntimeBytes, uniqueTextureGpuBytes, skinnedTextureGpuBytes;
            public List<RendererRow> renderers = new();
            public List<LodGroupRow> lods = new();
        }
        [Serializable] public sealed class Report
        {
            public string utc, status, scope;
            public string memoryNote = "Runtime bytes are Unity Profiler.GetRuntimeMemorySizeLong. GPU payload is derived from each imported Texture2D graphicsFormat block geometry, actual mip count and dimensions; it excludes driver alignment/residency overhead. Objects are deduplicated by Unity object identity, never filename.";
            public string limitation = "Mesh/skin/material/import/LOD data is factual. This does not certify deformation appearance, culling correctness across every animation, runtime LOD transitions, draw calls, GPU frame time or subjective artwork.";
            public List<AssetRow> assets = new(); public List<SceneRow> scenes = new();
            public List<TextureRow> textures = new(); public List<MaterialRow> materials = new();
            public List<string> failures = new(), warnings = new();
        }
        static Report report;
        static List<MatrixRow> reviewRows;
        static readonly Dictionary<int, TextureRow> textures = new();
        static readonly Dictionary<int, MaterialRow> materials = new();
        const long MiB = 1024 * 1024;
        public static string OutputDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/model-review"));
        public static bool ValidBounds(Bounds b) => Finite(b.center) && Finite(b.extents) && b.extents.x > .00001f && b.extents.y > .00001f && b.extents.z > .00001f;
        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        static string Key(Object value)
        {
            if (!value) return "missing";
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out string guid, out long local)) return guid + ":" + local;
            return "instance:" + value.GetInstanceID();
        }
        static string Hierarchy(Transform t)
        { string p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
        static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
        static long Triangles(Mesh mesh)
        {
            long total = 0;
            if (mesh) for (int i = 0; i < mesh.subMeshCount; i++) if (mesh.GetTopology(i) == MeshTopology.Triangles) total += (long)mesh.GetIndexCount(i) / 3;
            return total;
        }
        static TextureRow Texture(Texture t)
        {
            if (textures.TryGetValue(t.GetInstanceID(), out var old)) return old;
            var row = new TextureRow { key = Key(t), name = t.name, path = AssetDatabase.GetAssetPath(t), width = t.width, height = t.height, dimension = t.dimension.ToString(), aniso = t.anisoLevel, runtimeMemoryBytes = Profiler.GetRuntimeMemorySizeLong(t) };
            if (t is Texture2D t2)
            {
                row.mipCount = t2.mipmapCount; row.format = t2.graphicsFormat.ToString();
                uint bw = GraphicsFormatUtility.GetBlockWidth(t2.graphicsFormat), bh = GraphicsFormatUtility.GetBlockHeight(t2.graphicsFormat), bs = GraphicsFormatUtility.GetBlockSize(t2.graphicsFormat);
                row.gpuPayloadKnown = bw > 0 && bh > 0 && bs > 0;
                if (row.gpuPayloadKnown)
                    for (int mip = 0; mip < row.mipCount; mip++)
                        row.gpuPayloadBytes += ((Math.Max(1L, t.width >> mip) + bw - 1) / bw) * ((Math.Max(1L, t.height >> mip) + bh - 1) / bh) * bs;
            }
            textures.Add(t.GetInstanceID(), row); report.textures.Add(row); return row;
        }
        static MaterialRow Material(Material m)
        {
            if (materials.TryGetValue(m.GetInstanceID(), out var old)) return old;
            var row = new MaterialRow { key = Key(m), name = m.name, path = AssetDatabase.GetAssetPath(m), shader = m.shader ? m.shader.name : "missing", opaque = m.renderQueue < (int)RenderQueue.Transparent, doubleSidedGI = m.doubleSidedGI };
            var culls = new List<string>();
            foreach (string prop in new[] { "_Cull", "_CullMode", "_CullModeForward", "_BUILTIN_CullMode" })
                if (m.HasProperty(prop)) { float value = m.GetFloat(prop); culls.Add(prop + "=" + value); row.cullKnown = true; if (Mathf.Approximately(value, 0)) row.doubleSided = true; }
            if (m.HasProperty("_DoubleSidedEnable"))
            { float value = m.GetFloat("_DoubleSidedEnable"); culls.Add("_DoubleSidedEnable=" + value); row.cullKnown = true; row.doubleSided |= value > .5f; }
            row.cullObservation = culls.Count > 0 ? string.Join("; ", culls) : "UNKNOWN: no runtime cull property; doubleSidedGI is not a raster culling test";
            foreach (string prop in m.GetTexturePropertyNames()) { var t = m.GetTexture(prop); if (t) row.textures.Add(Texture(t).key); }
            row.textures = row.textures.Distinct().ToList(); materials.Add(m.GetInstanceID(), row); report.materials.Add(row); return row;
        }
        static MeshRow ReadMesh(Renderer renderer)
        {
            var mesh = MeshOf(renderer); var skin = renderer as SkinnedMeshRenderer;
            if (!mesh) return null;
            var row = new MeshRow { key = Key(mesh), name = mesh.name, path = AssetDatabase.GetAssetPath(mesh), vertices = mesh.vertexCount, submeshes = mesh.subMeshCount, triangles = Triangles(mesh), skinned = skin, readable = mesh.isReadable };
            if (!skin) return row;
            row.boneCount = skin.bones.Length; row.bindposeCount = mesh.bindposes.Length; row.missingBones = skin.bones.Count(b => !b);
            row.updateWhenOffscreen = skin.updateWhenOffscreen; row.localBounds = skin.localBounds; row.boundsValid = ValidBounds(skin.localBounds);
            try
            {
                var counts = mesh.GetBonesPerVertex(); var weights = mesh.GetAllBoneWeights();
                // Borrowed mesh views: do not Dispose these NativeArrays.
                int cursor = 0;
                if (counts.Length != mesh.vertexCount) throw new InvalidOperationException("BonesPerVertex length differs from vertex count");
                foreach (byte count in counts)
                {
                    if (count == 0) row.unweightedVertices++;
                    float sum = 0;
                    for (int i = 0; i < count; i++)
                    {
                        if (cursor >= weights.Length) throw new InvalidOperationException("Truncated bone-weight buffer");
                        var weight = weights[cursor++];
                        if (weight.boneIndex < 0 || weight.boneIndex >= row.boneCount || weight.weight < 0 || float.IsNaN(weight.weight) || float.IsInfinity(weight.weight)) row.invalidWeights++;
                        else sum += weight.weight;
                    }
                    if (count > 0 && Math.Abs(sum - 1f) > .002f) row.nonNormalizedVertices++;
                }
                if (cursor != weights.Length) throw new InvalidOperationException("Unused bone-weight tail");
                row.weightsRead = true;
            }
            catch (Exception ex) { row.weightsError = ex.Message; }
            return row;
        }
        static HashSet<Texture> RendererTextures(IEnumerable<Renderer> renderers)
        {
            var result = new HashSet<Texture>();
            foreach (var r in renderers) foreach (var m in r.sharedMaterials) if (m)
                foreach (string prop in m.GetTexturePropertyNames()) { var t = m.GetTexture(prop); if (t) result.Add(t); }
            return result;
        }
        static long Gpu(IEnumerable<Texture> ts)
        {
            long total = 0;
            foreach (var t in ts)
            {
                var row = Texture(t);
                if (!row.gpuPayloadKnown) report.failures.Add("Texture budget unverified: unsupported actual texture format/dimension: " + row.path + " / " + row.name);
                else total += row.gpuPayloadBytes;
            }
            return total;
        }
        static long Memory(IEnumerable<Texture> ts) => ts.Sum(t => Texture(t).runtimeMemoryBytes);
        static void ValidateSkin(MeshRow m, string owner)
        {
            if (!m.skinned) return;
            if (!m.weightsRead || m.unweightedVertices > 0 || m.invalidWeights > 0 || m.nonNormalizedVertices > 0 || m.missingBones > 0 || m.boneCount != m.bindposeCount)
                report.failures.Add(owner + ": invalid/unreadable skin weights: " + m.name);
            if (!m.boundsValid) report.failures.Add(owner + ": invalid skin bounds: " + m.name);
        }
        static string SourceFile(string assetPath) => Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));

        static List<MatrixRow> ReviewRows()
        {
            var rows = new List<MatrixRow>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(MatrixRow row)
            {
                if (row == null || string.IsNullOrWhiteSpace(row.assetId) || string.IsNullOrWhiteSpace(row.floor) ||
                    string.IsNullOrWhiteSpace(row.decision) || string.IsNullOrWhiteSpace(row.acceptance) ||
                    string.IsNullOrWhiteSpace(row.path) || !row.path.StartsWith("Assets/Models/", StringComparison.Ordinal) ||
                    !row.path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || row.path.Contains("\\") ||
                    row.path.Split('/').Any(part => part.Length == 0 || part == "." || part == ".."))
                {
                    report.failures.Add("Invalid GLB review matrix row: " + (row?.assetId ?? "(missing ID)"));
                    return;
                }
                if (!ids.Add(row.assetId) || !paths.Add(row.path))
                {
                    report.failures.Add("Duplicate GLB review ID or path: " + row.assetId + " / " + row.path);
                    return;
                }
                rows.Add(row);
            }

            foreach (var row in Matrix) Add(row);
            if (rows.Count == 0) report.failures.Add("GLB review matrix is empty");
            // Inventory actual companion assets if present, even when absent from the review-era CSV.
            foreach (var matrix in rows.ToArray())
            {
                if (matrix.path.EndsWith("_lod1.glb", StringComparison.OrdinalIgnoreCase) ||
                    matrix.path.EndsWith("_lod2.glb", StringComparison.OrdinalIgnoreCase)) continue;
                string path = Path.ChangeExtension(matrix.path, null) + "_lod1.glb";
                if (!paths.Contains(path) && File.Exists(SourceFile(path)))
                    Add(new MatrixRow { assetId = matrix.assetId + "_lod1", path = path, floor = matrix.floor, decision = "NEW_LOD", acceptance = "Actual <=60000 triangles; valid weights; low incremental texture memory" });
            }
            return rows;
        }

        static long ValidateGlbContainer(string path)
        {
            // Read only headers. Do not copy multi-megabyte JSON, mesh or texture payloads into memory.
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            if (stream.Length < 20 || reader.ReadUInt32() != 0x46546C67 || reader.ReadUInt32() != 2 ||
                reader.ReadUInt32() != stream.Length)
                throw new InvalidDataException("Invalid GLB v2 header or declared file length");

            const uint jsonChunk = 0x4E4F534A;
            const uint binaryChunk = 0x004E4942;
            int chunkIndex = 0;
            while (stream.Position < stream.Length)
            {
                if (stream.Length - stream.Position < 8) throw new InvalidDataException("Truncated GLB chunk header");
                uint length = reader.ReadUInt32();
                uint type = reader.ReadUInt32();
                if ((length & 3) != 0 || length > stream.Length - stream.Position ||
                    (type == jsonChunk) != (chunkIndex == 0) || (chunkIndex == 0 && length == 0) ||
                    (type == binaryChunk && chunkIndex != 1))
                    throw new InvalidDataException("Invalid GLB chunk length or order");
                stream.Position += length;
                chunkIndex++;
            }
            return stream.Length;
        }

        static void ReadAssets()
        {
            foreach (var matrix in reviewRows)
            {
                var row = new AssetRow { matrix = matrix }; report.assets.Add(row);
                try
                {
                    string source = SourceFile(matrix.path);
                    if (matrix.decision == "REMOVE_UNUSED")
                    {
                        foreach (string owner in AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) && (p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))))
                            if (AssetDatabase.GetDependencies(owner, true).Contains(matrix.path)) row.serializedDependencyOwners.Add(owner);
                        report.warnings.Add(matrix.assetId + ": REMOVE_UNUSED is a historical review decision, not removal authorization. Serialized dependency owner count=" + row.serializedDependencyOwners.Count + "; runtime string lookups and builder fallbacks require separate source review.");
                        if (!File.Exists(source)) continue;
                    }
                    row.fileBytes = ValidateGlbContainer(source);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(matrix.path);
                    row.loaded = prefab;
                    if (!prefab) throw new InvalidDataException("Imported GameObject unavailable");
                    var renderers = prefab.GetComponentsInChildren<Renderer>(true)
                        .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                    row.rendererCount = renderers.Length;
                    if (renderers.Length == 0) report.failures.Add(matrix.assetId + ": no mesh renderers in imported prefab");
                    row.uniqueBones = renderers.OfType<SkinnedMeshRenderer>().SelectMany(s => s.bones).Where(b => b).Distinct().Count();
                    foreach (var r in renderers)
                    {
                        var mesh = ReadMesh(r);
                        if (mesh == null || mesh.vertices == 0 || mesh.triangles == 0)
                        {
                            report.failures.Add(matrix.assetId + ": missing or empty triangle mesh at " + Hierarchy(r.transform));
                            continue;
                        }
                        row.meshes.Add(mesh);
                        ValidateSkin(mesh, matrix.assetId);
                        var slots = r.sharedMaterials;
                        if (slots.Length < mesh.submeshes || slots.Any(m => !m || !m.shader))
                            report.failures.Add(matrix.assetId + ": missing material or shader at " + Hierarchy(r.transform));
                        foreach (var m in slots) if (m) row.materials.Add(Material(m).key);
                    }
                    row.materials = row.materials.Distinct().ToList(); row.triangles = row.meshes.Sum(m => m.triangles);
                    var ts = RendererTextures(renderers); row.textures = ts.Select(t => Texture(t).key).ToList(); row.uniqueTextureGpuBytes = Gpu(ts); row.uniqueTextureRuntimeBytes = Memory(ts);
                    var importer = AssetImporter.GetAtPath(matrix.path);
                    if (importer)
                    {
                        var so = new SerializedObject(importer); var aniso = so.FindProperty("importSettings.anisotropicFilterLevel"); var offscreen = so.FindProperty("instantiationSettings.skinUpdateWhenOffscreen");
                        if (aniso != null) row.importerAniso = aniso.intValue;
                        row.hasImporterOffscreen = offscreen != null; if (offscreen != null) row.importerOffscreen = offscreen.boolValue;
                    }
                    if (row.importerAniso < 4 || ts.Any(t => t.anisoLevel < 4)) report.failures.Add("MOD-10 " + matrix.assetId + ": imported anisotropy below 4 or property unavailable");
                    if (matrix.path.EndsWith("_lod1.glb", StringComparison.OrdinalIgnoreCase) && row.triangles > 60000) report.failures.Add("MOD-04 " + matrix.assetId + ": LOD1 exceeds 60000 triangles");
                    bool hands = matrix.assetId.StartsWith("fps_hands_");
                    bool viewmodel = hands || matrix.assetId.StartsWith("weapon_") || matrix.assetId == "Hero90s_Unity";
                    if (hands && (row.triangles > 25000 || row.uniqueTextureGpuBytes > 2 * MiB)) report.failures.Add("MOD-09 " + matrix.assetId + ": exceeds 25000 triangles / 2 MiB actual-format texture payload");
                    if (matrix.assetId == "weapon_belt_90s" && (row.fileBytes > 3 * MiB || row.uniqueTextureGpuBytes > 2 * MiB))
                        report.failures.Add("MOD-09 belt: exceeds 3 MiB GLB or 2 MiB actual-format texture payload");
                    if (matrix.assetId == "weapon_solder_90s" && row.materials.Count > 4)
                        report.failures.Add("MOD-09 solder: " + row.materials.Count + " distinct materials; maximum is 4");
                    if (matrix.assetId == "Hero90s_Unity" && row.uniqueTextureGpuBytes > 12 * MiB) report.failures.Add("MOD-09 Hero: exceeds 12 MiB actual-format texture payload");
                    if (viewmodel)
                        foreach (var m in row.materials.Select(key => report.materials.First(v => v.key == key)).Where(m => m.opaque))
                            if (!m.cullKnown || m.doubleSided) report.failures.Add("MOD-09 " + matrix.assetId + ": opaque material culling is " + (m.cullKnown ? "disabled" : "unverified") + " (" + m.name + ")");
                }
                catch (Exception ex) { row.error = ex.ToString(); report.failures.Add(matrix.path + ": " + ex.Message); }
            }
        }
        static void ReadScene(Scene scene)
        {
            var row = new SceneRow { scene = scene.name, path = scene.path }; report.scenes.Add(row);
            var roots = scene.GetRootGameObjects();
            var renderers = roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).Where(r => MeshOf(r)).ToArray();
            var groups = roots.SelectMany(r => r.GetComponentsInChildren<LODGroup>(true)).ToArray(); row.lodGroupCount = groups.Length;
            var membership = new Dictionary<Renderer, (int group, int level)>();
            foreach (var group in groups)
            {
                var g = new LodGroupRow { hierarchy = Hierarchy(group.transform), instanceId = group.GetInstanceID(), enabled = group.enabled, fadeMode = group.fadeMode.ToString(), size = group.size }; row.lods.Add(g);
                var lods = group.GetLODs(); HashSet<Texture> highTextures = null;
                for (int i = 0; i < lods.Length; i++)
                {
                    var rs = lods[i].renderers.Where(r => r).ToArray(); var ts = RendererTextures(rs);
                    var level = new LodLevelRow { screenRelativeTransitionHeight = lods[i].screenRelativeTransitionHeight, fadeTransitionWidth = lods[i].fadeTransitionWidth, triangles = rs.Sum(r => Triangles(MeshOf(r))), renderers = rs.Select(r => Hierarchy(r.transform)).ToList(), textures = ts.Select(t => Texture(t).key).ToList() };
                    if (rs.Length == 0 || !float.IsFinite(level.screenRelativeTransitionHeight) || level.screenRelativeTransitionHeight < 0 || level.screenRelativeTransitionHeight > 1 || (i > 0 && level.screenRelativeTransitionHeight >= lods[i - 1].screenRelativeTransitionHeight))
                        report.failures.Add("MOD-04 empty LOD or invalid/non-descending threshold: " + g.hierarchy + " level " + i);
                    g.levels.Add(level); foreach (var r in rs) membership[r] = (group.GetInstanceID(), i);
                    if (i == 0) highTextures = ts;
                    if (i == 1) g.lod1AdditionalGpuBytes = Gpu(ts.Where(t => !highTextures.Contains(t)));
                }
                if (g.levels.Count == 1 && g.levels[0].triangles > 100000)
                    report.failures.Add("MOD-04 high-poly LODGroup has no lower-detail level: " + g.hierarchy);
                if (g.levels.Count >= 2 && g.levels[0].triangles > 100000)
                {
                    if (!group.enabled || g.levels[1].triangles > 60000 || g.levels[0].screenRelativeTransitionHeight > .1801f) report.failures.Add("MOD-04 invalid high-poly LOD setup: " + g.hierarchy);
                    if (g.lod1AdditionalGpuBytes > 6 * MiB) report.failures.Add("MOD-03 LOD1 additional actual-format textures exceed 6 MiB: " + g.hierarchy);
                }
            }
            foreach (var r in renderers)
            {
                var mesh = ReadMesh(r); ValidateSkin(mesh, Hierarchy(r.transform));
                var rr = new RendererRow { mesh = mesh, hierarchy = Hierarchy(r.transform), meshKey = mesh.key, meshPath = mesh.path, assetPath = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(r)), triangles = mesh.triangles, active = r.gameObject.activeInHierarchy, enabled = r.enabled, skinned = r is SkinnedMeshRenderer, updateWhenOffscreen = mesh.updateWhenOffscreen };
                if (membership.TryGetValue(r, out var member)) { rr.lodGroupId = member.group; rr.lodLevel = member.level; }
                foreach (var m in r.sharedMaterials) if (m) rr.materials.Add(Material(m).key);
                rr.textures = RendererTextures(new[] { r }).Select(t => Texture(t).key).ToList(); row.renderers.Add(rr);
                if (rr.skinned)
                {
                    row.skinnedCount++;
                    if (rr.updateWhenOffscreen) report.failures.Add("MOD-04 offscreen skinning remains enabled: " + rr.hierarchy);
                }
                bool reviewedCharacter = reviewRows.Any(m => m.path == mesh.path &&
                    (m.path.Contains("_Characters/") || m.path.Contains("/Characters/") || m.path.Contains("/Hero/") ||
                     m.assetId.StartsWith("f1_char_", StringComparison.Ordinal) || m.assetId.StartsWith("f1_boss_", StringComparison.Ordinal)));
                if (rr.triangles > 100000 && (rr.skinned || reviewedCharacter) && rr.lodGroupId == 0)
                    report.failures.Add("MOD-04 high-poly scene character has no actual LODGroup membership: " + rr.hierarchy);
            }
            row.allRendererTriangles = row.renderers.Sum(r => r.triangles);
            row.uniqueMeshTriangles = row.renderers.GroupBy(r => r.meshKey).Sum(g => g.First().triangles);
            var all = RendererTextures(renderers); row.uniqueTextureRuntimeBytes = Memory(all); row.uniqueTextureGpuBytes = Gpu(all);
            row.skinnedTextureGpuBytes = Gpu(RendererTextures(renderers.Where(r => r is SkinnedMeshRenderer)));
            if (scene.name == "Floor2_HR" && row.skinnedTextureGpuBytes > 100 * MiB) report.failures.Add("MOD-03 Floor2 skinned textures exceed 100 MiB actual-format payload");
            int minimum = scene.name == "Floor2_HR" ? 5 : scene.name == "Floor3_Fintech" ? 2 : scene.name == "Floor4_Security" ? 1 : 0;
            if (row.lodGroupCount < minimum) report.failures.Add("MOD-04 " + scene.name + ": fewer than " + minimum + " actual LODGroups");
        }
        static void Begin(string scope)
        {
            AudioListener.volume = 0f;
            report = new Report { utc = DateTime.UtcNow.ToString("o"), scope = scope };
            reviewRows = ReviewRows();
            textures.Clear();
            materials.Clear();
        }
        static string Save(string suffix)
        {
            report.failures = report.failures.Distinct().ToList(); report.status = report.failures.Count == 0 ? "PASS_MEASURED_CONSTRAINTS" : "FAIL";
            Directory.CreateDirectory(OutputDirectory); string path = Path.Combine(OutputDirectory, suffix + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true)); Debug.Log("[ModelReview] " + report.status + ": " + path); return path;
        }
        public static string CaptureLoadedScene()
        { Begin("Actual currently loaded scenes; no scene load or import"); for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (s.isLoaded) ReadScene(s); } return Save("loaded-scenes"); }
        public static string CaptureAssets()
        { Begin("Actual imported prefabs from review asset matrix and present LOD companions"); ReadAssets(); return Save("assets"); }
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run all-scenes audit outside Play Mode; use CaptureLoadedScene during Play Mode");
            Begin("Imported asset matrix and four scenes loaded additively without saving; already-loaded scenes retain their current in-memory state"); ReadAssets();
            var active = SceneManager.GetActiveScene();
            foreach (string name in new[] { "Floor1_Entropic", "Floor2_HR", "Floor3_Fintech", "Floor4_Security" })
            {
                string path = "Assets/Scenes/" + name + ".unity"; Scene scene = SceneManager.GetSceneByPath(path); bool opened = !scene.IsValid() || !scene.isLoaded;
                try { if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); ReadScene(scene); }
                catch (Exception ex) { report.failures.Add(path + ": " + ex.Message); }
                finally { if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active); }
            }
            Save("all-scenes-and-assets");
        }
    }
}
#endif
