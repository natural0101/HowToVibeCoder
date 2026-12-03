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
public static class HeroQa_runtime { public static object Run() {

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

Require(Application.isPlaying&&!EditorApplication.isPaused,"Runtime acceptance requires ticking root-owned Play Mode");
const string cleanupKey="HTVC_HERO_RUNTIME_QA_CLEANUP";
Require(AppDomain.CurrentDomain.GetData(cleanupKey)==null,"Previous runtime probe still owns cleanup");
Require(GameObject.Find("HTVC_HERO_RUNTIME_QA")==null,"Previous runtime probe object exists");
var owner=new GameObject("HTVC_HERO_RUNTIME_QA");
var origin=new Vector3(1000,0,1000);
owner.transform.position=origin;
var avatarGo=new GameObject("ReviewedRemotePartner");avatarGo.transform.SetParent(owner.transform,false);
var avatar=avatarGo.AddComponent<RemotePartnerAvatar>();
var errors=new List<string>();
var phase="initial"; int completed=0; int firstFrame=Time.frameCount; int phaseFrame=firstFrame;
double deadline=EditorApplication.timeSinceStartup+75;
bool finished=false; EditorApplication.CallbackFunction tick=null;
Application.LogCallback log=(message,trace,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors.Add(message);};
Action cleanup=null;
cleanup=()=>{
    if(finished)return; finished=true;
    if(tick!=null)EditorApplication.update-=tick; Application.logMessageReceived-=log;
    if(owner)UnityEngine.Object.DestroyImmediate(owner);
    AppDomain.CurrentDomain.SetData(cleanupKey,null);
};
AppDomain.CurrentDomain.SetData(cleanupKey,cleanup);
try {
    avatar.Initialize(-20261203);
    var hero=(GameObject)Field(avatar,"_heroRoot");
    var driver=(HeroWeaponPoseDriver)Field(avatar,"_shotgunPose");
    Require(driver!=null&&driver.DrivenBoneCount==36,"Reviewed driver initialization failed; legacy fallback rejected");
    Inspect(hero,"remote-neutral",true);
    var profile=Profile();var map=BoneMap(hero,profile);
    var rigidHardware=hero.GetComponent<HeroRigidAttachments>();Require(rigidHardware&&rigidHardware.AttachmentCount==3&&rigidHardware.SupportVertexCount==9,"Missing actual rigid hardware driver");
    var cameraGo=new GameObject("ProbeCamera");cameraGo.transform.SetParent(owner.transform,false);
    var camera=cameraGo.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<30;
    camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.13f,.15f);
    camera.nearClipPlane=.05f;camera.farClipPlane=12;
    var lights=new[]{new Vector3(-2,3,2),new Vector3(2,2,1.5f),new Vector3(0,3,-2)};
    for(int i=0;i<lights.Length;i++){
        var go=new GameObject("ProbeLight"+i);go.transform.SetParent(owner.transform,false);go.transform.localPosition=lights[i];
        var light=go.AddComponent<Light>();light.type=LightType.Point;light.range=8;light.intensity=i==2?7:5;
        light.color=i==1?new Color(.82f,.9f,1):new Color(1,.93f,.84f);light.cullingMask=1<<30;light.shadows=LightShadows.None;
    }
    void SetLayers(){foreach(var t in avatar.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;foreach(var skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;}
    void Packet(WeaponType weapon,float pitch=0,float yaw=0){
        avatar.ApplyNetworkState(new CoopPacketDto{weapon=(int)weapon,appearance=new GameAppearance().Pack(),
            px=origin.x,py=origin.y,pz=origin.z,pitch=pitch,yaw=yaw,displayName="Runtime grip review"});
        SetLayers();
    }
    void AssertReset(string label,bool immediate){
        Require(!driver.IsActive,label+": driver still active");
        float max=0;
        foreach(var b in profile.bones.Where(b=>b.driven||b.name=="Chest")){
            // Legacy emotes and non-shotgun aiming intentionally own the four arm bones after the release.
            if(!immediate&&(b.name.EndsWith("UpperArm")||b.name.EndsWith("LowerArm")))continue;
            max=Mathf.Max(max,Quaternion.Angle(map[b.name].localRotation,b.restRotation));
        }
        Require(max<.15f,label+": wrist/finger/Chest reset leak="+max);
        rows.Add(new{kind="reset",label,immediate,maxDegrees=max,frame=Time.frameCount});
    }
    Vector3? firstGunInLeft=null;
    void AssertShotgun(float pitch,string label,bool capture){
        Require(driver.IsActive&&driver.DrivenBoneCount==36,"Driver inactive at "+label);
        Require(rigidHardware.UpdatedFrameCount>0,"Rigid hardware did not tick");
        foreach(var attachment in Profile().rigidAttachments){var t=hero.GetComponentsInChildren<Transform>(true).Single(x=>x.name==attachment.module);var skin=t.GetComponentInChildren<SkinnedMeshRenderer>(true);var rigid=skin.GetComponent<MeshRenderer>();Require(!skin.enabled&&rigid&&rigid.enabled,"Duplicate or missing button renderer at "+label);}
        Require((bool)Field(avatar,"_shotgunMountCalibrated"),"Shotgun is fallback stand-in");
        var weapon=(GameObject)Field(avatar,"_mountedWeapon");Require(weapon&&weapon.activeInHierarchy,"Mounted shotgun absent/hidden");
        Require(weapon.transform.parent==avatar.SocketWeaponR,"Weapon socket mismatch");
        Require(Vector3.Distance(weapon.transform.localPosition,profile.mountPosition)<1e-5f,"Weapon mount position mismatch");
        Require(Quaternion.Angle(weapon.transform.localRotation,profile.mountRotation)<.1f,"Weapon mount rotation mismatch");
        Require(Vector3.Distance(weapon.transform.localScale,Vector3.one)<1e-5f,"Weapon scale mismatch");
        float max=0;
        foreach(var b in profile.bones.Where(b=>b.driven))max=Mathf.Max(max,Quaternion.Angle(map[b.name].localRotation,b.restRotation*b.rotationDelta));
        var chest=map["Chest"];var chestRow=profile.bones.Single(b=>b.name=="Chest");
        var axis=chest.parent.InverseTransformDirection(hero.transform.TransformDirection(Vector3.right));
        float chestAngle=Quaternion.Angle(chest.localRotation,Quaternion.AngleAxis(pitch,axis)*chestRow.restRotation);
        Require(max<.25f&&chestAngle<.25f,"Pose not settled/competing writes at "+label+": "+max+"/"+chestAngle);
        var gunInLeft=map["LeftHand"].InverseTransformPoint(weapon.transform.position);
        if(firstGunInLeft.HasValue)Require(Vector3.Distance(firstGunInLeft.Value,gunInLeft)<.002f,"Support hand separates under common aim");
        else firstGunInLeft=gunInLeft;
        rows.Add(new{kind="pose",label,pitch,frame=Time.frameCount,armError=max,chestError=chestAngle,
            gunInLeft=new[]{gunInLeft.x,gunInLeft.y,gunInLeft.z},driverActive=driver.IsActive,drivenBones=driver.DrivenBoneCount});
        if(capture){
            // Follow actual avatar heading, including the transformed/yawed test state.
            var t=hero.transform;
            Capture(camera,label+"_left",t.TransformPoint(new Vector3(-2.2f,1.35f,1.5f)),t.TransformPoint(new Vector3(0,1.25f,.1f)),33,hero);
            Capture(camera,label+"_right",t.TransformPoint(new Vector3(2.2f,1.35f,1.5f)),t.TransformPoint(new Vector3(0,1.25f,.1f)),33,hero);
        }
    }
    var exits=new[]{"BareHands","CaptureNet","Belt","SolderingIron","MicroUzi","Downed","Carry","Point","Facepalm","ComeHere","Dance90s","Disable"};
    int exitIndex=0;int mode=0;
    void EnterExit(string name){
        if(name=="Downed")avatar.SetDownedState(true);
        else if(name=="Carry")avatar.SetCarriedByLocal(true);
        else if(name=="Disable")avatar.enabled=false;
        else if(Enum.TryParse<CoopEmoteKind>(name,out var emote))avatar.TriggerEmote(emote);
        else Packet((WeaponType)Enum.Parse(typeof(WeaponType),name));
        AssertReset(name,true);
    }
    void RestoreShotgun(){
        avatar.enabled=true;avatar.SetCarriedByLocal(false);avatar.SetDownedState(false);avatar.TriggerEmote(CoopEmoteKind.None);
        Packet(WeaponType.SawedOff);
    }
    Packet(WeaponType.SawedOff);
    Application.logMessageReceived+=log;
    tick=()=>{
        try{
            Require(Application.isPlaying,"Play Mode ended during runtime probe");
            Require(EditorApplication.timeSinceStartup<deadline,"Runtime probe75s deadline reached");
            Require(errors.Count==0,"Console error during runtime probe: "+string.Join(";",errors));
            if(Time.frameCount<phaseFrame+18)return;
            if(mode==0){AssertShotgun(0,"shotgun_neutral",true);Packet(WeaponType.SawedOff,45,73);mode=1;phase="aim-plus45";}
            else if(mode==1){AssertShotgun(45,"shotgun_plus45_yaw73",true);Packet(WeaponType.SawedOff,-45,-41);mode=2;phase="aim-minus45";}
            else if(mode==2){AssertShotgun(-45,"shotgun_minus45_yawminus41",true);RestoreShotgun();mode=3;phase="exit-rearm";}
            else if(mode==3){AssertShotgun(0,"rearm-"+exits[exitIndex],false);EnterExit(exits[exitIndex]);mode=4;phase="exit-"+exits[exitIndex];}
            else if(mode==4){
                AssertReset(exits[exitIndex],false);completed++;exitIndex++;
                if(exitIndex<exits.Length){RestoreShotgun();mode=3;phase="exit-rearm";}
                else {RestoreShotgun();mode=5;phase="final-rearm";}
            }
            else if(mode==5){
                AssertShotgun(0,"final-rearm",false);Inspect(hero,"remote-final",false);
                int lastFrame=Time.frameCount;cleanup();
                Save("runtime",new{status="MACHINE_PASS_PIXELS_REVIEW_PENDING",firstFrame,lastFrame,completedExitStates=completed,
                    realFrameAdvance=lastFrame-firstFrame,rows,consoleErrors=errors,cleanup=true,
                    scope="Real RemotePartnerAvatar local probe; LAN transport and standalone are separate gates"});
                return;
            }
            phaseFrame=Time.frameCount;
        }catch(Exception e){cleanup();Save("runtime",new{status="FAIL",phase,completed,error=e.ToString(),rows,consoleErrors=errors,cleanup=true});}
    };
    EditorApplication.update+=tick;
    Save("runtime-start",new{status="RUNNING",firstFrame,deadlineSeconds=75});
}catch{cleanup();throw;}
return output;
}}
