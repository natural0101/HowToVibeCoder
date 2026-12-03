using System.Linq;
using UnityEngine;
using UnityEditor;
if(Application.isPlaying)throw new System.Exception("Expected edit mode");
var chairs=new[]{"TaxelleChair_Left","TaxelleChair_Right"}.Select(GameObject.Find).ToArray();
if(chairs.Any(c=>c.GetComponentInChildren<LODGroup>()==null))throw new System.Exception("Missing LODGroup");
var saved=UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
EditorApplication.delayCall += () => EditorApplication.Exit(0);
return new{saved,chairs=chairs.Select(c=>new{name=c.name,colliders=c.GetComponentsInChildren<Collider>().Length,lods=c.GetComponentInChildren<LODGroup>().GetLODs().Length}).ToArray()};
