// ROOT ONLY. Read-only external GLB import and transient clip clone; no installation/assets saved.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using GLTFast;
using GLTFast.Loading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static class ViktoriaIdleImportProbe
{
    const string Stage="D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_idle_time0";
    const string ClipPath="Assets/Generated/CharacterAnimation/f4_hr_viktoria_2c3c0d88_Idle.anim";
    const string ControllerPath="Assets/Generated/CharacterAnimation/f4_hr_viktoria_2c3c0d88_Idle.controller";
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static string Hash(byte[] bytes){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
    static string Serialized(UnityEngine.Object asset)=>EditorJsonUtility.ToJson(asset);
    static object ClipInfo(AnimationClip clip){
        var bindings=AnimationUtility.GetCurveBindings(clip);var curves=bindings.Select(b=>new{b.path,type=b.type.FullName,b.propertyName,keys=AnimationUtility.GetEditorCurve(clip,b).keys.Select(k=>new{k.time,k.value,k.inTangent,k.outTangent,k.inWeight,k.outWeight,weightedMode=k.weightedMode.ToString()}).ToArray()}).ToArray();
        var all=curves.SelectMany(c=>c.keys).ToArray();var settings=AnimationUtility.GetAnimationClipSettings(clip);
        return new{clip.name,clip.length,clip.frameRate,clip.legacy,clip.isLooping,startTime=settings.startTime,stopTime=settings.stopTime,loopTime=settings.loopTime,bindingCount=bindings.Length,keyCount=all.Length,keyMin=all.Length>0?all.Min(k=>k.time):0,keyMax=all.Length>0?all.Max(k=>k.time):0,paths=bindings.Select(b=>b.path).Distinct().OrderBy(x=>x).ToArray(),curvesHash=Hash(System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(curves))),curves};
    }
    public static object Run(bool corrected){
        Need(!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,"Stable Edit Mode required");
        Need(!SceneManager.GetActiveScene().isDirty,"Clean scene required");
        var derivation=JObject.Parse(File.ReadAllText(Stage+"/time0_receipt.json"));string source=corrected?(string)derivation["output"]:(string)derivation["source"];string expected=corrected?(string)derivation["sha256"]:(string)derivation["sourceSha256"];
        var bytes=File.ReadAllBytes(source);Need(Hash(bytes)==expected,"Candidate bytes changed");
        var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);Need(existing && controller,"Canonical animation assets missing");
        var guarded=AssetDatabase.LoadAllAssetsAtPath(ClipPath).Concat(AssetDatabase.LoadAllAssetsAtPath(ControllerPath)).Where(a=>a).ToArray();Need(guarded.All(a=>!EditorUtility.IsDirty(a)),"Existing animation asset has unsaved edits");
        var states=guarded.Select(Serialized).ToArray();string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));var files=new[]{ClipPath,ControllerPath,ClipPath+".meta",ControllerPath+".meta"}.ToDictionary(p=>p,p=>Hash(File.ReadAllBytes(Path.Combine(project,p))));
        string folder=Stage+"/import_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+(corrected?"_time0":"_original");Directory.CreateDirectory(folder);
        object report=null;AnimationClip clone=null;GltfImport gltf=null;
        try {
            var editorAssembly=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("GLTFast.Editor.GltfImporter")!=null);
            var provider=(IDownloadProvider)Activator.CreateInstance(editorAssembly.GetType("GLTFast.Editor.EditorDownloadProvider"),true);
            var runSync=editorAssembly.GetType("GLTFast.Utils.AsyncHelpers").GetMethods(BindingFlags.Static|BindingFlags.Public).Single(m=>m.Name=="RunSync" && m.IsGenericMethodDefinition).MakeGenericMethod(typeof(bool));
            gltf=new GltfImport(provider,new UninterruptedDeferAgent());
            using(var cancel=new CancellationTokenSource(90000)){
                var settings=new ImportSettings{NodeNameMethod=NameImportMethod.OriginalUnique,AnimationMethod=AnimationMethod.Mecanim,GenerateMipMaps=true};
                Func<Task<bool>> load=()=>gltf.Load(bytes,new Uri(source),settings,cancel.Token);Need((bool)runSync.Invoke(null,new object[]{load}),"External GLB import failed");
            }
            var imported=gltf.GetAnimationClips();Need(imported!=null && imported.Length==1 && imported[0].name=="Idle","One imported Idle expected");var idle=imported[0];
            var sourceInfo=JObject.FromObject(ClipInfo(idle));
            clone=UnityEngine.Object.Instantiate(existing);Need(!EditorUtility.IsPersistent(clone),"Diagnostic clone became persistent");
            EditorUtility.CopySerialized(idle,clone);var copiedInfo=JObject.FromObject(ClipInfo(clone));
            Need((string)sourceInfo["curvesHash"]==(string)copiedInfo["curvesHash"],"CopySerialized did not replace native curves exactly");
            clone.name="Transient_Viktoria_Idle_Probe";clone.legacy=false;clone.wrapMode=WrapMode.Loop;
            foreach(var binding in AnimationUtility.GetCurveBindings(clone))if(binding.path.Length==0 && binding.type==typeof(Transform) && (binding.propertyName.StartsWith("m_LocalPosition",StringComparison.Ordinal)||binding.propertyName.StartsWith("m_LocalRotation",StringComparison.Ordinal)||binding.propertyName.StartsWith("m_LocalScale",StringComparison.Ordinal)||binding.propertyName.StartsWith("localEulerAngles",StringComparison.Ordinal)))AnimationUtility.SetEditorCurve(clone,binding,null);
            var loop=AnimationUtility.GetAnimationClipSettings(clone);loop.loopTime=true;AnimationUtility.SetAnimationClipSettings(clone,loop);clone.EnsureQuaternionContinuity();
            var loopInfo=JObject.FromObject(ClipInfo(clone));bool durationPass=Mathf.Abs(clone.length-3f)<.01f && AnimationUtility.GetAnimationClipSettings(clone).loopTime;
            Need(corrected?durationPass:!durationPass,"Expected original fail / time0 pass not reproduced");
            report=new{status=corrected?"TIME0_IMPORTED_CLONE_THREE_SECOND_LOOP_PASS":"ORIGINAL_OFFSET_FAILURE_REPRODUCED",source,sourceSha256=expected,corrected,imported=sourceInfo,copySerialized=copiedInfo,loop=loopInfo,canonicalExisting=ClipInfo(existing),controllerClipNames=controller.animationClips.Select(c=>c.name).ToArray(),controllerVariantAssetsPreserved=true,persistentWrites=false,sceneInstantiation=false};
        } finally {
            if(clone)UnityEngine.Object.DestroyImmediate(clone);if(gltf!=null)gltf.Dispose();
            for(int i=0;i<guarded.Length;i++)Need(guarded[i] && !EditorUtility.IsDirty(guarded[i]) && Serialized(guarded[i])==states[i],"Read-only probe changed persistent animation object");
            foreach(var pair in files)Need(Hash(File.ReadAllBytes(Path.Combine(project,pair.Key)))==pair.Value,"Read-only probe changed animation file");Need(!SceneManager.GetActiveScene().isDirty,"Read-only probe dirtied scene");
        }
        File.WriteAllText(folder+"/result.json",JsonConvert.SerializeObject(report,Formatting.Indented));return new{status=corrected?"TIME0_IMPORTED_CLONE_THREE_SECOND_LOOP_PASS":"ORIGINAL_OFFSET_FAILURE_REPRODUCED",folder,persistentWrites=false};
    }
}
