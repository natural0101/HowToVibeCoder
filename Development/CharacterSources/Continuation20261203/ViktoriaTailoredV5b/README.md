# Viktoria tailored v5b source archive

Current status: **LOD0_CANDIDATE_DEFORM_PASS_UNITY_PENDING**.

Root reviewed the final v5b deformation view: the black neck tear is gone, the neck is smooth and shoulder/sleeve seams remain intact. `ACCEPTANCE_RECEIPT.json` binds that observation to the exact TEMP image and LOD0 blend/GLB hashes. The image was reopened by the worker and is not copied into Git. This is a candidate review, not Unity, standalone or owner acceptance of the game.

- `Candidate/`: three editable blends, three combined GLBs, 29 independent LOD0 module GLBs, CPU neck/garment/roundtrip receipts and source snapshots. LOD0/1/2 contain 111596/69577/47671 triangles, 29 meshes and one common 49-bone rig.
- `FullQualitySource/`: immutable editable full-quality v5 and its export, modules, receipts and source snapshots. Its 636348 triangles are an editable source, not a runtime NPC budget.
- `Provenance/`: reduction builders, local elbow repair, common geometry helper, CPU runner and receipts from the rejected v5a predecessor. These receipts explain the correction; they do not authorize v5a installation.
- `COPY_MANIFEST.json`: exact source/destination hashes for all copied files. Copied historical HANDOFF/manifests retain their original bytes and pre-review statuses. The newer `ACCEPTANCE_RECEIPT.json` controls current acceptance scope.
- `RUNTIME_INSPECTION.json`: hashes of the live loading/scene sources and structural GLB inspection at archival time. `RUNTIME_INTEGRATION_PLAN.md` is a plan only.

Editable blends are preserved for direct geometry work. Python files are provenance snapshots: they reference the original staging hierarchy and earlier v1/v4/v5a inputs; this archive is not advertised as a standalone rebuild-from-scratch toolchain. Original staging remains intact. No `.blend1`, screenshots, credentials or caches are included.

The final neck correction keeps 5522 source neck vertices/weights exact and simplifies only above z1.565. Other geometry hashes remain identical to v5a. All v5b LODs have zero inverted neck/head triangles in the checked pose and zero coincident-neck posed gaps. All six rest/pose GLB roundtrips passed, with maximum drift below 3.8 micrometres. These are geometry/export checks, not animation or visual acceptance of far LODs.

LOD1/2 visual review remains open. Actual Unity collar-edge appearance, animation, materials, LOD transitions, performance, standalone and installer checks remain open. The combined candidate GLBs currently contain **no animations**; the live original contains `Idle`. Resolve that before runtime substitution.
