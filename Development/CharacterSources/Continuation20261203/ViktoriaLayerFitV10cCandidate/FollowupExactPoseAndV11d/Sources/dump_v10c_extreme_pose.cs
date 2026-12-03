using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using UnityEditor;
using System.Security.Cryptography;
// ROOT ONLY export of actual V9 posed/rest meshes for CPU intersections; no renderer or Assets edits.
public static class ViktoriaActualPoseDumpV10c {
 public static object Dump(string output,float idleSeconds,string pose){
  var anchor=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="f4_hr_viktoria");var visual=anchor.Find("ViktoriaVisualV7b");var animator=visual.GetComponent<Animator>();var state=animator.GetCurrentAnimatorStateInfo(0);float speed=animator.speed;
  var ts=visual.GetComponentsInChildren<Transform>(true);var pos=ts.Select(t=>t.localPosition).ToArray();var rot=ts.Select(t=>t.localRotation).ToArray();var sc=ts.Select(t=>t.localScale).ToArray();var rows=new List<object>();var created=new List<Mesh>();
  try{
   animator.speed=0;animator.Play(state.fullPathHash,0,idleSeconds/3f);animator.Update(0);
   string[] names={"Jacket_Body","Jacket_Collar","Shirt_Body","Shirt_Cuff_L","Shirt_Cuff_R","Jacket_Sleeve_L","Jacket_Sleeve_R","Hand_L","Hand_R","Shirt_CollarStand","Shirt_CollarLeaf_L","Shirt_CollarLeaf_R","Jacket_Lapel_L","Jacket_Lapel_R","Trousers"};var skins=visual.GetComponent<LODGroup>().GetLODs()[0].renderers.Cast<SkinnedMeshRenderer>().Where(s=>names.Contains(s.name)).OrderBy(s=>s.name).ToArray();if(skins.Length!=names.Length)throw new InvalidOperationException("Exact cloth/anatomy modules required");
            if(!(pose=="idle" || pose=="wrist_flex30" || pose=="wrist_extend30" || pose=="wrist_twist25" || pose=="collar_extreme"))throw new InvalidOperationException("Unknown explicit deformation pose");
            var bones=skins.SelectMany(s=>s.bones).Distinct().ToArray();
            Action<string,float,Vector3> rotate=(name,angle,axis)=>{var bone=bones.Single(b=>b.name==name);bone.localRotation=bone.localRotation*Quaternion.AngleAxis(angle,axis);};
            if(pose.StartsWith("wrist_",StringComparison.Ordinal)){foreach(var handSide in new[]{"Left","Right"})rotate(handSide+"Hand",pose=="wrist_flex30"?30:pose=="wrist_extend30"?-30:25,pose=="wrist_twist25"?Vector3.up:Vector3.right);}
            if(pose=="collar_extreme"){rotate("Head",35,Vector3.up);rotate("LeftUpperArm",-45,Vector3.right);rotate("LeftLowerArm",-30,Vector3.right);rotate("RightUpperArm",-20,Vector3.right);}

   var firstSkin=skins[0];var worldSkinMatrices=firstSkin.bones.Select((b,i)=>b.localToWorldMatrix*firstSkin.sharedMesh.bindposes[i]).Select(m=>Enumerable.Range(0,16).Select(k=>m[k]).ToArray()).ToArray();
   File.WriteAllText(Path.ChangeExtension(output,"skin.json"),JsonConvert.SerializeObject(new{idleSeconds,pose,jointNames=firstSkin.bones.Select(b=>b.name).ToArray(),worldSkinMatrices,unityColumnMajorMatrix=true},Formatting.Indented));
   using(var stream=File.Create(output))using(var writer=new BinaryWriter(stream)){
    writer.Write(0x39504f53);writer.Write(skins.Length);
    foreach(var skin in skins){var baked=new Mesh();created.Add(baked);skin.BakeMesh(baked);var rest=skin.sharedMesh.vertices;var points=baked.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray();var normals=baked.normals.Select(n=>skin.transform.TransformDirection(n)).ToArray();var indices=baked.triangles;if(rest.Length!=points.Length)throw new InvalidOperationException("Bake topology changed");
     var bytes=System.Text.Encoding.UTF8.GetBytes(skin.name);writer.Write(bytes.Length);writer.Write(bytes);writer.Write(points.Length);writer.Write(indices.Length);
     foreach(var group in new[]{rest,points,normals})foreach(var v in group){writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);}foreach(var i in indices)writer.Write(i);
     rows.Add(new{module=skin.name,vertices=points.Length,triangles=indices.Length/3});
    }
   }
  }finally{animator.Play(state.fullPathHash,0,state.normalizedTime);animator.Update(0);animator.speed=speed;for(int i=0;i<ts.Length;i++){ts[i].localPosition=pos[i];ts[i].localRotation=rot[i];ts[i].localScale=sc[i];}foreach(var m in created)UnityEngine.Object.DestroyImmediate(m);}
  return new{status="ACTUAL_V10C_POSED_MESH_DUMP",output,idleSeconds,pose,modules=rows,poseRestored=true,assetWrites=false};
 }
}

