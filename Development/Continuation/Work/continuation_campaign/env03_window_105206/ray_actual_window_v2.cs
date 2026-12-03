using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json;
if(!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Floor2_HR")throw new Exception("F2 Play required");
var camera=Camera.main;var pos=camera.transform.position;var rot=camera.transform.rotation;var fov=camera.fieldOfView;var aspect=camera.aspect;
float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
var rows=new List<object>();
try{
 camera.transform.SetPositionAndRotation(new Vector3(0,1.66f,19),Quaternion.LookRotation(new Vector3(-7,-.06f,-13),Vector3.up));camera.fieldOfView=80;camera.aspect=1920f/1080f;
 foreach(var pixel in new[]{new Vector2(1815,80),new Vector2(1824,96),new Vector2(1830,100),new Vector2(1820,60)}){
  var ray=camera.ViewportPointToRay(new Vector3((pixel.x+.5f)/1920,1-(pixel.y+.5f)/1080,0));var hits=new List<Tuple<float,object>>();
  foreach(var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)){
   var r=mf.GetComponent<MeshRenderer>();if(!r || !r.enabled || !mf.sharedMesh || !r.bounds.IntersectRay(ray))continue;
   var mesh=mf.sharedMesh;var matrix=r.localToWorldMatrix;var verts=mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();
   int firstSub=r.isPartOfStaticBatch?r.subMeshStartIndex:0;
   int count=r.sharedMaterials.Length;
   if(firstSub<0 || firstSub+count>mesh.subMeshCount)throw new Exception("Unmapped renderer submesh range: "+r.name);
   for(int materialSlot=0;materialSlot<count;materialSlot++){
    int sub=firstSub+materialSlot;
    var indices=mesh.GetTriangles(sub);
    for(int i=0;i<indices.Length;i+=3){
     var a=verts[indices[i]];var b=verts[indices[i+1]];var c=verts[indices[i+2]];var e1=b-a;var e2=c-a;var h=Vector3.Cross(ray.direction,e2);float det=Vector3.Dot(e1,h);if(Mathf.Abs(det)<1e-10f)continue;
     float inv=1/det;var s=ray.origin-a;float u=inv*Vector3.Dot(s,h);if(u<0 || u>1)continue;var q=Vector3.Cross(s,e1);float v=inv*Vector3.Dot(ray.direction,q);if(v<0 || u+v>1)continue;float d=inv*Vector3.Dot(e2,q);if(d<=0)continue;
     var data=new{name=mf.name,parent=mf.transform.parent?mf.transform.parent.name:"",asset=AssetDatabase.GetAssetPath(mesh),sub,triangle=i/3,material=r.sharedMaterials[materialSlot]?r.sharedMaterials[materialSlot].name:"null",materialSlot,firstSub,staticBatch=r.isPartOfStaticBatch,frontFacing=det>0,distance=d,point=V(ray.GetPoint(d)),vertices=new[]{V(a),V(b),V(c)}};hits.Add(Tuple.Create(d,(object)data));
    }
   }
  }
  rows.Add(new{pixel=V(pixel),hits=hits.OrderBy(h=>h.Item1).Take(12).Select(h=>h.Item2).ToArray()});
 }
}finally{camera.transform.SetPositionAndRotation(pos,rot);camera.fieldOfView=fov;camera.aspect=aspect;}
string output="D:/Codex/2026-11-30/x20/work/review_repair/env03_security/actual_window_rays_v2.json";var report=new{status="ACTUAL_F2_RENDERER_SUBMESH_RAYS_V2",rows,assetWrites=false};File.WriteAllText(output,JsonConvert.SerializeObject(report,Formatting.Indented));return new{output,status="PASS"};
