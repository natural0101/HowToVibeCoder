"""Freeze only after root authors a genuine eligible F2 prelift checkpoint; never install it."""
from pathlib import Path
import argparse,json,hashlib,shutil
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def validate(report_path):
 r=json.loads(report_path.read_text(encoding='utf-8-sig'))
 if r.get('status')!='CHECKPOINT_SAVED' or not r.get('resumeStateMatched') or not r.get('checkpointPath'):raise ValueError('Requires successful native checkpoint report')
 cp=Path(r['checkpointPath']);data=cp.read_bytes();digest=sha(cp)
 if digest!=r['checkpointSha256']:raise ValueError('Authored parent hash mismatch')
 s=json.loads(data);f=s.get('Floor2') or {};boss=f.get('Boss') or {}
 if s.get('CurrentFloor')!=2 or not boss.get('Defeated') or boss.get('Active') or f.get('Verdict',0)==0 or f.get('Finished'):raise ValueError('No eligible defeated/verdict F2 prelift parent; do not generate or edit one')
 if s.get('PlayerHp',0)<=0:raise ValueError('Parent player is not surviving')
 return r,s,digest
p=argparse.ArgumentParser();p.add_argument('--parent-report',required=True,type=Path);a=p.parse_args();report_path=a.parent_report.resolve();r,s,digest=validate(report_path)
guards=json.loads((B/'source_guards.json').read_text(encoding='utf-8'))
for path,h in guards['source_sha256'].items():
 if sha(R/path)!=h:raise ValueError('Owning capture source changed: '+path)
run=report_path.parent.name.removeprefix('20261203_');D=B.parent/('lift_visual_f2_'+run)
if D.exists():raise ValueError('Frozen sibling exists; never overwrite it')
D.mkdir()
template=(B/'NativeLiftTemplate.cs').read_text(encoding='utf-8-sig');assert template.count('EXACT_GENUINE_F2_PRELIFT_SHA')==1
(D/'BoundedCampaignInputDriver.cs').write_text(template.replace('EXACT_GENUINE_F2_PRELIFT_SHA',digest),encoding='utf-8')
shutil.copy2(B/'read_indicator.cs',D/'read_indicator.cs')
child_guards={**guards,'parent':{'report':str(report_path),'checkpoint_sha256':digest},'launch_manifest_issued':False}
(D/'source_guards.json').write_text(json.dumps(child_guards,indent=2)+'\n',encoding='utf-8')
guard='''from pathlib import Path
import json,hashlib
def validate_f2_parent(report_path):
 report_path=Path(report_path).resolve();r=json.loads(report_path.read_text(encoding="utf-8-sig"))
 if r.get("status")!="CHECKPOINT_SAVED" or not r.get("resumeStateMatched") or not r.get("checkpointPath"):raise ValueError("Requires native authored F2 checkpoint")
 cp=Path(r["checkpointPath"]);data=cp.read_bytes();digest=hashlib.sha256(data).hexdigest()
 if digest!=r["checkpointSha256"] or digest!="PARENT_SHA":raise ValueError("Requires exact frozen genuine prelift parent")
 s=json.loads(data);f=s.get("Floor2") or {};boss=f.get("Boss") or {}
 if s.get("CurrentFloor")!=2 or not boss.get("Defeated") or boss.get("Active") or f.get("Verdict",0)==0 or f.get("Finished"):raise ValueError("Not an eligible native F2 prelift checkpoint")
 return {"parent_report":str(report_path),"parent_checkpoint_sha256":digest,"floor":2,"boss_defeated":True,"verdict":f["Verdict"],"position":s["PlayerPos"]}
'''.replace('PARENT_SHA',digest)
(D/'parent_guard.py').write_text(guard,encoding='utf-8')
prep=(B.parent/'prelift_f2_093303/prepare_segment.py').read_text(encoding='utf-8-sig')
needle='validated_parent=validate_f2_parent(a.previous_report)'
audit='''root=Path("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity")
guards=json.loads((Path(__file__).parent/"source_guards.json").read_text(encoding="utf-8"))
for relative,digest in guards["source_sha256"].items():
 if hashlib.sha256((root/relative).read_bytes()).hexdigest()!=digest:raise ValueError("Frozen lift/capture source changed: "+relative)
'''
assert prep.count(needle)==1;prep=prep.replace(needle,audit+needle);(D/'prepare_segment.py').write_text(prep,encoding='utf-8')
base=B.parent/'prelift_f2_093303/BoundedCampaignInputDriver.cs';helper=(B.parent/'root_qa_helpers/run_prelift_f2_093303_ready_v5.py').read_text(encoding='utf-8-sig').replace('prelift_f2_093303/',D.name+'/').replace(sha(base),sha(D/'BoundedCampaignInputDriver.cs'))
needle="    if sha(driver)!=";at=helper.index(needle)
guardcode='''    root=Path("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity")
    guards=json.loads((driver.parent/"source_guards.json").read_text(encoding="utf-8"))
    for relative,digest in guards["source_sha256"].items():
        if sha(root/relative)!=digest:raise RuntimeError("Frozen lift/capture source changed: "+relative)
'''
helper=helper[:at]+guardcode+helper[at:];helper=helper.replace("{'CHECKPOINT_SAVED','CAMPAIGN_FINAL_REACHED'}","{'PASS','CHECKPOINT_SAVED','CAMPAIGN_FINAL_REACHED'}")
helper_path=B.parent/'root_qa_helpers'/('run_lift_visual_f2_'+run+'_ready_v5.py');helper_path.write_text(helper,encoding='utf-8')
receipt={'status':'FROZEN_ELIGIBLE_PARENT_NOT_PREPARED','parent_report':str(report_path),'parent_checkpoint_sha256':digest,'source_guards':guards['source_sha256'],'driver_sha256':sha(D/'BoundedCampaignInputDriver.cs'),'helper_sha256':sha(helper_path),'helper':str(helper_path),'checkpoint_installed':False,'live_acceptance':False}
(D/'freeze_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8')
(D/'README.md').write_text('''# Frozen native F2→F3 lift indicator review

Exact authored prelift parent is bound in runtime and preparation. Source SHA guards apply before prepare and root phase. Native Continue→ordinary Exit interaction→native ride; no combat, verdict, position, time or progress fixtures. Installed Pipeline renders actual LiftPassengerCamera at1920×1080 and1280×720 during Closing/departure, Moving and Opening/arrival. Six PNG files plus exact read_indicator snapshots. Camera capture source is explicit; screen resolution is separately reported and is not misrepresented as two GameView layouts. Native final floor screenshot is additional context.

Camera capture API saves/restores targetTexture; observer checks camera transform and target restoration. Capture consumes native frames and never holds time. TMP geometry must already exist and match actual phase text; indicatorz must equal−4.32. Root must view all six images and inspect glyph clearance, arrow/digits, materials and framing. No standalone/overallENV01 closure from this Editor-only capture.60segment/78driver/180Editor unchanged. A missing phase or capture fails rather than staging a fixture.
''',encoding='utf-8')
print(json.dumps(receipt,indent=2))
