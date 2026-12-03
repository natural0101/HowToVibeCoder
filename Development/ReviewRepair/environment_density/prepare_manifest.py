from pathlib import Path
import hashlib,json
from datetime import datetime,timezone
stage=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None
entries=[];errors=[]
for source in sorted((stage/'Editor').glob('*.cs')):
    target='Assets/Scripts/Editor/'+source.name
    backup=stage/'backup'/source.name
    expected=sha(backup)
    if sha(project/target)!=expected:errors.append('Source drift: '+target)
    entries.append(dict(source='Editor/'+source.name,target=target,source_sha256=sha(source),expected_target_sha256=expected))
manifest=dict(project=str(project),created_utc=datetime.now(timezone.utc).isoformat(),status='BLOCKED_SOURCE_DRIFT' if errors else 'READY_FOR_ROOT_REVIEW',entries=entries,errors=errors)
(stage/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print(manifest['status'],len(entries),'targets',errors)
