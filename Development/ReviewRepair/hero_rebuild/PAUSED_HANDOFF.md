# Paused by owner — 2026-12-01

No live project edits or Unity/Player control were performed by visual_cad. Root owns integration. Stop requested by owner; do not resume without instruction.

## Hero: incomplete, do not install

Current staged model: `Hero90s_Unity.glb`; source `build.py`, supporting `source.py`, `bootstrap.py`, `anatomy.blend`, `base.json`. Blender source `Hero90s_Tailored.blend`.

Latest build and affected-view renders completed successfully; `build.log` and `next_render.log`. Latest views personally inspected: `%TEMP%/teamon-codex-artifacts/vibecoder-hero-rebuild/face.png`, `pose_aim.png`. Back was rendered but latest back has not been personally re-inspected. Other full-set views are older and must be regenerated after acceptance.

Current result fixes red front collar crossbar, closes large black neck-side gaps, restores continuous visible tie and prevents flying coat hem. Head/identity retained. However arm-up pose still has pronounced wrinkling/distortion along underarm/chest and shoulder, so Hero is NOT accepted. White collar and broad red shoulder collar still need final aesthetic review. Tie top has a visible angular bend. Do not claim production completion.

Latest sleeve weights use analytic x/z blend in upper torso; below z1.13 use torso-versus-sleeve BVH distances to avoid coat-hem binding to arms. A previous attempt using x threshold at all heights caused flying hem, fixed in current build. Suggested next approach: proper shoulder topology/automatic heat weights for shell only, with existing lower-hem weights preserved; avoid further blind scalar smoothing.

`audit.json` is STALE from before latest collar edits. Re-run `audit.py` after completing geometry; current model has no final manifest/installer. Existing live Hero remains root's earlier weight-only package, not this geometric rebuild.

## Coffee: staged and accepted in Blender, not installed by this agent

Sibling `../coffee_materials/HANDOFF.md`, `manifest.json`, `install.py` (default dry-run), `prop_coffee_machine.glb`, `audit.json`, `build.py`, `render.py`.

Dry-run PASS. Geometry/UV/normals/nodes byte-identical to source, 49,630 tris, 16 materials, 3 embedded images, 1,817,560 bytes. Personally inspected 1920x1080 materials_full/close/back in `%TEMP%/teamon-codex-artifacts/vibecoder-coffee/`. Matte burgundy enamel, readable neutral metals, cream porcelain, warmer wood, no reflection LUT noise. Root has been sent install command and evidence. Actual Unity lighting acceptance remains root.

Do not use the old Hero-only installer in viewmodel_staging to install this rebuild. It points at superseded weight-only Hero.
