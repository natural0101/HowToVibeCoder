from pathlib import Path
import os,subprocess,json,hashlib,datetime,sys
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');O=B/'checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(args):
 r=subprocess.run([str(x) for x in args],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
 assert r.returncode==0,r.stdout+r.stderr
 return r.stdout+r.stderr
oldpath=B.parent/'navigation_padding_recovery/BoundedCampaignInputDriver.cs';old=oldpath.read_text(encoding='utf-8-sig');new=(B/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
def split(s):
 a=s.index('    IEnumerator ObjectivesFloor4()');z=s.index('    IEnumerator FinishFloor4()',a);return s[:a],s[a:z],s[z:]
x,y=split(old),split(new);assert x[0]==y[0] and x[2]==y[2]
assert sha(oldpath)=='dc4f50ccb1b4075cd7adcef1665aeaf42d8e7466b764e2406df7f88ec97d259a'
station=(R/'Assets/Scripts/Runtime/Floor4/Floor4Station.cs').read_text(encoding='utf-8-sig');director=(R/'Assets/Scripts/Runtime/Floor4/Floor4Director.cs').read_text(encoding='utf-8-sig')
for needle in ['case Floor4StationKind.EvidenceReplay: d.ChooseEvidence(2);','case Floor4StationKind.LeakIntake: d.SubmitFrogs();']:assert needle in station
for needle in ['public void SubmitFrogs() => ChooseEvidence(1);','if (AuditMask != 7)','if (choice != 2)','EvidenceChoice = choice; LeaksSealed = true; Reward();','if ((KeyMask & 3) != 3)','IdentityVerified = true;']:assert needle in director
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign';parent=proof/'20261203_113731/campaign-input-report.json';r=json.loads(parent.read_text(encoding='utf-8-sig'));cp=Path(r['checkpointPath']);s=json.loads(cp.read_text(encoding='utf-8-sig'));u=json.loads(s['UpperFloorProgress'])
assert sha(cp)==r['checkpointSha256']=='65b81a25e75d15b31188c15429a8d0e947dbf36fcad1054fc217431946a89e0e'
assert u['AuditMask']==7 and u['Briefed'] and not u['LeaksSealed']
assert any(p['target']=='F4_Briefing' for p in r['plans']) and any(p['target']=='F4_AuditTerminal_0' for p in r['plans'])
prepared=O/'prepared';run(['python',B/'prepare_segment.py','--out',prepared,'--previous-report',parent,'--seconds','60'])
m=json.loads((prepared/'manifest.json').read_text());assert m['mutation_audit']=='PASS' and not m['checkpoint_installed']
sys.path.insert(0,str(B.parent/'root_qa_helpers'));import run_campaign_f4_resume_ready_v5 as phase;import play_readiness_v5 as ready
_,verification=phase.validate_prepared_manifest(prepared/'manifest.json');assert verification['parent_verified']
# Execute the exact extracted old and new IEnumerator in a small managed fixture.
template=r'''using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
public class State {
 public bool Briefed,LeaksSealed,IdentityVerified; public int AuditMask,EvidenceChoice,KeyMask,LaserMask;
 public bool ReadyForBoss=>LeaksSealed&&IdentityVerified&&(LaserMask&7)==7;
}
public class Report { public bool depthFlow=true; }
public class Fixture {
 public State D4=new State(); public Report report=new Report(); public List<string> Calls=new List<string>(); public string Refuse;
 protected void RecordTactic(string text){}
 protected string S4(string name,int index=-1)=>name+(index<0?"":"_"+index);
 protected IEnumerator CatchBatch(int n){throw new Exception("Obsolete F4 frog objective");}
 protected IEnumerator Use(string target,Func<bool> success=null){
  if(success!=null&&success())yield break; Calls.Add(target);
  if(target!=Refuse){
   if(target=="Briefing")D4.Briefed=true;
   else if(target.StartsWith("AuditTerminal_"))D4.AuditMask|=1<<int.Parse(target.Substring(target.Length-1));
   else if(target=="EvidenceReplay"&&D4.AuditMask==7){D4.EvidenceChoice=2;D4.LeaksSealed=true;}
   else if(target.StartsWith("BiometricKey_"))D4.KeyMask|=1<<int.Parse(target.Substring(target.Length-1));
   else if(target=="Polygraph"&&D4.KeyMask==3)D4.IdentityVerified=true;
   else if(target.StartsWith("LaserNode_"))D4.LaserMask|=1<<int.Parse(target.Substring(target.Length-1));
  }
  if(success!=null&&!success())throw new Exception("Native action failed: "+target);
  yield return null;
 }
 public static void Drain(IEnumerator e){while(e.MoveNext())if(e.Current is IEnumerator child)Drain(child);}
}
public class Old:Fixture { OLD_METHOD public IEnumerator Run()=>ObjectivesFloor4(); }
public class New:Fixture { NEW_METHOD public IEnumerator Run()=>ObjectivesFloor4(); }
public static class Test {
 static List<string> passed=new List<string>();
 static void Check(string name,New h,string expected){Fixture.Drain(h.Run());if(string.Join(",",h.Calls)!=expected||!h.D4.ReadyForBoss)throw new Exception(name+": "+string.Join(",",h.Calls));passed.Add(name);}
 public static void Main(){
  var historical=new Old {D4=new State{Briefed=true,AuditMask=7}};Fixture.Drain(historical.Run());
  if(!historical.Calls.Contains("Briefing")||!historical.Calls.Contains("AuditTerminal_0"))throw new Exception("Old defect not reproduced");passed.Add("Old repeated completed briefing/audits reproduced");
  Check("Actual113731 resumes at evidence",new New{D4=new State{Briefed=true,AuditMask=7}},"EvidenceReplay,BiometricKey_0,BiometricKey_1,Polygraph,LaserNode_0,LaserNode_1,LaserNode_2");
  Check("Fresh native F4 objectives",new New(),"Briefing,AuditTerminal_0,AuditTerminal_1,AuditTerminal_2,EvidenceReplay,BiometricKey_0,BiometricKey_1,Polygraph,LaserNode_0,LaserNode_1,LaserNode_2");
  Check("Partial bit masks",new New{D4=new State{Briefed=true,AuditMask=5,KeyMask=1,LaserMask=5}},"AuditTerminal_1,EvidenceReplay,BiometricKey_1,Polygraph,LaserNode_1");
  Check("Choice alone is not sealed",new New{D4=new State{Briefed=true,AuditMask=7,EvidenceChoice=2,KeyMask=3,IdentityVerified=true,LaserMask=7}},"EvidenceReplay");
  Check("Sealed native flag skips evidence",new New{D4=new State{Briefed=true,AuditMask=7,LeaksSealed=true,KeyMask=3,LaserMask=7}},"Polygraph");
  Check("All fulfilled performs zero actions",new New{D4=new State{Briefed=true,AuditMask=7,LeaksSealed=true,KeyMask=3,IdentityVerified=true,LaserMask=7}},"");
  Check("Current scene never uses obsolete frog branch",new New{report=new Report{depthFlow=false},D4=new State{Briefed=true,AuditMask=7,KeyMask=3,IdentityVerified=true,LaserMask=7}},"EvidenceReplay");
  var partial=new New{D4=new State{Briefed=true,AuditMask=1},Refuse="AuditTerminal_2"};
  try{Fixture.Drain(partial.Run());throw new Exception("Missing native result accepted");}catch(Exception ex){if(!ex.Message.StartsWith("Native action failed"))throw;}
  if(partial.D4.LeaksSealed||partial.Calls.Contains("EvidenceReplay"))throw new Exception("Evidence ran before all logs");passed.Add("Failed native action cannot advance to evidence");
  partial.Calls.Clear();partial.Refuse=null;Check("Resume after interrupted bit progress",partial,"AuditTerminal_2,EvidenceReplay,BiometricKey_0,BiometricKey_1,Polygraph,LaserNode_0,LaserNode_1,LaserNode_2");
  Console.WriteLine(JsonSerializer.Serialize(passed));
 }
}'''
fixture=O/'F4ResumeTests.cs';fixture.write_text(template.replace('OLD_METHOD',x[1]).replace('NEW_METHOD',y[1]),encoding='utf-8')
framework=max((E/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir());refs=[p for p in framework.glob('System*.dll') if not p.name.endswith('.Native.dll')]
rsp=O/'tests.rsp';rsp.write_text('\n'.join(['-nostdlib+','-target:exe',f'-out:"{O/"F4ResumeTests.dll"}"',*[f'-r:"{p}"' for p in refs],f'"{fixture}"']),encoding='utf-8');run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(rsp)])
(O/'F4ResumeTests.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':framework.name}}}),encoding='utf-8')
cases=json.loads(run([E/'NetCoreRuntime/dotnet.exe',O/'F4ResumeTests.dll']));assert len(cases)==10
# Full driver and changed readonly probe compile against current Unity assemblies.
probe=O/'ReadinessProbe.cs';probe.write_text('using System.Linq;\npublic static class ReadinessProbe { public static object Read() {\n'+ready.PROBE.removeprefix('using System.Linq;\n')+'\n} }',encoding='utf-8')
editor_rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp-Editor.rsp'),key=lambda p:p.stat().st_mtime);lines=[]
for line in editor_rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"F4Resume.Editor.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"F4Resume.Editor.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):continue
 lines.append(line)
