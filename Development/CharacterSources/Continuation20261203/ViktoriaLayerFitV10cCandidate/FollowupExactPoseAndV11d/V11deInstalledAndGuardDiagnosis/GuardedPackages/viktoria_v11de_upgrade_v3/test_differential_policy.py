"""Execute the actual shared C# material policy; no Unity launch or Assets writes."""
from pathlib import Path
import json,os,shutil,subprocess
S=Path(__file__).parent
P=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
runtime=E/'NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21'
out=S/'differential_test_runtime';out.mkdir(exist_ok=True)
newton=P/'Library/PackageCache/com.unity.nuget.newtonsoft-json@4dfd81071c64/Runtime/Newtonsoft.Json.dll'
shutil.copy2(newton,out/newton.name)
binary=out/'PolicyTests.dll'
lines=['-target:exe','-nostdlib+',f'-out:"{binary}"']
lines += [f'-r:"{p}"' for p in runtime.glob('*.dll') if (p.name.startswith('System.') and '.Native.' not in p.name) or p.name in ['mscorlib.dll','netstandard.dll','Microsoft.CSharp.dll']]
lines += [f'-r:"{out/newton.name}"',f'"{S/"UnrelatedPolicy.cs"}"',f'"{S/"UnrelatedPolicyTests.cs"}"']
rsp=out/'test.rsp';rsp.write_text('\n'.join(lines))
env=dict(os.environ,DOTNET_PROCESSOR_COUNT='2')
subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],check=True,timeout=120,env=env)
binary.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.21'}}}))
subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(binary),str(S/'runtime_font_counter_contract.json'),str(S/'differential_policy_test_receipt.json')],check=True,timeout=30,env=env)
