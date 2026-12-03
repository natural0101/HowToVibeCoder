"""Root-controlled frozen-v3 installer. Never invokes Unity or saves scenes."""
from pathlib import Path
import json,hashlib,sys,datetime
S=Path(__file__).parent;F=S/'frozen_v3';P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity').resolve()
m=json.loads((F/'manifest.json').read_text());sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
pending=[]
for row in m['assets']:
 src=F/row['staged'];dst=(P/row['live']).resolve();assert dst.is_relative_to(P/'Assets')
 assert sha(src)==row['sha256'],'Frozen source changed'
 assert (sha(dst) if dst.exists() else None)==row['liveSHA'],('Live source changed',str(dst))
 pending.append((src,dst))
mirror=P/m['mirror'];pending.append((F/'Hero_Modular.glb',mirror))
print('V3_PREFLIGHT_PASS model + handoff + explicit wardrobe rebind helper')
if '--apply' not in sys.argv:raise SystemExit(0)
backup=S/'backup_v3'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');backup.mkdir(parents=True)
for src,dst in pending:
 if dst.exists():
  b=backup/dst.relative_to(P);b.parent.mkdir(parents=True,exist_ok=True);sh=b.write_bytes(dst.read_bytes())
for rel in ['Assets/Scenes/Floor1_Entropic.unity','Assets/Resources/GameAssetRegistry.asset']:
 target=P/rel
 if target.exists():
  b=backup/rel;b.parent.mkdir(parents=True,exist_ok=True);b.write_bytes(target.read_bytes())
for src,dst in pending:
 dst.parent.mkdir(parents=True,exist_ok=True);data=src.read_bytes();dst.write_bytes(data);assert dst.read_bytes()==data
(backup/'receipt.json').write_text(json.dumps(m,indent=2))
print('V3_INSTALLED_READBACK_PASS',backup)
print('ROOT NEXT: import/rebuild registry; HeroModularPreviewRebinder.RebindLoadedWardrobe(); inspect before saving scene.')
