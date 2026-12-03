# F2 employee life — staged, CPU checked, root runtime acceptance next

Only two runtime files: guarded replacement Floor2Employee.cs and new Floor2OfficeRoutine.cs. Project/scene/assets untouched. No NPC clones, props, floor edits, changed quest rewards or counter rules. Manifest contains original/replacement hashes. Root backs up and applies only these files, retaining the existing employee .meta; Unity creates the new helper meta.

## Behavior

The five existing employees keep their encounter roles. Idle movement no longer follows sine/cosine circles. Resource coach walks from the existing coffee position through the real partition doorway to the left edge of the reception counter(-14,11.3), faces the paperwork for38s, returns for24s coffee. Champion spends42s at the pitch table and18s at the existing kitchenette. Designer stays settled beside the existing design-review lounge instead of pacing. Cat rests48s, walks around the archive cabinets to inspect the existing meeting table for14s. Remote employee works at the laptop44s, then checks the interview position24s. No spawning or teleporting to these stations.

Paths use a bounded0.5m grid with full-body overlap/capsule-cast clearance, cached node occupancy and collision-tested segment shortcuts. Route radius0.36m exceeds the existing0.35m movement capsule. This fits the actual interview-chair gap;0.40m blocked that legitimate gap. Movement still uses the original collision mover, capped at0.1s physical step. Dynamic obstruction cancels/replans after a delay; no pushing through glass or skipping to targets. Normal duties stay inside their assigned room(s); only the existing scripted lure may request a destination beyond them. Saved encounter positions are not teleported; return planning includes the current saved foot position.

An employee engages inside the original13m threshold only with a clear physical line to the player. Glass, walls and other solid blockers stop sight. Loss of sight cancels the telegraph; actual shot release rechecks both current player sight and the telegraphed aim. Existing open doorways still permit encounters. Combat damage, special counters, processing and lure ego reduction are unchanged. Both idle and combat stop for non-Playing screen, Resolved/Subdued or stun. Save Snapshot schema/Capture are unchanged; Restore adds an idle-path reset only. Home is captured in Awake so save restore before Start does not redefine the authored home.

## Fresh CPU evidence

Full Runtime Roslyn compile PASS. External readback helper compile PASS. Pure C# tests PASS94: pause/state gates, visible/blocked encounter and release decisions, synthetic sealed partition and open doorway, occupied destination, waypoint progress, and all planned duty legs in both directions against267 actual serialized nontrigger scene BoxCollider world bounds. All5 original spawn feet are free;0 unmapped colliders. Rotated furniture uses conservative AABB, so this evidence cannot replace Unity capsule physics. The observed cat destination was moved to the accessible side of the same existing table after the conservative map rejected the first approach.

Root live found and fixed a waypoint dead zone: generic combat Move stopped inside0.20m while route advance required0.12m. Staged FollowOfficeRoute now sends the exact bounded step directly to Floor2Movement, using shared pure StepDistance/ReachedWaypoint helpers. Combat Move remains byte-for-byte unchanged. The new executable regression starts0.19m from an intermediate waypoint, verifies actual progress through a chain, no overshoot,0.10s frame bound and zero-time stability. Injecting the old0.20m dead zone into that same helper fails the0.19m test as expected; see waypoint_transition_regression.json. Root's direct exact-step fix is mathematically equivalent; do not hot-swap these files during its live session.

Compatibility receipt verifies exact unchanged LureTo, ApplyCounter, ApplyDamage, Subdue, Interact, CaptureState and Snapshot schema. Restore differs only by ResetOfficeRoutine. New arrival corridor tables/coatstands are outside these duty routes; existing room stations were not moved by root.

## Bounded root live checks

At the entrance, observe at least60s with frame cap retained: coach should reach reception in roughly8–12s; champion/remote should transition after their work dwell. Use readback.cs for actual position, duty, route, dwell, windup and clear sight without changing state. Keep game view advancing; do not infer movement from a still image.

For coach at reception, corridor pose(-3,0,13) is within13m but the x=-4 glass partition blocks sight; pose(-3,0,10) looks through its existing door. For remote, pose(9,0,-6) is outside the closed side pane; pose(13,0,-2.5) looks through the interview doorway. These are suggested fixture poses for root; this agent did not move the player. Confirm no windup/projectiles across the pane and a normal telegraph through the opening, then break sight during windup and verify cancellation.

Pause during a route and compare positions/timers; resume without teleport. Capture/restore mid-route and verify saved position and quest flags before natural return. Run existing employee counter/processing/save regression, keep exactly5 employees and console0errors. Runtime visual/physics/performance acceptance remains root-owned.
