# Bounded genuine-input campaign

External QA only. No Unity/Player launched by preparation; root owns execution.

## Verified prior evidence

All nine retained full-input/carry reports stopped on floor 1. Four genuine-checkpoint manifests contain zero snapshots. There is no existing genuine F2/F3/F4 checkpoint to resume. Department fixture PASS172 and local F4 passage PASS9 do not replace campaign traversal.

The older qa_tactics_recovery driver could only start fresh and had stage budgets up to1800seconds. It also expected Victory10seconds after interacting with the F4 exit; current authored door sequence takes more than20seconds and requires actual passage. Do not run that driver unchanged under the180second Editor limit.

## Prepared driver

`BoundedCampaignInputDriver.cs` retains the ordinary InputSystem keyboard/mouse movement, ray interactions, weapon fire, navigation and combat of the recovery driver. Only the initial new-game Btn_Play callback is retained as its existing explicit exception. Continue, Pause and Save are actual mouse/keyboard events. No direct progression, health, inventory, scene load, position or timer writes; mutation audit and Runtime+Editor Roslyn compilation passed.

Default segment70seconds; preparation can choose25–100seconds. After budget, at a Playing/non-transition/non-cutscene frame, the driver releases actions and presses Escape, clicks Btn_PauseSave, reads the authored file, and checks floor/cash/inventory/health/position against paused live state. It copies the exact bytes into `genuine-checkpoint.json`, records SHA256 and finishes CHECKPOINT_SAVED. It then restores its pre-run save bytes and InputSystem settings. A hard driver deadline of budget+18seconds fails honestly if no safe save is possible. The existing Editor180second watchdog remains unchanged.

Resume requires the parent checkpoint hash, native Btn_Continue, and a matching post-load floor/cash/inventory/health/position. Remaining objectives are chosen from the game's restored state. Already consumed fuse/key stations and resolved employees are not interacted with again. F4 final completion waits for actual opening and walks into the cabin.

This is **prepared, compiled, not live-certified**. Root must inspect first fresh segment and first native resume before trusting a multi-segment chain. Each segment report is a partial run, never an independent complete campaign PASS.

## Root execution

1. No Unity already running. Snapshot owner's preferences/saves using the approved qa_session_state.py workflow. Do not overwrite an outstanding owner snapshot.
2. Fresh: `python prepare_segment.py --seconds 60`. Resume: `python prepare_segment.py --seconds 60 --previous-report ABSOLUTE_PRIOR_REPORT --install-checkpoint`. Install only after owner snapshot and before starting Editor. The helper verifies parent status/hash and writes exactly game-authored bytes, never edits JSON fields.
3. Launch only approved live_editor.py (20FPS/private desktop/180second watchdog). Open F1, Play into fresh MainMenu, enable ticking50ms/persistfalse. Evaluate the generated absolute launch.cs. Keep at least budget+18seconds plus exit overhead inside the remaining Editor watchdog.
4. Read `campaign-input-report.json`. CHECKPOINT_SAVED must include a matching checkpoint hash and paused-save image. FAIL means inspect failure; do not skip that objective or manufacture a save.
5. Exit via delayCall while ticking remains enabled. Verify launcher's exact owner-state restore. Inspect screenshots with view_image. Resume a later segment only from the last successful checkpoint.
6. Preserve every manifest/report/checkpoint so parent hashes form an unbroken chain from a fresh zero-resource start through real transitions1→2→3→4 to CAMPAIGN_FINAL_REACHED. Repeated Editor sessions are a resumed campaign, not an uninterrupted run. Standalone checking is separate.

## Exact Windows build

Once genuine floor-arrival/final checkpoints exist, existing `../release_checkpoint_audit/audit_release_checkpoint.py` can open them verbatim in the exact fresh release using native Windows Continue/move/save and restore owner state. It is a checkpoint resume audit, not a continuous standalone campaign. Root visual review and Player.log/performance checks remain required.

## Read-only reconciliation

`audit_current.py` scans only owning Assets runtime/config files, all34original matrix GLBs, scene serialized LODGroups and the six historical regression reports. Unlike old audit_live_keys.py, it does not shadow owning code/config with staging files. `current_audit.json` contains exact current source/asset/report hashes; its BC7 image-size estimate is not imported GPU memory. Do not close MOD03/PERF from those estimates.
