import json,os,time
from pathlib import Path
from cli import command,evaluate

folder=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-simple-hud'
folder.mkdir(parents=True,exist_ok=True)
report={'type':'UI-only transient fixture, not campaign acceptance','shots':[]}
prefix='using UnityEngine;using HowToVibeCoder.Core;using HowToVibeCoder.Player; var g=GameStateManager.Instance;var p=PlayerFPSController.Instance;'
try:
    command('editor','set_auto_tick')
    command('editor.playmode','set_run_in_background')
    command('editor.playmode','start')
    evaluate(prefix+'g.SetScreen(GameScreen.Playing);p.RestoreSavedPose(new Vector3(-2.1f,.05f,1.85f),90f,0f,100,100);p.enabled=false;Time.timeScale=0;return Time.frameCount;','hud-fixture')
    for name,hp,stamina in [('calm',100,100),('hurt_and_running',55,63),('recovered',100,100)]:
        evaluate(prefix+f'p.Health={hp};p.Stamina={stamina};return Time.frameCount;','hud-fixture')
        time.sleep(1.3 if name=='recovered' else .2)
        state=evaluate('return new {frame=UnityEngine.Time.frameCount,labels=UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(UnityEngine.FindObjectsSortMode.None).Where(x=>x.isActiveAndEnabled && (x.name=="Cash" || x.name.StartsWith("Hud") || x.name=="FrogCount")).Select(x=>x.name+"="+x.text).ToArray(),stamina=UnityEngine.GameObject.Find("HudStaminaRow").GetComponent<UnityEngine.CanvasGroup>().alpha};','hud-inspect')
        for width,height in [(1920,1080),(1280,720)]:
            path=folder/f'{name}_{width}x{height}.png'
            capture=command('capture','game_view','--source','screen','--width',width,'--height',height,'--output-path',path)
            report['shots'].append({'path':str(path),'state':state,'capture':capture})
        print(name,state,flush=True)
finally:
    command('editor.playmode','stop')
    (folder/'evidence.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
