"""Root-controlled installer. Defaults to preflight only; --apply writes after all checks."""
from pathlib import Path
import json,hashlib,sys,datetime
S=Path(__file__).parent;P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity').resolve()
rows=json.loads((S/'manifest.json').read_text())['assets']
if '--weapons-only' in sys.argv:rows=[r for r in rows if r['name']!='Hero90s_Unity']
if '--hero-only' in sys.argv:
 assert '--weapons-only' not in sys.argv,'Choose one model filter'
 rows=[r for r in rows if r['name']=='Hero90s_Unity']
pending=[]
for r in rows:
 src=S/r['stagedModel'];dst=(P/r['source']).resolve();assert dst.is_relative_to(P/'Assets/Models')
 assert hashlib.sha256(src.read_bytes()).hexdigest()==r['sha256']
 assert hashlib.sha256(dst.read_bytes()).hexdigest()==r['sourceSHA'],('Live source changed',dst)
 pending.append((src,dst))
print('PREFLIGHT_PASS',len(pending),'models')
if '--apply' not in sys.argv:raise SystemExit(0)
backup=S/'backup'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S');backup.mkdir(parents=True)
for src,dst in pending:
 b=backup/dst.relative_to(P);b.parent.mkdir(parents=True,exist_ok=True);b.write_bytes(dst.read_bytes())
for src,dst in pending:
 data=src.read_bytes();dst.write_bytes(data);assert dst.read_bytes()==data
 # Preserve an authoritative handoff copy without adding duplicate runtime registry keys.
 mirror=P/'3D_Handoff_Floor1/04_out_glb_from_3d_chat'/dst.parent.name/dst.name
 mirror.parent.mkdir(parents=True,exist_ok=True)
 if mirror.exists():
  b=backup/mirror.relative_to(P);b.parent.mkdir(parents=True,exist_ok=True);b.write_bytes(mirror.read_bytes())
 mirror.write_bytes(data);assert mirror.read_bytes()==data
(backup/'applied.json').write_text(json.dumps(rows,indent=2));print('INSTALLED_READBACK_PASS',len(pending),backup)
