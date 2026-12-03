// ROOT ONLY, external evaluator. Read-only asset snapshot; never put in Assets.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public static class ViktoriaMaterialSnapshot
{
    const string Model = "Assets/Models/Floor4_Characters/f4_hr_viktoria.glb";
    const string Stage = "D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_material_diagnosis";
    const string Session = "ViktoriaMaterialSnapshot.20261203";
    static string FileSha(string path) { using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    static void CheckSource() {
        var m=JObject.Parse(File.ReadAllText(Stage+"/../viktoria_v7b_install/manifest.json"));
        string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        if(!string.Equals(project,Path.GetFullPath((string)m["project"]),StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Wrong Unity project");
        foreach(string path in new[]{Model,Model+".meta"}) {
            var guard=m["guards"].Single(g=>(string)g["path"]==path);
            if(!(bool)guard["exists"] || FileSha(Path.Combine(project,path))!=(string)guard["sha256"]) throw new InvalidOperationException("Frozen model/meta guard changed: "+path);
        }
    }
    static void Scope() {
        if(Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || SceneManager.sceneCount!=1 || SceneManager.GetActiveScene().path!="Assets/Scenes/Floor4_Security.unity" || SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Single clean F4 scene in stable Edit Mode required");
        CheckSource();
    }
    public static object Begin(bool clearSelection=false) {
        Scope();if(SessionState.GetString(Session,"")!="") throw new InvalidOperationException("Previous diagnostic pending; finish it first");
        string folder=Stage+"/live_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+(clearSelection ? "_selection_null":"_baseline");
        Capture(folder+"/before_import.json");
        var state=new JObject{{"folder",folder},{"selectionCleared",clearSelection},{"selection",new JArray(Selection.objects.Where(o=>o).Select(o=>o.GetInstanceID()))}};
        SessionState.SetString(Session,state.ToString(Formatting.None));
        try {
            if(clearSelection) Selection.objects=new UnityEngine.Object[0];
            AssetDatabase.ImportAsset(Model,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            CheckSource();return Capture(folder+"/clean.json");
        } catch { RestoreSelection(state);SessionState.EraseString(Session);throw; }
    }
    static void RestoreSelection(JObject state) {
        if((bool)state["selectionCleared"]) Selection.objects=state["selection"].Select(x=>EditorUtility.InstanceIDToObject((int)x)).Where(o=>o).ToArray();
    }
    public static object End() {
        string value=SessionState.GetString(Session,"");if(value=="") throw new InvalidOperationException("No pending diagnostic");var state=JObject.Parse(value);
        try { Scope();return Capture((string)state["folder"]+"/later.json"); }
        finally { RestoreSelection(state);SessionState.EraseString(Session); }
    }
    static string StableJson(UnityEngine.Object asset) {
        var j=JObject.Parse(EditorJsonUtility.ToJson(asset));
        foreach(var reference in j.DescendantsAndSelf().OfType<JObject>().Where(o=>o["instanceID"]!=null).ToArray()) {
            var value=EditorUtility.InstanceIDToObject((int)reference["instanceID"]);
            reference.RemoveAll();
            reference["stableObject"]=value ? GlobalObjectId.GetGlobalObjectIdSlow(value).ToString() : "null";
        }
        return j.ToString(Formatting.None);
    }
    static string Sha(string value) { using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant(); }
    public static object Capture(string output) {
        if(Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) throw new InvalidOperationException("Stable edit mode required");
        var rows=new List<object>();
        foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(Model).Where(a=>a)) {
            bool dirtyBefore=EditorUtility.IsDirty(asset);
            if(!(asset is Material material)) { if(dirtyBefore) rows.Add(new {type=asset.GetType().FullName,asset.name,dirtyBefore});continue; }
            string stable=StableJson(material);
            rows.Add(new {type=asset.GetType().FullName,asset.name,dirtyBefore,dirtyAfter=EditorUtility.IsDirty(material),instance=asset.GetInstanceID(),id=GlobalObjectId.GetGlobalObjectIdSlow(asset).ToString(),shader=material.shader ? material.shader.name:null,material.renderQueue,material.doubleSidedGI,gi=material.globalIlluminationFlags.ToString(),keywords=material.shaderKeywords.OrderBy(x=>x).ToArray(),serializedSha256=Sha(stable),serialized=JObject.Parse(stable)});
        }
        var inspectors=Resources.FindObjectsOfTypeAll<EditorWindow>().Where(w=>w.GetType().Name=="InspectorWindow").Select(w=>new {title=w.titleContent.text,isLocked=w.GetType().GetProperty("isLocked",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)?.GetValue(w),state=EditorJsonUtility.ToJson(w)}).ToArray();
        var result=new {utc=DateTime.UtcNow.ToString("o"),model=Model,scene=SceneManager.GetActiveScene().path,sceneDirty=SceneManager.GetActiveScene().isDirty,selection=Selection.objects.Where(o=>o).Select(o=>new {o.name,type=o.GetType().FullName,path=AssetDatabase.GetAssetPath(o)}).ToArray(),inspectors,materials=rows};
        if(!string.IsNullOrEmpty(output)) {
            string full=Path.GetFullPath(output), project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            if(full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Receipt must stay outside repo");
            Directory.CreateDirectory(Path.GetDirectoryName(full));File.WriteAllText(full,JsonConvert.SerializeObject(result,Formatting.Indented));
        }
        return result;
    }
}
