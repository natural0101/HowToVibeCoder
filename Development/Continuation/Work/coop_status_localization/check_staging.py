"""Compile staged runtime and verify status translation only; no Unity/network launch."""
from pathlib import Path
import os,subprocess,re,json,hashlib

BASE=Path(__file__).parent
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EDITOR=Path(r'C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data')
OUT=BASE/'checks';OUT.mkdir(exist_ok=True)
ENV=os.environ.copy();ENV.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
DOTNET=EDITOR/'NetCoreRuntime/dotnet.exe';CSC=EDITOR/'DotNetSdkRoslyn/csc.dll'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(args):
    result=subprocess.run([str(x) for x in args],cwd=ROOT,env=ENV,text=True,capture_output=True,timeout=120)
    if result.returncode:raise RuntimeError(result.stdout+result.stderr)
    return result.stdout+result.stderr

names=('SteamCoopTransport.cs','LanCoopSession.cs','CoopStatusMessage.cs')
sources={n:BASE/n for n in names}
manifest=json.loads((BASE/'patch_manifest.json').read_text(encoding='utf-8'))
for n,row in manifest['sources'].items():
    assert sha(ROOT/'Assets/Scripts/Runtime/Coop'/n)==row['owning_sha256'],f'Owning source drift: {n}'
    assert sha(BASE/n)==row['staged_sha256'],f'Staged source drift: {n}'

rsp=[];included=set();replaced=set()
for line in (ROOT/'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp').read_text(encoding='utf-8-sig').splitlines():
    if line.startswith('-out:'):line=f'-out:"{OUT/"CoopStatus.Runtime.dll"}"'
    elif line.startswith('-refout:'):line=f'-refout:"{OUT/"CoopStatus.Runtime.ref.dll"}"'
    elif line.startswith('"Assets/') and line.endswith('.cs"'):
        n=Path(line.strip('"')).name;included.add(n)
        if n in sources:line=f'"{sources[n]}"';replaced.add(n)
    rsp.append(line)
for p in (ROOT/'Assets/Scripts/Runtime').rglob('*.cs'):
    if p.name not in included:
        rsp.append(f'"{sources.get(p.name,p)}"');included.add(p.name)
        if p.name in sources:replaced.add(p.name)
for n,p in sources.items():
    if n not in included:rsp.append(f'"{p}"');replaced.add(n)
assert replaced==set(names)
(OUT/'runtime.rsp').write_text('\n'.join(rsp),encoding='utf-8')
(OUT/'runtime_compile.log').write_text(run([DOTNET,CSC,'@'+str(OUT/'runtime.rsp')]),encoding='utf-8')

# Compile the actual helper against a tiny language selector; verify language changes
# re-evaluate an already stored message and never reinterpret diagnostic arguments.
literal=r'"(?:\\.|[^"\\])*"'
triples=[]
for n in names[:2]:
    source=(BASE/n).read_text(encoding='utf-8')
    triples.extend(tuple(json.loads(x) for x in m.groups()) for m in re.finditer(r'new CoopStatusMessage\(('+literal+r'),\s*('+literal+r'),\s*('+literal+r')',source))
rows=[]
for triple in dict.fromkeys(triples):
    placeholders=[set(re.findall(r'\{(\d+)\}',x)) for x in triple]
    assert placeholders[0]==placeholders[1]==placeholders[2],triple
    rows.append('new CoopStatusMessage('+', '.join(json.dumps(x,ensure_ascii=False) for x in triple)+', new object[]{"Socket {port}: denied", "Name / IP"})')
program='''using System;
using HowToVibeCoder.Coop;
namespace HowToVibeCoder.Core {
 public static class LocalizationDB {
  public static int Language;
  public static string T(string ru,string en,string zh) => Language==0?ru:Language==1?en:zh;
 }
}
class Program {
 static void Check(bool v,string label) { if(!v)throw new Exception(label); }
 static void Main() {
  var status=new CoopStatusMessage("Steam не подключён.","Steam is offline.","Steam 未连接。");
  HowToVibeCoder.Core.LocalizationDB.Language=0;Check(status.Text=="Steam не подключён.","RU");
  HowToVibeCoder.Core.LocalizationDB.Language=1;Check(status.Text=="Steam is offline.","Existing status EN switch");
  HowToVibeCoder.Core.LocalizationDB.Language=2;Check(status.Text=="Steam 未连接。","Existing status ZH switch");
  Check(default(CoopStatusMessage).Text==string.Empty,"Empty LAN status preserves Steam fallback");
  var error=new CoopStatusMessage("Ошибка: {0}","Error: {0}","错误：{0}","Socket {port}: denied");
  for(int l=0;l<3;l++){HowToVibeCoder.Core.LocalizationDB.Language=l;Check(error.Text.EndsWith("Socket {port}: denied"),"Error detail modified");}
  var rows=new CoopStatusMessage[]{ ROWS };
  int checks=0;
  foreach(var row in rows) for(int l=0;l<3;l++) {
   HowToVibeCoder.Core.LocalizationDB.Language=l;string value=row.Text;
   Check(!string.IsNullOrWhiteSpace(value),"Empty status");
   Check(!value.Contains("{0}")&&!value.Contains("{1}"),"Unformatted status");checks++;
  }
  Console.WriteLine("PASS status variants="+checks+"; existing-message language switch RU/EN/ZH; exact diagnostic detail; default-empty fallback");
 }
}'''.replace('ROWS',',\n'.join(rows))
(OUT/'StatusChecks.cs').write_text(program,encoding='utf-8')
framework=EDITOR/'NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21'
test_rsp=['-nologo','-target:exe',f'-out:"{OUT/"StatusChecks.dll"}"',f'"{OUT/"StatusChecks.cs"}"',f'"{BASE/"CoopStatusMessage.cs"}"']
test_rsp.extend(f'-r:"{framework/n}"' for n in ('System.Private.CoreLib.dll','System.Runtime.dll','System.Console.dll'))
(OUT/'checks.rsp').write_text('\n'.join(test_rsp),encoding='utf-8')
run([DOTNET,CSC,'@'+str(OUT/'checks.rsp')])
(OUT/'StatusChecks.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.21'}}}),encoding='utf-8')
result=run([DOTNET,OUT/'StatusChecks.dll']).strip()
# Preserve logs and every non-status source token exactly by reversing the manifest.
for n in names[:2]:
    restored=(BASE/n).read_text(encoding='utf-8')
    for row in reversed(manifest['replacements']):
        if row['file']==n:
            assert restored.count(row['new'])==1
            restored=restored.replace(row['new'],row['old'],1)
    assert restored==(ROOT/'Assets/Scripts/Runtime/Coop'/n).read_text(encoding='utf-8-sig')
receipt={'status':'PASS','runtime_compile':'PASS','formatter_checks':result,
 'staged_sha256':{n:sha(BASE/n) for n in names},'owning_unchanged':True,
 'scope_verified':'Only manifest-listed status property/assignment changes; exact non-status text and diagnostics logs preserved',
 'limits':'DOTNET_PROCESSOR_COUNT=2, subprocess timeout120s, no Unity/network calls',
 'not_verified':['live room status pixels','real Steam/LAN connection','standalone after integration']}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(receipt,ensure_ascii=False,indent=2))
