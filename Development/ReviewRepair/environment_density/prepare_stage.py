from pathlib import Path
import json, hashlib, shutil
stage=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
(stage/'Editor').mkdir(parents=True,exist_ok=True)
(stage/'backup').mkdir(exist_ok=True)
names=['Floor2SceneBuilder.cs','Floor2SceneBuilder.Lounge.cs','Floor2SceneBuilder.Lighting.cs','UpperFloorSceneBuilder.cs','UpperFloorTaskLightingBuilder.cs']
for name in names:
    original=stage/'backup'/name
    if not original.exists():shutil.copyfile(project/'Assets/Scripts/Editor'/name,original)
    s=original.read_text(encoding='utf-8-sig')
    def replace(old,new):
        global s
        if s.count(old)!=1:raise RuntimeError(f'{name}: expected unique replacement {old[:80]} found {s.count(old)}')
        s=s.replace(old,new)
    if name=='Floor2SceneBuilder.cs':
        replace('BuildArchitectureRenovated();BuildStations();BuildEmployees();BuildSystems();BuildLighting();','BuildArchitectureRenovated();BuildStations();BuildEmployees();DepartmentEnvironmentFitoutBuilder.Build(2,_props);BuildSystems();BuildLighting();')
    elif name=='Floor2SceneBuilder.Lounge.cs':
        replace('            Place("f2_acoustic_rug",new Vector3(7,.018f,4.75f));\n','')
    elif name=='Floor2SceneBuilder.Lighting.cs':
        replace('new Color32(146,124,102,255)','new Color32(132,128,119,255)')
        replace('light.intensity=1.1f;','light.intensity=.35f;')
        replace('light.range=11;light.intensity=5.5f;','light.range=9;light.intensity=8f;')
    elif name=='UpperFloorSceneBuilder.cs':
        replace('Architecture3();Gameplay3();Systems();','Architecture3();Gameplay3();DepartmentEnvironmentFitoutBuilder.Build(3,_props);Systems();')
        replace('Architecture4();Gameplay4();Systems();','Architecture4();Gameplay4();DepartmentEnvironmentFitoutBuilder.Build(4,_props);Systems();')
        replace('for(int x=-24;x<=24;x+=4)for(int z=-22;z<=22;z+=4)Place("f3_service_ceiling",new Vector3(x,4.8f,z),parent:_root);','DepartmentEnvironmentFitoutBuilder.BuildCeiling(3,_root);')
        replace('for(int x=-24;x<=24;x+=4)for(int z=-20;z<=20;z+=4)Place("f4_service_ceiling",new Vector3(x,7.2f,z),parent:_root);','DepartmentEnvironmentFitoutBuilder.BuildCeiling(4,_root);')
        replace('light.type=LightType.Point;light.color=night?new Color(.38f,.76f,.85f):new Color(.90f,.94f,1);light.intensity=night?5:12;light.range=13;light.shadows=LightShadows.None;', 'light.type=LightType.Spot;light.transform.rotation=Quaternion.Euler(90,0,0);light.spotAngle=112;light.innerSpotAngle=78;light.color=night?new Color(.64f,.76f,.82f):new Color(.90f,.94f,1);light.intensity=night?3:6;light.range=13;light.shadows=LightShadows.None;')
    elif name=='UpperFloorTaskLightingBuilder.cs':
        replace('new Vector3(x,6.6f,-13)','new Vector3(x,3.22f,-13)')
        replace('new Color(.96f,.95f,.89f),28,10,75,false','new Color(.96f,.95f,.89f),7,5.5f,90,false')
        replace('if(light.name=="CeilingLight")light.intensity=7;','if(light.name=="CeilingLight")light.intensity=6;')
        replace('new Vector3(side*14,6.8f,z)','new Vector3(side*14,z<0?3.15f:6.8f,z)')
        replace('new Color(.90f,.96f,1),32,11,90,true','new Color(.90f,.96f,1),z<0?7:32,z<0?6:11,90,true')
        replace('                Spot(root,"ViktoriaBriefingKey"','                Spot(root,"PolygraphTask",new Vector3(-20,3.13f,-6.8f),new Vector3(-20,.75f,-7),\n                    new Color(.93f,.96f,1),7,5.5f,92,true);\n                Spot(root,"ViktoriaBriefingKey"')
    (stage/'Editor'/name).write_text(s,encoding='utf-8')
print('Staged',len(names),'existing Editor sources. No live source writes.')
