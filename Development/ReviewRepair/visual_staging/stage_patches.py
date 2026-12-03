from pathlib import Path
import json, hashlib, shutil
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
R=[]
def patch(name,old,new,count=1):
    rel='Assets/Scripts/Editor/'+name
    target=S/'edited'/name
    if not target.exists():
        target.parent.mkdir(exist_ok=True)
        source=P/rel
        (S/'source_snapshot').mkdir(exist_ok=True)
        shutil.copy2(source,S/'source_snapshot'/name)
        target.write_text(source.read_text(encoding='utf-8-sig'),encoding='utf-8')
    text=target.read_text(encoding='utf-8')
    assert text.count(old)==count,(name,old,text.count(old),count)
    target.write_text(text.replace(old,new),encoding='utf-8')
    R.append(dict(file=rel,old=old,new=new,count=count))

n='Floor1SceneBuilder.Parity.cs'
patch(n,'center+Vector3.right*.65f+Quaternion.Euler(0,angle,0)*Vector3.back*.054f','center+Quaternion.Euler(0,angle,0)*Vector3.back*.155f')
patch(n,'new Vector3(-9.60f, 3.55f, 8.48f)','new Vector3(-9.60f, 3.55f, 9.02f)')
patch(n,'new Vector3(9.60f, 3.55f, 8.48f)','new Vector3(9.60f, 3.55f, 9.02f)')
patch(n,'                2.20f,\n                0.27f,','                1.65f,\n                0.27f,',2)
patch(n,'side * 7.05f - 1.3f','side * 7.05f')
patch(n,'new Vector3(x,gy+3.25f,.20f),new Vector3(x,gy+3.46f,.20f)','new Vector3(x,gy+3.01f,-.08f),new Vector3(x,gy+3.46f,-.08f)')
patch(n,'new Vector3(-6.42f,gy+3.15f,.19f)','new Vector3(-6.42f,gy+2.91f,-.09f)')
patch(n,'ОФИС «ЭНТРОПИК» ↗','ОФИС «ЭНТРОПИК» →')
patch(n,'ABCDEFGHIJKLMNOPQRSTUVWXYZ↑ /—«»','ABCDEFGHIJKLMNOPQRSTUVWXYZ↑→ /—«»')
patch(n,'return caption.Replace(" • "," / ").Replace(" · "," / ");','return caption.Replace(" • "," / ").Replace(" · "," / ").Replace("↗","→");')
patch(n,'{w=2.20f;h=.27f;}','{w=1.65f;h=.27f;}')
patch(n,'side*7.05f-1.3f','side*7.05f')
patch(n,'old.parent.position+Vector3.right*.65f-text.transform.forward*.054f','old.parent.position-text.transform.forward*.155f')
patch(n,'side*9.60f,3.55f,8.48f','side*9.60f,3.55f,9.02f')
patch(n,'new Vector3(-6.42f,-3.8f+3.15f,.19f)','new Vector3(-6.42f,-3.8f+2.91f,-.09f)')
patch(n,'            bool exit=name=="ExitBlade";','''            if(name=="tech_section_gate")
            {
                // A machined bridge is bolted to the central mullion, clear of the glass.
                var mount=PlaceModel(parent,"plaque_bezel",face+q*Vector3.forward*.022f,0,"Floor1_AAA/Arch_Detail");
                mount.name="GateMullionMount";mount.transform.rotation=q;
                mount.transform.localScale=new Vector3(w+.06f,(h+.06f)/.40f,.04f/.032f);
                foreach(var renderer in mount.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=mats["architectural_bronze"];
            }
            bool exit=name=="ExitBlade";''')
# The old refresh path must move its suspension rods as well as the plate.
patch(n,'            var sanctuary=GameObject.Find("HR_Veronika_SanctuaryArchitecture");','''            foreach(var rod in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if(rod.name=="ExitDropRod")
                {
                    var p=rod.position;p.z=-.08f;p.y=-3.8f+(3.01f+3.46f)*.5f;rod.position=p;
                    var scale=rod.localScale;scale.y=.225f;rod.localScale=scale;
                }
            var sanctuary=GameObject.Find("HR_Veronika_SanctuaryArchitecture");''')

n='Floor2SceneBuilder.Fitout.cs'
patch(n,'new Vector3(0,3.20f,.742f)),0,2.50f,.32f','new Vector3(0,3.20f,.84f)),0,2.15f,.28f')
n='Floor2SceneBuilder.cs'
patch(n,'Place("f2_laptop",new Vector3(0,1.025f,-7),0);','Place("f2_retro_terminal",new Vector3(-.48f,1.025f,-7.10f),0);')
patch(n,'new Vector3(0,1.025f,-6.8f),180,.70f,.10f','new Vector3(.43f,1.025f,-6.78f),180,.76f,.16f')

n='UpperFloorSceneBuilder.cs'
patch(n,'Label("F3_ValveLabel"+i,"КРИОКЛАПАН 0"+(i+1),p+new Vector3(0,.65f,.059f),180,.96f,.14f);','''Place("f3_valve_sign_bracket",p,0,folder:"Assets/Models/Floor3_CAD/");
                Label("F3_ValveLabel"+i,"КРИОКЛАПАН 0"+(i+1),p+new Vector3(1f,.65f,.133f),180,.38f,.12f);''')
patch(n,'Label("F4_Polygraph","ПОЛИГРАФ / КОМПЛАЕНС",new Vector3(-6.896f,1.75f,-5.3f),270,1.8f);','''Place("f4_room_header",new Vector3(-15,0,-4),0,parent:_root);
            Label("F4_Polygraph","ПОЛИГРАФ / КОМПЛАЕНС",new Vector3(-15,2.65f,-3.891f),180,1.8f);''')
patch(n,'new Vector3(25.896f,1.75f,-9),90,2.2f','new Vector3(25.896f,2.85f,-9),90,2.2f')
patch(n,'S4(Floor4StationKind.Coffee,"Coffee",new Vector3(19.5f,0,-2.3f));S4(Floor4StationKind.ToolSupply,"ToolSupply",new Vector3(20.5f,0,-2.3f));','''S4(Floor4StationKind.Coffee,"Coffee",new Vector3(19.5f,0,-2.3f));S4(Floor4StationKind.ToolSupply,"ToolSupply",new Vector3(20.5f,0,-2.3f));
            DeskLabel("F4_SupplyCoffee","КОФЕ / ПЕРЕРЫВ",new Vector3(19.5f,.76f,-2.75f),180,.64f,.14f);
            DeskLabel("F4_SupplyToolSupply","ПАЯЛЬНИК / СЕРВИС",new Vector3(20.5f,.76f,-2.75f),180,.64f,.14f);''')

(S/'signs.replacements.json').write_text(json.dumps(R,ensure_ascii=False,indent=2),encoding='utf-8')
print('STAGED',len(R),'exact replacements; live files unchanged')
