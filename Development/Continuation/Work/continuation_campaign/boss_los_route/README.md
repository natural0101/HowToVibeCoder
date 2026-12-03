# F1 grounded firing sight route candidate

External harness only, based on frozen `boss_padding_egress`. No owning gameplay, scene, model or save edits. Root's latest valid parent is084228, SHA0ba33d3ddcb63b53073ad1073a4a5f7d00ea3aa4b3230376271513180ded37c9; do not revert to080516.

## Observed failure of the local tactic

084228 saved legitimately withHP77, but only15shots and zero replans. All1159 Playing frames after17s have fire0 and unchanged bossHP11146. Root inspected pixels: wall/plant blocked the boss. The local1m orbit kept selecting left/right steps without finding a new shooting position. Successful movement/native save did not prove combat progress.

## Correction

After.6s without grounded firing sight, F1 requests a bounded grid path to a genuinely visible position within22m. Grounded LOS avoids treating a momentary peek at the top of a jump as success. Existing Plan has an explicit combatRoute option; only this call uses CombatEdge, preserving the narrow QA-padding egress checks. All ordinary navigation retains default Edge. Search still yields at4ms/120nodes/900neighbors; each combat plan is limited to6000cells/4s, with3attempts/18s overall.

The copied route is followed by native movement with live SafeCombatStep checks; each waypoint has1.5s maximum and.65s no-progress replan. Aim remains on target and fire continues whenever the actual player ray has sight and alignment. A visible nearby raid threat yields to ordinary F1 threat handling. There are no coffee/bait trips, teleports, scene loads or ignored obstacles. Existing local strafe gives visible endpoints higher priority once sight is recovered.

A separate25s watchdog requires an observed reduction in bossHP or shield. Shooting, movement, target changes and health recovery cannot reset it. Reacquiring LOS alone also cannot reset the damage watchdog. Observed start/current bossHP, shield, maximum no-damage duration, sight route count and reacquisition count are recorded. Legitimate defensive combat taking longer than25s without any boss/shield reduction will fail honestly; it is not silently treated as a successful boss segment.

## Verification

Current-runtime Roslyn compile and mutation audit passed. Default navigation/physical collision helpers, F2 intake correction and campaign/native-save flow preserved. Frozen predecessor and exact084228 checkpoint hashes unchanged. `checks_receipt.json`, `checks/compile.log`, `navigation.diff` contain source/evidence checks. No Unity launched by worker. CPU2threads/120s.

Root must prepare a new run from this directory after owner snapshot, using084228 or a newer legitimate successful parent. Live gate: grounded sight reacquired around WallBay, resumed actual boss/shield damage, genuine native save and owner state restoration. A route timeout or no-damage timeout is failure, not campaign acceptance. Further boss phases and victory require their own observed progress.
