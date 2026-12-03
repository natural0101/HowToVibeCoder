# Root-owned recovery and acceptance exit helpers

These staging helpers never start an Editor, modify the approved launcher or extend its180s watchdog. The original live_editor.py remains the only launcher and owner-state restorer. Root must separately verify its native exit and exact restore result. CPU/offline checks passed; live Win32 recovery and graceful-exit acceptance remain root-owned.

## Startup recovery

After the approved launcher writes its new ownership record, use the exact current PID:

```powershell
python recovery_modal.py --expected-pid 12345 --wait-seconds 15
python recovery_modal.py --expected-pid 12345 --wait-seconds 15 --allow-qa-recovery
```

The first form only reads the backup inventory and root-owned desktop/window/control state. The second explicitly permits No on one exact visible `Recovering Scene Backups` modal with enabled native Yes/No buttons and IDs6/7. Every window/control title, class, ID, visibility and PID is recorded. Any mismatch fails closed.

Ownership checks require the matching live_editor record, exact Editor binary/project command line, HTVC_AGENT_REVIEW=1, recent process-birth/record timestamps, a recent pending owner-state snapshot and the same PID birth on rechecks. Recovery clicks stop after session age120s. Only the helper thread binds to the private desktop for BM_CLICK; it restores its original desktop afterward. It never switches the visible user desktop.

Before No, every file under project Temp/__Backupscenes plus Library/LastSceneManagerSetup.txt is copied into a unique staging receipt directory. Source and copy SHA256 are compared, and the complete source inventory is checked again immediately before the action. Source files are never deleted or moved. Empty backup directories are recorded honestly. A No-send attempt is persisted before sending; timeout or other uncertainty is never silently retried. The click's successful modal close is distinct from later Editor-ready acceptance.

## Acceptance phase with guaranteed exit request

Wrap a root-approved acceptance script; the Editor must already be running:

```powershell
python run_acceptance_owned.py --expected-pid 12345 --phase-seconds 90 --report C:/path/to/new-report.json -- python C:/path/to/root-acceptance.py
```

`--report` is optional and must be a new path. PASS/FAIL and other terminal report states trigger exit immediately, even if the child is still waiting. Nonzero child exit, exceptions and phase timeout also enter the same finally block. The acceptance budget is at most90s and never extends past Editor age140s, leaving room before the original180s watchdog.

Finally first enables nonpersistent50ms auto-tick on the exact owned PID, then schedules EditorApplication.Exit(0) through delayCall with an in-Editor PID check. Both CLI calls have short independent timeouts. A remaining acceptance child may be terminated after the exit request; the helper never terminates Editor or unrelated processes. Screenshots/reports should be inspected offline after this phase, not while leaving Editor open.

This does not guarantee exit if Pipeline is unavailable; the receipt explicitly records refusal/timeout and the original launcher watchdog remains authoritative. It does not claim preferences/saves were restored. Root reads the launcher's final receipt for that.

## Verification

`check_helpers.py` passed7 offline tests: exact modal/button/PID guards; byte-identical backup copies and changed-source refusal; fixed timing budgets; owner/process/environment/project checks; finally on child failure and on no remaining phase budget; absence of direct Editor launch/termination. No real desktop binding, No click, Unity command or process mutation ran in these tests.

The read-only91032 probe refused because root's ownership record had changed before it ran. It recorded no click. It is not a successful live modal observation.

Do not commit recovery backup copies, QA snapshots, transient receipt logs or acceptance outputs. Archive only source/check summaries when explicitly requested.
