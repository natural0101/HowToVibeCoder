#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace HowToVibeCoder.Editor
{
    public static class Floor2CloudChairBuilder
    {
        public static string Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Edit mode required");
            var names=new[]{"office_boucle_chair_LOD0","office_boucle_chair_LOD1_geometry","office_boucle_chair_LOD2_geometry"};
            var prefabs=names.Select(n=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_Taxelle/"+n+".glb")).ToArray();
            if(prefabs.Any(p=>!p))throw new InvalidOperationException("Missing cloud chair LOD");
            var anchors=new[]{"TaxelleChair_Left","TaxelleChair_Right"}.Select(GameObject.Find).ToArray();
            if(anchors.Any(a=>!a))throw new InvalidOperationException("Missing reception chair anchor");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            try {
                foreach(var anchor in anchors)
                {
                    foreach(Transform child in anchor.transform.Cast<Transform>().ToArray())Undo.DestroyObjectImmediate(child.gameObject);
                    var root=new GameObject("CloudBoucleChair");Undo.RegisterCreatedObjectUndo(root,"Install cloud chair");root.transform.SetParent(anchor.transform,false);root.transform.localPosition=Vector3.up*.02f;
                    var lods=new LOD[3];Material[] shared=null;
                    for(int i=0;i<3;i++)
                    {
                        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[i]);Undo.RegisterCreatedObjectUndo(go,"Install chair LOD");go.transform.SetParent(root.transform,false);
                        var renderers=go.GetComponentsInChildren<Renderer>();
                        if(renderers.Length!=1)throw new InvalidOperationException("Expected one chair renderer");
                        if(i==0)shared=renderers[0].sharedMaterials;else renderers[0].sharedMaterials=shared;
                        lods[i]=new LOD(new[]{.20f,.075f,.012f}[i],renderers);
                    }
                    var group=Undo.AddComponent<LODGroup>(root);group.SetLODs(lods);group.RecalculateBounds();
                }
                Undo.CollapseUndoOperations(undo);return "Two cloud chairs with shared-material 30k/10k/4k LODs; scene not saved";
            }catch{Undo.RevertAllDownToGroup(undo);throw;}
        }
    }
}
#endif
