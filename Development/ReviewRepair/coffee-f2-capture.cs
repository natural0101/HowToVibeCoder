using System.IO;using UnityEngine;using HowToVibeCoder.Player;
HowToVibeCoder.Core.GameStateManager.Instance.SetScreen(HowToVibeCoder.Core.GameScreen.Playing);
var go=GameObject.Find("prop_coffee_automatic_countertop");if(!go)throw new System.Exception("coffee missing");
var p=PlayerFPSController.Instance;p.enabled=false;Time.timeScale=0;WeaponSystem.Instance.ViewmodelAnchor.gameObject.SetActive(false);
var cam=p.PlayerCamera;var target=go.transform.position+Vector3.up*.25f;
cam.transform.position=go.transform.position+go.transform.forward*1.7f+go.transform.right*.5f+Vector3.up*.70f;
cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position);cam.fieldOfView=55;
var camera=Camera.main;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-coffee-automatic");Directory.CreateDirectory(folder);
var rt=new RenderTexture(1920,1080,24);var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var old=camera.targetTexture;var active=RenderTexture.active;
try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"unity-f2.png"),pixels.EncodeToPNG());}
finally{camera.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);}
return folder;