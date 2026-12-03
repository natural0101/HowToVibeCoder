using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

HowToVibeCoder.Core.GameStateManager.Instance.SetScreen(HowToVibeCoder.Core.GameScreen.Playing);
var camera = Camera.main;
if (!camera) throw new Exception("No live camera");
var shots = new[] {
    ("f4_entry",new Vector3(0,1.66f,19),new Vector3(0,2,5),80f),
    ("f4_polygraph",new Vector3(-11.85f,1.66f,-4.1f),new Vector3(-18,1.5f,-7),76f),
    ("f4_archive",new Vector3(14,1.66f,-5),new Vector3(21,1.7f,-9),76f),
    ("f4_balcony",new Vector3(0,4.85f,-19),new Vector3(0,3.8f,-14),80f),
    ("f4_arena",new Vector3(0,1.66f,-8),new Vector3(0,2,-16),82f),
    ("f4_title",new Vector3(0,1.66f,18),new Vector3(0,3.2f,21.95f),68f),
    ("f4_viktoria",new Vector3(-13,1.66f,12),new Vector3(-13,1.35f,15),54f)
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
string folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-review-environment", "header-fixed-offset",UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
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
    foreach(var shot in shots.Where(s=>s.Item1=="f4_polygraph")) {
        camera.transform.position=shot.Item2;
        camera.transform.rotation=Quaternion.LookRotation(shot.Item3-shot.Item2,Vector3.up);
        camera.fieldOfView=shot.Item4;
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
