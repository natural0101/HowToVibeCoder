from pathlib import Path
import json,re,hashlib
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
candidates=list((P/'Assets/Models/Floor1_AAA').glob('*_pre_hairv2.glb'))+[P/'Assets/Models/Characters/char_hr_veronika.glb']
documents=[]
for folder in ['Assets','BuildTools','ProjectSettings']:
 for p in (P/folder).rglob('*'):
  if p.is_file() and p.suffix in {'.cs','.json','.unity','.prefab','.asset','.mat','.controller','.py','.yaml','.txt'}:
   try:documents.append((p,p.read_text(encoding='utf-8-sig')))
   except UnicodeError:pass
rows=[]
for p in candidates:
 meta=p.with_suffix(p.suffix+'.meta');guid=re.search(r'^guid: (\w+)',meta.read_text(),re.M)[1]
 hits=[]
 for f,t in documents:
  # Match exact model keys or exact filename, not prefixes such as *_head.
  if guid in t or re.search(r'(?<![\w])'+re.escape(p.stem)+r'(?![\w])',t):hits.append(str(f.relative_to(P)))
 active=[x for x in hits if x not in ('Assets\\Resources\\GameAssetRegistry.asset','Assets\\Scripts\\Editor\\ModelReviewValidator.Matrix.cs')]
 # Matrix is the explicit REMOVE_UNUSED audit inventory, not a load/call site.
 if 'Assets\\Scripts\\Editor\\ModelReviewValidator.Matrix.cs' in hits:
  matrix=(P/'Assets/Scripts/Editor/ModelReviewValidator.Matrix.cs').read_text(encoding='utf-8-sig')
  lines=[line for line in matrix.splitlines() if p.name in line]
  assert lines and all('REMOVE_UNUSED' in line for line in lines),lines
 rows.append(dict(source=str(p.relative_to(P)),sha256=hashlib.sha256(p.read_bytes()).hexdigest(),bytes=p.stat().st_size,guid=guid,hits=hits,activeReferences=active,canArchive=not active))
(S/'archive_manifest.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
