// ROOT ONLY export of actual V9 posed/rest meshes for CPU intersections; no renderer or Assets edits.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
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
