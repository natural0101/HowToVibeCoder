from pathlib import Path
import json,shutil
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
R=[]
def patch(name,old,new,count=1):
    dst=S/'edited'/name
    if not dst.exists():
        shutil.copy2(P/'Assets/Scripts/Editor'/name,S/'source_snapshot'/name)
        dst.write_text((P/'Assets/Scripts/Editor'/name).read_text(encoding='utf-8-sig'),encoding='utf-8')
    text=dst.read_text(encoding='utf-8');assert text.count(old)==count,(name,old,text.count(old))
    dst.write_text(text.replace(old,new),encoding='utf-8')
    R.append(dict(file='Assets/Scripts/Editor/'+name,old=old,new=new,count=count))
patch('Floor2SceneBuilder.cs','            BuildInteriorLightingRefinement();','            BuildInteriorLightingRefinement();\n            SceneShadowBudget.Apply(2);')
patch('UpperFloorSceneBuilder.cs','            UpperFloorTaskLightingBuilder.Build(_floor);','            UpperFloorTaskLightingBuilder.Build(_floor);\n            SceneShadowBudget.Apply(_floor);')
patch('Floor1SceneBuilder.cs','            PrepareStaticLighting(archRoot, propsRoot, bossWallObj);','            PrepareStaticLighting(archRoot, propsRoot, bossWallObj);\n            SceneShadowBudget.Apply(1);')
patch('Floor2SceneBuilder.cs','Floor2_Daylight','Floor2_Sunset',2)
patch('Floor2SceneBuilder.cs','sun.intensity=1.2f;sun.color=new Color(1,.98f,.95f)','sun.intensity=1.35f;sun.color=new Color32(255,182,116,255)')
patch('Floor2SceneBuilder.cs','Quaternion.Euler(32,128,0)','Quaternion.Euler(14,114,0)')
patch('Floor2SceneBuilder.Lighting.cs','new Color(.66f,.69f,.73f)','new Color32(108,112,120,255)')
patch('Floor2SceneBuilder.Lighting.cs','new Color(.43f,.45f,.44f)','new Color32(146,124,102,255)')
patch('Floor2SceneBuilder.Lighting.cs','new Color(.26f,.24f,.20f)','new Color32(66,58,52,255)')
patch('Floor2SceneBuilder.Lighting.cs','Floor2_Daylight','Floor2_Sunset')
(S/'lighting.replacements.json').write_text(json.dumps(R,ensure_ascii=False,indent=2),encoding='utf-8')
print('STAGED lighting',len(R))
