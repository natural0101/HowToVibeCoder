"""Read-only by default. Root may apply with Unity refresh quiescent, then rebuild registry."""
from pathlib import Path
import json,re,hashlib,datetime,shutil,sys,runpy
S=Path(__file__).parent
runpy.run_path(str(S/'archive_audit.py'))
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity').resolve()
rows=json.loads((S/'archive_manifest.json').read_text());assert all(r['canArchive'] for r in rows)
reg=P/'Assets/Resources/GameAssetRegistry.asset';old=reg.read_text(encoding='utf-8-sig');new=old
paths=[]
for r in rows:
 p=(P/r['source']).resolve();assert p.is_relative_to(P/'Assets/Models')
 assert hashlib.sha256(p.read_bytes()).hexdigest()==r['sha256']
 paths.extend([p,p.with_suffix(p.suffix+'.meta')])
 new=re.sub(r'^  - Key: [^\r\n]+\r?\n    Prefab: \{[^\r\n]*guid: '+r['guid']+r'[^\r\n]*\}\r?\n','',new,flags=re.M)
 assert r['guid'] not in new
print('ARCHIVE_PREFLIGHT_PASS',len(rows),'models',sum(r['bytes'] for r in rows),'bytes')
if '--apply' not in sys.argv:raise SystemExit(0)
dest=(P/'AssetArchive'/('Review_MOD10_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S'))).resolve()
assert dest.is_relative_to(P/'AssetArchive') and not dest.exists();dest.mkdir(parents=True)
shutil.copy2(reg,dest/'GameAssetRegistry.before.asset')
# Write registry first so no dangling references exist while files move.
reg.write_text(new,encoding='utf-8');assert reg.read_text()==new
for p in paths:
 q=(dest/p.relative_to(P)).resolve();assert q.is_relative_to(dest);q.parent.mkdir(parents=True,exist_ok=True)
 before=hashlib.sha256(p.read_bytes()).hexdigest();shutil.move(str(p),str(q));assert not p.exists() and hashlib.sha256(q.read_bytes()).hexdigest()==before
(dest/'manifest.json').write_text(json.dumps(rows,indent=2));print('ARCHIVED_READBACK_PASS',dest)
