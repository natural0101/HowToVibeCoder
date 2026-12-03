using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

HowToVibeCoder.Core.GameStateManager.Instance.SetScreen(HowToVibeCoder.Core.GameScreen.Playing);
GameObject.Find("F2_DesktopPlants").transform.GetChild(0).position += Vector3.forward*.28f;
var camera = Camera.main;
if (!camera) throw new Exception("No live camera");
var shots = new[] {
 ("calathea",new Vector3(6,1.25f,-1),new Vector3(6,.65f,1),55f),
 ("pachira",new Vector3(-6,1.55f,1.3f),new Vector3(-6,.9f,3),55f),
 ("haworthia",new Vector3(-9.8f,1.55f,5.25f),new Vector3(-10.2f,1.13f,4.48f),45f)
};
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
string folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-review-environment", "f2-plants-close",UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
Directory.CreateDirectory(folder);
try {
    camera.targetTexture=target;
    foreach(var item in canvases) {
        if(item.scaler)item.scaler.enabled=false;
        item.canvas.renderMode=RenderMode.ScreenSpaceCamera;
        item.canvas.worldCamera=camera;
        item.canvas.planeDistance=camera.nearClipPlane+.01f;
        item.canvas.scaleFactor=1f;
    }
    foreach(var shot in shots) {
        camera.transform.position=shot.Item2;
        camera.transform.rotation=Quaternion.LookRotation(shot.Item3-shot.Item2,Vector3.up);
        camera.fieldOfView=shot.Item4; camera.aspect=1920f/1080f;
        Canvas.ForceUpdateCanvases();camera.Render();camera.Render();RenderTexture.active=target;
        pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
        File.WriteAllBytes(Path.Combine(folder,shot.Item1+".png"),pixels.EncodeToPNG());
    }
} finally {
    camera.targetTexture=priorTarget;RenderTexture.active=priorActive;
    camera.transform.SetPositionAndRotation(priorPosition,priorRotation);camera.fieldOfView=priorFov;
    foreach(var item in canvases){
        item.canvas.renderMode=item.mode;item.canvas.worldCamera=item.cam;
        item.canvas.planeDistance=item.distance;item.canvas.scaleFactor=item.scale;
        if(item.scaler)item.scaler.enabled=item.scalerEnabled;
    }
    UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(pixels);
}
return folder+" | frame="+Time.frameCount;
