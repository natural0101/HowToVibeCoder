"""Portable offline travel-income regression. Never launches or edits Unity.

Extracts the current owning travel assignment and ContractSaveState declaration,
compiles the actual ShiftResultRank source, and reproduces the former null-reset
bug as a deliberate mutant. System.Text.Json tests are not Unity JsonUtility or
live scene-travel acceptance. Uses only Python's standard library.
"""
from pathlib import Path
import argparse,ctypes,hashlib,json,os,re,shutil,subprocess,sys,time

HERE=Path(__file__).resolve().parent
OWNER_SAVE='Assets/Scripts/Runtime/Core/GameSaveSystem.cs'
OWNER_STATE='Assets/Scripts/Runtime/Core/GameStateManager.cs'
OWNER_RANK='Assets/Scripts/Runtime/Core/ShiftResultRank.cs'
EXPECTED_CHECKS=48


def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def mask_noncode(source):
    # Preserve offsets while ignoring comments, quoted strings/chars and braces
    # inside them. Current owning declarations do not use C# raw-string literals.
    if '\"\"\"' in source:raise RuntimeError('Raw C# string syntax requires an explicit extractor update')
    pattern=r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
    return re.sub(pattern,lambda match:' '*len(match.group()),source)


def extract_block(source,signature):
    masked=mask_noncode(source);matches=list(re.finditer(signature,masked))
    if len(matches)!=1:raise RuntimeError('Owning declaration must match exactly once: '+signature)
    start=matches[0].start();opening=masked.find('{',matches[0].end())
    if opening<0:raise RuntimeError('Owning declaration has no body')
    depth=0
    for index in range(opening,len(masked)):
        if masked[index]=='{':depth+=1
        elif masked[index]=='}':
            depth-=1
            if depth==0:return source[start:index+1]
    raise RuntimeError('Owning declaration braces are incomplete')


def travel_assignment(source):
    method=extract_block(source,r'public\s+static\s+bool\s+QueueTravelToFloor\s*\(')
    masked=mask_noncode(method)
    matches=list(re.finditer(r'\bdata\s*\.\s*Contracts\s*=\s*(?!=)',masked))
    if len(matches)!=1:raise RuntimeError('Expected exactly one Contracts assignment inside QueueTravelToFloor')
    end=masked.find(';',matches[0].end())
    if end<0:raise RuntimeError('Contracts assignment lacks terminator')
    return method[matches[0].start():end+1]


def find_repo(explicit):
    candidates=[explicit] if explicit else [HERE,*HERE.parents,Path.cwd(),*Path.cwd().parents]
    for candidate in candidates:
        if candidate and all((Path(candidate)/path).is_file() for path in [OWNER_SAVE,OWNER_STATE,OWNER_RANK]):return Path(candidate).resolve()
    raise RuntimeError('Pass --repo pointing at the Unity repository')


def version_key(value):return tuple(int(x) for x in re.findall(r'\d+',value))


def toolchain(args,invoke):
    if args.unity_data:
        data=args.unity_data.resolve();dotnet=data/'NetCoreRuntime'/('dotnet.exe' if os.name=='nt' else 'dotnet')
        csc=data/'DotNetSdkRoslyn/csc.dll';runtimes=data/'NetCoreRuntime/shared/Microsoft.NETCore.App'
        versions=[p for p in runtimes.iterdir() if p.is_dir()]
        framework=max(versions,key=lambda p:version_key(p.name))
    else:
        found=args.dotnet or shutil.which('dotnet')
        if not found:raise RuntimeError('No .NET SDK; pass --unity-data <Unity Editor/Data> or --dotnet <SDK host>')
        dotnet=Path(found).resolve()
        sdk_rows=re.findall(r'(?m)^([^\s]+)\s+\[([^\]]+)\]',invoke([str(dotnet),'--list-sdks']).stdout)
        if not sdk_rows:raise RuntimeError('A .NET SDK with Roslyn is required')
        sdk_version,sdk_root=max(sdk_rows,key=lambda row:version_key(row[0]));csc=Path(sdk_root)/sdk_version/'Roslyn/bincore/csc.dll'
        runtime_rows=re.findall(r'(?m)^Microsoft\.NETCore\.App\s+([^\s]+)\s+\[([^\]]+)\]',invoke([str(dotnet),'--list-runtimes']).stdout)
        if not runtime_rows:raise RuntimeError('Microsoft.NETCore.App runtime missing')
        runtime_version,runtime_root=max(runtime_rows,key=lambda row:version_key(row[0]));framework=Path(runtime_root)/runtime_version
    if not dotnet.is_file() or not csc.is_file():raise RuntimeError('Compiler/host files missing')
    if version_key(framework.name)<(6,0):raise RuntimeError('.NET6 or later required for field serialization')
    return dotnet,csc,framework


