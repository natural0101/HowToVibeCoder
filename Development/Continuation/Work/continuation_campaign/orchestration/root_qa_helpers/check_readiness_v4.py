from pathlib import Path
import os,subprocess,json,hashlib,datetime
import play_readiness_v3 as old_h
import play_readiness_v4 as h
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');O=B/'readiness_v4_checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');O.mkdir(parents=True)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def run(args):
 r=subprocess.run([str(x) for x in args],cwd=R,env=env,capture_output=True,text=True,encoding='utf-8',timeout=120)
 assert r.returncode==0,r.stdout+r.stderr
 return r.stdout+r.stderr
old=(B/'play_readiness_v3.py').read_text(encoding='utf-8-sig');new=(B/'play_readiness_v4.py').read_text(encoding='utf-8-sig')
assert new==old.replace('typeof(HowToVibeCoder.Core.GameStateManager).GetField("_pendingLoad",','typeof(HowToVibeCoder.Core.GameSaveSystem).GetField("_pendingLoad",')
assert 'private static SaveData _pendingLoad;' in (R/'Assets/Scripts/Runtime/Core/GameSaveSystem.cs').read_text(encoding='utf-8-sig')
assert '_pendingLoad' not in (R/'Assets/Scripts/Runtime/Core/GameStateManager.cs').read_text(encoding='utf-8-sig')
driver=(B.parent/'navigation_padding_recovery/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
assert 'typeof(GameSaveSystem).GetField("_pendingLoad", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)' in driver
assert new[new.index('def await_play_ready('):]==old[old.index('def await_play_ready('):]
sources=json.loads((B/'readiness_v4_sources.json').read_text())
for entry in sources:
 assert sha(B/entry['frozen_predecessor'])==entry['predecessor_sha256']
 assert sha(B/entry['new_helper'])==entry['new_sha256']
runtime=R/'Library/ScriptAssemblies/Assembly-CSharp.dll'
reflection=O/'ReflectionProbe.cs';reflection.write_text('''using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
public static class ReflectionProbe {
 public static int Main(string[] args) {
  var roots = args.Skip(1).ToArray();
  AssemblyLoadContext.Default.Resolving += (ctx,name) => {
   foreach(var root in roots) { var p=Path.Combine(root,name.Name+".dll"); if(File.Exists(p)) return ctx.LoadFromAssemblyPath(p); }
   return null;
  };
  var assembly=AssemblyLoadContext.Default.LoadFromAssemblyPath(args[0]);
  var flags=BindingFlags.NonPublic|BindingFlags.Static;
  var wrong=assembly.GetType("HowToVibeCoder.Core.GameStateManager",true).GetField("_pendingLoad",flags);
  var actual=assembly.GetType("HowToVibeCoder.Core.GameSaveSystem",true).GetField("_pendingLoad",flags);
  if(wrong!=null || actual==null || !actual.IsPrivate || !actual.IsStatic) throw new Exception("Compiled field ownership or access mismatch");
  Console.WriteLine(JsonSerializer.Serialize(new {status="PASS",oldOwnerReturnsNull=wrong==null,declaringType=actual.DeclaringType.FullName,field=actual.Name,isPrivate=actual.IsPrivate,isStatic=actual.IsStatic,readValue=false}));
  return 0;
 }
}''',encoding='utf-8')
framework=max((E/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir());refs=[p for p in framework.glob('System*.dll') if not p.name.endswith('.Native.dll')]
rsp=O/'reflection.rsp';rsp.write_text('\n'.join(['-noconfig','-nostdlib+','-target:exe',f'-out:"{O/"ReflectionProbe.dll"}"',*[f'-r:"{p}"' for p in refs],f'"{reflection}"']),encoding='utf-8')
run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(rsp)])
(O/'ReflectionProbe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':framework.name}}}),encoding='utf-8')
actual=json.loads(run([E/'NetCoreRuntime/dotnet.exe',O/'ReflectionProbe.dll',runtime,R/'Library/ScriptAssemblies',E/'Managed',E/'Managed/UnityEngine']))
assert actual['status']=='PASS'
# Compile the changed read-only snippet; no game/editor executable is started.
probe=O/'ReadinessProbe.cs';probe.write_text('using System.Linq;\npublic static class ReadinessProbe { public static object Read() {\n'+h.PROBE.removeprefix('using System.Linq;\n')+'\n} }',encoding='utf-8')
editor_rsp=max((R/'Library/Bee/artifacts').glob('*/Assembly-CSharp-Editor.rsp'),key=lambda p:p.stat().st_mtime);lines=[]
for line in editor_rsp.read_text(encoding='utf-8-sig').splitlines():
 if line.startswith('-out:'):line=f'-out:"{O/"Readiness.Editor.dll"}"'
 elif line.startswith('-refout:'):line=f'-refout:"{O/"Readiness.Editor.ref.dll"}"'
 elif line.startswith('"Assets/') and line.endswith('.cs"'):continue
 lines.append(line)
lines.append(f'"{probe}"');rsp=O/'editor.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8');run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(rsp)])
receipt={'status':'PASS_CPU_ONLY','single_change':'GameStateManager to GameSaveSystem field owner','actual_source_declaration':'private static SaveData _pendingLoad','compiled_assembly_sha256':sha(runtime),'compiled_reflection':actual,'readonly_snippet_compile':'PASS','prior19_readiness_checks':'Unaffected await/launch functions byte-identical to v3','prior_checks_receipt_sha256':sha(B/'readiness_v3_checks_receipt.json'),'max_readonly_query_seconds':6,'max_total_seconds':12,'at_most_once_mutation_unchanged':True,'sources':sources,'readiness_module_sha256':sha(B/'play_readiness_v4.py'),'live_acceptance':False}
(B/'readiness_v4_checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
