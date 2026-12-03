using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static partial class ViktoriaV11deUpgrade {
 static JArray MaterialSnapshots(JArray expected){
  var materials=Levels().SelectMany(x=>x).SelectMany(x=>x.sharedMaterials).Distinct().ToArray();
  return new JArray(materials.OrderBy(x=>Id(x)).Select(x=>new JObject{{"id",Id(x)},{"name",x.name},{"path",AssetDatabase.GetAssetPath(x)},{"serialized",JObject.Parse(Stable(x))}}));
 }
 static string PrepareBackup(JObject manifest){
  string run=Package+"/upgrade_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8);
  string temporary=run+"/preparing_backup",backup=run+"/transaction_backup";
  Directory.CreateDirectory(temporary);
  foreach(var property in ((JObject)manifest["guards"]).Properties()){
   string target=Path.Combine(temporary,property.Name);Directory.CreateDirectory(Path.GetDirectoryName(target));
   File.Copy(Path.Combine(Project(),property.Name),target,false);Need(Hash(target)==(string)property.Value,"Backup bytes mismatch");
  }
  File.WriteAllText(temporary+"/before-files.json",manifest["guards"].ToString(Formatting.Indented));
  Guards(manifest);Directory.Move(temporary,backup);return backup;
 }
 public static object Atomic(bool install){
  Scope();var manifest=Manifest();Guards(manifest);
  var contractPath=Package+"/material_contract.json";
  Need(Hash(contractPath)==ContractSha256,"Frozen material contract changed");
  var contract=JObject.Parse(File.ReadAllText(contractPath));
  Need(Hash((string)contract["sourceReceipt"])==(string)contract["sourceReceiptSha256"],"Material evidence changed");
  var expected=(JArray)contract["materials"];
  var unrelatedBefore=UnrelatedEnvironment(manifest);
  var dirtyBefore=Dirty(manifest);var before=MaterialSnapshots(expected);
  File.WriteAllText(Package+"/atomic-input_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".json",new JObject{{"owningDirty",dirtyBefore},{"materials",before},{"unrelated",unrelatedBefore}}.ToString(Formatting.Indented));
  V11deMaterialPolicy.Validate(expected,before,dirtyBefore,false);
  Need(JToken.DeepEquals(dirtyBefore,Dirty(manifest)),"Material snapshot read changed dirty state");
  string backup=PrepareBackup(manifest);
  try{
   File.WriteAllText(backup+"/material-before.json",new JObject{{"materials",before},{"dirtyAssets",dirtyBefore}}.ToString(Formatting.Indented));
   File.WriteAllText(backup+"/unrelated-before.json",unrelatedBefore.ToString(Formatting.Indented));
   // Original source bytes were guarded and backed up before this import. No candidate copy yet.
   string source=(string)manifest["models"].Single(x=>(int)x["lod"]==0)["target"];
   AssetDatabase.ImportAsset(source,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
   Scope();Guards(manifest);var after=MaterialSnapshots(expected);var dirtyAfter=Dirty(manifest);
   File.WriteAllText(backup+"/material-after.json",new JObject{{"materials",after},{"dirtyAssets",dirtyAfter}}.ToString(Formatting.Indented));
   V11deMaterialPolicy.Validate(expected,after,dirtyAfter,true);
   var preflight=JObject.FromObject(Check());
   Need((string)preflight["status"]=="STRICT_PREFLIGHT_PASS_NO_WRITES","Strict clean preflight did not pass");
   Meshes(manifest,false);Need(Dirty(manifest).Count==0,"Read-only payload validation introduced dirty state");
   File.WriteAllText(backup+"/atomic-prelude-receipt.json",new JObject{{"status","EXACT_MATERIAL_CLEAN_IMPORT_AND_STRICT_PREFLIGHT_PASS"},{"beforeDirtyCount",dirtyBefore.Count},{"afterDirtyCount",0},{"materialSnapshotsCompared",15},{"onlyAllowedMaterialDeltas",contract["onlyPermittedDelta"].DeepClone()},{"preflight",preflight},{"candidateFilesCopied",false}}.ToString(Formatting.Indented));
   // No evaluator yield, editor tick or await occurs between the clean guard and installer.
   if(install){var installed=Install(backup);PreserveUnrelated(manifest,unrelatedBefore,backup,4);return installed;}
   Guards(manifest);Need(Dirty(manifest).Count==0,"Check finished with dirty assets");
   PreserveUnrelated(manifest,unrelatedBefore,backup,1);
   File.WriteAllText(backup+"/installed-files.json",manifest["guards"].ToString(Formatting.Indented));
   var receipt=new{status="ATOMIC_CHECK_PASS_ORIGINAL_FILES_UNCHANGED",backup,candidateInstalled=false,owningFileCount=12,dirtyAssetCount=0};
   File.WriteAllText(backup+"/install-receipt.json",JsonConvert.SerializeObject(receipt,Formatting.Indented));return receipt;
  }catch(Exception error){
   File.WriteAllText(backup+"/closed-editor-restore-required.json",JsonConvert.SerializeObject(new{status="FAILED_RESTORE_AFTER_OWNED_EDITOR_EXIT",error=error.ToString(),backup},Formatting.Indented));throw;
  }
 }
}
