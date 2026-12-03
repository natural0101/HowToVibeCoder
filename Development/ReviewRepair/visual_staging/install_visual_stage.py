"""Default is read-only dry-run. Root integrates only after finishing earlier waves."""
from pathlib import Path
import argparse,json,hashlib,datetime,shutil
S=Path(__file__).parent
a=argparse.ArgumentParser();a.add_argument('--apply',action='store_true');a.add_argument('--project',default=r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity');args=a.parse_args();P=Path(args.project).resolve()
manifest=json.loads((S/'manifest.json').read_text(encoding='utf-8'));rows=json.loads((S/manifest['replacements']).read_text(encoding='utf-8'))
def sha(data):return hashlib.sha256(data).hexdigest()
pending={};original={}
for r in rows:
 p=(P/r['file']).resolve();assert p.is_relative_to(P)
 if p not in pending:original[p]=p.read_bytes();pending[p]=p.read_text(encoding='utf-8-sig')
 text=pending[p];assert text.count(r['old'])==r['count'],('Patch preflight failed',r['file'],r['old'][:120],text.count(r['old']))
 pending[p]=text.replace(r['old'],r['new'])
payload={p:text.encode('utf-8') for p,text in pending.items()}
for f in manifest['files']:
 src=S/f['source'];data=src.read_bytes();assert sha(data)==f['sha256'],src
 p=(P/f['target']).resolve();assert p.is_relative_to(P)
 if p.exists():original[p]=p.read_bytes()
 payload[p]=data
if not args.apply:
 print(json.dumps(dict(dryRun=True,files=len(payload),sourcePatches=len(rows),allPreflightPassed=True)))
 raise SystemExit(0)
backup=S/'integration_backup'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S');backup.mkdir(parents=True)
for p,data in original.items():
 dest=backup/p.relative_to(P);dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(data)
log=[]
for p,data in payload.items():
 p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data);assert p.read_bytes()==data
 log.append(dict(target=str(p),sha256=sha(data),previouslyExisted=p in original))
(backup/'applied.json').write_text(json.dumps(log,indent=2),encoding='utf-8')
print(json.dumps(dict(applied=True,files=len(payload),backup=str(backup),readbackPassed=True)))
