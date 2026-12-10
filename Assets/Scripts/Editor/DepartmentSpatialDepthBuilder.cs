#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Wall relief, ceiling volumes and task lighting. No characters, routes, colliders or exposure edits.</summary>
    public static class DepartmentSpatialDepthBuilder
    {
        const string Marker="DepartmentSpatialDepth";
        sealed class LightState { public Light light; public string json,name; public Vector3 position; public Quaternion rotation; }
        static readonly List<LightState> lightStates=new();
        static readonly Dictionary<Transform,(Vector3 position,Vector3 scale)> moved=new();
        static readonly List<GameObject> hiddenBatchSources=new();
        static readonly Dictionary<Collider,string> colliders=new();
        static GameObject created;
        static Color oldSky,oldEquator,oldGround;
        static Scene snapshotScene;
        static bool hasSnapshot;
        static readonly List<Bounds> diffusers=new();
        static int staticBatchSources;
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static float[] V(Vector3 value)=>new[]{value.x,value.y,value.z};
        public static object Preview(int floor)
        {
            if(Application.isPlaying)AudioListener.volume = 0f;
            return Apply(floor,true);
        }
        public static object Build(int floor)=>Apply(floor,false);
        static object Apply(int floor,bool preview)
        {
            Require(floor==3 || floor==4,"Only F3/F4 supported");
            Require(preview || !Application.isPlaying,"Persistent build requires Edit mode");
            Require(!hasSnapshot,"Rollback or retain the previous refinement first");
            var scene=SceneManager.GetActiveScene();
            var architecture=scene.GetRootGameObjects().SingleOrDefault(root=>root.name=="Floor"+floor+"_Architecture");
            Require(architecture,"Expected exact floor architecture");
            Require(!architecture.transform.Find(Marker),"Refinement already exists; no duplicate apply");
            var lights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(light=>light.gameObject.scene==scene).ToArray();
            oldSky=RenderSettings.ambientSkyColor;oldEquator=RenderSettings.ambientEquatorColor;oldGround=RenderSettings.ambientGroundColor;
            lightStates.Clear();moved.Clear();colliders.Clear();
            foreach(var light in lights)lightStates.Add(new LightState{light=light,json=EditorJsonUtility.ToJson(light),name=light.name,position=light.transform.position,rotation=light.transform.rotation});
            foreach(var collider in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(collider.gameObject.scene==scene)colliders.Add(collider,EditorJsonUtility.ToJson(collider));
            snapshotScene=scene;hasSnapshot=true;
            try
            {
                created=new GameObject(Marker);created.transform.SetParent(architecture.transform,false);
                // Edit previews must survive the subsequent Play scene copy; discard is managed by the QA transaction.
                if(preview && Application.isPlaying)created.hideFlags=HideFlags.DontSave;
                if(floor==3)TradingArchitecture(architecture.transform);
                int changedCeilingTiles=moved.Count,physicalClosures=created.transform.childCount;
                WallRelief(architecture.transform,floor);
                ReadDiffusers(architecture.transform,floor);
                if(floor==3)TradingLights(lights);else SecurityLights(lights);
                foreach(var pair in colliders)Require(pair.Key && EditorJsonUtility.ToJson(pair.Key)==pair.Value,"Collider changed: "+pair.Key);
                int shadowSpots=lights.Count(l=>l.type==LightType.Spot && l.lightmapBakeType!=LightmapBakeType.Baked && l.shadows!=LightShadows.None);
                int shadowPoints=lights.Count(l=>l.type==LightType.Point && l.lightmapBakeType!=LightmapBakeType.Baked && l.shadows!=LightShadows.None);
                Require(shadowSpots<=4 && shadowPoints==0,"Punctual shadow budget changed");
                var report=new {floor,preview,changedCeilingTiles,physicalClosures,acousticPanels=moved.Count-changedCeilingTiles,
                    shadowSpots,shadowPoints,lightCount=lights.Length,collidersPreserved=colliders.Count,
                    fixtureSources=diffusers.Count,staticBatchSources,scope="Environment only; no exposure, character, station or route changes"};
                if(!preview)
                {
                    // Property assignments alone do not reliably persist prefab-instance overrides.
                    foreach(var state in lightStates)
                    {
                        EditorUtility.SetDirty(state.light);EditorUtility.SetDirty(state.light.gameObject);EditorUtility.SetDirty(state.light.transform);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(state.light);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(state.light.gameObject);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(state.light.transform);
                    }
                    foreach(var tile in moved.Keys){EditorUtility.SetDirty(tile);PrefabUtility.RecordPrefabInstancePropertyModifications(tile);}
                    foreach(var renderer in created.GetComponentsInChildren<Renderer>(true)){EditorUtility.SetDirty(renderer);PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);}
                    foreach(var transform in created.GetComponentsInChildren<Transform>(true)){EditorUtility.SetDirty(transform);EditorUtility.SetDirty(transform.gameObject);PrefabUtility.RecordPrefabInstancePropertyModifications(transform);PrefabUtility.RecordPrefabInstancePropertyModifications(transform.gameObject);}
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(architecture.scene);
                    Retain();
                }
                return report;
            }
            catch {Rollback();throw;}
        }
        public static object Rollback()
        {
            if(!hasSnapshot)return new{restored=false,reason="No active preview"};
            if(!snapshotScene.IsValid() || !snapshotScene.isLoaded)
            {
                Retain();
                return new{restored=false,reason="Preview scene was unloaded"};
            }
            Require(SceneManager.GetActiveScene()==snapshotScene,"Reactivate the preview scene before rollback: "+snapshotScene.name);
            foreach(var state in lightStates)if(state.light)
            {
                EditorJsonUtility.FromJsonOverwrite(state.json,state.light);
                state.light.name=state.name;state.light.transform.SetPositionAndRotation(state.position,state.rotation);
            }
            foreach(var pair in moved)if(pair.Key)
            {
                pair.Key.position=pair.Value.position;
                pair.Key.localScale=pair.Value.scale;
            }
            RenderSettings.ambientSkyColor=oldSky;RenderSettings.ambientEquatorColor=oldEquator;RenderSettings.ambientGroundColor=oldGround;
            if(created)Object.DestroyImmediate(created);
            foreach(var source in hiddenBatchSources)if(source)source.SetActive(true);
            foreach(var state in lightStates)Require(!state.light || EditorJsonUtility.ToJson(state.light)==state.json,"Light restore mismatch");
            foreach(var pair in colliders)Require(pair.Key && EditorJsonUtility.ToJson(pair.Key)==pair.Value,"Collider restore mismatch");
            int restored=lightStates.Count;Retain();
            return new{restored=true,lights=restored};
        }
        public static void Retain(){hasSnapshot=false;snapshotScene=default;created=null;lightStates.Clear();moved.Clear();colliders.Clear();hiddenBatchSources.Clear();}
        static void Move(Transform part,Vector3 position){moved.Add(part,(part.position,part.localScale));part.position=position;}
        static void WallRelief(Transform architecture,int floor)
        {
            bool security=floor==4;
            string wallName=security?"f4_wall":"f3_wall";
            var walls=architecture.Cast<Transform>().Where(t=>t.name==wallName && t.localPosition.y==0).ToArray();
            var trim=walls.First().GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials)
                .First(m=>m && m.name==(security?"Security folded edge metal":"Brushed titanium"));
            var face=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/UpperFloors/"+
                (security?"SecurityPartitionBacking.asset":"TradingAcousticSoffit.asset"));
            DepartmentWallMaterialBuilder.RequirePbr(face,wallName);
            var floorEdge=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PBR_2026/"+
                (security?"PBR_StainlessSteel.mat":"PBR_SatinBrass.mat"));
            DepartmentWallMaterialBuilder.RequirePbr(floorEdge,"Acoustic bay floor trim");
            var cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Require(cube,"Missing shared wall profile mesh");
            void Piece(Transform anchor,string name,Vector3 offset,Vector3 size,Material finish)
            {
                // Offsets and sizes are in metres, not scaled by narrow lift returns or double-height walls.
                var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                part.transform.SetParent(created.transform,false);
                part.transform.SetPositionAndRotation(anchor.position+anchor.rotation*offset,anchor.rotation);
                part.transform.localScale=size;
                part.GetComponent<MeshFilter>().sharedMesh=cube;
                part.GetComponent<MeshRenderer>().sharedMaterial=finish;
                GameObjectUtility.SetStaticEditorFlags(part,StaticEditorFlags.BatchingStatic);
            }
            foreach(var wall in walls)
            {
                float span=4f*wall.localScale.x;
                if(!security)
                {
                    // Stand the lower leaves off the basalt. The uncovered backing forms a real 30 mm joint.
                    foreach(int side in new[]{-1,1})
                        Piece(wall,"BasaltRevealPanel",new Vector3(side*span*.25f,1.30f,.118f),
                            new Vector3(span*.5f-.030f,2.24f,.048f),face);
                }
                // Security already has folded cassettes on both faces. Keep their edges and joints visible.
                Piece(wall,"MetalDadoRail",new Vector3(0,1.04f,security?.172f:.151f),
                    new Vector3(span-.044f,.054f,.038f),trim);
                if(security && Mathf.Abs(wall.localPosition.x)==7f)
                    Piece(wall,"MetalDadoRailReverse",new Vector3(0,1.04f,-.112f),
                        new Vector3(span-.044f,.054f,.038f),trim);
            }

            var props=architecture.gameObject.scene.GetRootGameObjects().Single(r=>r.name=="Floor"+floor+"_Props");
            var fitout=props.transform.Find("DepartmentFunctionalFitout");
            Require(fitout,"Missing department acoustic fitout");
            var slats=architecture.Cast<Transform>().Concat(fitout.Cast<Transform>())
                .Where(t=>t.name=="f2_oak_slat_panel" && t.gameObject.activeInHierarchy).ToArray();
            Require(slats.Length>0,"Missing wall-mounted oak slats");
            Require(!slats.Any(t=>t.GetComponentInChildren<Collider>(true)),"Expected non-colliding acoustic lining");
            for(int i=0;i<slats.Length;i++)
            {
                var slat=slats[i];
                if(Application.isPlaying && slat.GetComponentsInChildren<MeshRenderer>().Any(r=>r.isPartOfStaticBatch))
                {
                    // A batched renderer cannot move. Preview the source CAD, restoring the original on rollback.
                    var source=PrefabUtility.GetCorrespondingObjectFromSource(slat.gameObject);
                    Require(source,"Missing prefab source for batched acoustic panel");
                    var copy=Object.Instantiate(source,slat.position,slat.rotation,created.transform);
                    copy.transform.localScale=slat.localScale;
                    hiddenBatchSources.Add(slat.gameObject);
                    slat.gameObject.SetActive(false);
                    slat=slats[i]=copy.transform;
                }
                // Deepen the flutes about the back of their CAD carrier; keep the mounting plane fixed.
                var scale=slat.localScale;
                float extra=scale.z*.65f;
                Move(slat,slat.position+slat.forward*(.065f*extra));
                slat.localScale=new Vector3(scale.x,scale.y,scale.z+extra);
            }
            foreach(var slat in slats)
            {
                // Seat a scuff plate in the flutes and finish its foot with a contrasting metal shoe.
                // The slat CAD's oak fronts are 43 mm forward of its origin before deepening.
                float rear=-.012f*slat.localScale.z;
                float front=.043f*slat.localScale.z+.012f;
                float depth=front-rear;
                const float shoeHeight=.018f, shoeLip=.055f;
                Piece(slat,"AcousticBayKickPlate",new Vector3(0,shoeHeight+.058f,(front+rear)*.5f),
                    new Vector3(1.994f,.116f,depth),trim);
                Piece(slat,"AcousticBayFloorShoe",new Vector3(0,shoeHeight*.5f,(front+rear+shoeLip)*.5f),
                    new Vector3(1.994f,shoeHeight,depth+shoeLip),floorEdge);
                // Contiguous two-metre panels share an open recess: jambs only at the two exposed ends.
                Piece(slat,"AcousticAlcoveHead",new Vector3(0,3.24f,.035f),new Vector3(1.994f,.08f,.41f),face);
                foreach(int side in new[]{-1,1})
                {
                    var neighbour=slat.position+slat.right*(side*2f);
                    if(slats.Any(t=>(t.position-neighbour).sqrMagnitude<.001f))continue;
                    Piece(slat,"AcousticAlcoveJamb",new Vector3(side*1.04f,1.64f,.035f),
                        new Vector3(.08f,3.28f,.41f),face);
                }
            }
        }
        static void TradingArchitecture(Transform architecture)
        {
            var tiles=architecture.Cast<Transform>().Where(t=>t.name=="f3_service_ceiling" || t.name=="f2_ceiling_plain").ToArray();
            Require(tiles.Length==156,"Expected current 13x12 ceiling grid");
            var pocket=tiles.Where(t=>Mathf.Abs(t.position.x)<=4.01f && Mathf.Abs(Mathf.Abs(t.position.z)-22)<.01f).ToArray();
            var canopy=tiles.Where(t=>t.position.x<=-7.99f && t.position.x>=-24.01f && t.position.z>=-2.01f && t.position.z<=14.01f).ToArray();
            Require(pocket.Length==6 && canopy.Length==25,"Ceiling volume selectors drifted");
            Require(!Application.isPlaying || !pocket.Concat(canopy).SelectMany(t=>t.GetComponentsInChildren<Renderer>(true)).Any(r=>r.isPartOfStaticBatch),
                "F3 ceiling preview must apply in Edit before Play: individual statically batched tiles cannot move reliably at runtime");
            var finish=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/UpperFloors/TradingAcousticSoffit.asset");
            DepartmentWallMaterialBuilder.RequirePbr(finish,"TradingAcousticSoffit");
            const string slabPath="Assets/Models/Floor2_CAD/f2_ceiling_plain.glb";
            var slab=AssetDatabase.LoadAssetAtPath<GameObject>(slabPath);
            DepartmentWallMaterialBuilder.RequireAuthoredMesh(slab,slabPath);
            Require(slab.GetComponentsInChildren<Collider>(true).Length==0,"Unexpected collider in overhead slab");
            foreach(var tile in pocket){var p=tile.position;p.y=7.42f;Move(tile,p);}
            foreach(var tile in canopy)Move(tile,tile.position+Vector3.down*.60f);
            // A closed local raised volume preserves the entire 7.145m authored facade.
            // Side/front/rear returns close the opening; no holes to the sky and no stretched facade.
            const float bottom=4.665f,top=7.48f;
            foreach(int side in new[]{-1,1})
            {
                float z=side*22f,mid=(top+bottom)*.5f,height=top-bottom;
                Panel(slab,"LiftPocketLeft",new Vector3(-6,mid,z),new Vector3(.12f,height,4.12f),finish);
                Panel(slab,"LiftPocketRight",new Vector3(6,mid,z),new Vector3(.12f,height,4.12f),finish);
                Panel(slab,"LiftPocketHallReturn",new Vector3(0,mid,side*20),new Vector3(11.88f,height,.12f),finish);
                Panel(slab,"LiftPocketRearReturn",new Vector3(0,mid,side*24),new Vector3(11.88f,height,.12f),finish);
            }
            // Human-scale trading zone occupies the existing desk bank; circulation stays untouched.
            Panel(slab,"TradingCanopyAisleReturn",new Vector3(-6,4.425f,6),new Vector3(.12f,.60f,20.12f),finish);
            Panel(slab,"TradingCanopyEntryReturn",new Vector3(-16,4.425f,16),new Vector3(19.88f,.60f,.12f),finish);
            Panel(slab,"TradingCanopyRearReturn",new Vector3(-16,4.425f,-4),new Vector3(19.88f,.60f,.12f),finish);
        }
        static void Panel(GameObject slab,string name,Vector3 position,Vector3 size,Material finish)
        {
            var panel=Application.isPlaying?Object.Instantiate(slab,created.transform):(GameObject)PrefabUtility.InstantiatePrefab(slab,created.transform);
            Require(panel,"Could not instantiate ceiling panel: "+name);
            panel.name=name;
            panel.transform.position=position;panel.transform.localScale=new Vector3(size.x/2,size.y/.12f,size.z/2);
            foreach(var renderer in panel.GetComponentsInChildren<Renderer>(true))renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>finish).ToArray();
        }
        static void ReadDiffusers(Transform architecture,int floor)
        {
            diffusers.Clear();staticBatchSources=0;
            string tileName="f"+floor+"_service_ceiling";
            foreach(Transform tile in architecture)
            {
                if(tile.name!=tileName)continue;
                int before=diffusers.Count;
                foreach(var renderer in tile.GetComponentsInChildren<MeshRenderer>())
                    ReadFixture(renderer);
                Require(diffusers.Count>before,"Service ceiling tile lacks an authored diffuser at "+tile.position);
            }
            Require(diffusers.Count>0,"Actual fixture submeshes not found");
        }
        static void ReadFixture(MeshRenderer renderer)
        {
            if(!renderer.enabled)return;
            var materials=renderer.sharedMaterials;
            if(!materials.Any(m=>m && m.name=="Recessed linear diffuser"))return;
            var filter=renderer.GetComponent<MeshFilter>();
            Require(filter && filter.sharedMesh,"Fixture has no mesh: "+renderer.name);
            var mesh=filter.sharedMesh;
            // Play-mode static batching replaces MeshFilter.sharedMesh with a combined mesh.
            // Its submesh slot and coordinates no longer belong to this authored fixture.
            // Recover the exact prefab-source mesh; transform its local bounds with the live instance.
            if(renderer.isPartOfStaticBatch)
            {
                var source=PrefabUtility.GetCorrespondingObjectFromSource(filter);
                Require(source && source.sharedMesh,"Batched fixture has no exact prefab mesh source: "+renderer.name);
                if(staticBatchSources++==0)Debug.Log("SPATIAL_DIFFUSER_BATCH source="+source.sharedMesh.name+" runtime="+mesh.name+" subMeshStartIndex="+renderer.subMeshStartIndex+" runtimeSlots="+mesh.subMeshCount+" authoredSlots="+source.sharedMesh.subMeshCount);
                mesh=source.sharedMesh;
            }
            Require(materials.Length==mesh.subMeshCount,"Fixture material slots do not match its authored mesh: "+renderer.name);
            for(int slot=0;slot<materials.Length;slot++)
            {
                if(!materials[slot] || materials[slot].name!="Recessed linear diffuser")continue;
                DepartmentWallMaterialBuilder.RequirePbr(materials[slot],renderer.name+" diffuser");
                var b=mesh.GetSubMesh(slot).bounds;Bounds world=default;
                for(int i=0;i<8;i++)
                {
                    var p=renderer.transform.TransformPoint(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));
                    if(i==0)world=new Bounds(p,Vector3.zero);else world.Encapsulate(p);
                }
                Require(world.size.x>0 && world.size.z>0 && world.size.y<.06f,"Fixture diffuser lacks a horizontal surface: renderer="+renderer.name+" mesh="+mesh.name+" slot="+slot+" batch="+renderer.isPartOfStaticBatch+" world="+world+" rotation="+renderer.transform.rotation.eulerAngles);diffusers.Add(world);
            }
        }
        static Vector3 Fixture(Vector3 target,float minY,float maxY,float maxDistance=6)
        {
            var eligible=diffusers.Where(b=>b.center.y>minY && b.center.y<maxY).OrderBy(b=>new Vector2(b.center.x-target.x,b.center.z-target.z).sqrMagnitude).ToArray();
            Require(eligible.Length>0,"No authored fixture over work area");var b=eligible[0];
            Require(new Vector2(b.center.x-target.x,b.center.z-target.z).magnitude<=maxDistance,"Work area outside fixture coverage: "+target);
            return new Vector3(b.center.x,b.min.y-.08f,b.center.z);
        }
        static void Aim(Light light,Vector3 position,Vector3 target,float intensity,float range,float angle,Color color)
        {
            // A wide wall-wash cone aimed shallowly down can still emit its upper rays upward.
            // Keep the entire fixture cone at least three degrees below the horizontal ceiling.
            var direction=(target-position).normalized;
            float downPitch=Mathf.Asin(-direction.y)*Mathf.Rad2Deg;
            Require(downPitch>5,"Task fixture target is not safely below its origin: "+light.name);
            angle=Mathf.Min(angle,2*(downPitch-3));
            light.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position,Vector3.up));
            light.intensity=intensity;light.range=range;light.spotAngle=angle;light.innerSpotAngle=angle*.60f;light.color=color;
        }
        static void TradingLights(Light[] lights)
        {
            Require(lights.Count(l=>l.name=="TradingTask")==9,"Expected nine trading task lights");
            int key=0;
            foreach(var light in lights)
            {
                if(light.name=="TradingTask")
                {
                    // The authored beam intersects the desktop plane; preserve its work-area target.
                    var target=TargetOnWorktable(light,.86f);
                    bool shadow=light.shadows!=LightShadows.None;
                    Aim(light,Fixture(target,3.8f,4.8f),target,shadow?38:32,6,68,new Color(1,.95f,.86f));
                    if(shadow)light.name="TradingRowKey_"+key++;
                }
                else if(light.name=="TradingCeilingReturn")light.intensity=.7f;
                else if(light.name=="CeilingLight")
                {
                    light.intensity=.8f;
                    var p=light.transform.position;
                    if(p.x>-26 && p.x<-6 && p.z>-4 && p.z<16){p.y=3.95f;light.transform.position=p;}
                }
                else if(light.name=="CoolingServiceTask")
                {
                    var target=new Vector3(light.transform.position.x,1.15f,-21);
                    Aim(light,Fixture(target,4.5f,5.0f),target,19,7,72,new Color(.87f,.95f,1));
                }
                else if(light.name=="TradingAcousticWall")
                {
                    var target=new Vector3(-25.75f,1.75f,light.transform.position.z);
                    Aim(light,Fixture(target,3.8f,4.8f,7),target,18,8,90,new Color(1,.93f,.82f));
                }
            }
            Require(key==3,"Preserve exact three trading shadow keys");
        }
        static void SecurityLights(Light[] lights)
        {
            Require(lights.Count(l=>l.name=="PolygraphTask")==2 && lights.Count(l=>l.name=="ArchiveCabinetTask")==6,"Expected current workroom lights");
            // Local tasks carry the room. Keep daylight readable without illuminating every surface equally.
            RenderSettings.ambientSkyColor=new Color(.49f,.52f,.56f);
            RenderSettings.ambientEquatorColor=new Color(.36f,.40f,.44f);
            RenderSettings.ambientGroundColor=new Color(.23f,.27f,.31f);
            foreach(var light in lights)
            {
                if(light.name=="SecurityAmbient")light.intensity=.34f;
                else if(light.name=="CeilingLight")light.intensity=1.35f;
                else if(light.name=="PolygraphCeilingReturn" || light.name=="ArchiveCeilingReturn")light.intensity=.4f;
                else if(light.name=="PolygraphTask")
                {
                    var target=TargetOnWorktable(light,1.05f);
                    Aim(light,Fixture(target,3,3.6f),target,25,5,62,new Color(1,.95f,.87f));
                }
                else if(light.name=="ArchiveCabinetTask")
                {
                    var target=TargetOnWorktable(light,1.28f);
                    Aim(light,Fixture(target,3,3.6f),target,18,5,66,new Color(.91f,.96f,1));
                }
                else if(light.name=="ArchiveServiceTask")
                {
                    var target=TargetOnWorktable(light,.96f);
                    Aim(light,Fixture(target,3,3.6f),target,18,5,64,new Color(.96f,.98f,1));
                }
            }
        }
        static Vector3 TargetOnWorktable(Light light,float height)
        {
            var origin=light.transform.position;
            var direction=light.transform.forward;
            Require(direction.y<-.1f && origin.y>height,"Task light must aim down at its worktable: "+light.name);
            return origin+direction*((height-origin.y)/direction.y);
        }
    }
}
#endif
