# F1 QA-padding escape — separate candidate

Frozen predecessor `boss_reposition` is unchanged. Gameplay, scenes, models and saves were not touched. Based on its exact source, preserving the F2 intake correction and F1 target/aim/fire logic.

## Changed diagnosis

083635 demonstrated successful movement and survivingHP77, then failed near a wall. It was not an airborne/ceiling-only failure: seven final frames were grounded atY.08 and still had no movement. Root's post-fall probe confirms grounded=true and every one of64radial capsule sweeps returning WallBay_9_north_partition_inner atdistance0. Twenty-eight south-facing endpoints have no overlap and valid FloorSlab_North support.

Measured wall south faceZ−15.9199999 and playerZ−16.3252754 give.4052755m clearance. The physical controller radius.4m fits; the QA sweep radius.415m overlaps by.0097245m at its starting point. CapsuleCastAll consequently reports the same initial contact even for directions that leave the wall. This is a conservative-query deadlock, not a closed room. Screenshot route-stall0 was reviewed.

## Narrow correction

Only F1 SafeCombatStep uses new CombatEdge. Global Edge, Clear, hazards and station navigation stay unchanged. Normal clear padded sweeps pass as before. A failed sweep gets the exception only when every hit is an initial padded overlap atdistance≤.001, the physical-radius start capsule and entire physical-radius forward sweep are clear, and the padded endpoint is clear. A reverse padded sweep may meet only those same starting colliders, exclusively in its last4.5cm. This permits moving out of the QA margin; it rejects later obstacles, actual body penetration, sustained tangential contact and crossing a thin wall. The unchanged grounded samples and actual-player-height sweep still apply.

No collider is disabled or globally ignored. A failed candidate still returnsfalse; no position is assigned. `combatPaddingEscapeChecks` counts accepted geometric checks, not completed movements; limited tactics identify the tested contacts. Actual progress must be observed in frames.

## Checks and root gate

Current-runtime Roslyn compile and mutation audit passed. Parent080516 and predecessor checksums preserved. All64recorded sweeps reconciled; analytic wall-plane check predicts28safe outward cases and rejects36toward/tangent cases. `checks/geometry_cases.json` is analytic evidence, not a Unity physics replay.

Recommended before full trial: evaluate `probe_padding_egress.cs` in current Floor1. It only casts at the recorded failure point, without moving any object; returns physical start overlap, forward/reverse hits and allowed flags for16headings. Verify outward directions have a clear physical sweep and a reverse hit near the endpoint, while inward/tangent directions remain rejected. Then prepare a fresh bounded run using the latest valid successful080516checkpoint, never failed083635 or diagnostic082710.

Live acceptance requires real movement away from the contact, continued boss aim/fire and no renewed stationary failure, then native save and owner-state restoration. No successful campaign claim follows from compile alone.
