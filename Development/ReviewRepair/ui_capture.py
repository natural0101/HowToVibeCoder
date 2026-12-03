import argparse, json, os, time
from pathlib import Path
from cli import command, evaluate

p=argparse.ArgumentParser(); p.add_argument('stage'); args=p.parse_args()
folder=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-ui'/args.stage
folder.mkdir(parents=True,exist_ok=True)
records=[]
prefix='using System.Linq; using UnityEngine; using UnityEngine.UI; using HowToVibeCoder.Core; using HowToVibeCoder.UI; var g=GameStateManager.Instance; var ui=GameUIManager.Instance; '
states=[
 ('main','LocalizationDB.SetLanguage("ru"); g.SetScreen(GameScreen.MainMenu,true);'),
 ('wardrobe','Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="Btn_Character").onClick.Invoke();'),
 ('skins','Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="WardrobeTab_1").onClick.Invoke();'),
 ('mode','HowToVibeCoder.Player.CharacterWardrobeStage.Instance.SaveAndClose(); g.SetScreen(GameScreen.MainMenu,true); ui.ShowShiftModeModal(true);'),
 ('settings','ui.ShowShiftModeModal(false); g.SetScreen(GameScreen.Settings);'),
 ('pause','g.SetScreen(GameScreen.Pause);')]
for name, code in states:
    state=evaluate(prefix+code+' return new {frame=Time.frameCount,screen=g.CurrentScreen.ToString()};','ui-state')
    time.sleep(.15)
    for w,h in [(1920,1080),(1280,720)]:
        path=folder/f'{name}_{w}x{h}.png'
        result=command('capture','game_view','--source','screen','--width',w,'--height',h,'--output-path',path)
        records.append({'name':name,'path':str(path),'state':state,'capture':result})
    print(name,flush=True)
evaluate(prefix+'g.SetScreen(GameScreen.MainMenu,true); return Time.frameCount;','ui-state')
(folder/'index.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
print(folder)
