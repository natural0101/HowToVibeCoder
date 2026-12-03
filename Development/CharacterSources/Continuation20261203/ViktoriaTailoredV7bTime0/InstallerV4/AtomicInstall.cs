// ROOT ONLY. Exact evidenced material-state prelude; original installer stays unchanged.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static class ViktoriaAtomicInstall
{
    const string Stage="D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v7b_install_v4";
    const string Package="D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v7b_install_v4";
    const string Model="Assets/Models/Floor4_Characters/f4_hr_viktoria.glb";
    const string MaterialId="GlobalObjectId_V1-1-2c3c0d887cba344419b14c874dccde36-14212270611545106340-0";
    const string Clean="3e93bc32d7e5ddce385222a818027a900da9987670ac2d9a7b39e8a4dbc41438";
    const string Normalized="f26c153d6f391d52ecf36ade99d4cc29f6f21ef83b7fd18f33129b96e19b597f";
    static void Need(bool condition,string message) { if(!condition)throw new InvalidOperationException(message); }
    static string Hash(string path) { using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant(); }
    static void Scope() {
        Need(!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,"Stable Edit Mode required");
        Need(SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path=="Assets/Scenes/Floor4_Security.unity" && !SceneManager.GetActiveScene().isDirty,"Single clean F4 scene required");
    }
    static JObject Snapshot(string output,bool mustBeClean) {
        var snapshot=JObject.FromObject(ViktoriaMaterialSnapshot.Capture(output));
        var rows=(JArray)snapshot["materials"];Need(rows.Count==1,"Expected one material and no other dirty subassets");
        var row=rows[0];Need((string)row["id"]==MaterialId && (string)row["name"]=="Material_0" && (string)row["shader"]=="Shader Graphs/glTF-pbrMetallicRoughness","Imported material identity changed");
        Need((bool)row["dirtyBefore"]==(bool)row["dirtyAfter"],"Snapshot itself altered dirty state");
        string hash=(string)row["serializedSha256"];
        if(mustBeClean) Need(hash==Clean && !(bool)row["dirtyAfter"],"Fresh imported material is not the evidenced clean state");
        else Need((hash==Clean || hash==Normalized),"Material contains edits beyond evidenced URP-compatible normalization; abort without reimport");
        return snapshot;
    }
    static void FileGuards(bool allowKnownMaterial) {
        string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        var manifest=JObject.Parse(File.ReadAllText(Package+"/manifest.json"));
        Need(string.Equals(project,Path.GetFullPath((string)manifest["project"]),StringComparison.OrdinalIgnoreCase),"Wrong project");
        foreach(var f in manifest["guards"]) {
            string relative=(string)f["path"],full=Path.GetFullPath(Path.Combine(project,relative));
            Need(full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Guard path leaves project");
            bool exists=(bool)f["exists"];Need(File.Exists(full)==exists && (!exists || Hash(full)==(string)f["sha256"]),"Owning-file guard changed: "+relative);
            if(exists && relative.StartsWith("Assets/",StringComparison.Ordinal) && !relative.EndsWith(".meta",StringComparison.Ordinal) && !relative.EndsWith(".unity",StringComparison.Ordinal))
                foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(relative).Where(a=>a))
                    if(EditorUtility.IsDirty(asset)) Need(allowKnownMaterial && relative==Model && asset is Material && asset.name=="Material_0" && GlobalObjectId.GetGlobalObjectIdSlow(asset).ToString()==MaterialId,"Unrelated unsaved asset: "+relative+" / "+asset.name);
        }
        foreach(var source in manifest["models"]) Need(Hash((string)source["source"])==(string)source["sha256"],"Frozen candidate changed");
    }
    public static object Run(bool install) {
        Scope();FileGuards(true);
        string receipt=Stage+"/atomic_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+(install?"_install":"_check");
        var before=Snapshot(receipt+"/before.json",false);
        // Only the exact recorded normalization may be discarded, never arbitrary dirty edits.
        AssetDatabase.ImportAsset(Model,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
        Scope();FileGuards(false);var clean=Snapshot(receipt+"/clean.json",true);
        // No await, Editor update, or GUI event between this clean readback and original strict guard.
        object result=install ? ViktoriaV7bInstallerV4.Install(Package,receipt+"/transaction_backup") : ViktoriaV7bInstallerV4.Check(Package);
        var summary=new {status=install?"ATOMIC_INSTALL_COMPLETED_VISUAL_PENDING":"ATOMIC_STRICT_PREFLIGHT_PASS",receipt,materialBefore=(string)before["materials"][0]["serializedSha256"],materialClean=(string)clean["materials"][0]["serializedSha256"],strictInstallerGuardUnchanged=true,result};
        File.WriteAllText(receipt+"/result.json",JsonConvert.SerializeObject(summary,Formatting.Indented));return summary;
    }
}
