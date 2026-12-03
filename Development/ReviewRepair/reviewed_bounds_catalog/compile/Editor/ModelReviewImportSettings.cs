#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using HowToVibeCoder.Core;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    // Explicit entry points only. No automatic import hook, model rewrite or raw .meta edit.
    public static class ModelReviewImportSettings
    {
        [Serializable] public sealed class Item
        {
            public string path, sourceHash, metaHash, importerType, boundsStatus;
            public int oldAniso = -1;
            public bool glb, hasOffscreen, oldOffscreen, disableOffscreen;
            public int skins, compatibleClips, sampledPoses;
            public List<string> boundsFailures = new();
            public List<string> sampledClips = new();
            public List<string> animationContract = new();
            public List<SkinEnvelope> skinEnvelopes = new();
        }
        [Serializable] public sealed class SkinEnvelope
        {
            public string renderer, rootBone, boundsFrame;
            public Bounds importedLocalBounds, sampledEnvelope;
            public Matrix4x4 meshToBoundsAtRest;
            public int sampledVertices, axisAlignedPoses, conservativeContainedPoses, exactVertexFallbackPoses;
            public bool frameVerified;
        }
        [Serializable] public sealed class Evidence { public string path, sourceHash, metaHash; }
        [Serializable] public sealed class Plan
        {
            public string utc, status, note = "Only raises anisotropy to at least 4. Offscreen skinning is disabled only where imported localBounds contain baked rest and all sampled compatible imported/generated animation clips. Sampling does not prove arbitrary future procedural animation. Unsafe or unanimated/unproven skins remain unchanged and are reported.";
            public List<Item> items = new(); public List<string> failures = new(), applied = new();
            public List<Evidence> animationEvidence = new();
        }
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/model-review/import-settings"));
        static string PlanPath => Path.Combine(Root, "plan.json");
        static string Hash(string path)
        {
            if (!File.Exists(path)) return null;
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        static bool Contains(Bounds outer, Bounds inner)
        {
            if (!ModelReviewValidator.ValidBounds(outer) || !ModelReviewValidator.ValidBounds(inner)) return false;
            outer.Expand(.004f); return outer.Contains(inner.min) && outer.Contains(inner.max);
        }
        static AnimationClip[] Clips()
        {
            var clips = new HashSet<AnimationClip>();
            foreach (var path in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                    if (!clip.name.StartsWith("__preview__")) clips.Add(clip);
            }
            return clips.ToArray();
        }
        static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
        {
            bool first=true;Bounds result=default;
            for(int i=0;i<8;i++)
            {
                var p=matrix.MultiplyPoint3x4(new Vector3((i&1)==0?bounds.min.x:bounds.max.x,(i&2)==0?bounds.min.y:bounds.max.y,(i&4)==0?bounds.min.z:bounds.max.z));
                if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);
            }
            return result;
        }
        static bool AxisAligned(Matrix4x4 matrix)
        {
            // Signed axis permutation and independent scale preserve exact AABB extrema.
            for(int row=0;row<3;row++)
            {
                int nonzero=0;for(int col=0;col<3;col++)if(Mathf.Abs(matrix[row,col])>.00001f)nonzero++;
                if(nonzero!=1)return false;
            }
            for(int col=0;col<3;col++)
            {
                int nonzero=0;for(int row=0;row<3;row++)if(Mathf.Abs(matrix[row,col])>.00001f)nonzero++;
                if(nonzero!=1)return false;
            }
            return true;
        }
        static bool SameBounds(Bounds a,Bounds b)
        {
            float tolerance=.001f+Mathf.Max(a.size.magnitude,b.size.magnitude)*.0001f;
            return Vector3.Distance(a.center,b.center)<tolerance && Vector3.Distance(a.size,b.size)<tolerance;
        }
        static Matrix4x4 BoundsFrame(SkinnedMeshRenderer skin,string frame)
        {
            if(frame=="rootBone")return skin.rootBone.localToWorldMatrix;
            if(frame=="rendererTransform")return skin.transform.localToWorldMatrix;
            if(frame=="rendererMatrix")return skin.localToWorldMatrix;
            throw new InvalidOperationException("Unknown calibrated skin bounds frame: "+frame);
        }
        static string CalibrateBoundsFrame(SkinnedMeshRenderer skin,Bounds imported)
        {
            // Preview clone only. Fixed asymmetric probe avoids inferring axes from a symmetric mesh.
            // Freeze automatic bounds so the getter exposes the actual frame used for culling.
            skin.updateWhenOffscreen=false;
            var probe=new Bounds(new Vector3(.173f,.297f,.419f),new Vector3(.11f,.23f,.37f));
            skin.localBounds=probe;
            Bounds actual=skin.bounds;
            var frames=new List<string>{"rendererTransform","rendererMatrix"};
            if(skin.rootBone)frames.Insert(0,"rootBone");
            string chosen=null;Matrix4x4 chosenMatrix=default;
            foreach(var frame in frames)
            {
                var matrix=BoundsFrame(skin,frame);
                if(!SameBounds(actual,TransformBounds(probe,matrix)))continue;
                if(chosen==null){chosen=frame;chosenMatrix=matrix;continue;}
                float maxDifference=0;for(int i=0;i<16;i++)maxDifference=Mathf.Max(maxDifference,Mathf.Abs(matrix[i]-chosenMatrix[i]));
                if(maxDifference>.001f){skin.localBounds=imported;throw new InvalidOperationException("Ambiguous localBounds frame: "+skin.name);}
            }
            skin.localBounds=imported;
            if(chosen==null)throw new InvalidOperationException("No candidate transform reproduces actual renderer.bounds for "+skin.name+"; actual="+actual);
            return chosen;
        }
        static AnimationClip[] ContractClips(GameObject prefab,AnimationClip[] allClips,Item item)
        {
            var allowed=new HashSet<AnimationClip>();
            var sources=new List<string>{item.path};
            // NativeLOD1 is rebound to the high-detail rig and shares its actual animation controller.
            if(item.path.EndsWith("_lod1.glb",StringComparison.OrdinalIgnoreCase))
                sources.Add(item.path.Substring(0,item.path.Length-9)+".glb");
            foreach(var source in sources)
            {
                item.animationContract.Add("embedded: "+source);
                foreach(var clip in allClips.Where(c=>AssetDatabase.GetAssetPath(c)==source))allowed.Add(clip);
                string id=Path.GetFileNameWithoutExtension(source),guid=AssetDatabase.AssetPathToGUID(source);
                string controllerPath="Assets/Generated/CharacterAnimation/"+id+(string.IsNullOrEmpty(guid)?"":"_"+guid.Substring(0,8))+"_Idle.controller";
                var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                if(controller)
                {
                    item.animationContract.Add("generated controller: "+controllerPath);
                    foreach(var clip in controller.animationClips)if(clip)allowed.Add(clip);
                }
            }
            foreach(var animator in prefab.GetComponentsInChildren<Animator>(true))if(animator.runtimeAnimatorController)
            {
                item.animationContract.Add("prefab controller: "+AssetDatabase.GetAssetPath(animator.runtimeAnimatorController));
                foreach(var clip in animator.runtimeAnimatorController.animationClips)if(clip)allowed.Add(clip);
            }
            foreach(var animation in prefab.GetComponentsInChildren<Animation>(true))
                foreach(AnimationState state in animation)if(state.clip)allowed.Add(state.clip);
            return allowed.OrderBy(AssetDatabase.GetAssetPath).ThenBy(c=>c.name).ToArray();
        }
        static void ValidateBounds(GameObject prefab, AnimationClip[] allClips, Item item, Dictionary<string,Bounds> reviewed=null)
        {
            var preview = EditorSceneManager.NewPreviewScene(); GameObject instance = null; Mesh baked = null;
            try
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true); item.skins = skins.Length;
                if (skins.Length == 0) { item.boundsStatus = "NO_SKIN"; item.disableOffscreen = true; return; }
                if (skins.Any(s => !s.sharedMesh || s.sharedMesh.vertexCount == 0 || !ModelReviewValidator.ValidBounds(s.localBounds) || s.bones.Length == 0 || s.bones.Any(b => !b) || s.sharedMesh.bindposes.Length != s.bones.Length))
                { item.boundsStatus = "INVALID_IMPORTED_BOUNDS"; return; }
                if(reviewed!=null)foreach(var skin in skins)
                {
                    string rendererPath=AnimationUtility.CalculateTransformPath(skin.transform,instance.transform);
                    if(!reviewed.TryGetValue(rendererPath,out var value))throw new InvalidOperationException("Reviewed envelope missing renderer: "+rendererPath);
                    skin.localBounds=value;
                }
                var importedBounds = skins.Select(s => s.localBounds).ToArray();
                for(int i=0;i<skins.Length;i++)
                {
                    var skin=skins[i];string frame=CalibrateBoundsFrame(skin,importedBounds[i]);
                    item.skinEnvelopes.Add(new SkinEnvelope{renderer=AnimationUtility.CalculateTransformPath(skin.transform,instance.transform),
                        rootBone=skin.rootBone?AnimationUtility.CalculateTransformPath(skin.rootBone,instance.transform):"none",
                        boundsFrame=frame,frameVerified=true,importedLocalBounds=importedBounds[i],
                        meshToBoundsAtRest=BoundsFrame(skin,frame).inverse*skin.transform.localToWorldMatrix});
                }
                var transforms = instance.GetComponentsInChildren<Transform>(true);
                var positions = transforms.Select(t => t.localPosition).ToArray();
                var rotations = transforms.Select(t => t.localRotation).ToArray();
                var scales = transforms.Select(t => t.localScale).ToArray();
                void ResetPose() { for (int i = 0; i < transforms.Length; i++) { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; } }
                baked = new Mesh();
                void CheckPose(string label)
                {
                    item.sampledPoses++;
                    for (int i = 0; i < skins.Length; i++)
                    {
                        var skin=skins[i];var envelope=item.skinEnvelopes[i];
                        // Sampling a root Transform can leave a cached world AABB until the explicit
                        // local-bounds setter invalidates it. Preview clone only; imported bounds stay intact.
                        skin.localBounds=importedBounds[i];
                        Matrix4x4 frame=BoundsFrame(skin,envelope.boundsFrame);
                        if(!SameBounds(skin.bounds,TransformBounds(importedBounds[i],frame)))
                        {
                            envelope.boundsFrame=CalibrateBoundsFrame(skin,importedBounds[i]);
                            frame=BoundsFrame(skin,envelope.boundsFrame);
                            if(!SameBounds(skin.bounds,TransformBounds(importedBounds[i],frame)))
                                throw new InvalidOperationException("Bounds frame readback remains inconsistent: "+skin.name+" / "+label+" actual="+skin.bounds+" expected="+TransformBounds(importedBounds[i],frame));
                        }
                        baked.Clear();skin.BakeMesh(baked,false);baked.RecalculateBounds();
                        Matrix4x4 meshToBounds=frame.inverse*skin.transform.localToWorldMatrix;
                        if(baked.vertexCount==0)throw new InvalidOperationException("Empty baked skin: "+skin.name);
                        Bounds posed=TransformBounds(baked.bounds,meshToBounds);
                        if(AxisAligned(meshToBounds))envelope.axisAlignedPoses++;
                        else if(Contains(importedBounds[i],posed))envelope.conservativeContainedPoses++;
                        else
                        {
                            // A transformed AABB can overestimate arbitrary rotations. Only the apparent
                            // failures need a managed vertex pass; acceptance remains conservative/exact.
                            envelope.exactVertexFallbackPoses++;
                            var vertices=baked.vertices;posed=new Bounds(meshToBounds.MultiplyPoint3x4(vertices[0]),Vector3.zero);
                            for(int v=1;v<vertices.Length;v++)posed.Encapsulate(meshToBounds.MultiplyPoint3x4(vertices[v]));
                        }
                        if(envelope.sampledVertices==0)envelope.sampledEnvelope=posed;
                        else {var combined=envelope.sampledEnvelope;combined.Encapsulate(posed);envelope.sampledEnvelope=combined;}
                        envelope.sampledVertices+=baked.vertexCount;
                        if (!Contains(importedBounds[i],posed) && item.boundsFailures.Count < 32)
                            item.boundsFailures.Add(label+": "+skin.name+" frame="+envelope.boundsFrame+" sampled="+posed+" imported="+importedBounds[i]);
                    }
                }
                CheckPose("rest");
                var clips = ContractClips(prefab,allClips,item);
                foreach(var clip in clips)
                {
                    var bindings=AnimationUtility.GetCurveBindings(clip);
                    if(bindings.Length==0 || bindings.Any(b=>b.type!=typeof(Transform) || (b.path.Length>0 && !instance.transform.Find(b.path))))
                        throw new InvalidOperationException("Actual animation contract has unsupported/missing binding: "+AssetDatabase.GetAssetPath(clip)+" / "+clip.name);
                }
                item.compatibleClips = clips.Length;
                foreach (var clip in clips)
                {
                    item.sampledClips.Add(AssetDatabase.GetAssetPath(clip) + " / " + clip.name);
                    var times = new SortedSet<float> { 0, clip.length };
                    for (int i = 1; i < 16; i++) times.Add(clip.length * i / 16f);
                    foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    {
                        var curve = AnimationUtility.GetEditorCurve(clip, binding); if (curve == null) continue;
                        var keys = curve.keys;
                        for (int i = 0; i < keys.Length; i++) { times.Add(Mathf.Clamp(keys[i].time, 0, clip.length)); if (i > 0) times.Add(Mathf.Clamp((keys[i - 1].time + keys[i].time) * .5f, 0, clip.length)); }
                    }
                    foreach (float time in times)
                    { ResetPose(); clip.SampleAnimation(instance, time); CheckPose(AssetDatabase.GetAssetPath(clip) + " @ " + time); }
                }
                item.disableOffscreen = item.boundsFailures.Count == 0 && item.compatibleClips > 0;
                item.boundsStatus = item.boundsFailures.Count > 0 ? "BOUNDS_DO_NOT_CONTAIN_SAMPLED_POSES" : clips.Length == 0 ? "REST_ONLY_ANIMATION_UNPROVEN" : "PASS_SAMPLED_CLIPS";
            }
            catch (Exception ex) { item.boundsStatus = "VALIDATION_ERROR"; item.boundsFailures.Add(ex.ToString()); }
            finally { if (baked) Object.DestroyImmediate(baked); if (instance) Object.DestroyImmediate(instance); EditorSceneManager.ClosePreviewScene(preview); }
        }
        public static void Preview()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Import preview must run outside Play Mode");
            var plan = new Plan { utc = DateTime.UtcNow.ToString("o"), status = "PREVIEW" }; var clips = Clips(); var external = new HashSet<string>();
            foreach (string path in clips.Select(AssetDatabase.GetAssetPath).Where(p => !string.IsNullOrEmpty(p)).Distinct())
                plan.animationEvidence.Add(new Evidence { path = path, sourceHash = Hash(path), metaHash = Hash(path + ".meta") });
            var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/Models/", StringComparison.Ordinal) && p.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToArray();
            foreach (string path in paths)
            {
                var importer = AssetImporter.GetAtPath(path); if (!importer) { plan.failures.Add(path + ": importer missing"); continue; }
                var so = new SerializedObject(importer); var aniso = so.FindProperty("importSettings.anisotropicFilterLevel"); var offscreen = so.FindProperty("instantiationSettings.skinUpdateWhenOffscreen");
                var item = new Item { path = path, glb = true, importerType = importer.GetType().FullName, sourceHash = Hash(path), metaHash = Hash(path + ".meta"), oldAniso = aniso != null ? aniso.intValue : -1, hasOffscreen = offscreen != null, oldOffscreen = offscreen != null && offscreen.boolValue };
                plan.items.Add(item); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab || aniso == null || offscreen == null) { item.boundsStatus = "MISSING_IMPORTED_OBJECT_OR_SETTING"; plan.failures.Add(path + ": unsupported importer or missing prefab"); continue; }
                ValidateBounds(prefab, clips, item);
                if (!item.disableOffscreen && item.oldOffscreen) plan.failures.Add(path + ": offscreen setting preserved: " + item.boundsStatus);
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true)) foreach (var material in renderer.sharedMaterials) if (material)
                    foreach (string prop in material.GetTexturePropertyNames())
                    {
                        var texture = material.GetTexture(prop); string texturePath = texture ? AssetDatabase.GetAssetPath(texture) : null;
                        if (!string.IsNullOrEmpty(texturePath) && texturePath.StartsWith("Assets/", StringComparison.Ordinal) && AssetImporter.GetAtPath(texturePath) is TextureImporter) external.Add(texturePath);
                    }
            }
            foreach (string path in external.OrderBy(p => p))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                plan.items.Add(new Item { path = path, importerType = importer.GetType().FullName, sourceHash = Hash(path), metaHash = Hash(path + ".meta"), oldAniso = importer.anisoLevel, boundsStatus = "EXTERNAL_TEXTURE" });
            }
            Directory.CreateDirectory(Root); File.WriteAllText(PlanPath, JsonUtility.ToJson(plan, true));
            Debug.Log("[ModelReviewImportSettings] Preview only: " + plan.items.Count + " importers; " + plan.failures.Count + " preserved/unverified settings. " + PlanPath);
        }
        public static void ExportReviewedBoundsCatalog()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Export reviewed bounds outside Play");
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(PlanPath));var clips=Clips();
            var entries=new List<ReviewedSkinBoundsCatalog.Entry>();
            foreach(var item in plan.items.Where(i=>i.glb && i.skins>0 && i.compatibleClips>0 &&
                (i.boundsStatus=="PASS_SAMPLED_CLIPS" || i.boundsStatus=="BOUNDS_DO_NOT_CONTAIN_SAMPLED_POSES")))
            {
                if(Hash(item.path)!=item.sourceHash || Hash(item.path+".meta")!=item.metaHash)
                    throw new InvalidOperationException("Bounds source changed after Preview: "+item.path);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(item.path);
                var contract=new Item{path=item.path};
                var nowClips=ContractClips(prefab,clips,contract).Select(c=>AssetDatabase.GetAssetPath(c)+" / "+c.name).ToArray();
                if(!nowClips.SequenceEqual(item.sampledClips))throw new InvalidOperationException("Actual clip contract changed after Preview: "+item.path);
                var evidencePaths=new HashSet<string>{item.path};
                foreach(var clip in item.sampledClips)evidencePaths.Add(clip.Split(new[]{" / "},StringSplitOptions.None)[0]);
                foreach(var path in evidencePaths)
                {
                    var old=plan.animationEvidence.FirstOrDefault(e=>e.path==path);
                    if(path!=item.path && (old==null || old.sourceHash!=Hash(path) || old.metaHash!=Hash(path+".meta")))
                        throw new InvalidOperationException("Clip evidence changed after Preview: "+path);
                }
                foreach(var source in contract.animationContract)
                {
                    int colon=source.IndexOf(": ",StringComparison.Ordinal);if(colon>=0)evidencePaths.Add(source.Substring(colon+2));
                }
                var overrides=new Dictionary<string,Bounds>();
                foreach(var skin in item.skinEnvelopes)
                {
                    if(!skin.frameVerified || skin.boundsFrame!="rootBone")throw new InvalidOperationException("Unproven root-bone-local frame: "+item.path+" / "+skin.renderer);
                    var envelope=skin.importedLocalBounds;envelope.Encapsulate(skin.sampledEnvelope);
                    envelope.Expand(Vector3.Max(Vector3.one*.04f,envelope.size*.08f));
                    overrides.Add(skin.renderer,envelope);
                }
                var verified=new Item{path=item.path};ValidateBounds(prefab,clips,verified,overrides);
                if(!verified.disableOffscreen || verified.boundsStatus!="PASS_SAMPLED_CLIPS")
                    throw new InvalidOperationException("Reviewed envelope replay did not pass: "+item.path+" / "+verified.boundsStatus);
                var entry=new ReviewedSkinBoundsCatalog.Entry{assetPath=item.path,prefab=prefab,validationStatus="PASS_SAMPLED_CONTRACT",sampledPoses=verified.sampledPoses,contractClips=verified.compatibleClips};
                foreach(var path in evidencePaths.OrderBy(p=>p))entry.evidence.Add(new ReviewedSkinBoundsCatalog.Receipt{path=path,sourceHash=Hash(path),metaHash=Hash(path+".meta")});
                foreach(var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    string path=AnimationUtility.CalculateTransformPath(skin.transform,prefab.transform);
                    entry.skins.Add(new ReviewedSkinBoundsCatalog.Skin{rendererPath=path,rootBonePath=AnimationUtility.CalculateTransformPath(skin.rootBone,prefab.transform),
                        mesh=skin.sharedMesh,bones=skin.bones.Length,localBounds=overrides[path]});
                }
                entries.Add(entry);
            }
            if(entries.Count==0)throw new InvalidOperationException("No reviewed animated envelopes available");
            const string assetPath="Assets/Resources/ReviewedSkinBoundsCatalog.asset";
            if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
            var catalog=AssetDatabase.LoadAssetAtPath<ReviewedSkinBoundsCatalog>(assetPath);
            if(!catalog){catalog=ScriptableObject.CreateInstance<ReviewedSkinBoundsCatalog>();AssetDatabase.CreateAsset(catalog,assetPath);}
            catalog.reviewedUtc=DateTime.UtcNow.ToString("o");catalog.entries=entries;
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(Root,"reviewed-bounds-catalog.json"),JsonUtility.ToJson(catalog,true));
            Debug.Log("Reviewed bounds catalog PASS: "+entries.Count+" animated models; exact source/clip receipts, full sampled replay; Hero without clips remains unchanged.");
        }
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Import settings must be applied outside Play Mode");
            if (!File.Exists(PlanPath)) throw new InvalidOperationException("Run Preview first and inspect the concrete plan");
            var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(PlanPath));
            foreach (var evidence in plan.animationEvidence)
                if (Hash(evidence.path) != evidence.sourceHash || Hash(evidence.path + ".meta") != evidence.metaHash)
                    throw new InvalidOperationException("Animation evidence changed after Preview; regenerate before applying: " + evidence.path);
            foreach (var item in plan.items)
                if (Hash(item.path) != item.sourceHash || Hash(item.path + ".meta") != item.metaHash)
                    throw new InvalidOperationException("Asset/importer changed after Preview; regenerate before applying: " + item.path);
            string backup = Path.Combine(Root, "backup-" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
            foreach (var item in plan.items)
            {
                string meta = item.path + ".meta"; string copy = Path.Combine(backup, meta); Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(meta, copy, false);
            }
            foreach (var item in plan.items)
            {
                var importer = AssetImporter.GetAtPath(item.path); bool dirty = false;
                if (item.glb)
                {
                    var so = new SerializedObject(importer); var aniso = so.FindProperty("importSettings.anisotropicFilterLevel"); var offscreen = so.FindProperty("instantiationSettings.skinUpdateWhenOffscreen");
                    if (aniso != null && aniso.intValue < 4) { aniso.intValue = 4; dirty = true; }
                    if (offscreen != null && offscreen.boolValue && item.disableOffscreen) { offscreen.boolValue = false; dirty = true; }
                    if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
                }
                else if (importer is TextureImporter textureImporter && textureImporter.anisoLevel < 4) { textureImporter.anisoLevel = 4; dirty = true; }
                if (dirty) { importer.SaveAndReimport(); plan.applied.Add(item.path); }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var clips = Clips();
            foreach (var item in plan.items)
            {
                if (!item.glb) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(item.path); if (!t || t.anisoLevel < 4) plan.failures.Add(item.path + ": actual imported texture anisotropy remains below 4"); continue; }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(item.path);
                if (!prefab) { plan.failures.Add(item.path + ": prefab missing after import"); continue; }
                var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (item.disableOffscreen && skins.Any(s => s.updateWhenOffscreen)) plan.failures.Add(item.path + ": actual imported skin still updates offscreen");
                if (item.disableOffscreen)
                {
                    var verified = new Item { path = item.path }; ValidateBounds(prefab, clips, verified);
                    if (!verified.disableOffscreen) plan.failures.Add(item.path + ": post-import bounds verification failed: " + verified.boundsStatus);
                }
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true)) foreach (var m in renderer.sharedMaterials) if (m)
                    foreach (string prop in m.GetTexturePropertyNames()) { var t = m.GetTexture(prop); if (t && t.anisoLevel < 4) plan.failures.Add(item.path + ": actual texture " + t.name + " anisotropy=" + t.anisoLevel); }
            }
            plan.failures = plan.failures.Distinct().ToList(); plan.status = plan.failures.Count == 0 ? "PASS_IMPORTED_FACTS" : "PARTIAL_WITH_PRESERVED_OR_FAILED_SETTINGS";
            File.WriteAllText(Path.Combine(Root, "apply-result.json"), JsonUtility.ToJson(plan, true));
            Debug.Log("[ModelReviewImportSettings] " + plan.status + ": " + plan.applied.Count + " importers changed; " + plan.failures.Count + " unresolved observations");
        }
    }
}
#endif
