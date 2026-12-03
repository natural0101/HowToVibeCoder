using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;

if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Floor2_HR" || !Application.isPlaying) throw new Exception("F2 Play required");
var camera=Camera.main;
var roots=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name=="f2_window_bay" && t.position.x < -4 && t.position.x > -8 && t.position.z>17 && t.position.z<19).ToArray();
if(roots.Length!=2) throw new Exception("Expected exact two window bays");
var renderers=roots.SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>()).Distinct().ToArray();
var enabled=renderers.Select(r=>r.enabled).ToArray();
var canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);var canvasEnabled=canvases.Select(c=>c.enabled).ToArray();
var pos=camera.transform.position;var rot=camera.transform.rotation;var fov=camera.fieldOfView;var aspect=camera.aspect;var prior=camera.targetTexture;var active=RenderTexture.active;
var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
var made=new List<UnityEngine.Object>();var clones=new List<MeshRenderer>();
string folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-window-installed",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));Directory.CreateDirectory(folder);
var rows=new List<object>();
void Shot(string name){camera.Render();camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());}
try{
 foreach(var c in canvases)c.enabled=false;
 camera.transform.SetPositionAndRotation(new Vector3(0,1.66f,19),Quaternion.LookRotation(new Vector3(-7,1.6f,6)-new Vector3(0,1.66f,19),Vector3.up));camera.fieldOfView=80;camera.aspect=1920f/1080f;camera.targetTexture=target;
 Shot("installed_1920");
 camera.transform.SetPositionAndRotation(new Vector3(.3f,1.66f,19),Quaternion.LookRotation(new Vector3(-7,1.6f,6)-new Vector3(.3f,1.66f,19),Vector3.up));Shot("installed_offset_1920");
 camera.transform.SetPositionAndRotation(new Vector3(0,1.66f,19),Quaternion.LookRotation(new Vector3(-7,1.6f,6)-new Vector3(0,1.66f,19),Vector3.up));
 camera.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(pixels);
 target=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);camera.targetTexture=target;
 camera.Render();camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"installed_1280.png"),pixels.EncodeToPNG());
 rows.Add(new{installedRootCount=roots.Length,meshes=renderers.Select(r=>new{name=r.name,mesh=r.GetComponent<MeshFilter>().sharedMesh.name,asset=UnityEditor.AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh)}).ToArray()});
}finally{
 foreach(var o in made.AsEnumerable().Reverse())if(o)UnityEngine.Object.DestroyImmediate(o);
 for(int i=0;i<renderers.Length;i++)renderers[i].enabled=enabled[i];for(int i=0;i<canvases.Length;i++)canvases[i].enabled=canvasEnabled[i];
 camera.targetTexture=prior;RenderTexture.active=active;camera.transform.SetPositionAndRotation(pos,rot);camera.fieldOfView=fov;camera.aspect=aspect;UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(pixels);
}
var report=new{folder,rows,restored=true,assetWrites=false};File.WriteAllText(Path.Combine(folder,"receipt.json"),JsonConvert.SerializeObject(report,Formatting.Indented));return report;
