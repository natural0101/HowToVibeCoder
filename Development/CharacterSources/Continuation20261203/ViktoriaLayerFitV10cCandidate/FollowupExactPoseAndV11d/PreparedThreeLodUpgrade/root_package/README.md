# V11d scoped upgrade — root execution only

Status: production payload prepared; far-LOD visual review and live strict preflight still required. Installed files remain V7b/Time0. No Unity or Assets mutation was performed by the worker.

The package replaces only the three existing GLB files in place. All twelve owning files are hash guarded and backed up. It preserves the scene, all metas/GUIDs, the existing 87 renderers and common 49-bone rig, fifteen shared materials, native three-second looping Idle and controller. Reimport must preserve mesh subasset identities. No scene save, scene rebuild, material exception, native-cache unload or in-Editor rollback is used.

## Evidence and limits

- LOD0 collar extreme, hem midpoint and full silhouette: root and worker opened fresh PNGs, scoped PASS. Append-only receipt archived under `ScopedLod0VisualAcceptance`.
- LOD1/2: six shirt poses per LOD pass, source faces/weights/materials/topology preserved, 26 unaffected source modules exact to V10c; 20 unaffected export modules exact to corresponding V7b. Idle and neutral geometry/materials/binds exact. Both embedded images exact to installed V7b in all three GLBs.
- Exact captured Unity matrices show zero shirt inversions. Two pre-existing extreme sleeve inversions persist: LOD1 right triangle5483 (9.40mm² posed), LOD2 left triangle1802 (1.57mm²). Their triangle positions/joints/weights are byte-identical across V7b, V10c and V11d. Idle midpoint has neither. These are separately open defects, not hidden passes.
- Dark mottled neck skin remains separately unaccepted; no skin changes.
- Offline Roslyn passes. Five rollback decision tests pass using fake project data only. Actual importer stability, installed pixels, natural LOD switching and standalone require root execution.

## Root steps

1. In two separate bounded owned sessions, run `../viktoria_hem_collar_review/run_v11d_lod1_preview_phase.py` and `run_v11d_lod2_preview_phase.py`. Each defaults to three views, 75-second phase. Open all PNGs with view_image. These are transient candidates, not installed assets.
2. With the single clean Floor4_Security scene in stable Edit Mode, evaluate `preflight.cs`. It is read-only and writes its receipt outside Assets. A dirty-asset result must be diagnosed; no automatic reimport/discard exception is allowed. `STRICT_PREFLIGHT_PASS_NO_WRITES` is required.
3. Snapshot current preferences/saves with the existing QA tool. Start `python run_root_editor.py --allow-root-install` from this package using the normal background shell session. This wraps only the approved 180-second live_editor.py and performs mandatory closed-Editor recovery afterward. Do not launch an independent Editor or bypass this recovery wrapper for installation.
4. Inside that owned session, invoke `run_install_phase.py` through the existing root bounded phase helper. It opens only a clean scene, then runs the synchronous installer (60-second evaluator timeout). Root helper schedules graceful Editor exit while auto-tick remains enabled. Inspect both launcher exact-settings-restore evidence and `root-wrapper-result.json` in the transaction backup.
5. Any partial install, exception or post-exit file drift triggers restore of the exact twelve owning files only after Unity exits. Backups preserve the post-exit failed files. No Unity process may still be active. A failed restore gate is a real stop, not an accepted upgrade.
6. After verified installation, the package provides `run_installed_lod0_review.py`, `run_installed_lod1_review.py`, `run_installed_lod2_review.py`; each captures three real installed views in one bounded session with exact GLB hashes. These do not patch meshes. Inspect fresh pixels. Natural LOD switching and standalone acceptance remain separate root checks.

Do not rerun the old V4 first-install package; its preconditions and one-material normalization exception no longer apply.
