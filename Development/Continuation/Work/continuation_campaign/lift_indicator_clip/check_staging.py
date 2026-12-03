from pathlib import Path
import os,subprocess,json,hashlib
B=Path(__file__).parent;O=B/'checks';O.mkdir(exist_ok=True)
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
original=R/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs';old=original.read_text(encoding='utf-8-sig');new=(B/'CampaignLiftTransition.cs').read_text(encoding='utf-8')
assert new==old.replace('label.transform.localPosition = new Vector3(0, 2.82f, -4.39f);','label.transform.localPosition = new Vector3(0, 2.82f, -4.32f);')
wrapper=O/'IndicatorProbe.cs';wrapper.write_text('using System.Linq;\npublic static class IndicatorProbe { public static object Read() {\n'+(B/'read_indicator.cs').read_text(encoding='utf-8')+'\n} }',encoding='utf-8')
rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime);lines=[];included=set()
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"Indicator.Runtime.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"Indicator.Runtime.ref.dll"}"'
 elif line=='"Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs"':line=f'"{B/"CampaignLiftTransition.cs"}"';included.add('CampaignLiftTransition.cs')
 elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
 lines.append(line)
lines.extend(f'"{p}"' for p in (R/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included);lines.append(f'"{wrapper}"')
(O/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
r=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(O/'runtime.rsp')],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
(O/'compile.log').write_text(r.stdout+r.stderr,encoding='utf-8');assert r.returncode==0,r.stdout+r.stderr
receipt=json.loads((B/'candidate_receipt.json').read_text());receipt.update(runtime_and_readonly_probe_compile='PASS',one_float_diff_verified=True,source_unchanged=hashlib.sha256(original.read_bytes()).hexdigest()==receipt['owning_source_sha256'])
(B/'checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
