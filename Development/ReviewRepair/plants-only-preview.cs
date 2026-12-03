using System.Linq;
using UnityEngine;
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
var result=HowToVibeCoder.Editor.Floor2PlantDiversityBuilder.Build();
var groups=Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(g=>g.name=="DistinctOfficePlant"||g.name=="potted_plant_04").ToArray();
foreach(var group in groups){
var lods=group.GetLODs();var materials=lods[0].renderers.SelectMany(r=>r.sharedMaterials).ToHashSet();
if(lods.Skip(1).SelectMany(l=>l.renderers).SelectMany(r=>r.sharedMaterials).Any(m=>!materials.Contains(m)))throw new System.Exception("Duplicated LOD material");
}
return new {result,verifiedSharedMaterialGroups=groups.Length};
