using System;
using System.IO;
using UnityEngine;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.Narrative;
GameStateManager.Instance.SetScreen(GameScreen.Playing);
var terminal=GameObject.Find("F2_LunTerminal");
var player=PlayerFPSController.Instance;player.enabled=false;
var camera=player.PlayerCamera;
WeaponSystem.Instance.ViewmodelAnchor.gameObject.SetActive(false);
camera.transform.position=new Vector3(-13.25f,1.60f,8.75f);
camera.transform.rotation=Quaternion.LookRotation(terminal.transform.position+Vector3.up*.17f-camera.transform.position);
camera.fieldOfView=55;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-lun");Directory.CreateDirectory(folder);
var rt=new RenderTexture(1920,1080,24);var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var old=camera.targetTexture;var active=RenderTexture.active;
try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"terminal.png"),pixels.EncodeToPNG());}
finally{camera.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);}
return new{folder,position=terminal.transform.position.ToString(),prompt=terminal.GetComponent<LunReserveTerminal>().GetPromptText(),frame=Time.frameCount};
