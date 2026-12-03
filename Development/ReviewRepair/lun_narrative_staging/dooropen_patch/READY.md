# DoorOpen diagnostic correction

Staging only. Root applies `python apply.py --apply` after Play stops.
Only `LunEmergencyExitPresentation.DoorOpen` changes. Existing phase progression, rewards, exit flags and fallback unchanged.

The property now requires valid leaf references and both local positions within 5 mm of their authored open target. Thus missing references and a partial watchdog opening report false, while normal completion reports true as long as geometry remains open. `ResetAfterLoad` physically closes valid leaves, so reports false; the existing saved ExitOpened reconstruction on the next eligible Playing update restores geometry and reports true. Completion alone never implies an open door.

Validation: guarded dry-run PASS; actual Unity Bee references with external Roslyn Runtime + Editor compilation PASS. No Unity launched by child. Updated external narrative fixture adds closed/reset verification and asserts diagnostic state after normal completion, saved-open reconstruction, missing-leaf fallback and watchdog fallback. Fixture JSON uses an explicit anonymous-data projection through Newtonsoft so dynamically compiled Check records survive serialization. Next output folder: fixture_run_20261203_v2.

# Source geometry and native passage check

From current `CommonPortals`, `UpperLiftCabinBuilder.Attach`, `LunSceneBuilder.AttachExit`, `Architecture4` and `Systems`:

- Exit portal world (0,0,-23), yaw 0, unit scale. Cabin root world (0,0,-27.5), yaw 180.
- Landing leaves share cabin root, closed local x +/-0.603, y1.264, z-4.605. Their world closed z=-22.895. Each collider width1.204, height2.496, depth0.103, follows its leaf.
- Travel1.35 opens local x to +/-1.953. World left/right swap because cabin yaw180, but movement is outward on both sides. Clear gap between inner collider faces =2.702m; controller diameter0.8m.
- CharacterController height1.82, radius0.4, stepOffset0.32. Cabin floor top0.11, z bounds[-27.55,-22.95]; hall floor top0 ends at z=-24, so their contact regions overlap and step is within configured limit.
- Cabin rear wall front is approximately z=-27.52. Completion region is world abs(x)<1.15, -27.3<z<-23.55, y<2. It lies inside cabin before rear wall; floor/height threshold is compatible.
- Exit interaction trigger is centered at world (0,1,-22), size(1.8,2,0.7). It sits before closed landing leaf, so a center-eye ray from z=-20 looking yaw180 should hit the station first. Actual ray range3.6m, ignores player colliders. Runtime E calls native CurrentInteractable only.

This source calculation is not collision acceptance. Imported/model colliders, live transforms and actual input must be inspected by root.

Root-only native test, with owner-save backup and explicit fixture setup provenance:

1. Prepare prerequisites and one initial player pose (0,0.05,-20), yaw180 before recording. Clearly label that setup as fixture. From this point forbid RestoreSavedPose, direct Interact/RequestExit, direct phase edits and direct completion.
2. Record current player position, controller dimensions, leaf/collider bounds, CurrentInteractable and story bits. Capture closed frame.
3. Use genuine W input to walk against the closed door. Release W. Verify center stops outside it near z>-22.5 and Victory remains absent. Trigger colliders must not block movement.
4. Use genuine E tap while facing station; verify native CurrentInteractable and conversation. Do not send a second E, which intentionally skips.
5. Pause/resume optionally through genuine Escape. Check stationary door while paused. Wait until real leaves open and no Victory yet.
6. Use short genuine W holds (0.15–0.30s with position readbacks) to cross z<-23.55. Release input immediately. Confirm controller passed the formerly closed plane, grounded on cabin floor, no collision sticking or fall.
7. Wait for final thanks and exactly one Victory/Finished/save. Capture inside cabin and Victory. Never use E for this passage case; otherwise it proves interaction completion, not walk-through.
8. Restore owner save and language. Distinguish LOCAL_NATIVE_PASSAGE_AFTER_FIXTURE_SETUP from complete campaign traversal.

Observed first fixture: 50/50 checks PASS, errors0, save/language restored. Parent recovered checks into checks.json because old JsonUtility export omitted them. Mid/open screenshots personally viewed: both real leaves visibly move aside; open cabin interior visible; E keycaps and Lun banner readable. Old objective text still says collect pass; root notified separately.
