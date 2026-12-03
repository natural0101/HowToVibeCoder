# Root install and rollback: hero V6

Staging only. Root accepted fresh source27 CPU front and minus45_right images: longitudinal neck bands removed, shape and collar preserved. Exact image paths/hashes are in Source/root_scoped_review.json. Source render acceptance is not Unity, standalone or whole-character acceptance.

## Change scope

Only canonical neutral model and profile modelSha256 change. Verified exported triangle corners retain exact positions, UVs, weights, materials, texture bytes and rig. Other 32 modules, all 49 bones, grip/profile values and production C# match installed V5. Upper head normals above 1.525 m remain exact. Source has separate normal fans on the hidden planar bottom cap (220 sharp-normal flags); there is no geometry/topology change. Pocket/cuff findings remain open.

Exact previously verified source27 analysis GLB is promoted by byte-preserving copy. No inference, re-export, runtime posed bake or mesh regeneration occurs during packaging. QA inherits QA1 wardrobe identity checks and QA2 explicit geometric-normal normalization. Diagnostic code is transient, never production.

## Preflight and installation

From hero_modular: `python hero_runtime_v6/install_root.py preflight` is read-only. It checks every frozen file, exact installed V5 payload, preserved code/GUID files and registry baseline.

Only root, after current menu/installer acceptance finishes and target Unity is closed:

`python hero_runtime_v6/install_root.py install --root-authorized`

Installer atomically replaces model/config with paired rollback on failure. No runtime source, GUID, scene or registry writes. Keep current Windows build intact until root deliberately builds again. Worker must never run install/rollback or launch Unity.

## Imported runtime acceptance

Root snapshots saves/preferences, uses existing bounded private-desktop launcher (20 FPS, 180 seconds, Job Object), and verifies exact restore after each exit. Each phase needs a fresh run ID. Wrappers attach only and never extend/launch Editor.

`python hero_runtime_v6/run_review_phase.py hardware --run-id hero-v6-hardware-live01`

Hardware phase refreshes registry in Edit Mode and records its post-hash. Then in separate bounded sessions:

`python hero_runtime_v6/run_review_phase.py neck --run-id hero-v6-neck-live01`

`python hero_runtime_v6/run_review_phase.py wardrobe --run-id hero-v6-wardrobe-live01`

`python hero_runtime_v6/run_review_phase.py runtime --run-id hero-v6-runtime-live01`

Neck/wardrobe wait 6 advancing frames; runtime waits 18. Actual rendered neck masks, viewport/material/identity/rig/grip checks and frame guards remain. Root views each applicable color and mask. Neck diagnostic records zero normals, unit checks and minimum accumulated area magnitude. All seven snippets CPU compile; no worker Editor execution. Live imported visuals, exact Windows EXE and installer remain root gates.

## Rollback

Only root, with target Unity closed:

`python hero_runtime_v6/install_root.py rollback --root-authorized`

Accepts exact V5/V6 payload bytes only; refuses foreign code/GUID/payload changes. Restores original model/config from root_rollback. Registry is restored only if changed bytes match this package's tracked successful refresh post-hash; any untracked change blocks for inspection. No files are deleted. Root reimports and verifies V5 after rollback.

Offline installer tests use synthetic files only. Source generator is preserved for traceability and retains its original staging sibling paths; do not execute it against this frozen package. Editable source blend is self-contained with packed textures.
