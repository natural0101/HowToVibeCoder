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
// ROOT ONLY. In-place three GLB update. No scene save, hierarchy rebuild, or in-Editor rollback.
public static partial class ViktoriaV11deUpgrade {
 const string Package="D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v11de_upgrade_v3";
 const string ScenePath="Assets/Scenes/Floor4_Security.unity";
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 static string Sha(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
 static string Hash(string p)=>Sha(File.ReadAllBytes(p));
 static string Id(UnityEngine.Object o)=>o?GlobalObjectId.GetGlobalObjectIdSlow(o).ToString():"null";
 static string Stable(UnityEngine.Object o){Need(!(o is Mesh),"Mesh serializer forbidden: use read-only MeshDigest");var j=JObject.Parse(EditorJsonUtility.ToJson(o));foreach(var r in j.DescendantsAndSelf().OfType<JObject>().Where(x=>x["instanceID"]!=null).ToArray()){var target=EditorUtility.InstanceIDToObject((int)r["instanceID"]);r.RemoveAll();r["stableObject"]=Id(target);}return j.ToString(Formatting.None);}
 static string Digest(UnityEngine.Object o)=>o is Mesh mesh ? MeshDigest(mesh) : Sha(System.Text.Encoding.UTF8.GetBytes(Stable(o)));
 static string MeshDigest(Mesh mesh){
  bool wasDirty=EditorUtility.IsDirty(mesh);using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
   w.Write(mesh.name);w.Write(mesh.vertexCount);w.Write((int)mesh.indexFormat);var bounds=mesh.bounds;foreach(float v in new[]{bounds.center.x,bounds.center.y,bounds.center.z,bounds.extents.x,bounds.extents.y,bounds.extents.z})w.Write(v);
   using(var data=Mesh.AcquireReadOnlyMeshData(mesh)){var d=data[0];w.Write(d.vertexBufferCount);foreach(var a in mesh.GetVertexAttributes()){w.Write((int)a.attribute);w.Write((int)a.format);w.Write(a.dimension);w.Write(a.stream);}for(int i=0;i<d.vertexBufferCount;i++){var bytes=d.GetVertexData<byte>(i).ToArray();w.Write(bytes.Length);w.Write(bytes);}var indices=d.GetIndexData<byte>().ToArray();w.Write(indices.Length);w.Write(indices);w.Write(d.subMeshCount);for(int i=0;i<d.subMeshCount;i++){var b=d.GetSubMesh(i);w.Write(b.indexStart);w.Write(b.indexCount);w.Write((int)b.topology);w.Write(b.baseVertex);w.Write(b.firstVertex);w.Write(b.vertexCount);}}
   foreach(var b in mesh.bindposes)for(int i=0;i<16;i++)w.Write(b[i]);var counts=mesh.GetBonesPerVertex();var weights=mesh.GetAllBoneWeights();w.Write(counts.Length);for(int i=0;i<counts.Length;i++)w.Write(counts[i]);w.Write(weights.Length);for(int i=0;i<weights.Length;i++){w.Write(weights[i].boneIndex);w.Write(weights[i].weight);}w.Flush();Need(wasDirty==EditorUtility.IsDirty(mesh),"Read-only fingerprint changed mesh dirty state");return Sha(stream.ToArray());
  }
 }
 static JObject Manifest()=>JObject.Parse(File.ReadAllText(Package+"/manifest.json"));
 static string Project()=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
 static void Scope(){Need(!Application.isPlaying&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Stable Edit Mode required");Need(SceneManager.sceneCount==1&&SceneManager.GetActiveScene().path==ScenePath&&!SceneManager.GetActiveScene().isDirty,"Single clean F4 scene required");}
 static void Guards(JObject m,bool installed=false){Need(string.Equals(Project(),Path.GetFullPath((string)m["project"]),StringComparison.OrdinalIgnoreCase),"Wrong project");foreach(var p in ((JObject)m["guards"]).Properties()){string expected=(string)p.Value;if(installed){var model=m["models"].SingleOrDefault(x=>(string)x["target"]==p.Name);if(model!=null)expected=(string)model["sha256"];}string full=Path.GetFullPath(Path.Combine(Project(),p.Name));Need(full.StartsWith(Project()+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Guard leaves project");Need(File.Exists(full)&&Hash(full)==expected,"Owning file changed: "+p.Name);}foreach(var model in m["models"]){Need(Hash((string)model["source"])==(string)model["sha256"],"Frozen candidate changed");Need(Hash((string)model["patch"])==(string)model["patchSha256"],"Frozen patch changed");}}
 static Transform Visual(){var anchors=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>t.name=="f4_hr_viktoria").ToArray();Need(anchors.Length==1,"Exactly one canonical anchor required");var visual=anchors[0].Find("ViktoriaVisualV7b");Need(visual,"Installed visual missing");return visual;}
 static SkinnedMeshRenderer[][] Levels(){var v=Visual();var group=v.GetComponent<LODGroup>();Need(group&&group.enabled,"Enabled LODGroup missing");var levels=group.GetLODs();Need(levels.Length==3&&levels.Select(x=>x.screenRelativeTransitionHeight).SequenceEqual(new[]{.18f,.08f,0f}),"LOD thresholds changed");Need(levels.All(x=>x.renderers.Length==29&&x.renderers.All(r=>r is SkinnedMeshRenderer)),"Expected three29-module LODs");var skins=levels.Select(x=>x.renderers.Cast<SkinnedMeshRenderer>().ToArray()).ToArray();Need(skins.SelectMany(x=>x).SelectMany(x=>x.bones).Distinct().Count()==49,"One49-bone rig required");Need(skins.SelectMany(x=>x).SelectMany(x=>x.sharedMaterials).Distinct().Count()==15,"Fifteen shared materials required");var anim=v.GetComponent<Animator>();Need(anim&&anim.enabled&&anim.runtimeAnimatorController&&!anim.applyRootMotion,"Native animator contract missing");var clips=anim.runtimeAnimatorController.animationClips.Distinct().ToArray();Need(clips.Length==1&&Mathf.Abs(clips[0].length-3)<.001f&&AnimationUtility.GetAnimationClipSettings(clips[0]).loopTime,"Native3-second looping Idle missing");return skins;}
 static JObject State(){var visual=Visual();var levels=Levels();var components=visual.parent.GetComponentsInChildren<Component>(true);Need(components.All(c=>c),"Missing component");var state=new JObject();var hierarchy=new JObject();foreach(var c in components)hierarchy[Id(c)]=Digest(c);state["hierarchy"]=hierarchy;var materials=new JObject();foreach(var m in levels.SelectMany(x=>x).SelectMany(x=>x.sharedMaterials).Distinct())materials[Id(m)]=Digest(m);state["materials"]=materials;var unchanged=new JObject();var binds=new JObject();var changed=new HashSet<string>(new[]{"Jacket_Body","Jacket_Collar","Hand_L","Hand_R","Shirt_Cuff_L","Shirt_Cuff_R","Jacket_Sleeve_L","Jacket_Sleeve_R","Shirt_Body"});foreach(var skin in levels.SelectMany(x=>x)){Need(skin.sharedMesh,"Missing mesh");string key=Id(skin.sharedMesh);if(!changed.Contains(skin.name))unchanged[key]=Digest(skin.sharedMesh);binds[key]=JArray.FromObject(skin.sharedMesh.bindposes.Select(b=>Enumerable.Range(0,16).Select(i=>b[i]).ToArray()).ToArray());}state["unchanged20MeshesEachLod"]=unchanged;state["allMeshBindposes"]=binds;return state;}
 static JArray Dirty(JObject m){var rows=new JArray();foreach(var p in ((JObject)m["guards"]).Properties().Where(p=>!p.Name.EndsWith(".meta")&&!p.Name.EndsWith(".unity")))foreach(var a in AssetDatabase.LoadAllAssetsAtPath(p.Name).Where(a=>a))if(EditorUtility.IsDirty(a))rows.Add(new JObject{{"path",p.Name},{"name",a.name},{"type",a.GetType().FullName},{"id",Id(a)}});return new JArray(rows.OrderBy(x=>(string)x["id"]));}
 public static object Check(){Scope();var m=Manifest();Guards(m);var dirty=Dirty(m);var state=dirty.Count==0?State():null;Need(dirty.Count!=0 || Dirty(m).Count==0,"Preflight reads introduced dirty state");string output=Package+"/preflight_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".json";var result=new JObject{{"status",dirty.Count==0?"STRICT_PREFLIGHT_PASS_NO_WRITES":"PREFLIGHT_DIRTY_ASSETS_REQUIRES_DIAGNOSIS"},{"state",state},{"dirtyAssets",dirty},{"assetWrites",false}};File.WriteAllText(output,result.ToString(Formatting.Indented));return new{status=(string)result["status"],output,dirtyAssetCount=dirty.Count,sceneUnchanged=true};}
 public class MeshData{public string name;public float[][] referencePositions,positions,normals,referenceWeights,weights,uv;public int[] referenceIndices,indices;public int[][] referenceJoints,joints;}
 public class Patch{public string sourceSha256,candidateSha256;public MeshData[] meshes;public string[] jointNames;}
 static Vector3 Convert(float[] p)=>new Vector3(-p[0],p[1],p[2]);
 static int[] Indices(int[] a){var r=(int[])a.Clone();for(int i=0;i<r.Length;i+=3){r[i+1]=a[i+2];r[i+2]=a[i+1];}return r;}
 static void Meshes(JObject m,bool candidate){var levels=Levels();foreach(var model in m["models"]){int lod=(int)model["lod"];var patch=JsonConvert.DeserializeObject<Patch>(File.ReadAllText((string)model["patch"]));Need(patch.meshes.Length==9,"Nine changed modules required");foreach(var data in patch.meshes){var skin=levels[lod].Single(x=>x.name==data.name);var mesh=skin.sharedMesh;Need(mesh&&AssetDatabase.GetAssetPath(mesh)==(string)model["target"],"Stable source mesh reference lost");Need(mesh.subMeshCount==1&&mesh.blendShapeCount==0&&skin.bones.Select(b=>b.name).SequenceEqual(patch.jointNames),"Mesh/rig contract changed");var expected=candidate?data.positions:data.referencePositions;var vertices=mesh.vertices;Need(vertices.Length==expected.Length,"Vertex count differs from exact payload");for(int i=0;i<vertices.Length;i++)Need((vertices[i]-Convert(expected[i])).sqrMagnitude<1e-12f,"Position differs from exact payload");Need(mesh.triangles.SequenceEqual(Indices(candidate?data.indices:data.referenceIndices)),"Triangle order/winding differs from exact payload");bool dirtyBeforeWeights=EditorUtility.IsDirty(mesh);var counts=mesh.GetBonesPerVertex();var weights=mesh.GetAllBoneWeights();var ew=candidate?data.weights:data.referenceWeights;var ej=candidate?data.joints:data.referenceJoints;Need(counts.Length==vertices.Length,"Native variable skin count missing");int cursor=0;for(int i=0;i<vertices.Length;i++){Need(counts[i]>0&&counts[i]<=4,"Invalid influence count");var observed=new Dictionary<int,float>();float sum=0;for(int k=0;k<counts[i];k++){Need(cursor<weights.Length,"Truncated native weights");var w=weights[cursor++];Need(w.boneIndex>=0&&w.boneIndex<49&&!float.IsNaN(w.weight)&&!float.IsInfinity(w.weight)&&w.weight>=0,"Invalid native weight");if(!observed.ContainsKey(w.boneIndex))observed[w.boneIndex]=0;observed[w.boneIndex]+=w.weight;sum+=w.weight;}for(int bone=0;bone<49;bone++){float a=observed.ContainsKey(bone)?observed[bone]:0,b=0;for(int k=0;k<4;k++)if(ej[i][k]==bone)b+=ew[i][k];Need(Mathf.Abs(a-b)<.00001f,"Skin weights differ from payload");}Need(Mathf.Abs(sum-1)<.00001f,"Invalid weight sum");}Need(cursor==weights.Length&&dirtyBeforeWeights==EditorUtility.IsDirty(mesh),"Native read altered skin state");if(candidate){var normals=mesh.normals;Need(normals.Length==vertices.Length,"Normals missing");for(int i=0;i<normals.Length;i++)Need((normals[i]-Convert(data.normals[i])).sqrMagnitude<1e-10f,"Normals differ from exact payload");if(data.uv!=null){var uv=mesh.uv;Need(uv.Length==vertices.Length,"UV missing");for(int i=0;i<uv.Length;i++)Need((uv[i]-new Vector2(data.uv[i][0],1-data.uv[i][1])).sqrMagnitude<1e-12f,"UV differs from exact payload");}}}}}
 public static object Install(string preparedBackup){Scope();var m=Manifest();Guards(m);Need(Dirty(m).Count==0,"Unsaved owning assets; run read-only Check and diagnose");Meshes(m,false);var before=State();string backup=Path.GetFullPath(preparedBackup);Need(backup.StartsWith(Path.GetFullPath(Package)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Prepared backup outside package");Need(JToken.DeepEquals(JObject.Parse(File.ReadAllText(backup+"/before-files.json")),m["guards"]),"Prepared backup manifest mismatch");foreach(var p in ((JObject)m["guards"]).Properties())Need(Hash(Path.Combine(backup,p.Name))==(string)p.Value,"Prepared backup bytes mismatch");Need(Dirty(m).Count==0,"Read checks introduced unsaved data");File.WriteAllText(backup+"/before-invariants.json",before.ToString(Formatting.Indented));try{foreach(var model in m["models"])File.Copy((string)model["source"],Path.Combine(Project(),(string)model["target"]),true);foreach(var model in m["models"])AssetDatabase.ImportAsset((string)model["target"],ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);Scope();Guards(m,true);Need(Dirty(m).Count==0,"Import left dirty owning assets; no save allowed");EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Scope();Meshes(m,true);var after=State();Need(Dirty(m).Count==0,"Post-import read checks introduced dirty data");Need(JToken.DeepEquals(before,after),"Hierarchy/material/unchanged mesh/bindpose invariant mismatch");Guards(m,true);var files=(JObject)m["guards"].DeepClone();foreach(var model in m["models"])files[(string)model["target"]]=(string)model["sha256"];File.WriteAllText(backup+"/installed-files.json",files.ToString(Formatting.Indented));File.WriteAllText(backup+"/after-invariants.json",after.ToString(Formatting.Indented));var receipt=new{status="V11DE_THREE_GLB_IN_PLACE_UPGRADE_VERIFIED_VISUAL_PENDING",backup,changedFiles=m["models"].Select(x=>(string)x["target"]).ToArray(),sceneMetaNativeAnimationByteExact=true,hierarchyMaterialMeshIdsAndBindsPreserved=true,installedReviewAndStandalonePending=true};File.WriteAllText(backup+"/install-receipt.json",JsonConvert.SerializeObject(receipt,Formatting.Indented));return receipt;}catch(Exception error){File.WriteAllText(backup+"/closed-editor-restore-required.json",JsonConvert.SerializeObject(new{status="FAILED_RESTORE_AFTER_OWNED_EDITOR_EXIT",error=error.ToString(),backup},Formatting.Indented));throw;}}
}

// Pure policy shared by live guard and executable negative tests. No Unity dependency.
public static class V11deMaterialPolicy {
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 public static void Validate(JArray contract,JArray actual,JArray dirty,bool cleanRequired){
  Need(contract.Count==15 && actual.Count==15,"Exactly fifteen materials required");
  Need(contract.Select(x=>(string)x["id"]).Distinct().Count()==15,"Contract contains duplicate IDs");
  Need(actual.Select(x=>(string)x["id"]).Distinct().Count()==15,"Actual material IDs duplicated");
  foreach(var row in actual){
   var expected=contract.SingleOrDefault(x=>(string)x["id"]==(string)row["id"]);
   Need(expected!=null,"Foreign material ID");
   Need((string)row["name"]==(string)expected["name"] && (string)row["path"]==(string)expected["path"],"Material identity drift");
   bool clean=JToken.DeepEquals(row["serialized"],expected["predictedClean"]);
   bool normalized=JToken.DeepEquals(row["serialized"],expected["normalized"]);
   Need(clean || (!cleanRequired && normalized),"Unexpected full material snapshot");
  }
  Need(!cleanRequired || dirty.Count==0,"Clean import left dirty assets");
  foreach(var row in dirty){
   Need((string)row["type"]=="UnityEngine.Material","Non-material dirty asset rejected");
   var expected=contract.SingleOrDefault(x=>(string)x["id"]==(string)row["id"]);
   Need(expected!=null && (string)row["path"]==(string)expected["path"] && (string)row["name"]==(string)expected["name"],"Unrelated dirty asset rejected");
   var material=actual.Single(x=>(string)x["id"]==(string)row["id"]);
   Need(JToken.DeepEquals(material["serialized"],expected["normalized"]),"Dirty material does not match exact recorded normalized snapshot");
  }
 }
}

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

public static partial class ViktoriaV11deUpgrade { const string ContractSha256="a6061fd2c5261c9a2b9687c89d5ff97870b63e2c838d53deaeb066a13d85fc89"; }

// Unrelated objects are never cleared, saved or reimported. No Mesh serialization.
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

// Pure differential guard. Only observed runtime font upload counters are volatile.
public static class V11deUnrelatedPolicy {
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 public static JArray Validate(JObject before,JObject after,JArray fontContract,int importCount){
  Need(importCount==1||importCount==4,"Exact synchronous import count required");
  Need(fontContract.Count==23&&fontContract.Select(r=>(string)r["id"]).Distinct().Count()==23,"Expected twenty-three evidenced font identities");
  Need(JToken.DeepEquals(before["sourceFiles"],after["sourceFiles"]),"Unrelated source file hashes changed");
  var a=(JObject)before.DeepClone();var z=(JObject)after.DeepClone();var aa=(JArray)a["dirtyObjects"];var zz=(JArray)z["dirtyObjects"];var deltas=new JArray();
  Need(aa.Count==zz.Count&&aa.Select(r=>(string)r["id"]).Distinct().Count()==aa.Count&&zz.Select(r=>(string)r["id"]).Distinct().Count()==zz.Count,"Unrelated dirty inventory count or identity ambiguity");
  foreach(JObject row in aa){
   var other=zz.OfType<JObject>().SingleOrDefault(r=>(string)r["id"]==(string)row["id"]);Need(other!=null,"Unrelated dirty identity disappeared");
   if(JToken.DeepEquals(row,other))continue;
   var expected=fontContract.SingleOrDefault(r=>(string)r["id"]==(string)row["id"]);
   if(expected==null)continue; // Final full equality rejects every unrecorded difference.
   Need(row["updateCount"]!=null&&other["updateCount"]!=null,"Runtime font counter missing");
   long oldValue=(long)row["updateCount"],newValue=(long)other["updateCount"];
   Need(newValue>=oldValue&&newValue-oldValue<=importCount,"Runtime font counter delta exceeds exact import budget");
   row.Remove("updateCount");other.Remove("updateCount");
   Need(JToken.DeepEquals(row,expected)&&JToken.DeepEquals(other,expected),"Runtime font identity/content changed beyond its counter");
   deltas.Add(new JObject{{"id",row["id"].DeepClone()},{"path",row["path"].DeepClone()},{"beforeUpdateCount",oldValue},{"afterUpdateCount",newValue},{"permittedMaximumDelta",importCount}});
  }
  Need(JToken.DeepEquals(a,z),"Unrelated loaded state changed beyond exact evidenced runtime font counters");return deltas;
 }
}

public static partial class ViktoriaV11deUpgrade { const string FontCounterContractSha256="4b3780d3ad9b485fc3361c70380861bdfa772c2e786335a31e3b302fb2f7b55e"; }
return ViktoriaV11deUpgrade.Atomic(false);
