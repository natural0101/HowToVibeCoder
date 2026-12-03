from pathlib import Path
import subprocess,os,json,time
O=Path(__file__).parent;E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');runtime=next((E/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir())
env=dict(os.environ,DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2');out=O/'RigidAttachmentHarness.dll'
lines=['-nologo','-target:exe','-parallel-','-nostdlib+',f'-out:"{out}"']
lines.extend(f'-r:"{p}"' for p in runtime.glob('*.dll') if (p.name.startswith('System.') and '.Native' not in p.name) or p.name in ['mscorlib.dll','netstandard.dll','Microsoft.CSharp.dll'])
lines.extend(f'"{p}"' for p in [O/'ManagedUnityStubs.cs',O/'RigidAttachmentHarness.cs',O.parent/'HeroWeaponPoseDriver.cs',O.parent/'HeroRigidAttachments.cs'])
rsp=O/'harness.rsp';rsp.write_text('\n'.join(lines));t=time.monotonic()
cp=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(E/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)],env=env,capture_output=True,text=True,timeout=120)
print(cp.stdout,cp.stderr);assert cp.returncode==0
(O/'RigidAttachmentHarness.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net'+'.'.join(runtime.name.split('.')[:2]),'framework':{'name':'Microsoft.NETCore.App','version':runtime.name}}}))
cp=subprocess.run([str(E/'NetCoreRuntime/dotnet.exe'),str(out),str(O.parent/'Config/hero_shotgun_grip_v16.json'),str(O/'button_mesh_fixture.json')],env=env,capture_output=True,text=True,timeout=120)
print(cp.stdout,cp.stderr)
(O/'rigid_result.json').write_text(json.dumps({'pass':cp.returncode==0,'scope':'Actual driver compiled/executed with managed Unity API adapter; not engine/runtime acceptance','seconds':time.monotonic()-t,'stdout':cp.stdout,'stderr':cp.stderr},indent=2));raise SystemExit(cp.returncode)
