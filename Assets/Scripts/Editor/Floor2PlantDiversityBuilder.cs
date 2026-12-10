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
            var scene=SceneManager.GetActiveScene();
            bool isFloor2=string.IsNullOrEmpty(scene.path)
                ? scene.GetRootGameObjects().Any(g=>g.name=="Floor2_HR_Architecture")
                : scene.path==Floor2SceneBuilder.ScenePath;
            if(Application.isPlaying || !isFloor2)
                throw new InvalidOperationException("Requires Floor2 edit scene");
            if (Application.isBatchMode) AudioListener.volume = 0f;
            var plants=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t=>t.gameObject.scene==scene && t.name=="prop_ficus_tree").OrderBy(t=>t.position.z).ThenBy(t=>t.position.x).ToArray();
            if(plants.Length!=12)throw new InvalidOperationException("Expected exactly twelve authored Floor2 floor plants");
            const string desktopName="F2_DesktopPlants";
            var prior=scene.GetRootGameObjects().SingleOrDefault(g=>g.name==desktopName);
            var root=new GameObject(desktopName).transform;
            var replacements=new GameObject[plants.Length];
            var originals=new Renderer[plants.Length][];
            try
            {
                // Stage every LOD before removing an existing plant or hiding its source renderers.
                for(int i=0;i<plants.Length;i++)
                {
                    var plant=plants[i];
                    var old=plant.Find(ChildName);
                    originals[i]=plant.GetComponentsInChildren<Renderer>(true)
                        .Where(r=>!old || !r.transform.IsChildOf(old)).ToArray();
                    var bounds=PlantBounds(originals[i],plant.name);
                    if(i%3==0)continue; // Retain four existing mature trees.
                    string species=i%3==1?"calathea_orbifolia_01":"pachira_aquatica_01";
                    var foot=new Vector3(plant.position.x,bounds.min.y,plant.position.z);
                    replacements[i]=Plant(root,species,foot,i%3==1?1.05f:1.65f,(i*67)%360);
                }
                foreach(var p in new[]{new Vector3(-10.2f,1.025f,4.76f),new Vector3(10.65f,1.025f,2.76f)})
                    Plant(root,"potted_plant_04",p,.23f,p.x<0?35:210);
            }
            catch { Object.DestroyImmediate(root.gameObject);throw; }
            for(int i=0;i<plants.Length;i++)
            {
                var old=plants[i].Find(ChildName);
                if(old)Object.DestroyImmediate(old.gameObject);
                var child=replacements[i];
                if(child){child.transform.SetParent(plants[i],true);child.name=ChildName;}
                foreach(var r in originals[i])r.enabled=!child;
            }
            if(prior)Object.DestroyImmediate(prior);
            return "Four ficus, eight clustered floor plants in ribbed ceramic and two desktop haworthia; three LOD levels per new plant";
        }
        static GameObject Plant(Transform staging,string species,Vector3 position,float height,float yaw)
        {
            var go=new GameObject(species);
            go.transform.SetParent(staging,false);
            go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            var levels=new LOD[3];Bounds bounds=default;
            var materials=new Dictionary<string,Material>(StringComparer.Ordinal);
            for(int level=0;level<3;level++)
            {
                string path="Assets/Models/OfficePlants/"+species+"_LOD"+level+".glb";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab)throw new FileNotFoundException(path);
                var mesh=(GameObject)PrefabUtility.InstantiatePrefab(prefab,staging.gameObject.scene);
                if(!mesh)throw new InvalidOperationException("Could not instantiate "+path);
                mesh.transform.SetParent(go.transform,false);
                var rs=mesh.GetComponentsInChildren<Renderer>();
                var levelBounds=PlantBounds(rs,path);
                if(rs.Any(r=>r.sharedMaterials.Length==0 || r.sharedMaterials.Any(m=>!m)))
                    throw new InvalidOperationException("Missing plant material: "+path);
                if(level==0)
                {
                    bounds=levelBounds;
                    foreach(var material in rs.SelectMany(r=>r.sharedMaterials).Distinct())
                        materials.Add(material.name,material);
                }
                else foreach(var renderer in rs)
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out var shared)
                        ? shared : throw new InvalidOperationException("Missing LOD0 material for "+species+": "+m.name)).ToArray();
                if (species != "potted_plant_04")
                    rs = DressFloorPlant(rs, species, level);
                levels[level]=new LOD(new[]{.16f,.065f,.012f}[level],rs);
            }
            go.transform.localScale=Vector3.one*(height/bounds.size.y);
            bounds=PlantBounds(levels[0].renderers,species);
            go.transform.position+=Vector3.up*(position.y-bounds.min.y);
            var group=go.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
            return go;
        }

        static Renderer[] DressFloorPlant(Renderer[] source, string species, int level)
        {
            var dressed = new List<Renderer>(source);
            var pot = source.Single(r => r.sharedMaterial.name == "MatteCeramic");
            var potBounds = pot.localBounds;
            float radius = potBounds.extents.x;

            // The authored vessels flare from .78 to 1.0 of the lip radius. Compress
            // copies of that hollow profile into raised throwing rings; leave the soil open.
            if (level == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    float band = .16f + .18f * i;
                    var rib = Object.Instantiate(pot, pot.transform.parent, false);
                    rib.name = "Ceramic throwing ring " + (i + 1);
                    float width = Mathf.Lerp(.78f, 1f, band) + .038f;
                    rib.transform.localScale = Vector3.Scale(pot.transform.localScale, new Vector3(width, .055f, width));
                    rib.transform.localPosition += Vector3.up * (band * potBounds.size.y);
                    dressed.Add(rib);
                }
            }

            // Calathea spreads in low fans; pachira gets one shorter companion trunk.
            // Bark and leaves share their source pivot, so each copied crown stays joined.
            bool calathea = species == "calathea_orbifolia_01";
            foreach (var shoot in source.Where(r => r.sharedMaterial.name.StartsWith(species, StringComparison.Ordinal)))
            {
                for (int i = 0; i < (calathea ? 2 : 1); i++)
                {
                    var crown = Object.Instantiate(shoot, shoot.transform.parent, false);
                    crown.name = shoot.name + " side shoot " + (i + 1);
                    var twist = Quaternion.Euler(0, i == 0 ? 138f : -102f, 0);
                    crown.transform.localPosition += twist * Vector3.forward * (.39f * radius);
                    crown.transform.localRotation = twist * shoot.transform.localRotation;
                    crown.transform.localScale *= i == 0 ? .73f : .52f;
                    dressed.Add(crown);
                }
            }
            return dressed.ToArray();
        }

        static Bounds PlantBounds(Renderer[] renderers,string source)
        {
            if(renderers.Length==0)throw new InvalidOperationException("Missing plant geometry: "+source);
            // A previous build may have disabled the originals. Measure without re-enabling them.
            var worldMin = Vector3.positiveInfinity;
            var worldMax = Vector3.negativeInfinity;
            foreach (var renderer in renderers)
            {
                var local = renderer.localBounds;
                var min = local.min;
                var max = local.max;
                var toWorld = renderer.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? min.x : max.x,
                        (i & 2) == 0 ? min.y : max.y,
                        (i & 4) == 0 ? min.z : max.z);
                    var world = toWorld.MultiplyPoint3x4(corner);
                    if (!Finite(world)) throw new InvalidOperationException("Invalid plant bounds: " + source);
                    worldMin = Vector3.Min(worldMin, world);
                    worldMax = Vector3.Max(worldMax, world);
                }
            }
            var bounds = new Bounds();
            bounds.SetMinMax(worldMin, worldMax);
            if(!float.IsFinite(bounds.size.y) || bounds.size.y<.0001f)
                throw new InvalidOperationException("Unusable plant height: "+source);
            return bounds;
        }

        static bool Finite(Vector3 v)=>float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
#endif
