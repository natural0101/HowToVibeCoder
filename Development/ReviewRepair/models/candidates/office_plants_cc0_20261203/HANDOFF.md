# Three distinct office plants

Source assets are Poly Haven CC0-1.0; license page saved as license_source.html. Exact authors, URLs and downloaded-file MD5s are in each attribution.json. All 18 downloaded source files matched the publisher's MD5.

| Asset | Species / role | Height | LOD0 / LOD1 / LOD2 triangles |
| --- | --- | --- | --- |
| potted_plant_04 | Zebra Haworthia, desktop ceramic planter | 0.267 m | 7549 / 4904 / 3018 |
| calathea_orbifolia_01 | Broad round striped foliage, low warm clay planter | 0.521 m | 3968 / 2761 / 1899 |
| pachira_aquatica_01 | Small tree with palmate foliage, tall stone-grey planter | 1.074 m | 5613 / 3829 / 2556 |

Each directory contains a standalone single-plant master .blend, three .glb LOD files and original 1K glTF source/textures. Calathea and Pachira each use source variant b; other source variants are retained in source files but excluded from exports. New simple ceramic planters and soil are our own meshes. Haworthia retains its scanned planter; scan ground object removed. Origins rest at floor z=0 (glTF Y-up export).

All nine GLBs parsed, embedded textures present, two-sided plant materials retained, Calathea alpha MASK retained. Structural results in structural_check.json. Blender ran CPU-only with 2 threads, no rendering or baking; no Unity edits/imports made.

Required next gate: inspect all three plants in the actual game scene, including close leaves, pot/soil intersections and distance LOD transitions. Geometry counts are not visual approval. Keep separate species rather than recoloring one cloned plant.

## Geometry-only distance LODs

Use the six `*_LOD1_geometry.glb` / `*_LOD2_geometry.glb` files for import without duplicate textures. They preserve all original non-image bufferViews byte-for-byte, primitive material indices and material names. They contain zero images/textures and are 64–153 KB each. Reuse the LOD0 materials by name **within each plant species**: the generic `MatteCeramic` and `DarkSoil` names are shared across species, but planter colors differ. Check report: geometry_lod_check.json. Full textured distance GLBs remain as standalone fallbacks.
