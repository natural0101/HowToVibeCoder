"""Offline Roslyn validation; no Unity Editor launch."""
from pathlib import Path
import subprocess,re,json
root=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
editor=Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Data')
src=(root/'preview_one_wall.cs').read_text(encoding='utf-8')
lines=src.splitlines();usings=[s for s in lines if s.startswith('using ')];body='\n'.join(s for s in lines if not s.startswith('using '))
wrapped='\n'.join(usings)+'\npublic static class PreviewWallCompileOnly { public static string Run() {\n'+body+'\n} }\n'
out=root/'preview_compile';out.mkdir(exist_ok=True)
source=out/'PreviewWallCompileOnly.cs';source.write_text(wrapped,encoding='utf-8')
base=(project/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp-Editor.rsp').read_text(encoding='utf-8-sig').splitlines()
rsp=[s for s in base if s.startswith(('-r:','-define:','-langversion:','-unsafe','-nullable:','-nostdlib'))]
rsp+=['-target:library','-out:"'+str(out/'PreviewWall.dll')+'"','"'+str(source)+'"']
(out/'compile.rsp').write_text('\n'.join(rsp),encoding='utf-8')
result=subprocess.run([str(editor/'NetCoreRuntime/dotnet.exe'),str(editor/'DotNetSdkRoslyn/csc.dll'),'@'+str(out/'compile.rsp')],cwd=project,capture_output=True,text=True,timeout=60)
(out/'compile.log').write_text(result.stdout+result.stderr,encoding='utf-8')
print(result.stdout+result.stderr)
(out/'receipt.json').write_text(json.dumps(dict(exitCode=result.returncode,method='OFFLINE_ROSLYN_ONLY',unityLaunched=False,scriptExecuted=False),indent=2),encoding='utf-8')
raise SystemExit(result.returncode)
