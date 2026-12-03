"""Compile and execute current solder contact arithmetic without starting Unity.
Requires Python 3 and the compiler/runtime shipped with the selected Unity editor.
All generated sources, binaries and receipts go to the explicit output directory.
"""
from pathlib import Path
import argparse
import hashlib
import json
import os
import re
import subprocess


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def extract(source, pattern, label):
    matches = re.findall(pattern, source, flags=re.MULTILINE | re.DOTALL)
    if len(matches) != 1:
        raise RuntimeError(f'Expected exactly one current {label}; found {len(matches)}')
    return matches[0]


def run(command, cwd, environment, logfile):
    result = subprocess.run(command, cwd=cwd, env=environment, capture_output=True,
                            text=True, encoding='utf-8', errors='replace', timeout=120)
    logfile.write_text(result.stdout + result.stderr, encoding='utf-8')
    if result.returncode:
        raise RuntimeError(f'CPU check failed ({result.returncode}); see {logfile}')
    return result


def main():
    here = Path(__file__).resolve().parent
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo', type=Path, default=here.parents[2], help='Unity repository root; inferred from this file by default')
    parser.add_argument('--unity-editor-data', type=Path, required=True, help='Selected Unity editor Data directory')
    parser.add_argument('--output', type=Path, required=True, help='Dedicated external work directory for generated files')
    args = parser.parse_args()
    repo = args.repo.resolve(strict=True)
    data = args.unity_editor_data.resolve(strict=True)
    output = args.output.resolve()
    if output == repo or repo in output.parents:
        parser.error('--output must be outside the repository; product and stored evidence remain read-only')
    output.mkdir(parents=True, exist_ok=True)
    weapon = repo / 'Assets/Scripts/Runtime/Player/WeaponSystem.cs'
    vfx = repo / 'Assets/Scripts/Runtime/Player/SolderContactVFX.cs'
    source_hash = digest(weapon)
    source = weapon.read_text(encoding='utf-8-sig')
    damage = extract(source, r'(^        private static float SolderDamageStep\([^\n]*\n        \{.*?^        \})', 'SolderDamageStep')
    environment_step = extract(source, r'(^        private static bool SolderEnvironmentStep\([^\n]*\n        \{.*?^        \})', 'SolderEnvironmentStep')
    dps = extract(source, r'(^        public const float SolderContactDps = [^;]+;)', 'SolderContactDps')
    dotnet = data / 'NetCoreRuntime' / ('dotnet.exe' if os.name == 'nt' else 'dotnet')
    csc = data / 'DotNetSdkRoslyn/csc.dll'
    runtimes = [p for p in (data / 'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir()
                if p.is_dir() and re.fullmatch(r'\d+\.\d+\.\d+', p.name)]
    if not dotnet.is_file() or not csc.is_file() or not runtimes:
        raise RuntimeError('Selected editor does not contain the expected .NET runtime and Roslyn compiler')
    runtime = max(runtimes, key=lambda p: tuple(map(int, p.name.split('.'))))
    env = dict(os.environ, DOTNET_PROCESSOR_COUNT='2', OMP_NUM_THREADS='2',
               OPENBLAS_NUM_THREADS='2', MKL_NUM_THREADS='2')
    results = []
    for name, method, count in [('ThermalTests', damage, 42), ('EnvironmentTests', environment_step, 23)]:
        template = (here / (name + '.cs.in')).read_text(encoding='utf-8')
        generated = template.replace('// __PRODUCTION_METHOD__', method).replace('// __PRODUCTION_DPS__', dps)
        if '__PRODUCTION_' in generated:
            raise RuntimeError('Unresolved production source marker')
        cs = output / (name + '.cs')
        cs.write_text(generated, encoding='utf-8')
        dll = output / (name + '.dll')
        options = ['-noconfig', '-nostdlib+', '-target:exe', '-parallel-', f'-out:"{dll}"']
        options += [f'-r:"{runtime / ref}"' for ref in ['System.Private.CoreLib.dll', 'System.Runtime.dll', 'System.Console.dll']]
        options += [f'"{cs}"']
        response = output / (name + '.rsp')
        response.write_text('\n'.join(options), encoding='utf-8')
        compiled = run([str(dotnet), str(csc), '@' + str(response)], output, env, output / (name + '-compile.log'))
        major, minor, _ = runtime.name.split('.')
        (output / (name + '.runtimeconfig.json')).write_text(json.dumps({'runtimeOptions': {
            'tfm': f'net{major}.{minor}', 'framework': {'name': 'Microsoft.NETCore.App', 'version': runtime.name}}}), encoding='utf-8')
        tested = run([str(dotnet), str(dll)], output, env, output / (name + '-run.log'))
        if not re.search(r'PASS .* checks=' + str(count) + r'\s*$', tested.stdout):
            raise RuntimeError('Test receipt/count mismatch: ' + tested.stdout)
        results.append({'suite': name, 'checks': count, 'compileExit': compiled.returncode,
                        'runExit': tested.returncode, 'stdout': tested.stdout.strip(),
                        'generatedSourceSha256': digest(cs)})
    if digest(weapon) != source_hash:
        raise RuntimeError('Product source changed during extraction/testing')
    report = {'status': 'PASS', 'checks': sum(r['checks'] for r in results), 'suites': results,
              'source': 'Assets/Scripts/Runtime/Player/WeaponSystem.cs', 'sourceSha256': source_hash,
              'vfxSourceSha256': digest(vfx), 'nativeLaunches': 0, 'workers': 2, 'perProcessTimeoutSeconds': 120,
              'scope': 'Actual current arithmetic methods and DPS declaration; simulated contact reset boundaries. Does not execute input, physics, colliders, particles, NPC behavior or Unity lifecycle.'}
    (output / 'verification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps(report))


if __name__ == '__main__':
    main()
