from pathlib import Path
import json
S=Path(__file__).parent
R=[]
def patch(name,old,new,count=1):
 p=S/'edited'/name;t=p.read_text(encoding='utf-8');assert t.count(old)==count,(name,t.count(old),old);p.write_text(t.replace(old,new),encoding='utf-8');R.append(dict(file='Assets/Scripts/Editor/'+name,old=old,new=new,count=count))

n='Floor1SceneBuilder.cs'
start='        internal static void InstallLoreScreen('
t=(S/'edited'/n).read_text();a=t.index(start);b=t.index('        private static void SpawnStationLandmark',a)
patch(n,t[a:b],'''        internal static void InstallLoreScreen(Transform parent, string design, Vector3 position, float yaw, float width, float height)
        {
            if(design!="noc_server_telemetry")throw new InvalidOperationException("No manufactured monitor for "+design);
            var screen=TryInstantiateEditorGlb("Assets/Models/Floor1_AAA/f1_noc_display.glb",parent);
            if(!screen)throw new FileNotFoundException("Missing recessed NOC monitor CAD");
            screen.name="Display_"+design;
            screen.transform.localPosition=position;
            // CAD LCD faces +Z after glTFast conversion; the rack front faces -Z.
            screen.transform.localRotation=Quaternion.Euler(0,yaw+180,0);
            screen.transform.localScale=Vector3.one;
        }

''')
n='Floor2SceneBuilder.Fitout.cs'
patch(n,'            BuildCity();BuildFitout();BuildLoungeMeetingZone();','''            BuildCity();BuildFitout();BuildLoungeMeetingZone();
            // Reception is actively used: paperwork and a real desk lamp sit on the counter.
            Place("intake_folders",new Vector3(-12.72f,1.095f,9.58f),20,folder:"Assets/Models/Floor1_AAA/Arch_Detail/");
            Place("f1_cad_desk_lamp",new Vector3(-11.25f,1.095f,9.85f),0,folder:"Assets/Models/Floor1_AAA/Arch_Detail/");
            foreach(int side in new[]{-1,1})Place("f2_product_board",new Vector3(side*6.2f,0,-21.7f),0,collision:true);
            Place("upgrade_terminal",new Vector3(-18,0,6.5f),0,collision:true,folder:"Assets/Models/Upper_CAD/");
            Station(Floor2StationKind.UpgradeTerminal,"UpgradeTerminal",new Vector3(-18,0,7.0f),new Vector3(.65f,1.6f,.5f));''')
# This partial file now references the existing floor enum explicitly.
patch(n,'using UnityEngine;','using UnityEngine;\nusing HowToVibeCoder.Floor2;')

n='UpperFloorSceneBuilder.cs'
patch(n,'Place("f3_trading_terminal",new Vector3(x,0,z),0,collision:true);','Place(((int)(x+z)&1)==0?"f3_trading_terminal_0":"f3_trading_terminal_1",new Vector3(x,0,z),0,collision:true);')
patch(n,'Place("f3_trading_terminal",new Vector3(-8,0,14),180,collision:true);','Place("f3_trading_terminal_1",new Vector3(-8,0,14),0,collision:true);')
patch(n,'Place("f3_trading_terminal",new Vector3(0,0,-7),180,collision:true);','Place("f3_trading_terminal_0",new Vector3(0,0,-7),0,collision:true);')
patch(n,'"КРИОКЛАПАН 0"+(i+1)','"КЛАПАН "+new[]{"I","II","III"}[i]')
patch(n,'            for(int i=0;i<4;i++)Place("f3_gpu_rack",new Vector3(-2.8f+i*1.85f,-2.4f,-17),0);','''            for(int i=0;i<4;i++)Place("f3_gpu_rack",new Vector3(-2.8f+i*1.85f,-2.4f,-17),0);
            // Service equipment follows the rear wall, preserving the arena and valve approaches.
            foreach(float x in new[]{-22f,-18f,-14f,14f,18f,22f})
            {
                Place("f3_power_cabinet",new Vector3(x,0,-23.45f),0,collision:true);
                Place("f3_copper_trunk",new Vector3(x,0,-22.6f),0,parent:_root);
            }
            foreach(float x in new[]{-22f,-18f,-14f})
            {
                Place("f4_archive_cabinet",new Vector3(x,0,22.95f),180,collision:true,folder:"Assets/Models/Floor4_CAD/");
            }''')
patch(n,'            Supply3(new Vector3(-22,0,-4),Floor3StationKind.Coffee,"КОФЕ / ПЕРЕРЫВ");','''            Place("upgrade_terminal",new Vector3(-22,0,-1),0,collision:true,folder:"Assets/Models/Upper_CAD/");
            S3(Floor3StationKind.UpgradeTerminal,"UpgradeTerminal",new Vector3(-22,0,-.5f));
            Supply3(new Vector3(-22,0,-4),Floor3StationKind.Coffee,"КОФЕ / ПЕРЕРЫВ");''')
