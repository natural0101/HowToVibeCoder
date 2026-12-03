"""Compile the current Editor filter and execute metadata-only negative cases.

No Unity/Player is started. Generated binaries and synthetic PE files stay in a
fresh external output directory. Default inputs are synthetic; --managed may
inspect a preserved rejected payload containing Unity.Pipeline.Attributes.dll.
"""
from pathlib import Path
import argparse
import csv
import ctypes
import hashlib
import json
import os
import re
import shutil
import subprocess
import time


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def idle_and_two_cpus():
    if os.name == 'nt':
        result = subprocess.run(['tasklist', '/FO', 'CSV', '/NH'], capture_output=True,
                                text=True, errors='replace', timeout=5, check=True)
        names = {row[0].lower() for row in csv.reader(result.stdout.splitlines()) if row}
        if names & {'unity.exe', 'howtovibecoder.exe'}:
            raise RuntimeError('Wait until the root-owned Unity/Player session exits before compiling')
        kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        kernel.GetCurrentProcess.restype = ctypes.c_void_p
        kernel.GetProcessAffinityMask.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_size_t), ctypes.POINTER(ctypes.c_size_t)]
        kernel.SetProcessAffinityMask.argtypes = [ctypes.c_void_p, ctypes.c_size_t]
        handle = kernel.GetCurrentProcess()
        allowed, system = ctypes.c_size_t(), ctypes.c_size_t()
        if not kernel.GetProcessAffinityMask(handle, ctypes.byref(allowed), ctypes.byref(system)):
            raise ctypes.WinError(ctypes.get_last_error())
        bits = [1 << i for i in range(64) if allowed.value & (1 << i)]
        if not bits or not kernel.SetProcessAffinityMask(handle, sum(bits[:2])):
            raise RuntimeError('Cannot apply the two-CPU worker bound')
    elif hasattr(os, 'sched_getaffinity'):
        for path in Path('/proc').glob('[0-9]*/comm'):
            try:
                if path.read_text().strip().lower() in {'unity', 'howtovibecoder'}:
                    raise RuntimeError('Wait until Unity/Player exits before compiling')
            except (FileNotFoundError, PermissionError):
                pass
        os.sched_setaffinity(0, sorted(os.sched_getaffinity(0))[:2])


