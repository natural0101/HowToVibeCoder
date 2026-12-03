using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

HowToVibeCoder.Core.GameStateManager.Instance.SetScreen(HowToVibeCoder.Core.GameScreen.Playing);
var camera = Camera.main;
if (!camera) throw new Exception("No live camera");
var shots = new[] { ("f2_entry",new Vector3(0,1.66f,19),new Vector3(-7,1.6f,6),80f) };
var priorPosition=camera.transform.position;
var priorRotation=camera.transform.rotation;
var priorFov=camera.fieldOfView;
var priorTarget=camera.targetTexture;
var priorActive=RenderTexture.active;
var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
    .Where(c=>c.isRootCanvas&&c.isActiveAndEnabled&&c.renderMode==RenderMode.ScreenSpaceOverlay)
    .Select(c=>new {canvas=c,mode=c.renderMode,cam=c.worldCamera,distance=c.planeDistance,
        scale=c.scaleFactor,scaler=c.GetComponent<CanvasScaler>(),scalerEnabled=c.GetComponent<CanvasScaler>()?.enabled??false}).ToArray();
string folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-review-environment", "f2-isolate-windows",UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
Directory.CreateDirectory(folder);
var suppressed=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name=="f2_window_bay" && t.position.x < -4 && t.position.x > -8 && t.position.z>17 && t.position.z<19).SelectMany(t=>t.GetComponentsInChildren<Renderer>()).Distinct().Select(r=>new {r,enabled=r.enabled}).ToArray();
try {
 foreach(var item in suppressed)item.r.enabled=false;
    camera.targetTexture=target;
    foreach(var item in canvases) {
        if(item.scaler)item.scaler.enabled=false;
        item.canvas.renderMode=RenderMode.ScreenSpaceCamera;
        item.canvas.worldCamera=camera;
        item.canvas.planeDistance=camera.nearClipPlane+.01f;
        item.canvas.scaleFactor=1f;
    }
    foreach(var shot in shots.Where(s=>s.Item1=="f2_entry")) {
        camera.transform.position=shot.Item2;
        camera.transform.rotation=Quaternion.LookRotation(shot.Item3-shot.Item2,Vector3.up);
        camera.fieldOfView=shot.Item4; camera.aspect=1920f/1080f;
        Canvas.ForceUpdateCanvases();camera.Render();camera.Render();RenderTexture.active=target;
        pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
        File.WriteAllBytes(Path.Combine(folder,shot.Item1+".png"),pixels.EncodeToPNG());
    }
} finally {
 foreach(var item in suppressed)if(item.r)item.r.enabled=item.enabled;
    camera.targetTexture=priorTarget;RenderTexture.active=priorActive;
    camera.transform.SetPositionAndRotation(priorPosition,priorRotation);camera.fieldOfView=priorFov;
    foreach(var item in canvases){
        item.canvas.renderMode=item.mode;item.canvas.worldCamera=item.cam;
        item.canvas.planeDistance=item.distance;item.canvas.scaleFactor=item.scale;
        if(item.scaler)item.scaler.enabled=item.scalerEnabled;
    }
    UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(pixels);
}
return folder+" | suppressed="+suppressed.Length;