patch(n,'Place("f4_polygraph",new Vector3(x,0,-7),180,collision:true);','Place("f4_polygraph",new Vector3(x,0,-7),0,collision:true);')
patch(n,'new Vector3(x,0,-8),0,new Vector3(.9f,.9f,.9f)','new Vector3(x,0,-5.85f),180,new Vector3(.9f,.9f,.9f)')
patch(n,'foreach(float x in new[]{15f,18f,21f,24f})Place("f2_archive_cabinet",new Vector3(x,0,-9),180,collision:true,folder:"Assets/Models/Floor2_CAD/");','''foreach(float x in new[]{15f,18f,21f,24f})Place("f4_archive_cabinet",new Vector3(x,0,-9),0,collision:true);
            foreach(float x in new[]{15f,18f,21f,24f})Place("f4_archive_cabinet",new Vector3(x,0,-17.5f),0,collision:true);
            foreach(float x in new[]{17f,22f})Place("f4_evidence_bench",new Vector3(x,0,-13),0,collision:true);
            // Intake lounge and acoustic joinery turn the security foyer into a used workplace.
            foreach(float x in new[]{-22f,-19f})
            {
                Place("f2_lounge_sofa",new Vector3(x,0,20.7f),180,collision:true,folder:"Assets/Models/Floor2_CAD/");
                Place("f4_archive_cabinet",new Vector3(x,0,23.2f),180,collision:true);
            }
            Place("f2_low_table",new Vector3(-20.5f,0,18.9f),0,collision:true,folder:"Assets/Models/Floor2_CAD/");
            foreach(float x in new[]{-23f,-21f,-19f,-17f,-15f,-13f})Place("f2_oak_slat_panel",new Vector3(x,0,23.82f),180,parent:_root,folder:"Assets/Models/Floor2_CAD/");''')
patch(n,'            S4(Floor4StationKind.LeakIntake,"LeakIntake",new Vector3(-13,0,12.7f));','''            Place("f4_contract_lectern",new Vector3(-14.4f,0,12.7f),0,collision:true);
            Place("f4_contract_lectern",new Vector3(-11.6f,0,12.7f),0,collision:true);
            S4(Floor4StationKind.LeakIntake,"LeakIntake",new Vector3(-14.4f,0,12.7f));
            S4(Floor4StationKind.EvidenceReplay,"EvidenceReplay",new Vector3(-11.6f,0,12.7f));
            DeskLabel("F4_PersonalKeys","ЛИЧНЫЕ КЛЮЧИ",new Vector3(-14.4f,1.11f,12.89f),180,.63f,.12f);
            DeskLabel("F4_ServiceReplay","СЕРВИСНЫЙ ТОКЕН",new Vector3(-11.6f,1.11f,12.89f),180,.63f,.12f);
            var auditPositions=new[]{new Vector3(-22.8f,0,-5.3f),new Vector3(21.3f,0,6),new Vector3(15,0,-4)};
            for(int i=0;i<auditPositions.Length;i++)
            {
                var at=auditPositions[i];Place("upgrade_terminal",at,0,collision:true,folder:"Assets/Models/Upper_CAD/");
                S4(Floor4StationKind.AuditTerminal,"AuditTerminal_"+i,at+Vector3.forward*.5f,i);
                Label("F4_AuditLabel_"+i,"АУДИТ / 0"+(i+1),at+new Vector3(0,1.76f,.07f),180,.56f,.12f);
            }''')
# Auditing machines receive a dedicated screen skin in the subsequent material pass.
patch(n,'            S4(Floor4StationKind.Exit,"ExitStation",new Vector3(0,0,-22),size:new Vector3(1.8f,2,.7f));','''            Place("upgrade_terminal",new Vector3(22,0,-3),0,collision:true,folder:"Assets/Models/Upper_CAD/");
            S4(Floor4StationKind.UpgradeTerminal,"UpgradeTerminal",new Vector3(22,0,-2.5f));
            S4(Floor4StationKind.Exit,"ExitStation",new Vector3(0,0,-22),size:new Vector3(1.8f,2,.7f));''')
patch(n,'night?new Color(.12f,.21f,.28f):new Color(.39f,.48f,.55f)','night?new Color(.20f,.24f,.27f):new Color(.40f,.43f,.46f)')
patch(n,'night?new Color(.06f,.12f,.15f):new Color(.26f,.32f,.38f)','night?new Color(.12f,.16f,.18f):new Color(.27f,.29f,.31f)')
patch(n,'sun.color=new Color(.60f,.76f,1)','sun.color=night?new Color(.60f,.76f,1):new Color(.82f,.88f,.94f)')
patch(n,'new Color(.80f,.91f,1);light.intensity','new Color(.90f,.94f,1);light.intensity')

(S/'environment.replacements.json').write_text(json.dumps(R,ensure_ascii=False,indent=2),encoding='utf-8')
print('STAGED environment',len(R))
