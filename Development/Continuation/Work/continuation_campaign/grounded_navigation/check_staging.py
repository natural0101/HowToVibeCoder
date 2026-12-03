"""Compile grounding candidate and audit strict guard, mutation, and actual093528 trace."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,csv,difflib
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');EDITOR=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(args):
    r=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,capture_output=True,text=True,encoding='utf-8',timeout=120)
    if r.returncode:raise RuntimeError(r.stdout+r.stderr)
    return r.stdout+r.stderr
oldpath=BASE.parent/'receipt_json_v2/BoundedCampaignInputDriver.cs';old=oldpath.read_text(encoding='utf-8-sig');source=(BASE/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
assert sha(oldpath)=='8dcaf4808f9cc2c57be197fcaa802e9f63bb697b5f6124742768521a6a429b73'
guard='if (Mathf.Abs(destination.y - P.transform.position.y) > .65f)\n                    throw new InvalidOperationException("Waypoint reached on wrong floor height: " + destination + " from " + P.transform.position);'
assert guard in source and guard in old
assert source[source.index('    IEnumerator SecurityStairs('):]==old[old.index('    IEnumerator SecurityStairs('):]
assert source[source.index('    IEnumerator NavigatePoint('):source.index('    IEnumerator Fight(')]==old[old.index('    IEnumerator NavigatePoint('):old.index('    IEnumerator Fight(')]
assert 'float deadline = Now + 3f; int groundedFrames = 0;' in source
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
fail=json.loads((proof/'20261203_093528/campaign-input-report.json').read_text(encoding='utf-8-sig'));assert fail['status']=='FAIL' and 'wrong floor height' in fail['failure']
rows=list(csv.DictReader((proof/'20261203_093528/frames.csv').open()))
stationary=[r for r in rows if float(r['boss_hp'])==0 and 24.8<float(r['realtime'])<27.1]
assert len(stationary)>30 and len({r['y'] for r in stationary})==1
parent_path=proof/'20261203_093303/campaign-input-report.json';parent=json.loads(parent_path.read_text(encoding='utf-8-sig'));assert sha(Path(parent['checkpointPath']))==parent['checkpointSha256']=='b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9'
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'));run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','70'])
a=json.loads((prepared/'manifest.json').read_text(encoding='utf-8-sig'));assert a['mutation_audit']=='PASS' and not a['checkpoint_installed']
lines=[];included=set();rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"Grounding.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"Grounding.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8');(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
(BASE/'grounding.diff').write_text(''.join(difflib.unified_diff(old.splitlines(True),source.splitlines(True),fromfile='receipt_json_v2',tofile='grounded_navigation')),encoding='utf-8')
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','strict_wrong_floor_guard_unchanged':True,'strict_resume_and_campaign_unchanged':True,'navigation_and_combat_selection_unchanged':True,'grounding_wait':'neutral input;3s;2grounded observations;no jump while settling;no coordinate writes','093528_diagnosis':{'boss_stage_pass':True,'stationary_after_defeat_frames':len(stationary),'constant_foot_y':float(stationary[0]['y']),'first_D_then_foot_y':float(rows[-1]['y']),'grounded_original':'not captured; cannot call continuous jump; support/step-off plausible'},'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'parent_checkpoint_sha256':parent['checkpointSha256'],'frozen_previous_unchanged':sha(oldpath)=='8dcaf4808f9cc2c57be197fcaa802e9f63bb697b5f6124742768521a6a429b73','owning_files_written':False,'checkpoint_installed':False,'live_acceptance':False}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(receipt,ensure_ascii=True,indent=2))
