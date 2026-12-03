using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
var old=GameObject.Find("Coffee_Machine_Station");
if(!old)throw new Exception("Missing original coffee station");
var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_coffee_machine.glb");
var fresh=(GameObject)PrefabUtility.InstantiatePrefab(asset,old.transform.parent);
fresh.name=old.name;fresh.transform.SetPositionAndRotation(old.transform.position,old.transform.rotation);
fresh.transform.localScale=old.transform.localScale;
foreach(var component in old.GetComponents<Component>())
{
 if(component is Transform)continue;
 if(component is Collider || component.GetType().Name=="InteractableStation")
 {UnityEditorInternal.ComponentUtility.CopyComponent(component);UnityEditorInternal.ComponentUtility.PasteComponentAsNew(fresh);}
}
UnityEngine.Object.DestroyImmediate(old);
EditorSceneManager.MarkSceneDirty(fresh.scene);EditorSceneManager.SaveScene(fresh.scene);
return new {name=fresh.name,renderers=fresh.GetComponentsInChildren<Renderer>().Length};
