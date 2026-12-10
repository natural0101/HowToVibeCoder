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
        const string ChairModelPrefix = "Assets/Models/Floor2_Taxelle/office_boucle_chair_LOD";
        static readonly string[] AnchorNames = { "TaxelleChair_Left", "TaxelleChair_Right" };

        public static string Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != Floor2SceneBuilder.ScenePath)
                throw new InvalidOperationException("Load Floor2_HR outside Play first.");
            if (Application.isBatchMode) AudioListener.volume = 0f;
            var prefabs = Enumerable.Range(0, 3)
                .Select(level => AssetDatabase.LoadAssetAtPath<GameObject>(ChairModelPrefix + level + ".glb")).ToArray();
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
            var anchors = AnchorNames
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
                        lods[i]=new LOD(new[]{.20f,.075f,.012f}[i],renderers);
                    }
                    var group=Undo.AddComponent<LODGroup>(root);group.SetLODs(lods);group.RecalculateBounds();
                    if (previous) Undo.DestroyObjectImmediate(previous);
                }
                RefreshInstalledFabric(scene);
                Undo.CollapseUndoOperations(undo);return "Two warm boucle chairs with separate per-LOD atlases; scene not saved";
            }catch{Undo.RevertAllDownToGroup(undo);throw;}
        }

        internal static void RefreshInstalledFabric(Scene scene)
        {
            var reception = scene.GetRootGameObjects().SingleOrDefault(go => go.name == "F2_TaxelleReceptionPreview");
            if (!reception) return;
            foreach (string anchorName in AnchorNames)
            {
                var chair = reception.transform.Find(anchorName + "/CloudBoucleChair");
                if (!chair || !chair.TryGetComponent<LODGroup>(out var group)) continue;
                bool sage = anchorName == AnchorNames[0];
                // Sage loop pile scatters a broader highlight than the denser oatmeal weave.
                Color tint = sage ? new Color(.97f, .98f, .86f) : new Color(1f, .94f, .83f);
                float roughness = sage ? .96f : .81f;
                var lods = group.GetLODs();
                for (int level = 0; level < lods.Length; level++)
                {
                    var renderers = lods[level].renderers;
                    if (renderers.Length != 1 || !renderers[0]) continue;
                    var renderer = renderers[0];
                    if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(renderer) != ChairModelPrefix + level + ".glb") continue;
                    var original = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                    if (!original || original.sharedMaterials.Length != 1 || renderer.sharedMaterials.Length != 1) continue;
                    var source = original.sharedMaterial;
                    var current = renderer.sharedMaterial;
                    string finishName = "Reception boucle " + anchorName + " LOD" + level;
                    var existing = current && current.name == finishName ? current : null;
                    // Copy this LOD's own atlas; overriding the prefab slot persists the finish in the scene.
                    var fabric = WarmFabric(source, tint, roughness, existing);
                    if (fabric == current) continue;
                    fabric.name = finishName;
                    Undo.RegisterCreatedObjectUndo(fabric, "Warm chair upholstery");
                    Undo.RecordObject(renderer, "Warm chair upholstery");
                    renderer.sharedMaterial = fabric;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
        }

        internal static Material WarmFabric(Material source, Color tint, float roughness, Material existing = null)
        {
            DepartmentWallMaterialBuilder.RequirePbr(source, "Floor 2 upholstery");
            bool gltf = DepartmentWallMaterialBuilder.UsesGltfPbr(source);
            string color = gltf ? "baseColorFactor" : "_BaseColor";
            string finish = gltf ? "roughnessFactor" : "_Smoothness";
            // Only reuse a scene-owned copy; an imported material must never change on rebake.
            string path = existing ? AssetDatabase.GetAssetPath(existing) : null;
            bool reuse = existing && existing != source && (string.IsNullOrEmpty(path) || path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase));
            Material fabric;
            if (reuse)
            {
                fabric = existing;
                Undo.RecordObject(fabric, "Refresh chair upholstery");
                if (fabric.shader != source.shader) fabric.shader = source.shader;
                fabric.CopyPropertiesFromMaterial(source);
            }
            else fabric = new Material(source) { name = source.name };
            tint.a = 1f;
            fabric.SetColor(color, source.GetColor(color) * tint);
            fabric.SetFloat(finish, gltf ? roughness : 1f - roughness);
            return fabric;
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
