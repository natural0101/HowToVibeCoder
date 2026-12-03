# External input tactics revision

Ready script: `launch-full-run.cs`. Prepared output: `run_20261201_034424`.

Root launch from project after fresh F1 Main Menu: `unity command script eval --file D:/Codex/2026-11-30/x20/work/review_repair/qa_tactics/launch-full-run.cs --timeout 30`. This agent did not launch Unity or modify runtime, scenes, previous driver or GameUIManager.

Evidence for the revision: previous run spent all74 seconds farming with zero shots. Initial coffee charges were consumed at40.32/48.09s; HP then fell72->60->48->36->26->16->4->0 without a refill. $425 remained unspent because the old economy loop deferred all weapons until the complete1370 bundle.

## Changed behavior

- The real coffee station is used immediately after the Veronika introduction and again before each collecting attempt when HP<86 or fewer than two charges remain. H is ordinary injected keyboard input at HP<79 during field work; no health/charge writes.
- After buying the net, the driver physically visits and activates the MacBook bait desk. G renews actual bait when its timer is low, and the desk refills actual stock when exhausted. Ordinary staff can naturally de-escalate; enforcers/guru retain their original rules.
- Soldering iron is bought as soon as90 is earned; Uzi as soon as280 is available afterwards. Keycard comes after the two weapons. All purchases use real shop mouse clicks and actual catalog prices.
- Nearby visible Combat-state employees interrupt navigation at waypoint boundaries. The driver uses real belt/solder/Uzi selection, physical approach, aim and fire. Semi-auto melee uses separate mouse presses every0.55s; Uzi holds fire and reloads through R. Strafing uses keyboard motion only where capsule casts and floor rays permit it. Cleared targets are observed through actual NPC state; no NPC state or damage calls.
- Routes replan after defensive movement. Frog choice penalizes nearby active enemies. Existing authored stairs, boss tactics, floor sequence, UI gates and pause behavior are retained.
- New evidence fields: `defensiveShots`, `coffeeRefills`, `baitUses`, and timestamped `tactics`. A death/timeout still fails the run; no silent restart or fixture recovery.

Static mutation audit PASS; Runtime+Editor offline Roslyn PASS against current project sources. This is preflight, not a claimed campaign pass. Root should inspect actual input reports and complete the real run.
