from pathlib import Path
import hashlib,json
B=Path(__file__).parent;src=B/'postboss_station_f4_checkpoint_entry';D=B/'prelift_f2_093303';D.mkdir(exist_ok=False)
old=(src/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');new=old.replace('1df66fd2a9c7f6a95e3f2970865d3f0370a73618a6f1783de4443c6fd912aff8','b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9').replace('Postboss probe requires exact genuine120841 parent','F2 prelift preparation requires exact genuine093303 parent')
a=new.index('        if (!D4 || !D4.Boss || !D4.Boss.Active',new.index('    IEnumerator BoundedCampaign()'));z=new.index('    [Serializable] public sealed class PostBossSnapshot',a)
new=new[:a]+'''        if (!D2 || !D2.Boss || !D2.Boss.Active || D2.Boss.Defeated || !D2.ReadyForDirector || D2.Verdict != 0 || G.CurrentFloor != 2)
            throw new InvalidOperationException("Prelift parent must be genuine active Max before verdict");
        yield return SettleForNavigation("F2 prelift preparation after native resume");
        yield return Stage("F2 native Max defeat before lift",65,Fight(2));
        postBossObservation=true;
        yield return Use(S2("VerdictContain"));
        if (!D2.Boss.Defeated || D2.Boss.Active || D2.Verdict==0) throw new InvalidOperationException("Native F2 verdict did not unlock lift");
        yield return Navigate(S2("Exit"));
        if (CampaignLiftTransition.IsActive || G.CurrentFloor!=2) throw new InvalidOperationException("Prelift preparation started travel unexpectedly");
        yield return Checkpoint();
    }
'''+new[z:]
new=new.replace('    void Shot(string name)\n','    void Shot(string name, bool force = false)\n').replace('if (Now < lastShot + .3f) return;','if (!force && Now < lastShot + .3f) return;')
needle='File.WriteAllBytes(report.checkpointPath,bytes); Shot("native-pause-save");';assert new.count(needle)==1
new=new.replace(needle,'File.WriteAllBytes(report.checkpointPath,bytes); Shot("native-pause-save", true);\n        yield return null; // Allow native end-of-frame capture before publishing terminal status.')
(D/'BoundedCampaignInputDriver.cs').write_text(new,encoding='utf-8')
guard='''from pathlib import Path
import json,hashlib
def validate_f2_parent(report_path):
 report_path=Path(report_path).resolve();r=json.loads(report_path.read_text(encoding="utf-8-sig"))
 if r.get("status")!="CHECKPOINT_SAVED" or not r.get("checkpointPath"):raise ValueError("Requires authored checkpoint report")
 cp=Path(r["checkpointPath"]);data=cp.read_bytes();digest=hashlib.sha256(data).hexdigest()
 if digest!=r["checkpointSha256"] or digest!="b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9":raise ValueError("Requires exact genuine093303 F2 parent")
 s=json.loads(data);f=s.get("Floor2") or {};boss=f.get("Boss") or {}
 if s.get("CurrentFloor")!=2 or not boss.get("Active") or boss.get("Defeated") or boss.get("Health")!=2980 or f.get("Verdict")!=0:raise ValueError("Parent is not active Max pre-verdict")
 return {"parent_report":str(report_path),"parent_checkpoint_sha256":digest,"floor":2,"boss_active":True,"player_hp":s["PlayerHp"],"position":s["PlayerPos"]}
'''
(D/'parent_guard.py').write_text(guard,encoding='utf-8')
prep=(src/'prepare_segment.py').read_text(encoding='utf-8-sig').replace('validate_active_f4_parent','validate_f2_parent');(D/'prepare_segment.py').write_text(prep,encoding='utf-8')
helper=(B/'root_qa_helpers/run_postboss_f4_checkpoint_entry_ready_v5.py').read_text(encoding='utf-8-sig').replace('postboss_station_f4_checkpoint_entry/','prelift_f2_093303/').replace(hashlib.sha256((src/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),hashlib.sha256((D/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest())
(B/'root_qa_helpers/run_prelift_f2_093303_ready_v5.py').write_text(helper,encoding='utf-8')
(D/'README.md').write_text('''# Author native F2 prelift parent from093303

No genuine F2/F3 postboss-beforelift checkpoint was present in the campaign proof root. This bounded native sibling starts from exact093303 activeMax2980, retains actual Fight2 and ordinary nativeH, choosesVerdictContain, physically navigates toExit but never presses it, then nativePauseSave. No bypass or save editing. Time-bound automatic checkpoints remain possible before prerequisites finish; such saves must not be used by lift visual guard.

CommonBeginCheckpoint and16s paused-wall guard are inherited from accepted124825. For future captures only, nativePauseSave screenshot bypasses0.3s Now throttle and yields one native frame before terminal publication. No time override; pausedNow caused missing checkpointPNG in124825.60s segment/78s hard/180s Editor unchanged.

Root must read back actual bossdefeated/verdict/currentfloor and exact authoredSHA before freezing the lift visual sibling. CPU-only until native run and screenshot inspection. Nothing installed by worker.
''',encoding='utf-8')
print(json.dumps({'driver_sha256':hashlib.sha256((D/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),'helper_sha256':hashlib.sha256((B/'root_qa_helpers/run_prelift_f2_093303_ready_v5.py').read_bytes()).hexdigest()},indent=2))
