import argparse, hashlib, json, shutil
from datetime import datetime, timezone
from pathlib import Path
parser=argparse.ArgumentParser();parser.add_argument('manifest');args=parser.parse_args()
manifest=Path(args.manifest).resolve();data=json.loads(manifest.read_text(encoding='utf-8-sig'))
root=Path(__file__).parent
repo=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
assets=data.get('assets',[data]);plans=[]
for asset in assets:
    source=Path(asset['source']).resolve();target=(repo/asset['unity_relative_path']).resolve()
    assert target.is_relative_to(repo/'Assets/Models') and source.is_relative_to(root/'models/handoff')
    assert hashlib.sha256(source.read_bytes()).hexdigest()==asset['sha256']
    plans.append((source,target,asset))
backup=root/'backups/model_batches'/data['package'];backup.mkdir(parents=True,exist_ok=True)
records=[]
for source,target,asset in plans:
    for existing in [target,Path(str(target)+'.meta')]:
        if existing.exists():
            old=backup/existing.relative_to(repo);old.parent.mkdir(parents=True,exist_ok=True)
            if not old.exists():shutil.copy2(existing,old)
    target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target)
    assert hashlib.sha256(target.read_bytes()).hexdigest()==asset['sha256']
    records.append({'source':str(source),'target':str(target),'sha256':asset['sha256'],'status':'imported_pending_unity_qa'})
(backup/'applied.json').write_text(json.dumps({'utc':datetime.now(timezone.utc).isoformat(),'source_manifest':str(manifest),'records':records},indent=2),encoding='utf-8')
print('Imported',len(records),'GLBs with source hashes and rollback copies; canonical promotion waits for live QA.')
