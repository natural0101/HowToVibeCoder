#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HowToVibeCoder.Floor2;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor2SceneBuilder
    {
        static Vector3 PitchBenchPosition(float side) => new Vector3(side * 4.88f, 0f, -17.27f);

        internal static void FitPitchBenches(Scene scene)
        {
            var architecture = scene.GetRootGameObjects().Single(root => root.name == "Floor2_HR_Architecture");
            var benches = architecture.transform.Cast<Transform>().Where(t => t.name == "f2_pitch_bench")
                .OrderBy(t => t.position.x).ToArray();
            if (benches.Length != 2 || benches.Any(t => !t.GetComponent<BoxCollider>() ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t) != Models + "f2_pitch_bench.glb"))
                throw new System.InvalidOperationException("Expected two pitch bench prefabs with local box colliders.");

            // Keep the seat height and fit even the outer box corners inside the curved glass.
            for (int i = 0; i < benches.Length; i++)
            {
                var bench = benches[i];
                int side = i == 0 ? -1 : 1;
                bench.SetPositionAndRotation(PitchBenchPosition(side), Quaternion.Euler(0f, side * 115f, 0f));
                bench.localScale = new Vector3(.60f, 1f, .63f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bench);
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void BuildArchitectureRenovated()
        {
            Place("f2_floor_field",Vector3.zero,parent:_architecture);
            PhysicsBox("ContinuousWalkableFloor",new Vector3(0,-.08f,0),new Vector3(52,.16f,48));
            // Four seamless fields meet the 12m square slab with a real circular aperture.
            Place("f2_ceiling_plain",new Vector3(-16,4.4f,0),0,new Vector3(10,1,24),parent:_architecture);
            Place("f2_ceiling_plain",new Vector3(16,4.4f,0),0,new Vector3(10,1,24),parent:_architecture);
            // The authored lift crown reaches 7.145m. Enclose raised vestibules above it;
            // retain the office ceiling, boss aperture, lift transforms and all walkable geometry.
            Place("f2_ceiling_plain",new Vector3(0,4.4f,4.5f),0,new Vector3(6,1,13.5f),parent:_architecture);
            LiftCeilingVestibule(18f,24f);
            LiftCeilingVestibule(-24f,-21f);
            Place("f2_hatch_ceiling_panel",new Vector3(0,4.4f,-15),parent:_architecture);
            var hatch=Place("f2_hatch_lid",new Vector3(0,4.47f,-15),parent:_architecture);hatch.name="F2_CeilingHatch";
            foreach(float x in new[]{-2.7f,2.7f})for(int z=-5;z<=19;z+=4)Place("f2_ceiling_light",new Vector3(x,z>=18?7.25f:4.30f,z),parent:_architecture);
            foreach(float x in new[]{-21f,-12f,12f,21f})
            for(int z=-20;z<=22;z+=6)
            {
                // The interview pod spans z=-8..-3. Keep both 3.6 m channels off its glazing.
                float stripZ = z;
                if (x == 12 && z == -8) stripZ = -5.5f;
                if (x == 12 && z == -2) stripZ = -.5f;
                Place("f2_ceiling_light",new Vector3(x,4.30f,stripZ),parent:_architecture);
            }
            for(int z=-22;z<=22;z+=4)foreach(int side in new[]{-1,1})Place("f2_window_bay",new Vector3(side*26,0,z),90,collision:true,parent:_architecture);
            for(int x=-24;x<=24;x+=4)foreach(int side in new[]{-1,1})
            {
                if(Mathf.Abs(x)>4)Place("f2_window_bay",new Vector3(x,0,side*24),collision:true,parent:_architecture);
                else if(x!=0)Place("f2_window_bay",new Vector3(Mathf.Sign(x)*5.2f,0,side*24),scale:new Vector3(.4f,1,1),collision:true,parent:_architecture);
            }
            // West reception and matcha rooms, archive, studio, and quiet team-lead office.
            Partition(new Vector3(-4,0,4),new Vector3(-4,0,18),10,true);
            Partition(new Vector3(-24,0,18),new Vector3(-4,0,18),-9,true);
            Partition(new Vector3(-24,0,4),new Vector3(-4,0,4),-18,false);
            Partition(new Vector3(-16,0,4),new Vector3(-16,0,18),10,true);
            WallRun(new Vector3(-24,0,4),new Vector3(-24,0,18));
            Partition(new Vector3(-4,0,-6),new Vector3(-4,0,4),-1,true);
            Partition(new Vector3(-24,0,-6),new Vector3(-4,0,-6),-10,false);
            Partition(new Vector3(-4,0,-14),new Vector3(-4,0,-6),-10,true);
            Partition(new Vector3(-24,0,-14),new Vector3(-4,0,-14),-10,false);
            Partition(new Vector3(-8,0,-24),new Vector3(-8,0,-14),-17.5f,true);
            // East lunch / lounge, glass interview suite, and product workroom.
            Partition(new Vector3(4,0,2),new Vector3(4,0,18),9,true);
            Partition(new Vector3(4,0,18),new Vector3(24,0,18),9,true);
            Partition(new Vector3(4,0,2),new Vector3(24,0,2),17,false);
            Partition(new Vector3(4,0,-10),new Vector3(4,0,2),-3,true);
            Partition(new Vector3(4,0,-10),new Vector3(24,0,-10),19,false);
            Partition(new Vector3(8,0,-24),new Vector3(8,0,-10),-16,true);
            foreach(var zone in new[]{new Vector4(-14,11,20,14),new Vector4(14,10,20,16),new Vector4(-14,-10,20,8),new Vector4(-16,-19,16,10),new Vector4(16,-17,16,14)})OakZone(zone.x,zone.y,zone.z,zone.w);
            // Joinery and preserved planting are mounted to the actual rear room walls.
            foreach(float x in new[]{-14f,-12f,-6f})Place("f2_oak_slat_panel",new Vector3(x,0,17.88f),180,parent:_architecture);
            for(int i=0;i<3;i++)Place("f2_moss_wall",new Vector3(-23+i*2,.4f,17.88f),180,parent:_architecture);
            for(int i=0;i<4;i++)Place("f2_oak_slat_panel",new Vector3(12+i*2,0,17.88f),180,parent:_architecture);
            for(int i=0;i<3;i++)Place("f2_moss_wall",new Vector3(19+i*2,.4f,1.88f),180,parent:_architecture);
            for(int i=0;i<4;i++)Place("f2_oak_slat_panel",new Vector3(-23+i*2,0,-23.85f),0,parent:_architecture);
            Place("f2_arena_oak_floor",new Vector3(0,0,-15),parent:_architecture);
            foreach(float angle in new[]{60f,80f,100f,120f,140f,-100f,-120f,-140f})
            {
                Place("f2_arena_glass_arc",new Vector3(0,0,-15),angle,parent:_architecture);
                var radial=Quaternion.Euler(0,angle,0)*Vector3.forward*6;
                var c=PhysicsBoxObject("PitchGlazingCollision",new Vector3(0,1.575f,-15)+radial,new Vector3(2.08f,3.15f,.08f));c.transform.rotation=Quaternion.Euler(0,angle,0);
            }
            foreach (int side in new[] { -1, 1 })
                Place("f2_pitch_bench",PitchBenchPosition(side),collision:true,parent:_architecture);
            FitPitchBenches(_architecture.gameObject.scene);
            var entryPortal=Place("elevator_lobby_facade_floor2",new Vector3(0,0,22.7f),180,parent:_architecture,folder:"Assets/Models/Environment/");
            var exitPortal=Place("elevator_lobby_facade_floor2",new Vector3(0,0,-23),0,parent:_architecture,folder:"Assets/Models/Environment/");
            UpperLiftCabinBuilder.Attach(entryPortal);UpperLiftCabinBuilder.Attach(exitPortal);
            foreach(var portal in new[]{entryPortal,exitPortal})foreach(var r in portal.GetComponentsInChildren<Renderer>())
                if(r.name.IndexOf("marquee",System.StringComparison.OrdinalIgnoreCase)>=0)r.enabled=false;
            Anchor("F2_Entry",new Vector3(0,0,20));Anchor("F2_Exit",new Vector3(0,0,-22));
            BuildCity();BuildFitout();BuildLoungeMeetingZone();
            // Reception is actively used: paperwork and a real desk lamp sit on the counter.
            Place("intake_folders",new Vector3(-12.72f,1.095f,9.58f),20,folder:"Assets/Models/Floor1_AAA/Arch_Detail/");
            Place("f1_cad_desk_lamp",new Vector3(-11.25f,1.095f,9.85f),0,folder:"Assets/Models/Floor1_AAA/Arch_Detail/");
            foreach(int side in new[]{-1,1})Place("f2_product_board",new Vector3(side*6.2f,0,-21.7f),0,collision:true);
            Place("upgrade_terminal",new Vector3(-18,0,6.5f),0,collision:true,folder:"Assets/Models/Upper_CAD/");
            Station(Floor2StationKind.UpgradeTerminal,"UpgradeTerminal",new Vector3(-18,0,7.0f),new Vector3(.65f,1.6f,.5f));
            Label("F2_EntranceTitle","02  ДИЗАЙН И ПРОДУКТ",entryPortal.transform.TransformPoint(new Vector3(0,3.20f,.84f)),0,2.15f,.28f);
            Label("F2_ArchiveLabel","АРХИВ КАНДИДАТОВ",new Vector3(-3.896f,3.55f,-1),270,2,.22f);
            Label("F2_InterviewLabel","СОБЕСЕДОВАНИЯ",new Vector3(13,3.55f,-2.89f),180,2,.22f);
            Label("F2_PitchLabel","ПИТЧ-АРЕНА",exitPortal.transform.TransformPoint(new Vector3(0,3.20f,.742f)),180,2.50f,.32f);
            Label("F2_MatchaLabel","МАТЧА И ПАУЗА",new Vector3(-20,2.55f,17.80f),0,2,.22f);
        }
        static void LiftCeilingVestibule(float minZ,float maxZ)
        {
            const float top=7.35f,office=4.4f;
            float middle=(minZ+maxZ)*.5f,halfDepth=(maxZ-minZ)*.5f;
            var roof=Place("f2_ceiling_plain",new Vector3(0,top,middle),0,new Vector3(6,1,halfDepth),parent:_architecture);
            roof.name="F2_LiftVestibule_RaisedCeiling";
            // Existing CAD slab also supplies opaque vertical returns; no colliders/routes change.
            foreach(float x in new[]{-6f,6f})
            {
                var side=Place("f2_ceiling_plain",new Vector3(x,(top+office)*.5f,middle),0,new Vector3((top-office)*.5f,1,halfDepth),parent:_architecture);
                side.transform.rotation=Quaternion.Euler(0,0,90);side.name="F2_LiftVestibule_SideReturn";
            }
            foreach(float z in new[]{minZ,maxZ})
            {
                var end=Place("f2_ceiling_plain",new Vector3(0,(top+office)*.5f,z),0,new Vector3(6,1,(top-office)*.5f),parent:_architecture);
                end.transform.rotation=Quaternion.Euler(90,0,0);end.name="F2_LiftVestibule_EndReturn";
            }
        }
        static void WallRun(Vector3 a,Vector3 b,bool glass=false)
        {
            float length=Vector3.Distance(a,b);if(length<.01f)return;
            int count=glass?Mathf.CeilToInt(length/2.5f):1;
            for(int i=0;i<count;i++)Place(glass?"f2_window_bay":"f2_wall_panel",Vector3.Lerp(a,b,(i+.5f)/count),Mathf.Abs(a.z-b.z)>.1f?90:0,new Vector3(length/count/(glass?4:2),1,1),true,_architecture);
        }
        static void Partition(Vector3 a,Vector3 b,float door,bool glass)
        {
            bool alongZ=Mathf.Abs(a.z-b.z)>.1f;var direction=(b-a).normalized;
            var center=alongZ?new Vector3(a.x,0,door):new Vector3(door,0,a.z);
            WallRun(a,center-direction*1.25f,glass);WallRun(center+direction*1.25f,b,glass);
            Place("f2_door_portal",center,alongZ?90:0,parent:_architecture);
        }
        static void OakZone(float x,float z,float width,float depth)
        {
            for(float px=x-width/2+1;px<x+width/2-.1f;px+=2)
                for(float pz=z-depth/2+1;pz<z+depth/2-.1f;pz+=2)Place("f2_oak_floor_section",new Vector3(px,.005f,pz),parent:_architecture);
        }
        static void ApplyJoineryFinishes()
        {
            // These older CAD parts have flat swatches of the same oak and terrazzo as the credenza.
            const string oak = "Pale European oak", terrazzo = "Honed white terrazzo";
            var finishes = AssetDatabase.LoadAllAssetsAtPath(Models + "f2_credenza.glb")
                .OfType<Material>().Where(m => m.name == oak || m.name == terrazzo).ToDictionary(m => m.name);
            if (finishes.Count != 2)
                throw new System.InvalidOperationException("Missing authored Floor 2 oak or terrazzo finish.");
            foreach (var finish in finishes.Values)
                DepartmentWallMaterialBuilder.RequirePbr(finish, finish.name);

            foreach (var model in _architecture.Cast<Transform>().Concat(_props.Cast<Transform>()))
            {
                if (model.name != "f2_wall_panel" && model.name != "f2_oak_slat_panel" && model.name != "f2_matcha_bar") continue;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (!slots[i] || !finishes.TryGetValue(slots[i].name, out var finish)) continue;
                        slots[i] = finish;
                        changed = true;
                    }
                    if (!changed) continue;
                    renderer.sharedMaterials = slots;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
        }
        static GameObject PhysicsBoxObject(string name,Vector3 center,Vector3 size)
        {
            var go=Anchor(name,center);var c=go.gameObject.AddComponent<BoxCollider>();c.size=size;return go.gameObject;
        }
        static void BuildCity()
        {
            var city=new GameObject("F2_MoscowCityPanorama").transform;city.SetParent(_architecture,false);
            for(int side=0;side<4;side++)for(int i=0;i<7;i++)
            {
                var tower=Floor1AAAUpgradeIngestor.TryInstantiateNormalized(i==3?"f1_skyline_evolution.glb":"f1_skyline_glass_tower.glb",city,160+(i%3)*17,side*90+i*13);
                if(!tower)continue;var q=Quaternion.Euler(0,side*90,0);tower.transform.position=q*new Vector3(-115+i*38,-88,145+(i%2)*30);tower.transform.localScale=Vector3.Scale(tower.transform.localScale,new Vector3(.72f,1,.72f));
            }
        }
        static void Plant(Vector3 pos,float scale=1)
        {
            var go=Place("prop_ficus_tree",pos,folder:"Assets/Models/Environment/");
            var rs=go.GetComponentsInChildren<Renderer>();if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);go.transform.localScale*=1.8f*scale/Mathf.Max(.01f,b.size.y);b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);go.transform.position+=Vector3.up*(pos.y-b.min.y);}
        }
        static void GroundModel(GameObject model,float floorY)
        {
            var rs=model.GetComponentsInChildren<Renderer>();if(rs.Length==0)return;var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);model.transform.position+=Vector3.up*(floorY-bounds.min.y);
        }
        static void Desk(Vector3 at,int index,float yaw)
        {
            var desk=Floor1AAAUpgradeIngestor.TryBuildAtomicWorkstation(_props,true,index,true);if(!desk)return;
            foreach(Transform child in desk.transform)if(child.name.Contains("desk_empty"))foreach(var r in child.GetComponentsInChildren<Renderer>())r.enabled=false;
            Place("f2_oak_desk",Vector3.zero,parent:desk.transform);
            desk.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            foreach(Transform c in desk.transform)if(c.name.Contains("oak_desk")||c.name.Contains("ergo_chair"))AddBoundsCollider(c.gameObject);
        }
        static void BuildFitout()
        {
            int index=0;
            foreach(int side in new[]{-1,1})foreach(float x in new[]{9f,12f,15f,18f,21f})Desk(new Vector3(side*x,0,21),index++,180);
            foreach(float x in new[]{-22f,-19f,-16f,-13f})foreach(float z in new[]{-8f,-12f})Desk(new Vector3(x,0,z),index++,z==-8?180:0);
            foreach(float x in new[]{19f,22f})foreach(float z in new[]{-3f,-7f})Desk(new Vector3(x,0,z),index++,180);
            foreach(float x in new[]{13f,17f,21f})foreach(float z in new[]{-15f,-20f})Desk(new Vector3(x,0,z),index++,z==-15?180:0);
            foreach(float x in new[]{-22f,-19.5f,16f,18.5f,21f})
            {
                Place("f2_credenza",new Vector3(x,0,17.55f),180,collision:true);
                Place("f2_matcha_shelf",new Vector3(x,1.65f,17.62f),180);
                // Reserve the left credenza for the automatic coffee machine.
                if(x != -22f) Place("f2_matcha_set",new Vector3(x,1.035f,17.40f));
            }
            var coffee=Place("prop_coffee_automatic_countertop",new Vector3(-22,1.02f,17.5f),180,folder:"Assets/Models/Environment/");
            GroundModel(coffee,1.02f);
            // Keep the west pair clear of the upgrade terminal and the east pair south of the reading sofas.
            BuildCafeTable(new Vector3(-21, 0, 13), 84f, 274f);
            BuildCafeTable(new Vector3(-21, 0, 6), 96f, 267f);
            BuildCafeTable(new Vector3(21, 0, 13.5f), 88f, 262f);
            BuildCafeTable(new Vector3(10, 0, 10.6f), 99f, 272f, readingSpot: true);
            foreach(var p in new[]{new Vector3(-24,0,21),new Vector3(24,0,21),new Vector3(-6,0,17),new Vector3(6,0,17),new Vector3(-23,0,10),new Vector3(23,0,8),new Vector3(-6,0,3),new Vector3(6,0,1),new Vector3(-23,0,-11),new Vector3(23,0,-12),new Vector3(-7,0,-22),new Vector3(7,0,-22)})Plant(p);
            Place("f2_credenza",new Vector3(-19,0,-23.5f),0,collision:true);Place("f2_cafe_table",new Vector3(-19,0,-19.5f),collision:true);
            Place("f2_beanbag",new Vector3(-21,0,-20),80,collision:true);Place("f2_beanbag",new Vector3(-17,0,-20),280,collision:true);
        }

        const string TableDetailModels = "Assets/Models/Floor1_AAA/Arch_Detail/";

        static void BuildCafeTable(Vector3 position, float westYaw, float eastYaw, bool readingSpot = false)
        {
            var table = Place("f2_cafe_table", position, collision: true).transform;
            var surface = position + Vector3.up * .74f;
            if (readingSpot)
            {
                Place("f1_cad_desk_lamp", surface + new Vector3(-.03f, 0, .19f), 193f, parent: table, folder: TableDetailModels);
                PlaceSprintDeck(table, surface + new Vector3(-.085f, 0, -.055f), 78f);
                Place("porcelain_cup", surface + new Vector3(.22f, 0, -.13f), 35f, parent: table, folder: TableDetailModels);
            }
            else Place("f2_matcha_set", surface, scale: Vector3.one * .75f, parent: table);

            const float chairOffset = 1.05f;
            Place("f1_ergo_chair", position + Vector3.left * chairOffset, westYaw, Vector3.one * .8f, true, folder: "Assets/Models/Floor1_AAA/");
            Place("f1_ergo_chair", position + Vector3.right * chairOffset, eastYaw, Vector3.one * .8f, true, folder: "Assets/Models/Floor1_AAA/");
        }

        // The lamps, whiteboard and conference table arrive in different build passes.
        [InitializeOnLoadMethod]
        static void RegisterRoomDressing()
        {
            EditorSceneManager.sceneSaving -= DressRoomsOnSave;
            EditorSceneManager.sceneSaving += DressRoomsOnSave;
        }

        static void DressRoomsOnSave(Scene scene, string path)
        {
            if (path != ScenePath || Application.isPlaying) return;
            var roots = scene.GetRootGameObjects();
            var props = roots.FirstOrDefault(root => root.name == "Floor2_HR_Props");
            if (props) RefineReadingLamp(props.transform);
            var overhaul = roots.FirstOrDefault(root => root.name == "Floor2_ArchitecturalOverhaul");
            if (!overhaul) return;
            RefineKitchenPendantCones(overhaul.transform);
            DressSprintWhiteboard(overhaul.transform);
            var table = overhaul.transform.Find("Zone_03_ExecutiveMeetingRoom/Meeting_TableTop");
            const string groupName = "SprintReview";
            if (!table || table.Find(groupName)) return;

            var setting = new GameObject(groupName).transform;
            // Keep the props in metres, not in the non-uniform scale of the tabletop cube.
            setting.SetPositionAndRotation(table.TransformPoint(0, .5f, 0), table.rotation);
            setting.SetParent(table, true);
            try
            {
                float yaw = setting.eulerAngles.y;
                // The architectural pass already supplies two laptops, a carafe and folders.
                PlaceSprintDeck(setting, setting.TransformPoint(.34f, 0, -.99f), yaw - 84f);
                Place("porcelain_cup", setting.TransformPoint(-.48f, 0, .62f), yaw + 42f, parent: setting, folder: TableDetailModels);
                Place("porcelain_cup", setting.TransformPoint(.49f, 0, .34f), yaw - 62f, parent: setting, folder: TableDetailModels);
                Place("f1_cad_desk_lamp", setting.TransformPoint(.40f, 0, -1.65f), yaw + 20f, parent: setting, folder: TableDetailModels);
            }
            catch
            {
                Object.DestroyImmediate(setting.gameObject);
                throw;
            }
        }

        static void RefineReadingLamp(Transform props)
        {
            foreach (Transform table in props)
            {
                if (table.name != "f2_cafe_table") continue;
                var lamp = table.Find("f1_cad_desk_lamp");
                var pages = table.Find("PrintedSprintDeck");
                if (!lamp || !pages) continue;

                // Just below the CAD lamp's opal lens; feather the light across the print, not the opposite chair.
                var source = lamp.TransformPoint(0, .198f, .042f);
                var aim = Vector3.Lerp(new Vector3(source.x, pages.position.y, source.z), pages.position, .72f);
                var spot = FixtureSpot(lamp, "ReadingPagePool", source, aim - source);
                spot.color = new Color32(255, 227, 194, 255);
                spot.spotAngle = 92f;
                spot.innerSpotAngle = 48f;
                spot.range = .64f;
                spot.intensity = .18f;
            }
        }
    }
}
#endif
