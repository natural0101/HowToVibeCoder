"""Read-only watcher: preserve genuine autosaves while the external input campaign runs."""
from pathlib import Path
import argparse,hashlib,json,time,datetime,os
p=argparse.ArgumentParser();p.add_argument('--run',type=Path,required=True);p.add_argument('--timeout',type=float,default=7200);a=p.parse_args()
source=Path(os.environ['USERPROFILE'])/'AppData/LocalLow/EntropicStudio/How to Vibe Coder/htvc_floor1_save.json'
out=a.run/'genuine-checkpoints';out.mkdir(exist_ok=True)
manifest={'method':'Read-only byte-for-byte copies of saves authored by normal gameplay during external input run','source':str(source),'run':str(a.run),'snapshots':[],'status':'WATCHING'}
seen=set();baseline=hashlib.sha256(source.read_bytes()).hexdigest() if source.exists() else None
begin=time.monotonic()
while time.monotonic()-begin<a.timeout:
 try:
  report=json.loads((a.run/'campaign-input-report.json').read_text(encoding='utf-8-sig'))
  if report['status']!='RUNNING':manifest['status']='RUN_ENDED_'+report['status'];break
  if source.exists():
   b=source.read_bytes();sha=hashlib.sha256(b).hexdigest()
   if sha!=baseline and sha not in seen:
    save=json.loads(b);again=source.read_bytes()
    if again!=b:continue
    floor=save.get('CurrentFloor');scene=save.get('SceneName')
    if floor not in [1,2,3,4]:raise ValueError('Unexpected save floor')
    name=f'{len(seen)+1:03d}_floor{floor}_{sha[:12]}.json'
    (out/name).write_bytes(b);seen.add(sha)
    manifest['snapshots'].append({'file':name,'sha256':sha,'utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'floor':floor,'scene':scene,'elapsed':report.get('elapsed'),'stage':report.get('stage'),'run_status':report['status'],'cash':save.get('Cash'),'hp':save.get('PlayerHp'),'position':save.get('PlayerPos'),'UpperFloorProgress':save.get('UpperFloorProgress')})
    (out/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8');print('Captured genuine save',name,'stage',report['stage'],flush=True)
 except (FileNotFoundError,json.JSONDecodeError,PermissionError):pass
 time.sleep(.025)
else:manifest['status']='WATCH_TIMEOUT'
(out/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8');print(manifest['status'],'snapshots',len(seen),flush=True)
