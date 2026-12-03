import sys,os,json,time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent.parent))
from cli import command,evaluate
group=sys.argv[1];width=int(sys.argv[2]) if len(sys.argv)>2 else 1920
height=width*9//16
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-menu-unification'/('typography-v1-'+str(width))
out.mkdir(parents=True,exist_ok=True)
prefix='using System.Linq;using UnityEngine;using UnityEngine.UI;using HowToVibeCoder.Core;using HowToVibeCoder.UI;var g=GameStateManager.Instance;var ui=GameUIManager.Instance;'
groups={
 'primary': [('main','g.SetScreen(GameScreen.MainMenu,true);'),('pause','g.SetScreen(GameScreen.Pause);')]+[(name,'g.SetScreen(GameScreen.Settings);ui.SelectSettingsTab('+str(i)+');') for i,name in enumerate(['audio','video','controls','network'])],
 'secondary': [('wardrobe','g.SetScreen(GameScreen.Wardrobe);'),('skins','Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="WardrobeTab_1").onClick.Invoke();'),('shop','g.SetScreen(GameScreen.Shop);'),('contracts','g.SetScreen(GameScreen.Contracts);'),('coop','g.SetScreen(GameScreen.CoopLobby);'),('knockout','g.SetScreen(GameScreen.Knockout);')],
 'other':[('victory','g.SetScreen(GameScreen.Victory);'),('slot','g.SetScreen(GameScreen.SlotMachine);'),('solder','g.SetScreen(GameScreen.SolderingMinigame);'),('dossier','g.SetScreen(GameScreen.EscapeDossier);')]
}
records=[]
for name,code in groups[group]:
 state=evaluate(prefix+code+'return new {frame=Time.frameCount,screen=g.CurrentScreen.ToString()};','menu_unification/state')
 time.sleep(.25)
 path=out/(name+'.png')
 result=command('capture','game_view','--source','screen','--width',width,'--height',height,'--output-path',path)
 records.append(dict(name=name,state=state,path=str(path),capture=result));print(name,flush=True)
(out/(group+'.json')).write_text(json.dumps(records,ensure_ascii=False,indent=2))
print(out)
