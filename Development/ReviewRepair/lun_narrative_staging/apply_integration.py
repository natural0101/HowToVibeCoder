from pathlib import Path
import json, sys, hashlib

project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
stage=Path(__file__).parent
patches=json.loads((stage/'integration_patches.json').read_text(encoding='utf-8'))
outputs={}
for rel in dict.fromkeys(p['file'] for p in patches):
    target=project/rel
    original=target.read_text(encoding='utf-8-sig')
    updated=original
    for patch in (p for p in patches if p['file']==rel):
        if updated.count(patch['find'])!=1:
            raise RuntimeError(f'Context drift: {rel}: {patch["find"][:100]}')
        updated=updated.replace(patch['find'],patch['replace'])
    outputs[target]=updated
new_files={
    'LunNarrative.cs':'Assets/Scripts/Runtime/Narrative/LunNarrative.cs',
    'LunReserveTerminal.cs':'Assets/Scripts/Runtime/Narrative/LunReserveTerminal.cs',
    'LunEmergencyExitPresentation.cs':'Assets/Scripts/Runtime/Narrative/LunEmergencyExitPresentation.cs',
    'LunSceneBuilder.cs':'Assets/Scripts/Editor/LunSceneBuilder.cs',
}
for source,rel in new_files.items():
    target=project/rel
    if target.exists(): raise RuntimeError(f'New destination already exists; inspect before integration: {rel}')
    outputs[target]=(stage/source).read_text(encoding='utf-8-sig')
print(f'Validated {len(patches)} contexts + {len(new_files)} new sources. All files checked before any project write.')
if '--apply' not in sys.argv:
    print('DRY RUN PASS; no project writes')
else:
    backup=stage/'preapply_backup'
    if backup.exists(): raise RuntimeError('Backup already exists; refuse ambiguous second application')
    backup.mkdir()
    receipts=[]
    for target,updated in outputs.items():
        rel=target.relative_to(project)
        if target.exists():
            saved=backup/rel;saved.parent.mkdir(parents=True,exist_ok=True);saved.write_bytes(target.read_bytes())
        target.parent.mkdir(parents=True,exist_ok=True)
        target.write_text(updated,encoding='utf-8')
        receipts.append({'path':str(rel),'sha256':hashlib.sha256(target.read_bytes()).hexdigest()})
    (stage/'applied_receipt.json').write_text(json.dumps(receipts,indent=2),encoding='utf-8')
    print('APPLIED. Root must rebuild F2-F4 and verify terminal, portrait, both verdicts, real passage, skip, load and fallback.')
