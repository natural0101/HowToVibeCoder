"""CPU-only negative acceptance tests. Never launch/input/write owner state."""
import ast, copy, json
from pathlib import Path
from finale_contract import *
from preflight import inspect

def main():
    audit=inspect(); parent=json.loads(Path(audit['parent']['checkpoint']).read_bytes()); checks=[]
    before_exit(parent,parent,0); checks.append('genuine pre-verdict parent accepted')
    completed=copy.deepcopy(parent); u=upper(completed); u['Verdict']=1; u['Finished']=True
    completed['UpperFloorProgress']=json.dumps(u); completed['Cash']+=1800; completed['StoryBeatsMask']|=2048
    completed['PlayerPos']={'x':0,'y':.19,'z':-24.2}; final_save(completed,parent); checks.append('completed synthetic contract fixture accepted (not live evidence)')
    mutations={
        'wrong floor':lambda s:s.update(CurrentFloor=3),
        'wrong scene':lambda s:s.update(SceneName='Floor3_Fintech'),
        'reward doubled':lambda s:s.update(Cash=9725),
        'damage hidden':lambda s:s.update(PlayerHp=83),
        'inventory changed':lambda s:s.update(OwnedWeaponsMask=1),
        'coffee consumed':lambda s:s.update(CoffeeCharges=2),
        'door bit absent':lambda s:s.update(StoryBeatsMask=s['StoryBeatsMask']&~2048),
        'not physically entered':lambda s:s['PlayerPos'].update(z=-22),
        'outside portal side':lambda s:s['PlayerPos'].update(x=2),
        'beyond cabin':lambda s:s['PlayerPos'].update(z=-30),
        'nonfinite pose':lambda s:s['PlayerPos'].update(x=float('nan')),
        'wrong height':lambda s:s['PlayerPos'].update(y=3),
    }
    for label,mutation in mutations.items():
        state=copy.deepcopy(completed); mutation(state)
        try: final_save(state,parent)
        except ValueError: checks.append('reject '+label)
        else: raise AssertionError('Accepted '+label)
    for field,value in [('Finished',False),('Verdict',0)]:
        state=copy.deepcopy(completed); u=upper(state); u[field]=value; state['UpperFloorProgress']=json.dumps(u)
        try: final_save(state,parent)
        except ValueError: checks.append('reject '+field)
        else: raise AssertionError('Accepted '+field)
    try: before_exit(completed,parent,1)
    except ValueError: checks.append('completed parent rejected for continuous route')
    else: raise AssertionError('Accepted already-completed parent')
    module=ast.parse(Path(__file__).with_name('run_finale.py').read_text())
    calls=[ast.unparse(node.func) for node in ast.walk(module) if isinstance(node,ast.Call)]
    assert not any(name.endswith(('.SetForegroundWindow','.ShowWindow','.AttachThreadInput','.SwitchDesktop')) for name in calls)
    checks.append('no force-foreground or desktop switching calls')
    assert delta_angle(1,359)==2 and delta_angle(359,1)==-2; checks.append('yaw wraps both ways')
    print(json.dumps({'status':'CPU_CONTRACT_PASS','count':len(checks),'checks':checks,'liveRun':False},indent=2))

if __name__=='__main__': main()
