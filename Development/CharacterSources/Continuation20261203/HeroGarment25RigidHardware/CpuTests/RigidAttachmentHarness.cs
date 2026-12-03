using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using UnityEngine;
using HowToVibeCoder.Player;
static class RigidAttachmentHarness
{
 sealed class MeshRow {public string module;public Vector3[] vertices;}
 static string json;static HeroWeaponPoseDriver.Profile profile;static MeshRow[] meshes;static int checks;
 static void Check(bool yes,string message){checks++;if(!yes)throw new Exception(message);}
 static float Distance(Vector3 a,Vector3 b)=>(a-b).magnitude;
 static void Invoke(object o,string method)=>o.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,null);
 static (GameObject,Dictionary<string,Transform>) Rig()
 {
  var root=new GameObject("Hero90s_Unity");var map=new Dictionary<string,Transform>{{"Armature",root.transform}};
  foreach(var b in profile.bones){var g=new GameObject(b.name);g.transform.SetParent(map[b.parent],false);g.transform.localPosition=b.restPosition;g.transform.localRotation=b.restRotation;map.Add(b.name,g.transform);}
  foreach(var name in profile.modules){var g=new GameObject(name);g.transform.SetParent(root.transform,false);map.Add(name,g.transform);}
  var socket=new GameObject("Socket_Weapon_R");socket.transform.SetParent(map["RightHand"],false);map.Add(socket.name,socket.transform);
  foreach(var row in meshes){var skin=map[row.module].gameObject.AddComponent<SkinnedMeshRenderer>();skin.bones=profile.bones.Select(b=>map[b.name]).ToArray();skin.sharedMesh=new Mesh{bindposes=new Matrix4x4[49],vertices=row.vertices};skin.sharedMaterials=new[]{new Material()};}
  var group=root.AddComponent<LODGroup>();group.SetLODs(new[]{new LOD{renderers=meshes.Select(m=>(Renderer)map[m.module].GetComponent<SkinnedMeshRenderer>()).ToArray()}});
  return(root,map);
 }
 static void Guard(Action<JsonNode> edit,string label)
 {
  var node=JsonNode.Parse(json);edit(node);var(root,map)=Rig();
  Check(!HeroWeaponPoseDriver.TryCreate(root,map["Socket_Weapon_R"],node.ToJsonString(),out _,out _),"Guard failed: "+label);
  Check(root.GetComponent<HeroRigidAttachments>()==null,"Guard mutated component: "+label);
  foreach(var row in meshes){Check(map[row.module].GetComponent<SkinnedMeshRenderer>().enabled,"Guard hid original: "+label);Check(map[row.module].GetComponent<MeshRenderer>()==null,"Guard added renderer: "+label);}
 }
 static int Main(string[] args)
 {
  json=File.ReadAllText(args[0]);profile=JsonUtility.FromJson<HeroWeaponPoseDriver.Profile>(json);meshes=JsonSerializer.Deserialize<MeshRow[]>(File.ReadAllText(args[1]),new JsonSerializerOptions{IncludeFields=true});
  Guard(n=>n["rigidAttachments"]=null,"missing attachment contract");
  Guard(n=>n["rigidAttachments"][1]["module"]="MODULE_Button_7","duplicate hardware");
  Guard(n=>n["rigidAttachments"][0]["vertices"][0]["influences"][0]["weight"]=.001,"unnormalized weights");
  Guard(n=>n["rigidAttachments"][0]["vertices"][0]["influences"][0]["bone"]="MODULE_Lapel_L","foreign support transform");
  Guard(n=>n["rigidAttachments"][0]["vertices"][1]["position"]=JsonNode.Parse(n["rigidAttachments"][0]["vertices"][0]["position"].ToJsonString()),"degenerate triangle");
  var(root,map)=Rig();var bind=profile.bones.ToDictionary(b=>b.name,b=>map[b.name].worldToLocalMatrix);
  Check(HeroWeaponPoseDriver.TryCreate(root,map["Socket_Weapon_R"],json,out var driver,out var error),error);
  var attachment=root.GetComponent<HeroRigidAttachments>();Check(attachment.AttachmentCount==3&&attachment.SupportVertexCount==9,"Wrong workload");
  foreach(var row in meshes)
  {
   var target=map[row.module];Check(!target.GetComponent<SkinnedMeshRenderer>().enabled&&target.GetComponent<MeshRenderer>().enabled,"Original/rigid duplicate");
   Check(target.GetComponent<MeshFilter>().sharedMesh==target.GetComponent<SkinnedMeshRenderer>().sharedMesh,"Cloned or changed neutral mesh");
   Check(Distance(target.localPosition,Vector3.zero)<1e-5&&Distance(target.localScale,Vector3.one)<1e-4&&Quaternion.Angle(target.localRotation,Quaternion.identity)<.1f,"Neutral mesh double offset position="+Distance(target.localPosition,Vector3.zero)+" scale="+Distance(target.localScale,Vector3.one)+" angle="+Quaternion.Angle(target.localRotation,Quaternion.identity));
  }
  Check(root.GetComponent<LODGroup>().GetLODs()[0].renderers.All(r=>r is MeshRenderer),"LOD kept original skin");
  var restFrames=new Dictionary<string,Matrix4x4>();
  foreach(var a in profile.rigidAttachments){Check(HeroRigidAttachments.TryFrame(a.vertices[0].position,a.vertices[1].position,a.vertices[2].position,a.barycentric,out var f),"Rest frame");restFrames[a.module]=f;}
  float maxShape=0,maxFollow=0;
  foreach(var pitch in new[]{-45f,-30f,0f,30f,45f,0f})
  {
   root.transform.localPosition=new Vector3(17,2,-9);root.transform.localRotation=Quaternion.AngleAxis(73,new Vector3(0,1,0));root.transform.localScale=new Vector3(1.37f,1.37f,1.37f);
   Check(driver.Apply(true,pitch,1),"Driver lost grip ownership");
   foreach(var row in meshes)
   {
    var target=map[row.module];var actual=root.transform.worldToLocalMatrix*target.localToWorldMatrix;var points=row.vertices.Select(v=>actual.MultiplyPoint3x4(v)).ToArray();
    for(int i=1;i<points.Length;i++)maxShape=Math.Max(maxShape,Math.Abs(Distance(points[i],points[0])-Distance(row.vertices[i],row.vertices[0])));
    var a=profile.rigidAttachments.Single(a=>a.module==row.module);var support=new Vector3[3];
    for(int i=0;i<3;i++)foreach(var influence in a.vertices[i].influences)
      support[i]+=root.transform.InverseTransformPoint(map[influence.bone].TransformPoint(bind[influence.bone].MultiplyPoint3x4(a.vertices[i].position)))*influence.weight;
    Check(HeroRigidAttachments.TryFrame(support[0],support[1],support[2],a.barycentric,out var frame),"Posed frame");
    var delta=frame*restFrames[a.module].inverse;
    foreach(var i in new[]{0,row.vertices.Length/2,row.vertices.Length-1})maxFollow=Math.Max(maxFollow,Distance(points[i],delta.MultiplyPoint3x4(row.vertices[i])));
   }
  }
  Check(maxShape<.00005,"Rigid shape stretched: "+maxShape);Check(maxFollow<.00005,"Attachment left cloth frame: "+maxFollow);
  driver.Apply(true,45,1);
  var localAtOrigin=meshes.ToDictionary(m=>m.module,m=>map[m.module].localPosition);
  foreach(float origin in new[]{1000f,50000f}) {
   root.transform.localPosition=new Vector3(origin,-origin/3,origin/2);root.transform.localRotation=Quaternion.AngleAxis(-41,new Vector3(0,1,0));
   attachment.RefreshNow();foreach(var row in meshes)Check(Distance(map[row.module].localPosition,localAtOrigin[row.module])<1e-7,"World-origin precision leaked into support frame");
  }
  var first=map["MODULE_Button_7"];var replacement=new Material();first.GetComponent<SkinnedMeshRenderer>().sharedMaterials=new[]{replacement};attachment.RefreshNow();Check(first.GetComponent<MeshRenderer>().sharedMaterials[0]==replacement,"Recolor did not follow original skin");
  driver.Release();Check(!driver.IsActive,"Release ownership leak");
  foreach(var row in meshes)Check(Distance(map[row.module].localPosition,Vector3.zero)<.00005,"Release attachment transform leak");
  Invoke(attachment,"OnDisable");
  foreach(var row in meshes){var t=map[row.module];Check(t.GetComponent<SkinnedMeshRenderer>().enabled&&!t.GetComponent<MeshRenderer>().enabled,"Disable renderer double/hidden");Check(Distance(t.localPosition,Vector3.zero)<1e-7,"Disable rest offset");}
  Check(root.GetComponent<LODGroup>().GetLODs()[0].renderers.All(r=>r is SkinnedMeshRenderer),"Disable LOD rollback");
  attachment.RefreshNow();Check(first.GetComponent<SkinnedMeshRenderer>().enabled,"Inactive component reactivated itself");
  Invoke(attachment,"OnEnable");Check(!first.GetComponent<SkinnedMeshRenderer>().enabled&&first.GetComponent<MeshRenderer>().enabled,"Enable renderer restore");
  var added=first.GetComponent<MeshRenderer>();Invoke(attachment,"OnDestroy");
  Check(!added.enabled&&first.GetComponent<SkinnedMeshRenderer>().enabled,"Destroy double-render frame");Check(first.GetComponent<MeshRenderer>()==null&&first.GetComponent<MeshFilter>()==null,"Destroy left replacement components");
  Check(root.GetComponent<LODGroup>().GetLODs()[0].renderers.All(r=>r is SkinnedMeshRenderer),"Destroy LOD rollback");
  Console.WriteLine($"PASS {checks} rigid checks; max shape error {maxShape}m, max support error {maxFollow}m; actual staged code with CPU Unity adapter, not engine acceptance.");return 0;
 }
}