def limit_cpu():
    if os.name=='nt':
        kernel=ctypes.WinDLL('kernel32',use_last_error=True)
        kernel.GetCurrentProcess.restype=ctypes.c_void_p
        kernel.GetProcessAffinityMask.argtypes=[ctypes.c_void_p,ctypes.POINTER(ctypes.c_size_t),ctypes.POINTER(ctypes.c_size_t)]
        kernel.SetProcessAffinityMask.argtypes=[ctypes.c_void_p,ctypes.c_size_t]
        handle=kernel.GetCurrentProcess();allowed=ctypes.c_size_t();system=ctypes.c_size_t()
        if not kernel.GetProcessAffinityMask(handle,ctypes.byref(allowed),ctypes.byref(system)):raise ctypes.WinError(ctypes.get_last_error())
        mask=sum([1<<bit for bit in range(ctypes.sizeof(ctypes.c_size_t)*8) if allowed.value&(1<<bit)][:2])
        if not kernel.SetProcessAffinityMask(handle,mask):raise ctypes.WinError(ctypes.get_last_error())
    elif hasattr(os,'sched_getaffinity'):os.sched_setaffinity(0,sorted(os.sched_getaffinity(0))[:2])


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo',type=Path);parser.add_argument('--out',type=Path,required=True)
    tools=parser.add_mutually_exclusive_group();tools.add_argument('--unity-data',type=Path);tools.add_argument('--dotnet')
    args=parser.parse_args();repo=find_repo(args.repo);out=args.out.resolve()
    if out==repo or repo in out.parents:raise RuntimeError('Use an external fresh output directory; production tree is read-only')
    out.mkdir(parents=True,exist_ok=False);limit_cpu();deadline=time.monotonic()+120
    env=dict(os.environ,DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2')
    def invoke(argv):
        remaining=deadline-time.monotonic()
        if remaining<=0:raise TimeoutError('Total120second regression budget exhausted')
        return subprocess.run(argv,cwd=out,env=env,capture_output=True,text=True,encoding='utf-8',timeout=remaining)
    inputs={path:sha(repo/path) for path in [OWNER_SAVE,OWNER_STATE,OWNER_RANK]}
    inputs['RankTests.cs']=sha(HERE/'RankTests.cs')
    report={'status':'FAIL','inputs':inputs,'checksExpected':EXPECTED_CHECKS,'scope':'offline extracted production assignment/state/rank; System.Text.Json field serialization, not native JsonUtility or scene travel','redMutation':'data.Contracts = null;','results':{}}
    try:
        dotnet,csc,framework=toolchain(args,invoke)
        assignment=travel_assignment((repo/OWNER_SAVE).read_text(encoding='utf-8-sig'))
        contract=extract_block((repo/OWNER_STATE).read_text(encoding='utf-8-sig'),r'public\s+sealed\s+class\s+ContractSaveState\b')
        report['productionAssignment']=assignment
        extracted=out/'ContractSaveState.extracted.cs'
        extracted.write_text('using System; namespace HowToVibeCoder.Core { public sealed class GameStateManager { [Serializable]\n'+contract+'\n} }\n',encoding='utf-8')
        references=['System.Private.CoreLib','System.Runtime','System.Console','System.Text.Json','System.Collections','System.Memory','System.Runtime.Extensions','netstandard']
        for phase,statement in [('red',report['redMutation']),('green',assignment)]:
            generated=out/('TravelPreparation.'+phase+'.cs')
            generated.write_text('using System.Text.Json; using HowToVibeCoder.Core; public static class TravelPreparation { public static RankTests.SavedShift Apply(RankTests.SavedShift departure) { var options=new JsonSerializerOptions{IncludeFields=true}; var data=JsonSerializer.Deserialize<RankTests.SavedShift>(JsonSerializer.SerializeToUtf8Bytes(departure,options),options); var gsm=new { TotalEarned=data.Contracts?.TotalEarned ?? data.Cash }; '+statement+' return data; } }',encoding='utf-8')
            dll=out/('RankTests.'+phase+'.dll');rsp=out/('tests.'+phase+'.rsp')
            options=['-nologo','-parallel-','-target:exe',f'-out:"{dll}"']+[f'-r:"{framework/(name+".dll")}"' for name in references]
            options += [f'"{path}"' for path in [repo/OWNER_RANK,HERE/'RankTests.cs',extracted,generated]]
            rsp.write_text('\n'.join(options),encoding='utf-8')
            compiled=invoke([str(dotnet),str(csc),'@'+str(rsp)])
            (out/('compile.'+phase+'.log')).write_text(compiled.stdout+compiled.stderr,encoding='utf-8')
            if compiled.returncode:raise RuntimeError('Compile failed for '+phase+'; inspect external compile log')
            dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net'+str(version_key(framework.name)[0])+'.0','framework':{'name':'Microsoft.NETCore.App','version':framework.name}}}),encoding='utf-8')
            tested=invoke([str(dotnet),str(dll)])
            (out/('tests.'+phase+'.log')).write_text(tested.stdout+tested.stderr,encoding='utf-8')
            report['results'][phase]={'exitCode':tested.returncode,'assignment':statement,'stdout':tested.stdout,'stderr':tested.stderr}
            if phase=='red':
                if tested.returncode==0 or 'travel to floor 2 preserves serialized cumulative income' not in tested.stderr:raise RuntimeError('Historical mutation did not fail at the targeted income regression')
            else:
                if tested.returncode:raise RuntimeError('Current production regression failed; inspect tests.green.log')
                payload=json.loads(tested.stdout)
                if payload.get('status')!='PASS' or payload.get('checks')!=EXPECTED_CHECKS:raise RuntimeError('Unexpected check result/count')
        if any(sha(repo/path)!=digest for path,digest in inputs.items() if path!='RankTests.cs'):raise RuntimeError('Production inputs changed during verification')
        if sha(HERE/'RankTests.cs')!=inputs['RankTests.cs']:raise RuntimeError('Regression source changed during verification')
        report['status']='RED_GREEN_PASS';report['greenChecks']=EXPECTED_CHECKS
    except Exception as exc:report['error']=type(exc).__name__+': '+str(exc)
    (out/'verification.json').write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf-8')
    print(json.dumps({'status':report['status'],'greenChecks':report.get('greenChecks'),'error':report.get('error'),'output':str(out)}))
    return 0 if report['status']=='RED_GREEN_PASS' else 1


if __name__=='__main__':raise SystemExit(main())
