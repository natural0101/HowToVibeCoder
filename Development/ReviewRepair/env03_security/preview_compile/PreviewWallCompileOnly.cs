using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
public static class PreviewWallCompileOnly { public static string Run() {
// ROOT ONLY: evaluate during Floor4_Security Play. Import candidate separately first.
// Transient one-instance A/B only. Never saves scene/assets or edits a production GLB.

const string candidatePath="Assets/Models/ReviewCandidates/f4_wall_cassette_preview.glb";
if(!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Floor4_Security")
    throw new InvalidOperationException("Requires root-owned Floor4_Security Play session");
if(!HowToVibeCoder.Core.GameStateManager.Instance || HowToVibeCoder.Core.GameStateManager.Instance.CurrentScreen!=HowToVibeCoder.Core.GameScreen.Playing)
    throw new InvalidOperationException("Root must set gameplay screen before bounded capture");
var camera=Camera.main;if(!camera)throw new Exception("No main camera");
var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(candidatePath);
if(!prefab)throw new FileNotFoundException("Import separate candidate first",candidatePath);
var allWalls=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
    .Where(t=>t.name=="f4_wall" && t.parent && t.parent.name=="Floor4_Architecture").ToArray();
var matches=allWalls.Where(t=>Vector3.Distance(t.position,new Vector3(-7,0,14))<.001f).ToArray();
if(matches.Length!=1)throw new Exception("Expected exactly one corridor exemplar");
var original=matches[0];var originalRenderers=original.GetComponentsInChildren<Renderer>(true);
if(originalRenderers.Length!=1)throw new Exception("Unexpected source renderer hierarchy");
var originalRenderer=originalRenderers[0];
if(!originalRenderer.enabled)throw new Exception("Exemplar renderer is disabled");
var originalBounds=originalRenderer.bounds;
var originalTransformJson=EditorJsonUtility.ToJson(original);
var colliders=original.GetComponentsInChildren<Collider>(true);
if(colliders.Length==0)throw new Exception("Expected original collider");
var colliderStates=colliders.Select(c=>new {collider=c,json=EditorJsonUtility.ToJson(c),bounds=c.bounds}).ToArray();
var siblings=allWalls.Where(t=>t!=original).SelectMany(t=>t.GetComponentsInChildren<Renderer>(true))
    .Select(r=>new {renderer=r,enabled=r.enabled,materials=r.sharedMaterials,transform=EditorJsonUtility.ToJson(r.transform)}).ToArray();
var backing=originalRenderer.sharedMaterials.SingleOrDefault(m=>m && m.name=="SecurityPartitionBacking");
if(!backing)throw new Exception("Expected existing structural backing override");
var priorPosition=camera.transform.position;var priorRotation=camera.transform.rotation;
var priorFov=camera.fieldOfView;var priorAspect=camera.aspect;var priorTarget=camera.targetTexture;
var priorActive=RenderTexture.active;
var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
GameObject candidate=null;Bounds candidateBounds=default;bool restorePassed=false;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-review-environment","wall-one-instance-preview");
Directory.CreateDirectory(folder);
float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
bool SameBounds(Bounds a,Bounds b)=>(a.min-b.min).sqrMagnitude<1e-8f && (a.max-b.max).sqrMagnitude<1e-8f;
var views=new[]{
    ("front",new Vector3(-3.2f,1.66f,14),new Vector3(-7,2.1f,14),70f),
    ("back",new Vector3(-10.8f,1.66f,14),new Vector3(-7,2.1f,14),70f),
    ("end",new Vector3(-4.1f,1.66f,16.9f),new Vector3(-7,2.1f,15.7f),70f),
    ("top",new Vector3(-4.2f,5.6f,15.3f),new Vector3(-7,4.6f,14.4f),65f)
};
void Capture(string phase) {
    foreach(var view in views) {
        camera.transform.SetPositionAndRotation(view.Item2,Quaternion.LookRotation(view.Item3-view.Item2,Vector3.up));
        camera.fieldOfView=view.Item4;camera.aspect=1920f/1080f;
        camera.Render();camera.Render();RenderTexture.active=target;
        pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
        File.WriteAllBytes(Path.Combine(folder,phase+"_"+view.Item1+".png"),pixels.EncodeToPNG());
    }
}
try {
    candidate=UnityEngine.Object.Instantiate(prefab,original.parent,false);
    candidate.name="ENV03_ONE_WALL_PREVIEW";candidate.hideFlags=HideFlags.DontSave;
    candidate.transform.localPosition=original.localPosition;
    candidate.transform.localRotation=original.localRotation;
    candidate.transform.localScale=original.localScale;
    foreach(var c in candidate.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
    if(candidate.GetComponentsInChildren<MonoBehaviour>(true).Length!=0)throw new Exception("Candidate contains behaviour");
    var renderers=candidate.GetComponentsInChildren<Renderer>(true);
    if(renderers.Length!=1)throw new Exception("Unexpected candidate renderer hierarchy");
    var renderer=renderers[0];candidateBounds=renderer.bounds;
    if(!SameBounds(originalBounds,candidateBounds))throw new Exception("Candidate envelope differs");
    var materials=renderer.sharedMaterials;
    int replaced=0;
    for(int i=0;i<materials.Length;i++)if(materials[i] && materials[i].name=="Gunmetal anodized"){
        materials[i]=backing;replaced++;
    }
    if(replaced!=1 || !materials.Any(m=>m && m.name=="Security cassette powdercoat"))throw new Exception("Candidate material contract failed");
    renderer.sharedMaterials=materials;renderer.shadowCastingMode=originalRenderer.shadowCastingMode;
    renderer.receiveShadows=originalRenderer.receiveShadows;renderer.renderingLayerMask=originalRenderer.renderingLayerMask;
    renderer.gameObject.layer=originalRenderer.gameObject.layer;
    renderer.enabled=false;camera.targetTexture=target;
    Capture("before");
    originalRenderer.enabled=false;renderer.enabled=true;
    Capture("candidate");
} finally {
    originalRenderer.enabled=true;
    if(candidate)UnityEngine.Object.DestroyImmediate(candidate);
    camera.targetTexture=priorTarget;RenderTexture.active=priorActive;
    camera.transform.SetPositionAndRotation(priorPosition,priorRotation);camera.fieldOfView=priorFov;camera.aspect=priorAspect;
    UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(pixels);
    restorePassed=EditorJsonUtility.ToJson(original)==originalTransformJson
        && SameBounds(originalBounds,originalRenderer.bounds)
        && colliderStates.All(s=>s.collider && EditorJsonUtility.ToJson(s.collider)==s.json && SameBounds(s.bounds,s.collider.bounds))
        && siblings.All(s=>s.renderer && s.renderer.enabled==s.enabled && s.renderer.sharedMaterials.SequenceEqual(s.materials)
            && EditorJsonUtility.ToJson(s.renderer.transform)==s.transform);
    File.WriteAllText(Path.Combine(folder,"receipt.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new {
        mode="TRANSIENT_ONE_INSTANCE_AB",candidatePath,originalPosition=V(original.position),originalScale=V(original.localScale),
        originalBoundsMin=V(originalBounds.min),originalBoundsMax=V(originalBounds.max),
        candidateBoundsMin=V(candidateBounds.min),candidateBoundsMax=V(candidateBounds.max),
        originalColliderCount=colliders.Length,wallInstanceCount=allWalls.Length,unchangedSiblingRenderers=siblings.Length,
        restorePassed,frame=Time.frameCount,performanceMeasured=false
    },Newtonsoft.Json.Formatting.Indented));
    if(!restorePassed)throw new Exception("One-instance restore verification failed; inspect receipt before continuing");
}
return folder+" | RESTORED="+restorePassed;
} }
