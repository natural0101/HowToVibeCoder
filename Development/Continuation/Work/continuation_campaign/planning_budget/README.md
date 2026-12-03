# Planning budget candidate — staged, not live accepted

Accepted-for-resume source remains the sibling `dynamic_navigation/BoundedCampaignInputDriver.cs` unchanged. This candidate is external QA only; never copy it into Assets or a release. Owning game scripts, scenes, AI, colliders and saves were not modified.

## Observed cause

Successful run `20261203_074627` spent six full ~11829-cell plans on the same `BugFrog_Hotfix8Dollar`. BFS already yielded every120cells, so this was wasted campaign time, not evidence of a multi-second synchronous Plan call. The3510.781ms maximum was frame2/MainMenu/planning0;1258.335ms was frame8/MainMenu/planning0. Largest planning-flag frame was56.001ms. The flag is not an isolated CPU profiler.

## Candidate behavior

- Search checks a4ms measured work budget across all Plan calls advanced in the same driver Update,120expanded nodes or900neighbor visits; whichever is reached first yields. Checks occur inside the neighbor loop. Single Physics calls, initialization and path reconstruction are indivisible, so4ms is a cooperative target, not a hard real-time guarantee.
- Per-plan evidence records target, outcome, expanded cells, neighbor visits, yielded slices, measured work, maximum slice and elapsed wall time. `maxPlanWorkPerFrameMs` adds completed slices in the same Update. Stopwatch measures wall duration while search executes; it excludes coroutine yields, but includes GC/OS scheduling. It is not hardware CPU-cycle profiling.
- Replaceable frogs only: two navigation attempts; each search stops at1800cells or1.8s;5s navigation deadline is checked between waypoints. Existing bounded defense/recovery may exceed that deadline. Failed candidate gets12s retry cooldown, allowing another interactable live frog to be selected.
- CatchBatch retains the full required pocket count and180s deadline. Only a native E interaction with actual pocket-count increase succeeds. Stations and quest progression retain strict Use and normal8/12 navigation attempts. Hazard checks and capsule/floor queries remain identical. No occupancy cache risks stale moving NPCs.
- Checkpoint interruption finalizes active plan evidence and clears its planning flag. Original25–100s segment and+18s hard driver deadline remain unchanged.

## Checks

`python check_staging.py` passed current-runtime Roslyn compilation, forbidden-mutation audit, exact accepted-source hash preservation, checkpoint provenance and byte-for-byte unchanged strict Use/Equip and collision/hazard helpers. No Unity launched. CPU compiler2threads/120s cap. See `checks_receipt.json`, `checks/compile.log`, `navigation.diff`, `patch_manifest.json`.

## Root-only live gate

Latest legitimate parent: `%TEMP%/teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_074627/campaign-input-report.json`, cash295, checkpoint SHA897bb22c69fd738715e98242480126b5867c67e693cd70408980bdaa734922e2.

Use the existing approved state snapshot + live_editor.py workflow. Run this directory's `prepare_segment.py --previous-report <above> --seconds75 --install-checkpoint` only after snapshot, then evaluate its emitted launch.cs in the bounded root Editor. Verify native Continue match,0initialPlayCallbacks,0unexpectedDisplacements, genuine cash/progression, plan metrics/outcomes, another frog selected after any defer, successful native pause/save and exact owner state restoration. A run with zero deferrals verifies ordinary catches only; do not claim the fallback observed. Inspect fresh screenshot. Preserve accepted dynamic_navigation until this gate passes.

Do not treat CPU compilation or these checks as campaign, standalone, timing or visual acceptance.
