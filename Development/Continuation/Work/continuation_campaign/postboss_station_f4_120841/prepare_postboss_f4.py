from pathlib import Path
import hashlib,shutil,json
B=Path(__file__).parent;src=B/'f4_objective_resume';D=B/'postboss_station_f4_120841';D.mkdir(exist_ok=False)
old=(src/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');new=old
new=new.replace('        public List<GroundingRecord> grounding = new();','        public List<GroundingRecord> grounding = new();\n        public PostBossRefillRecord postBossRefill = new();')
new=new.replace('    bool suspended, injectedFire, checkpointing;','    bool suspended, injectedFire, checkpointing;\n    bool postBossObservation;')
new=new.replace('if (P.Health < (economyDefense ? 79 : 68)', 'if (!postBossObservation && P.Health < (economyDefense ? 79 : 68)')
start=new.index('    IEnumerator BoundedCampaign()');end=new.index('    IEnumerator ResumeFinishFloor1()')
resume=new[start:new.index('        while(G.CurrentFloor<=4)',start)]
resume=resume.replace('    {\n        if(report.resumed)','    {\n        if (parentHash != "1df66fd2a9c7f6a95e3f2970865d3f0370a73618a6f1783de4443c6fd912aff8") throw new InvalidOperationException("Postboss probe requires exact genuine120841 parent");\n        if(report.resumed)',1)
resume=resume.replace('else yield return Stage("F1 start and basement stairs",90,StartFloor1());','else throw new InvalidOperationException("Postboss probe requires native Continue");')
flow='''        if (!D4 || !D4.Boss || !D4.Boss.Active || D4.Boss.Defeated || !D4.ReadyForBoss || D4.Finished || D4.Verdict != 0)
            throw new InvalidOperationException("Postboss probe requires untouched active Warden pre-verdict");
        yield return SettleForNavigation("postboss probe native resume");
        if (D4.Boss.RemainingDroneHealth > 0 && P.transform.position.y < 2) yield return SecurityStairs(true);
        yield return Stage("F4 native Warden defeat before refill",65,Fight(4,420));
        postBossObservation = true; // Keep earned damage/charge deficit after combat; no automatic H during station observation.
        yield return Stage("F4 native postboss station refill",25,ProbePostBossRefill());
        yield return Checkpoint(); // Authored Pause/Save only, useful pre-exit checkpoint. No direct SaveNow/field writes.
    }
    [Serializable] public sealed class PostBossSnapshot
    {
        public string phase, screen, interactable;
        public int frame, charges, maxCharges, verdict, storyMask;
        public float health, maxHealth, bossHealth;
        public bool bossActive, bossDefeated, finished;
        public Vector3 position;
    }
    [Serializable] public sealed class PostBossRefillRecord
    {
        public string status = "NOT_RUN";
        public List<PostBossSnapshot> samples = new();
        public bool healthWasMissing, chargeWasMissing, healthRestored, chargesRestored;
        public int stationPresses;
    }
    PostBossSnapshot PostBossState(string phase)
    {
        var s = new PostBossSnapshot { phase=phase, screen=G.CurrentScreen.ToString(), frame=Time.frameCount, charges=G.CoffeeCharges, maxCharges=G.MaxCoffeeCharges,
            health=P.Health, maxHealth=P.MaxHealth, verdict=D4.Verdict, storyMask=G.StoryBeatsMask, bossHealth=D4.Boss.Health, bossActive=D4.Boss.Active,
            bossDefeated=D4.Boss.Defeated, finished=D4.Finished, position=P.transform.position, interactable=P.CurrentInteractable==null?"none":P.CurrentInteractable.ToString() };
        report.postBossRefill.samples.Add(s); Save(); return s;
    }
    IEnumerator ProbePostBossRefill()
    {
        var result=report.postBossRefill; result.status="RUNNING";
        movement=Vector3.zero;fire=combat=hasLook=false;manualKeys.Clear();
        var defeated=PostBossState("after-native-boss-defeat");
        if (defeated.bossActive || !defeated.bossDefeated || defeated.finished || defeated.verdict!=0 || (defeated.storyMask & 2048)!=0 || G.CurrentScreen!=GameScreen.Playing)
            throw new InvalidOperationException("Postboss refill must precede verdict and exit");
        if (P.transform.position.y>2f) yield return SecurityStairs(false);
        var station=S4("Coffee");yield return Navigate(station);
        float aimDeadline=Now+4f;
        while (!ReferenceEquals(P.CurrentInteractable,station))
        {
            if (Now>aimDeadline) throw new TimeoutException("Actual postboss station E prompt");
            Visible(P.transform.position,station,3.3f,out look);hasLook=true;yield return null;
        }
        var before=PostBossState("before-native-refill-E");
        result.healthWasMissing=before.health<before.maxHealth-.001f;
        result.chargeWasMissing=before.charges<before.maxCharges;
        if (!result.healthWasMissing && !result.chargeWasMissing) throw new InvalidOperationException("No genuine resource deficit to test refill; do not manufacture damage");
        report.interactions++;result.stationPresses++;yield return Press(Key.E);yield return Wait(.15f);
        var after=PostBossState("after-native-refill-E");
        result.healthRestored=Mathf.Abs(after.health-after.maxHealth)<.001f;
        result.chargesRestored=after.charges==after.maxCharges;
        if (!result.healthRestored || !result.chargesRestored || after.bossActive || !after.bossDefeated || after.finished || after.verdict!=0 || (after.storyMask & 2048)!=0 || G.CurrentScreen!=GameScreen.Playing)
            throw new InvalidOperationException("Native postboss station refill failed or exit advanced");
        result.status="PASS";Save();Shot("postboss-refill");yield return Wait(.5f);
    }
'''
new=new[:start]+resume+flow+new[end:]
(D/'BoundedCampaignInputDriver.cs').write_text(new,encoding='utf-8')
for n in ['prepare_segment.py','parent_guard.py']:shutil.copy2(B/'healing_station_probe_f4_120841'/n,D/n)
helper=(B/'root_qa_helpers/run_campaign_f4_resume_ready_v5.py').read_text(encoding='utf-8-sig')
helper=helper.replace('continuation_campaign/f4_objective_resume/','continuation_campaign/postboss_station_f4_120841/').replace(hashlib.sha256((src/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),hashlib.sha256((D/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest())
(B/'root_qa_helpers/run_postboss_f4_120841_ready_v5.py').write_text(helper,encoding='utf-8')
(D/'README.md').write_text('''# Native F4 postboss station refill from120841

Exact genuine120841 parent only; strict native Continue unchanged. Uses existing accepted Fight4 and keyboard automatic coffee threshold during combat. After natural defeat, automatic H stops, then physical descent if needed and native station E. No verdict or exit interaction. Reports actual missing health/charges and restored values separately; one genuine missing resource minimum. If health was already full, do not claim health restoration was observed.

After refill, native Pause/Save authors a useful pre-exit checkpoint. Existing60s automatic native checkpoint/78s hard driver/180s owned Editor limits retained. A time-bounded checkpoint before station completion is not refill acceptance; postBossRefill.status must PASS. No direct gameplay/save API writes, no owner save install by worker. Main campaign parent remains independent until root explicitly accepts new authored result.

121658 is deliberately rejected: its saved open-exit bit and inside-passage position naturally resume into Victory. Do not edit its bits or race the exit update. CPU candidate only until live root acceptance.
''',encoding='utf-8')
print(json.dumps({'driver_sha256':hashlib.sha256((D/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),'helper_sha256':hashlib.sha256((B/'root_qa_helpers/run_postboss_f4_120841_ready_v5.py').read_bytes()).hexdigest()},indent=2))
