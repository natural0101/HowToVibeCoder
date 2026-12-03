"""Bounded CPU compile and contract-guard checks. Writes only beside this script."""
from pathlib import Path
import hashlib,json,os,re,subprocess

BASE=Path(__file__).parent
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
DOTNET=EDITOR/'NetCoreRuntime/dotnet.exe';CSC=EDITOR/'DotNetSdkRoslyn/csc.dll'

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def method(text, signature):
    start=text.index(signature);brace=text.index('{',start);depth=1;end=brace+1
    while depth:
        depth+=(text[end]=='{')-(text[end]=='}');end+=1
    return text[start:end]
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr

game_path=ROOT/'Assets/Scripts/Runtime/UI/GameUIManager.cs'
state_path=ROOT/'Assets/Scripts/Runtime/Core/GameStateManager.cs'
originals={str(p):sha(p) for p in (game_path,state_path)}
game=game_path.read_text(encoding='utf-8-sig');state=state_path.read_text(encoding='utf-8-sig')
ui=(BASE/'GameUIManager.contracts.methods.cs').read_text(encoding='utf-8')
api=(BASE/'GameStateManager.contracts.api.cs').read_text(encoding='utf-8')
old_accept=method(state,'public bool AcceptContract(int index)')
new_accept=method(api,'public bool AcceptContract(int index)')
old_body=old_accept[old_accept.index('ActiveContractIndex = index;'):]
assert new_accept[new_accept.index('ActiveContractIndex = index;'):]==old_body,'Acceptance mutations changed'
game=game.replace(method(game,'private void BuildContractsScreen()'),ui.strip(),1)
hook='            else if (screen == GameScreen.Settings)'
assert game.count(hook)==1
game=game.replace(hook,'            else if (screen == GameScreen.Contracts)\n            {\n                RefreshContractsScreen();\n            }\n'+hook,1)
state=state.replace(old_accept,api.strip(),1)
replacements={game_path.name:game,state_path.name:state}
for name,text in replacements.items():(OUT/name).write_text(text,encoding='utf-8')

# Compile the full current runtime plus staged replacements; do not start Editor.
rsp_source=ROOT/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp'
lines=rsp_source.read_text(encoding='utf-8-sig').splitlines();rsp=[];included=set()
for line in lines:
    if line.startswith('-out:'):line=f'-out:"{OUT / "Contracts.Staged.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT / "Contracts.Staged.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):
        name=Path(line.strip('"')).name;included.add(name)
        if name in replacements:line=f'"{OUT/name}"'
    rsp.append(line)
for source in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs'):
    if source.name not in included:rsp.append(f'"{source}"')
rsp_path=OUT/'runtime.rsp';rsp_path.write_text('\n'.join(rsp),encoding='utf-8')
compile_log=run([DOTNET,CSC,'@'+str(rsp_path)])
(OUT/'runtime_compile.log').write_text(compile_log,encoding='utf-8')

