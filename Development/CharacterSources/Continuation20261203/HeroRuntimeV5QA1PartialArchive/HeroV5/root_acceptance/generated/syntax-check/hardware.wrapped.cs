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
public static class HeroQa_hardware { public static object Run() {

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

Require(Application.isPlaying,"Hardware acceptance requires root-owned Play Mode");
var owner=new GameObject("HTVC_HARDWARE_QA");
GameObject hero=null;Material temporary=null;
try {
    hero=UnityEngine.Object.Instantiate(GameAssetRegistry.Instance.GetModel("Hero","Hero90s_Unity"),owner.transform);
    hero.name="Hero90s_Unity";hero.transform.localPosition=Vector3.zero;hero.transform.localRotation=Quaternion.identity;hero.transform.localScale=Vector3.one;
    var profile=Profile();var map=BoneMap(hero,profile);var all=hero.GetComponentsInChildren<Transform>(true);
    var skins=profile.rigidAttachments.Select(a=>all.Single(t=>t.name==a.module).GetComponentInChildren<SkinnedMeshRenderer>(true)).ToArray();
    Require(skins.Length==3&&skins.All(s=>s),"Actual hardware skins missing");
    Matrix4x4 LocalToRoot(Transform t){var m=Matrix4x4.identity;while(t!=hero.transform){Require(t,"Transform left root");m=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*m;t=t.parent;}return m;}
    var restVertices=skins.Select(s=>s.sharedMesh.vertices).ToArray();var restMatrices=skins.Select(s=>LocalToRoot(s.transform)).ToArray();
    var bind=map.ToDictionary(k=>k.Key,k=>LocalToRoot(k.Value).inverse);
    float maxNeutralBindError=0;
    foreach(var skin in skins){var baked=new Mesh();try{skin.BakeMesh(baked);var v=baked.vertices;var source=skin.sharedMesh.vertices;Require(v.Length==source.Length,"Neutral bake topology mismatch");for(int i=0;i<v.Length;i++)maxNeutralBindError=Mathf.Max(maxNeutralBindError,Vector3.Distance(v[i],source[i]));}finally{UnityEngine.Object.DestroyImmediate(baked);}}
    Require(maxNeutralBindError<.00002f,"Bind-local mesh would double-offset rigid renderer");
    var lod=hero.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.01f,skins.Cast<Renderer>().ToArray())});
    var socket=all.Single(t=>t.name=="Socket_Weapon_R");
    Require(HeroWeaponPoseDriver.TryCreate(hero,socket,out var driver,out var failure),failure);
    var follower=hero.GetComponent<HeroRigidAttachments>();Require(follower&&follower.AttachmentCount==3,"Follower initialization failed");
    float maxShape=0,maxFollow=0;
    foreach(var pitch in new[]{-45f,-30f,0f,30f,45f,0f}) {
        owner.transform.position=new Vector3(1000,0,1000);owner.transform.rotation=Quaternion.Euler(0,73,0);owner.transform.localScale=Vector3.one*1.37f;
        Require(driver.Apply(true,pitch,1),"Pose apply failed");
        for(int j=0;j<skins.Length;j++) {
            var skin=skins[j];Require(!skin.enabled&&skin.GetComponent<MeshRenderer>().enabled,"Double or absent hardware renderer");
            var actual=LocalToRoot(skin.transform);var vertices=restVertices[j];
            for(int i=1;i<vertices.Length;i++)maxShape=Mathf.Max(maxShape,Mathf.Abs(Vector3.Distance(actual.MultiplyPoint3x4(vertices[i]),actual.MultiplyPoint3x4(vertices[0]))-Vector3.Distance(restMatrices[j].MultiplyPoint3x4(vertices[i]),restMatrices[j].MultiplyPoint3x4(vertices[0]))));
            var a=profile.rigidAttachments[j];var p=new Vector3[3];
            for(int k=0;k<3;k++)foreach(var influence in a.vertices[k].influences)p[k]+=(LocalToRoot(map[influence.bone])*bind[influence.bone]).MultiplyPoint3x4(a.vertices[k].position)*influence.weight;
            Require(HeroRigidAttachments.TryFrame(p[0],p[1],p[2],a.barycentric,out var frame),"Degenerate posed hardware triangle");
            Require(HeroRigidAttachments.TryFrame(a.vertices[0].position,a.vertices[1].position,a.vertices[2].position,a.barycentric,out var restFrame),"Degenerate rest hardware triangle");
            var expected=frame*restFrame.inverse*restMatrices[j];
            foreach(var k in new[]{0,vertices.Length/2,vertices.Length-1})maxFollow=Mathf.Max(maxFollow,Vector3.Distance(actual.MultiplyPoint3x4(vertices[k]),expected.MultiplyPoint3x4(vertices[k])));
        }
    }
    Require(maxShape<.00005f&&maxFollow<.00005f,"Rigid shape/support tolerance exceeded");
    for(int palette=0;palette<8;palette++){new GameAppearance{OutfitIndex=palette,SkinIndex=palette}.ApplyMaterialsToCharacter(hero);follower.RefreshNow();foreach(var skin in skins)Require(skin.sharedMaterials.SequenceEqual(skin.GetComponent<MeshRenderer>().sharedMaterials),"Palette replacement not synchronized");}
    temporary=new Material(skins[0].sharedMaterial);skins[0].sharedMaterials=new[]{temporary};follower.RefreshNow();Require(skins[0].GetComponent<MeshRenderer>().sharedMaterial==temporary,"Explicit shared-material swap not synchronized");
    Require(lod.GetLODs()[0].renderers.All(r=>r is MeshRenderer),"LOD kept original skin");
    driver.Release();Require(!driver.IsActive,"Release state leak");
    follower.enabled=false;
    Require(skins.All(s=>s.enabled&&!s.GetComponent<MeshRenderer>().enabled),"OnDisable visibility rollback failed");
    Require(lod.GetLODs()[0].renderers.All(r=>r is SkinnedMeshRenderer),"OnDisable LOD rollback failed");
    for(int j=0;j<skins.Length;j++)Require((LocalToRoot(skins[j].transform).GetColumn(3)-restMatrices[j].GetColumn(3)).sqrMagnitude<1e-10f,"OnDisable rest transform not restored");
    follower.enabled=true;Require(skins.All(s=>!s.enabled&&s.GetComponent<MeshRenderer>().enabled),"OnEnable visibility failed");
    var replacements=skins.Select(s=>s.GetComponent<MeshRenderer>()).ToArray();
    UnityEngine.Object.DestroyImmediate(follower);
    Require(skins.All(s=>s.enabled)&&replacements.All(r=>!r||!r.enabled),"OnDestroy permits a double-render frame");
    Require(lod.GetLODs()[0].renderers.All(r=>r is SkinnedMeshRenderer),"OnDestroy LOD rollback failed");
    Save("hardware",new{status="MACHINE_PASS_ENGINE_BIND_RIGID_LIFECYCLE",maxNeutralBindError,maxShape,maxFollow,supportVertices=9,wholeMeshBakePerFrame=false,palettes=8,lodRoundtrip=true,disableEnableDestroy=true,meshBakeScope="one-time neutral acceptance only"});
} catch(Exception e){Save("hardware",new{status="FAIL",error=e.ToString()});throw;}
finally{if(owner)UnityEngine.Object.DestroyImmediate(owner);if(temporary)UnityEngine.Object.DestroyImmediate(temporary);}
return output;
}}
