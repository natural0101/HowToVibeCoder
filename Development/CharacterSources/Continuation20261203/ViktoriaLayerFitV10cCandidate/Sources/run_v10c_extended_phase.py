"""ROOT ONLY phase for an already-owned bounded live_editor session. Never launches Unity."""
from pathlib import Path
import sys,time,json,hashlib
stage=Path(__file__).resolve().parent
sys.path.insert(0,str(stage.parents[1]))
from cli import command as raw_command
phase_deadline=time.monotonic()+75
def command(*args,timeout=90):
 remaining=phase_deadline-time.monotonic()
 if remaining<18:raise RuntimeError('Scoped phase 75-second deadline: no further call allowed')
 args=list(map(str,args))
 if '--timeout' in args:
  i=args.index('--timeout')+1;args[i]=str(int(min(float(args[i]),remaining-16)))
 return raw_command(*args,timeout=min(timeout,remaining-1))
def evaluate(code,name,timeout=10):
 path=stage/(name+'.cs');path.write_text(code,encoding='utf-8');return command('script','eval','--file',path,'--timeout',timeout,timeout=timeout+15)
project=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
paths=[project/'Assets/Scenes/Floor4_Security.unity',project/'Assets/Models/Floor4_Characters/f4_hr_viktoria.glb']
before={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in paths}
print(command('editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'),flush=True)
print(evaluate('if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Expected Edit"); if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new System.Exception("Dirty scene"); UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor4_Security.unity"); return true;', 'viktoria-normal-probe-open',timeout=12),flush=True)
print(command('editor.playmode','start'),flush=True)
deadline=time.monotonic()+25;last=-1
while time.monotonic()<deadline:
 try:value=evaluate('return UnityEngine.Application.isPlaying && !UnityEditor.EditorApplication.isCompiling && !UnityEditor.EditorApplication.isUpdating ? UnityEngine.Time.frameCount : -1;', 'viktoria-normal-probe-ready',timeout=10)
 except RuntimeError as error:
  print('Readiness query pending: '+str(error)[-200:],flush=True);time.sleep(.25);continue
 if isinstance(value,int) and value>last and last>=1:break
 last=value if isinstance(value,int) else -1;time.sleep(.25)
else:raise RuntimeError('No advancing play frames')
console='var t=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.LogEntries"); var m=t.GetMethod("GetCountsByType",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic); var a=new object[]{0,0,0};m.Invoke(null,a);return new{errors=(int)a[0],warnings=(int)a[1],logs=(int)a[2]};'
console_before=evaluate(console,'viktoria-normal-console',timeout=10);print({'consoleBefore':console_before},flush=True)
allowed={'preview_v10c_ext_lod2_baseline.cs', 'preview_v10c_ext_idle_mid.cs', 'preview_v10c_ext_collar_extreme.cs', 'preview_v10c_ext_lod1_baseline.cs', 'preview_v10c_ext_profile.cs', 'preview_v10c_ext_cuff_extend.cs', 'preview_v10c_ext_cuff_twist.cs', 'preview_v10c_ext_left_collar.cs', 'preview_v10c_ext_left_cuff.cs', 'preview_v10c_ext_cuff_flex.cs'}
views=sys.argv[1:] or ['preview_v10c_ext_left_cuff.cs', 'preview_v10c_ext_left_collar.cs', 'preview_v10c_ext_profile.cs']
if not 1<=len(views)<=3:raise ValueError("Maximum3views per bounded phase")
phase_start=time.monotonic()
for name in views:
 if time.monotonic()-phase_start>60:raise RuntimeError('Scoped phase 60-second work window exceeded')
 if name not in allowed:raise ValueError('Not an exact scoped probe/capture')
 print({'script':name,'result':command('script','eval','--file',stage/name,'--timeout','15',timeout=20)},flush=True)
console_after=evaluate(console,'viktoria-normal-console',timeout=10);print({'consoleAfter':console_after},flush=True)
after={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in paths}
report={'status':'TRANSIENT_V10C_CAPTURED_REVIEW_PENDING','views':views,'sourceFilesUnchanged':before==after,'consoleBefore':console_before,'consoleAfter':console_after,'noAssetSaveRequested':True}
(stage/'v10c_extended_phase_receipt.json').write_text(json.dumps(report,indent=2));print(report,flush=True)
assert before==after,'Scene/source changed during no-save diagnostic'
if isinstance(console_before,dict) and isinstance(console_after,dict) and 'errors' in console_after:assert console_after['errors']<=console_before['errors'],'New console errors during probe'