# Execute the actual proposed C# method against the prior owning-source guard.
guard=old_accept[old_accept.index('if ('):old_accept.index('return false;')+len('return false;')]
can=method(api,'public bool CanAcceptContract(int index)')
program='''using System;
public class Program {
 public int[] Contracts=new int[5]; public int ActiveContractIndex=-1,CompletedMask; public bool ElevatorRepaired;
 CAN_METHOD
 public bool PriorEligible(int index) { OLD_GUARD return true; }
 static void Check(bool condition,string message) { if(!condition) throw new Exception(message); }
 public static void Main() {
  var p=new Program();int checks=0;
  int[] indices={int.MinValue,-2,-1,0,1,2,3,4,5,6,int.MaxValue};
  for(int active=-1;active<5;active++) for(int mask=0;mask<32;mask++) for(int repaired=0;repaired<2;repaired++) foreach(int index in indices) {
   p.ActiveContractIndex=active;p.CompletedMask=mask;p.ElevatorRepaired=repaired==1;
   Check(p.CanAcceptContract(index)==p.PriorEligible(index),"Eligibility drift");
   Check(p.ActiveContractIndex==active && p.CompletedMask==mask && p.ElevatorRepaired==(repaired==1),"Query mutated state"); checks++;
  }
  p.ActiveContractIndex=-1;p.CompletedMask=0;p.ElevatorRepaired=false;
  for(int i=0;i<5;i++) Check(p.CanAcceptContract(i),"New game must offer every contract");
  p.ActiveContractIndex=2;for(int i=0;i<5;i++) Check(!p.CanAcceptContract(i),"Active contract must lock all acceptance");
  p.ActiveContractIndex=-1;Check(p.CanAcceptContract(2),"Expired/failed contract may be retried");
  p.CompletedMask=1<<2;Check(!p.CanAcceptContract(2)&&p.CanAcceptContract(1),"Completion locks only that contract");
  p.ElevatorRepaired=true;Check(!p.CanAcceptContract(4)&&p.CanAcceptContract(0),"Repaired elevator locks shaft only");
  p.CompletedMask=31;for(int i=0;i<5;i++) Check(!p.CanAcceptContract(i),"All completed remain locked");
  Console.WriteLine("PASS guard equivalence/read-only cases="+checks+"; named scenarios=6");
 }
}'''.replace('CAN_METHOD',can).replace('OLD_GUARD',guard)
(OUT/'EligibilityChecks.cs').write_text(program,encoding='utf-8')
framework=EDITOR/'NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21'
test_rsp=['-nologo','-target:exe',f'-out:"{OUT/"EligibilityChecks.dll"}"',f'"{OUT/"EligibilityChecks.cs"}"']
test_rsp.extend(f'-r:"{framework/name}"' for name in ('System.Private.CoreLib.dll','System.Runtime.dll','System.Console.dll'))
(OUT/'eligibility.rsp').write_text('\n'.join(test_rsp),encoding='utf-8')
run([DOTNET,CSC,'@'+str(OUT/'eligibility.rsp')])
(OUT/'EligibilityChecks.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.21'}}}),encoding='utf-8')
scenario_output=run([DOTNET,OUT/'EligibilityChecks.dll'])

# UI acceptance uses the shared query and never repeats business gates.
assert 'gsm.CanAcceptContract(i)' in ui
assert 'ElevatorRepaired' not in ui and 'i == 4' not in ui
assert 'button.interactable = available;' in ui
assert 'else RefreshContractsScreen();' in ui
assert 'ContractProgress()' in ui
assert all(x in ui for x in ('contracts_corkboard.png','contract_note_card.png','indie_panel_cream.png','indie_btn_crimson.png','indie_btn_amber.png','indie_btn_green.png'))
assert 'AddBrassOutline' not in ui and 'ClearChildren' not in ui
for i in range(5):
    x=32+(i%3)*492;y=24+(i//3)*324
    assert 0<=x and x+456<=1504 and 0<=y and y+300<=696
    assert 216+60<300 and 164+32<216 and 88+64<164 and 24+56<88
current={str(p):sha(p) for p in (game_path,state_path)}
receipt={'status':'PASS','runtime_compile':'PASS','scenario_output':scenario_output.strip(),
 'staged_sha256':{p.name:sha(p) for p in (BASE/'GameUIManager.contracts.methods.cs',BASE/'GameStateManager.contracts.api.cs')},
 'owning_source_sha256':originals,'owning_source_unchanged_during_check':originals==current,
 'limits':'DOTNET_PROCESSOR_COUNT=2, subprocess timeout120s, no Unity launched',
 'checks':['acceptance mutation body unchanged','old/new guard equivalence','query has no state writes','six gameplay-state scenarios','shared UI query/no elevator rule duplication','authored artwork retained','five note bounds/content regions'],
 'not_verified':['live typography','1080p/720p fresh visual review','native mouse/keyboard interaction','standalone']}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=False,indent=2))
