import sys,os,json,time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent.parent))
from cli import command,evaluate
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-menu-states';out.mkdir(parents=True,exist_ok=True)
prefix='using System.Linq;using UnityEngine;using UnityEngine.UI;using HowToVibeCoder.Core;using HowToVibeCoder.UI;using HowToVibeCoder.Player;var g=GameStateManager.Instance;var ui=GameUIManager.Instance;'
records=[]
def run(code):
 value=evaluate(prefix+code,'menu_unification/state_acceptance');records.append(dict(code=code,result=value));(out/'receipt.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8');return value
def shot(name):
 path=out/(name+'.png');command('capture','game_view','--source','screen','--width','1280','--height','720','--output-path',path);print(name,flush=True)
run('g.StartNewShift(true);return g.HasStartedShift;')
for lang in ['ru','en','zh']:
 run('LocalizationDB.SetLanguage("'+lang+'");g.RestoreContracts(new GameStateManager.ContractSaveState());g.ElevatorRepaired=false;g.SetScreen(GameScreen.Contracts);return g.CurrentScreen.ToString();')
 time.sleep(.25);shot(lang+'-contracts-available')
 state=run('Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="Contract_1").onClick.Invoke();g.SetScreen(GameScreen.Contracts);return new {active=g.ActiveContractIndex,buttons=Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b=>b.name.StartsWith("Contract_")).OrderBy(b=>b.name).Select(b=>new{b.name,b.interactable,text=b.GetComponentInChildren<Text>().text}).ToArray()};')
 records.append(dict(language=lang,active_callback=state));shot(lang+'-contracts-active')
 run('g.RestoreContracts(new GameStateManager.ContractSaveState{CompletedMask=1,CompletedContracts=1});g.ElevatorRepaired=true;g.SetScreen(GameScreen.Pause);g.SetScreen(GameScreen.Contracts);return g.CanAcceptContract(4);');shot(lang+'-contracts-completed')
 run('g.SetScreen(GameScreen.Playing);PlayerFPSController.Instance.TakeDamage(99999,PlayerFPSController.Instance.transform.position);return g.CurrentScreen.ToString();');shot(lang+'-knockout')
 records.append(dict(language=lang,recovery=run('Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="Btn_KnockoutRecover").onClick.Invoke();return new{screen=g.CurrentScreen.ToString(),health=PlayerFPSController.Instance.Health};')))
 run('g.SetScreen(GameScreen.EscapeDossier);return g.CurrentScreen.ToString();');shot(lang+'-dossier')
run('LocalizationDB.SetLanguage("ru");g.SetScreen(GameScreen.Pause);return g.CurrentScreen.ToString();')
for btn in ['Btn_PauseSettings','Btn_SettingsDone','Btn_PauseChar','BtnDone','Btn_Resume']:
 records.append(dict(button=btn,result=run('Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="'+btn+'").onClick.Invoke();return g.CurrentScreen.ToString();')))
(out/'receipt.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(records,ensure_ascii=True))
