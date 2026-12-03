#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    public static class Floor2PlantDiversityBuilder
    {
        const string ChildName="DistinctOfficePlant";
        public static string Build()
        {
            if(Application.isPlaying || (!string.IsNullOrEmpty(SceneManager.GetActiveScene().path) && SceneManager.GetActiveScene().name!="Floor2_HR"))
                throw new InvalidOperationException("Requires Floor2 edit scene");
            var plants=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t=>t.name=="prop_ficus_tree").OrderBy(t=>t.position.z).ThenBy(t=>t.position.x).ToArray();
            if(plants.Length!=12)throw new InvalidOperationException("Expected exactly twelve authored Floor2 floor plants");
            for(int i=0;i<plants.Length;i++)
            {
                var plant=plants[i];var old=plant.Find(ChildName);
                if(old)Object.DestroyImmediate(old.gameObject);
                var originals=plant.GetComponentsInChildren<Renderer>(true);
                foreach(var r in originals)r.enabled=true;
                var b=originals[0].bounds;foreach(var r in originals.Skip(1))b.Encapsulate(r.bounds);
                if(i%3==0)continue; // Retain a few existing mature trees, not a row of twelve clones.
                string species=i%3==1?"calathea_orbifolia_01":"pachira_aquatica_01";
                var child=Plant(species,new Vector3(plant.position.x,b.min.y,plant.position.z),i%3==1?1.05f:1.65f,(i*67)%360);
                child.transform.SetParent(plant,true);child.name=ChildName;
                foreach(var r in originals)r.enabled=false;
            }
            const string desktopName="F2_DesktopPlants";
            var prior=GameObject.Find(desktopName);if(prior)Object.DestroyImmediate(prior);
            var root=new GameObject(desktopName).transform;
            foreach(var p in new[]{new Vector3(-10.2f,1.025f,4.76f),new Vector3(10.65f,1.025f,2.76f)})
                Plant("potted_plant_04",p,.23f,p.x<0?35:210).transform.SetParent(root,true);
            return "Four ficus, four calathea, four pachira and two desktop haworthia; three LOD levels per new plant";
        }
        static GameObject Plant(string species,Vector3 position,float height,float yaw)
        {
            var go=new GameObject(species);go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            var levels=new LOD[3];Bounds bounds=default;
            var materials=new Dictionary<string,Material>(StringComparer.Ordinal);
            for(int level=0;level<3;level++)
            {
                string path="Assets/Models/OfficePlants/"+species+"_LOD"+level+".glb";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab)throw new FileNotFoundException(path);
                var mesh=(GameObject)PrefabUtility.InstantiatePrefab(prefab);mesh.transform.SetParent(go.transform,false);
                var rs=mesh.GetComponentsInChildren<Renderer>();
                if(level==0)
                {
                    bounds=rs[0].bounds;foreach(var r in rs.Skip(1))bounds.Encapsulate(r.bounds);
                    foreach(var material in rs.SelectMany(r=>r.sharedMaterials).Distinct())
                        materials.Add(material.name,material);
                }
                else foreach(var renderer in rs)
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out var shared)
                        ? shared : throw new InvalidOperationException("Missing LOD0 material for "+species+": "+m.name)).ToArray();
                levels[level]=new LOD(new[]{.16f,.065f,.012f}[level],rs);
            }
            go.transform.localScale=Vector3.one*(height/bounds.size.y);
            var rs0=levels[0].renderers;bounds=rs0[0].bounds;foreach(var r in rs0.Skip(1))bounds.Encapsulate(r.bounds);
            go.transform.position+=Vector3.up*(position.y-bounds.min.y);
            var group=go.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
            return go;
        }
    }
}
#endif
