"""CPU-only checks. Never launches Unity, a player, or the QA driver main()."""
import ast
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import psutil

HERE = Path(__file__).resolve().parent
PROJECT = Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR_DATA = Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    ast.parse((HERE / 'run_menu_review.py').read_text(encoding='utf-8'))
    spec = importlib.util.spec_from_file_location('menu_driver', HERE / 'run_menu_review.py')
    driver = importlib.util.module_from_spec(spec); spec.loader.exec_module(driver)
    names = driver.expected_names()
    assert len(names) == len(set(names)) == 25
    assert names[10:13] == ['play_callback', 'playing_fixture', 'pause_fixture']
    report = {'status': 'CPU_CHECKS_ONLY', 'routeScreenshotsPerResolution': len(names), 'route': names,
              'liveRun': False, 'nativeInputVerified': False, 'sources': {}, 'compiles': []}
    env = os.environ.copy()
    for key in ('DOTNET_PROCESSOR_COUNT', 'OMP_NUM_THREADS', 'OPENBLAS_NUM_THREADS', 'MKL_NUM_THREADS'): env[key] = '2'
    for suffix in ('P',):
        source_rsp = PROJECT / ('Library/Bee/artifacts/1900b0a' + suffix + '.dag/Assembly-CSharp.rsp')
        lines = source_rsp.read_text(encoding='utf-8-sig').splitlines()
        target = HERE / ('candidate_' + suffix)
        output = []
        for line in lines:
            if line.startswith('-out:'): line = '-out:"' + str(target.with_suffix('.dll')) + '"'
            elif line.startswith('-refout:'): line = '-refout:"' + str(target.with_suffix('.ref.dll')) + '"'
            output.append(line)
        included = {Path(line.strip('"')).name for line in output if line.endswith('.cs"')}
        for path in (PROJECT / 'Assets/Scripts/Runtime').rglob('*.cs'):
            if path.name not in included: output.append('"' + str(path) + '"'); included.add(path.name)
        output = [line for line in output if not (line.endswith('.cs\"') and Path(line.strip('\"')).name == 'StandaloneMenuReview.cs')]
        output.extend(['"' + str(HERE / 'StandaloneMenuReview.cs') + '"', '-parallel-'])
        rsp = target.with_suffix('.rsp'); rsp.write_text('\n'.join(output), encoding='utf-8')
        command = [str(EDITOR_DATA / 'NetCoreRuntime/dotnet.exe'), str(EDITOR_DATA / 'DotNetSdkRoslyn/csc.dll'), '@' + str(rsp)]
        process = subprocess.Popen(command, cwd=PROJECT, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding='utf-8')
        try:
            child = psutil.Process(process.pid); child.cpu_affinity(child.cpu_affinity()[:2])
            stdout, _ = process.communicate(timeout=120)
        except BaseException:
            process.kill(); process.communicate(); raise
        target.with_suffix('.log').write_text(stdout, encoding='utf-8')
        report['compiles'].append({'context': suffix, 'exit': process.returncode, 'rspSha256': sha(source_rsp), 'log': str(target.with_suffix('.log'))})
        print(json.dumps(report['compiles'][-1]), flush=True)
        if process.returncode: print(stdout); raise RuntimeError('CPU compile failed')
    for name in ('StandaloneMenuReview.cs', 'run_menu_review.py', 'check_candidate.py'):
        report['sources'][name] = sha(HERE / name)
    report['status'] = 'CPU_COMPILE_AND_ROUTE_PASS_LIVE_PENDING'
    (HERE / 'checks.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps({'status': report['status'], 'screenshotsPerResolution': len(names)}))

if __name__ == '__main__': main()
