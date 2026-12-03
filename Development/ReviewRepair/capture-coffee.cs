using System.IO;using UnityEngine;
var camera=Camera.main;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-coffee-automatic");Directory.CreateDirectory(folder);
var rt=new RenderTexture(1920,1080,24);var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var old=camera.targetTexture;var active=RenderTexture.active;
try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"unity-f1.png"),pixels.EncodeToPNG());}
finally{camera.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);}
return folder;