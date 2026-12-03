using UnityEngine;
using UnityEditor;
AssetDatabase.ImportAsset("Assets/Models/Floor2_Taxelle/f2_taxelle_boucle_chair_CAD.glb",ImportAssetOptions.ForceSynchronousImport);
var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_Taxelle/f2_taxelle_boucle_chair_CAD.glb");
foreach(var name in new[]{"TaxelleChair_Left","TaxelleChair_Right"}) {
var anchor=GameObject.Find(name);
var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
go.transform.SetParent(anchor.transform,false);go.transform.localPosition=Vector3.up*.02f;
}
return true;
