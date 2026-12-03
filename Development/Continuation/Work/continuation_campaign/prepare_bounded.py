"""Prepare external-only bounded genuine-input campaign; no Unity launch."""
from pathlib import Path
import hashlib,json,re
BASE=Path(__file__).parent
SOURCE=BASE.parent/'qa_tactics_recovery/FullCampaignInputDriver.cs'
s=SOURCE.read_text(encoding='utf-8-sig')
def replace(old,new):
    global s
    if s.count(old)!=1: raise RuntimeError(f'Expected unique anchor: {old[:100]!r}; got {s.count(old)}')
    s=s.replace(old,new)
replace('public string utc, status = "RUNNING", failure, output, unity, stage;', 'public string utc, status = "RUNNING", failure, output, unity, stage;\n        public string parentCheckpointSha256, checkpointSha256, checkpointPath;\n        public bool resumed, resumeStateMatched;')
replace('bool suspended, injectedFire;', 'bool suspended, injectedFire, checkpointing;\n    float segmentSeconds; string parentHash;\n    [Serializable] sealed class SavedProbe { public int CurrentFloor, Cash, OwnedWeaponsMask; public float PlayerHp; public Vector3 PlayerPos; }\n    static string Hash(byte[] bytes) { using(var sha=System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }')
replace('public static string Launch(string output, bool depthFlow = true)', 'public static string LaunchBounded(string output, float seconds = 70f, string parentCheckpointSha256 = "")')
replace('if (depthFlow && (typeof(Floor3Director)', 'if (typeof(Floor3Director)')
replace('!Enum.GetNames(typeof(Floor4StationKind)).Contains("EvidenceReplay")))', '!Enum.GetNames(typeof(Floor4StationKind)).Contains("EvidenceReplay"))')
replace('runner.Setup(output, depthFlow);', 'runner.segmentSeconds = Mathf.Clamp(seconds, 25f, 100f); runner.parentHash = parentCheckpointSha256 ?? "";\n        runner.Setup(output, true);')
replace('stack.Push(Campaign()); Save();', 'report.resumed = !string.IsNullOrEmpty(parentHash); report.parentCheckpointSha256=parentHash;\n        stack.Push(BoundedCampaign()); Save();')
replace('if (G.CurrentFloor != lastFloor) { lastFloor = G.CurrentFloor; report.floorTransitions.Add(lastFloor); Shot("arrival-" + lastFloor); }','if (G.CurrentFloor != lastFloor && (!report.resumed || report.resumeStateMatched)) { lastFloor = G.CurrentFloor; report.floorTransitions.Add(lastFloor); Shot("arrival-" + lastFloor); }')
replace('if (worldInput) inputKeys.AddRange(manualKeys);','if (worldInput) inputKeys.AddRange(manualKeys);\n        else if (checkpointing && IsPaused) inputKeys.AddRange(manualKeys.Where(k => k == Key.Escape));')
replace('bool uiClick = mouseClick && G && !IsPaused && !CampaignLiftTransition.IsActive && G.CurrentScreen == clickScreen;', 'bool uiClick = mouseClick && G && (!IsPaused || checkpointing) && !CampaignLiftTransition.IsActive && G.CurrentScreen == clickScreen;')
replace('if (Wall - wallBegin > 7200) throw new TimeoutException("Two-hour full-run deadline including pauses");','''if (Wall-wallBegin > segmentSeconds+18f) throw new TimeoutException("Bounded session could not reach a safe authored checkpoint");
            if (!checkpointing && Wall-wallBegin >= segmentSeconds && G && G.CurrentScreen==GameScreen.Playing && !CampaignLiftTransition.IsActive
                && (!BossIntroCutsceneController.Instance || !BossIntroCutsceneController.Instance.IsPlaying))
            {
                checkpointing=true; movement=Vector3.zero;fire=combat=mouseClick=hasLook=false;manualKeys.Clear();
                stack.Clear();stack.Push(Checkpoint());stageDeadline=Now+16f;
            }''')
