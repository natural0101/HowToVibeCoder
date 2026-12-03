import json, os, time, sys
from pathlib import Path
from cli import command, evaluate, ROOT
stage=sys.argv[1] if len(sys.argv)>1 else 'first'
folder=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-environment'/stage
folder.mkdir(parents=True,exist_ok=True)
report={}
scenes={2:'Floor2_HR',3:'Floor3_Fintech',4:'Floor4_Security'}
audit_source=(ROOT/'audio_localization/qa_signage_ru_en_zh.csx').read_text(encoding='utf-8-sig')
for floor,scene in scenes.items():
    state=evaluate(f'UnityEngine.SceneManagement.SceneManager.LoadScene("{scene}"); return true;','env-load')
    time.sleep(.8)
    state=evaluate('HowToVibeCoder.Core.LocalizationDB.SetLanguage("ru"); HowToVibeCoder.Core.GameStateManager.Instance.SetScreen(HowToVibeCoder.Core.GameScreen.Playing); return new {frame=UnityEngine.Time.frameCount, scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name};','env-live')
    source=(ROOT.parent/f'capture_floor{floor}.cs').read_text(encoding='utf-8-sig').replace('"vibecoder-campaign"','"vibecoder-review-environment", '+json.dumps(stage))
    report[scene]={'state':state,'captures':evaluate(source,f'env-capture-{floor}',timeout=60)}
    report[scene]['locales']=evaluate(audit_source,f'env-locales-{floor}',timeout=60)
    path=str(folder/f'{scene}-mechanical.json').replace('\\','/')
    report[scene]['mechanical']=evaluate(f'return HowToVibeCoder.Editor.EnvironmentReviewValidator.Capture("{path}");',f'env-mechanical-{floor}')
    (folder/'report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(scene, 'locale='+report[scene]['locales']['status'],flush=True)
print(folder)
