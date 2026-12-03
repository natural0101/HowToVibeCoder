"""Root-owned integration helper. Default is read-only; pass --apply explicitly."""
from pathlib import Path
import json,hashlib,sys,shutil
base=Path(__file__).parent
manifest=json.loads((base/'manifest.json').read_text(encoding='utf-8'))
root=Path(manifest['project']).resolve()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None
errors=[];pending=[]
if manifest['status']!='READY_FOR_ROOT_REVIEW':errors.extend(manifest['errors'])
for entry in manifest['entries']:
    source=(base/entry['source']).resolve();target=(root/entry['target']).resolve()
    if not target.is_relative_to(root) or not source.is_relative_to(base.resolve()):raise RuntimeError('Path leaves staging/project')
    if sha(source)!=entry['source_sha256']:errors.append('Candidate hash changed: '+entry['source'])
    actual=sha(target)
    if actual==entry['source_sha256']:continue
    if actual!=entry['expected_target_sha256']:errors.append('Live target differs from captured base: '+entry['target'])
    pending.append((source,target))
if errors:
    print('\n'.join(errors));raise SystemExit(1)
print('Hash guards PASS;',len(pending),'pending files')
if '--apply' in sys.argv:
    for source,target in pending:
        target.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(source,target)
    print('Applied files; Unity import/registry rebuild/runtime verification remain root-owned.')
else:print('Read-only. Pass --apply only from the coordinating root integration step.')
