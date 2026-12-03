"""CPU-only candidate compile, mutation audit and immutable evidence reconciliation."""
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
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
parent=json.loads((proof/'20261203_062203/campaign-input-report.json').read_text(encoding='utf-8-sig'))
failed=json.loads((proof/'20261203_073556/campaign-input-report.json').read_text(encoding='utf-8-sig'))
checkpoint=Path(parent['checkpointPath']);data=json.loads(checkpoint.read_text(encoding='utf-8-sig'))
assert parent['status']=='CHECKPOINT_SAVED'
assert sha(checkpoint)==parent['checkpointSha256']==failed['parentCheckpointSha256']
assert failed['resumed'] and failed['resumeStateMatched'] and failed['initialPlayCallbacks']==0
assert data['Cash']==5 and data['OwnedWeaponsMask']==31 and data['EquippedWeapon']==4
first=list(csv.DictReader((proof/'20261203_062203/frames.csv').open(encoding='utf-8-sig')))
resumed=list(csv.DictReader((proof/'20261203_073556/frames.csv').open(encoding='utf-8-sig')))
assert first[0]['cash']=='0' and first[0]['weapon']=='Belt'
loaded=next(row for row in resumed if row['screen']=='Playing')
assert loaded['cash']=='5' and loaded['weapon']=='MicroUzi'
assert 90+150+150-15-90-280==data['Cash']

# Reuse the exact preparation mutation audit without installing any checkpoint.
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',proof/'20261203_062203/campaign-input-report.json','--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text(encoding='utf-8'))
assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']

lines=[];included=set()
for line in (ROOT/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp').read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"DynamicNavigation.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"DynamicNavigation.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
candidate=(BASE/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8')
assert candidate.count('WalkPoint(waypoint,15,true)')==2
assert candidate.count('if(walkNeedsReplan)break;')==2
assert 'if (Now - lastProgress > 2.2f) throw' in candidate
assert 'if (Wall-wallBegin > segmentSeconds+18f)' in candidate
assert sha(checkpoint)==failed['parentCheckpointSha256']
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS',
 'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),
 'proof':{'native_resume_matched':True,'parent_checkpoint_sha256':sha(checkpoint),'parent_start_cash':0,'parent_start_weapon':'Belt',
 'earnings':[90,150,150],'purchases':{'net':15,'solder':90,'uzi':280},'checkpoint_cash':5,'checkpoint_owned_mask':31,'loaded_frame':loaded},
 'failure':{'replans':failed['replans'],'routeRecoveries':failed['routeRecoveries'],'reason':failed['failure'].splitlines()[0]},
 'prepared_without_checkpoint_install':str(prepared),'owning_files_written':False,
 'not_verified':['live crowd escape','subsequent F1 navigation','campaign completion'],
 'limits':'2-thread .NET,120s subprocess cap,no Unity launch'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=False,indent=2))
