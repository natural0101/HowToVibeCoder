from pathlib import Path
import json,time
from cli import evaluate

steps=[
 ('floor1','HowToVibeCoder.Editor.Floor1SceneBuilder.BuildAll(true); HowToVibeCoder.Editor.SceneFixesUtility.ApplyAllSceneFixes(); if(!UnityEngine.GameObject.Find("Floor1_GroundHallAndTechStairs") || !UnityEngine.GameObject.Find("Floor1_SplitFloorWithStairwell")) throw new System.Exception("F1 entrance layout missing"); return true;'),
 ('floor2','HowToVibeCoder.Editor.Floor2SceneBuilder.BuildAll(); return true;'),
 ('floor3','HowToVibeCoder.Editor.UpperFloorSceneBuilder.BuildFloor3(); return true;'),
 ('floor4','HowToVibeCoder.Editor.UpperFloorSceneBuilder.BuildFloor4(); return true;'),
]
report={}
dest=Path(__file__).parent/'rebuild-report.json'
for name,source in steps:
    start=time.monotonic()
    try: result=evaluate(source,'rebuild-'+name,timeout=180)
    except Exception as error:
        report[name]={'ok':False,'error':str(error)}
        dest.write_text(json.dumps(report,indent=2),encoding='utf-8')
        raise
    report[name]={'ok':True,'result':result,'seconds':round(time.monotonic()-start,2)}
    dest.write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(name,report[name],flush=True)
