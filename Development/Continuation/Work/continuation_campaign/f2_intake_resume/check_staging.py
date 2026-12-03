"""16 restored-state cases, old-code regression, runtime compile and mutation audit."""
from pathlib import Path
import os,subprocess,json,hashlib,datetime,re
BASE=Path(__file__).parent;OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr
accepted=BASE.parent/'planning_budget/BoundedCampaignInputDriver.cs'
manifest=json.loads((BASE/'patch_manifest.json').read_text())
assert sha(accepted)==manifest['accepted_sha256']
assert sha(BASE/'BoundedCampaignInputDriver.cs')==manifest['candidate_sha256']
source=(BASE/'BoundedCampaignInputDriver.cs').read_text();previous=accepted.read_text(encoding='utf-8-sig')
def section(s):return s[s.index('    IEnumerator ObjectivesFloor2()'):s.index('    IEnumerator FinishFloor2()')]
def target_expr(s):
    expr=re.search(r'yield return CatchBatch\((Mathf.Max\([^;]+\))\);',section(s)).group(1)
    return expr.replace('Mathf.Max','max').replace('D2.FrogsDelivered','delivered').replace('G.PocketFrogCount','pocket')
new_expr,old_expr=target_expr(source),target_expr(previous)
assert 'while (G.PocketFrogCount < count)' in source
assert 'yield return Use(S2("Intake"), () => (D2.CompletedNodes & 1) != 0);' in section(source)
# This reproduces the owning SubmitFrogs contract, not invented partial-completion behavior.
director=(ROOT/'Assets/Scripts/Runtime/Floor2/Floor2Director.cs').read_text(encoding='utf-8-sig')
for contract in ['int take = Mathf.Min(3 - FrogsDelivered, gsm.PocketFrogCount);','FrogsDelivered += take;','if (FrogsDelivered >= 3) CompleteNode(0);']:
    assert contract in director
cases=[];old_failures=[]
for delivered in range(4):
    for pocket in range(4):
        complete=delivered>=3
        def simulate(expr):
            if complete:return {'caught':0,'delivered':delivered,'pocket':pocket,'intake_calls':0}
            target=eval(expr,{'__builtins__':{},'max':max},{'delivered':delivered,'pocket':pocket})
            after_catch=max(pocket,target);take=min(3-delivered,after_catch)
            return {'caught':after_catch-pocket,'delivered':delivered+take,'pocket':after_catch-take,'intake_calls':1}
        new=simulate(new_expr);old=simulate(old_expr)
        expected_catch=max(0,3-delivered-pocket)
        assert new['delivered']==3 and new['caught']==expected_catch
        assert new['pocket']==max(0,pocket-(3-delivered))
        cases.append({'delivered_before':delivered,'pocket_before':pocket,**new,'passed':True})
        if old['delivered']!=3:old_failures.append({'delivered_before':delivered,'pocket_before':pocket,**old})
assert len(old_failures)==3,old_failures
# Actual predicate is node-bit based: a no-op/partial E must not be reported as completion.
for completed_nodes in range(8):
    assert ((completed_nodes & 1)!=0)==(completed_nodes in (1,3,5,7))
assert source[:source.index('    IEnumerator ObjectivesFloor2()')]==previous[:previous.index('    IEnumerator ObjectivesFloor2()')]
assert source[source.index('        foreach (var role in new[] { Floor2EmployeeRole.OfficeManager'):]==previous[previous.index('        foreach (var role in new[] { Floor2EmployeeRole.OfficeManager'):]
(OUT/'intake_cases.json').write_text(json.dumps({'passed_cases':cases,'old_code_failures':old_failures},indent=2),encoding='utf-8')
proof=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_075946/campaign-input-report.json'
prepared=OUT/('audit_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'))
run(['python',BASE/'prepare_segment.py','--out',prepared,'--previous-report',proof,'--seconds','75'])
audit=json.loads((prepared/'manifest.json').read_text())
assert audit['mutation_audit']=='PASS' and not audit['checkpoint_installed']
lines=[];included=set()
rsp=max((ROOT/'Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
for line in rsp.read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"F2IntakeResume.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"F2IntakeResume.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):included.add(Path(line.strip('"')).name)
    lines.append(line)
lines.extend(f'"{p}"' for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs') if p.name not in included)
lines.append(f'"{BASE/"BoundedCampaignInputDriver.cs"}"')
(OUT/'runtime.rsp').write_text('\n'.join(lines),encoding='utf-8')
(OUT/'compile.log').write_text(run([EDITOR/'NetCoreRuntime/dotnet.exe',EDITOR/'DotNetSdkRoslyn/csc.dll','@'+str(OUT/'runtime.rsp')]),encoding='utf-8')
assert sha(accepted)==manifest['accepted_sha256']
receipt={'status':'PASS_CPU_ONLY','runtime_compile':'PASS','mutation_audit':'PASS','restored_inventory_cases':16,'old_code_failure_cases':old_failures,'intake_success':'Actual CompletedNodes bit0 required','accepted_source_unchanged':True,'driver_sha256':sha(BASE/'BoundedCampaignInputDriver.cs'),'prepared_without_checkpoint_install':str(prepared),'owning_files_written':False,'not_verified':['live F2 partial-inventory Continue and intake'],'limits':'2-thread .NET,120s subprocess cap,no Unity launch'}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=False,indent=2))
