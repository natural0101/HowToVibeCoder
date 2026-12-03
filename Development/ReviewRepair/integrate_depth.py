import json, hashlib, shutil
from pathlib import Path
repo=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
root=Path(__file__).parent
stage=root.parent/'staging/department_depth'
backup=root/'backups/department_depth'
changes=[]
for source in stage.glob('*.cs'):
    floor=source.stem[5]
    target=repo/f'Assets/Scripts/Runtime/Floor{floor}'/source.name
    base=stage/'base'/source.name
    assert target.read_text(encoding='utf-8-sig')==base.read_text(encoding='utf-8-sig'), f'Drift: {target}'
    changes.append((source,target))
changes += [(s,repo/'Assets/Scripts/Editor'/s.name) for s in (stage/'Editor').glob('*.cs')]
for source,target in changes:
    if target.exists():
        dest=backup/target.relative_to(repo); dest.parent.mkdir(parents=True,exist_ok=True)
        assert not dest.exists(), f'Already backed up: {dest}'
        shutil.copy2(target,dest)
for source,target in changes:
    target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target)
(root/'department-depth-integrated.json').write_text(json.dumps([
    {'target':str(t),'sha256':hashlib.sha256(t.read_bytes()).hexdigest()} for s,t in changes],indent=2),encoding='utf-8')
print('Integrated',len(changes),'depth files; base guards passed.')
