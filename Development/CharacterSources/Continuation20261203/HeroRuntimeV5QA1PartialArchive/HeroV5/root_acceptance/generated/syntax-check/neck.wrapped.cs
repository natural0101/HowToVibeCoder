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
public static class HeroQa_neck { public static object Run() {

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

Require(Application.isPlaying,"Transient diagnosis requires root Play Mode");
const string cleanupKey="HTVC_NECK_AB_CLEANUP";
Require(AppDomain.CurrentDomain.GetData(cleanupKey)==null,"Previous neck probe still owns cleanup");
var stage=CharacterWardrobeStage.Instance;Require(stage&&stage.HeroModelInstance&&stage.WardrobeCamera,"Actual wardrobe stage required");
var original=stage.HeroModelInstance;bool originalActive=original.activeSelf;
var clone=UnityEngine.Object.Instantiate(GameAssetRegistry.Instance.GetModel("Hero","Hero90s_Unity"),original.transform.parent);
clone.transform.localPosition=original.transform.localPosition;clone.transform.localRotation=original.transform.localRotation;clone.transform.localScale=original.transform.localScale;
var generatedMaterials=new List<Material>();Mesh generatedMesh=null;GameObject diagnosticCameraObject=null;
bool scheduled=false,finished=false;EditorApplication.CallbackFunction tick=null;
Action cleanup=()=>{if(finished)return;finished=true;if(tick!=null)EditorApplication.update-=tick;if(diagnosticCameraObject)UnityEngine.Object.DestroyImmediate(diagnosticCameraObject);if(clone)UnityEngine.Object.DestroyImmediate(clone);if(generatedMesh)UnityEngine.Object.DestroyImmediate(generatedMesh);foreach(var m in generatedMaterials)if(m)UnityEngine.Object.DestroyImmediate(m);if(original)original.SetActive(originalActive);AppDomain.CurrentDomain.SetData(cleanupKey,null);};
AppDomain.CurrentDomain.SetData(cleanupKey,cleanup);
try {
    original.SetActive(false);new GameAppearance().ApplyMaterialsToCharacter(clone);
    var profile=Profile();var map=BoneMap(clone,profile);var head=clone.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="MODULE_Head").GetComponentInChildren<SkinnedMeshRenderer>(true);
    var sourceMesh=head.sharedMesh;var baseline=head.sharedMaterials;
    head.updateWhenOffscreen=true;
    var blocks=new MaterialPropertyBlock[baseline.Length];for(int i=0;i<blocks.Length;i++){blocks[i]=new MaterialPropertyBlock();head.GetPropertyBlock(blocks[i],i);}
    var globalBlock=new MaterialPropertyBlock();head.GetPropertyBlock(globalBlock);
    var slots=Enumerable.Range(0,baseline.Length).Where(i=>baseline[i].name.ToLowerInvariant().Contains("skin")).ToArray();
    int neckSlot=slots.Single(i=>baseline[i].name.ToLowerInvariant().Contains("neck"));
    Require(slots.Length==2,"Expected face and neck skin materials");
    Require(HeroWeaponPoseDriver.TryCreate(clone,clone.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Socket_Weapon_R"),out var driver,out var failure),failure);
    var shaderLit=Shader.Find("Universal Render Pipeline/Lit");var shaderUnlit=Shader.Find("Universal Render Pipeline/Unlit");Require(shaderLit&&shaderUnlit,"URP diagnostic shaders unavailable");
    var maskNeck=new Material(shaderUnlit);maskNeck.SetColor("_BaseColor",Color.green);var maskFace=new Material(shaderUnlit);maskFace.SetColor("_BaseColor",Color.red);generatedMaterials.Add(maskNeck);generatedMaterials.Add(maskFace);
    Texture Diffuse(Material m){foreach(var p in new[]{"baseColorTexture","_BaseMap","_MainTex","diffuseTexture"})if(m.HasProperty(p)&&m.GetTexture(p))return m.GetTexture(p);return null;}
    float[] V4(Vector4 v){return new[]{v.x,v.y,v.z,v.w};}
    float[] V3(Vector3 v){return new[]{v.x,v.y,v.z};}
    foreach(var i in slots){var m=baseline[i];rows.Add(new{kind="actual-material",slot=i,name=m.name,shader=m.shader.name,keywords=m.shaderKeywords,textures=m.GetTexturePropertyNames().Select(p=>new{property=p,texture=m.GetTexture(p)?m.GetTexture(p).name:null,width=m.GetTexture(p)?m.GetTexture(p).width:0,height=m.GetTexture(p)?m.GetTexture(p).height:0}).ToArray(),colors=new[]{"_BaseColor","_Color","baseColorFactor","diffuseFactor"}.Where(m.HasProperty).Select(p=>new{property=p,material=V4(m.GetColor(p)),block=V4(blocks[i].GetVector(p))}).ToArray()});}
    void RestoreMaterials(){head.sharedMesh=sourceMesh;head.sharedMaterials=baseline;head.SetPropertyBlock(globalBlock);for(int i=0;i<blocks.Length;i++)head.SetPropertyBlock(blocks[i],i);}
    // Explicit current-pose skinning. Never uses Renderer.bounds or cached BakeMesh.
    var sourceVertices=sourceMesh.vertices;var weights=sourceMesh.boneWeights;var bindposes=sourceMesh.bindposes;var bones=head.bones;
    Require(weights.Length==sourceVertices.Length&&bones.Length==bindposes.Length,"Skin palette mismatch");
    for(int i=0;i<sourceMesh.blendShapeCount;i++)Require(Mathf.Abs(head.GetBlendShapeWeight(i))<.00001f,"Active blendshape requires explicit ROI support");
    Matrix4x4 RootMatrix(Transform bone){var m=Matrix4x4.identity;var t=bone;while(t&&t!=clone.transform){m=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*m;t=t.parent;}Require(t==clone.transform,"Foreign ROI bone");return m;}
    Vector3[] PosedRootPoints(){var palette=bones.Select((b,i)=>RootMatrix(b)*bindposes[i]).ToArray();var result=new Vector3[sourceVertices.Length];for(int i=0;i<result.Length;i++){var w=weights[i];Require(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)<.0001f,"ROI weights not normalized");var p=sourceVertices[i];result[i]=palette[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0+palette[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1+palette[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2+palette[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3;}return result;}
    driver.Release();var restPoints=PosedRootPoints();var neckIds=sourceMesh.GetTriangles(neckSlot).Distinct().ToArray();
    float neckTop=neckIds.Max(i=>restPoints[i].y);int faceSlot=slots.Single(i=>i!=neckSlot);
    var jawIds=sourceMesh.GetTriangles(faceSlot).Distinct().Where(i=>restPoints[i].y<=neckTop+.07f).ToArray();
    var roiIds=neckIds.Concat(jawIds).Distinct().ToArray();Require(neckIds.Length>0&&jawIds.Length>0,"Neck/jaw ROI empty");
    diagnosticCameraObject=new GameObject("Transient_Neck_AB_Camera");diagnosticCameraObject.hideFlags=HideFlags.HideAndDontSave;
    var diagnosticCamera=diagnosticCameraObject.AddComponent<Camera>();diagnosticCamera.CopyFrom(stage.WardrobeCamera);diagnosticCamera.enabled=false;
    var sourceUrp=stage.WardrobeCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
    if(sourceUrp){var data=diagnosticCameraObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();EditorUtility.CopySerialized(sourceUrp,data);data.renderType=UnityEngine.Rendering.Universal.CameraRenderType.Base;data.cameraStack.Clear();}
    void Shoot(string name,bool aim){
        // Pose was applied on a prior real frame, never changed inside capture.
        var root=clone.transform;var posed=PosedRootPoints();var points=roiIds.Select(i=>root.TransformPoint(posed[i])).ToArray();
        var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);var target=bounds.center;
        var direction=aim?root.TransformDirection(new Vector3(2.2f,0,1.5f).normalized):root.forward;
        var rotation=Quaternion.LookRotation(-direction,root.up);var inverse=Quaternion.Inverse(rotation);
        const float fov=32,aspect=4f/3f,margin=.12f;float tanY=Mathf.Tan(fov*Mathf.Deg2Rad*.5f)*(1-2*margin),tanX=tanY*aspect,distance=.15f;
        foreach(var p in points){var local=inverse*(p-target);distance=Mathf.Max(distance,Mathf.Abs(local.x)/tanX-local.z,Mathf.Abs(local.y)/tanY-local.z,.05f-local.z);}
        distance+=.015f;var camera=diagnosticCamera;camera.transform.SetPositionAndRotation(target+direction*distance,rotation);
        camera.orthographic=false;camera.usePhysicalProperties=false;camera.lensShift=Vector2.zero;camera.fieldOfView=fov;camera.aspect=aspect;camera.rect=new Rect(0,0,1,1);camera.nearClipPlane=.02f;camera.farClipPlane=40;
        camera.ResetWorldToCameraMatrix();camera.ResetProjectionMatrix();camera.ResetCullingMatrix();
        var rt=new RenderTexture(1600,1200,24,RenderTextureFormat.ARGB32);var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false);var oldActive=RenderTexture.active;
        try{
            camera.targetTexture=rt;camera.ResetProjectionMatrix();camera.ResetCullingMatrix();
            object CheckViewport(string when){var v=points.Select(camera.WorldToViewportPoint).ToArray();bool contained=v.All(p=>p.x>=margin-.005f&&p.x<=1-margin+.005f&&p.y>=margin-.005f&&p.y<=1-margin+.005f&&p.z>camera.nearClipPlane&&p.z<camera.farClipPlane);var row=new{kind="viewport",name,when,contained,min=new[]{v.Min(p=>p.x),v.Min(p=>p.y),v.Min(p=>p.z)},max=new[]{v.Max(p=>p.x),v.Max(p=>p.y),v.Max(p=>p.z)},worldBoundsMin=V3(bounds.min),worldBoundsMax=V3(bounds.max),cameraPosition=V3(camera.transform.position),target=V3(target),distance,roiVertices=roiIds.Length,neckVertices=neckIds.Length,jawVertices=jawIds.Length,method="current_local_bone_chain_skinning"};rows.Add(row);Require(contained,"Neck/jaw ROI outside safe viewport: "+name+" "+when);return row;}
            CheckViewport("before-render");
            Require(!original.activeInHierarchy,"Original hero still active");
            var planes=GeometryUtility.CalculateFrustumPlanes(camera);
            var duplicates=UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(r=>r.enabled&&!r.forceRenderingOff&&!r.transform.IsChildOf(root)&&(camera.cullingMask&(1<<r.gameObject.layer))!=0&&(r.sharedMesh==sourceMesh||r.GetComponentsInParent<Transform>().Any(t=>t.name=="MODULE_Head"))&&GeometryUtility.TestPlanesAABB(planes,r.bounds)).ToArray();
            Require(duplicates.Length==0,"Additional hero head visible in diagnostic frustum");
            var currentGlobal=new MaterialPropertyBlock();head.GetPropertyBlock(currentGlobal);bool grayPass=name.Contains("gray");
            if(grayPass)Require(currentGlobal.isEmpty,"Gray pass global property block not empty");
            foreach(int i in slots){var m=head.sharedMaterials[i];var block=new MaterialPropertyBlock();head.GetPropertyBlock(block,i);var textures=m.GetTexturePropertyNames().Where(p=>m.GetTexture(p)).ToArray();if(grayPass){Require(block.isEmpty,"Gray pass indexed property block not empty");Require(m.shader==shaderLit&&textures.Length==0,"Gray pass texture/shader mismatch");Require(((Vector4)m.GetColor("_BaseColor")-new Vector4(.6f,.6f,.6f,1)).sqrMagnitude<1e-10f,"Gray tint mismatch");}rows.Add(new{kind="capture-material",name,slot=i,material=m.name,shader=m.shader.name,baseColor=m.HasProperty("_BaseColor")?V4(m.GetColor("_BaseColor")):null,textures,globalBlockEmpty=currentGlobal.isEmpty,indexedBlockEmpty=block.isEmpty,originalActive=original.activeInHierarchy,duplicateHeads=duplicates.Length});}
            // Validate serializability before producing pixels; catch receipt omits rows.
            JsonConvert.SerializeObject(rows);
            camera.Render();camera.Render();CheckViewport("after-render");RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());
            // Independent proof from pixels of the actual SkinnedMeshRenderer.
            // Same posed renderer/camera, isolated green neck and red face. This
            // catches stale GPU skinning even when calculated ROI projects well.
            var savedMaterials=head.sharedMaterials;var savedGlobal=new MaterialPropertyBlock();head.GetPropertyBlock(savedGlobal);var savedBlocks=new MaterialPropertyBlock[savedMaterials.Length];for(int i=0;i<savedBlocks.Length;i++){savedBlocks[i]=new MaterialPropertyBlock();head.GetPropertyBlock(savedBlocks[i],i);}
            int oldLayer=head.gameObject.layer,oldMask=camera.cullingMask;var oldClear=camera.clearFlags;var oldBackground=camera.backgroundColor;bool oldHdr=camera.allowHDR;
            var urp=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();bool oldPost=urp&&urp.renderPostProcessing;
            try{
                head.gameObject.layer=31;camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.allowHDR=false;if(urp)urp.renderPostProcessing=false;
                head.sharedMaterials=Enumerable.Range(0,savedMaterials.Length).Select(i=>i==neckSlot?maskNeck:maskFace).ToArray();head.SetPropertyBlock(null);for(int i=0;i<savedBlocks.Length;i++)head.SetPropertyBlock(null,i);
                camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name+"_skin_mask.png"),tex.EncodeToPNG());
                var pixels=tex.GetPixels32();int count=0,minX=1600,minY=1200,maxX=-1,maxY=-1;long sumX=0,sumY=0;
                for(int y=0;y<1200;y++)for(int x=0;x<1600;x++){var c=pixels[y*1600+x];if(c.g>100&&c.g>c.r*2&&c.g>c.b*2){count++;minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);sumX+=x;sumY+=y;}}
                bool maskContained=count>1000&&minX>1600*.08f&&maxX<1600*.92f&&minY>1200*.08f&&maxY<1200*.92f;
                rows.Add(new{kind="actual-rendered-neck-mask",name,count,contained=maskContained,boundsPixels=new[]{minX,minY,maxX,maxY},centroidPixels=count>0?new[]{(float)sumX/count,(float)sumY/count}:null,frame=Time.frameCount});
                Require(maskContained,"Actual rendered neck mask is clipped/off-center: "+name);
            }finally{head.gameObject.layer=oldLayer;camera.cullingMask=oldMask;camera.clearFlags=oldClear;camera.backgroundColor=oldBackground;camera.allowHDR=oldHdr;if(urp)urp.renderPostProcessing=oldPost;head.sharedMaterials=savedMaterials;head.SetPropertyBlock(savedGlobal);for(int i=0;i<savedBlocks.Length;i++)head.SetPropertyBlock(savedBlocks[i],i);}
            rows.Add(new{kind="capture",name,frame=Time.frameCount,width=1600,height=1200,renderWarmupBeforeColor=true});
        }finally{camera.targetTexture=null;RenderTexture.active=oldActive;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
    }
    RestoreMaterials();var noNormals=(Material[])baseline.Clone();
    foreach(int i in slots){var m=new Material(baseline[i]);generatedMaterials.Add(m);foreach(var key in m.shaderKeywords.Where(k=>k.ToLowerInvariant().Contains("normal")).ToArray())m.DisableKeyword(key);foreach(var p in m.GetTexturePropertyNames().Where(p=>p.ToLowerInvariant().Contains("normal")||p.ToLowerInvariant().Contains("bump")))m.SetTexture(p,null);foreach(var p in new[]{"normalScale","_BumpScale","_NormalScale"})if(m.HasProperty(p))m.SetFloat(p,0);noNormals[i]=m;}
    RestoreMaterials();var unlit=(Material[])baseline.Clone();
    head.SetPropertyBlock(null);foreach(int i in slots){var m=new Material(shaderUnlit);generatedMaterials.Add(m);m.SetTexture("_BaseMap",Diffuse(baseline[i]));m.SetColor("_BaseColor",new GameAppearance().SkinColor);unlit[i]=m;head.SetPropertyBlock(null,i);}
    RestoreMaterials();var gray=(Material[])baseline.Clone();var clay=new Material(shaderLit);generatedMaterials.Add(clay);clay.SetColor("_BaseColor",new Color(.6f,.6f,.6f,1));clay.SetFloat("_Metallic",0);clay.SetFloat("_Smoothness",.15f);
    foreach(var p in clay.GetTexturePropertyNames())clay.SetTexture(p,null);head.SetPropertyBlock(null);
    foreach(int i in slots){gray[i]=clay;head.SetPropertyBlock(null,i);}head.sharedMaterials=gray;
    // Temporary mesh preserves all positions/UVs/topology. Recompute area normals,
    // averaging only coincident positions across exported UV/material splits.
    generatedMesh=UnityEngine.Object.Instantiate(sourceMesh);var vertices=generatedMesh.vertices;var normals=new Vector3[vertices.Length];
    for(int sub=0;sub<generatedMesh.subMeshCount;sub++){var triangles=generatedMesh.GetTriangles(sub);for(int i=0;i<triangles.Length;i+=3){int a=triangles[i],b=triangles[i+1],c=triangles[i+2];var n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);normals[a]+=n;normals[b]+=n;normals[c]+=n;}}
    var sums=new Dictionary<(int,int,int),Vector3>();var keys=new (int,int,int)[vertices.Length];
    for(int i=0;i<vertices.Length;i++){var p=vertices[i];keys[i]=(Mathf.RoundToInt(p.x*1000000),Mathf.RoundToInt(p.y*1000000),Mathf.RoundToInt(p.z*1000000));sums.TryGetValue(keys[i],out var n);sums[keys[i]]=n+normals[i];}
    for(int i=0;i<vertices.Length;i++)normals[i]=sums[keys[i]].normalized;generatedMesh.normals=normals;head.sharedMesh=generatedMesh;
    var labels=new[]{"neck_original","neck_no_normalmaps","neck_unlit_albedo","neck_gray_original_normals","neck_gray_geometric_normals"};
    int step=0,phaseFrame=Time.frameCount,firstFrame=Time.frameCount;double deadline=EditorApplication.timeSinceStartup+65;
    void BeginStep(){RestoreMaterials();int variant=step/2;if(variant==1)head.sharedMaterials=noNormals;if(variant>=2){head.SetPropertyBlock(null);for(int i=0;i<blocks.Length;i++)head.SetPropertyBlock(null,i);head.sharedMaterials=variant==2?unlit:gray;}if(variant==4)head.sharedMesh=generatedMesh;if(step%2==1)driver.Apply(true,-45,1);else driver.Release();phaseFrame=Time.frameCount;rows.Add(new{kind="pose-applied",step,frame=phaseFrame});}
    BeginStep();
    tick=()=>{try{Require(Application.isPlaying,"Play Mode ended during neck probe");Require(EditorApplication.timeSinceStartup<deadline,"Neck probe65s deadline reached");if(Time.frameCount<phaseFrame+6)return;bool aim=step%2==1;Shoot(labels[step/2]+(aim?"_minus45_right":"_front"),aim);step++;if(step==10){driver.Release();RestoreMaterials();int lastFrame=Time.frameCount;cleanup();Save("neck",new{status="TRANSIENT_AB_CAPTURED_NOT_A_FIX",sourceModelSha=profile.modelSha256,originalMaterialSlots=slots,neckSlot,sourceVertexCount=sourceMesh.vertexCount,firstFrame,lastFrame,realFrameAdvance=lastFrame-firstFrame,rows,geometryPositionsChanged=false,assetsWritten=false,cleanup=true});return;}BeginStep();}catch(Exception e){cleanup();try{Save("neck",new{status="FAIL",step,error=e.ToString(),rows,cleanup=true});}catch(Exception receiptError){Save("neck",new{status="FAIL",step,error=e.ToString(),receiptError=receiptError.ToString(),cleanup=true});}}};
    EditorApplication.update+=tick;scheduled=true;Save("neck-start",new{status="RUNNING",firstFrame,deadlineSeconds=65,settleFramesPerCapture=6});
} catch(Exception e){try{Save("neck",new{status="FAIL",error=e.ToString(),rows});}catch(Exception receiptError){Save("neck",new{status="FAIL",error=e.ToString(),receiptError=receiptError.ToString(),completedRowCount=rows.Count});}throw;}
finally{if(!scheduled)cleanup();}
return output;
}}
