from pathlib import Path
import json,hashlib,shutil,datetime,re
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
stage=Path(r'D:/Codex/2026-11-30/x20')
records=[]
def copy(src,dest,status):
 src=Path(src);target=(root/dest).resolve()
 assert target.is_relative_to(root/'Development'),target
 assert src.is_file(),src
 assert src.stat().st_size<100*1024*1024,(src,'Git blob exceeds limit')
 payload=src.read_bytes()
 if src.suffix.lower() in {'.py','.js','.ps1','.md','.json','.cs'}:
  txt=payload.decode('utf-8-sig',errors='replace')
  assert not re.search(r'(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}|sk-proj-[A-Za-z0-9_-]{30,}|-----BEGIN (?:OPENSSH |RSA )?PRIVATE KEY-----)',txt),f'credential marker in {src}'
 target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(payload)
 sha=hashlib.sha256(payload).hexdigest();assert hashlib.sha256(target.read_bytes()).hexdigest()==sha
 records.append(dict(source=str(src),destination=target.relative_to(root).as_posix(),sha256=sha,bytes=len(payload),status=status))
manifest=stage/'work/review_repair/hero_modular/acceptance_20261203/SYNC_MANIFEST.json'
data=json.loads(manifest.read_text())
for row in data['files']:
 assert hashlib.sha256(Path(row['source']).read_bytes()).hexdigest()==row['sha256']
 copy(row['source'],row['destination'],row['status'])
copy(manifest,'Development/CharacterSources/Continuation20261203/SYNC_MANIFEST.json','source_manifest')
base=stage/'work/review_repair'
for folder in ['continuation_campaign','menu_unification']:
 for p in (base/folder).rglob('*'):
  if p.is_file() and 'before' not in p.parts and p.suffix in {'.py','.cs','.json','.md'}:
   copy(p,'Development/Continuation/Work/'+folder+'/'+p.relative_to(base/folder).as_posix(),'external_qa_not_player_code')
for name in ['cli.py','env03_security/audit_f2_window_joints.py','env03_security/f2_window_joints.json','env03_security/continuation_frame_overlap.json']:
 copy(base/name,'Development/Continuation/Work/'+name,'qa_source_or_partial_diagnosis')
cloud=stage/'work/colab'
for p in cloud.glob('*.py'):
 if p.stat().st_mtime>=datetime.datetime(2026,12,3,6,0).timestamp():
  copy(p,'Development/OfficePropsSources/Continuation20261203/scripts/'+p.name,'cloud_source_no_autostart')
for p in (cloud/'office_props_20261203').glob('*.py'):
 if p.stat().st_mtime>=datetime.datetime(2026,12,3,6,0).timestamp():
  copy(p,'Development/OfficePropsSources/Continuation20261203/scripts/office_props_20261203/'+p.name,'cloud_source_no_autostart')
for p in (cloud/'office_props_20261203/clean_atlas_v9').iterdir():
 if p.suffix in {'.glb','.json','.md'}:
  copy(p,'Development/OfficePropsSources/Continuation20261203/clean_atlas_v9/'+p.name,'candidate_not_installed_Unity_review_pending')
proof=Path(r'C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_062203/campaign-input-report.json')
copy(proof,'Development/Continuation/Evidence/first_native_segment.json','F1_partial_native_save_not_full_campaign')
auditor=base/'continuation_campaign/sync_manifest.json'
for row in json.loads(auditor.read_text())['files']:
 assert hashlib.sha256(Path(row['source']).read_bytes()).hexdigest()==row['sha256']
 copy(row['source'],row['destination'].replace('/QA/','/Work/'),'qa_source_or_partial_diagnosis')
copy(Path(__file__),'Development/Continuation/Work/sync_continuation.py','synchronization_source')
records=list({r['destination']:r for r in records}.values())
out=root/'Development/Continuation/SYNC_20261203.json'
out.write_text(json.dumps(dict(createdUtc=datetime.datetime.now(datetime.timezone.utc).isoformat(),files=records,totalBytes=sum(r['bytes'] for r in records)),indent=2),encoding='utf-8')
print(json.dumps(dict(files=len(records),bytes=sum(r['bytes'] for r in records),manifest=str(out))))
