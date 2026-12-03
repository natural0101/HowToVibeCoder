using System;
using System.IO;
using UnityEngine;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
GameStateManager.Instance.SetScreen(GameScreen.Playing);
var camera=PlayerFPSController.Instance.PlayerCamera;
PlayerFPSController.Instance.enabled=false;
WeaponSystem.Instance.ViewmodelAnchor.gameObject.SetActive(false);
var sign=GameObject.Find("arch_entropic_office").transform;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-signage","cassette-v1");
Directory.CreateDirectory(folder);
var rt=new RenderTexture(1920,1080,24);
var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
try {
 foreach(var shot in new[]{("close",new Vector3(.65f,-.2f,-2.5f)),("approach",new Vector3(1f,-1.76f,-4f))}) {
 camera.transform.position=sign.position+sign.rotation*shot.Item2;
 camera.transform.rotation=Quaternion.LookRotation(sign.position-camera.transform.position);
 camera.fieldOfView=55;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
 pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
 File.WriteAllBytes(Path.Combine(folder,shot.Item1+".png"),pixels.EncodeToPNG());
 }
}finally{camera.targetTexture=oldTarget;RenderTexture.active=oldActive;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);}
return new {folder,frame=Time.frameCount,position=sign.position.ToString()};

