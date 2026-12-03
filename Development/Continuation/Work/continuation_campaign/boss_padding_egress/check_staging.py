"""CPU-only compile/audit plus recorded-contact geometry reconciliation."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,math,csv
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr
accepted=BASE.parent/'boss_reposition/BoundedCampaignInputDriver.cs'
manifest=json.loads((BASE/'patch_manifest.json').read_text())
assert sha(accepted)==manifest['accepted_sha256']
assert sha(BASE/'BoundedCampaignInputDriver.cs')==manifest['candidate_sha256']
source=(BASE/'BoundedCampaignInputDriver.cs').read_text();previous=accepted.read_text(encoding='utf-8-sig')
for a,b in [('    bool Own(', '    void RecordPlanSlice('),('    IEnumerator Use(', '    IEnumerator CatchBatch(')]:
    assert source[source.index(a):source.index(b)]==previous[previous.index(a):previous.index(b)]
assert source[source.index('    VibeCoderNPC VisibleBossThreat()'):]==previous[previous.index('    VibeCoderNPC VisibleBossThreat()'):]
assert 'for (int i = 1; i <= 3; i++) if (!Clear(Vector3.Lerp(from, destination, i / 3f))) return false;' in source
probe_path=BASE.parent/'boss_reposition/failure083635_probe.json'
probe=json.loads(probe_path.read_text(encoding='utf-8-sig'))
assert probe['isGrounded'] and abs(probe['position'][1]-.08)<.001
wall=next(x for x in probe['nearby'] if 'WallBay_9_' in x['path'])
wall_face=wall['center'][2]-wall['size'][2]/2
gap=wall_face-probe['position'][2];physical=probe['radius'];padded=physical+.015
assert physical<gap<padded
cases=[]
for radial in probe['radial']:
    angle=radial['angle'];dz=math.sin(math.radians(angle))
    for row in radial['probes']:
        length=row['distance']
        assert len(row['hits'])==1 and row['hits'][0]['distance']==0 and 'WallBay_9_' in row['hits'][0]['path']
        # Analytic local vertical-plane check, grounded in exact wall bounds. Not a Unity replay.
        moving_away=dz<-.00001
        escape_length=(padded-gap)/(-dz) if moving_away else math.inf
        physical_wall_hit=dz>.00001 and (gap-physical)/dz<=length
        endpoint_clear=not row['point']['overlap'] and bool(row['point']['floor'])
        allowed=moving_away and not physical_wall_hit and endpoint_clear and escape_length<=.045 and escape_length<length
        if angle>=202.5:assert allowed
        else:assert not allowed
        cases.append({'angle':angle,'length':length,'old_initial_hit_m':0,'physical_sweep_hits_wall':physical_wall_hit,'endpoint_clear':endpoint_clear,'reverse_final_margin_m':escape_length if math.isfinite(escape_length) else None,'padding_escape_expected':allowed})
assert sum(c['padding_escape_expected'] for c in cases)==28
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
frames=list(csv.DictReader((proof/'20261203_083635/frames.csv').open(encoding='utf-8-sig')))
grounded_stalls=[x for x in frames if float(x['realtime'])>9.45 and abs(float(x['y'])-.08)<.001 and float(x['x'])<-14]
assert len(grounded_stalls)>=5
parent_path=proof/'20261203_080516/campaign-input-report.json'
parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
assert parent['status']=='CHECKPOINT_SAVED'
checkpoint=Path(parent['checkpointPath']);assert sha(checkpoint)==parent['checkpointSha256']
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text());assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set()
rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"BossPaddingEgress.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"BossPaddingEgress.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
assert sha(accepted)==manifest['accepted_sha256'] and sha(checkpoint)==parent['checkpointSha256']
(OUT/'geometry_cases.json').write_text(json.dumps(cases,indent=2),encoding='utf-8')
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','geometry':{'probe_sha256':sha(probe_path),'actual_radius':physical,'qa_padded_radius':padded,'wall_face_z':wall_face,'grounded_clearance':gap,'qa_margin_overlap':padded-gap,'all_recorded_sweeps_initial_hit':64,'south_clear_endpoints':28,'analytical_expected_escape_cases':28,'grounded_stall_frames':len(grounded_stalls),'interpretation':'Initial overlap of inflated QA capsule; persists on ground; not jump/ceiling'},'accepted_source_unchanged':True,'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'parent_checkpoint_sha256':sha(checkpoint),'prepared_without_checkpoint_install':str(prepared),'owning_files_written':False,'not_verified':['live physical-radius/reverse-sweep readback','native movement away from wall margin','continued boss fight'],'limits':'2-thread .NET,120s subprocess cap,no Unity launch'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=True,indent=2))
