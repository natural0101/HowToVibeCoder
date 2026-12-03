"""Root orchestration after approved live_editor.py startup; no independent Editor launch."""
import sys,subprocess,json,time,psutil
from pathlib import Path
folder=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(folder))
from cli import command,PROJECT
launch=Path(sys.argv[1]).resolve();report=launch.with_name('campaign-input-report.json')
subprocess.run(['unity','status','--until-ready','--project-path',str(PROJECT),'--format','json'],check=True,timeout=45,stdout=subprocess.DEVNULL)
pid=json.loads((folder/'live-editor-process.json').read_text())['pid']
assert time.time()-psutil.Process(pid).create_time()<55,'Insufficient session time; do not start a campaign'
print(command('editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'),flush=True)
print(command('editor.playmode','start'),flush=True)
print(command('script','eval','--file',launch),flush=True)
subprocess.run([sys.executable,str(Path(__file__).with_name('watch_terminal.py')),str(report)],check=True,timeout=125)
