from pathlib import Path
import hashlib,json,subprocess,os
ROOT=Path(__file__).parent;BASE=ROOT.parent
EDITOR=Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Data');runtime=EDITOR/'NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21'
source=BASE/'Floor2OfficeRoutine.cs';original=source.read_bytes();s=original.decode('utf-8')
assert hashlib.sha256(original).hexdigest()==json.loads((BASE/'manifest.json').read_text())['files'][1]['afterSha256']
s=s.replace('const float Cell=.5f;','const float Cell=.5f;\n        public static int LastGridCells,LastDequeued,LastEnqueued;')
s=s.replace('OfficePoint Point(int id)=>','LastGridCells=width*height;\n            OfficePoint Point(int id)=>')
s=s.replace('queue.Enqueue(id);','queue.Enqueue(id);LastEnqueued++;').replace('queue.Enqueue(next);','queue.Enqueue(next);LastEnqueued++;')
s=s.replace('int id=queue.Dequeue();','int id=queue.Dequeue();LastDequeued++;')
(ROOT/'InstrumentedRoutine.cs').write_text(s,encoding='utf-8')
rsp=['-nologo','-optimize+','-target:exe','-out:"'+str(ROOT/'RouteBench.dll')+'"','-nostdlib+']+['-r:"'+str(p)+'"'for p in runtime.glob('*.dll')if(p.name.startswith('System.')or p.name in ['mscorlib.dll','netstandard.dll'])and'Native'not in p.name]
rsp+=['"'+str(ROOT/name)+'"'for name in ['InstrumentedRoutine.cs','RouteCostBench.cs']]
(ROOT/'bench.rsp').write_text('\n'.join(rsp),encoding='utf-8')
dotnet=str(EDITOR/'NetCoreRuntime/dotnet.exe');csc=str(EDITOR/'DotNetSdkRoslyn/csc.dll')
subprocess.run([dotnet,csc,'@'+str(ROOT/'bench.rsp')],check=True,capture_output=True,text=True,timeout=60)
(ROOT/'RouteBench.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.21'}}}),encoding='utf-8')
r=subprocess.run([dotnet,str(ROOT/'RouteBench.dll'),str(ROOT/'scene_obstacles.json'),str(ROOT/'route_cost_receipt.json')],capture_output=True,text=True,timeout=60,env={**os.environ,'DOTNET_TieredCompilation':'0'})
if r.returncode:print(r.stdout+r.stderr);raise SystemExit(r.returncode)
assert source.read_bytes()==original,'Production staging helper changed'
d=json.loads((ROOT/'route_cost_receipt.json').read_text())
d['sceneSha256']=json.loads((ROOT/'scene_obstacles.json').read_text())['sceneSha256']
d['stagedHelperSha256']=hashlib.sha256(original).hexdigest();d['tieredCompilation']=False
(ROOT/'route_cost_receipt.json').write_text(json.dumps(d,indent=2),encoding='utf-8')
for row in d['results']:print(json.dumps(row))
print('BATCH',json.dumps(d['worstNominalFiveRoleBatch']))