replace('if (suspended)\n            {','if (suspended && !checkpointing)\n            {')
replace('if (stack.Count == 0) Finish("PASS", null);','if (stack.Count == 0 && !closed) Finish(G && G.CurrentFloor==4 && G.CurrentScreen==GameScreen.Victory ? "CAMPAIGN_FINAL_REACHED" : "FAIL", G && G.CurrentFloor==4 && G.CurrentScreen==GameScreen.Victory ? null : "Unexpected empty bounded driver stack");')
# Checkpoint creation is a real Pause/Save UI flow. Only immutable copies of the game-authored bytes are written.
insert='''    IEnumerator Checkpoint()
    {
        report.stage="Bounded native Pause and Save"; Save();
        yield return Press(Key.Escape);
        yield return Until(()=>G.CurrentScreen==GameScreen.Pause,3,"Native pause");
        yield return Click("Btn_PauseSave"); yield return null;
        string path=Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
        if(!File.Exists(path)) throw new InvalidOperationException("Native save produced no file");
        byte[] bytes=File.ReadAllBytes(path); var saved=JsonUtility.FromJson<SavedProbe>(System.Text.Encoding.UTF8.GetString(bytes));
        if(saved.CurrentFloor!=G.CurrentFloor || saved.Cash!=G.Cash || saved.OwnedWeaponsMask!=G.OwnedWeaponsMask || Mathf.Abs(saved.PlayerHp-P.Health)>.1f || Vector3.Distance(saved.PlayerPos,P.transform.position)>.1f)
            throw new InvalidOperationException("Authored checkpoint does not match paused live state");
        report.checkpointSha256=Hash(bytes); report.checkpointPath=Path.Combine(report.output,"genuine-checkpoint.json");
        File.WriteAllBytes(report.checkpointPath,bytes); Shot("native-pause-save");
        Finish("CHECKPOINT_SAVED",null);
    }
    IEnumerator BoundedCampaign()
    {
        if(report.resumed)
        {
            string path=Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
            if(!File.Exists(path) || Hash(File.ReadAllBytes(path))!=parentHash) throw new InvalidOperationException("Installed checkpoint hash differs from parent receipt");
            var saved=JsonUtility.FromJson<SavedProbe>(File.ReadAllText(path));
            int scene=SceneManager.GetActiveScene().handle;
            yield return Click("Btn_Continue");
            yield return Until(()=>G && P && SceneManager.GetActiveScene().handle!=scene && G.CurrentScreen!=GameScreen.MainMenu,15,"Native Continue");
            yield return null;
            report.resumeStateMatched=saved.CurrentFloor==G.CurrentFloor && saved.Cash==G.Cash && saved.OwnedWeaponsMask==G.OwnedWeaponsMask && Mathf.Abs(saved.PlayerHp-P.Health)<1f && Vector3.Distance(saved.PlayerPos,P.transform.position)<.6f;
            if(!report.resumeStateMatched) throw new InvalidOperationException("Continue differs from genuine checkpoint floor/inventory/health/position");
        }
        else yield return Stage("F1 start and basement stairs",90,StartFloor1());
        while(G.CurrentFloor<=4)
        {
            int floor=G.CurrentFloor;
            if(floor==1)
            {
                if(G.CurrentScreen==GameScreen.Playing && (!G.NorthUnlocked || !G.HasWeapon(WeaponType.MicroUzi))) yield return Stage("F1 earned economy",1800,EconomyFloor1());
                if(G.Verdict==AgentVerdict.Pending) yield return Stage("F1 boss and verdict",600,ResumeFinishFloor1());
                yield return Stage("F1 to F2 real lift",60,Travel(2));
            }
            else if(floor==2)
            {
                if(!D2.ReadyForDirector) yield return Stage("F2 remaining objectives",900,ObjectivesFloor2());
                if(!D2.Boss.Defeated) { if(!D2.Boss.Active) { yield return Use(S2("Coffee"));yield return Use(S2("BossStart")); } yield return Stage("F2 Max",450,Fight(2)); }
                if(D2.Verdict==0) yield return Use(S2("VerdictContain"));
                yield return Stage("F2 to F3 real lift",60,Travel(3));
            }
            else if(floor==3)
            {
                if(!D3.ReadyForBoss) yield return Stage("F3 remaining objectives",600,ObjectivesFloor3());
                if(!D3.Boss.Defeated) { if(!D3.Boss.Active) { yield return Use(S3("Coffee"));yield return Use(S3("BossStart")); } yield return Stage("F3 Leviathan",500,Fight(3,400)); }
                if(D3.Verdict==0) yield return Use(S3("SettlementFixed"));
                yield return Stage("F3 to F4 real lift",60,Travel(4));
            }
            else
            {
                if(D4.Finished && G.CurrentScreen==GameScreen.Victory) yield break;
                if(!D4.ReadyForBoss) yield return Stage("F4 remaining objectives",750,ObjectivesFloor4());
                if(!D4.Boss.Defeated)
                {
                    if(!D4.Boss.Active) { yield return Use(S4("Coffee"));yield return Use(S4("BossStart")); }
                    if(D4.Boss.RemainingDroneHealth>0 && P.transform.position.y<2) yield return SecurityStairs(true);
                    yield return Stage("F4 Warden",600,Fight(4,420));
                }
                if(D4.Verdict==0) yield return Use(S4("VerdictSeal"));
                yield return Stage("F4 real exit passage",45,FinalPassage());
                yield break;
            }
        }
    }
    IEnumerator ResumeFinishFloor1()
    {
        if(!G.ElevatorRepaired)
        {
            yield return Use(S1(StationKind.CoffeeMachine));
            yield return Use(S1(StationKind.NorthElevatorPanel),()=>G.CurrentScreen==GameScreen.SolderingMinigame);
            foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}) {yield return Press(key);yield return Wait(.6f);}
            yield return Until(()=>G.ElevatorRepaired,20,"Soldering minigame");
        }
        if(!G.BossDefeated && !G.BossEscapedPursuit)
        {
            yield return Until(()=>ElevatorBossController.Instance.IsInCombat,35,"Elevator boss intro");
            yield return Fight(1);
        }
        if(G.Verdict==AgentVerdict.Pending)
        {
            yield return Until(()=>G.CurrentScreen==GameScreen.EscapeDossier,20,"F1 dossier");
            yield return Click("DossierOpt1");yield return Until(()=>G.CurrentScreen==GameScreen.Victory,10,"F1 verdict");
        }
    }
    IEnumerator FinalPassage()
    {
        yield return Use(S4("Exit"));
        var door=D4.ExitPresentation;
        if(!door) throw new InvalidOperationException("Current F4 scene lacks authored exit presentation");
        yield return Until(()=>door.DoorOpen || G.CurrentScreen==GameScreen.Victory,18,"Real exit opening");
        if(G.CurrentScreen==GameScreen.Victory) throw new InvalidOperationException("Finale completed before physical cabin passage");
        yield return WalkPoint(door.Portal.TransformPoint(new Vector3(0,0,-1.2f)),8);
        yield return Until(()=>G.CurrentScreen==GameScreen.Victory,9,"Final campaign Victory");
        if(!All<Button>().Any(b=>b.name=="Btn_VictoryMainMenu" && b.isActiveAndEnabled)) throw new InvalidOperationException("Final Main Menu button absent");
        string save=Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
        byte[] bytes=File.ReadAllBytes(save);report.checkpointSha256=Hash(bytes);report.checkpointPath=Path.Combine(report.output,"genuine-checkpoint.json");File.WriteAllBytes(report.checkpointPath,bytes);
        Shot("final-victory");yield return Wait(1);
    }
'''
replace('    IEnumerator Campaign()\n',insert+'    IEnumerator Campaign()\n')
# Resume only remaining ordinary objectives: never issue interactions to consumed inactive items.
replace('yield return Use(S2("Briefing")); yield return CatchBatch(3); yield return Use(S2("Intake"));','if(!D2.Briefed) yield return Use(S2("Briefing"));\n        if((D2.CompletedNodes&1)==0) { yield return CatchBatch(Mathf.Max(0,3-D2.FrogsDelivered-G.PocketFrogCount)); yield return Use(S2("Intake")); }')
replace('''        {
            if (role == Floor2EmployeeRole.OfficeManager)''','''        {
            var employee = All<Floor2Employee>().First(e => e.Role == role);
            if(employee.Resolved) continue;
            if (role == Floor2EmployeeRole.OfficeManager)''')