def main():
    here = Path(__file__).resolve().parent
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo', type=Path, default=here.parents[2])
    parser.add_argument('--unity-editor-data', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True, help='Fresh directory outside the repository')
    parser.add_argument('--managed', type=Path, help='Optional read-only managed payload containing the Attributes assembly')
    args = parser.parse_args()
    repo = args.repo.resolve(strict=True)
    data = args.unity_editor_data.resolve(strict=True)
    output = args.output.resolve()
    if output == repo or repo in output.parents:
        parser.error('--output must be outside the repository')
    if output.exists():
        parser.error('--output must be a fresh absent directory')
    managed = args.managed.resolve(strict=True) if args.managed else None
    if managed and not (managed / 'Unity.Pipeline.Attributes.dll').is_file():
        parser.error('--managed must contain the preserved Attributes assembly; do not use a corrected shipping payload')
    idle_and_two_cpus()
    deadline = time.monotonic() + 120
    source = repo / 'Assets/Scripts/Editor/ShippingPipelineAttributeFilter.cs'
    source_hash = sha(source)
    managed_hashes = {p.name: sha(p) for p in managed.glob('*.dll')} if managed else None
    dotnet = data / 'NetCoreRuntime' / ('dotnet.exe' if os.name == 'nt' else 'dotnet')
    csc = data / 'DotNetSdkRoslyn/csc.dll'
    cecil = data / 'Managed/Unity.Cecil.dll'
    runtimes = [p for p in (data / 'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir()
                if p.is_dir() and re.fullmatch(r'\d+\.\d+\.\d+', p.name)]
    if not all(p.is_file() for p in (dotnet, csc, cecil)) or not runtimes:
        raise RuntimeError('Selected editor lacks the bundled compiler, runtime or Unity.Cecil')
    runtime = max(runtimes, key=lambda p: tuple(map(int, p.name.split('.'))))
    output.mkdir(parents=True, exist_ok=False)
    production_copy = output / 'ProductionFilter.cs'
    production_copy.write_bytes(source.read_bytes())
    test_copy = output / 'FilterTests.cs'
    test_copy.write_bytes((here / 'FilterTests.cs.in').read_bytes())
    shutil.copy2(cecil, output / 'Unity.Cecil.dll')
    references = ['System.Private.CoreLib.dll', 'System.Runtime.dll', 'System.Console.dll',
                  'System.Runtime.Extensions.dll', 'System.IO.FileSystem.dll', 'System.Collections.dll',
                  'System.Collections.NonGeneric.dll', 'System.ObjectModel.dll', 'System.Linq.dll',
                  'mscorlib.dll', 'netstandard.dll']
    options = ['-nologo', '-parallel-', '-target:exe', '-define:UNITY_EDITOR', '-nostdlib+',
               '-langversion:latest', f'-out:"{output / "FilterTests.dll"}"']
    options += [f'-r:"{runtime / name}"' for name in references]
    options += [f'-r:"{cecil}"', f'"{production_copy}"', f'"{test_copy}"']
    response = output / 'tests.rsp'
    response.write_text('\n'.join(options), encoding='utf-8')
    major, minor, _ = runtime.name.split('.')
    (output / 'FilterTests.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': f'net{major}.{minor}', 'framework': {'name': 'Microsoft.NETCore.App', 'version': runtime.name}}}), encoding='utf-8')
    environment = dict(os.environ, DOTNET_PROCESSOR_COUNT='2', OMP_NUM_THREADS='2',
                       OPENBLAS_NUM_THREADS='2', MKL_NUM_THREADS='2')

    def run(command, log):
        remaining = deadline - time.monotonic()
        if remaining <= 1:
            raise TimeoutError('Offline worker 120-second bound')
        result = subprocess.run(command, cwd=output, env=environment, capture_output=True,
                                text=True, encoding='utf-8', errors='replace', timeout=min(40, remaining))
        (output / log).write_text(result.stdout + result.stderr, encoding='utf-8')
        if result.returncode:
            raise RuntimeError(f'Offline process failed; inspect {log}')
        return result.stdout

    run([str(dotnet), str(csc), '@' + str(response)], 'compile.log')
    result = run([str(dotnet), str(output / 'FilterTests.dll'), str(managed) if managed else '--synthetic', str(output)], 'run.log')
    audit = dict(line.split('=', 1) for line in result.splitlines() if '=' in line)
    if audit.get('checks') != '10' or audit.get('incomingReferences') != '0':
        raise RuntimeError('Compiled test count or reference audit failed')
    if sha(source) != source_hash or sha(production_copy) != source_hash:
        raise RuntimeError('Production filter changed during verification')
    if managed and {p.name: sha(p) for p in managed.glob('*.dll')} != managed_hashes:
        raise RuntimeError('Read-only managed payload changed')
    receipt = {'status': 'PASS', 'source': 'Assets/Scripts/Editor/ShippingPipelineAttributeFilter.cs',
               'sourceSha256': source_hash, 'checks': 10, 'inputKind': 'existing-payload' if managed else 'synthetic-PE-fixtures',
               'metadataAudit': audit, 'nativeUnityPlayerLaunched': False, 'managedPayloadUnchanged': True,
               'workers': 2, 'perProcessTimeoutSeconds': 40, 'overallBoundSeconds': 120,
               'scope': 'Actual current production filter compiled with minimal Editor API stubs and real Cecil; no Unity callback lifecycle, build, install or Player acceptance.'}
    (output / 'verification.json').write_text(json.dumps(receipt, indent=2), encoding='utf-8')
    print(json.dumps(receipt))


if __name__ == '__main__':
    main()
