from pathlib import Path
import json,hashlib,subprocess,os,datetime
import play_readiness_v2 as h
B=Path(__file__).parent;O=B/'readiness_v2_checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
class Session:
 pid=12345;age=20
 def check(self):pass
class Clock:
 now=0
 def tick(self):return self.now
 def sleep(self,d):self.now+=max(.01,d)
base={'pid':12345,'playing':True,'compiling':False,'updating':False,'frame':10,'realtime':10.0,'scene':'Floor1_Entropic','scenePath':'Assets/Scenes/Floor1_Entropic.unity','sceneHandle':2,'gameInstance':3,'playerInstance':4,'screen':'MainMenu','floor':1,'started':False,'pendingLoad':False,'drivers':0,'driverObjects':0}
passed=[]
def case(name,fn):fn();passed.append(name)
def samples(values,expected=True):
 clock=Clock();observed=[];sequence=iter(values);last=values[-1];out=O/('case'+str(len(passed)));out.mkdir()
 def command(s,args,timeout):
  nonlocal last
  last=next(sequence,last);clock.now+=.1
  if isinstance(last,Exception):raise last
  return {'stdout':json.dumps(last)}
 try:r=h.await_play_ready(Session(),out,70,observed.append,command,clock.tick,clock.sleep)
 except (RuntimeError,TimeoutError):assert not expected;return
 assert expected and r['status']=='READY' and len(observed)>=2
case('two advancing stable frames',lambda:samples([base,{**base,'frame':11,'realtime':10.1}]))
case('transient read-only disconnect recovers',lambda:samples([RuntimeError('EDITOR_CONNECTION_LOST'),base,{**base,'frame':11,'realtime':10.1}]))
case('frozen frames rejected',lambda:samples([base],False))
case('pending compile rejected',lambda:samples([{**base,'compiling':True}],False))
case('pending import rejected',lambda:samples([{**base,'updating':True}],False))
case('nonmenu rejected',lambda:samples([{**base,'screen':'Playing'}],False))
case('wrong pid rejected',lambda:samples([{**base,'pid':9}],False))
case('existing driver rejected',lambda:samples([{**base,'drivers':1}],False))
case('existing inactive driver object rejected',lambda:samples([{**base,'driverObjects':1}],False))
case('pending native load rejected',lambda:samples([{**base,'pendingLoad':True}],False))
case('unknown CLI failure not swallowed',lambda:samples([RuntimeError('SYNTAX_ERROR')],False))
case('new instance requires second stable sample',lambda:samples([base,{**base,'gameInstance':8,'frame':12,'realtime':10.2},{**base,'gameInstance':8,'frame':13,'realtime':10.3}]))
def once():
 out=O/'once';out.mkdir();launch=out/'launch.cs';launch.write_text('class FullCampaignInputDriver {}\nreturn FullCampaignInputDriver.LaunchBounded("x",70f,"");\n');calls=[]
 def mutate(s,args,timeout):
  assert (out/'driver-launch-attempt.json').exists();calls.append(args);raise RuntimeError('EDITOR_CONNECTION_LOST')
 for _ in range(2):
  try:h.launch_driver_once(Session(),out,launch,lambda x:None,mutate)
  except RuntimeError:pass
 assert len(calls)==1
 marker=json.loads((out/'driver-launch-attempt.json').read_text());assert marker['status']=='IPC_FAILED_OUTCOME_UNKNOWN_NO_RETRY' and not marker['retry_allowed']
case('attempt marker before IPC prevents duplicate mutation',once)
# Compile the read-only snippet and full guarded launch against existing Editor references, no Unity.
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
probe=O/'ReadinessProbe.cs';probe.write_text('using System.Linq;\npublic static class ReadinessProbe { public static object Read() {\n'+h.PROBE.removeprefix('using System.Linq;\n')+'\n} }',encoding='utf-8')
sources=json.loads((B/'readiness_v2_sources.json').read_text())
for entry in sources:
 assert hashlib.sha256((B/entry['frozen_predecessor']).read_bytes()).hexdigest()==entry['predecessor_sha256']
 entry['new_sha256']=hashlib.sha256((B/entry['new_helper']).read_bytes()).hexdigest()
 text=(B/entry['new_helper']).read_text();assert text.count('launch_driver_once(session,')==1 and 'command(session,[\'script\',\'eval\',\'--file\',launch' not in text
(B/'readiness_v2_sources.json').write_text(json.dumps(sources,indent=2),encoding='utf-8')
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
runtime=R/'Library/ScriptAssemblies/Assembly-CSharp.dll';editor_rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp-Editor.rsp'),key=lambda p:p.stat().st_mtime)
lines=[]
for line in editor_rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"Readiness.Editor.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"Readiness.Editor.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):continue
 lines.append(line)
lines.append(f'"{probe}"');rsp=O/'editor.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8')
r=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
(O/'compile.log').write_text(r.stdout+r.stderr,encoding='utf-8');assert r.returncode==0,r.stdout+r.stderr
for folder in ['navigation_padding_recovery','healing_station_probe_f3']:
 driver=(B.parent/folder/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
 body=h.guarded_launch_text('\nreturn FullCampaignInputDriver.LaunchBounded("unused-cpu-only",70f,"");\n',12345)
 wrapper=O/(folder+'.cs');wrapper.write_text(driver+'\npublic static class GuardedLaunchProbe { public static object Launch() {\n'+body+'\n} }',encoding='utf-8')
 full_lines=[line for line in lines if line!=f'"{probe}"']+[f'"{wrapper}"']
 full_rsp=O/(folder+'.rsp');full_rsp.write_text('\n'.join(full_lines),encoding='utf-8')
 r=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(full_rsp)],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
 (O/(folder+'.compile.log')).write_text(r.stdout+r.stderr,encoding='utf-8');assert r.returncode==0,r.stdout+r.stderr
receipt={'status':'PASS_CPU_ONLY','checks':passed,'count':len(passed),'readonly_probe_compile':'PASS','both_guarded_driver_wrappers_compile':'PASS','max_readiness_seconds':12,'existing_watchdog_seconds':180,'original_exit_start_age':140,'driver_launch_attempts_max':1,'frozen_predecessors_unchanged':True,'sources':sources,'readiness_module_sha256':hashlib.sha256((B/'play_readiness_v2.py').read_bytes()).hexdigest(),'live_acceptance':False}
(B/'readiness_v2_checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
