"""Root-controlled installer. Dry-run by default; --apply required to write."""
from pathlib import Path
import json,hashlib,sys,datetime
S=Path(__file__).parent
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity').resolve()
rows=json.loads((S/'manifest.json').read_text(encoding='utf-8'))['assets']
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
pending=[]
for r in rows:
 src=S/r['stagedModel'];dst=(P/r['source']).resolve();mirror=(P/r['mirror']).resolve()
 assert dst.is_relative_to(P/'Assets/Models') and mirror.is_relative_to(P/'3D_Handoff_Floor1/04_out_glb_from_3d_chat')
 assert sha(src)==r['sha256'],'Staged model changed'
 assert sha(dst)==r['sourceSHA'],('Live source changed',str(dst))
 pending.append((src,dst,mirror))
print('PREFLIGHT_PASS',len(pending),'models')
if '--apply' not in sys.argv:raise SystemExit(0)
backup=S/'backup'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');backup.mkdir(parents=True)
for src,dst,mirror in pending:
 for target in [dst,mirror]:
  if target.exists():
   b=backup/target.relative_to(P);b.parent.mkdir(parents=True,exist_ok=True);b.write_bytes(target.read_bytes())
for src,dst,mirror in pending:
 data=src.read_bytes()
 for target in [dst,mirror]:
  target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data);assert target.read_bytes()==data
(backup/'applied.json').write_text(json.dumps(rows,indent=2),encoding='utf-8')
print('INSTALLED_READBACK_PASS',len(pending),backup)
