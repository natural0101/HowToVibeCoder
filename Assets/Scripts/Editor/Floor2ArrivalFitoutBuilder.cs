#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Lift landing, reception and waiting furniture. No quest/route changes.</summary>
    public static class Floor2ArrivalFitoutBuilder
    {
        const string RootName = "F2_ArrivalAndWaiting";
        const string MaterialFolder = "Assets/Materials/Floor2Arrival";
        const string MeshPath = MaterialFolder + "/CirculationCarpet.asset";
        static Transform root;

        public static string Build()
        {
            var scene = SceneManager.GetActiveScene();
            var sceneRoots = scene.GetRootGameObjects();
            bool newFloor = string.IsNullOrEmpty(scene.path) && sceneRoots.Any(go => go.name == "Floor2_HR_Architecture");
            if (Application.isPlaying || (scene.path != Floor2SceneBuilder.ScenePath && !newFloor))
                throw new InvalidOperationException("Requires Floor2_HR outside Play");
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }
            var old = sceneRoots.SingleOrDefault(go => go.name == RootName);
            var runner = sceneRoots.FirstOrDefault(go => go.name == "F2_Stanley_CorridorRunner");
            var runnerSurface = runner ? runner.transform.Find("CorridorRunner_PBR") : null;
            root = new GameObject(RootName).transform;
            try
            {
                var architecture = sceneRoots.Single(go => go.name == "Floor2_HR_Architecture");
                var landing = architecture.transform.Cast<Transform>().Single(t =>
                    t.name == "elevator_lobby_facade_floor2" && t.position.z > 0);
                BuildLiftBay(landing);
                // Existing benches face these tables; the middle 4 m remains a continuous route.
                foreach (int side in new[] { -1, 1 })
                {
                    WaitingTable(side, 14f);
                    WaitingTable(side, 4.6f);
                    var coat = Model("Environment/prop_coat_rack",new Vector3(side*3.48f,0,16.35f),0,1.65f);
                    Solid(coat);
                }
                Floor2TaxelleReceptionPreview.BuildDeskProps(root);
                // Preserve the saved reception preview: its original waiting table and laptop are hidden.
                var laptop = Model("Floor2_CAD/f2_laptop",new Vector3(-6.55f,.435f,13.2f),105);
                var previousLaptop = old ? old.transform.Find(laptop.name) : null;
                if (previousLaptop) laptop.SetActive(previousLaptop.gameObject.activeSelf);
                // The later PBR pass replaces the mosaic. Do not layer it back under the runner.
                if (!runnerSurface || !runnerSurface.gameObject.activeInHierarchy ||
                    !runnerSurface.TryGetComponent<Renderer>(out var renderer) || !renderer.enabled)
                    BuildCarpet();
                // These seats belong to other scene roots; roll back their overrides if the fitout fails.
                Undo.IncrementCurrentGroup();
                int upholsteryUndo = Undo.GetCurrentGroup();
                try
                {
                    DressLoungeUpholstery(sceneRoots);
                    Floor2CloudChairBuilder.RefreshInstalledFabric(scene);
                    Undo.CollapseUndoOperations(upholsteryUndo);
                }
                catch { Undo.RevertAllDownToGroup(upholsteryUndo); throw; }
                if (old)
                {
                    root.gameObject.SetActive(old.activeSelf);
                    Object.DestroyImmediate(old);
                }
                return "Arrival fitout: stone lift landing, brass-trimmed returns, reception props and four waiting tables";
            }
            catch { Object.DestroyImmediate(root.gameObject); throw; }
            finally { root = null; }
        }

        static void BuildLiftBay(Transform portal)
        {
            var bay = new GameObject("ArrivalLiftBay").transform;
            bay.SetParent(root, false);
            bay.SetPositionAndRotation(portal.position, portal.rotation);
            var stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/travertine_honed.mat");
            var brass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PBR_2026/PBR_SatinBrass.mat");
            var walnut = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PBR_2026/PBR_ConferenceWalnut.mat");
            if (!stone || !brass || !walnut) throw new InvalidOperationException("Missing lift landing finishes");

            // Six fitted stone slabs between the facade sill and the runner at world Z=18.
            for (int column = -1; column <= 1; column++)
                for (int row = 0; row < 2; row++)
                    BayPart(bay, "LandingSlab", new Vector3(column * 2.2f, .006f, 1.77f + row * 1.94f),
                        new Vector3(2.196f, .014f, 1.936f), stone);
            BayPart(bay, "CarpetTransition", new Vector3(0, .007f, 4.689f), new Vector3(6.6f, .014f, .022f), brass);

            // Splay the returns from the outer jambs into the perimeter glazing, behind the public aisle.
            foreach (int side in new[] { -1, 1 })
            {
                var wall = new GameObject("PanelledReturn").transform;
                wall.SetParent(bay, false);
                wall.localPosition = new Vector3(side * 5.26f, 0, -.605f);
                wall.localRotation = Quaternion.Euler(0, side * 43f, 0);
                BayPart(wall, "StoneBacking", new Vector3(0, 1.81f, 0), new Vector3(1.96f, 3.62f, .14f), stone, true);
                BayPart(wall, "WalnutWainscot", new Vector3(0, .61f, .077f), new Vector3(1.96f, .90f, .026f), walnut);
                BayPart(wall, "StoneSkirting", new Vector3(0, .08f, .018f), new Vector3(1.96f, .16f, .19f), stone);
                BayPart(wall, "DadoCap", new Vector3(0, 1.085f, .084f), new Vector3(1.96f, .05f, .078f), brass);
                // A flush picture-frame moulding on the upper field, not a second sign or light.
                foreach (float x in new[] { -.79f, .79f })
                    BayPart(wall, "PanelStile", new Vector3(x, 2.335f, .077f), new Vector3(.026f, 2.03f, .026f), brass);
                foreach (float y in new[] { 1.333f, 3.337f })
                    BayPart(wall, "PanelRail", new Vector3(0, y, .077f), new Vector3(1.554f, .026f, .026f), brass);
            }
        }

        static void BayPart(Transform parent, string name, Vector3 center, Vector3 size, Material finish, bool solid = false)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = center;
            part.transform.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = finish;
            if (!solid) Object.DestroyImmediate(part.GetComponent<BoxCollider>());
        }

        static void WaitingTable(int side,float z)
        {
            var table=Model("Floor2_CAD/f2_low_table",new Vector3(side*2.58f,0,z),90);
            table.transform.localScale=new Vector3(.65f,1,.65f);
            var bounds=BoundsOf(table); Solid(table);
            // Documents are laid on a physical table, not a floating UI panel.
            var documents=Model("Floor1_AAA/Arch_Detail/intake_folders",
                new Vector3(side*2.58f,bounds.max.y,z+.15f),side<0?100:280);
            documents.transform.localScale=Vector3.one*.70f;
            Ground(documents,bounds.max.y+.002f);
        }

        static void DressLoungeUpholstery(GameObject[] sceneRoots)
        {
            var props = sceneRoots.FirstOrDefault(go => go.name == "Floor2_HR_Props");
            if (!props) return;
            var seats = props.GetComponentsInChildren<Transform>(true);
            // The CAD bouclé has tileable yarn roughness, not a chair-specific colour atlas.
            const string sample = "Assets/Models/Floor2_Taxelle/f2_taxelle_boucle_chair_CAD.glb";
            var boucle = AssetDatabase.LoadAllAssetsAtPath(sample).OfType<Material>()
                .Single(m => m.name == "Taxelle sage boucle wool");
            const string roughnessMap = "metallicRoughnessTexture";
            var yarn = boucle.GetTexture(roughnessMap);
            if (!yarn) throw new InvalidOperationException("Missing Taxelle yarn roughness map");
            Dress("f2_lounge_sofa", "Sage acoustic textile", new Color(1f, .97f, .89f), .91f);
            Dress("f2_beanbag", "Oat wool upholstery", new Color(1f, .96f, .88f), .97f);

            void Dress(string model, string cloth, Color tint, float roughness)
            {
                string path = "Assets/Models/Floor2_CAD/" + model + ".glb";
                var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Single(m => m.name == cloth);
                string finishName = "F2 lounge / " + cloth;
                bool IsSceneFinish(Material m) => m && m.name == finishName &&
                    (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m)) || AssetDatabase.GetAssetPath(m) == props.scene.path);
                bool IsUpholstery(Material m) => m == source || IsSceneFinish(m);

                var cushions = seats.Where(t => t.name == model)
                    .SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)).Distinct()
                    .Select(r => (renderer: r, slots: r.sharedMaterials))
                    .Where(pair => pair.slots.Any(IsUpholstery)).ToArray();
                if (cushions.Length == 0) return;

                var existing = cushions.SelectMany(pair => pair.slots).FirstOrDefault(IsSceneFinish);
                var fabric = Floor2CloudChairBuilder.WarmFabric(source, tint, roughness, existing);
                fabric.name = finishName;
                fabric.SetTexture(roughnessMap, yarn);
                if (fabric != existing) Undo.RegisterCreatedObjectUndo(fabric, "Dress lounge upholstery");
                foreach (var (renderer, slots) in cushions)
                {
                    if (!slots.Any(m => m != fabric && IsUpholstery(m))) continue;
                    Undo.RecordObject(renderer, "Dress lounge upholstery");
                    for (int i = 0; i < slots.Length; i++)
                        if (IsUpholstery(slots[i])) slots[i] = fabric;
                    renderer.sharedMaterials = slots;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
        }

        static GameObject Model(string name,Vector3 position,float yaw=0,float height=0)
        {
            string path="Assets/Models/"+name+".glb";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab)throw new FileNotFoundException(path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(root,false);
            go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            if(height>0)
            {
                float authoredHeight=BoundsOf(go).size.y;
                if (!(authoredHeight > 0) || float.IsInfinity(authoredHeight))
                    throw new InvalidOperationException($"Invalid model height: {path}");
                go.transform.localScale*=height/authoredHeight;
            }
            Ground(go,position.y);
            return go;
        }
        static Bounds BoundsOf(GameObject go)
        {
            var rs=go.GetComponentsInChildren<Renderer>();
            if(rs.Length==0)throw new InvalidOperationException("Missing model renderer");
            var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static void Ground(GameObject go,float y) { go.transform.position+=Vector3.up*(y-BoundsOf(go).min.y); }
        static void Solid(GameObject go)
        {
            var b=BoundsOf(go);
            if (b.min.x < 2f && b.max.x > -2f)
                throw new InvalidOperationException($"{go.name} at {b.center} intrudes into the four-metre arrival route");
            var child=new GameObject("FurnitureCollision");child.transform.SetParent(root,false);
            child.transform.position=b.center;child.AddComponent<BoxCollider>().size=b.size;
        }

        static void BuildCarpet()
        {
            if(!AssetDatabase.IsValidFolder(MaterialFolder))AssetDatabase.CreateFolder("Assets/Materials","Floor2Arrival");
            var rug=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_CAD/f2_acoustic_rug.glb");
            if(!rug)throw new FileNotFoundException("Authored acoustic rug material");
            var source=rug.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                .FirstOrDefault(IsWovenMaterial);
            if (!source) throw new InvalidOperationException("Acoustic rug has no compatible woven material");
            var materials=new Material[4];
            for(int i=0;i<materials.Length;i++)
            {
                string path=MaterialFolder+"/WovenCarpet"+i+".mat";
                materials[i]=LoadGeneratedAsset<Material>(path);
                if (materials[i] && !IsWovenMaterial(materials[i]))
                    throw new InvalidOperationException($"Incompatible carpet shader: {path}");
            }
            var mesh=LoadGeneratedAsset<Mesh>(MeshPath);
            var weave=CarpetTexture();
            for(int i=0;i<4;i++)
            {
                string path=MaterialFolder+"/WovenCarpet"+i+".mat";
                var mat=materials[i];
                if(!mat){mat=new Material(source);AssetDatabase.CreateAsset(mat,path);}
                mat.name="HR woven carpet "+i;
                string color=mat.HasProperty("baseColorFactor")?"baseColorFactor":"_BaseColor";
                float tone=new[]{.94f,.96f,.98f,1f}[i];
                mat.SetColor(color,new Color(tone,tone,tone,1));
                mat.SetTexture("baseColorTexture",weave);
                if(mat.HasProperty("roughnessFactor"))mat.SetFloat("roughnessFactor",.96f);
                if(mat.HasProperty("metallicFactor"))mat.SetFloat("metallicFactor",0);
                EditorUtility.SetDirty(mat);materials[i]=mat;
            }
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();
            var triangles=new List<int>[4];for(int i=0;i<4;i++)triangles[i]=new List<int>();
            // 500 mm commercial carpet modules, fitted flush over the existing structural floor.
            for(int x=0;x<14;x++)for(int z=0;z<48;z++)
            {
                float left=-3.5f+x*.5f,near=-6+z*.5f;int n=vertices.Count;
                vertices.AddRange(new[]{new Vector3(left,.012f,near),new Vector3(left,.012f,near+.5f),new Vector3(left+.5f,.012f,near+.5f),new Vector3(left+.5f,.012f,near)});
                normals.AddRange(Enumerable.Repeat(Vector3.up,4));
                bool rotate=((x+z)&1)==0;
                uv.AddRange(rotate?new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up}:new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});
                // Quiet tonal variation, deterministic and without directional arrows/decals.
                int shade=((x*17+z*11+x*z*3)%13)<3?0:((x+z*3)%3)+1;
                triangles[shade].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,MeshPath);}else mesh.Clear();
            mesh.name="HR fitted carpet 500mm";mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
            mesh.subMeshCount=4;for(int i=0;i<4;i++)mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var floor=new GameObject("FittedCirculationCarpet");floor.transform.SetParent(root,false);
            floor.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=floor.AddComponent<MeshRenderer>();renderer.sharedMaterials=materials;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=true;
        }

        static bool IsWovenMaterial(Material material) =>
            material && material.shader && material.HasProperty("baseColorTexture") &&
            (material.HasProperty("baseColorFactor") || material.HasProperty("_BaseColor"));

        static T LoadGeneratedAsset<T>(string path) where T : Object
        {
            var asset=AssetDatabase.LoadMainAssetAtPath(path);
            if (!asset && !File.Exists(path)) return null;
            if (asset is T typed) return typed;
            throw new InvalidOperationException($"Expected {typeof(T).Name} at {path}; existing asset was not replaced");
        }

        static Texture2D CarpetTexture()
        {
            const string path=MaterialFolder+"/LoopPileWeave.asset";
            var texture=LoadGeneratedAsset<Texture2D>(path);
            if(texture)return texture;
            const int size=512;
            texture=new Texture2D(size,size,TextureFormat.RGB24,true,false);
            texture.name="Loop pile woven carpet";texture.wrapMode=TextureWrapMode.Repeat;
            texture.filterMode=FilterMode.Trilinear;texture.anisoLevel=4;
            var random=new System.Random(62026);var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                // Fine yarn, staggered loop rows and low-contrast dye variation; no printed pattern.
                double yarn=Math.Sin(x*Math.PI/2)*2.5+Math.Cos(y*Math.PI/3)*1.5;
                double fibre=(random.NextDouble()-.5)*12;
                double dye=Math.Sin(x*2*Math.PI/size)*Math.Cos(y*4*Math.PI/size)*2;
                int shade=(int)(yarn+fibre+dye);
                pixels[y*size+x]=new Color32((byte)(152+shade),(byte)(156+shade),(byte)(149+shade),255);
            }
            texture.SetPixels32(pixels);texture.Apply(true,false);
            AssetDatabase.CreateAsset(texture,path);return texture;
        }
    }
}
#endif
