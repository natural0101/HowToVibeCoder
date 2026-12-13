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
            var finishes = new PlantFinishes();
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
                    replacements[i]=Plant(root,species,foot,i%3==1?1.05f:1.65f,(i*67)%360,finishes);
                }
                foreach(var p in new[]{new Vector3(-10.2f,1.025f,4.76f),new Vector3(10.65f,1.025f,2.76f)})
                    Plant(root,"potted_plant_04",p,.23f,p.x<0?35:210,finishes);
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
        internal static GameObject Plant(Transform staging,string species,Vector3 position,float height,float yaw,PlantFinishes finishes)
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
                    rs = DressFloorPlant(rs, species, level, finishes);
                levels[level]=new LOD(new[]{.16f,.065f,.012f}[level],rs);
            }
            go.transform.localScale=Vector3.one*(height/bounds.size.y);
            bounds=PlantBounds(levels[0].renderers,species);
            go.transform.position+=Vector3.up*(position.y-bounds.min.y);
            var group=go.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
            return go;
        }

        static Renderer[] DressFloorPlant(Renderer[] source, string species, int level, PlantFinishes finishes)
        {
            var dressed = new List<Renderer>(source);
            var pot = source.Single(r => r.sharedMaterial.name == "MatteCeramic");
            var soil = source.Single(r => r.sharedMaterial.name == "DarkSoil");
            finishes.DressSoil(soil, species == "calathea_orbifolia_01");
            var potBounds = pot.localBounds;
            float radius = potBounds.extents.x;

            // The authored vessels flare from .78 to 1.0 of the lip radius. Compress
            // copies of that hollow profile into raised throwing rings; leave the soil open.
            if (level == 0)
            {
                dressed.Add(finishes.AddPebbles(soil));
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
                    if (calathea || shoot.sharedMaterial.name == species + "_leaves")
                        finishes.DressNewLeaves(crown, calathea, i);
                    dressed.Add(crown);
                }
            }
            return dressed.ToArray();
        }

        // Build-local shared resources: saved with the scene, never written into imported GLBs.
        internal sealed class PlantFinishes
        {
            readonly Dictionary<(Material, int), Material> leafMaterials = new Dictionary<(Material, int), Material>();
            readonly Dictionary<Mesh, Mesh> leafMeshes = new Dictionary<Mesh, Mesh>();
            readonly Dictionary<Material, Material> soilMaterials = new Dictionary<Material, Material>();
            Texture2D soilGrain;
            Material gravel;
            Mesh stones;

            public void DressNewLeaves(Renderer crown, bool calathea, int shoot)
            {
                var source = crown.sharedMaterial;
                var filter = crown.GetComponent<MeshFilter>();
                var imported = filter.sharedMesh;
                if (!leafMeshes.TryGetValue(imported, out var mesh))
                {
                    // glTFast stores the atlas UV flip in the material. SpeedTree samples UV0 directly.
                    mesh = Object.Instantiate(imported);
                    mesh.name = imported.name + " leaf cutout";
                    var uv = mesh.uv;
                    var scale = source.GetTextureScale("baseColorTexture");
                    var offset = source.GetTextureOffset("baseColorTexture");
                    for (int i = 0; i < uv.Length; i++)
                        uv[i] = Vector2.Scale(uv[i], scale) + offset;
                    mesh.uv = uv;
                    mesh.RecalculateTangents();
                    // This is a fixed mesh LOD, not a SpeedTree morph target.
                    mesh.SetUVs(2, new List<Vector3>(mesh.vertices));
                    // SpeedTree reads vertex red as AO and alpha as coverage; the source has neither.
                    mesh.colors32 = Enumerable.Repeat(new Color32(255,255,255,255), mesh.vertexCount).ToArray();
                    leafMeshes.Add(imported, mesh);
                }
                if (!leafMaterials.TryGetValue((source, shoot), out var leaf))
                {
                    const string shaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/Nature/SpeedTree8.shader";
                    var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
                    if (!shader) throw new FileNotFoundException(shaderPath);
                    leaf = new Material(shader) { name = source.name + " new growth " + shoot, doubleSidedGI = true };
                    var atlas = source.GetTexture("baseColorTexture");
                    leaf.SetTexture("_MainTex", atlas);
                    leaf.SetTexture("_BumpMap", source.GetTexture("normalTexture"));
                    leaf.SetTexture("_SubsurfaceTex", atlas);
                    leaf.SetFloat("_NormalMapKwToggle", 1f);
                    leaf.SetFloat("_SubsurfaceKwToggle", 1f);
                    leaf.EnableKeyword("EFFECT_BUMP");
                    leaf.EnableKeyword("EFFECT_SUBSURFACE");
                    leaf.EnableKeyword("_WINDQUALITY_NONE");
                    leaf.SetInt("_TwoSided", (int)UnityEngine.Rendering.CullMode.Off);
                    leaf.SetFloat("_Glossiness", calathea ? .30f : .39f);
                    float cutoff = source.GetFloat("alphaCutoff");
                    // SpeedTree clips at 1/3; scale coverage to preserve the original cutout.
                    float coverage = cutoff > 0f ? Mathf.Min(1f, (1f / 3f) / cutoff) : 1f;
                    leaf.SetColor("_Color", new Color(.98f, 1f, calathea ? .92f : .96f, coverage));
                    Color transmitted = calathea
                        ? Color.Lerp(new Color(.54f,.66f,.30f), new Color(.72f,.72f,.36f), shoot)
                        : new Color(.40f,.69f,.37f);
                    leaf.SetColor("_SubsurfaceColor", transmitted);
                    leaf.SetFloat("_SubsurfaceIndirect", .17f);
                    leafMaterials.Add((source, shoot), leaf);
                }
                filter.sharedMesh = mesh;
                crown.sharedMaterial = leaf;
                if (PrefabUtility.IsPartOfPrefabInstance(crown))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(crown);
                }
            }

            public void DressSoil(Renderer soil, bool calathea)
            {
                var source = soil.sharedMaterial;
                if (!soilMaterials.TryGetValue(source, out var mix))
                {
                    if (!soilGrain)
                    {
                        const int size = 64;
                        var pixels = new Color32[size * size];
                        var random = new System.Random(814);
                        for (int i = 0; i < pixels.Length; i++)
                        {
                            byte tone = (byte)random.Next(155, 242);
                            pixels[i] = new Color32(tone, tone, tone, 255);
                        }
                        soilGrain = new Texture2D(size, size, TextureFormat.RGBA32, true)
                            { name = "Potting mix grain", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat };
                        soilGrain.SetPixels32(pixels);
                        soilGrain.Apply(true, false);
                    }
                    mix = new Material(source) { name = calathea ? "Moist potting mix" : "Sandy potting mix" };
                    mix.SetTexture("baseColorTexture", soilGrain);
                    mix.SetColor("baseColorFactor", calathea ? new Color(.30f,.22f,.16f) : new Color(.40f,.32f,.24f));
                    mix.SetFloat("roughnessFactor", calathea ? .82f : .96f);
                    soilMaterials.Add(source, mix);
                }
                soil.sharedMaterial = mix;
                PrefabUtility.RecordPrefabInstancePropertyModifications(soil);
            }

            public Renderer AddPebbles(Renderer soil)
            {
                if (!gravel)
                {
                    gravel = new Material(soil.sharedMaterial) { name = "Washed river gravel" };
                    gravel.SetTexture("baseColorTexture", null);
                    gravel.SetColor("baseColorFactor", new Color(.55f,.49f,.42f));
                    gravel.SetFloat("roughnessFactor", .79f);
                    stones = PebbleScatter();
                }
                var bed = soil.localBounds;
                var detail = new GameObject("River pebbles in exposed soil");
                detail.transform.SetParent(soil.transform, false);
                detail.transform.localPosition = new Vector3(bed.center.x, bed.max.y, bed.center.z);
                detail.transform.localScale = new Vector3(bed.extents.x, bed.extents.x, bed.extents.z);
                detail.AddComponent<MeshFilter>().sharedMesh = stones;
                var renderer = detail.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = gravel;
                return renderer;
            }

            static Mesh PebbleScatter()
            {
                var vertices = new List<Vector3>();
                var colors = new List<Color32>();
                var triangles = new List<int>();
                var random = new System.Random(2719);
                // Distribute stones away from the stem flare and keep exposed patches of soil.
                for (int i = 0; i < 19; i++)
                {
                    float angle = i * 2.39996f;
                    float radius = Mathf.Lerp(.34f, .84f, (float)random.NextDouble());
                    var center = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    float width = Mathf.Lerp(.047f, .088f, (float)random.NextDouble());
                    float turn = (float)random.NextDouble() * Mathf.PI;
                    var longAxis = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * width;
                    var shortAxis = new Vector3(-longAxis.z, 0f, longAxis.x) * .68f;
                    byte tone = (byte)random.Next(105, 241);
                    var color = new Color32(tone, tone, tone, 255);
                    int start = vertices.Count;
                    vertices.Add(center + Vector3.up * (.44f * width) + shortAxis * .13f);
                    colors.Add(color);
                    const int sides = 7;
                    for (int j = 0; j < sides; j++)
                    {
                        float a = j * (2f * Mathf.PI / sides);
                        var edge = longAxis * Mathf.Cos(a) + shortAxis * Mathf.Sin(a);
                        vertices.Add(center + edge * .66f + Vector3.up * (.30f * width));
                        vertices.Add(center + edge - Vector3.up * (.07f * width));
                        colors.Add(color);
                        colors.Add(color);
                        int upper = start + 1 + j * 2;
                        int next = start + 1 + ((j + 1) % sides) * 2;
                        triangles.AddRange(new[] { start, next, upper, upper, next, next + 1, upper, next + 1, upper + 1 });
                    }
                }
                var mesh = new Mesh { name = "Loose river gravel" };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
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
