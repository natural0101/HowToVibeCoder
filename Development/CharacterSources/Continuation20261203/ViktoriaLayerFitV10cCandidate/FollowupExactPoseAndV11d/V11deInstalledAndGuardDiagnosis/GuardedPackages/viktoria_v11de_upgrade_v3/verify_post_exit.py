"""Read-only project verification after private QA Editor closes; receipt stays in backup."""
from pathlib import Path
import argparse,hashlib,json,subprocess,re
p=argparse.ArgumentParser();p.add_argument('backup');a=p.parse_args()
backup=Path(a.backup).resolve();project=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
expected=json.loads((backup/'before-files.json').read_text(encoding='utf-8-sig'))
cmd="@(Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | Select-Object ProcessId,CommandLine) | ConvertTo-Json -Compress"
proc=subprocess.run(['powershell','-NoProfile','-NonInteractive','-Command',cmd],capture_output=True,text=True,timeout=20,check=True)
processes=json.loads(proc.stdout or '[]');processes=processes if isinstance(processes,list) else [processes]
key=str(project).replace('\\','/').lower()
running=[row['ProcessId'] for row in processes if not row.get('CommandLine') or key in row['CommandLine'].replace('\\','/').lower()]
if running:raise SystemExit('Target Editor still running or command line unavailable; post-exit gate refused: '+','.join(map(str,running)))
rows=[]
for relative,sha in expected.items():
    target=(project/relative).resolve()
    if not target.is_relative_to(project):raise RuntimeError('Manifest path leaves project')
    actual=hashlib.sha256(target.read_bytes()).hexdigest() if target.is_file() else None
    rows.append({'path':relative,'expected':sha,'actual':actual,'match':sha==actual})
passed=all(row['match'] for row in rows)
report={'status':'ROLLBACK_POST_EXIT_VERIFIED' if passed else 'ROLLBACK_POST_EXIT_MISMATCH','projectEditorAbsent':True,'checked':len(rows),'rows':rows}
(backup/'post-exit-verification.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps({'status':report['status'],'checked':len(rows),'mismatches':[row['path'] for row in rows if not row['match']]},indent=2))
raise SystemExit(0 if passed else 1)
