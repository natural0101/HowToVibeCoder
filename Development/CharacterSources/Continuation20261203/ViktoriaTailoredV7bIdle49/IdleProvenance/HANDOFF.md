# Viktoria v5b Idle49 v1 — staged CPU pass, root/Unity pending

Each LOD has separate `Viktoria_LOD#_Neutral.blend/.glb` and `Viktoria_LOD#_Idle.blend/.glb`. Neutral GLBs are byte-identical to the reviewed v5b candidate exports. Animated exports have exactly the same mesh attributes, indices and material definitions as their neutral counterparts; only the animation-bearing document differs. Do not treat this as new geometry or overwrite the frozen source archive.

The live original Viktoria had a 3-second, 24-FPS Idle on 22 bones. The v5b blend instead retained an independently authored 2.5-second Chest-only action, and its GLB exporter disabled animations. This candidate replaces that simplified action with the canonical 3-second motion deltas on the 49-bone common rig. Canonical constant first-frame arm offsets are removed to preserve the accepted neutral posture. Each rotation delta is conjugated from original bone rest axes through armature space into the new bone rest axes. No hand/finger, root or leg motion is invented. Twelve named upper-body bones move; maximum canonical delta ranges from .40 degrees in hands to 1.30 degrees in the neck. Mapping matrix error is below 2.4e-7. The clip is named `Idle` in every animated GLB, lasts exactly 3 seconds and closes on the original neutral pose.

CPU diagnostics cover frames 1/10/19/28/37/46/55/64/73 for all three LODs. Invalid weights, seam-weight mismatches, inverted triangles and shared seam gaps: zero. Loop vertex gap: zero. Foot numerical motion is below .024 micrometres. Export/import posed-vertex correspondence error is below 1.83 micrometres; animation joint-delta matrix error below 8.5e-7. Each export retains 29 meshes, 49 bones and all original module geometry/materials.

Diagnostic precision is explicit: initial invented thresholds of 2 micrometres for rest vertices and 2e-5 for absolute skinning matrices rejected pre-existing static import noise (rest 4.42 micrometres, absolute matrix 2.34e-5, constant at every phase). The final check uses the existing roundtrip vertex gate of 20 micrometres and the existing Unity NativeLod matrix tolerance of .0002, while independently testing newly introduced animation delta below 2e-5 and binary identity of the complete neutral/animated geometry. The original strict-test reports remain in `diagnostic_history/`; no geometry was changed to satisfy a metric.

Sources and exact canonical sample/mapping receipts accompany the package. `idle_retarget_manifest.json`, `idle_lod#_diagnostics.json` and `neutral_animation_binary_check.json` provide the checks. The original canonical GLB and all source/archive geometry remain untouched. No Assets writes, Unity runs or worker rendering occurred.

Root review launcher, one view per invocation:

`python hero_modular/run_root_viktoria_idle49_review.py 0 19 modular_front`

LOD accepts 0/1/2, frame accepts the nine checked phases, view accepts modular_front/modular_profile/modular_full. CPU 2 threads, 8 samples, 90 seconds; screenshots only in TEMP. Source is the established v5b review setup. The launcher is prepared, not run by the worker.

Remaining gates: fresh root visual review of the animated candidate; far-LOD visuals; Unity import/Idle bindings/materials/single-master-rig LOD assembly; briefing/evidence/verdict interactions; exact standalone and performance. Existing archived neutral integration plan describes the scene-baked loading path. Never install a neutral export as the final animated NPC. Do not automatically copy this staged package into Assets.
