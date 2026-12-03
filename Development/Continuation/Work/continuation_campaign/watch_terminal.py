"""Root-only terminal observer: request graceful exit of the exact owned Editor."""
from pathlib import Path
import sys,json,time,psutil
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from cli import evaluate
report=Path(sys.argv[1]).resolve()
owner=Path(__file__).resolve().parents[1]/'live-editor-process.json'
pid=json.loads(owner.read_text())['pid']
p=psutil.Process(pid);birth=p.create_time()
assert p.name().lower()=='unity.exe'
deadline=time.monotonic()+120
while time.monotonic()<deadline:
 if not psutil.pid_exists(pid):raise SystemExit('Owned Editor already exited')
 assert psutil.Process(pid).create_time()==birth
 if report.exists():
  try:data=json.loads(report.read_text(encoding='utf-8-sig'))
  except json.JSONDecodeError:time.sleep(.5);continue
  if data.get('status') in {'CHECKPOINT_SAVED','PASS','FAIL'}:
   print(json.dumps({'status':data['status'],'elapsed':data.get('elapsed'),'ownedPid':pid}),flush=True)
   print(evaluate('UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(0); return true;', 'campaign-terminal-exit'),flush=True)
   raise SystemExit(0)
 time.sleep(2)
raise SystemExit('No terminal report in120seconds; launcher180second watchdog remains authoritative')
