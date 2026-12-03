"""Generate and CPU compile external script-eval snippets. Never starts Unity."""
from pathlib import Path
import os, re, subprocess, json, hashlib

HERE=Path(__file__).parent
PROJECT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
PHASES=('registry','wardrobe','runtime','hardware','neck','headmesh','cleanup')

def generate(run_id):
    if not re.fullmatch(r'[A-Za-z0-9_-]{1,60}',run_id):raise ValueError('Unsafe run ID')
    folder=HERE/'generated'/run_id
    folder.mkdir(parents=True,exist_ok=True)
    common=(HERE/'common.cs.txt').read_text(encoding='utf-8').replace('__RUN_ID__',run_id)
    for phase in PHASES:
        (folder/f'{phase}.cs').write_text(common+'\n'+(HERE/f'{phase}.body.txt').read_text(encoding='utf-8'),encoding='utf-8')
    return folder

def compile_only():
    folder=generate('syntax-check')
    sources=[]
    for phase in PHASES:
        text=(folder/f'{phase}.cs').read_text(encoding='utf-8')
        imports=[];body=[]
        for line in text.splitlines():
            if line.startswith('using '):imports.append(line)
            else:body.append(line)
        p=folder/f'{phase}.wrapped.cs'
        p.write_text('\n'.join(imports)+f'\npublic static class HeroQa_{phase} {{ public static object Run() {{\n'+'\n'.join(body)+'\n}}\n',encoding='utf-8')
        sources.append(p)
    rsp_source=PROJECT/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp-Editor.rsp'
    # Root clean player builds can remove the old Bee DAG. Reuse its saved
    # compiler flags and current ScriptAssemblies without touching Unity caches.
    if not rsp_source.exists():
        rsp_source=HERE.parents[1]/'hero_runtime_v5_qa1/root_acceptance/generated/syntax-check/syntax.rsp'
    args=[]
    for line in rsp_source.read_text(encoding='utf-8-sig').splitlines():
        if line.startswith(('-out:','-refout:','-analyzer:')) or line.endswith('.cs"'):continue
        if line.startswith('-r:') and 'Assembly-CSharp.ref.dll' in line:
            line=f'-r:"{HERE.parent / "Staged.Runtime.ref.dll"}"'
        elif line.startswith('-r:') and 'Staged.Runtime.ref.dll' in line:
            line=f'-r:"{HERE.parent / "Staged.Runtime.ref.dll"}"'
        elif line.startswith('-r:') and 'Library/Bee/artifacts/' in line:
            name=Path(line[3:].strip('"')).name.replace('.ref.dll','.dll')
            library=PROJECT/'Library/ScriptAssemblies'/name
            assert library.exists(),f'Missing current reference: {library}'
            line=f'-r:"{library}"'
        args.append(line)
    args.extend(['-parallel-',f'-out:"{folder / "HeroQA.Syntax.dll"}"',*[f'"{s}"' for s in sources]])
    rsp=folder/'syntax.rsp';rsp.write_text('\n'.join(args),encoding='utf-8')
    data=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
    env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2')
    result=subprocess.run([str(data/'NetCoreRuntime/dotnet.exe'),str(data/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],cwd=PROJECT,
        text=True,capture_output=True,timeout=120,env=env,creationflags=subprocess.CREATE_NO_WINDOW|subprocess.BELOW_NORMAL_PRIORITY_CLASS)
    (folder/'compile.log').write_text(result.stdout+result.stderr,encoding='utf-8')
    hashes={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in HERE.iterdir() if p.suffix in ('.py','.txt','.md')}
    (HERE/'syntax_receipt.json').write_text(json.dumps({'status':'CPU_SYNTAX_PASS' if result.returncode==0 else 'FAIL',
        'compilerExit':result.returncode,'unityLaunched':False,'runtimeAcceptance':False,'sources':hashes},indent=2),encoding='utf-8')
    print(result.stdout+result.stderr)
    print(json.dumps({'compilerExit':result.returncode,'scripts':list(PHASES),'unityLaunched':False}))
    return result.returncode

if __name__=='__main__':raise SystemExit(compile_only())