// ROOT ONLY synchronous transient source candidate overlay. Exact source guards, six meshes only.
public static class ViktoriaScopedV10cExactDump {
 public class MeshData {public string name;public float[][] referencePositions,positions,normals;public int[] referenceIndices,indices;public float[][] referenceWeights,weights,uv;public int[][] referenceJoints,joints;}
 public class Patch {public string sourceSha256,candidateSha256;public MeshData[] meshes;public string[] jointNames;}
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
 static Vector3 Convert(float[] p)=>new Vector3(-p[0],p[1],p[2]);
 static int[] ConvertIndices(int[] source){var result=(int[])source.Clone();for(int i=0;i<result.Length;i+=3){result[i+1]=source[i+2];result[i+2]=source[i+1];}return result;}
 public static object Run(string view,string output,float idleSeconds=0f,string pose="idle",int lod=0){
  const string dir="D:/Codex/2026-11-30/x20/work/review_repair/models/candidates/viktoria_layer_fit_v10c_20261203/";
  const string source="C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb";
  Need(Hash(source)=="9b2ed5ed064113222eabc9a2200c6af7eba0fbe2f4cef518a49e0b5b947bc8d1","Installed source hash changed");
  Need(Hash(dir+"Viktoria_LOD0_Idle_Time0.glb")=="bbe9096bcb0fed265ba146ab4cab8b5fcd1911aecd52bf6033d0c165975cb826","Candidate hash changed");
  Need(Hash(dir+"transient_mesh_patch.json")=="dc47c5f09e517c94a49c9c505c5a08a67dbc164faeda41101e8637d0077a8f07","Mesh patch hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Scenes/Floor4_Security.unity")=="6fc02f6fa633b4fb37858b17be7c1b0254b8e97767549a4463e11a91d37ca384","Cleaned scene hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod1.glb")=="b9e84ee3d0b95059d9cf84bfbe68ddad849ff031d24f60a87ab266b3b0099456","Installed LOD1 changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod2.glb")=="04ee072a73f832172c40eb19ca376bc7e9edc2a74e4d4867895ac770ef423412","Installed LOD2 changed");
  Need(Application.isPlaying && SceneManager.GetActiveScene().name=="Floor4_Security","Installed F4 Play required");
  var anchor=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="f4_hr_viktoria");var visual=anchor.Find("ViktoriaVisualV7b");Need(visual,"Installed visual missing");
  Need(lod==0,"Exact V10cLOD0 dump only");
  var patch=JsonConvert.DeserializeObject<Patch>(File.ReadAllText(dir+"transient_mesh_patch.json"));Need(patch.meshes.Length==6 && patch.meshes.Select(p=>p.name).SequenceEqual(new[]{"Jacket_Body","Jacket_Collar","Hand_L","Hand_R","Shirt_Cuff_L","Shirt_Cuff_R"}),"Scoped six-mesh patch required");
  var skins=visual.GetComponent<LODGroup>().GetLODs()[0].renderers.Cast<SkinnedMeshRenderer>().ToArray();var targets=patch.meshes.Select(p=>skins.Single(s=>s.name==p.name)).ToArray();var originals=targets.Select(s=>s.sharedMesh).ToArray();var created=new List<Mesh>();object capture=null;
  try{
   for(int m=0;lod==0 && m<6;m++){
    var data=patch.meshes[m];var original=originals[m];Need(original.subMeshCount==1 && original.blendShapeCount==0 && original.vertexCount==data.referencePositions.Length,"Reference mesh structure changed");
    var before=original.vertices;for(int i=0;i<before.Length;i++)Need((before[i]-Convert(data.referencePositions[i])).sqrMagnitude<1e-12f,"Installed reference position mismatch");
    Need(original.triangles.SequenceEqual(ConvertIndices(data.referenceIndices)),"Installed reference index order/winding mismatch");
    var mesh=new Mesh{name="TRANSIENT_V10C_"+data.name};created.Add(mesh);mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
    var v=data.positions.Select(Convert).ToArray();var n=data.normals.Select(Convert).ToArray();Need(v.Length==n.Length && v.Length==data.weights.Length && v.Length==data.joints.Length,"Invalid candidate vertex/weight counts");
    Need(targets[m].bones.Select(b=>b.name).SequenceEqual(patch.jointNames),"Exact installed source bone order changed");
    var oldWeights=original.boneWeights;Need(oldWeights.Length==before.Length,"Expected four-influence installed skin");
    for(int i=0;i<oldWeights.Length;i++){
     var w=oldWeights[i];var observed=new Dictionary<int,float>();int[] bi={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] bw={w.weight0,w.weight1,w.weight2,w.weight3};for(int k=0;k<4;k++){if(!observed.ContainsKey(bi[k]))observed[bi[k]]=0;observed[bi[k]]+=bw[k];}
     var expected=new Dictionary<int,float>();for(int k=0;k<4;k++){int b=data.referenceJoints[i][k];if(!expected.ContainsKey(b))expected[b]=0;expected[b]+=data.referenceWeights[i][k];}
     foreach(var b in observed.Keys.Concat(expected.Keys).Distinct()){float a=observed.ContainsKey(b)?observed[b]:0;float e=expected.ContainsKey(b)?expected[b]:0;Need(Mathf.Abs(a-e)<.00001f,"Original installed skin weight correspondence changed");}
    }
    var weights=new BoneWeight[v.Length];for(int i=0;i<v.Length;i++){var w=data.weights[i];var j=data.joints[i];Need(w.Length==4 && j.Length==4 && j.All(b=>b>=0&&b<49) && Mathf.Abs(w.Sum()-1)<.00001f,"Invalid candidate skin weights");weights[i]=new BoneWeight{boneIndex0=j[0],boneIndex1=j[1],boneIndex2=j[2],boneIndex3=j[3],weight0=w[0],weight1=w[1],weight2=w[2],weight3=w[3]};}
    mesh.vertices=v;mesh.normals=n;mesh.bindposes=original.bindposes;mesh.boneWeights=weights;if(data.uv!=null){Need(data.uv.Length==v.Length,"Invalid candidate UV count");mesh.uv=data.uv.Select(u=>new Vector2(u[0],1-u[1])).ToArray();}
    mesh.triangles=ConvertIndices(data.indices);mesh.RecalculateBounds();targets[m].sharedMesh=mesh;
   }
   capture=ViktoriaActualPoseDumpV10c.Dump(output,idleSeconds,pose);
  }finally{for(int i=0;i<targets.Length;i++)targets[i].sharedMesh=originals[i];foreach(var mesh in created)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);}
  Need(targets.Select(s=>s.sharedMesh).SequenceEqual(originals),"Original meshes not restored");
  var result=new{status=lod==0?"TRANSIENT_V10C_SIX_MESH_CANDIDATE_PIXELS_REVIEW_PENDING":"INSTALLED_V7B_LOD_COMPARATOR_NOT_V10C",candidateInstalled=false,originalMeshesRestored=true,materialsLightingRigAnd23OtherModulesUnchanged=true,view,lod,pose,capture};File.WriteAllText(Path.ChangeExtension(output,"preview.json"),JsonConvert.SerializeObject(result,Formatting.Indented));return result;
 }
}
return ViktoriaScopedV10cExactDump.Run("extreme","D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_hem_collar_review/v10c_extreme_actual_pose.bin",0f,"collar_extreme",0);
