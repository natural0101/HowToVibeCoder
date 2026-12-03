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
public static class HeroQa_wardrobe { public static object Run() {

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

Require(Application.isPlaying,"Wardrobe acceptance requires root-owned Play Mode");
var stage=CharacterWardrobeStage.Instance;
Require(stage && stage.HeroModelInstance && stage.WardrobeCamera,"Existing actual wardrobe stage required");
var gsm=GameStateManager.Instance; Require(gsm,"GameStateManager missing");
var previousScreen=gsm.CurrentScreen;
var originalAppearance=GameAppearance.Current.Clone();
var originalTurn=stage.TurntableRoot.localRotation;
const string cleanupKey="HTVC_V5_WARDROBE_CLEANUP";
Require(AppDomain.CurrentDomain.GetData(cleanupKey)==null,"Prior wardrobe probe owns cleanup");
bool finished=false,scheduled=false;EditorApplication.CallbackFunction tick=null;
Action cleanup=()=>{if(finished)return;finished=true;if(tick!=null)EditorApplication.update-=tick;stage.RefreshHeroAppearance(originalAppearance);stage.TurntableRoot.localRotation=originalTurn;gsm.SetScreen(previousScreen);AppDomain.CurrentDomain.SetData(cleanupKey,null);};
AppDomain.CurrentDomain.SetData(cleanupKey,cleanup);
try {
    gsm.SetScreen(GameScreen.Wardrobe);
    // Destroy() completes after this eval returns; hide outgoing cosmetics now
    // so synchronous neutral captures cannot include a pending-destroy hat.
    var outgoingHat=(GameObject)Field(stage,"_activeHatInstance");
    var outgoingEye=(GameObject)Field(stage,"_activeEyewearInstance");
    if(outgoingHat)outgoingHat.SetActive(false);
    if(outgoingEye)outgoingEye.SetActive(false);
    stage.RefreshHeroAppearance(new GameAppearance());
    stage.TurntableRoot.localRotation=Quaternion.identity;
    Inspect(stage.HeroModelInstance,"wardrobe",true);
    // The automatic Start refresh must pass above before this explicit refresh
    // can prove that the scoped repair preserves the stage and live cosmetics.
    var cameraBefore=EditorJsonUtility.ToJson(stage.WardrobeCamera);
    var turntableBefore=EditorJsonUtility.ToJson(stage.TurntableRoot);
    var architecture=stage.transform.Find("TailorSalonArchitecture");
    int architectureId=architecture.GetInstanceID();
    stage.RefreshHeroAppearance(new GameAppearance{OutfitIndex=3,SkinIndex=4,HatIndex=3,EyeIndex=4});
    var hatBefore=(GameObject)Field(stage,"_activeHatInstance");
    var eyeBefore=(GameObject)Field(stage,"_activeEyewearInstance");
    Require(hatBefore&&eyeBefore,"Cosmetic refresh fixture missing");
    var hatPosition=hatBefore.transform.localPosition;var hatRotation=hatBefore.transform.localRotation;var hatScale=hatBefore.transform.localScale;
    var eyePosition=eyeBefore.transform.localPosition;var eyeRotation=eyeBefore.transform.localRotation;var eyeScale=eyeBefore.transform.localScale;
    var oldHero=stage.HeroModelInstance;
    Require(stage.RefreshCanonicalHeroFromRegistry(),"Scoped canonical refresh failed");
    Require(stage.HeroModelInstance!=oldHero&&!oldHero.activeSelf,"Old baked hero still visible");
    Require(EditorJsonUtility.ToJson(stage.WardrobeCamera)==cameraBefore,"Refresh changed camera");
    // The child IDs intentionally change; turntable pose and identity must not.
    Require(stage.transform.Find("TailorSalonArchitecture").GetInstanceID()==architectureId,"Refresh rebuilt architecture");
    Require(stage.TurntableRoot.localRotation==Quaternion.identity,"Refresh changed turntable pose");
    Require((GameObject)Field(stage,"_activeHatInstance")==hatBefore&&hatBefore.transform.parent==stage.SocketHat,"Hat instance/socket lost");
    Require((GameObject)Field(stage,"_activeEyewearInstance")==eyeBefore&&eyeBefore.transform.parent==stage.SocketEyewear,"Eyewear instance/socket lost");
    Require(hatBefore.transform.localPosition==hatPosition&&hatBefore.transform.localRotation==hatRotation&&hatBefore.transform.localScale==hatScale,"Hat calibration changed");
    Require(eyeBefore.transform.localPosition==eyePosition&&eyeBefore.transform.localRotation==eyeRotation&&eyeBefore.transform.localScale==eyeScale,"Eyewear calibration changed");
    Require(((GameAppearance)Field(stage,"_displayedAppearance")).Pack()==new GameAppearance{OutfitIndex=3,SkinIndex=4,HatIndex=3,EyeIndex=4}.Pack(),"Preview appearance lost");
    rows.Add(new{kind="scoped-refresh",cameraPreserved=true,architecturePreserved=true,cosmeticInstancesPreserved=true});
    hatBefore.SetActive(false);eyeBefore.SetActive(false);
    stage.RefreshHeroAppearance(new GameAppearance());
    Inspect(stage.HeroModelInstance,"wardrobe-after-scoped-refresh",true);
    var origin=stage.HeroModelInstance.transform.position;
    var reviewedHero=stage.HeroModelInstance;int reviewedHeroId=reviewedHero.GetInstanceID();var profile=Profile();
    // Hats/eyewear are intentionally Destroy()-replaced by appearance refresh.
    // Never cache their Renderer references across yielded frames. The canonical
    //33 skinned modules must retain identity; inspect them freshly each phase.
    SkinnedMeshRenderer[] CanonicalRenderers(){
        Require(stage.HeroModelInstance&&stage.HeroModelInstance.GetInstanceID()==reviewedHeroId,"Unexpected canonical hero replacement between palette frames");
        Require(architecture&&stage.transform.Find("TailorSalonArchitecture")==architecture&&architecture.GetInstanceID()==architectureId,"Architecture replaced/destroyed across palette frames");
        var all=reviewedHero.GetComponentsInChildren<Transform>(true);
        var result=profile.modules.Select(name=>{var module=all.Single(t=>t.name==name);var skins=module.GetComponentsInChildren<SkinnedMeshRenderer>(true);Require(skins.Length==1,"Canonical module renderer missing/duplicated: "+name);Require(skins[0]&&skins[0].sharedMesh,"Destroyed canonical module: "+name);return skins[0];}).ToArray();
        Require(result.Length==33&&result.Distinct().Count()==33&&result.Sum(r=>r.sharedMesh.subMeshCount)==39,"Canonical palette renderer contract failed");return result;
    }
    var baselineRendererIds=CanonicalRenderers().Select(r=>r.GetInstanceID()).ToArray();
    void CheckPalette(int outfit) {
        var appearance=new GameAppearance{OutfitIndex=outfit,SkinIndex=outfit%GameAppearance.SkinCount,EyeIndex=outfit%4};
        // Applied on an earlier real frame; read back only here.
        var renderers=CanonicalRenderers();Require(renderers.Select(r=>r.GetInstanceID()).SequenceEqual(baselineRendererIds),"Canonical renderer identity changed across appearance refresh");
        Inspect(reviewedHero,"palette-"+outfit,true);
        var currentEye=(GameObject)Field(stage,"_activeEyewearInstance");var currentHat=(GameObject)Field(stage,"_activeHatInstance");
        Require(string.IsNullOrEmpty(appearance.EyewearAsset)?!currentEye:currentEye&&currentEye.transform.parent==stage.SocketEyewear,"Live eyewear does not match applied appearance");
        Require(string.IsNullOrEmpty(appearance.HatAsset)?!currentHat:currentHat&&currentHat.transform.parent==stage.SocketHat,"Live hat does not match applied appearance");
        rows.Add(new{kind="canonical-palette-lifecycle",outfit,canonicalRendererCount=renderers.Length,canonicalIdsPreserved=true,architecturePreserved=true,heroId=reviewedHeroId,liveEye=currentEye?currentEye.name:null,liveHat=currentHat?currentHat.name:null});
        var observed=new List<object>(); var kinds=new HashSet<string>();
        foreach(var renderer in renderers)for(int slot=0;slot<renderer.sharedMaterials.Length;slot++) {
            var material=renderer.sharedMaterials[slot]; if(!material)continue;
            string name=material.name.Replace(" (Instance)","");
            string n=name.ToLowerInvariant();
            string canonicalName=System.Text.RegularExpressions.Regex.Replace(n,@"\.\d+$","");
            Color expected;string kind;
            if(n=="mat_hero_shirt"){expected=new Color(.95f,.94f,.91f,1);kind="shirt";}
            else if(n.Contains("shirt")||n.Contains("collar")||n.Contains("cuff")||n.Contains("pocket")||n.Contains("tie")||n.Contains("button")||n.Contains("gold")||n.Contains("trouser")||n.Contains("shoe")||n.Contains("hair")||n.Contains("sclera")||n.Contains("pupil"))continue;
            else if(n.Contains("skin")||n.Contains("face")||n.Contains("head_skin")||n.Contains("hand")){expected=appearance.SkinColor;kind="skin";}
            else if(n.Contains("lapel")){expected=appearance.LapelColor;kind="lapel";}
            else if(n.Contains("blazer")||n.Contains("crimson")||n.Contains("jacket")||n.Contains("sleeve")||n.Contains("suit_coat")){expected=appearance.OutfitColor;kind="blazer";}
            else if(n.Contains("iris")||n.Contains("eye_color")){
                Color iris=appearance.EyeIrisColor;
                expected=new Color(Mathf.Clamp01(iris.r*1.25f),Mathf.Clamp01(iris.g*1.25f),Mathf.Clamp01(iris.b*1.25f),1);kind="iris";
            }else continue;
            var block=new MaterialPropertyBlock(); renderer.GetPropertyBlock(block,slot);
            int checkedProperties=0;
            foreach(var prop in new[]{"_BaseColor","_Color","baseColorFactor","diffuseFactor"})if(material.HasProperty(prop)) {
                bool linear=prop=="baseColorFactor"||prop=="diffuseFactor";
                Color actual=linear?(Color)block.GetVector(Shader.PropertyToID(prop)):block.GetColor(Shader.PropertyToID(prop));
                Color target=linear?expected.linear:expected;
                Require(((Vector4)(actual-target)).sqrMagnitude<0.000001f,"Palette mismatch "+name+"/"+prop);
                checkedProperties++;
            }
            Require(checkedProperties>0,"No checked tint property: "+name); kinds.Add(kind);
            observed.Add(new{renderer=renderer.name,slot,material=name,canonicalName,kind,checkedProperties});
        }
        Require(kinds.Contains("blazer")&&kinds.Contains("lapel")&&kinds.Contains("shirt")&&kinds.Contains("skin")&&kinds.Contains("iris"),"Required palette material absent: "+string.Join(",",kinds));
        Capture(stage.WardrobeCamera,"wardrobe_palette_"+outfit,origin+new Vector3(-.9f,1.18f,3.5f),origin+new Vector3(0,1.05f,0),34,stage.HeroModelInstance);
        rows.Add(new{kind="palette",outfit,slots=observed});
    }
    foreach(var skin in stage.HeroModelInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
    int step=0,firstFrame=Time.frameCount,phaseFrame=firstFrame;double deadline=EditorApplication.timeSinceStartup+65;
    tick=()=>{try{
        Require(Application.isPlaying,"Play Mode ended during wardrobe review");Require(EditorApplication.timeSinceStartup<deadline,"Wardrobe65s deadline reached");if(Time.frameCount<phaseFrame+6)return;
        if(step==0){Capture(stage.WardrobeCamera,"wardrobe_neutral_full",origin+new Vector3(0,1.05f,3.8f),origin+new Vector3(0,1.0f,0),34,stage.HeroModelInstance);Capture(stage.WardrobeCamera,"wardrobe_neutral_front",origin+new Vector3(0,1.43f,2.1f),origin+new Vector3(0,1.35f,0),34,stage.HeroModelInstance);}
        else CheckPalette(step-1);
        step++;if(step>GameAppearance.OutfitCount){int lastFrame=Time.frameCount;cleanup();Save("wardrobe",new{status="MACHINE_PASS_PIXELS_REVIEW_PENDING",firstFrame,lastFrame,realFrameAdvance=lastFrame-firstFrame,rows,cleanup=true});return;}
        int outfit=step-1;stage.RefreshHeroAppearance(new GameAppearance{OutfitIndex=outfit,SkinIndex=outfit%GameAppearance.SkinCount,EyeIndex=outfit%4});phaseFrame=Time.frameCount;
    }catch(Exception e){cleanup();Save("wardrobe",new{status="FAIL",step,error=e.ToString(),rows,cleanup=true});}};
    EditorApplication.update+=tick;scheduled=true;Save("wardrobe-start",new{status="RUNNING",firstFrame,deadlineSeconds=65,settleFrames=6});
} finally {if(!scheduled)cleanup();}
return output;
}}
