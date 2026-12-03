using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
if(Application.isPlaying)throw new System.Exception("Edit mode required");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var groups=Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(g=>g.name=="DistinctOfficePlant"||g.name=="potted_plant_04").ToArray();
if(groups.Length!=10)throw new System.Exception("Plant count");
foreach(float z in new[]{-5f,0f,5f,10f,15f,18f}){
var collisions=Physics.OverlapCapsule(new Vector3(0,.4f,z),new Vector3(0,1.4f,z),.35f,~0,QueryTriggerInteraction.Ignore);
if(collisions.Any(c=>c.transform.root.name=="F2_TaxelleReceptionPreview"))throw new System.Exception("Blocked corridor");
}
if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Scene save failed");
return new {saved=scene.path,plants=groups.Length};
