from pathlib import Path
import json,hashlib
def validate_f2_parent(report_path):
 report_path=Path(report_path).resolve();r=json.loads(report_path.read_text(encoding="utf-8-sig"))
 if r.get("status")!="CHECKPOINT_SAVED" or not r.get("resumeStateMatched") or not r.get("checkpointPath"):raise ValueError("Requires native authored F2 checkpoint")
 cp=Path(r["checkpointPath"]);data=cp.read_bytes();digest=hashlib.sha256(data).hexdigest()
 if digest!=r["checkpointSha256"] or digest!="5294867d5433eb878e4353f1bafc39477ff5b81d65651f78261f27745b2d59a1":raise ValueError("Requires exact frozen genuine prelift parent")
 s=json.loads(data);f=s.get("Floor2") or {};boss=f.get("Boss") or {}
 if s.get("CurrentFloor")!=2 or not boss.get("Defeated") or boss.get("Active") or f.get("Verdict",0)==0 or f.get("Finished"):raise ValueError("Not an eligible native F2 prelift checkpoint")
 return {"parent_report":str(report_path),"parent_checkpoint_sha256":digest,"floor":2,"boss_defeated":True,"verdict":f["Verdict"],"position":s["PlayerPos"]}
