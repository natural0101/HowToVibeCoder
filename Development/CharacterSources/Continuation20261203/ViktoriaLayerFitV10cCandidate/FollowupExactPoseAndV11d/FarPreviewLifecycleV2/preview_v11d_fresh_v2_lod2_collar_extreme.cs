using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Newtonsoft.Json;
using System.Security.Cryptography;
// ROOT ONLY. One view per call, actual installed F4 visual in Play Mode, PNG stays TEMP.
public static class ViktoriaCandidateCaptureV11dLod2
{
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
    static Bounds BoundsOf(IEnumerable<SkinnedMeshRenderer> skins) {
        bool first=true;Bounds result=default;
        foreach(var skin in skins){var mesh=new Mesh();try{skin.BakeMesh(mesh);foreach(var v in mesh.vertices){var p=skin.transform.TransformPoint(v);if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);}}finally{UnityEngine.Object.DestroyImmediate(mesh);}}
        Need(!first,"No posed skin vertices");return result;
    }
    public static object Capture(string view,int lod,float idleSeconds,string output,string pose="idle") {
        Need(Application.isPlaying && SceneManager.GetActiveScene().name=="Floor4_Security","Playing installed Floor4_Security required");
        Need(lod>=0 && lod<3 && (view=="front" || view=="profile" || view=="full" || view=="full_threequarter_left" || view=="full_threequarter_right" || view=="full_side" || view=="hem_threequarter" || view=="collar_threequarter" || view=="cuff_threequarter" || view=="cuff_threequarter_left" || view=="collar_threequarter_left"),"Unsupported view/LOD");
        output=Path.GetFullPath(output);Need(output.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase) && output.EndsWith(".png",StringComparison.OrdinalIgnoreCase),"PNG must stay in TEMP");
        var matches=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Where(t=>t.name=="f4_hr_viktoria").ToArray();Need(matches.Length==1,"Exactly one canonical anchor required");
        var anchor=matches[0];var visual=anchor.Find("ViktoriaVisualV7b");Need(visual,"Installed V7b visual missing");
        var group=visual.GetComponent<LODGroup>();Need(group && group.enabled,"Enabled installed LODGroup required");var levels=group.GetLODs();Need(levels.Length==3 && levels.All(l=>l.renderers.Length==29),"Three installed 29-module LODs required");
        var animator=visual.GetComponent<Animator>();Need(animator && animator.enabled && animator.runtimeAnimatorController && animator.layerCount==1 && !animator.IsInTransition(0),"Stable one-layer installed Animator required");
        var clips=animator.runtimeAnimatorController.animationClips.Distinct().ToArray();Need(clips.Length==1 && Mathf.Abs(clips[0].length-3)<.01f,"Installed three-second Idle required");
        var state=animator.GetCurrentAnimatorStateInfo(0);Need(state.fullPathHash!=0,"Animator has not advanced; allow a real frame first");
        var skins=levels[lod].renderers.Cast<SkinnedMeshRenderer>().ToArray();Need(skins.SelectMany(s=>s.bones).Distinct().Count()==49,"Installed shared 49-bone rig missing");
        var transforms=visual.GetComponentsInChildren<Transform>(true);var positions=transforms.Select(t=>t.localPosition).ToArray();var rotations=transforms.Select(t=>t.localRotation).ToArray();var scales=transforms.Select(t=>t.localScale).ToArray();
        var renderers=levels.SelectMany(l=>l.renderers).Distinct().ToArray();var enabled=renderers.Select(r=>r.enabled).ToArray();
        var canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None);var canvasEnabled=canvases.Select(c=>c.enabled).ToArray();
        var camera=Camera.main;Need(camera,"Main camera missing");Vector3 oldPosition=camera.transform.position;Quaternion oldRotation=camera.transform.rotation;float oldFov=camera.fieldOfView,oldAspect=camera.aspect,oldNear=camera.nearClipPlane;var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;float oldSpeed=animator.speed;
        var viewModels=camera.GetComponentsInChildren<Renderer>(true);var viewModelEnabled=viewModels.Select(r=>r.enabled).ToArray();
        var cameraData=camera.GetComponent<UniversalAdditionalCameraData>();var overlays=cameraData && cameraData.cameraStack!=null?cameraData.cameraStack.ToArray():null;
        RenderTexture target=null;Texture2D pixels=null;object report=null;
        try {
            animator.speed=0;
            if(idleSeconds>=0){Need(idleSeconds<clips[0].length,"Sample must be inside Idle loop");animator.Play(state.fullPathHash,0,idleSeconds/clips[0].length);animator.Update(0);}
            Need(pose=="idle" || pose=="wrist_flex30" || pose=="wrist_extend30" || pose=="wrist_twist25" || pose=="collar_extreme","Unknown explicit deformation pose");
            var bones=skins.SelectMany(s=>s.bones).Distinct().ToArray();
            Action<string,float,Vector3> rotate=(name,angle,axis)=>{var bone=bones.Single(b=>b.name==name);bone.localRotation=bone.localRotation*Quaternion.AngleAxis(angle,axis);};
            if(pose.StartsWith("wrist_",StringComparison.Ordinal)){foreach(var handSide in new[]{"Left","Right"})rotate(handSide+"Hand",pose=="wrist_flex30"?30:pose=="wrist_extend30"?-30:25,pose=="wrist_twist25"?Vector3.up:Vector3.right);}
            if(pose=="collar_extreme"){rotate("Head",35,Vector3.up);rotate("LeftUpperArm",-45,Vector3.right);rotate("LeftLowerArm",-30,Vector3.right);rotate("RightUpperArm",-20,Vector3.right);}
            // Disable LOD evaluation temporarily and choose renderer slots explicitly; never ForceLOD.
            group.enabled=false;foreach(var renderer in renderers)renderer.enabled=levels[lod].renderers.Contains(renderer);
            foreach(var canvas in canvases)canvas.enabled=false;
            foreach(var renderer in viewModels)renderer.enabled=false;if(overlays!=null)cameraData.cameraStack.Clear();
            var bounds=BoundsOf(skins);Need(bounds.size.y>1.5f && bounds.size.y<2,"Unexpected installed height");
            Vector3 face=anchor.forward.normalized,side=anchor.right.normalized;
            bool whole=view.StartsWith("full",StringComparison.Ordinal);bool hem=view=="hem_threequarter";bool collar=view.StartsWith("collar_threequarter",StringComparison.Ordinal);bool cuff=view.StartsWith("cuff_threequarter",StringComparison.Ordinal);
            Vector3 aim=new Vector3(bounds.center.x,bounds.min.y+bounds.size.y*(whole?.5f:hem?.52f:collar?.845f:.82f),bounds.center.z);
            if(cuff)aim=BoundsOf(skins.Where(s=>s.name==(view.EndsWith("left",StringComparison.Ordinal)?"Shirt_Cuff_L":"Shirt_Cuff_R"))).center;
            float distance=cuff?.33f:whole?2.75f:collar?.65f:1.04f;Vector3 direction=(view=="profile" || view=="full_side")?side:face;
            if(view.Contains("threequarter"))direction=(face*.5735764f+side*(view.EndsWith("left",StringComparison.Ordinal)?-.819152f:.819152f)).normalized;
            camera.transform.position=aim+direction*distance+(cuff?Vector3.down*.08f:Vector3.zero);camera.transform.rotation=Quaternion.LookRotation(aim-camera.transform.position,Vector3.up);camera.fieldOfView=whole?45:42;camera.aspect=16f/9;camera.nearClipPlane=.05f;
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);target.Create();camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllBytes(output,pixels.EncodeToPNG());
            var current=animator.GetCurrentAnimatorStateInfo(0);
            report=new{status="CAPTURED_TRANSIENT_V11D_FAR_LOD_PIXELS_REVIEW_PENDING",output,view,lod,pose,forcedRendererLevelForGeometryReview=true,naturalLodSwitchAccepted=false,requestedIdleSeconds=idleSeconds,frame=Time.frameCount,normalizedTime=current.normalizedTime,clip=clips[0].name,clipLength=clips[0].length,rendererCount=skins.Length,sharedBones=skins.SelectMany(s=>s.bones).Distinct().Count(),triangles=skins.Sum(s=>(long)s.sharedMesh.triangles.Length/3),height=bounds.size.y,footY=bounds.min.y,camera=V(camera.transform.position),aim=V(aim),sourcePaths=skins.Select(s=>AssetDatabase.GetAssetPath(s.sharedMesh)).Distinct().ToArray()};
        } finally {
            camera.targetTexture=oldTarget;RenderTexture.active=oldActive;camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFov;camera.aspect=oldAspect;camera.nearClipPlane=oldNear;
            animator.Play(state.fullPathHash,0,state.normalizedTime);animator.Update(0);animator.speed=oldSpeed;
            for(int i=0;i<transforms.Length;i++){transforms[i].localPosition=positions[i];transforms[i].localRotation=rotations[i];transforms[i].localScale=scales[i];}
            for(int i=0;i<renderers.Length;i++)renderers[i].enabled=enabled[i];group.enabled=true;
            for(int i=0;i<canvases.Length;i++)if(canvases[i])canvases[i].enabled=canvasEnabled[i];
            for(int i=0;i<viewModels.Length;i++)if(viewModels[i])viewModels[i].enabled=viewModelEnabled[i];
            if(overlays!=null){cameraData.cameraStack.Clear();cameraData.cameraStack.AddRange(overlays);}
            if(pixels)UnityEngine.Object.DestroyImmediate(pixels);if(target){target.Release();UnityEngine.Object.DestroyImmediate(target);}
        }
        File.WriteAllText(Path.ChangeExtension(output,".json"),JsonConvert.SerializeObject(report,Formatting.Indented));return report;
    }
}

