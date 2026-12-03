from pathlib import Path
import json,hashlib
def validate_f2_parent(report_path):
 report_path=Path(report_path).resolve();r=json.loads(report_path.read_text(encoding="utf-8-sig"))
 if r.get("status")!="CHECKPOINT_SAVED" or not r.get("checkpointPath"):raise ValueError("Requires authored checkpoint report")
 cp=Path(r["checkpointPath"]);data=cp.read_bytes();digest=hashlib.sha256(data).hexdigest()
 if digest!=r["checkpointSha256"] or digest!="b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9":raise ValueError("Requires exact genuine093303 F2 parent")
 s=json.loads(data);f=s.get("Floor2") or {};boss=f.get("Boss") or {}
 if s.get("CurrentFloor")!=2 or not boss.get("Active") or boss.get("Defeated") or boss.get("Health")!=2980 or f.get("Verdict")!=0:raise ValueError("Parent is not active Max pre-verdict")
 return {"parent_report":str(report_path),"parent_checkpoint_sha256":digest,"floor":2,"boss_active":True,"player_hp":s["PlayerHp"],"position":s["PlayerPos"]}
