"""Root-owned integration helper. Default is dry-run; explicit --apply copies only five C# files."""
from pathlib import Path
import argparse, hashlib, json, shutil
from datetime import datetime, timezone

parser = argparse.ArgumentParser()
parser.add_argument('--apply', action='store_true')
args = parser.parse_args()
stage = Path(__file__).parent
manifest = json.loads((stage/'manifest.json').read_text(encoding='utf-8'))
project = Path(manifest['project']).resolve()
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.exists() else None
operations = []
for entry in manifest['entries']:
    source = (stage/entry['source']).resolve()
    target = (project/entry['target']).resolve()
    if not source.is_relative_to(stage.resolve()) or not target.is_relative_to(project):
        raise SystemExit('Manifest path escapes approved roots')
    if sha(source) != entry['source_sha256']:
        raise SystemExit('Staged source drift: '+entry['source'])
    actual = sha(target)
    if actual == entry['source_sha256']:
        continue
    if actual != entry['expected_target_sha256']:
        raise SystemExit('Live source drift: '+entry['target'])
    operations.append((source, target, entry['target']))
print('Validated', len(operations), 'pending source copies; no model, scene or meta changes.')
if args.apply:
    backup = stage/'integration_backups'/datetime.now(timezone.utc).strftime('%Y%m%d_%H%M%S_%f')
    for source, target, relative in operations:
        if target.exists():
            copy = backup/relative
            copy.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(target, copy)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, target)
        if sha(source) != sha(target):
            raise SystemExit('Copy readback mismatch: '+relative)
    print('Applied and read back', len(operations), 'source copies. Unity was not launched.')
