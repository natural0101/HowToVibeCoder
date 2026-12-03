"""CPU managed probe of shipped Vector3.Normalize; never starts Unity Editor."""
from pathlib import Path
import subprocess,os,json,shutil
O=Path(__file__).parent/'managed_probe';O.mkdir(exist_ok=True);E=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');runtime=next((E/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir())
code='''using System;using UnityEngine;class Probe{static int Main(){var tiny=new Vector3(0,0,2.8052336e-6f);var got=tiny.normalized;var safe=tiny/tiny.magnitude;bool pass=got.sqrMagnitude==0&&Math.Abs(safe.magnitude-1)<1e-6;Console.WriteLine("epsilon="+Vector3.kEpsilon+";input="+tiny.magnitude+";normalized="+got.magnitude+";explicit="+safe.magnitude);return pass?0:1;}}'''
(O/'Probe.cs').write_text(code)
for name in ['UnityEngine.CoreModule.dll','UnityEngine.SharedInternalsModule.dll']:shutil.copy2(E/'Managed/UnityEngine'/name,O/name)
out=O/'Probe.dll';lines=['-nologo','-target:exe','-parallel-','-nostdlib+',f'-out:"{out}"']
lines.extend(f'-r:"{p}"' for p in runtime.glob('*.dll') if (p.name.startswith('System.') and '.Native' not in p.name) or p.name in ['mscorlib.dll','netstandard.dll','Microsoft.CSharp.dll'])
lines.extend([f'-r:"{O/"UnityEngine.CoreModule.dll"}"',f'"{O/"Probe.cs"}"']);rsp=O/'probe.rsp';rsp.write_text('\n'.join(lines))
env=dict(os.environ,DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2');flags=subprocess.CREATE_NO_WINDOW|subprocess.BELOW_NORMAL_PRIORITY_CLASS
cp=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],env=env,capture_output=True,text=True,timeout=120,creationflags=flags);assert cp.returncode==0,cp.stdout+cp.stderr
(O/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net'+'.'.join(runtime.name.split('.')[:2]),'framework':{'name':'Microsoft.NETCore.App','version':runtime.name}}}))
cp=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(out)],env=env,capture_output=True,text=True,timeout=30,creationflags=flags)
report={'pass':cp.returncode==0,'actualUnityCoreModule':str(E/'Managed/UnityEngine/UnityEngine.CoreModule.dll'),'stdout':cp.stdout,'stderr':cp.stderr,'UnityEditorLaunched':False};(O.parent/'actual_normalize_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report));assert cp.returncode==0
