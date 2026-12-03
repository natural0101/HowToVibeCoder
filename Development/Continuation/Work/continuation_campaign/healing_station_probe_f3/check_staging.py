from pathlib import Path
import os,subprocess,json,hashlib,datetime,sys
B=Path(__file__).parent;O=B/'checks';O.mkdir(exist_ok=True)
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(a,success=True):
 r=subprocess.run([str(x) for x in a],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
 assert (r.returncode==0)==success,r.stdout+r.stderr
 return r.stdout+r.stderr
source=(B/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');old=(B.parent/'healing_station_probe/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');nav=(B.parent/'navigation_padding_recovery/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
assert source[source.index('    IEnumerator Wait('):source.index('    IEnumerator BoundedCampaign()')]==nav[nav.index('    IEnumerator Wait('):nav.index('    IEnumerator BoundedCampaign()')]
assert source[source.index('    IEnumerator ResumeFinishFloor1()'):]==old[old.index('    IEnumerator ResumeFinishFloor1()'):]
guard='report.resumeStateMatched=saved.CurrentFloor==G.CurrentFloor && saved.Cash==G.Cash && saved.OwnedWeaponsMask==G.OwnedWeaponsMask && Mathf.Abs(saved.PlayerHp-P.Health)<1f && Vector3.Distance(saved.PlayerPos,P.transform.position)<.6f;'
assert guard in source
active=source[source.index('    IEnumerator BoundedCampaign()'):source.index('    IEnumerator ResumeFinishFloor1()')]
assert 'yield return Fight(' not in active and 'yield return Checkpoint(' not in active
assert active.count('yield return Press(Key.H)')==1
assert 'yield return Use(S3("BossStart"), () => D3.Boss.Active)' in active
assert 'Until(() => P.Health < P.MaxHealth, 18f' in active
assert 'if (!RestrictedHealingProbe && P.Health' in source and 'if (!RestrictedHealingProbe && !checkpointing && Wall-wallBegin >= segmentSeconds' in source
assert active.count('yield return ProbeHealingPress(station, ')==3
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign';parent=proof/'20261203_103329/campaign-input-report.json'
prepared=O/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'));run(['python',B/'prepare_segment.py','--out',prepared,'--previous-report',parent,'--seconds','70'])
m=json.loads((prepared/'manifest.json').read_text(encoding='utf-8-sig'));assert m['mutation_audit']=='PASS' and not m['checkpoint_installed']
sys.path.insert(0,str(B.parent/'root_qa_helpers'));import run_healing_f3_phase as phase
_,v=phase.validate_prepared_manifest(prepared/'manifest.json');assert v['parent_verified']
bad=run(['python',B/'prepare_segment.py','--out',O/('wrong_parent_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f')),'--previous-report',proof/'20261203_105110/campaign-input-report.json'],success=False);assert 'requires genuine103329 parent' in bad
lines=[];included=set();rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"HealingF3.Runtime.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"HealingF3.Runtime.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
 lines.append(line)
lines.extend(f'"{p}"' for p in (R/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{B/"BoundedCampaignInputDriver.cs"}"')
(O/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8');(O/'compile.log').write_text(run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(O/'runtime.rsp')]),encoding='utf-8')
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','parent_provenance':'PASS','wrong_parent_rejected':True,'strict_resume_unchanged':True,'navigation_matches_frozen_padding_driver':True,'single_native_H':True,'native_E_boss_start':True,'natural_damage_wait_seconds':18,'stage_seconds':65,'driver_seconds':70,'automatic_checkpoint':False,'automatic_H':False,'shots_required':0,'driver_sha256':sha(B/'BoundedCampaignInputDriver.cs'),'normalized_sha256':hashlib.sha256(source.encode()).hexdigest(),'helper_sha256':sha(B.parent/'root_qa_helpers/run_healing_f3_phase.py'),'parent_checkpoint_sha256':m['parent_checkpoint_sha256'],'prepared_manifest':str(prepared/'manifest.json'),'checkpoint_installed':False,'live_acceptance':False,'F4':'Deferred until genuine boss-capable checkpoint exists; no invented parent'}
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
