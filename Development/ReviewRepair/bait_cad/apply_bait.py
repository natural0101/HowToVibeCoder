from pathlib import Path
from datetime import datetime,timezone
import argparse,json
args=argparse.ArgumentParser();args.add_argument('--apply',action='store_true');args=args.parse_args()
stage=Path(__file__).parent
patches=json.loads((stage/'patches.json').read_text(encoding='utf-8'));files={};original={}
for patch in patches:
    target=Path(patch['target'])
    if target not in files:
        original[target]=target.read_bytes();files[target]=original[target].decode('utf-8-sig').replace('\r\n','\n')
    s=files[target]
    if patch['new'] in s and patch['old'] not in s:continue
    if s.count(patch['old'])!=1:raise SystemExit('Patch context changed; no files written: '+str(target)+' / '+patch['old'][:70])
    files[target]=s.replace(patch['old'],patch['new'])
print('Validated',len(patches),'patch contexts in',len(files),'source files.')
if args.apply:
    backup=stage/('backup_'+datetime.now(timezone.utc).strftime('%Y%m%d_%H%M%S_%f'));backup.mkdir()
    for path,s in files.items():
        (backup/(path.name+'.txt')).write_bytes(original[path]);path.write_text(s,encoding='utf-8',newline='\n')
        assert path.read_text(encoding='utf-8')==s
    print('Applied and read back. No Unity, scene or pipeline changes performed by this helper.')
else:print('DRY RUN ONLY. Root should apply after input playthrough ends.')
