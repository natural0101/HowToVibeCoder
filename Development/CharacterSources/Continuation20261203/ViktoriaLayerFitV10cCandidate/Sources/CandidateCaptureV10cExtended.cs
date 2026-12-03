// ROOT ONLY. One view per call, actual installed F4 visual in Play Mode, PNG stays TEMP.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Newtonsoft.Json;
public static class ViktoriaCandidateCaptureV10cExtended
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
            report=new{status=lod==0?"CAPTURED_TRANSIENT_V10C_LOD0_PIXELS_REVIEW_PENDING":"CAPTURED_INSTALLED_V7B_LOD_COMPARATOR_NOT_V10C",output,view,lod,pose,forcedRendererLevelForGeometryReview=true,naturalLodSwitchAccepted=false,requestedIdleSeconds=idleSeconds,frame=Time.frameCount,normalizedTime=current.normalizedTime,clip=clips[0].name,clipLength=clips[0].length,rendererCount=skins.Length,sharedBones=skins.SelectMany(s=>s.bones).Distinct().Count(),triangles=skins.Sum(s=>(long)s.sharedMesh.triangles.Length/3),height=bounds.size.y,footY=bounds.min.y,camera=V(camera.transform.position),aim=V(aim),sourcePaths=skins.Select(s=>AssetDatabase.GetAssetPath(s.sharedMesh)).Distinct().ToArray()};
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
