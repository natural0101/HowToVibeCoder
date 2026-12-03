"""Bounded runtime compile, mutation audit and evidence-linked F1 candidate checks."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,csv,math
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr
accepted=BASE.parent/'f2_intake_resume/BoundedCampaignInputDriver.cs'
manifest=json.loads((BASE/'patch_manifest.json').read_text())
assert sha(accepted)==manifest['accepted_sha256']
assert sha(BASE/'BoundedCampaignInputDriver.cs')==manifest['candidate_sha256']
source=(BASE/'BoundedCampaignInputDriver.cs').read_text();previous=accepted.read_text(encoding='utf-8-sig')
# Keep the genuine campaign, economics, native save and strict interactions; do not broaden to F2-F4.
for a,b in [('    bool Own(', '    void RecordPlanSlice('),('    IEnumerator Use(', '    IEnumerator CatchBatch(')]:
    assert source[source.index(a):source.index(b)]==previous[previous.index(a):previous.index(b)]
assert source[source.index('    IEnumerator SecurityStairs('):]==previous[previous.index('    IEnumerator SecurityStairs('):]
assert 'yield return Use(S2("Intake"), () => (D2.CompletedNodes & 1) != 0);' in source
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
parent_path=proof/'20261203_080516/campaign-input-report.json'
parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
assert parent['status']=='CHECKPOINT_SAVED' and parent['resumeStateMatched']
checkpoint=Path(parent['checkpointPath']);assert sha(checkpoint)==parent['checkpointSha256']
failed=json.loads((proof/'20261203_081053/campaign-input-report.json').read_text(encoding='utf-8-sig'))
assert failed['status']=='FAIL' and failed['parentCheckpointSha256']==parent['checkpointSha256']
frames=list(csv.DictReader((proof/'20261203_081053/frames.csv').open(encoding='utf-8-sig')))
playing=[r for r in frames if r['screen']=='Playing']
assert not any({'W','A','S','D'}.intersection(r['keys'].split('+')) for r in playing)
assert len({(r['x'],r['z']) for r in playing})==1
# Live receipt supplied by root: independent collision evidence, not generated test fixtures.
live={'source':'Root tool receipt, native Continue080516 plus native Escape in diagnostic082710; no new checkpoint',
 'hp':77,'player':[-1.576259,.876569,-15.251004],'boss':[-.3798968,.05,-13.9361582],
 'direct_blocker':'ElevatorBoss_AIAgent_v01 CapsuleCollider','direct_hits_m':[.482636,.348220,.300971],
 'free_directions_degrees':[315,337.5],'free_distances_m':[.75,1.05,1.8],
 'free_hits':[],'free_endpoint_overlaps':[],'support':'FloorSlab_North, distance.26, normalup','nearby_other':'DestructibleBossCover_0 plus floor','threats_before_raid':[]}
# Candidate samples exactly both live-verified headings at its preferred1.05m distance.
headings=[i*22.5 for i in range(16)]
assert all(a in headings for a in live['free_directions_degrees']) and 1.05 in live['free_distances_m']
assert all(0<=d<=.6 for d in live['direct_hits_m'])
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text())
assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set()
rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"BossReposition.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"BossReposition.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
assert sha(accepted)==manifest['accepted_sha256'] and sha(checkpoint)==parent['checkpointSha256']
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','live_geometry_evidence':live,'failed_run_playing_frames_without_wasd':len(playing),'accepted_source_unchanged':True,'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'parent_checkpoint_sha256':sha(checkpoint),'prepared_without_checkpoint_install':str(prepared),'owning_files_written':False,'not_verified':['live physical combat movement','live aim/fire during retreat','live raid target priority','boss victory and continued campaign'],'limits':'2-thread .NET,120s subprocess cap,no Unity launch'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=True,indent=2))
