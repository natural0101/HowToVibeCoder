import hashlib, json, shutil, subprocess
from datetime import datetime, timezone
from pathlib import Path

repo = Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
root = Path(r'D:\Codex\2026-11-30\x20')
work = root/'work/review_repair'
out = root/'outputs/review_repair'
out.mkdir(parents=True, exist_ok=True)
backup = work/'backups/root'
paths = [
 'Assets/Scripts/Runtime/Player/PlayerFPSController.cs',
 'Assets/Scripts/Runtime/Player/WeaponSystem.cs',
 'Assets/Scripts/Runtime/UI/GameUIManager.cs',
 'Assets/Scripts/Runtime/UI/ShellTheme.cs',
 'Assets/Scripts/Runtime/Audio/StudioAudioSystem.cs',
 'Assets/Scripts/Runtime/Core/LocalizationDB.cs',
 'Assets/StreamingAssets/Config/Localization_RU_EN.json',
 'Assets/StreamingAssets/Config/Localization_ZH.json',
 'Assets/StreamingAssets/Config/Floor1_GameplayData.json',
 'ProjectSettings/TagManager.asset',
]
manifest = []
for rel in paths:
 src, dst = repo/rel, backup/rel
 if not src.is_file(): raise FileNotFoundError(src)
 if not dst.exists():
  dst.parent.mkdir(parents=True, exist_ok=True)
  shutil.copy2(src,dst)
 manifest.append({'path':rel,'backup':str(dst),'sha256':hashlib.sha256(dst.read_bytes()).hexdigest()})
(work/'root-backup-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
review = json.loads((root/'outputs/independent_review/review_20261201_0215/findings.json').read_text(encoding='utf-8-sig'))
items = review.get('findings',review) if isinstance(review,dict) else review
tracker = out/'tracking.json'
if not tracker.exists():
 tracker.write_text(json.dumps({'started_utc':datetime.now(timezone.utc).isoformat(),'source':'review_20261201_0215', 'findings':[{'id':i['id'],'priority':i['priority'],'status':'pending','evidence':[],'notes':[]} for i in items]},ensure_ascii=False,indent=2),encoding='utf-8')
(work/'git-status-before.txt').write_text(subprocess.check_output(['git','-C',str(repo),'status','--short'],text=True,encoding='utf-8'),encoding='utf-8')
print(json.dumps({'backup_files':len(manifest),'findings':len(items),'tracker':str(tracker)}))
