using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.Coop;
public static class HeroQa_headmesh { public static object Run() {

if (Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1") throw new Exception("Root bounded Editor required.");
const string RunId = "syntax-check";
var output = Path.Combine(Path.GetTempPath(), "teamon-codex-artifacts", "hero-runtime-v1", RunId);
Directory.CreateDirectory(output);
var rows = new List<object>();
void Require(bool ok, string error) { if (!ok) throw new Exception(error); }
void Save(string phase, object data) { File.WriteAllText(Path.Combine(output, phase + ".json"), JsonConvert.SerializeObject(data, Formatting.Indented)); }
object Field(object owner, string name) { return owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner); }
HeroWeaponPoseDriver.Profile Profile() { return JsonUtility.FromJson<HeroWeaponPoseDriver.Profile>(GameAssetRegistry.Instance.GetConfigText(HeroWeaponPoseDriver.ConfigKey)); }
Dictionary<string, Transform> BoneMap(GameObject hero, HeroWeaponPoseDriver.Profile profile) {
    var all = hero.GetComponentsInChildren<Transform>(true);
    Require(profile.bones.Length == 49 && profile.modules.Length == 33, "Profile contract mismatch");
    foreach (var b in profile.bones) Require(all.Count(t => t.name == b.name) == 1, "Missing/duplicate bone " + b.name);
    return profile.bones.ToDictionary(b => b.name, b => all.Single(t => t.name == b.name));
}
void Inspect(GameObject hero, string label, bool neutral) {
    var profile = Profile(); var map = BoneMap(hero, profile);
    var all = hero.GetComponentsInChildren<Transform>(true);
    foreach (var name in profile.modules) Require(all.Count(t => t.name == name) == 1, "Missing/duplicate module " + name);
    var modules = profile.modules.Select(name => all.Single(t => t.name == name)).ToArray();
    var skins = modules.SelectMany(t => t.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Distinct().ToArray();
    int primitives = skins.Sum(s => s.sharedMesh.subMeshCount);
    Require(primitives == 39, "Imported submesh contract: expected39, got" + primitives);
    Require(skins.All(s => s.bones.All(b => b != null && map.Values.Contains(b))), "Foreign/null skin bone");
    Require(!all.Any(t => t.name.StartsWith("SOURCE_") || t.name.StartsWith("REF_")), "Reference source present");
    var animators = hero.GetComponentsInChildren<Animator>(true);
    var animations = hero.GetComponentsInChildren<Animation>(true);
    Require(!animators.Any(a => a.isActiveAndEnabled && a.runtimeAnimatorController != null), "Competing Animator");
    Require(!animations.Any(a => a.isActiveAndEnabled && a.GetClipCount() > 0), "Competing legacy Animation");
    float maxAngle = 0, maxPosition = 0;
    foreach (var b in profile.bones) {
        maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(map[b.name].localRotation, b.restRotation));
        maxPosition = Mathf.Max(maxPosition, Vector3.Distance(map[b.name].localPosition, b.restPosition));
        Require((map[b.name].localScale - Vector3.one).sqrMagnitude < 1e-8f, "Bone scale changed " + b.name);
    }
    Require(maxPosition < 0.0001f, "Bone position changed");
    if (neutral) Require(maxAngle < 0.15f, "Neutral hero has pose leak");
    rows.Add(new {kind="hierarchy", label, bones=map.Count, modules=modules.Length, renderers=skins.Length, primitives,
        usedBones=skins.SelectMany(s=>s.bones).Distinct().Count(), maxAngle, maxPosition,
        animators=animators.Length, legacyAnimations=animations.Length});
}
void Capture(Camera camera, string name, Vector3 position, Vector3 targetPoint, float fov, GameObject maskHero=null) {
    var pos=camera.transform.position; var rot=camera.transform.rotation; var oldFov=camera.fieldOfView;
    var aspect=camera.aspect; var rect=camera.rect; var oldTarget=camera.targetTexture; var oldActive=RenderTexture.active;
    var rt=new RenderTexture(1600,1200,24,RenderTextureFormat.ARGB32);
    var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false);
    try {
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(targetPoint-position));
        camera.fieldOfView=fov; camera.rect=new Rect(0,0,1,1); camera.aspect=4f/3f; camera.targetTexture=rt;
        // Warm the actual posed renderer before recording the color/mask pair.
        camera.Render();camera.Render(); RenderTexture.active=rt; tex.ReadPixels(new Rect(0,0,1600,1200),0,0); tex.Apply();
        File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());
        rows.Add(new {kind="capture", name, frame=Time.frameCount, width=1600, height=1200,renderWarmupBeforeColor=true});
        if(maskHero){
            var head=maskHero.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="MODULE_Head").GetComponentInChildren<SkinnedMeshRenderer>(true);
            var materials=head.sharedMaterials;int neck=Enumerable.Range(0,materials.Length).Single(i=>materials[i].name.ToLowerInvariant().Contains("skin_neck"));
            var global=new MaterialPropertyBlock();head.GetPropertyBlock(global);var blocks=new MaterialPropertyBlock[materials.Length];for(int i=0;i<blocks.Length;i++){blocks[i]=new MaterialPropertyBlock();head.GetPropertyBlock(blocks[i],i);}
            var shader=Shader.Find("Universal Render Pipeline/Unlit");Require(shader,"Mask shader missing");var green=new Material(shader);var red=new Material(shader);green.SetColor("_BaseColor",Color.green);red.SetColor("_BaseColor",Color.red);
            int oldLayer=head.gameObject.layer,oldMask=camera.cullingMask;var clear=camera.clearFlags;var background=camera.backgroundColor;bool hdr=camera.allowHDR;
            var urp=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();bool post=urp&&urp.renderPostProcessing;
            try{
                head.gameObject.layer=31;camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.allowHDR=false;if(urp)urp.renderPostProcessing=false;
                head.sharedMaterials=Enumerable.Range(0,materials.Length).Select(i=>i==neck?green:red).ToArray();head.SetPropertyBlock(null);for(int i=0;i<blocks.Length;i++)head.SetPropertyBlock(null,i);
                camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name+"_skin_mask.png"),tex.EncodeToPNG());
                var pixels=tex.GetPixels32();int count=0,minX=1600,minY=1200,maxX=-1,maxY=-1;
                for(int y=0;y<1200;y++)for(int x=0;x<1600;x++){var c=pixels[y*1600+x];if(c.g>100&&c.g>c.r*2&&c.g>c.b*2){count++;minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);}}
                bool contained=count>50&&minX>32&&maxX<1568&&minY>24&&maxY<1176;
                rows.Add(new{kind="actual-rendered-neck-mask",name,count,contained,boundsPixels=new[]{minX,minY,maxX,maxY},frame=Time.frameCount});Require(contained,"Actual rendered neck clipped or absent: "+name);
            }finally{head.gameObject.layer=oldLayer;camera.cullingMask=oldMask;camera.clearFlags=clear;camera.backgroundColor=background;camera.allowHDR=hdr;if(urp)urp.renderPostProcessing=post;head.sharedMaterials=materials;head.SetPropertyBlock(global);for(int i=0;i<blocks.Length;i++)head.SetPropertyBlock(blocks[i],i);UnityEngine.Object.DestroyImmediate(green);UnityEngine.Object.DestroyImmediate(red);}
        }
    } finally {
        camera.targetTexture=oldTarget; RenderTexture.active=oldActive; camera.transform.SetPositionAndRotation(pos,rot);
        camera.fieldOfView=oldFov; camera.aspect=aspect; camera.rect=rect;
        UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
    }
}

