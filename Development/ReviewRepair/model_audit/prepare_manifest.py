from pathlib import Path
import hashlib, json
from datetime import datetime, timezone

stage = Path(__file__).parent
project = Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
mapping = {
    'AaaGlbMeshFixer.cs': 'Assets/Scripts/Runtime/Core/AaaGlbMeshFixer.cs',
    'Editor/Floor1AAAUpgradeIngestor.cs': 'Assets/Scripts/Editor/Floor1AAAUpgradeIngestor.cs',
    'Editor/ModelReviewValidator.cs': 'Assets/Scripts/Editor/ModelReviewValidator.cs',
    'Editor/ModelReviewValidator.Matrix.cs': 'Assets/Scripts/Editor/ModelReviewValidator.Matrix.cs',
    'Editor/ModelReviewImportSettings.cs': 'Assets/Scripts/Editor/ModelReviewImportSettings.cs',
}
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.exists() else None
entries, errors = [], []
for source, target in mapping.items():
    original = stage / 'backup' / Path(source).name
    expected = sha(original) if original.exists() else None
    actual = sha(project / target)
    if expected != actual:
        errors.append(f'Live target changed or unexpectedly exists: {target}')
    entries.append(dict(source=source, target=target, source_sha256=sha(stage/source), expected_target_sha256=expected))
manifest = dict(created_utc=datetime.now(timezone.utc).isoformat(), project=str(project), status='BLOCKED_SOURCE_DRIFT' if errors else 'READY_FOR_ROOT_REVIEW', entries=entries, errors=errors)
(stage/'manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
print(manifest['status'], 'targets=', len(entries), 'errors=', errors)
