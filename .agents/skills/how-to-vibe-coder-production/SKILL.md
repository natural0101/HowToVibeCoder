---
name: how-to-vibe-coder-production
description: Continue How to Vibe Coder Unity production work, preserve its approved visual canon, control local GPU load, repair generated assets and verify the actual game before acceptance. Use for this game's art, gameplay, UI, asset generation and release preparation, not unrelated Unity projects.
---

# How to Vibe Coder production

Use the installed `unity:using-unity` skill for the relevant Unity operation. This skill adds the owner's project-specific constraints and proven workflow.

## Restore context before work

Read the repository `AGENTS.md`, `Development/Continuation/HANDOFF.md` and the latest owner request. Recheck Git status, active processes and source files. A historical acceptance record is not proof of the current executable. The broad goal covers four floors, characters, grips, office props/signage, light/UI, gameplay regressions, Windows build and installer. Do not redefine it as a compile-only or one-room task.

Locations currently used (verify before writes):
- Unity repo: `C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity`.
- Task staging: `D:/Codex/2026-11-30/x20/work` (parent x20 is NOT the Git repo).
- Original independent review: `D:/Codex/2026-11-30/x20/outputs/independent_review/review_20261201_0215`.
- Older Raylib/source checkout: sibling `HowToVibeCoder`; do not overwrite Unity history with it.

## Owner's quality compass

Preserve the accepted main menu, F1 art-deco, CAD monitors and titanium mech. The owner separately authorized redesigning the bottom weapon hotbar; that does not authorize rolling the main menu back. Preserve floor identities while giving them consistent execution quality. Empty rooms need purposeful office use, materials and coherent layout, not more polygon count, identical plants or random clutter. Office labels must be physical signs integrated with their supports, not floating UI quads. Use the actual owner's screenshot before choosing a reference. Taxelle 2025 is an approved F2 reception reference.

Work from source generators where practical and preserve the editable model. Fix weights/topology/UV/materials at the cause; do not hide broken geometry with double-sided rendering, deleted anatomy or arbitrary scaling. Geometry metrics and successful import are prerequisites, not visual acceptance.

Use `references/resources-and-tools.md` before launching Unity, Blender, builds or Colab. Use `references/asset-repair.md` for generated meshes, character rigs, LODs and materials.

## Acceptance loop

1. Reproduce the actual defect and keep a rollback copy.
2. Apply the smallest coherent source correction, without sacrificing the requested visual end state.
3. Compile/check geometry as appropriate. Separate candidate, imported, visually reviewed, installed, standalone-verified and owner-accepted states.
4. After the LAST visual edit, capture fresh pixels and open them with `view_image`. Compare the owner's angle and a revealing close-up/profile/pose. UI requires 1080p and 720p plus affected interaction states.
5. Check affected gameplay and console in a bounded session; then verify the exact built Windows executable before claiming product readiness. Installer and campaign acceptance are distinct gates.
6. Preserve evidence and unresolved findings honestly. Two failed approaches call for a different diagnosis, not an unbounded retry of the same operation.

Original review has 28 findings. Read `findings.json`, `asset_matrix.csv` and `repair_plan.md`; do not close IDs from recollection or an unrelated screenshot. Final campaign completion, boss transitions/healing, localization, rig deformation, VRAM and standalone performance remain separate requirements.

## Collaboration and delivery

Owner authorized parallel subagents. Split by files and task domains; a single root owns Unity/live review/build execution. Workers use bounded CPU jobs and never start another Editor or local GPU job. Reuse an existing cloud process; a timeout or quiet log is not proof it stopped.

Git source synchronization was authorized on the development branch. Verify remote and local HEAD; no force push, main protection bypass, Steam upload or GitHub release. Keep raw/rejected candidates outside `Assets`, without deleting their editable sources. Do not commit credentials, session cookies, saves, caches or QA preference snapshots.

Pause/stop means stop goal work and arrange verified worker/process handoff. New-thread continuation must have an explicit owner request, a concrete handoff and a single writer. Do not resume a paused goal from an old note alone.

Communicate briefly in Russian. Report concrete outcomes and limits without internal dumps. Do not call a generated model ready just because a file exists.
