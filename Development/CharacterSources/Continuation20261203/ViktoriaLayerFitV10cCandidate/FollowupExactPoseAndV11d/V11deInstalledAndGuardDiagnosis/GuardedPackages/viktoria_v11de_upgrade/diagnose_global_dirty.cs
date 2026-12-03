using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static class V11deGlobalDirtyInventory {
 static JArray Inventory(){return new JArray(Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Where(o=>o&&EditorUtility.IsDirty(o)).Select(o=>{
  string path=AssetDatabase.GetAssetPath(o);bool persistent=EditorUtility.IsPersistent(o);bool builtin=!string.IsNullOrEmpty(path)&&!(path.StartsWith("Assets/")||path.StartsWith("Packages/"));
  return new JObject{{"name",o.name},{"type",o.GetType().FullName},{"id",GlobalObjectId.GetGlobalObjectIdSlow(o).ToString()},{"instanceId",o.GetInstanceID()},{"path",path},{"persistent",persistent},{"hideFlags",o.hideFlags.ToString()},{"builtinPath",builtin},{"fileExists",!string.IsNullOrEmpty(path)&&File.Exists(path)},{"currentGlobalGuardIncludes",persistent&&!string.IsNullOrEmpty(path)},{"scope",!persistent?"transientOrScene":string.IsNullOrEmpty(path)?"persistentNoPath":builtin?"builtinOrEditorResource":"projectOrPackageAsset"}};
 }).OrderBy(x=>(string)x["path"]).ThenBy(x=>(string)x["id"]));}
 public static object Run(){
  if(Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)throw new Exception("Stable Edit required");
  for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new Exception("Dirty scene");
  var start=Inventory();EditorSceneManager.OpenScene("Assets/Scenes/Floor4_Security.unity",OpenSceneMode.Single);var afterOpen=Inventory();
  var manifest=JObject.Parse(File.ReadAllText("D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v11de_upgrade/manifest.json"));
  foreach(var p in ((JObject)manifest["guards"]).Properties().Where(p=>!p.Name.EndsWith(".meta")&&!p.Name.EndsWith(".unity")))AssetDatabase.LoadAllAssetsAtPath(p.Name);
  var loaded=Inventory();string output="D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v11de_upgrade/global_dirty_inventory_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".json";
  var result=new JObject{{"status","GLOBAL_DIRTY_METADATA_ONLY_DIAGNOSIS"},{"beforeOpen",start},{"afterOpen",afterOpen},{"afterOwningLoad",loaded},{"materialOrMeshSerialization",false},{"assetSaveReimportReset",false},{"sceneDirty",SceneManager.GetActiveScene().isDirty}};
  File.WriteAllText(output,result.ToString(Formatting.Indented));return new{status=(string)result["status"],output,totalDirty=loaded.Count,globalGuardDirty=loaded.Count(x=>(bool)x["currentGlobalGuardIncludes"]),sceneDirty=SceneManager.GetActiveScene().isDirty};
 }
}
return V11deGlobalDirtyInventory.Run();
