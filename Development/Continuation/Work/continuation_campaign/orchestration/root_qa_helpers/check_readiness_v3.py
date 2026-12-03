from pathlib import Path
import json,hashlib,subprocess,os,datetime
import play_readiness_v3 as h
import play_readiness_v2 as old_h
B=Path(__file__).parent;O=B/'readiness_v3_checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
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
case('known readonly eval timeout recovers',lambda:samples([RuntimeError('script eval did not complete within its 2.699s timeout. It may still be running'),base,{**base,'frame':11,'realtime':10.1}]))
case('known compact timeout wording recovers',lambda:samples([RuntimeError('script eval did not complete within its2.699s timeout. It may still be running'),base,{**base,'frame':11,'realtime':10.1}]))
case('unrelated timeout error remains fatal',lambda:samples([RuntimeError('USER_SCRIPT_TIMEOUT unexpected mutation')],False))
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
def adaptive_timeout():
 clock=Clock();out=O/'adaptive';out.mkdir();calls=[]
 def slow(s,args,timeout):
  seconds=int(args[args.index('--timeout')+1]);calls.append((seconds,timeout,clock.now))
  assert 1<=seconds<=6 and timeout<=12-clock.now
  clock.now+=timeout
  raise RuntimeError('script eval did not complete within its 5.899s timeout. It may still be running')
 try:h.await_play_ready(Session(),out,70,lambda x:None,slow,clock.tick,clock.sleep)
 except TimeoutError:pass
 else:raise AssertionError('Repeated timeout accepted')
 assert len(calls)==2 and calls[0][0]==6 and calls[1][0]<6 and clock.now<=12
case('adaptive6s queries remain inside total12s',adaptive_timeout)
def late_session():
 session=Session();session.age=49.5;out=O/'late';out.mkdir();calls=[]
 try:h.await_play_ready(session,out,70,lambda x:None,lambda *x:calls.append(x))
 except TimeoutError:pass
 else:raise AssertionError('Late session accepted')
 assert not calls
case('age140 exit reserve rejects latequery',late_session)
def mutation_timeout_once():
 out=O/'mutation_timeout';out.mkdir();launch=out/'launch.cs';launch.write_text('class FullCampaignInputDriver {}\nreturn FullCampaignInputDriver.LaunchBounded("x",70f,"");\n');calls=[]
 def mutate(s,args,timeout):calls.append(args);raise RuntimeError('script eval did not complete within its 9.9s timeout. It may still be running')
 for _ in range(2):
  try:h.launch_driver_once(Session(),out,launch,lambda x:None,mutate)
  except RuntimeError:pass
 assert len(calls)==1 and json.loads((out/'driver-launch-attempt.json').read_text())['retry_allowed']==False
case('same known timeout never retries mutatinglaunch',mutation_timeout_once)
sources=json.loads((B/'readiness_v3_sources.json').read_text())
for entry in sources:
 assert hashlib.sha256((B/entry['frozen_predecessor']).read_bytes()).hexdigest()==entry['predecessor_sha256']
 assert hashlib.sha256((B/entry['new_helper']).read_bytes()).hexdigest()==entry['new_sha256']
assert h.PROBE==old_h.PROBE
assert h.guarded_launch_text("\nreturn FullCampaignInputDriver.LaunchBounded(\"x\",70f,\"\");\n",12345)==old_h.guarded_launch_text("\nreturn FullCampaignInputDriver.LaunchBounded(\"x\",70f,\"\");\n",12345)
old_source=(B/'play_readiness_v2.py').read_text(encoding='utf-8-sig');new_source=(B/'play_readiness_v3.py').read_text(encoding='utf-8-sig')
assert old_source[old_source.index('def launch_driver_once('):]==new_source[new_source.index('def launch_driver_once('):]
prior=json.loads((B/'readiness_v2_checks_receipt.json').read_text());assert prior['readonly_probe_compile']=='PASS' and prior['both_guarded_driver_wrappers_compile']=='PASS'
receipt={'status':'PASS_CPU_ONLY','checks':passed,'count':len(passed),'readonly_probe_compile':'UNCHANGED_FROM_V2_PASS','both_guarded_driver_wrappers_compile':'UNCHANGED_FROM_V2_PASS','prior_compile_receipt_sha256':hashlib.sha256((B/'readiness_v2_checks_receipt.json').read_bytes()).hexdigest(),'max_readonly_query_seconds':6,'max_readiness_seconds':12,'existing_watchdog_seconds':180,'original_exit_start_age':140,'driver_launch_attempts_max':1,'frozen_predecessors_unchanged':True,'sources':sources,'readiness_module_sha256':hashlib.sha256((B/'play_readiness_v3.py').read_bytes()).hexdigest(),'live_acceptance':False}
(B/'readiness_v3_checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
