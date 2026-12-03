from pathlib import Path
import json,os,subprocess,re,hashlib,datetime,sys
from parent_guard import validate_active_f4_parent
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');O=B/'checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
source=(B/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');old=(B.parent/'postboss_station_f4_120841/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
assert source[source.index('    IEnumerator Wait('):source.index('    void BeginCheckpoint()')]==old[old.index('    IEnumerator Wait('):old.index('    IEnumerator Checkpoint()')]
assert source[source.index('    IEnumerator BoundedCampaign()'):]==old[old.index('    IEnumerator BoundedCampaign()'):]
assert source.count('checkpointing=true;')==1
assert source.count('BeginCheckpoint();')==2
assert 'if (Wall-wallBegin > segmentSeconds+18f)' in source
assert 'Wall-wallBegin >= segmentSeconds' in source
assert 'checkpointWallDeadline=Wall+16f' in source
managed=json.loads((B/'managed_tests_receipt.json').read_text(encoding='utf-8'));assert managed['status']=='PASS_MANAGED_EXACT_CHECKPOINT_ITERATORS' and managed['count']==9
flow=source[source.index('    IEnumerator BoundedCampaign()'):source.index('    IEnumerator ResumeFinishFloor1()')]
assert flow.count('yield return Checkpoint()')==1 and flow.index('ProbePostBossRefill());')<flow.index('yield return Checkpoint()')
assert flow.count('Fight(4,420)')==1 and 'Use(S4("Exit"))' not in flow and 'Use(S4("Verdict' not in flow
assert 'if (!postBossObservation && P.Health < (economyDefense ? 79 : 68)' in source
assert 'result.healthWasMissing' in flow and 'result.chargeWasMissing' in flow and 'if (!result.healthWasMissing && !result.chargeWasMissing)' in flow
prep=(B/'prepare_segment.py').read_text(encoding='utf-8');audit=prep[prep.index('code=re.sub('):prep.index("parent='';installed=False")];exec(audit,{'source':source,'re':re})
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign';rejected=[]
for run in ['121658','120116','113731','103329']:
 try:validate_active_f4_parent(proof/('20261203_'+run)/'campaign-input-report.json')
 except ValueError as ex:rejected.append({'run':run,'reason':str(ex)})
 else:raise AssertionError('Ineligible parent accepted: '+run)
bad=O/'must-not-create-output';p=subprocess.run(['python',str(B/'prepare_segment.py'),'--out',str(bad),'--previous-report',str(proof/'20261203_121658/campaign-input-report.json')],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
assert p.returncode!=0 and 'Frozen F4 healing requires exact genuine120841 parent' in p.stderr and not bad.exists()
rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime);lines=[];included=set()
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"PostBossF4.Runtime.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"PostBossF4.Runtime.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
 lines.append(line)
lines.extend(f'"{p}"' for p in (R/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{B/"BoundedCampaignInputDriver.cs"}"');rsp=O/'runtime.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8')
p=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120);(O/'compile.log').write_text(p.stdout+p.stderr,encoding='utf-8');assert p.returncode==0,p.stdout+p.stderr
sys.path.insert(0,str(B.parent/'root_qa_helpers'));from run_postboss_f4_checkpoint_entry_ready_v5 import validate_prepared_manifest
positive=validate_active_f4_parent(proof/'20261203_120841/campaign-input-report.json');manifest=Path((B/'prepared_path.txt').read_text(encoding='utf-8').strip());m,v=validate_prepared_manifest(manifest)
assert m['segment_seconds']==60 and m['hard_driver_deadline_seconds']==78 and not m['checkpoint_installed'] and v['parent_verified']
receipt={'status':'PASS_CPU_ONLY_CHECKPOINT_ENTRY_FIX','runtime_compile':'PASS','mutation_audit':'PASS','strict_resume_unchanged':True,'Fight_and_navigation_unchanged_from_accepted_f4_resume':True,'native_auto_and_direct_checkpoint_share_entry':True,'managed_checkpoint_cases':managed['cases'],'checkpoint_wall_deadline_seconds':16,'native_pause_save_after_refill':True,'real_ineligible_parents_rejected':rejected,'preparation_rejects_before_creating_output':True,'positive_parent':positive,'prepared_manifest':str(manifest),'driver_sha256':sha(B/'BoundedCampaignInputDriver.cs'),'helper_sha256':sha(B.parent/'root_qa_helpers/run_postboss_f4_checkpoint_entry_ready_v5.py'),'checkpoint_installed':False,'live_acceptance':False}
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8');print(json.dumps(receipt,indent=2))
