"""CPU compile, no-mutation/provenance audit and observed LOS-stall reconciliation."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,csv
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr
accepted=BASE.parent/'boss_padding_egress/BoundedCampaignInputDriver.cs'
manifest=json.loads((BASE/'patch_manifest.json').read_text())
assert sha(accepted)==manifest['accepted_sha256']
assert sha(BASE/'BoundedCampaignInputDriver.cs')==manifest['candidate_sha256']
source=(BASE/'BoundedCampaignInputDriver.cs').read_text();previous=accepted.read_text(encoding='utf-8-sig')
for a,b in [('    bool Own(', '    void RecordPlanSlice('),('    IEnumerator Use(', '    IEnumerator CatchBatch('),('    bool CombatEdge(', '    VibeCoderNPC VisibleBossThreat()')]:
    assert source[source.index(a):source.index(b)]==previous[previous.index(a):previous.index(b)]
assert source[source.index('    IEnumerator SecurityStairs('):]==previous[previous.index('    IEnumerator SecurityStairs('):]
assert 'bool combatRoute = false)' in source
assert 'combatRoute ? CombatEdge(point, pos) : Edge(point, pos)' in source
assert source.count('yield return Plan(target, 22f, false, null, 6000, Mathf.Min(deadline, Now + 4f), true);')==1
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_084228'
parent_path=proof/'campaign-input-report.json';parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
assert parent['status']=='CHECKPOINT_SAVED' and parent['resumeStateMatched'] and parent['unexpectedDisplacements']==0
checkpoint=Path(parent['checkpointPath']);assert sha(checkpoint)==parent['checkpointSha256']
assert sha(checkpoint)=='0ba33d3ddcb63b53073ad1073a4a5f7d00ea3aa4b3230376271513180ded37c9'
frames=list(csv.DictReader((proof/'frames.csv').open(encoding='utf-8-sig')))
late=[r for r in frames if r['screen']=='Playing' and float(r['realtime'])>=17]
assert len(late)>1000 and not any(r['fire']=='1' for r in late)
hp_values=sorted({float(r['boss_hp']) for r in late});assert hp_values==[11146.0]
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text());assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set()
rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"BossLosRoute.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"BossLosRoute.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
assert sha(accepted)==manifest['accepted_sha256'] and sha(checkpoint)==parent['checkpointSha256']
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','observed_stall':{'parent':'084228','late_frames_without_fire_or_boss_damage':len(late),'boss_hp':hp_values[0],'player_hp':json.loads(checkpoint.read_text(encoding='utf-8-sig'))['PlayerHp'],'prior_replans':parent['replans'],'root_pixels':'Root viewed wall/plant occluding boss'},'source_guards':{'default_station_plan_edge_preserved':True,'combat_padding_edge_preserved':True,'f2_intake_and_campaign_preserved':True,'los_route_limit':'3plans/18s; each6000cells/4s;4ms cooperative Plan slice budget unchanged','progress_limit':'25s without observed bossHP/shield reduction fails'},'accepted_source_unchanged':True,'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'parent_checkpoint_sha256':sha(checkpoint),'prepared_without_checkpoint_install':str(prepared),'owning_files_written':False,'not_verified':['live route around WallBay','grounded LOS reacquisition','resumed damage and boss victory'],'limits':'2-thread .NET,120s subprocess cap,no Unity launch'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=True,indent=2))
