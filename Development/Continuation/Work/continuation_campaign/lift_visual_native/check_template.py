from pathlib import Path
import json,os,subprocess,re,hashlib,datetime
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');O=B/'checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
source=(B/'NativeLiftTemplate.cs').read_text(encoding='utf-8-sig');prep=(B.parent/'prelift_f2_093303/prepare_segment.py').read_text(encoding='utf-8-sig');audit=prep[prep.index('code=re.sub('):prep.index("parent='';installed=False")];exec(audit,{'source':source,'re':re})
assert source.count('EXACT_GENUINE_F2_PRELIFT_SHA')==1
flow=source[source.index('    IEnumerator BoundedCampaign()'):source.index('    [Serializable] public sealed class PostBossSnapshot')]
assert 'Fight(' not in flow and 'Use(S2("VerdictContain"))' not in flow and 'Travel(3)' in flow and 'Checkpoint()' not in flow
reader=(B/'read_indicator.cs').read_text(encoding='utf-8-sig');assert reader[reader.index('var root ='):] in source
assert 'new Vector2Int(1920,1080), new Vector2Int(1280,720)' in source
assert 'new object[] { size.x, size.y, "LiftPassengerCamera", path, false, 0, "camera", "false" }' in source
guards=json.loads((B/'source_guards.json').read_text());
for path,digest in guards['source_sha256'].items():assert hashlib.sha256((R/path).read_bytes()).hexdigest()==digest
rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime);lines=[];included=set()
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"LiftVisual.Runtime.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"LiftVisual.Runtime.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
 lines.append(line)
lines.extend(f'"{p}"' for p in (R/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{B/"NativeLiftTemplate.cs"}"');rsp=O/'runtime.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8')
p=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120);(O/'compile.log').write_text(p.stdout+p.stderr,encoding='utf-8');assert p.returncode==0,p.stdout+p.stderr
receipt={'status':'PASS_CPU_TEMPLATE_NO_ELIGIBLE_PARENT','runtime_compile':'PASS','mutation_audit':'PASS','source_guards':'PASS','read_indicator_exact_snapshot_body':True,'capture_dimensions':[[1920,1080],[1280,720]],'native_phases':{'departure':'Closing, time>=0.2','moving':'Moving,time>=1','arrival':'Opening,time>=0.25'},'no_time_position_progress_writes':True,'no_gameview_layout_change':True,'live_acceptance':False,'launch_manifest_issued':False,'template_sha256':hashlib.sha256((B/'NativeLiftTemplate.cs').read_bytes()).hexdigest()}
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8');print(json.dumps(receipt,indent=2))
