from pathlib import Path
import subprocess,os
os.environ.update(DOTNET_PROCESSOR_COUNT="2",OMP_NUM_THREADS="2",OPENBLAS_NUM_THREADS="2",MKL_NUM_THREADS="2")

project = Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
stage = Path(__file__).parent
lines = (project / 'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp').read_text(encoding='utf-8-sig').splitlines()
staged_sources = {p.name:p for p in stage.glob('*.cs')}
output = []
for line in lines:
    if line.startswith('-out:'):
        output.append(f'-out:"{stage / "Staged.Runtime.dll"}"')
    elif line.startswith('-refout:'):
        output.append(f'-refout:"{stage / "Staged.Runtime.ref.dll"}"')
    elif line.startswith('"Assets/') and line.endswith('.cs"'):
        name = Path(line.strip('"')).name
        if name in staged_sources:
            output.append(f'"{staged_sources.pop(name)}"')
        else:
            output.append(line)
    else:
        output.append(line)
output.extend(f'"{p}"' for p in staged_sources.values())
output.append('-parallel-')
included = {Path(line.strip('"')).name for line in output if line.endswith('.cs"')}
output.extend(f'"{p}"' for p in (project / 'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
rsp = stage / 'staged_compile.rsp'
rsp.write_text('\n'.join(output), encoding='utf-8')
editor = Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Data')
result = subprocess.run([str(editor / 'NetCoreRuntime/dotnet.exe'), str(editor / 'DotNetSdkRoslyn/csc.dll'), '@'+str(rsp)], cwd=project, text=True, capture_output=True, timeout=120, creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0)|getattr(subprocess,"BELOW_NORMAL_PRIORITY_CLASS",0))
(stage / 'staged_compile.log').write_text(result.stdout + result.stderr, encoding='utf-8')
print(result.stdout + result.stderr)
print(f'Roslyn exit={result.returncode}; only staging outputs written; Unity was not launched.')
if result.returncode == 0:
    editor_lines = (project / 'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp-Editor.rsp').read_text(encoding='utf-8-sig').splitlines()
    editor_output = []
    editor_sources = {p.name:p for p in (stage / 'Editor').glob('*.cs')}
    for line in editor_lines:
        if line.startswith('-out:'): line = f'-out:"{stage / "Staged.Editor.dll"}"'
        elif line.startswith('-refout:'): line = f'-refout:"{stage / "Staged.Editor.ref.dll"}"'
        elif line.startswith('-r:') and 'Assembly-CSharp.ref.dll' in line: line = f'-r:"{stage / "Staged.Runtime.ref.dll"}"'
        if line.startswith('"Assets/') and line.endswith('.cs"') and Path(line.strip('"')).name in editor_sources:
            line = f'"{editor_sources.pop(Path(line.strip(chr(34))).name)}"'
        editor_output.append(line)
    editor_output.extend(f'"{p}"' for p in editor_sources.values())
    included_editor = {Path(line.strip('"')).name for line in editor_output if line.endswith('.cs"')}
    editor_output.extend(f'"{p}"' for p in (project / 'Assets/Scripts/Editor').rglob('*.cs') if p.name not in included_editor)
    editor_rsp = stage / 'staged_editor_compile.rsp'
    editor_rsp.write_text('\n'.join(editor_output), encoding='utf-8')
    result = subprocess.run([str(editor / 'NetCoreRuntime/dotnet.exe'), str(editor / 'DotNetSdkRoslyn/csc.dll'), '@'+str(editor_rsp)], cwd=project, text=True, capture_output=True, timeout=120, creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0)|getattr(subprocess,"BELOW_NORMAL_PRIORITY_CLASS",0))
    (stage / 'staged_editor_compile.log').write_text(result.stdout + result.stderr, encoding='utf-8')
    print(result.stdout + result.stderr)
    print(f'Editor Roslyn exit={result.returncode}; Unity was not launched.')
raise SystemExit(result.returncode)
