# Viktoria optimized v5b — protected neck, root visual gate pending

This separate candidate supersedes v5a, whose root deformation image revealed a true neck triangle inversion. Do not install v5a.

| Candidate | Triangles | Combined GLB bytes |
|---|---:|---:|
| LOD0 | 111596 | 4633984 |
| LOD1 | 69577 | 3193688 |
| LOD2 | 47671 | 2526332 |

Each level has editable `Viktoria_LOD#.blend`, combined `Viktoria_LOD#.glb`, 29 independent skinned meshes and the same 49-bone rig. Separate LOD0 module GLBs are in `modules_lod0/`. The source v5 archive remains immutable. No Unity Assets changes.

Only the head reduction changed relative to v5a. It now protects the source neck: 5522 vertices below z1.555 have exact source positions and weights, with simplification restricted to vertices above z1.565. No facial re-sculpt, hair or garment rest-geometry changes. All other mesh geometry hashes match v5a. The 25 camera rays at the reported neck defect now reproduce full-v5 hit positions/normals exactly; all levels have zero inverted head/neck triangles and zero coincident-neck posed gaps. See neck_diagnosis.json and neck_repair_manifest.json.

The v5a garment seam/pose checks remain applicable because those meshes and weights were not modified: zero inverted upper-garment triangles, zero sampled shirt protrusions, identical seam weights. Structural and source-deviation checks were rerun for the changed head at each level. LOD0 head maximum source deviation is0.1263mm; far LOD1/2 can reach1.18mm and need distance-appropriate visual review. Hair cap stays exact on all levels.

Combined GLB rest and root-pose roundtrip passed: maxima3.754/3.636/3.615 micrometres for LOD0/1/2. All source UV layers/materials survive; no new atlas or rebake. Common material reuse remains compatible with original UVs.

Root review command, one view per invocation: `hero_modular/run_root_viktoria_v5b_lod0_review.py modular_deform`, and profile/full as needed. Equivalent v5b_lod1/v5b_lod2 launchers exist. Evidence goes only to TEMP/teamon-codex-artifacts/vibecoder-viktoria-lod#-v5b-20261203/.

Still open: fresh visual acceptance after this last head-reduction correction; small jacket/collar step-edge highlights if visible in actual Unity view; runtime LOD transitions/frame cost, standalone and installer acceptance. No worker render/GPU/Unity actions. Sources here are provenance copies; original runnable directory is `D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/`.
