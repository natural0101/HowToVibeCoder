from pathlib import Path
import hashlib,difflib,json
B=Path(__file__).parent
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
p=R/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs';old=p.read_text(encoding='utf-8-sig')
needle='label.transform.localPosition = new Vector3(0, 2.82f, -4.39f);'
assert old.count(needle)==1
new=old.replace(needle,'label.transform.localPosition = new Vector3(0, 2.82f, -4.32f);')
(B/'CampaignLiftTransition.cs').write_text(new,encoding='utf-8')
(B/'indicator_depth.diff').write_text(''.join(difflib.unified_diff(old.splitlines(True),new.splitlines(True),fromfile='Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs',tofile='Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs')),encoding='utf-8')
(B/'candidate_receipt.json').write_text(json.dumps({'status':'STAGED_NOT_INSTALLED','owning_source_sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'candidate_sha256':hashlib.sha256((B/'CampaignLiftTransition.cs').read_bytes()).hexdigest(),'only_change':'CabinFloorIndicator localZ -4.39 to -4.32','preserved':['all scene files','cabin anchors','doors','colliders','text font/size/alignment','camera'],'static_geometry':'9 sample rays clear; actual TMP bounds and fresh pixels require root acceptance','live_acceptance':False},indent=2),encoding='utf-8')
print('Staged one-float change; Assets untouched')
