from pathlib import Path
import json,os,subprocess,re,hashlib,datetime,sys
from parent_guard import validate_active_f4_parent
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');O=B/'checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
source=(B/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');old=(B.parent/'healing_station_probe_f3/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
assert source[source.index('    IEnumerator Wait('):source.index('    IEnumerator BoundedCampaign()')]==old[old.index('    IEnumerator Wait('):old.index('    IEnumerator BoundedCampaign()')]
assert source[source.index('    IEnumerator ResumeFinishFloor1()'):]==old[old.index('    IEnumerator ResumeFinishFloor1()'):]
flow=source[source.index('    IEnumerator BoundedCampaign()'):source.index('    IEnumerator ResumeFinishFloor1()')]
assert 'yield return Fight(' not in flow and 'yield return Checkpoint(' not in flow and 'Use(S4("BossStart")' not in flow
assert flow.count('yield return Press(Key.H)')==1 and flow.count('yield return ProbeHealingPress(station, ')==3
assert flow.index('yield return NavigatePoint(new Vector3(10, 3.25f, -22))') < flow.index('Natural F4 boss damage at exposed rear balcony')
assert 'if (!HealingAttackLine("exposed-rear-before-damage"))' in flow
assert 'yield return SecurityStairs(false)'  in flow and 'Mathf.Abs(D4.Boss.RemainingDroneHealth - initialShield)' in flow
prep=(B/'prepare_segment.py').read_text(encoding='utf-8');audit=prep[prep.index("code=re.sub("):prep.index("parent='';installed=False")]
exec(audit,{'source':source,'re':re})
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign';rejected=[]
for run in ['120116','113731','103329']:
 try:validate_active_f4_parent(proof/('20261203_'+run)/'campaign-input-report.json')
 except ValueError as ex:rejected.append({'run':run,'reason':str(ex)})
 else:raise AssertionError('Ineligible real checkpoint accepted: '+run)
bad=O/'must-not-create-output';p=subprocess.run(['python',str(B/'prepare_segment.py'),'--out',str(bad),'--previous-report',str(proof/'20261203_120116/campaign-input-report.json')],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
assert p.returncode!=0 and 'Frozen F4 healing requires exact genuine120841 parent' in p.stderr and not bad.exists()
rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime);lines=[];included=set()
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"HealingF4.Runtime.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"HealingF4.Runtime.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
 lines.append(line)
lines.extend(f'"{p}"' for p in (R/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{B/"BoundedCampaignInputDriver.cs"}"');rsp=O/'runtime.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8')
p=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120);(O/'compile.log').write_text(p.stdout+p.stderr,encoding='utf-8');assert p.returncode==0,p.stdout+p.stderr
sys.path.insert(0,str(B.parent/'root_qa_helpers'))
from run_healing_f4_exposed_ready_v5 import validate_prepared_manifest
positive_parent=validate_active_f4_parent(proof/'20261203_120841/campaign-input-report.json')
prepared_manifest=Path((B/'prepared_path.txt').read_text(encoding='utf-8').strip())
m,v=validate_prepared_manifest(prepared_manifest)
assert m['segment_seconds']==60 and m['hard_driver_deadline_seconds']==78 and not m['checkpoint_installed'] and v['parent_verified']
assert m['parent_checkpoint_sha256']==positive_parent['parent_checkpoint_sha256']=='1df66fd2a9c7f6a95e3f2970865d3f0370a73618a6f1783de4443c6fd912aff8'
receipt={'status':'PASS_CPU_ONLY_EXPOSED_ROUTE_EXACT_PARENT_120841','runtime_compile':'PASS','mutation_audit':'PASS','strict_resume_unchanged':True,'navigation_unchanged_from_accepted_F3':True,'real_ineligible_parents_rejected':rejected,'preparation_rejects_before_creating_output':True,'active_parent_positive_provenance_test':positive_parent,'prepared_manifest':str(prepared_manifest),'no_boss_start_or_shooting':True,'native_stairs_descent_if_upper':True,'native_E_H_E_E':'same accepted denial assertions; boss health and drone shield remain unchanged','driver_sha256':sha(B/'BoundedCampaignInputDriver.cs'),'helper_sha256':sha(B.parent/'root_qa_helpers/run_healing_f4_exposed_ready_v5.py'),'checkpoint_installed':False,'manifest_issued':True,'live_acceptance':False}
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
