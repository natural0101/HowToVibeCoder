# Clean chair v9 — ready for root Unity visual trial

## Deliverable

Use only `office_boucle_chair_LOD0.glb`, `office_boucle_chair_LOD1.glb`, `office_boucle_chair_LOD2.glb` from this directory. They are packaged candidates, not installed or owner accepted.

| LOD | Triangles | Albedo | Bytes |
| --- | ---: | --- | ---: |
| 0 | 27956 | 2048x2048 | 2346320 |
| 1 | 19499 | 1024x1024 | 1070624 |
| 2 | 11642 | 1024x1024 | 798760 |

Height .874m, groundY0, centeredXZ; input glTF orientation retained. Dielectric cloth metal0/rough.88, doubleSided=false. Each LOD has its own UV atlas/material; never share LOD0 material across these meshes. Combined package4215704bytes.

## Checked

- Source decoded checkpoint reused,665020472bytes; no repeat inference or oldPID signal.
- Current runtime NVIDIA L4/23034MiB. Remesh capped at512 while original attribute grid retained. Peak torch reserved4.14GiB, no OOM.
- Original upstream remesh branch lacked cleanup. V9 does staged simplify, exact coincident vertex weld, duplicate/degenerate removal, non-manifold splitting, small-hole filling, orientation unification BEFORE fresh UV/bake.
- CuMesh `remove_faces` docstring was misleading: v8 kept the marked invalid faces. V9 explicitly initializes with `f[~invalid]` and verifies face count. V8 produced no candidate.
- CPU verification passed all three final GLBs: finite positions/normals/UVs, valid indices, no degenerate triangles, exact UV/normal/index preservation during scale+translation/JPEG packaging; size, material and texture checks passed. `FINAL_CHECK.json` and `package_report.json` contain hashes.
- Fresh four-angle texture+clay cloud previews for ALL3LODs opened through view_image. Former large UV black patches and upper-edge chips absent. LOD1/2 retain the expected coarser surface; renderer uses flat face normals, so Unity smooth-normal shading still requires root inspection.
- Not a watertight/manifold acceptance: exact/quantized weld diagnostics still show boundary edges and a few non-manifold joins; values in `topology.json`. No visible holes found in reviewed angles. Do not equate geometry metrics with in-game acceptance.

## State

All final cloud exporters/renderers terminal; final probe L4 memory3MiB, utilization0%, no matching processes. Root notified Unity window is free. No more cloud jobs will start automatically.

No Assets, scenes or repo sources changed by this worker. Root must copy desired candidates, import with per-LOD materials, inspect exact Unity close/mid/distant views and real lighting, and only then save scene. Existing CAD chairs remain untouched.

## Reproduction

Workspace parent contains `export_clean_v9.py` (cloud-only exporter), `render_clean_v9.py` (cloud diagnostic renderer); colab parent contains `launch_clean_v9.py`, `launch_remaining_v9.py`, `package_clean_chair_v9.py`, `verify_clean_chair_v9.py`, `status_clean_v9.py`. Existing outputs are frozen; launchers refuse overwrite. Earlier candidates retained separately.
