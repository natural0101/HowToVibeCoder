from pathlib import Path
import subprocess,json,re,hashlib,shutil
BASE=Path(__file__).parent
PROJECT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
EDITOR=Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Data')
build=BASE/'compile';build.mkdir(exist_ok=True)
baseline=BASE/'backup/Floor2Employee.cs'
original=(baseline if baseline.exists()else PROJECT/'Assets/Scripts/Runtime/Floor2/Floor2Employee.cs').read_text(encoding='utf-8-sig');staged=(BASE/'Floor2Employee.cs').read_text(encoding='utf-8')
def method(text,name):
    start=re.search(r'(?:public|private) [^\n]*\b'+name+r'\(',text).start();brace=text.index('{',start);depth=1;end=brace+1
    while depth:
        depth+=(text[end]=='{')-(text[end]=='}');end+=1
    return text[start:end]
for name in ['Move','LureTo','ApplyCounter','ApplyDamage','Subdue','Interact','CaptureState']:
    assert method(original,name)==method(staged,name),name+' encounter/save implementation changed'
assert method(original,'RestoreState')==method(staged,'RestoreState').replace('            ResetOfficeRoutine();\n','')
schema=lambda s:re.search(r'\[Serializable\] public sealed class Snapshot \{[^\n]+',s).group(0)
assert schema(original)==schema(staged),'Snapshot schema changed'
lines=(PROJECT/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp').read_text(encoding='utf-8-sig').splitlines();rsp=[]
for line in lines:
    if line.startswith('-out:'):line='-out:"'+str(build/'Staged.Runtime.dll')+'"'
    elif line.startswith('-refout:'):line='-refout:"'+str(build/'Staged.Runtime.ref.dll')+'"'
    elif line.startswith('"Assets/')and line.endswith('/Floor2Employee.cs"'):line='"'+str(BASE/'Floor2Employee.cs')+'"'
    rsp.append(line)
included={Path(l.strip('"')).name for l in rsp if l.endswith('.cs"')}
rsp.extend('"'+str(p)+'"'for p in (PROJECT/'Assets/Scripts/Runtime').rglob('*.cs')if p.name not in included)
rsp=[line for line in rsp if not(line.startswith('"')and line.endswith('/Floor2OfficeRoutine.cs"'))]
rsp.append('"'+str(BASE/'Floor2OfficeRoutine.cs')+'"');(build/'runtime.rsp').write_text('\n'.join(rsp),encoding='utf-8')
def run(args,cwd=PROJECT):
    r=subprocess.run(args,cwd=cwd,capture_output=True,text=True,timeout=60);print(r.stdout+r.stderr);assert r.returncode==0,r.returncode;return r
dotnet=str(EDITOR/'NetCoreRuntime/dotnet.exe');csc=str(EDITOR/'DotNetSdkRoslyn/csc.dll')
r=run([dotnet,csc,'@'+str(build/'runtime.rsp')]);(build/'runtime.log').write_text(r.stdout+r.stderr,encoding='utf-8')
runtime=EDITOR/'NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21'
test=['-nologo','-target:exe','-out:"'+str(build/'OfficeTests.dll')+'"','-nostdlib+']+['-r:"'+str(p)+'"'for p in runtime.glob('*.dll')if (p.name.startswith('System.')or p.name in ['mscorlib.dll','netstandard.dll'])and 'Native'not in p.name]
test+=['"'+str(BASE/name)+'"'for name in ['Floor2OfficeRoutine.cs','OfficeRoutineCpuTests.cs']]
(build/'tests.rsp').write_text('\n'.join(test),encoding='utf-8');run([dotnet,csc,'@'+str(build/'tests.rsp')])
(build/'OfficeTests.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.21'}}}),encoding='utf-8')
r=run([dotnet,str(build/'OfficeTests.dll'),str(BASE/'scene_obstacles.json'),str(BASE/'cpu_test_receipt.json')]);(build/'tests.log').write_text(r.stdout+r.stderr,encoding='utf-8')
(BASE/'compatibility_receipt.json').write_text(json.dumps(dict(status='PASS',snapshotSchemaExact=True,encounterMethodsExact=True,restoreAddsRoutineResetOnly=True,runtimeCompile='PASS',unityLaunched=False),indent=2),encoding='utf-8')
