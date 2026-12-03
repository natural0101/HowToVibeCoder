# ENV-03 functional density — root integration only

Staging source patch, not visual acceptance. All five requested original screenshots were inspected with view_image: F2 entry/lounge, F3 trading, F4 polygraph/archive. Unity was not launched and live files were not edited.

## Changes

- F2: four hall waiting sofas preserve an approximately six-metre central spine; reception waiting table/sofa and printer; low storage/shelves against reception and lounge walls. Existing lounge rug removed. No new signs or decorative floor layers. Fill light becomes neutral and lower; down-facing task light gains contrast.
- F3: nine paired trading stations, compact PCs, file folders, and a wall-side printer/service cart. Existing terminal, fuse, hazard and desk positions remain. Source of the ceiling repetition was 156 copies of a CAD tile, each with a light and vent. These are merged meshes, verified from the GLB JSON; node-name hiding would not work. The patch instead uses the existing plain slab and actual original soffit material in unlit spans, retaining only 22 original fixture/vent tiles tied to work and circulation zones. No model file is modified.
- F4: adjacent cabinets turn scattered existing archive units into four banks per row; service cart/printer and polygraph records storage. Local ceilings at 3.35/3.45 m cover only polygraph/archive workrooms; the central arena, stairs and upper gallery retain full height. Task lights move below those ceilings. Main roof retains 12 fixture/vent tiles, with 6 additional local workroom fixture tiles.
- Upper-floor generic fill changes from point lights that glare at the ceiling to broad downward spots. Existing root-owned SceneShadowBudget is not changed. Its four-shadow-map policy remains authoritative; the new PolygraphTask is currently a non-shadowing light under that policy.

## Guards and integration

`python -X utf8 apply_manifest.py` is a dry-run. Root can use `--apply` to integrate all six Editor sources after reviewing `manifest.json`; all staged and original live source hashes must match first. The helper backs up and reads back writes. No source merge is forced if root changed an integration file.

Build F2/F3/F4 using their existing builders. `DepartmentEnvironmentFitoutBuilder` synchronizes transforms, records all original collider transforms/bounds/enabled/trigger states, and validates every new solid against actual old solids, other new solids and a 1.10 m station approach radius. It throws before scene saving on collision/approach failure and writes `Logs/environment-density/floorN.json` with the exact offending pair. Nothing is silently skipped. Review that report if generation fails; adjust the staged placement and regenerate rather than weakening checks.

After builds, repeat the five same-position captures and inspect them with view_image. Run affected F2 and upper-floor traversal checks and inspect real light/shadow output. New live pictures are required to judge visual quality; offline compile does not prove a 4/5 scene.

## Validation available here

Runtime/Editor Roslyn using the project's actual references; source hash dry-run; GLB material and geometry-bound inventory. No Unity, Player or build process was started by this agent.
