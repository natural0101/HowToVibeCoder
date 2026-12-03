"""CPU compiler and real C# JSON roundtrip, no Unity launch/save installation."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,difflib
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',PYTHONUTF8='1')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(args):
    r=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,capture_output=True,text=True,encoding='utf-8',timeout=120)
    if r.returncode:raise RuntimeError(r.stdout+r.stderr)
    return r.stdout+r.stderr
old_path=BASE.parent/'f2_resume_lifecycle/BoundedCampaignInputDriver.cs';old=old_path.read_text(encoding='utf-8-sig')
assert sha(old_path)=='5e1345bb0778ddc284735a807a6834208c444f9fb07e658fea979c52f352e08e'
source=(BASE/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
start=source.index('    public static string EvidenceJson(object value)');end=source.index('    void Save() =>',start)
method=source[start:end]
assert source[source.index('    void Finish('):]==old[old.index('    void Finish('):]
assert source[:source.index('    public static string Status()')]==old[:old.index('    public static string Status()')]
assert source[source.index('    public static string Status()'):source.index('    // Pipeline eval types')].replace('EvidenceJson(Instance.report)','JsonUtility.ToJson(Instance.report, true)')==old[old.index('    public static string Status()'):old.index('    void Save() =>')]
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_092115'
parent_path=proof/'campaign-input-report.json';parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
assert parent['status']=='CHECKPOINT_SAVED' and parent['resumeStateMatched']
assert 'resumeExpected' not in parent and 'resumeTimeline' not in parent and 'plans' not in parent and 'stages' not in parent
checkpoint=Path(parent['checkpointPath']);assert sha(checkpoint)==parent['checkpointSha256']
sample='''using System; using System.Collections; using System.Collections.Generic; using System.Globalization; using System.Linq;
public static class EvidenceWriterProbe {
METHOD
public class V { public float x=1.25f,y=-2.5f,z=20f; }
public class Probe { public int Cash=1575; public float Hp=81; public V PlayerPos=new V(); }
public class Sample { public Probe resumeExpected=new Probe(); public Probe resumeActual=new Probe(); public List<Probe> resumeTimeline=new List<Probe>{new Probe()}; public List<Probe> stages=new List<Probe>{new Probe()}; public List<Probe> plans=new List<Probe>{new Probe()}; public List<int> floorTransitions=new List<int>{1,2}; public bool matched=true; public string note="RU русский \\"quoted\\" \\\\ line\\n\\t"; public Probe missing=null; public double elapsed=0.123456789012345; }
public static string Run() { CultureInfo.CurrentCulture=new CultureInfo("ru-RU"); return EvidenceJson(new Sample()); }
public static bool RejectNonFinite() { try { EvidenceJson(double.NaN); return false; } catch(InvalidOperationException) { return true; } }
}
'''.replace('METHOD',method)
(OUT/'EvidenceWriterProbe.cs').write_text(sample,encoding='utf-8')
ps=f"Add-Type -Path '{(OUT/'EvidenceWriterProbe.cs').as_posix()}'\n[IO.File]::WriteAllText('{(OUT/'roundtrip.json').as_posix()}', [EvidenceWriterProbe]::Run())\nif (-not [EvidenceWriterProbe]::RejectNonFinite()) {{ throw 'Nonfinite accepted' }}\n"
(OUT/'roundtrip.ps1').write_text(ps,encoding='utf-8')
run(['pwsh','-NoProfile','-File',OUT/'roundtrip.ps1'])
decoded=json.loads((OUT/'roundtrip.json').read_text(encoding='utf-8-sig'))
for key in ['resumeExpected','resumeActual']:assert decoded[key]['Cash']==1575 and decoded[key]['PlayerPos']=={'x':1.25,'y':-2.5,'z':20}
for key in ['resumeTimeline','stages','plans']:assert len(decoded[key])==1 and decoded[key][0]['Hp']==81
assert decoded['floorTransitions']==[1,2] and decoded['matched'] and decoded['missing'] is None
assert decoded['note']=='RU русский "quoted" \\ line\n\t' and abs(decoded['elapsed']-.123456789012345)<1e-16
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',parent_path,'--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text(encoding='utf-8-sig'));assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set();rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"ReceiptJson.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"ReceiptJson.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"');(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
assert sha(old_path)=='5e1345bb0778ddc284735a807a6834208c444f9fb07e658fea979c52f352e08e'
(BASE/'writer.diff').write_text(''.join(difflib.unified_diff(old.splitlines(True),source.splitlines(True),fromfile='f2_resume_lifecycle',tofile='receipt_json_v2')),encoding='utf-8')
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','csharp_json_roundtrip':'PASS','checks':['nested expected/actual/vector fields','lists of custom objects: timeline/stages/plans','primitive lists','null','ru-RU culture invariant numbers','unicode/quotes/backslash/newline/tab strings','nonfinite rejection'],'scope':'writer and Status only; all gameplay and resume guard routines byte-identical','driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'frozen_predecessor_unchanged':True,'parent_report':str(parent_path),'parent_checkpoint_sha256':sha(checkpoint),'parent_resume_pass':True,'prior_missing_fields':['resumeExpected','resumeActual','resumeTimeline','resumeComparison','stages','plans'],'checkpoint_installed':False,'owning_files_written':False,'live_json_acceptance':False,'prepared_launch':str(prepared)}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=True,indent=2))
