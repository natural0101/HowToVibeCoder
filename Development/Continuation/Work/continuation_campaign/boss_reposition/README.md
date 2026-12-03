# F1 physical combat reposition candidate

External QA harness only. Based on `f2_intake_resume`, including its full-count catch and mandatory Intake completion predicate. Accepted predecessors remain unchanged. No gameplay file, enemy state, collider, inventory, health, save or scene was modified; no Unity launched by worker.

## Evidence before patch

Failed081053 resumed legitimate080516. All322 Playing frames had identicalXZ and noWASD;106shots reduced bossHP11432→9122, but the player died after18s. Replans0/recoveries0. The visible-target branch set movementzero every time its0.6m capsule sweep was blocked.

Root then performed native Continue080516 plus ordinary Escape in diagnostic082710. Exact blocker in all three former approach directions: ElevatorBoss_AIAgent_v01 CapsuleCollider at.482636/.348220/.300971m. PlayerXZ(−1.576259,−15.251004), bossXZ(−.3798968,−13.9361582). Directions315°/337.5° had free.75/1.05/1.8m sweeps, empty endpoint overlaps and FloorSlab_North support. Nearby other geometry: DestructibleBossCover_0 and floor. Root supplied these values from its tool receipt; full probe stdout was not saved. See `checks_receipt.json`.082710 and failed081053 are not checkpoints.

## Narrow change

F1 fight replaces the fixed destination behind the boss with local physical steps. Floor support is raycast under the player, including during normal jumps. Each candidate uses both ground-height and actual-player-height capsule sweeps plus3grounded overlap/floor samples. Sixteen headings at1.05m are considered, then.60m only if no longer path is safe. Scoring retreats from contact, favors a consistent strafe direction, keeps a ranged distance, and penalizes proximity to fighting NPCs. No obstacle is ignored and no position is assigned.

The selected short path is checked again each frame. Progress stall>.7s invalidates it and reverses the preferred strafe direction; exact blocker diagnostics are recorded. No legal step/support for2.5s ends with an explicit failure instead of silently standing until death. Selection count, recoveries, blocked frames and maximum query duration are recorded. Searches are bounded at32endpoints; live query timing remains to be measured.

Aim remains on the selected visible target while movement updates. Native firing continues when aligned within8°; native reload, jump and coffee inputs are preserved. Visible combat enforcers within14m, or ordinary fighting NPCs within6m, take priority; otherwise visible hunter drones, then boss. Defensive shots enter the existing counter. Economy-defense is not enabled, so the driver does not leave for coffee/bait stations during boss combat. F2–F4 tactics and all economy, collision helpers and native checkpoint logic remain unchanged.

## Checked

Changed runtime source compiled against current Unity assemblies with2threads/120s cap. Mutation audit passed. Parent checkpoint and accepted source checksums unchanged. Original failed frames and exact root query evidence reconciled. This proves source validity and authorized scope, not survival or boss victory.

Use this directory's `prepare_segment.py` only in the root snapshot/live_editor.py workflow. Latest valid parent at preparation:080516, SHA0c15ce7659b84a5f80b1785b14c16941cc08fd2c47c30b36b9400a96abd1cc45. Prepare a new output and install the parent only after owner state snapshot; do not use failed081053 or diagnostic082710 as a resume source.

Live gate: native Continue match, fresh WASD and realXZ movement away from the contact, actual shots during retreat, visible threat priority when a raid arrives, no gameplay bypass, bounded query time, native save and exact owner-state restoration. Inspect actual fresh frames. Further boss phases and victory need observation; CPU compilation is not acceptance.
