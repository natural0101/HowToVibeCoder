using System.IO;using UnityEngine;
var player=HowToVibeCoder.Player.PlayerFPSController.Instance;player.enabled=false;
HowToVibeCoder.Player.WeaponSystem.Instance.ViewmodelAnchor.gameObject.SetActive(false);
var camera=player.PlayerCamera;camera.transform.position=new Vector3(1.7f,4.9f,-17.5f);camera.transform.rotation=Quaternion.LookRotation(new Vector3(0,4.8f,-22)-camera.transform.position);camera.fieldOfView=50;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-warden");Directory.CreateDirectory(folder);
var rt=new RenderTexture(1920,1080,24);var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var old=camera.targetTexture;var active=RenderTexture.active;
try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"material-diagnostic.png"),pixels.EncodeToPNG());}
finally{camera.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);}
return folder;