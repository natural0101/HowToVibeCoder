// Unrelated objects are never cleared, saved or reimported. No Mesh serialization.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static partial class ViktoriaV11deUpgrade {
 static JObject UnrelatedEnvironment(JObject manifest){
  var owned=new HashSet<string>(((JObject)manifest["guards"]).Properties().Select(p=>p.Name));
  Func<UnityEngine.Object,bool> include=o=>o&&EditorUtility.IsPersistent(o)&&EditorUtility.IsDirty(o)&&!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(o))&&!owned.Contains(AssetDatabase.GetAssetPath(o));
  var objects=Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Where(include).OrderBy(o=>Id(o)).ThenBy(o=>o.GetType().FullName).ThenBy(o=>o.name).ToArray();
  var rows=new JArray();var files=new JObject();
  foreach(var o in objects){
   string path=AssetDatabase.GetAssetPath(o);var row=new JObject{{"id",Id(o)},{"name",o.name},{"type",o.GetType().FullName},{"path",path},{"dirty",EditorUtility.IsDirty(o)},{"hideFlags",o.hideFlags.ToString()}};
   if(o is Material)row["fullMaterialDigest"]=Digest(o);
   if(o is Texture texture){row["updateCount"]=texture.updateCount;row["imageContentsHash"]=texture.imageContentsHash.ToString();row["width"]=texture.width;row["height"]=texture.height;}
   rows.Add(row);
   if(files[path]==null)files[path]=File.Exists(path)?(JToken)Hash(path):JValue.CreateNull();
  }
  var idsAfter=Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Where(include).Select(o=>Id(o)).OrderBy(x=>x).ToArray();
  Need(objects.Select(o=>Id(o)).OrderBy(x=>x).SequenceEqual(idsAfter),"Unrelated snapshot reads changed dirty inventory");
  return new JObject{{"dirtyObjects",rows},{"sourceFiles",files}};
 }
 static void PreserveUnrelated(JObject manifest,JObject before,string backup,int importCount){
  var after=UnrelatedEnvironment(manifest);File.WriteAllText(backup+"/unrelated-after.json",after.ToString(Formatting.Indented));
  string path=Package+"/runtime_font_counter_contract.json";Need(Hash(path)==FontCounterContractSha256,"Frozen runtime font counter contract changed");
  var contract=JObject.Parse(File.ReadAllText(path));Need(Hash((string)contract["sourceBefore"])==(string)contract["sourceBeforeSha256"]&&Hash((string)contract["sourceAfter"])==(string)contract["sourceAfterSha256"],"Live differential evidence changed");
  var deltas=V11deUnrelatedPolicy.Validate(before,after,(JArray)contract["fontTextures"],importCount);
  File.WriteAllText(backup+"/unrelated-invariant-receipt.json",new JObject{{"status","UNRELATED_SOURCE_AND_CONTENT_PRESERVED"},{"sourceHashesExact",true},{"materialDigestsExact",true},{"runtimeFontCounterDeltas",deltas},{"exactSynchronousImports",importCount}}.ToString(Formatting.Indented));
 }
}
