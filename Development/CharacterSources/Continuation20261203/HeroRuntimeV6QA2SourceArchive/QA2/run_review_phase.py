"""ROOT ONLY. Existing bounded Editor; never launch or extend it."""
from pathlib import Path
import argparse,json,os,re,subprocess,sys,time,psutil
base=Path(__file__).resolve().parent
sys.path.insert(0,str(base.parents[1]))
from cli import command,evaluate
parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('phase',choices=('hardware','wardrobe','runtime','neck'));parser.add_argument('--run-id',required=True);args=parser.parse_args()
assert re.fullmatch(r'[A-Za-z0-9_-]{1,60}',args.run_id),'Unsafe run ID'
output=Path(os.environ['TEMP'])/'teamon-codex-artifacts'/'hero-runtime-v1'/args.run_id
assert not output.exists() or not any(output.iterdir()),'Use fresh run ID'
owner=json.loads((base.parent.parent/'live-editor-process.json').read_text());process=psutil.Process(owner['pid']);assert process.name().lower()=='unity.exe' and owner['desktop'].startswith('VibeReview_')
cmd=process.cmdline();project=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
assert '-projectPath' in cmd and Path(cmd[cmd.index('-projectPath')+1]).resolve()==project
assert '-logFile' in cmd and Path(cmd[cmd.index('-logFile')+1]).resolve()==Path(owner['log']).resolve()
remaining=180-(time.time()-process.create_time());assert remaining>(125 if args.phase=='runtime' else 110),f'Only{remaining:.1f}s remain; fresh bounded session required, no extensions'
def run(phase,run_id):subprocess.run([sys.executable,str(base/'root_acceptance/run_root.py'),phase,'--root-owned-session','--run-id',run_id],check=True,timeout=110 if phase=='runtime' else 100)
print(command('editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'),flush=True)
print(evaluate('if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Expected Edit"); if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new System.Exception("Dirty scene"); UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity"); return true;',args.run_id+'-open',timeout=12),flush=True)
if args.phase=='hardware':run('registry',args.run_id+'-registry')
print(command('editor.playmode','start'),flush=True)
last=-1;deadline=time.monotonic()+25
while time.monotonic()<deadline:
 frame=evaluate('return UnityEngine.Application.isPlaying && !UnityEditor.EditorApplication.isCompiling && !UnityEditor.EditorApplication.isUpdating ? UnityEngine.Time.frameCount : -1;',args.run_id+'-ready',timeout=8)
 if isinstance(frame,int) and frame>last and last>=1:break
 last=frame if isinstance(frame,int) else -1;time.sleep(.25)
else:raise RuntimeError('No advancing frames')
try:run(args.phase,args.run_id)
finally:print(command('console','status'),flush=True)
