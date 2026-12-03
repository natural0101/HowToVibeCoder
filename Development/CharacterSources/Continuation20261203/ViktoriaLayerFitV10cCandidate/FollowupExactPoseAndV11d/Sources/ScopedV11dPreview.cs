// ROOT ONLY synchronous transient source candidate overlay. Exact source guards, nine meshes only.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using System.Security.Cryptography;
public static class ViktoriaScopedV11dPreview {
 public class MeshData {public string name;public float[][] referencePositions,positions,normals;public int[] referenceIndices,indices;public float[][] referenceWeights,weights,uv;public int[][] referenceJoints,joints;}
 public class Patch {public string sourceSha256,candidateSha256;public MeshData[] meshes;public string[] jointNames;}
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
 static Vector3 Convert(float[] p)=>new Vector3(-p[0],p[1],p[2]);
 static int[] ConvertIndices(int[] source){var result=(int[])source.Clone();for(int i=0;i<result.Length;i+=3){result[i+1]=source[i+2];result[i+2]=source[i+1];}return result;}
 public static object Run(string view,string output,float idleSeconds=0f,string pose="idle",int lod=0){
  const string dir="D:/Codex/2026-11-30/x20/work/review_repair/models/candidates/viktoria_inner_shirt_fit_v11d_20261203/";
  const string source="C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb";
  Need(Hash(source)=="9b2ed5ed064113222eabc9a2200c6af7eba0fbe2f4cef518a49e0b5b947bc8d1","Installed source hash changed");
  Need(Hash(dir+"Viktoria_LOD0_Idle_Time0.glb")=="3405ccbabc2ffb32d84b81db1faf74af111ef6e62b554638c6ebc8fdd0dba3cd","Candidate hash changed");
  Need(Hash(dir+"transient_mesh_patch.json")=="4918c402abae14b3c2ea88c38499ef2ea145fea681d4d916934a778172160cc5","Mesh patch hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Scenes/Floor4_Security.unity")=="6fc02f6fa633b4fb37858b17be7c1b0254b8e97767549a4463e11a91d37ca384","Cleaned scene hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod1.glb")=="b9e84ee3d0b95059d9cf84bfbe68ddad849ff031d24f60a87ab266b3b0099456","Installed LOD1 changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod2.glb")=="04ee072a73f832172c40eb19ca376bc7e9edc2a74e4d4867895ac770ef423412","Installed LOD2 changed");
  Need(Application.isPlaying && SceneManager.GetActiveScene().name=="Floor4_Security","Installed F4 Play required");
  var anchor=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="f4_hr_viktoria");var visual=anchor.Find("ViktoriaVisualV7b");Need(visual,"Installed visual missing");
  Need(lod==0,"V11d candidate is LOD0 only");
  var patch=JsonConvert.DeserializeObject<Patch>(File.ReadAllText(dir+"transient_mesh_patch.json"));Need(patch.meshes.Length==9 && patch.meshes.Select(p=>p.name).SequenceEqual(new[]{"Jacket_Body","Jacket_Collar","Hand_L","Hand_R","Shirt_Cuff_L","Shirt_Cuff_R","Jacket_Sleeve_L","Jacket_Sleeve_R","Shirt_Body"}),"Scoped nine-mesh patch required");
  var skins=visual.GetComponent<LODGroup>().GetLODs()[0].renderers.Cast<SkinnedMeshRenderer>().ToArray();var targets=patch.meshes.Select(p=>skins.Single(s=>s.name==p.name)).ToArray();var originals=targets.Select(s=>s.sharedMesh).ToArray();var created=new List<Mesh>();object capture=null;
  try{
   for(int m=0;lod==0 && m<9;m++){
    var data=patch.meshes[m];var original=originals[m];Need(original.subMeshCount==1 && original.blendShapeCount==0 && original.vertexCount==data.referencePositions.Length,"Reference mesh structure changed");
    var before=original.vertices;for(int i=0;i<before.Length;i++)Need((before[i]-Convert(data.referencePositions[i])).sqrMagnitude<1e-12f,"Installed reference position mismatch");
    Need(original.triangles.SequenceEqual(ConvertIndices(data.referenceIndices)),"Installed reference index order/winding mismatch");
    var mesh=new Mesh{name="TRANSIENT_V11D_"+data.name};created.Add(mesh);mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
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
   capture=ViktoriaCandidateCaptureV11d.Capture(view,lod,idleSeconds,output,pose);
  }finally{for(int i=0;i<targets.Length;i++)targets[i].sharedMesh=originals[i];foreach(var mesh in created)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);}
  Need(targets.Select(s=>s.sharedMesh).SequenceEqual(originals),"Original meshes not restored");
  var result=new{status=lod==0?"TRANSIENT_V11D_NINE_MESH_CANDIDATE_PIXELS_REVIEW_PENDING":"INSTALLED_V7B_LOD_COMPARATOR_NOT_V11D",candidateInstalled=false,originalMeshesRestored=true,materialsLightingRigAnd20OtherModulesUnchanged=true,view,lod,pose,capture};File.WriteAllText(Path.ChangeExtension(output,"preview.json"),JsonConvert.SerializeObject(result,Formatting.Indented));return result;
 }
}
