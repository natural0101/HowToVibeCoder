#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace HowToVibeCoder.Editor
{
    public static class Floor2CloudChairBuilder
    {
        public static string Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != Floor2SceneBuilder.ScenePath)
                throw new InvalidOperationException("Load Floor2_HR outside Play first.");
            if (Application.isBatchMode) AudioListener.volume = 0f;
            var names=new[]{"office_boucle_chair_LOD0","office_boucle_chair_LOD1","office_boucle_chair_LOD2"};
            var prefabs=names.Select(n=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_Taxelle/"+n+".glb")).ToArray();
            if(prefabs.Any(p=>!p))throw new InvalidOperationException("Missing cloud chair LOD");
            var materials=prefabs.Select(p=>
            {
                var renderers=p.GetComponentsInChildren<Renderer>(true);
                if(renderers.Length!=1 || renderers[0].sharedMaterials.Length!=1 || !renderers[0].sharedMaterial)
                    throw new InvalidOperationException("Expected one chair renderer with its own atlas material: "+p.name);
                return renderers[0].sharedMaterial;
            }).ToArray();
            if(materials.Distinct().Count()!=prefabs.Length)
                throw new InvalidOperationException("Clean chair LODs require separate materials for their independent UV atlases");
            var reception = scene.GetRootGameObjects().SingleOrDefault(go => go.name == "F2_TaxelleReceptionPreview");
            if (!reception) throw new InvalidOperationException("Missing Taxelle reception preview");
            var anchors = new[]{"TaxelleChair_Left","TaxelleChair_Right"}
                .Select(name => reception.transform.Cast<Transform>().SingleOrDefault(child => child.name == name)).ToArray();
            if (anchors.Any(anchor => !anchor || anchor.childCount > 1))
                throw new InvalidOperationException("Expected each reception chair anchor to contain at most one chair");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            try {
                foreach(var anchor in anchors)
                {
                    var previous = anchor.childCount == 0 ? null : anchor.GetChild(0).gameObject;
                    var root=new GameObject("CloudBoucleChair");Undo.RegisterCreatedObjectUndo(root,"Install cloud chair");root.transform.SetParent(anchor,false);root.transform.localPosition=Vector3.up*.02f;
                    var lods=new LOD[3];
                    for(int i=0;i<3;i++)
                    {
                        var go = PrefabUtility.InstantiatePrefab(prefabs[i], scene) as GameObject;
                        if (!go) throw new InvalidOperationException("Cannot instantiate chair LOD: " + prefabs[i].name);
                        Undo.RegisterCreatedObjectUndo(go,"Install chair LOD");go.transform.SetParent(root.transform,false);
                        var renderers=go.GetComponentsInChildren<Renderer>(true);
                        if(renderers.Length!=1)throw new InvalidOperationException("Expected one chair renderer");
                        var bounds = ChairBoundsInAnchor(renderers, anchor);
                        go.transform.localPosition += Vector3.up * (.02f - bounds.min.y);
                        if (i == 0)
                        {
                            var collider = anchor.GetComponents<BoxCollider>().SingleOrDefault();
                            if (!collider) collider = Undo.AddComponent<BoxCollider>(anchor.gameObject);
                            else Undo.RecordObject(collider, "Fit cloud chair collider");
                            collider.center = new Vector3(bounds.center.x, .02f + bounds.extents.y, bounds.center.z);
                            collider.size = bounds.size;
                        }
                        // Each clean_atlas_v9 LOD has independent UVs. Keep its imported material and atlas.
                        lods[i]=new LOD(new[]{.20f,.075f,.012f}[i],renderers);
                    }
                    var group=Undo.AddComponent<LODGroup>(root);group.SetLODs(lods);group.RecalculateBounds();
                    if (previous) Undo.DestroyObjectImmediate(previous);
                }
                Undo.CollapseUndoOperations(undo);return "Two cloud chairs with separate per-LOD materials and atlases; scene not saved";
            }catch{Undo.RevertAllDownToGroup(undo);throw;}
        }

        internal static Bounds ChairBoundsInAnchor(Renderer[] renderers, Transform anchor)
        {
            if (!anchor || renderers == null || renderers.Length == 0)
                throw new InvalidOperationException("Missing chair geometry or anchor");

            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("Missing or inactive chair renderer");
                var local = renderer.localBounds;
                var toAnchor = anchor.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y,
                        (i & 4) == 0 ? local.min.z : local.max.z);
                    var point = toAnchor.MultiplyPoint3x4(corner);
                    if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z))
                        throw new InvalidOperationException("Non-finite chair bounds: " + renderer.name);
                    min = Vector3.Min(min, point);
                    max = Vector3.Max(max, point);
                }
            }
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            if (bounds.size.y < .65f || bounds.size.y > 1.15f)
                throw new InvalidOperationException("Chair must be authored at human scale");
            if (min.x >= max.x || min.z >= max.z || min.x < -.475f || max.x > .475f || min.z < -.475f || max.z > .475f)
                throw new InvalidOperationException("Chair does not fit its reserved footprint");
            return bounds;
        }
    }
}
#endif
