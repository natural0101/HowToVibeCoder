import json,hashlib,shutil,sys,psutil
from pathlib import Path
project=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
backup=Path(sys.argv[1]).resolve()
assert not any((p.info['name'] or '').lower()=='unity.exe' for p in psutil.process_iter(['name'])), 'Editor running'
files=json.loads((backup/'before-files.json').read_text(encoding='utf-8-sig'))
sha=lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
for rel,expected in files.items():
    target=(project/rel).resolve(); original=(backup/rel).resolve()
    assert target.is_relative_to(project) and original.is_relative_to(backup)
    assert expected is None or sha(original)==expected, rel
for rel,expected in files.items():
    target=(project/rel).resolve()
    if target.exists() and (expected is None or sha(target)!=expected):
        preserved=backup/'post_exit_preserved'/rel
        preserved.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(target,preserved)
    if expected is None:
        if target.exists(): target.unlink()
    else: shutil.copy2(backup/rel,target)
assert all((not (project/r).exists()) if h is None else sha(project/r)==h for r,h in files.items())
print('Closed Editor exact scoped restore PASS',len(files))
