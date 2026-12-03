"""Read-only owning source audit; bounded staging compile and launch preparation."""
from pathlib import Path
import os, subprocess, json, hashlib, datetime, difflib, csv
BASE=Path(__file__).parent
ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(args):
    r=subprocess.run([str(a) for a in args],cwd=ROOT,env=ENV,capture_output=True,text=True,timeout=120)
    if r.returncode:raise RuntimeError(r.stdout+r.stderr)
    return r.stdout+r.stderr
previous=BASE.parent/'boss_los_route/BoundedCampaignInputDriver.cs'
assert sha(previous)=='f6b778435299b4765a47d65f343b9f83ba29a3df325a21fdd45d0e9b488a5757'
source=(BASE/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');old=previous.read_text(encoding='utf-8-sig')
guard='report.resumeStateMatched=saved.CurrentFloor==G.CurrentFloor && saved.Cash==G.Cash && saved.OwnedWeaponsMask==G.OwnedWeaponsMask && Mathf.Abs(saved.PlayerHp-P.Health)<1f && Vector3.Distance(saved.PlayerPos,P.transform.position)<.6f;'
assert guard in source and guard in old
assert '!NativeLoadPending(),15,' in source
for start,end in [('    IEnumerator Wait(', '    IEnumerator BoundedCampaign()'),('    IEnumerator ResumeFinishFloor1()',None)]:
    def part(s):return s[s.index(start):s.index(end)] if end else s[s.index(start):]
    assert part(source)==part(old)
owning=[ROOT/'Assets/Scripts/Runtime/Core/GameSaveSystem.cs',ROOT/'Assets/Scripts/Runtime/Core/GameStateManager.cs',ROOT/'Assets/Scripts/Runtime/Floor2/Floor2Director.cs']
before={str(p.relative_to(ROOT)):sha(p) for p in owning}
save_source=owning[0].read_text(encoding='utf-8-sig');gsm_source=owning[1].read_text(encoding='utf-8-sig');floor_source=owning[2].read_text(encoding='utf-8-sig')
assert 'yield return null;\n            if (GameSaveSystem.ApplyPendingLoad())' in gsm_source
assert 'if (gsm.CurrentScreen == GameScreen.MainMenu) gsm.SetScreen(GameScreen.Playing);' in floor_source
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
parent_path=proof/'20261203_084949/campaign-input-report.json';parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
checkpoint=Path(parent['checkpointPath']);assert sha(checkpoint)==parent['checkpointSha256']=='31be0b0bb879966bd5403a06329d975e3b9a43595855da9a14522c2813d2b6fb'
saved=json.loads(checkpoint.read_text(encoding='utf-8-sig'));fail=json.loads((proof/'20261203_091447/campaign-input-report.json').read_text(encoding='utf-8-sig'))
assert fail['status']=='FAIL' and fail['parentCheckpointSha256']==sha(checkpoint)
frames=list(csv.DictReader((proof/'20261203_091447/frames.csv').open()))
f2=[f for f in frames if f['floor']=='2'];assert len(f2)==2 and all(f['cash']=='0' and float(f['hp'])==100 for f in f2)
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text(encoding='utf-8-sig'));assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set();rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"ResumeLifecycle.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"ResumeLifecycle.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines))
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]))
assert before=={str(p.relative_to(ROOT)):sha(p) for p in owning}
assert sha(previous)=='f6b778435299b4765a47d65f343b9f83ba29a3df325a21fdd45d0e9b488a5757'
(BASE/'diagnostic.diff').write_text(''.join(difflib.unified_diff(old.splitlines(True),source.splitlines(True),fromfile='boss_los_route',tofile='f2_resume_lifecycle')))
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','parent_checkpoint_sha256':sha(checkpoint),'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'strict_guard_unchanged':True,'gameplay_routines_unchanged':True,'owning_source_hashes':before,'owning_files_written':False,'frozen_previous_unchanged':True,'checkpoint_installed':False,'launch_prepared':str(prepared),'expected':{k:saved[k] for k in ['CurrentFloor','Cash','OwnedWeaponsMask','PlayerHp','PlayerPos']},'prior_observed':{'run':'091447','f2_frames':f2,'owned_mask':'not recorded in old report; no numeric claim'},'diagnosis':'Lifecycle cadence hypothesis: F2 ConfigureScene exposes Playing before deferred GameStateManager.Start applies pending save; driver checks in Update before coroutine resume. Fresh live run required.','not_verified':['live resume pending transition','post-restore exact values','F2 campaign continuation'],'limits':'CPU2threads;120s subprocess;no Unity;no saves installed'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2))
print(json.dumps({k:receipt[k] for k in ['status','runtime_compile','mutation_audit','driver_sha256','strict_guard_unchanged','owning_files_written','launch_prepared']},indent=2))
