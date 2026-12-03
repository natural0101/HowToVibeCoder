"""Compile/run the exact pure capture gate from the candidate, no Unity/player."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import psutil

HERE = Path(__file__).resolve().parent
DATA = Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
RUNTIME = DATA / 'NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21'
source = (HERE / 'StandaloneMenuReview.cs').read_text(encoding='utf-8')
helper = source[source.index('    internal sealed class StandalonePngWriteGate'):source.rfind('\n}')]
test = r'''
using System;
using System.IO;
using HowToVibeCoder.QA;
class Program
{
    static int checks;
    static void Check(bool value, string label) { if (!value) throw new Exception(label); checks++; }
    static void Throws<T>(Action action, string label) where T : Exception
    { try { action(); } catch (T) { checks++; return; } throw new Exception("Did not reject " + label); }
    static void Main(string[] args)
    {
        string folder=args[0], original=args[1]; Directory.CreateDirectory(folder);
        byte[] png=File.ReadAllBytes(original); int i=0;
        Func<StandalonePngWriteGate> create=()=> { i++; return new StandalonePngWriteGate(0,"Playing/scene1",1920,1080,Path.Combine(folder,i+"-a.png"),Path.Combine(folder,i+"-b.png")); };
        Func<string> first=()=>Path.Combine(folder,i+"-a.png"); Func<string> second=()=>Path.Combine(folder,i+"-b.png");
        var gate=create();
        Check(gate.Observe(.3,3,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"Late writer must not fail at v1 deadline");
        File.WriteAllBytes(first(),png);
        Check(gate.Observe(.4,4,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"First complete observation not stable");
        Check(gate.Observe(.61,6,"Playing/scene1")==StandalonePngWriteGate.Decision.Ready,"Late complete PNG becomes ready");
        Check(gate.ReadyPath==first(),"Correct attempt bound");
        gate=create(); File.WriteAllBytes(first(),new ArraySegment<byte>(png,0,png.Length-12).ToArray());
        Check(gate.Observe(.3,3,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"Truncated IEND rejected");
        Check(gate.Observe(2.01,40,"Playing/scene1")==StandalonePngWriteGate.Decision.Retry,"One retry after2s");
        Check(gate.Observe(2.1,42,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"No duplicate retry");
        File.WriteAllBytes(second(),png);
        Check(gate.Observe(2.2,44,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"Retry must stabilize");
        Check(gate.Observe(2.41,47,"Playing/scene1")==StandalonePngWriteGate.Decision.Ready,"Retry captures complete PNG");
        Check(gate.ReadyPath==second(),"Truncated first attempt cannot win");
        gate=create();
        Check(gate.Observe(2.01,40,"Playing/scene1")==StandalonePngWriteGate.Decision.Retry,"Lost request retry");
        File.WriteAllBytes(first(),png);
        Check(gate.Observe(2.1,42,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"Late original still waits stability");
        Check(gate.Observe(2.31,45,"Playing/scene1")==StandalonePngWriteGate.Decision.Ready,"Late original valid only in same state");
        gate=create(); File.WriteAllBytes(first(),png);
        gate.Observe(.1,2,"Playing/scene1");
        Throws<InvalidOperationException>(()=>gate.Observe(.4,8,"Pause/scene1"),"screen change");
        Throws<InvalidOperationException>(()=>gate.Observe(.4,8,"Playing/scene2"),"scene change");
        Throws<InvalidOperationException>(()=>gate.CheckIdentity("Playing/scene1/other-manager"),"manager change");
        Throws<TimeoutException>(()=>gate.Observe(5.01,101,"Playing/scene1"),"5second deadline even with old complete file");
        gate=create(); byte[] wrong=(byte[])png.Clone(); wrong[19]=0; File.WriteAllBytes(first(),wrong);
        Check(gate.Observe(.3,3,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"Wrong image resolution rejected");
        long length,ticks; Check(!StandalonePngWriteGate.TryCompletePng(first(),1920,1080,out length,out ticks),"IHDR resolution gate");
        gate=create(); File.WriteAllBytes(first(),png); gate.Observe(.1,1,"Playing/scene1");
        Check(gate.Observe(.5,2,"Playing/scene1")==StandalonePngWriteGate.Decision.Pending,"One frame not enough");
        Check(gate.Observe(.51,3,"Playing/scene1")==StandalonePngWriteGate.Decision.Ready,"Two stable frames accepted");
        Console.WriteLine("CAPTURE_GATE_PASS checks="+checks);
    }
}
'''
# Use ArraySegment.ToArray without extra LINQ dependency.
test=test.replace('new ArraySegment<byte>(png,0,png.Length-12).ToArray()', 'png[..(png.Length-12)]')
generated = HERE / 'capture_gate_test.cs'
generated.write_text(test + '\nnamespace HowToVibeCoder.QA {\n' + helper + '\n}\n', encoding='utf-8')
target = HERE / 'capture_gate_test.dll'
rsp = HERE / 'capture_gate_test.rsp'
references = ['System.Private.CoreLib.dll', 'System.Runtime.dll', 'System.Console.dll', 'System.IO.dll', 'System.IO.FileSystem.dll']
rsp.write_text('\n'.join(['-target:exe','-nostdlib+','-parallel-','-out:"'+str(target)+'"'] + ['-r:"'+str(RUNTIME/p)+'"' for p in references] + ['"'+str(generated)+'"']), encoding='utf-8')
(HERE/'capture_gate_test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.21'}}}))
env=os.environ.copy();env['DOTNET_PROCESSOR_COUNT']='2';env['OMP_NUM_THREADS']='2'
def run(command):
    p=subprocess.Popen(command,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,env=env)
    try:
        process=psutil.Process(p.pid);process.cpu_affinity(process.cpu_affinity()[:2]);output,_=p.communicate(timeout=120)
    except BaseException:p.kill();p.communicate();raise
    if p.returncode:raise RuntimeError(output)
    return output
compile_output=run([str(DATA/'NetCoreRuntime/dotnet.exe'),str(DATA/'DotNetSdkRoslyn/csc.dll'),'@'+str(rsp)])
evidence=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-standalone-menu-suite/20261203_142740_0e97b033/playing_fixture.png'
fixture=HERE/'capture-gate-fixture'
if fixture.exists(): raise RuntimeError('Test fixture already exists; preserve first test and use another directory')
output=run([str(DATA/'NetCoreRuntime/dotnet.exe'),str(target),str(fixture),str(evidence)])
report={'status':'CAPTURE_GATE_PASS','output':output.strip(),'helperSha256':hashlib.sha256(helper.encode()).hexdigest(),
        'candidateSha256':hashlib.sha256((HERE/'StandaloneMenuReview.cs').read_bytes()).hexdigest(), 'nativeUnityOrPlayerLaunches':0,
        'liveEvidence':str(evidence),'latePngVsFailReceiptMilliseconds':66.315,'deadlineSeconds':5,'retryAfterSeconds':2,'retryCountMaximum':1,
        'preservedTotalDeadlines':{'runtime':85,'wrapper':110},'visualAcceptance':'PENDING_ROOT_REBUILD_AND_NEW_RUN'}
(HERE/'capture-gate-checks.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report))
