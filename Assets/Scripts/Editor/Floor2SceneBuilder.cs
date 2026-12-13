#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using HowToVibeCoder.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Editor
{
    /// <summary>Independent Floor 2: bright 2026 product/HR office. Never rebuilds or saves Floor 1.</summary>
    public static partial class Floor2SceneBuilder
    {
        public const string ScenePath="Assets/Scenes/Floor2_HR.unity";
        const string Models="Assets/Models/Floor2_CAD/";
        static Transform _architecture,_props;

        [MenuItem("HowToVibeCoder/Build Floor 2 HR Scene")]
        public static void BuildAll()
        {
            if (Application.isBatchMode) AudioListener.volume = 0f;
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(var required in new[]{"f2_wall_panel","f2_floor_tile","f2_window_bay","f2_matcha_bar","f2_hover_chair","f2_wing_monitor"})
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(Models+required+".glb"))throw new FileNotFoundException("Missing Floor 2 CAD: "+required);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            _architecture=new GameObject("Floor2_HR_Architecture").transform;
            _props=new GameObject("Floor2_HR_Props").transform;
            OfficeSignageBuilder.LoadUnboundedPlateFont();
            BuildArchitectureRenovated();
            BuildStations();
            ApplyJoineryFinishes();
            LoungeFitout.Furnish(scene);
            PitchTrack.Fit(scene);
            BuildEmployees();DepartmentEnvironmentFitoutBuilder.Build(2,_props);Floor2ArrivalFitoutBuilder.Build();Floor2PlantDiversityBuilder.Build();LunSceneBuilder.BuildReserveTerminal(_props);BuildSystems();BuildLighting();
            foreach(var root in scene.GetRootGameObjects())
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                    ValidateMaterials(renderer);
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Floor 2 save failed.");
            var buildScenes=EditorBuildSettings.scenes.ToList();
            if(!buildScenes.Any(s=>s.path==ScenePath))buildScenes.Add(new EditorBuildSettingsScene(ScenePath,true));
            EditorBuildSettings.scenes=buildScenes.ToArray();
            GameAssetRegistryBuilder.RebuildRegistry();AssetDatabase.SaveAssets();
            Debug.Log("[Floor2] Scene built: bright oak, matcha bar, interview pods, archive, circular pitch arena and three-wing hover chair.");
        }

        static Mesh RenderedMesh(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter)) return filter.sharedMesh;
            return null;
        }

        static void ValidateMaterials(Renderer renderer)
        {
            var materials = renderer.sharedMaterials;
            var mesh = RenderedMesh(renderer);
            int required = mesh ? mesh.subMeshCount : 0;
            bool missing = materials.Length < required || materials.Any(slot => !slot);
            if (missing && mesh)
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                if (source && RenderedMesh(source) == mesh)
                {
                    var original = source.sharedMaterials;
                    if (materials.Length < required) Array.Resize(ref materials, required);
                    for (int i = 0; i < Math.Min(original.Length, materials.Length); i++)
                        if (!materials[i]) materials[i] = original[i];
                }
            }
            if (materials.Length < required || materials.Any(slot => !slot || !slot.shader || !slot.shader.isSupported))
                throw new InvalidOperationException("Missing or unsupported Floor 2 material on " + renderer.name);
            if (!missing) return;
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        static GameObject Place(string id,Vector3 position,float yaw=0,Vector3? scale=null,bool collision=false,Transform parent=null,string folder=Models)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+id+".glb");
            if(!prefab)throw new FileNotFoundException(folder+id+".glb");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name=id;go.transform.SetParent(parent?parent:_props,false);
            go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));go.transform.localScale=scale??Vector3.one;
            foreach(var r in go.GetComponentsInChildren<Renderer>())r.receiveShadows=true;
            if(collision)AddBoundsCollider(go);
            return go;
        }

        static void AddBoundsCollider(GameObject go)
        {
            var meshes=go.GetComponentsInChildren<MeshFilter>();Bounds bounds=default;bool first=true;
            foreach(var mf in meshes)
            {
                if(!mf.sharedMesh)continue;var b=mf.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var p=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                    p=go.transform.InverseTransformPoint(mf.transform.TransformPoint(p));
                    if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);
                }
            }
            if(first)return;var c=go.AddComponent<BoxCollider>();c.center=bounds.center;c.size=bounds.size;
        }

        static Transform Anchor(string name,Vector3 at)
        {
            var t=new GameObject(name).transform;t.SetParent(_props,false);t.position=at;return t;
        }

        static void BuildStations()
        {
            Anchor("F2_Intake",new Vector3(-12,0,10));
            var intake=Place("f2_intake_desk",new Vector3(-12,0,10),180,collision:false);
            // Counter collider follows its three sections, leaving the staff entrance open.
            foreach(float x in new[]{-1.25f,0,1.25f}){var c=intake.AddComponent<BoxCollider>();c.center=new Vector3(x,.52f,x == 0 ? .50f : 0);c.size=new Vector3(1,.98f,.35f);}
            Station(Floor2StationKind.Briefing,"briefing",new Vector3(-12,0,9.0f),new Vector3(.8f,1.8f,.8f));
            Station(Floor2StationKind.Intake,"intake",new Vector3(-10,0,8),new Vector3(.7f,1.2f,.6f));
            var alisa=Character("f2_hr_alisa",new Vector3(-12,0,11.6f),180,1.72f);
            Label("F2_AlisaName","АЛИСА / РЕСУРС-КОУЧ",new Vector3(-12,2.50f,17.80f),0,1.5f,.18f);
            Place("f2_matcha_bar",new Vector3(-18,0,9),180,collision:true);
            Place("f2_matcha_set",new Vector3(-18,1.06f,9));
            Station(Floor2StationKind.Coffee,"matcha",new Vector3(-18,0,8),new Vector3(1,1.2f,.6f));
            for(int i=0;i<4;i++)Place("f2_archive_cabinet",new Vector3(-18+i*1.6f,0,-4),0,collision:true);
            Anchor("F2_Archive",new Vector3(-14,0,-3));Station(Floor2StationKind.Archive,"archive",new Vector3(-14,0,-2.8f),new Vector3(1,2.1f,.5f));
            Anchor("F2_Lounge",new Vector3(13,0,9));
            Place("f2_foosball",new Vector3(13,0,6),0,collision:true);
            Station(Floor2StationKind.Foosball,"foosball",new Vector3(13,0,6.7f),new Vector3(1.5f,1.1f,.4f));
            for(int i=0;i<3;i++)Place("f2_beanbag",new Vector3(19+i*1.7f,0,5),200,collision:true);
            Station(Floor2StationKind.Blanket,"blanket",new Vector3(20,0,3),new Vector3(1,.7f,1));
            var kitchenette=Place("f2_matcha_bar",new Vector3(18,0,11),0,collision:true);
            Place("f2_microwave",new Vector3(17,1.06f,10.9f));
            Place("f2_matcha_set",new Vector3(19,1.06f,11));
            Station(Floor2StationKind.Microwave,"microwave",new Vector3(17,0,10),new Vector3(.8f,1.5f,.7f));
            Station(Floor2StationKind.FoodBait,"food",new Vector3(17,0,12),new Vector3(.8f,1.4f,.7f));
            Anchor("F2_Interview",new Vector3(13,0,-6));
            Partition(new Vector3(10,0,-3),new Vector3(16,0,-3),13,true);
            WallRun(new Vector3(10,0,-8),new Vector3(10,0,-3),true);
            WallRun(new Vector3(16,0,-8),new Vector3(16,0,-3),true);
            WallRun(new Vector3(10,0,-8),new Vector3(16,0,-8),true);
            Place("f1_desk_empty",new Vector3(13,0,-6.8f),0,new Vector3(.82f,1,.65f),true,folder:"Assets/Models/Floor1_AAA/");
            Place("f1_ergo_chair",new Vector3(12.2f,0,-5.7f),145,new Vector3(.86f,.86f,.86f),true,folder:"Assets/Models/Floor1_AAA/");
            Place("f1_ergo_chair",new Vector3(13.8f,0,-5.7f),215,new Vector3(.86f,.86f,.86f),true,folder:"Assets/Models/Floor1_AAA/");
            Place("f2_laptop",new Vector3(13,.76f,-6.8f));
            var headphones=Place("f1_acc_vibecoder_headphones",new Vector3(13.45f,.79f,-6.8f),folder:"Assets/Models/Floor1_AAA/");headphones.transform.rotation=Quaternion.Euler(90,0,0);
            GroundModel(headphones,.76f);
            Place("f2_matcha_set",new Vector3(12.65f,.76f,-6.7f),0,new Vector3(.8f,.8f,.8f));
            Station(Floor2StationKind.Interview,"interview",new Vector3(13,0,-4.7f),new Vector3(1.2f,1.4f,.5f));
            RingLight("interview_light",new Vector3(9,0,-6),90);
            RingLight("arena_light",PitchTrack.ArenaRing,-70);
            Anchor("F2_VIP",new Vector3(-18,0,-16));
            for(int i=0;i<3;i++)Place("f2_archive_cabinet",new Vector3(-20+i*1.6f,0,-18),0,collision:true);
            Station(Floor2StationKind.BossStart,"start_retrospective",new Vector3(0,0,-7),new Vector3(1,1.3f,.6f));
            Place("f2_credenza",new Vector3(0,0,-7),0,collision:true);
            Place("f2_retro_terminal",new Vector3(-.48f,1.025f,-7.10f),0);
            Label("F2_RetroPrompt","ОБЯЗАТЕЛЬНОЕ РЕТРО / 18:00",new Vector3(0,1.65f,-7),180,2,.15f);
            foreach(int side in new[]{-1,1})
            {
                var p=new Vector3(side*2,0,-20);
                Place("f1_desk_empty",p,0,collision:true,folder:"Assets/Models/Floor1_AAA/");
                Place("intake_folders",p+new Vector3(0,.76f,0),0,folder:"Assets/Models/Floor1_AAA/Arch_Detail/");
                Station(side<0?Floor2StationKind.VerdictContain:Floor2StationKind.VerdictRelease,"verdict_"+side,p,new Vector3(1.5f,1,.65f));
                Label("F2_Verdict"+side,side<0?"ОТМЕНИТЬ СОЗВОНЫ":"СОХРАНИТЬ ЗАПИСЬ",p+new Vector3(0,1.10f,.20f),180,1.35f,.13f);
            }
            Station(Floor2StationKind.Exit,"exit",new Vector3(0,0,-22),new Vector3(1.8f,2,.7f));
            var bossRoot=Anchor("F2_Director",new Vector3(0,0,-15));
            var boss=bossRoot.gameObject.AddComponent<HRDirectorBoss>();
            var visual=new GameObject("MaxHoverVisual").transform;visual.SetParent(bossRoot,false);boss.VisualRoot=visual;
            Place("f2_hover_chair",bossRoot.position,0,new Vector3(1.35f,1.35f,1.35f),false,visual);
            var torso=Character("f2_boss_max_torso",bossRoot.position+Vector3.up*.90f,0,1.2f,visual,false);
            var wings=new Transform[3];
            Vector3[] offsets={new Vector3(-1.25f,1.8f,.1f),new Vector3(0,2.4f,.4f),new Vector3(1.25f,1.8f,.1f)};
            for(int i=0;i<3;i++)
            {
                wings[i]=new GameObject("MaxMonitorWing_"+i).transform;wings[i].SetParent(visual,false);wings[i].localPosition=offsets[i];
                Place("f2_wing_monitor",wings[i].position,i==0?25:i==2?-25:0,parent:wings[i]);
            }
            boss.MonitorAnchors=wings;boss.CeilingHatch=GameObject.Find("F2_CeilingHatch").transform;
            boss.FrontCamera=new GameObject("MaxRingLightPivot").transform;boss.FrontCamera.SetParent(visual,false);boss.FrontCamera.localPosition=new Vector3(0,2.5f,0);
            Place("f2_ring_light",bossRoot.position+new Vector3(0,.9f,.4f),0,new Vector3(.55f,.55f,.55f),false,visual);
        }

        static Floor2InteractableStation Station(Floor2StationKind kind,string id,Vector3 foot,Vector3 size)
        {
            var node=Anchor("F2_Station_"+id,foot);var c=node.gameObject.AddComponent<BoxCollider>();c.center=Vector3.up*(size.y/2);c.size=size;c.isTrigger=true;
            var station=node.gameObject.AddComponent<Floor2InteractableStation>();station.Kind=kind;station.StationId=id;return station;
        }
        static void PhysicsBox(string name,Vector3 center,Vector3 size){var go=Anchor(name,center);var c=go.gameObject.AddComponent<BoxCollider>();c.size=size;}
        static void RingLight(string id,Vector3 at,float yaw)
        {
            var station=Station(Floor2StationKind.RingLight,id,at,new Vector3(.6f,2,.6f));
            var pivot=new GameObject(id+"Aim").transform;pivot.SetParent(station.transform,false);pivot.localPosition=Vector3.up*1.65f;pivot.rotation=Quaternion.Euler(0,yaw,0);
            Place("f2_ring_light_stand",at,yaw,parent:station.transform);
            Place("f2_ring_light_head",pivot.position,yaw,parent:pivot);station.AimPivot=pivot;
            var lamp=new GameObject(id+"Spot").AddComponent<Light>();lamp.transform.SetParent(pivot,false);lamp.type=LightType.Spot;lamp.spotAngle=60;lamp.innerSpotAngle=35;lamp.range=18;lamp.intensity=2;lamp.color=new Color(1,.95f,.84f);station.Lamp=lamp;
        }

        static GameObject Character(string id,Vector3 pos,float yaw,float height,Transform parent=null,bool grounded=true)
        {
            string path="Assets/Models/Floor2_Characters/"+id+".glb";var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab){Debug.LogWarning("[Floor2] Awaiting unique character art: "+id);return null;}
            var model=(GameObject)PrefabUtility.InstantiatePrefab(prefab);model.name=id;model.transform.SetParent(parent?parent:_props,false);model.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
            CharacterAnimationBuilder.AttachLoopingIdle(model,path);
            CharacterAnimationBuilder.FitActualGeometry(model,pos,height,grounded);
            CharacterAnimationBuilder.AttachNativeLod(model,path);
            return model;
        }

        static void BuildEmployees()
        {
            var data=new[]{(Floor2EmployeeRole.OfficeManager,"f2_employee_resource_coach",new Vector3(-18,0,8)),(Floor2EmployeeRole.FoosballChampion,"f2_employee_pitch_champion",new Vector3(13,0,8)),(Floor2EmployeeRole.PajamaSenior,"f2_employee_design_lead",new Vector3(21,0,3)),(Floor2EmployeeRole.CatTeamLead,"f2_employee_cat_teamlead",new Vector3(-18,0,-16)),(Floor2EmployeeRole.CameraOffRemote,"f2_employee_remote",new Vector3(13,0,-6))};
            foreach(var item in data)
            {
                var root=Anchor("F2_Employee_"+item.Item1,item.Item3);var npc=root.gameObject.AddComponent<Floor2Employee>();npc.Role=item.Item1;
                float height=item.Item1==Floor2EmployeeRole.CatTeamLead?1.1f:item.Item1==Floor2EmployeeRole.OfficeManager?1.88f:item.Item1==Floor2EmployeeRole.FoosballChampion?1.73f:item.Item1==Floor2EmployeeRole.PajamaSenior?1.64f:1.75f;
                var model=Character(item.Item2,item.Item3,180,height,root);npc.VisualRoot=model?model.transform:null;
            }
        }

        static void Label(string name,string caption,Vector3 face,float yaw,float width,float height)
        {
            var surface=new Color32(210,215,203,255);
            var ink=name=="F2_PitchLabel" ? new Color32(245,239,226,255) : new Color32(30,48,42,255);
            if(name=="F2_AlisaName")
                OfficeSignageBuilder.DeskStand(_props,name,caption,new Vector3(-12,1.095f,9.25f),0,.48f,.10f,surface,ink);
            else if(name=="F2_EntranceTitle")
                OfficeSignageBuilder.StandoffPlate(_props,name,caption,face,Quaternion.Euler(0,yaw,0),width,height,surface,ink);
            else if(name.StartsWith("F2_Verdict"))
                OfficeSignageBuilder.DeskStand(_props,name,caption,new Vector3(face.x,.755f,-19.8f),180,.60f,.10f,surface,ink);
            else if(name=="F2_RetroPrompt")
                OfficeSignageBuilder.DeskStand(_props,name,caption,new Vector3(.43f,1.025f,-6.78f),180,.76f,.16f,surface,ink);
            else
                OfficeSignageBuilder.Plate(_props,name,caption,face,Quaternion.Euler(0,yaw,0),width,height,surface,ink);
        }

        static void BuildSystems()
        {
            var systems=new GameObject("GameSystems");systems.AddComponent<GameStateManager>();systems.AddComponent<StudioAudioSystem>();systems.AddComponent<CombatJuiceVFX>();systems.AddComponent<LanCoopSession>();systems.AddComponent<WorldSignLocalizer>();
            var ui=systems.AddComponent<GameUIManager>();ui.BodyFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/03_Golos_Text.ttf");ui.DisplayFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/01_Unbounded.ttf");
            var director=new GameObject("F2_Gameplay").AddComponent<Floor2Director>();director.EntryAnchor=GameObject.Find("F2_Entry").transform;director.Boss=UnityEngine.Object.FindFirstObjectByType<HRDirectorBoss>();
            var player=new GameObject("Player_FPS");player.tag="Player";player.transform.position=new Vector3(0,.05f,20);player.transform.rotation=Quaternion.Euler(0,180,0);
            var cc=player.AddComponent<CharacterController>();cc.height=1.82f;cc.radius=.4f;cc.center=Vector3.up*.91f;
            var pivot=new GameObject("CameraPivot").transform;pivot.SetParent(player.transform,false);pivot.localPosition=Vector3.up*1.66f;
            var cam=new GameObject("MainCamera").AddComponent<Camera>();cam.tag="MainCamera";cam.transform.SetParent(pivot,false);cam.nearClipPlane=.08f;cam.farClipPlane=380;cam.fieldOfView=74;cam.gameObject.AddComponent<AudioListener>();
            var urp=cam.gameObject.AddComponent<UniversalAdditionalCameraData>();urp.renderPostProcessing=true;urp.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var fps=player.AddComponent<PlayerFPSController>();fps.PlayerCamera=cam;fps.CameraPivot=pivot;player.AddComponent<WeaponSystem>().Player=fps;
        }

        static void BuildLighting()
        {
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.60f,.62f,.62f);RenderSettings.ambientIntensity=1;
            RenderSettings.fog=false;
            RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/MoscowTwilightSky.mat");
            if(!RenderSettings.skybox)throw new System.InvalidOperationException("Moscow twilight sky material missing");
            var sun=new GameObject("Floor2_Sunset").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.35f;sun.color=new Color32(255,182,116,255);sun.shadows=LightShadows.Soft;sun.shadowStrength=.55f;sun.transform.rotation=Quaternion.Euler(14,114,0);RenderSettings.sun=sun;
            var volume=new GameObject("Floor2_SunsetGrade").AddComponent<Volume>();volume.isGlobal=true;
            const string path="Assets/Settings/Floor2_PostProcessProfile.asset";var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);var tone=profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);AssetDatabase.AddObjectToAsset(tone,profile);var color=profile.Add<ColorAdjustments>(true);color.postExposure.Override(.25f);color.contrast.Override(5);AssetDatabase.AddObjectToAsset(color,profile);var bloom=profile.Add<Bloom>(true);bloom.intensity.Override(.12f);bloom.threshold.Override(1.3f);AssetDatabase.AddObjectToAsset(bloom,profile);}
            volume.sharedProfile=profile;
            var probes=new GameObject("Floor2_LightProbes").AddComponent<LightProbeGroup>();var points=new List<Vector3>();for(int x=-20;x<=20;x+=8)for(int z=-20;z<=20;z+=8)foreach(float y in new[]{.5f,2f,3.6f})points.Add(new Vector3(x,y,z));probes.probePositions=points.ToArray();
            BuildInteriorLightingRefinement();
            SceneShadowBudget.Apply(2);
        }
    }
}
#endif
