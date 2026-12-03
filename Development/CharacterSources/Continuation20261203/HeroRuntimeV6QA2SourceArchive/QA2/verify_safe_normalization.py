"""CPU probe of exact QA2 normalizer with shipped Unity CoreModule and actual mesh dump."""
from pathlib import Path
import subprocess,os,json,shutil,hashlib
HERE=Path(__file__).parent
O=HERE/'managed_probe';O.mkdir(exist_ok=True)
E=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
runtime=next((E/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir())
dump=Path(os.environ['TEMP'])/'teamon-codex-artifacts/hero-runtime-v1/hero-v5-headmesh-live01/headmesh.json'
snippet=(HERE/'root_acceptance/neck.body.txt').read_text()
normalizer=snippet.split('    Vector3 NormalizeAreaSum')[1].split('    double minimumAccumulatedMagnitude')[0]
normalizer='    static Vector3 NormalizeAreaSum'+normalizer
code='''using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Text.Json;using UnityEngine;
class Probe{
static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
'''+normalizer+'''
static int Main(string[] args){
var tiny=new Vector3(0,0,2.8052336e-6f);Require(tiny.normalized.sqrMagnitude==0,"Original failure not reproduced");
Require(NormalizeAreaSum(tiny,out var tinyMagnitude).sqrMagnitude==1,"Tiny vector not normalized");
int rejected=0;foreach(var bad in new[]{Vector3.zero,new Vector3(float.NaN,0,0),new Vector3(float.PositiveInfinity,0,0),new Vector3(1e-25f,0,0)}){try{NormalizeAreaSum(bad,out _);}catch{rejected++;}}
Require(rejected==4,"Invalid inputs accepted");
using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));var d=doc.RootElement;
var vertices=d.GetProperty("positions").EnumerateArray().Select(p=>new Vector3(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle())).ToArray();
var normals=new Vector3[vertices.Length];
foreach(var sub in d.GetProperty("submeshes").EnumerateArray()){
var triangles=sub.GetProperty("triangles").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
for(int i=0;i<triangles.Length;i+=3){int a=triangles[i],b=triangles[i+1],c=triangles[i+2];var n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);normals[a]+=n;normals[b]+=n;normals[c]+=n;}}
var sums=new Dictionary<(int,int,int),Vector3>();var keys=new (int,int,int)[vertices.Length];
for(int i=0;i<vertices.Length;i++){var p=vertices[i];keys[i]=(Mathf.RoundToInt(p.x*1000000),Mathf.RoundToInt(p.y*1000000),Mathf.RoundToInt(p.z*1000000));sums.TryGetValue(keys[i],out var n);sums[keys[i]]=n+normals[i];}
double minimum=double.PositiveInfinity,maxError=0;int oldZeros=0,newZeros=0;
for(int i=0;i<vertices.Length;i++){var n=sums[keys[i]];if(n.normalized.sqrMagnitude==0)oldZeros++;normals[i]=NormalizeAreaSum(n,out var magnitude);minimum=Math.Min(minimum,magnitude);maxError=Math.Max(maxError,Math.Abs(normals[i].sqrMagnitude-1));if(normals[i].sqrMagnitude==0)newZeros++;}
Require(oldZeros>0&&newZeros==0,"Red/green regression failed");
Console.WriteLine(JsonSerializer.Serialize(new{pass=true,vertices=vertices.Length,oldZeroNormals=oldZeros,newZeroNormals=newZeros,minimumAccumulatedMagnitude=minimum,maxUnitSquaredError=maxError,rejectedInvalidInputs=rejected,tinyMagnitude}));return 0;
}}
'''
(O/'Probe.cs').write_text(code)
for name in ['UnityEngine.CoreModule.dll','UnityEngine.SharedInternalsModule.dll']:shutil.copy2(E/'Managed/UnityEngine'/name,O/name)
out=O/'Probe.dll';lines=['-nologo','-target:exe','-parallel-','-nostdlib+',f'-out:"{out}"']
lines.extend(f'-r:"{p}"' for p in runtime.glob('*.dll') if (p.name.startswith('System.') and '.Native' not in p.name) or p.name in ['mscorlib.dll','netstandard.dll','Microsoft.CSharp.dll'])
lines.extend([f'-r:"{O/"UnityEngine.CoreModule.dll"}"',f'"{O/"Probe.cs"}"']);rsp=O/'probe.rsp';rsp.write_text('\n'.join(lines))
env=dict(os.environ,DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2');flags=subprocess.CREATE_NO_WINDOW|subprocess.BELOW_NORMAL_PRIORITY_CLASS
cp=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],env=env,capture_output=True,text=True,timeout=120,creationflags=flags);assert cp.returncode==0,cp.stdout+cp.stderr
(O/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net'+'.'.join(runtime.name.split('.')[:2]),'framework':{'name':'Microsoft.NETCore.App','version':runtime.name}}}))
cp=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(out),str(dump)],env=env,capture_output=True,text=True,timeout=30,creationflags=flags)
report={'pass':cp.returncode==0,'actualUnityCoreModule':str(E/'Managed/UnityEngine/UnityEngine.CoreModule.dll'),'dumpSHA256':hashlib.sha256(dump.read_bytes()).hexdigest(),'normalizerSHA256':hashlib.sha256(normalizer.encode()).hexdigest(),'stdout':cp.stdout,'stderr':cp.stderr,'UnityEditorLaunched':False}
(HERE/'safe_normalization_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report));assert cp.returncode==0