lines.extend([f'"{probe}"',f'"{B/"BoundedCampaignInputDriver.cs"}"']);rsp=O/'editor.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8');run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(rsp)])
# Reject the exact malformed handle observed in113731; accept numeric representation.
observed=json.loads((proof/'20261203_113731/phase-setup-receipt.json').read_text())['readiness']['current'];assert observed['sceneHandle']=={}
try:ready.decode_snapshot({'stdout':json.dumps(observed)});raise AssertionError('Malformed handle accepted')
except RuntimeError as ex:assert 'numeric Unity handle' in str(ex)
assert ready.decode_snapshot({'stdout':json.dumps({**observed,'sceneHandle':-7370})})['sceneHandle']==-7370
receipt={'status':'PASS_CPU_ONLY','compiled_driver_and_readiness':'PASS','managed_extracted_objective_cases':cases,'count':len(cases),'actual_113731_checkpoint_verified':True,'native_semantics_source_verified':True,'mutation_audit':'PASS','parent_provenance':'PASS','driver_diff_only_ObjectivesFloor4':True,'native_guard_fields':['Briefed','AuditMask bits','LeaksSealed','KeyMask bits','IdentityVerified','LaserMask bits'],'EvidenceChoice_alone_not_completion':True,'legacy_frog_branch_removed':'Actual Floor4Station.LeakIntake is wrong choice1; current native audit path used in all modes','malformed_readiness_handle_rejected':True,'new_driver_sha256':sha(B/'BoundedCampaignInputDriver.cs'),'helper_sha256':sha(B.parent/'root_qa_helpers/run_campaign_f4_resume_ready_v5.py'),'readiness_sha256':sha(B.parent/'root_qa_helpers/play_readiness_v5.py'),'checkpoint_installed':False,'Assets_changed':False,'live_acceptance':False}
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
