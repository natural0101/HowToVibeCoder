from pathlib import Path
import hashlib,shutil,json
B=Path(__file__).parent;src=B/'postboss_station_f4_120841';D=B/'postboss_station_f4_checkpoint_entry';D.mkdir(exist_ok=False)
old=(src/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');new=old
new=new.replace('    bool postBossObservation;','    bool postBossObservation;\n    double checkpointWallDeadline = double.PositiveInfinity;')
old_auto='''                checkpointing=true; movement=Vector3.zero;fire=combat=mouseClick=hasLook=false;manualKeys.Clear();
                EndPlan("CHECKPOINT_INTERRUPTED");
                stack.Clear();stack.Push(Checkpoint());stageDeadline=Now+16f;'''
assert new.count(old_auto)==1
new=new.replace(old_auto,'''                BeginCheckpoint();
                stack.Clear();stack.Push(Checkpoint());''')
needle='            if (Wall-wallBegin > segmentSeconds+18f)'
assert new.count(needle)==1;new=new.replace(needle,'            if (checkpointing && Wall > checkpointWallDeadline) throw new TimeoutException("Native Pause/Save wall deadline");\n'+needle)
needle='''    IEnumerator Checkpoint()
    {
        report.stage="Bounded native Pause and Save"; Save();'''
assert new.count(needle)==1
new=new.replace(needle,'''    void BeginCheckpoint()
    {
        if (checkpointing) return;
        checkpointing=true; movement=Vector3.zero;fire=combat=mouseClick=hasLook=false;manualKeys.Clear();
        checkpointWallDeadline=Wall+16f;stageDeadline=Now+16f;
        EndPlan("CHECKPOINT_INTERRUPTED");
    }
    IEnumerator Checkpoint()
    {
        BeginCheckpoint();
        report.stage="Bounded native Pause and Save"; Save();''')
(D/'BoundedCampaignInputDriver.cs').write_text(new,encoding='utf-8')
for n in ['prepare_segment.py','parent_guard.py']:shutil.copy2(src/n,D/n)
helper=(B/'root_qa_helpers/run_postboss_f4_120841_ready_v5.py').read_text(encoding='utf-8-sig').replace('postboss_station_f4_120841/','postboss_station_f4_checkpoint_entry/').replace(hashlib.sha256((src/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),hashlib.sha256((D/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest())
(B/'root_qa_helpers/run_postboss_f4_checkpoint_entry_ready_v5.py').write_text(helper,encoding='utf-8')
(D/'README.md').write_text('''# Native checkpoint entry correction

Frozen123955 proved F4 postboss station refill (HP83/charges2→nativeE→100/3), but overallSTOPPED: explicitCheckpoint enteredPause without checkpointing=true. Existing pause guard then froze its coroutine and blocked UIclick, until outer wrapper exited. Auto checkpoints had previously established the flag.

Sibling centralizes auto/direct entry in idempotent BeginCheckpoint: flag, neutral input, interruptedplan, and16s checkpoint deadline. An additional16s wall-clock timeout covers paused failures, while original60s auto checkpoint/78s hard driver/180s Editor ceilings remain. No gameplay mutations or fixture saves. Native combat/refill/Continue unchanged; save remains actual Pause button input and readback. Old123955 sources/receipts frozen.

Require new live native PauseSave completion and owner-state restore before accepting the checkpoint fix. Managed exact-iterator tests reproduce old direct-entry stall, preserve old automatic success, and check new both paths, neutral controls and timeout. No Unity launched by worker.
''',encoding='utf-8')
print(json.dumps({'driver_sha256':hashlib.sha256((D/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),'helper_sha256':hashlib.sha256((B/'root_qa_helpers/run_postboss_f4_checkpoint_entry_ready_v5.py').read_bytes()).hexdigest()},indent=2))
