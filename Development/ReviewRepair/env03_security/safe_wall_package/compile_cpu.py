"""Compile external QA helpers offline only; never execute Unity."""
from pathlib import Path
import subprocess,json
p=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
editor=Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Data')
base=(project/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp-Editor.rsp').read_text(encoding='utf-8-sig').splitlines()
rsp=[s for s in base if s.startswith(('-r:','-define:','-langversion:','-unsafe','-nullable:','-nostdlib'))]
rsp+=['-target:library','-out:"'+str(p/'ExternalWallQA.dll')+'"']+['"'+str(p/name)+'"'for name in ['WallInstallTransaction.cs','WallTransientProfiler.cs']]
(p/'compile.rsp').write_text('\n'.join(rsp),encoding='utf-8')
r=subprocess.run([str(editor/'NetCoreRuntime/dotnet.exe'),str(editor/'DotNetSdkRoslyn/csc.dll'),'@'+str(p/'compile.rsp')],cwd=project,capture_output=True,text=True,timeout=60)
(p/'compile.log').write_text(r.stdout+r.stderr,encoding='utf-8');print(r.stdout+r.stderr)
(p/'compile_receipt.json').write_text(json.dumps(dict(exitCode=r.returncode,method='OFFLINE_ROSLYN_NO_UNITY',executed=False),indent=2),encoding='utf-8')
raise SystemExit(r.returncode)
