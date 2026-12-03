using System.Linq;
using UnityEngine;
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
var root=GameObject.Find("F2_TaxelleReceptionPreview");if(!root)throw new System.Exception("Missing reception");
var renderers=root.GetComponentsInChildren<Renderer>();
if(renderers.Any(r=>r.sharedMaterials.Any(m=>!m||!m.shader)))throw new System.Exception("Missing reception material");
var groups=Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(g=>g.name=="DistinctOfficePlant"||g.name=="potted_plant_04").ToArray();
if(groups.Length!=10)throw new System.Exception("Plant count");
foreach(var group in groups){var lods=group.GetLODs();var materials=lods[0].renderers.SelectMany(r=>r.sharedMaterials).ToHashSet();if(lods.Skip(1).SelectMany(l=>l.renderers).SelectMany(r=>r.sharedMaterials).Any(m=>!materials.Contains(m)))throw new System.Exception("LOD materials not shared");}
var fill=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Single(l=>Vector3.Distance(l.transform.position,new Vector3(-6,2.6f,6))<.05f);
return new {receptionRenderers=renderers.Length,plantGroups=groups.Length,fill=fill.intensity};
