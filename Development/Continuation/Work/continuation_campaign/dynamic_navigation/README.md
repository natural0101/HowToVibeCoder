# Genuine Continue route correction candidate

Root owns Unity. Staging only; neither owning runtime nor the original bounded harness was changed. The candidate must be checked live before acceptance.

## Verified failure

Run20261203_073556 loaded the exact successful20261203_062203 checkpoint, parent SHA256 c7661c286b74f982030e1c17530944b66f90aa792c156360c9ae54c8409766ac. Report resumed=true, resumeStateMatched=true, initialPlayCallbacks=0. It reached F1 earned economy then stopped at(-2.126,.080,7.854) toward(-2.70,.05,8.10), holding W for more than2.2seconds. Route replans1, recoveries0. The failure screenshot visibly contains a close NPC crowd. A later root collider probe finding only the player does not identify what blocked the earlier frame; do not claim a proven NPC/static-collider root cause.

Harness defect is established: WalkPoint throws on stalled movement; RecoverRouteBlockage is reached only when Plan returns null. A path that becomes obstructed while walking therefore never gets the existing recovery/replan treatment.

## Candidate behavior

Only planned-route walking opts into recovery. After0.8seconds without progress, or an obstructed live capsule sweep, movement/fire are released and the current blockage is recorded (cast hits, nearby NPC names/distances, controller collisionFlags and enabled states). The first two stalls also get screenshots. Existing recovery briefly waits for movement, then chooses a physically clear lateral step, alternating side preference; capsule sweeps, floor and hazard checks remain mandatory. All displacement uses existing InputSystem keyboard/mouse events. The caller drops the stale path and replans from the actual new position.

Direct authored stairs/final-cabin WalkPoint calls retain their strict failure behavior and floor-height check. Navigation attempt caps, stage deadlines and bounded checkpoint watchdog are unchanged. No transforms, damage, AI, colliders, inventories, cash, timers or progression are modified. No jump/attack is introduced to force through crowds. Existing defensive input remains unchanged.

The expected native Continue restoration was previously counted as unexpectedDisplacements: new scene frames123/124 are still at the default basement position, then frame125 applies the verified saved pose. The counter now starts after resumeStateMatched; native resume still must match the immutable checkpoint. It does not suppress displacement checks during gameplay.

## Uzi and cash provenance

Fresh F1 serialized and owning defaults: Cash0, OwnedWeaponsMask5 (BareHands+Belt). First trace starts Cash0/Belt, and StartFloor1 rejects pre-owned net/Uzi/solder/keycard. First native-input report records earned90+150+150=390 and real shop purchases net15+solder90+Uzi280=385, leaving5. Uzi purchase banner occurs57.56seconds. Native Pause/Save produced Cash5, mask31 and EquippedWeapon4. Resume frame125 restores Cash5/MicroUzi at the saved coordinates. This is earned inventory from the successful parent segment, not a fresh fixture with an injected Uzi.

## Root execution

After the standard owner-state snapshot, use this directory's prepare_segment.py with --previous-report pointing to the successful20261203_062203 report and --install-checkpoint. Never resume from the failed report. The copied helper only changes its relative owner-snapshot lookup for this deeper staging directory. Launch through approved live_editor.py,20FPS/private desktop/180s. No worker launched a game. Inspect stall evidence, checkpoint and restore receipts; a recovered local route is not campaign completion.

Keep .cs/.py/.diff/.md and JSON receipts as source QA. Exclude checks/ and any generated save or screenshot payloads.