replace('            var employee = All<Floor2Employee>().First(e => e.Role == role);\n            if (role == Floor2EmployeeRole.CameraOffRemote)', '            if (role == Floor2EmployeeRole.CameraOffRemote)')
replace('yield return Use(S2("Archive")); yield return Use(S2("Interview"));','if((D2.CompletedNodes&2)==0) yield return Use(S2("Archive")); if((D2.CompletedNodes&4)==0) yield return Use(S2("Interview"));')
replace('for (int i = 0; i < 3; i++) yield return Use(S3("GpuFuse", i));','for (int i = 0; i < 3; i++) if((D3.FuseMask&(1<<i))==0) yield return Use(S3("GpuFuse", i));')
replace('foreach (int i in new[] { 1, 2, 0 }) yield return Use(S3("CryoValve", i));','while(D3.CoolingMask!=7) yield return Use(S3("CryoValve",D3.NextCoolingValve));')
replace('for (int i = 0; i < 2; i++) yield return Use(S4("BiometricKey", i));','for (int i = 0; i < 2; i++) if((D4.KeyMask&(1<<i))==0) yield return Use(S4("BiometricKey", i));')
replace('for (int i = 0; i < 3; i++) yield return Use(S4("LaserNode", i));','for (int i = 0; i < 3; i++) if((D4.LaserMask&(1<<i))==0) yield return Use(S4("LaserNode", i));')
# Remove dead legacy continuous flow to keep the allowed entry point unambiguous.
start=s.index('    IEnumerator Campaign()\n');end=s.index('    IEnumerator StartFloor1()\n',start);s=s[:start]+s[end:]
(BASE/'BoundedCampaignInputDriver.cs').write_text(s,encoding='utf-8')
print(json.dumps({'source_sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),'prepared_sha256':hashlib.sha256(s.encode()).hexdigest(),'status':'PREPARED_NOT_RUN','path':str(BASE/'BoundedCampaignInputDriver.cs')},indent=2))
