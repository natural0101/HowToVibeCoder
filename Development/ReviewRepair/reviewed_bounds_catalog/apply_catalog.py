from pathlib import Path
from datetime import datetime
import argparse,json
p=argparse.ArgumentParser();p.add_argument('--apply',action='store_true');a=p.parse_args();st=Path(__file__).parent
files={};backups={}
for patch in json.loads((st/'patches.json').read_text(encoding='utf-8')):
 path=Path(patch['target'])
 if path not in files:backups[path]=path.read_bytes();files[path]=backups[path].decode('utf-8-sig').replace('\r\n','\n')
 text=files[path]
 if patch['new'] in text and patch['old'] not in text:continue
 assert text.count(patch['old'])==1,'Changed context; no writes: '+str(path)
 files[path]=text.replace(patch['old'],patch['new'])
for item in json.loads((st/'new-files.json').read_text(encoding='utf-8')):
 path=Path(item['target']);text=Path(item['source']).read_text(encoding='utf-8')
 assert not path.exists() or path.read_text(encoding='utf-8-sig')==text,'New source exists with other content: '+str(path)
 backups[path]=path.read_bytes() if path.exists() else None;files[path]=text
print('READY',len(files),'source files; every context/new target verified')
if a.apply:
 backup=st/('backup_'+datetime.now().strftime('%Y%m%d_%H%M%S'));backup.mkdir()
 for path,text in files.items():
  if backups[path] is not None:(backup/(path.name+'.txt')).write_bytes(backups[path])
  path.write_text(text,encoding='utf-8',newline='\n');assert path.read_text(encoding='utf-8')==text
 print('Applied/read back; no Unity execution or model/scene writes performed')
