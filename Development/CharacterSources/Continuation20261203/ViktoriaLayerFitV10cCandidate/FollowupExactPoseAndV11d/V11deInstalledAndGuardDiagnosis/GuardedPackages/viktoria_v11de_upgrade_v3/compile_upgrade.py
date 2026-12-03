"""Compile external read-only diagnostic, 2 CPU threads, hard 120s; no Unity."""
from pathlib import Path
import subprocess,json,hashlib,os
P=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');S=Path(__file__).parent
source=P/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp-Editor.rsp';assert source.is_file()
lines=[]
for line in source.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{S / "MaterialSnapshot.compile.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{S / "MaterialSnapshot.compile.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):continue
 lines.append(line)
sources=['Upgrade.cs', 'MaterialPolicy.cs', 'AtomicPrelude.cs', 'ContractHash.cs', 'UnrelatedEnvironment.cs', 'UnrelatedPolicy.cs', 'FontCounterHash.cs']
sources=[S/p for p in sources]
lines.extend([f'-r:"{P / "Library/ScriptAssemblies/Assembly-CSharp-Editor.dll"}"']+[f'"{p}"' for p in sources])
rsp=S/'compile.rsp';rsp.write_text('\n'.join(lines))
editor=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
r=subprocess.run([str(editor/'NetCoreRuntime/dotnet.exe'),str(editor/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],cwd=P,capture_output=True,text=True,timeout=120,env=dict(os.environ,DOTNET_PROCESSOR_COUNT='2'))
(S/'compile.log').write_text(r.stdout+r.stderr);receipt={'exitCode':r.returncode,'sources':{str(p.resolve()):hashlib.sha256(p.read_bytes()).hexdigest() for p in sources},'unityLaunched':False};(S/'upgrade_compile_receipt.json').write_text(json.dumps(receipt,indent=2));print(r.stdout+r.stderr);print(receipt);raise SystemExit(r.returncode)
