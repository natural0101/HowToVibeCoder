# Viktoria v5 — frozen full-quality source, partial visual pass

Editable source: `Viktoria_Tailored_Modular_v5.blend`. Rest GLB: `Viktoria_Tailored_Modular_v5.glb`. 29 separately editable meshes and 29 independent skinned GLBs in `modules/`, common 49-bone rig. Source scripts are preserved in `sources/`; their original working location is `hero_modular/` and they reference the earlier staged v4 source.

Root observed fresh v5 profile and deformation: rear hair seam fixed, silhouette preserved, collar narrower; axilla tears removed and shoulder deformation smooth. Face, torso and trousers rest geometry remain unchanged. This is partial acceptance only.

Exact root-pose CPU check: zero inverted garment triangles, zero sampled shirt protrusions, 1864 seam pairs with zero gap. Rest and posed GLB roundtrip maximum surface error both 3.754 micrometres. Blender exporter originally discarded weights <=1e-4; the package exporter overrides that constant only in its own process, preserving the original four skin influences without modifying the Blender installation or model.

Outstanding: small bright collar marks arise where jacket body and collar edges intersect/change front surface, not from visible shirt penetration. Runtime candidate needs optimization: source contains 636348 triangles (29-module breakdown in module_manifest.json). Preserve this archive; optimize into a separate candidate, reduce the jacket as a sewn whole before re-partitioning, keep shared coordinates/weights/normals, and repeat profile/deform review. No Assets installation or runtime acceptance.

Worker performed no rendering, GPU work, Unity work or source Git writes. Root screenshots remain only in TEMP/teamon-codex-artifacts/vibecoder-viktoria-modular-v5-20261203/.
