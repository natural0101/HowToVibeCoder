from pathlib import Path
import os,subprocess,json,hashlib,datetime,sys
B=Path(__file__).parent;O=B/'checks';O.mkdir(exist_ok=True)
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(a):
 r=subprocess.run([str(x) for x in a],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
 assert r.returncode==0,r.stdout+r.stderr
 return r.stdout+r.stderr
old=(B.parent/'grounded_navigation/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');new=(B/'BoundedCampaignInputDriver.cs').read_text()
def parts(s):
 a=s.index('    IEnumerator RecoverRouteBlockage(');b=s.index('    void RecordRouteStall(',a);return s[:a],s[a:b],s[b:]
x,y=parts(old),parts(new);assert x[0]==y[0] and x[2]==y[2]
assert y[1].count('!CombatEdge(')==2 and '!Edge(' not in y[1]
assert 'if(!Clear(endpoint)' in y[1] and 'if(!Clear(start+delta*t))' in y[1]
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'
parent=proof/'20261203_103329/campaign-input-report.json';p=json.loads(parent.read_text(encoding='utf-8-sig'))
assert p['status']=='CHECKPOINT_SAVED' and sha(Path(p['checkpointPath']))==p['checkpointSha256']=='9d5b1a85c60b4e8e8da1016f753c5ab7204bdaa11511bcf6d60b35538f7c05b1'
prepared=O/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'));run(['python',B/'prepare_segment.py','--out',prepared,'--previous-report',parent,'--seconds','70'])
m=json.loads((prepared/'manifest.json').read_text());assert m['mutation_audit']=='PASS' and not m['checkpoint_installed']
sys.path.insert(0,str(B.parent/'root_qa_helpers'))
import run_campaign_phase_padding_recovery as phase
_,v=phase.validate_prepared_manifest(prepared/'manifest.json');assert v['parent_verified']
lines=[];included=set();rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"Navigation.Runtime.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"Navigation.Runtime.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
 lines.append(line)
lines.extend(f'"{p}"' for p in (R/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{B/"BoundedCampaignInputDriver.cs"}"')
(O/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8');(O/'compile.log').write_text(run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(O/'runtime.rsp')]),encoding='utf-8')
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','parent_provenance':'PASS','recovery_only_change':True,'normal_Edge_Plan_Clear_unchanged':True,'strict_CombatEdge_proof_unchanged':True,'driver_sha256':sha(B/'BoundedCampaignInputDriver.cs'),'normalized_sha256':hashlib.sha256(new.encode()).hexdigest(),'helper_sha256':sha(B.parent/'root_qa_helpers/run_campaign_phase_padding_recovery.py'),'parent_checkpoint_sha256':p['checkpointSha256'],'checkpoint_installed':False,'live_acceptance':False}
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