// Read-only actual imported/runtime mesh dump for independent export comparison.
var stage=CharacterWardrobeStage.Instance;var hero=stage&&stage.HeroModelInstance?stage.HeroModelInstance:GameAssetRegistry.Instance.GetModel("Hero","Hero90s_Unity");
Require(hero,"No actual canonical hero available");var head=hero.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="MODULE_Head").GetComponentInChildren<SkinnedMeshRenderer>(true);Require(head&&head.sharedMesh,"Actual head mesh missing");var mesh=head.sharedMesh;
Save("headmesh",new{status="READ_ONLY_IMPORTED_MESH_DUMP",source=stage&&stage.HeroModelInstance?"actual-wardrobe-instance":"registry-imported-prefab",modelSha=Profile().modelSha256,vertexCount=mesh.vertexCount,
positions=mesh.vertices.Select(v=>new[]{v.x,v.y,v.z}).ToArray(),normals=mesh.normals.Select(v=>new[]{v.x,v.y,v.z}).ToArray(),uv=mesh.uv.Select(v=>new[]{v.x,v.y}).ToArray(),
submeshes=Enumerable.Range(0,mesh.subMeshCount).Select(i=>new{slot=i,material=head.sharedMaterials[i].name,triangles=mesh.GetTriangles(i)}).ToArray(),assetsWritten=false});
return output;
}}
