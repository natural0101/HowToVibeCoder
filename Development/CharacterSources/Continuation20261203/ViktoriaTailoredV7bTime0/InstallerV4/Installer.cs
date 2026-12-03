// ROOT ONLY. Evaluate externally; never add this staging installer to Assets.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using HowToVibeCoder.Editor;

public static class ViktoriaV7bInstallerV4
{
    const string ScenePath = "Assets/Scenes/Floor4_Security.unity";
    const string ModelPath = "Assets/Models/Floor4_Characters/f4_hr_viktoria.glb";
    const string GuidValue = "2c3c0d887cba344419b14c874dccde36";
    const string VisualName = "ViktoriaVisualV7b";
    static string Project => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    static string Hash(string path) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    static string Resolve(string relative) {
        string path = Path.GetFullPath(Path.Combine(Project, relative));
        Need(path.StartsWith(Project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Path leaves project"); return path;
    }
    static string Id(UnityEngine.Object obj) => obj ? GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString() : "null";
    static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] Q(Quaternion v) => new[] { v.x, v.y, v.z, v.w };
    static Transform Anchor() {
        var matches = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "f4_hr_viktoria").ToArray();
        Need(matches.Length == 1, "Expected exactly one F4 Viktoria anchor"); return matches[0];
    }
    static JObject Manifest(string package) {
        var m = JObject.Parse(File.ReadAllText(Path.Combine(package, "manifest.json")));
        Need(Path.GetFullPath((string)m["project"]) == Project, "Wrong project"); return m;
    }
    static void Scope() {
        Need(!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required");
        Need(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "Open only the clean saved F4 scene");
        Need(!EditorApplication.isCompiling && !EditorApplication.isUpdating, "Wait for imports/compilation");
    }
    static void FileGuards(JObject m) {
        foreach (var f in m["guards"]) {
            string path = Resolve((string)f["path"]); bool exists = (bool)f["exists"];
            Need(File.Exists(path) == exists && (!exists || Hash(path) == (string)f["sha256"]), "Stale owning-file guard: " + f["path"]);
            if (exists && ((string)f["path"]).StartsWith("Assets/", StringComparison.Ordinal) && !path.EndsWith(".meta", StringComparison.Ordinal) && !path.EndsWith(".unity", StringComparison.Ordinal))
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath((string)f["path"])) Need(!asset || !EditorUtility.IsDirty(asset), "Guarded asset has unsaved edits: " + f["path"]);
        }
        foreach (var f in m["models"]) Need(Hash((string)f["source"]) == (string)f["sha256"], "Frozen candidate changed: " + f["source"]);
        Need(AssetDatabase.AssetPathToGUID(ModelPath) == GuidValue, "Canonical GUID mismatch");
    }
    static string StableState(Component component) {
        var j = JObject.Parse(EditorJsonUtility.ToJson(component));
        foreach (string key in new[] { "m_GameObject", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset" }) j.Remove(key);
        foreach (var reference in j.DescendantsAndSelf().OfType<JObject>().Where(o => o["instanceID"] != null).ToArray()) {
            var value = EditorUtility.InstanceIDToObject((int)reference["instanceID"]); reference.RemoveAll(); reference["stableObject"] = Id(value);
        }
        return j.ToString(Formatting.None);
    }
    static SortedDictionary<string, string> Invariants(Transform anchor) {
        var result = new SortedDictionary<string, string>();
        foreach (var t in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))) {
            if (t != anchor && t.IsChildOf(anchor)) continue;
            result[t == anchor ? "anchor-transform:canonical-viktoria" : "transform:" + Id(t)] = JsonConvert.SerializeObject(new { t.name, parent = Id(t.parent), sibling = t.GetSiblingIndex(), p = V(t.localPosition), r = Q(t.localRotation), s = V(t.localScale), active = t.gameObject.activeSelf, layer = t.gameObject.layer, flags = (int)GameObjectUtility.GetStaticEditorFlags(t.gameObject) });
            foreach (var component in t.GetComponents<Component>()) {
                Need(component, "Missing scene component on " + t.name);
                if (component is Collider || component.GetType().Namespace == "HowToVibeCoder.Floor4") result["component:" + Id(component)] = StableState(component);
            }
        }
        return result;
    }
    static void MatchInvariants(SortedDictionary<string, string> before, Transform anchor) {
        var after = Invariants(anchor); Need(before.Count == after.Count && before.All(p => after.TryGetValue(p.Key, out string value) && value == p.Value), "Transform, collider or F4 station/director invariant changed");
    }
    static void VisualOnlyGuard(Transform anchor) {
        Need(!anchor.Find(VisualName), "V7b already present; use verify, not repeated install");
        Need(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(anchor.gameObject) == ModelPath, "Unexpected old visual source");
        foreach (var collider in anchor.GetComponents<MeshCollider>()) Need(!collider.sharedMesh || AssetDatabase.GetAssetPath(collider.sharedMesh) != ModelPath, "Root collider uses the replaced mesh; explicit collider migration required");
        foreach (var component in anchor.GetComponentsInChildren<Component>(true)) {
            Need(component, "Missing old visual component");
            if (component.transform == anchor && component is Collider) continue;
            Need(component is Transform || component is Renderer || component is MeshFilter || component is Animator || component is Animation, "Old visual owns a nonvisual component; preserve it explicitly before proceeding: " + component.GetType().FullName);
        }
        var doomed = new HashSet<UnityEngine.Object>(anchor.GetComponentsInChildren<Component>(true).Where(c => c.transform != anchor || c is Renderer || c is MeshFilter || c is Animator || c is Animation).Cast<UnityEngine.Object>());
        foreach (var t in anchor.GetComponentsInChildren<Transform>(true).Where(t => t != anchor)) doomed.Add(t.gameObject);
        foreach (var component in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Component>(true))) {
            if (!component || component.transform.IsChildOf(anchor)) continue;
            var so = new SerializedObject(component); var p = so.GetIterator();
            while (p.Next(true)) if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue && doomed.Contains(p.objectReferenceValue)) throw new InvalidOperationException("External reference to old visual child: " + component.name + "." + p.propertyPath);
        }
    }
    static Bounds ActualBounds(GameObject model) {
        bool first = true; Bounds bounds = default;
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
            var mesh = new Mesh(); try { skin.BakeMesh(mesh); foreach (var v in mesh.vertices) { var p = skin.transform.TransformPoint(v); if (first) { bounds = new Bounds(p, Vector3.zero); first = false; } else bounds.Encapsulate(p); } } finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }
        Need(!first, "No actual skinned geometry"); return bounds;
    }
    public static object Check(string package) {
        var m = Manifest(package); Scope(); FileGuards(m); var anchor = Anchor(); VisualOnlyGuard(anchor);
        Need(AssetDatabase.IsValidFolder("Assets/Generated/CharacterAnimation"), "Generated animation folder must already exist");
        var b = ActualBounds(anchor.gameObject); Need(b.size.y > 1.5f && b.size.y < 2f, "Unexpected current height");
        return new { status = "PREFLIGHT_PASS_NO_CHANGES", anchor = Id(anchor), position = V(anchor.position), height = b.size.y, footY = b.min.y, guid = GuidValue, stations = Invariants(anchor).Count, runtimeRegistryMutation = false };
    }
    static void MatrixEqual(Matrix4x4 a, Matrix4x4 b, string context) {
        for (int i = 0; i < 16; i++) Need(!float.IsNaN(a[i]) && !float.IsInfinity(a[i]) && !float.IsNaN(b[i]) && !float.IsInfinity(b[i]) && Mathf.Abs(a[i] - b[i]) <= .0002f, "Rest/bind matrix mismatch: " + context);
    }
    static void Weights(SkinnedMeshRenderer skin) {
        var mesh = skin.sharedMesh; Need(mesh && skin.bones.Length == 49 && mesh.bindposes.Length == 49, "Expected 49 native bones/bindposes");
        var counts = mesh.GetBonesPerVertex(); var weights = mesh.GetAllBoneWeights(); int cursor = 0;
        Need(counts.Length == mesh.vertexCount, "Missing native weights");
        foreach (byte count in counts) { Need(count > 0 && count <= 4, "Invalid influence count"); float sum = 0; for (int i = 0; i < count; i++) { Need(cursor < weights.Length, "Truncated weights"); var w = weights[cursor++]; Need(w.boneIndex >= 0 && w.boneIndex < 49 && !float.IsNaN(w.weight) && !float.IsInfinity(w.weight) && w.weight >= 0, "Invalid bone weight"); sum += w.weight; } Need(Mathf.Abs(sum - 1) < .002f, "Unnormalized weights"); }
        Need(cursor == weights.Length, "Unused weight data"); // Borrowed mesh views: do not Dispose.
    }
    static SkinnedMeshRenderer[] Contract(GameObject model) {
        var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true); Need(skins.Length == 29 && model.GetComponentsInChildren<Renderer>(true).Length == 29, "Expected 29 skinned modules only");
        foreach (var skin in skins) Weights(skin);
        var bones = skins.SelectMany(s => s.bones).Distinct().ToArray(); Need(bones.Length == 49 && bones.Select(b => b.name).Distinct().Count() == 49, "Ambiguous or duplicated master rig");
        Need(model.GetComponentsInChildren<Collider>(true).Length == 0, "Candidate contains collider"); return skins;
    }
    static string MaterialSignature(Material mat) {
        Need(mat && mat.shader, "Missing material/shader"); var values = new List<object>();
        for (int i = 0; i < mat.shader.GetPropertyCount(); i++) {
            string name = mat.shader.GetPropertyName(i); object value;
            switch (mat.shader.GetPropertyType(i)) {
                case UnityEngine.Rendering.ShaderPropertyType.Color: value = (Vector4)mat.GetColor(name); break;
                case UnityEngine.Rendering.ShaderPropertyType.Vector: value = mat.GetVector(name); break;
                case UnityEngine.Rendering.ShaderPropertyType.Int: value = mat.GetInteger(name); break;
                case UnityEngine.Rendering.ShaderPropertyType.Texture: var t = mat.GetTexture(name); var scale = mat.GetTextureScale(name); var offset = mat.GetTextureOffset(name); value = new { texture = t ? t.name : null, w = t ? t.width : 0, h = t ? t.height : 0, format = t ? t.graphicsFormat.ToString() : null, scale = new[] { scale.x, scale.y }, offset = new[] { offset.x, offset.y } }; break;
                default: value = mat.GetFloat(name); break;
            }
            if (value is Vector4 v) value = new[] { v.x, v.y, v.z, v.w };
            values.Add(new { name, value });
        }
        return JsonConvert.SerializeObject(new { shader = mat.shader.name, mat.renderQueue, keywords = mat.shaderKeywords.OrderBy(x => x).ToArray(), values });
    }
    static Dictionary<string, Transform> Rig(SkinnedMeshRenderer[] skins, string label) {
        var bones = skins.SelectMany(s => s.bones).Distinct().ToArray();
        Need(bones.Length == 49 && bones.All(b => b) && bones.Select(b => b.name).Distinct().Count() == 49, "Unique 49 native bones required: " + label);
        return bones.ToDictionary(b => b.name, b => b);
    }
    static string ParentInRig(Transform bone, HashSet<Transform> rig) {
        var parent = bone.parent;
        while (parent && !rig.Contains(parent)) parent = parent.parent;
        return parent ? parent.name : null;
    }
    static Transform MapReference(Transform bone, Transform reference, Transform master) {
        Need(bone && (bone == reference || bone.IsChildOf(reference)), "Reference bone outside imported LOD0");
        string path = AnimationUtility.CalculateTransformPath(bone, reference);
        var mapped = path.Length == 0 ? master : master.Find(path);
        Need(mapped, "Live master bone path missing: " + path);return mapped;
    }
    static SkinnedMeshRenderer[] AttachLow(GameObject master, GameObject reference, string path, int level, Dictionary<string, Material> materials) {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path); Need(prefab, "Far LOD prefab missing"); Contract(prefab);
        var low = (GameObject)PrefabUtility.InstantiatePrefab(prefab, master.transform); PrefabUtility.UnpackPrefabInstance(low, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); low.name = "NativeLOD" + level; low.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); low.transform.localScale = Vector3.one;
        foreach (var a in low.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in low.GetComponentsInChildren<Animation>(true)) UnityEngine.Object.DestroyImmediate(a);
        var skins = Contract(low); var highSkins = Contract(reference);var lowRig = Rig(skins, "LOD" + level);var highRig = Rig(highSkins, "LOD0 reference");
        Need(lowRig.Keys.OrderBy(n => n).SequenceEqual(highRig.Keys.OrderBy(n => n)), "LOD bone identity sets differ");
        var oldBones = new HashSet<Transform>(lowRig.Values);var highBones = new HashSet<Transform>(highRig.Values);
        var liveRig = highRig.ToDictionary(p => p.Key, p => MapReference(p.Value, reference.transform, master.transform));
        Need(liveRig.Values.Distinct().Count() == 49 && liveRig.Values.All(b => !b.IsChildOf(low.transform)), "LOD maps into its own or duplicate rig");
        foreach (var pair in lowRig) {
            var highBone = highRig[pair.Key];
            Need(ParentInRig(pair.Value, oldBones) == ParentInRig(highBone, highBones), "Native bone parent topology differs: " + pair.Key);
            MatrixEqual(reference.transform.worldToLocalMatrix * highBone.localToWorldMatrix, low.transform.worldToLocalMatrix * pair.Value.localToWorldMatrix, "REST " + pair.Key);
            MatrixEqual(reference.transform.worldToLocalMatrix * highBone.localToWorldMatrix, master.transform.worldToLocalMatrix * liveRig[pair.Key].localToWorldMatrix, "LIVE REST " + pair.Key);
        }
        var roots = lowRig.Values.Where(b => ParentInRig(b, oldBones) == null).ToArray();
        Need(roots.Length == 1 && roots[0].name == "Hips", "Expected one native Hips root");
        var plans = new List<(SkinnedMeshRenderer skin, Transform[] bones, Transform root, Material[] materials)>();
        foreach (var skin in skins) {
            var sourceBones = skin.bones;
            var referenceBones = sourceBones.Select(b => highRig[b.name]).ToArray();
            var mapped = sourceBones.Select(b => liveRig[b.name]).ToArray();
            var matching = highSkins.SingleOrDefault(h => h.name == skin.name); Need(matching, "Missing corresponding module for native bindpose check: " + skin.name);
            var frame = (reference.transform.worldToLocalMatrix * matching.transform.localToWorldMatrix).inverse * (low.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix);
            for (int i = 0; i < 49; i++) { int hi = Array.IndexOf(matching.bones, referenceBones[i]); Need(hi >= 0, "Bind bone missing"); MatrixEqual(skin.sharedMesh.bindposes[i], matching.sharedMesh.bindposes[hi] * frame, skin.name + " / " + sourceBones[i].name); }
            Transform root = null;
            if (skin.rootBone) {
                Transform refRoot;
                if (oldBones.Contains(skin.rootBone)) refRoot = highRig[skin.rootBone.name];
                else {
                    // glTFast removes the identity scene wrapper only from animation-free LODs.
                    Need(skin.rootBone == low.transform && roots[0].parent == low.transform, "Unexpected non-joint LOD rootBone");
                    refRoot = highRig[roots[0].name].parent;Need(refRoot, "Reference Armature parent missing");
                }
                MatrixEqual(reference.transform.worldToLocalMatrix * refRoot.localToWorldMatrix, low.transform.worldToLocalMatrix * skin.rootBone.localToWorldMatrix, "ROOT REST " + skin.name);
                root = MapReference(refRoot, reference.transform, master.transform);
            }
            var sharedMaterials = skin.sharedMaterials.Select(material => { Need(material && materials.TryGetValue(material.name, out var shared), "Material name not unique in verified atlas set"); var selected = materials[material.name]; Need(MaterialSignature(material) == MaterialSignature(selected), "LOD material import differs: " + material.name); return selected; }).ToArray();
            plans.Add((skin, mapped, root, sharedMaterials));
        }
        // Validate every skin before changing any bone references. Native weights/bindposes stay untouched.
        foreach (var plan in plans) { plan.skin.bones = plan.bones; plan.skin.rootBone = plan.root; plan.skin.sharedMaterials = plan.materials; }
        foreach (var bone in oldBones.Where(b => b && (!b.parent || !oldBones.Contains(b.parent))).ToArray()) { Need(bone.GetComponentsInChildren<Renderer>(true).Length == 0, "Renderer under duplicate rig"); UnityEngine.Object.DestroyImmediate(bone.gameObject); }
        Need(skins.SelectMany(s => s.bones).Distinct().Count() == 49 && skins.All(s => s.bones.All(b => liveRig.Values.Contains(b))), "Remapped LOD rig identity changed");
        return skins;
    }

    static void SaveAnimationAssets(JObject m) {
        foreach (var p in m["animationAssets"].Select(x => (string)x)) foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(p)) if (asset && EditorUtility.IsDirty(asset)) AssetDatabase.SaveAssetIfDirty(asset);
    }
    static object VerifyVisual(Transform anchor) {
        var visual = anchor.Find(VisualName); Need(visual, "Installed visual missing"); var group = visual.GetComponent<LODGroup>(); Need(group && group.GetLODs().Length == 3, "Three-level LODGroup missing");
        var levels = group.GetLODs(); Need(levels.All(l => l.renderers.Length == 29 && l.renderers.All(r => r)), "LOD module mismatch");
        Need(levels.SelectMany(l => l.renderers).Distinct().Count() == 87, "Renderer shared across LOD lists");
        var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true); Need(skins.Length == 87, "Unexpected total skin count"); foreach (var s in skins) Weights(s);
        var bones = skins.SelectMany(s => s.bones).Distinct().ToArray(); Need(bones.Length == 49, "More than one driving rig");
        var animators = visual.GetComponentsInChildren<Animator>(true); Need(animators.Length == 1 && animators[0].enabled && !animators[0].applyRootMotion && animators[0].runtimeAnimatorController, "One active root-motion-free Animator required");
        var clips = animators[0].runtimeAnimatorController.animationClips.Distinct().ToArray(); Need(clips.Length == 1 && Math.Abs(clips[0].length - 3f) < .01f && AnimationUtility.GetAnimationClipSettings(clips[0]).loopTime, "Three-second looping Idle missing");
        foreach (var binding in AnimationUtility.GetCurveBindings(clips[0])) Need(binding.path.Length == 0 || visual.Find(binding.path), "Unbound Idle track: " + binding.path);
        return new { levels = levels.Length, meshesPerLevel = levels.Select(l => l.renderers.Length).ToArray(), rigBones = bones.Length, idleSeconds = clips[0].length, uniqueMaterials = skins.SelectMany(s => s.sharedMaterials).Distinct().Count(), thresholds = levels.Select(l => l.screenRelativeTransitionHeight).ToArray() };
    }
    public static object Install(string package, string backup) {
        var m = Manifest(package); Check(package); backup = Path.GetFullPath(backup);
        Need(!backup.StartsWith(Project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !Directory.Exists(backup), "Fresh external transaction backup required");
        Directory.CreateDirectory(backup); var touched = m["touched"].Select(x => (string)x).ToArray(); var existed = new Dictionary<string, string>();
        foreach (string path in touched) { string full = Resolve(path); existed[path] = File.Exists(full) ? Hash(full) : null; if (File.Exists(full)) { string target = Path.Combine(backup, path); Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(full, target); Need(Hash(target) == existed[path], "Backup hash failed"); } }
        File.WriteAllText(Path.Combine(backup, "before-files.json"), JsonConvert.SerializeObject(existed, Formatting.Indented));
        var anchor = Anchor(); var before = Invariants(anchor); var oldBounds = ActualBounds(anchor.gameObject);
        int originalAnchorTransformInstance = anchor.GetInstanceID(), originalAnchorGameObjectInstance = anchor.gameObject.GetInstanceID();
        string originalAnchorId = Id(anchor), unpackedAnchorId = null;
        var animationPaths = m["animationAssets"].Select(p => (string)p).ToArray();
        var animationBefore = ViktoriaAnimationState.Capture(animationPaths);
        Need(animationBefore.Properties().All(p => !(bool)p.Value["dirty"]), "Animation asset dirty before transaction");
        File.WriteAllText(Path.Combine(backup, "before-animation-state.json"), animationBefore.ToString(Formatting.Indented)); string registryHash = Hash(Resolve("Assets/Resources/GameAssetRegistry.asset"));
        File.WriteAllText(Path.Combine(backup, "before-invariants.json"), JsonConvert.SerializeObject(before, Formatting.Indented));
        try {
            PrefabUtility.UnpackPrefabInstance(anchor.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Need(Anchor().GetInstanceID() == originalAnchorTransformInstance && Anchor().gameObject.GetInstanceID() == originalAnchorGameObjectInstance, "Unpack replaced native canonical anchor object");
            unpackedAnchorId = Id(anchor);
            File.WriteAllText(Path.Combine(backup, "anchor-identity.json"), JsonConvert.SerializeObject(new { originalAnchorId, unpackedAnchorId, originalAnchorTransformInstance, originalAnchorGameObjectInstance, nativeIdentityPreserved = true }, Formatting.Indented));
            // The one expected prefab-to-scene identity transition must preserve every content invariant.
            MatchInvariants(before, anchor);
            foreach (var f in m["models"]) {
                string path = (string)f["destination"]; File.Copy((string)f["source"], Resolve(path), true);
                if (path != ModelPath) { Need(!File.Exists(Resolve(path + ".meta")), "Far LOD meta unexpectedly exists"); string meta = File.ReadAllText(Resolve(ModelPath + ".meta")).Replace("guid: " + GuidValue, "guid: " + Guid.NewGuid().ToString("N")); File.WriteAllText(Resolve(path + ".meta"), meta); }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            }
            Need(AssetDatabase.AssetPathToGUID(ModelPath) == GuidValue, "Canonical GUID changed during import");
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath); Need(reference, "Canonical import failed"); Contract(reference);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(reference, anchor); PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); visual.name = VisualName; visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); visual.transform.localScale = Vector3.one;
            foreach (var a in visual.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
            foreach (var a in visual.GetComponentsInChildren<Animation>(true)) UnityEngine.Object.DestroyImmediate(a);
            var high = Contract(visual); var materials = new Dictionary<string, Material>(); foreach (var material in high.SelectMany(r => r.sharedMaterials).Distinct()) { Need(material && !materials.ContainsKey(material.name), "Ambiguous master material name"); materials.Add(material.name, material); }
            var low1 = AttachLow(visual, reference, "Assets/Models/Floor4_Characters/f4_hr_viktoria_lod1.glb", 1, materials);
            var low2 = AttachLow(visual, reference, "Assets/Models/Floor4_Characters/f4_hr_viktoria_lod2.glb", 2, materials);
            Need(CharacterAnimationBuilder.AttachLoopingIdle(visual, ModelPath), "Imported Idle attachment failed");
            // Fit only the visual child; the original anchor transform/identity is untouched.
            CharacterAnimationBuilder.FitActualGeometry(visual, new Vector3(anchor.position.x, oldBounds.min.y, anchor.position.z), oldBounds.size.y);
            var group = visual.AddComponent<LODGroup>(); group.fadeMode = LODFadeMode.None; group.animateCrossFading = false;
            group.SetLODs(new[] { new LOD(.18f, high.Cast<Renderer>().ToArray()), new LOD(.08f, low1.Cast<Renderer>().ToArray()), new LOD(0f, low2.Cast<Renderer>().ToArray()) }); group.RecalculateBounds(); group.ForceLOD(-1);
            foreach (var child in anchor.Cast<Transform>().Where(t => t != visual.transform).ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
            foreach (var component in anchor.GetComponents<Component>().Where(c => c is Renderer || c is MeshFilter || c is Animator || c is Animation).ToArray()) UnityEngine.Object.DestroyImmediate(component);
            Need(Anchor().GetInstanceID() == originalAnchorTransformInstance && Anchor().gameObject.GetInstanceID() == originalAnchorGameObjectInstance && Id(anchor) == unpackedAnchorId, "Transaction replaced or renumbered canonical anchor");
            MatchInvariants(before, anchor); var result = VerifyVisual(anchor); SaveAnimationAssets(m);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()), "Scene save failed");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); anchor = Anchor();
            Need(Id(anchor) == unpackedAnchorId, "Saved scene reload changed canonical scene anchor identity");
            MatchInvariants(before, anchor); result = VerifyVisual(anchor);
            Need(Hash(Resolve("Assets/Resources/GameAssetRegistry.asset")) == registryHash, "Registry changed unexpectedly");
            foreach (var f in m["models"]) Need(Hash(Resolve((string)f["destination"])) == (string)f["sha256"], "Installed model bytes changed");
            var receipt = new { status = "SCOPED_INSTALL_RELOAD_VERIFIED_VISUAL_RUNTIME_PENDING", result, canonicalGuid = GuidValue, anchorPreserved = true, collidersStationsPreserved = true, registryPreserved = true, backup };
            File.WriteAllText(Path.Combine(backup, "installed-files.json"), JsonConvert.SerializeObject(touched.ToDictionary(p => p, p => File.Exists(Resolve(p)) ? Hash(Resolve(p)) : null), Formatting.Indented));
            File.WriteAllText(Path.Combine(backup, "install-receipt.json"), JsonConvert.SerializeObject(receipt, Formatting.Indented)); return receipt;
        } catch (Exception failure) {
            // Native animation edits can serialize during shutdown. The outer bounded root launcher
            // closes Editor first, then restores exactly this manifest and verifies every file hash.
            File.WriteAllText(Path.Combine(backup, "closed-editor-restore-required.json"), JsonConvert.SerializeObject(new { status = "INSTALL_FAILED_CLOSE_EDITOR_THEN_RESTORE", backup, error = failure.ToString(), noInEditorRollbackAttempt = true }, Formatting.Indented));
            throw new InvalidOperationException("Install failed; close private Editor so root wrapper restores exact backup: " + backup, failure);
        }
    }
    public static object Verify() { Need(!Application.isPlaying && SceneManager.GetActiveScene().path == ScenePath, "F4 edit scene required"); return VerifyVisual(Anchor()); }
}
