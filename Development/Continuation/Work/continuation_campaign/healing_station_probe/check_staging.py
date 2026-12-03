"""Compile restricted native healing probe; no Unity, no installed saves."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,difflib
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');EDITOR=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(args):
    r=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,capture_output=True,text=True,encoding='utf-8',timeout=120)
    if r.returncode:raise RuntimeError(r.stdout+r.stderr)
    return r.stdout+r.stderr
oldpath=BASE.parent/'grounded_navigation/BoundedCampaignInputDriver.cs';old=oldpath.read_text(encoding='utf-8-sig');source=(BASE/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
assert sha(oldpath)=='020f580aa2c3f736649adc29b88f145f76b8ed3990d505fc6fb2eb2699cdb78e'
guard='report.resumeStateMatched=saved.CurrentFloor==G.CurrentFloor && saved.Cash==G.Cash && saved.OwnedWeaponsMask==G.OwnedWeaponsMask && Mathf.Abs(saved.PlayerHp-P.Health)<1f && Vector3.Distance(saved.PlayerPos,P.transform.position)<.6f;'
assert guard in source and guard in old
assert source[source.index('    IEnumerator Wait('):source.index('    IEnumerator BoundedCampaign()')]==old[old.index('    IEnumerator Wait('):old.index('    IEnumerator BoundedCampaign()')]
assert source[source.index('    IEnumerator ResumeFinishFloor1()'):]==old[old.index('    IEnumerator ResumeFinishFloor1()'):]
active_flow=source[source.index('    IEnumerator BoundedCampaign()'):source.index('    IEnumerator ResumeFinishFloor1()')]
assert 'yield return Fight(' not in active_flow and 'yield return Checkpoint(' not in active_flow
assert 'if (!RestrictedHealingProbe && P.Health' in source and 'if (!RestrictedHealingProbe && !checkpointing && Wall-wallBegin >= segmentSeconds' in source
assert active_flow.count('yield return Press(Key.H)')==1
assert 'yield return ProbeHealingPress(station, 1)' in active_flow and 'yield return Wait(1.2f); yield return ProbeHealingPress(station, 2)' in active_flow and 'yield return Wait(1.2f); yield return ProbeHealingPress(station, 3)' in active_flow
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
parent_path=proof/'20261203_093303/campaign-input-report.json';parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
assert sha(Path(parent['checkpointPath']))==parent['checkpointSha256']=='b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9'
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'));run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','70'])
a=json.loads((prepared/'manifest.json').read_text(encoding='utf-8-sig'));assert a['mutation_audit']=='PASS' and not a['checkpoint_installed']
lines=[];included=set();rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"HealingProbe.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"HealingProbe.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8');(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
(BASE/'probe.diff').write_text(''.join(difflib.unified_diff(old.splitlines(True),source.splitlines(True),fromfile='grounded_navigation',tofile='healing_station_probe')),encoding='utf-8')
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','strict_resume_unchanged':True,'navigation_unchanged':True,'restricted_parent':parent['checkpointSha256'],'probe_flow':['nativeContinue exact fields','nativegrounding','nativeWASD to Coffee E ray','E at genuine damagedHP: no increase/banner','single nativeH consumes one existing charge','wait1.2s thenE: no refill/banner','wait1.2s thenE again','PASS without save/progression'],'automatic_H':False,'automatic_checkpoint':False,'shots_required':0,'deadline':'65s probe stage;70+18s driver;180s ownedEditor unchanged','driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'frozen_predecessor_unchanged':sha(oldpath)=='020f580aa2c3f736649adc29b88f145f76b8ed3990d505fc6fb2eb2699cdb78e','checkpoint_installed':False,'owning_files_written':False,'live_acceptance':False,'scope':'F2 only; no F3/F4 closure and no change to genuine campaign parent'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(receipt,ensure_ascii=True,indent=2))
