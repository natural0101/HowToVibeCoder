"""Bounded CPU compile and mutation/provenance checks; no Unity or save installation."""
from pathlib import Path
import os,subprocess,json,hashlib,csv,datetime
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_074627'
parent=json.loads((proof/'campaign-input-report.json').read_text(encoding='utf-8-sig'))
checkpoint=Path(parent['checkpointPath']);data=json.loads(checkpoint.read_text(encoding='utf-8-sig'))
assert parent['status']=='CHECKPOINT_SAVED' and parent['resumed'] and parent['resumeStateMatched']
assert parent['unexpectedDisplacements']==0 and parent['initialPlayCallbacks']==0
assert sha(checkpoint)==parent['checkpointSha256'] and data['Cash']==295
accepted=BASE.parent/'dynamic_navigation/BoundedCampaignInputDriver.cs'
manifest=json.loads((BASE/'patch_manifest.json').read_text())
assert sha(accepted)==manifest['accepted_sha256']
assert sha(BASE/'BoundedCampaignInputDriver.cs')==manifest['candidate_sha256']
frames=list(csv.DictReader((proof/'frames.csv').open(encoding='utf-8-sig')))
spike=max(frames,key=lambda x:float(x['frame_ms']))
planning=max((x for x in frames if x['planning']=='1'),key=lambda x:float(x['frame_ms']))
assert spike['screen']=='MainMenu' and spike['planning']=='0'
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',proof/'campaign-input-report.json','--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text())
assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set()
rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"PlanningBudget.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"PlanningBudget.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
source=(BASE/'BoundedCampaignInputDriver.cs').read_text()
previous=accepted.read_text(encoding='utf-8-sig')
# Keep strict interactions and collision/hazard tests byte-for-byte, aside from newline normalization.
for a,b in [('    bool Own(', '    void RecordPlanSlice('),('    IEnumerator Use(', '    IEnumerator CatchBatch(')]:
    old_b='    IEnumerator Plan(' if a.startswith('    bool Own') else b
    assert source[source.index(a):source.index(b)]==previous[previous.index(a):previous.index(old_b)]
assert sha(accepted)==manifest['accepted_sha256'] and sha(checkpoint)==parent['checkpointSha256']
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS',
 'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'accepted_source_unchanged':True,
 'parent_checkpoint_sha256':sha(checkpoint),'parent_cash':295,
 'frame_evidence':{'largest_frame':spike,'largest_planning_flag_frame':planning,
 'interpretation':'3510ms was MainMenu before planning; planning flag is not an isolated CPU profiler'},
 'prepared_without_checkpoint_install':str(prepared),'owning_files_written':False,
 'not_verified':['live slice timing','live deferred-frog reselection','continued economy and campaign'],
 'limits':'2-thread .NET,120s subprocess cap,no Unity launch'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=False,indent=2))
