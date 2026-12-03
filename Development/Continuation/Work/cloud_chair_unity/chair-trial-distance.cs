using System;
using System.IO;
using System.Linq;
using UnityEngine;
var root=GameObject.Find("TaxelleChair_Left");
var group=root.GetComponentInChildren<LODGroup>();
var lods=group.GetLODs();
var bounds=lods[0].renderers[0].bounds;
var go=new GameObject("TemporaryChairReviewCamera");
var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
var rt=new RenderTexture(1280,960,24);var pixels=new Texture2D(1280,960,TextureFormat.RGB24,false);var old=RenderTexture.active;
var folder=Path.Combine(Path.GetTempPath(),"teamon-codex-artifacts","vibecoder-chair-unity-v9");Directory.CreateDirectory(folder);
try {
cam.targetTexture=rt;cam.aspect=1280f/960f;cam.fieldOfView=45;
cam.transform.position=bounds.center+new Vector3(1.3f,.65f,1.4f);
cam.transform.rotation=Quaternion.LookRotation(bounds.center-cam.transform.position);
for(int i=0;i<3;i++){group.ForceLOD(-1);cam.transform.position=bounds.center+new Vector3(1.3f,.65f,1.4f)*(new[]{2f,4f,6f}[i]);cam.transform.rotation=Quaternion.LookRotation(bounds.center-cam.transform.position);cam.Render();cam.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1280,960),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"distance"+i+".png"),pixels.EncodeToPNG());}
}finally{group.ForceLOD(-1);RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);}
return new {folder,center=new[]{bounds.center.x,bounds.center.y,bounds.center.z},size=new[]{bounds.size.x,bounds.size.y,bounds.size.z},materials=lods.Select(l=>l.renderers[0].sharedMaterial.name).ToArray()};
