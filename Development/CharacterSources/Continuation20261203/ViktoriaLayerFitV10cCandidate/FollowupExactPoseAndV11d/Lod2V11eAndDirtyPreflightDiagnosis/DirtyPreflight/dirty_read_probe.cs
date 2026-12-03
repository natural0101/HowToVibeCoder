// ROOT ONLY READ DIAGNOSTIC. No reimport, clearDirty, save, mesh/material assignment or scene mutation.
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
public static class ViktoriaDirtyReadProbe {
 static string Sha(string p){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
 static string TextSha(string text){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();}
 public static object Run(){
  if(Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||SceneManager.GetActiveScene().isDirty||SceneManager.GetActiveScene().path!="Assets/Scenes/Floor4_Security.unity")throw new Exception("Clean stable F4 Edit required");
  const string dir="D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v11d_upgrade";var manifest=JObject.Parse(File.ReadAllText(dir+"/manifest.json"));string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));foreach(var p in ((JObject)manifest["guards"]).Properties())if(Sha(Path.Combine(project,p.Name))!=(string)p.Value)throw new Exception("Owning file drift: "+p.Name);
  var all=manifest["models"].SelectMany(model=>AssetDatabase.LoadAllAssetsAtPath((string)model["target"]).Where(a=>a).Select(a=>(path:(string)model["target"],asset:a))).ToArray();var start=all.Select(x=>new{id=GlobalObjectId.GetGlobalObjectIdSlow(x.asset).ToString(),x.path,x.asset.name,type=x.asset.GetType().FullName,dirty=EditorUtility.IsDirty(x.asset)}).ToArray();var rows=new List<object>();
  foreach(var pair in all){var a=pair.asset;if(!(a is Mesh)&&!(a is Material))continue;bool before=EditorUtility.IsDirty(a);int binds=-1;if(a is Mesh mesh)binds=mesh.bindposes.Length;bool afterBindRead=EditorUtility.IsDirty(a);string json=EditorJsonUtility.ToJson(a);bool afterJson=EditorUtility.IsDirty(a);rows.Add(new{id=GlobalObjectId.GetGlobalObjectIdSlow(a).ToString(),pair.path,a.name,type=a.GetType().FullName,before,afterBindRead,afterJson,binds,serializationBytes=json.Length,rawSerializedSha256=TextSha(json)});}
  foreach(var p in ((JObject)manifest["guards"]).Properties())if(Sha(Path.Combine(project,p.Name))!=(string)p.Value)throw new Exception("Source changed during read probe");
  var end=all.Select(x=>new{id=GlobalObjectId.GetGlobalObjectIdSlow(x.asset).ToString(),dirty=EditorUtility.IsDirty(x.asset)}).ToArray();string output=dir+"/dirty_read_probe_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".json";File.WriteAllText(output,JsonConvert.SerializeObject(new{status="READ_ONLY_DIRTY_TRANSITION_DIAGNOSTIC",start,rows,end,owningFileHashesUnchanged=true,assetsSaveOrReimportRequested=false},Formatting.Indented));return new{status="READ_ONLY_DIRTY_TRANSITION_DIAGNOSTIC",output,initialDirty=start.Count(x=>x.dirty),finalDirty=end.Count(x=>x.dirty)};
 }
}

return ViktoriaDirtyReadProbe.Run();
