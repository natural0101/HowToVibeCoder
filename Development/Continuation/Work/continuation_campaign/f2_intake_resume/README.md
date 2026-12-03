# F2 intake resume candidate

External harness only, based on the live-checked `planning_budget` driver. The accepted source remains unchanged. No gameplay file, Unity process or player save was modified.

Only the Intake block in ObjectivesFloor2 changes. CatchBatch takes an absolute target for PocketFrogCount, so its target is now `max(0, 3 - FrogsDelivered)`; the restored pocket contents are counted by CatchBatch itself. After native E, strict Use requires the actual CompletedNodes bit0. A partial/no-op interaction cannot silently pass.

CPU checks passed: all16 delivered0..3/pocket0..3 combinations, exact required catches and leftover inventory, already-completed node skipped. Old source reproduced3 failures: delivered/pocket0/1,0/2,1/1 each stopped at2delivered. Table: `checks/intake_cases.json`. The modeled SubmitFrogs contract was matched to current owning source. These are logic checks, not a Unity simulation.

Runtime Roslyn compile and forbidden-mutation audit passed; `checks_receipt.json`, `checks/compile.log`, `navigation.diff`, `patch_manifest.json`. Every line outside the narrow Intake block is preserved. Compiler2threads/120s cap.

Root should prepare a fresh segment with this directory's `prepare_segment.py` using the latest successful genuine checkpoint after snapshot. The audit launch deliberately used older successful075946 without installing it; do not revert a newer checkpoint to use that audit artifact. Existing live_editor.py limits and exact owner state restoration remain mandatory.

Live acceptance still requires genuine Continue on F2 with partial pocket contents, successful real Intake, bit0 set, preserved extra frogs and continued objectives. Root owns that run. Ordinary fresh F2 entry alone does not demonstrate the resume correction.