// ROOT ONLY synchronous transient source candidate overlay. Exact source guards, nine meshes only.
public static class ViktoriaFarFreshV2Lod2Preview {
 public class MeshData {public string name;public float[][] referencePositions,positions,normals;public int[] referenceIndices,indices;public float[][] referenceWeights,weights,uv;public int[][] referenceJoints,joints;}
 public class Patch {public string sourceSha256,candidateSha256;public MeshData[] meshes;public string[] jointNames;}
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
 static Vector3 Convert(float[] p)=>new Vector3(-p[0],p[1],p[2]);
 static int[] ConvertIndices(int[] source){var result=(int[])source.Clone();for(int i=0;i<result.Length;i+=3){result[i+1]=source[i+2];result[i+2]=source[i+1];}return result;}
 public static object Run(string view,string output,float idleSeconds=0f,string pose="idle",int lod=0){
  const string dir="D:/Codex/2026-11-30/x20/work/review_repair/models/candidates/viktoria_inner_shirt_fit_v11d_lods_20261203/";
  const string source="C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb";
  Need(Hash(source)=="9b2ed5ed064113222eabc9a2200c6af7eba0fbe2f4cef518a49e0b5b947bc8d1","Installed source hash changed");
  Need(Hash(dir+"Viktoria_LOD2_Neutral.glb")=="227cbf107b3f411963042b8edbd3b968fb563e8ca1c198fcfe3c5c8fef7085c4","Candidate hash changed");
  Need(Hash(dir+"transient_lod2_mesh_patch.json")=="532d54e0c020cdb0427948ecce6422b58ca14a9f49fb4df169c0acb6dc3214a3","Mesh patch hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Scenes/Floor4_Security.unity")=="6fc02f6fa633b4fb37858b17be7c1b0254b8e97767549a4463e11a91d37ca384","Cleaned scene hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod1.glb")=="b9e84ee3d0b95059d9cf84bfbe68ddad849ff031d24f60a87ab266b3b0099456","Installed LOD1 changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod2.glb")=="04ee072a73f832172c40eb19ca376bc7e9edc2a74e4d4867895ac770ef423412","Installed LOD2 changed");
  Need(Application.isPlaying && SceneManager.GetActiveScene().name=="Floor4_Security","Installed F4 Play required");
  var anchor=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="f4_hr_viktoria");var visual=anchor.Find("ViktoriaVisualV7b");Need(visual,"Installed visual missing");
  Need(lod==2,"Exact candidate LOD required");
  var patch=JsonConvert.DeserializeObject<Patch>(File.ReadAllText(dir+"transient_lod2_mesh_patch.json"));Need(patch.meshes.Length==9 && patch.meshes.Select(p=>p.name).SequenceEqual(new[]{"Jacket_Body","Jacket_Collar","Hand_L","Hand_R","Shirt_Cuff_L","Shirt_Cuff_R","Jacket_Sleeve_L","Jacket_Sleeve_R","Shirt_Body"}),"Scoped nine-mesh patch required");
  var group=visual.GetComponent<LODGroup>();var originalLevels=group.GetLODs();var groupEnabled=group.enabled;var skins=originalLevels[lod].renderers.Cast<SkinnedMeshRenderer>().ToArray();var targets=patch.meshes.Select(p=>skins.Single(s=>s.name==p.name)).ToArray();var originals=targets.Select(s=>s.sharedMesh).ToArray();var originalEnabled=targets.Select(s=>s.enabled).ToArray();var created=new List<Mesh>();var freshObjects=new List<GameObject>();var freshSkins=new List<SkinnedMeshRenderer>();var bufferRows=new List<object>();object capture=null;
  try{
   for(int m=0;m<9;m++){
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
    mesh.triangles=ConvertIndices(data.indices);mesh.RecalculateBounds();
    // A new native renderer gets a new deformation buffer. Never replace a live far renderer's mesh.
    var sourceSkin=targets[m];var go=new GameObject(sourceSkin.name);freshObjects.Add(go);go.hideFlags=HideFlags.DontSave;go.layer=sourceSkin.gameObject.layer;go.SetActive(false);go.transform.SetParent(sourceSkin.transform.parent,false);go.transform.localPosition=sourceSkin.transform.localPosition;go.transform.localRotation=sourceSkin.transform.localRotation;go.transform.localScale=sourceSkin.transform.localScale;
    var fresh=go.AddComponent<SkinnedMeshRenderer>();fresh.enabled=false;fresh.sharedMesh=mesh;fresh.bones=sourceSkin.bones;fresh.rootBone=sourceSkin.rootBone;fresh.sharedMaterials=sourceSkin.sharedMaterials;fresh.localBounds=sourceSkin.localBounds;fresh.quality=sourceSkin.quality;fresh.updateWhenOffscreen=sourceSkin.updateWhenOffscreen;fresh.skinnedMotionVectors=sourceSkin.skinnedMotionVectors;fresh.shadowCastingMode=sourceSkin.shadowCastingMode;fresh.receiveShadows=sourceSkin.receiveShadows;fresh.lightProbeUsage=sourceSkin.lightProbeUsage;fresh.reflectionProbeUsage=sourceSkin.reflectionProbeUsage;fresh.probeAnchor=sourceSkin.probeAnchor;fresh.renderingLayerMask=sourceSkin.renderingLayerMask;fresh.sortingLayerID=sourceSkin.sortingLayerID;fresh.sortingOrder=sourceSkin.sortingOrder;fresh.allowOcclusionWhenDynamic=sourceSkin.allowOcclusionWhenDynamic;fresh.lightmapIndex=sourceSkin.lightmapIndex;fresh.lightmapScaleOffset=sourceSkin.lightmapScaleOffset;
    Need(fresh.bones.SequenceEqual(sourceSkin.bones)&&fresh.sharedMaterials.SequenceEqual(sourceSkin.sharedMaterials)&&fresh.rootBone==sourceSkin.rootBone,"Fresh renderer binding mismatch");freshSkins.Add(fresh);go.SetActive(true);
    bufferRows.Add(new{name=data.name,originalVertices=original.vertexCount,candidateVertices=mesh.vertexCount,originalLayout=original.GetVertexAttributes().Select(a=>a.ToString()).ToArray(),candidateLayout=mesh.GetVertexAttributes().Select(a=>a.ToString()).ToArray(),freshNativeRenderer=true});
   }
   group.enabled=false;var candidateLevels=group.GetLODs();candidateLevels[lod].renderers=skins.Select(s=>{int i=Array.IndexOf(targets,s);return i<0?(Renderer)s:freshSkins[i];}).ToArray();group.SetLODs(candidateLevels);foreach(var target in targets)target.enabled=false;group.enabled=groupEnabled;
   capture=ViktoriaCandidateCaptureV11dLod2.Capture(view,lod,idleSeconds,output,pose);
  }finally{group.enabled=false;group.SetLODs(originalLevels);foreach(var go in freshObjects)if(go)UnityEngine.Object.DestroyImmediate(go);for(int i=0;i<targets.Length;i++)targets[i].enabled=originalEnabled[i];group.enabled=groupEnabled;foreach(var mesh in created)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);}
  Need(group.GetLODs().SelectMany(l=>l.renderers).SequenceEqual(originalLevels.SelectMany(l=>l.renderers)),"Original LOD references not restored");
  Need(targets.Select(s=>s.sharedMesh).SequenceEqual(originals),"Original meshes not restored");
  var result=new{status="TRANSIENT_V11D_FAR_NINE_MESH_CANDIDATE_PIXELS_REVIEW_PENDING",candidateInstalled=false,originalMeshesRestored=true,materialsLightingRigAnd20OtherModulesUnchanged=true,freshRendererLifecycle=true,bufferRows,view,lod,pose,capture};File.WriteAllText(Path.ChangeExtension(output,"preview.json"),JsonConvert.SerializeObject(result,Formatting.Indented));return result;
 }
}
return ViktoriaFarFreshV2Lod2Preview.Run("collar_threequarter","C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed/v11d_fresh_v2_lod2_collar_extreme.png",0f,"collar_extreme",2);