# ENV03 staged security wall module and glass-frame diagnosis

Status: CPU geometry/source validation complete. No Unity, Play, renderer or GPU job launched. Root visual acceptance remains pending; do not treat these assets as visually accepted or as a completed environment fix.

## Observed diagnosis

Personally viewed `interior-fill-v5/Floor4_Security/f4_entry.png`, `f4_polygraph.png`, `f4_archive.png` at1080p. Reduced ambient still leaves a flat pale ceiling and giant uninterrupted wall backs. Archive furniture is clear, but room surfaces carry little construction detail. Polygraph retains the same dark triangular frame-top defect seen in F2 entry.

Current `f4wall` source has four1.965m ×2.35m ceramic face panels on a plain4m ×4.8m backing. It is one-sided. Perimeter instances stretch Y by1.5, creating3.525m-high panels. Corridor partitions expose the plain backing to the player. Most ceiling cells replace the service slab with `f2_ceiling_plain` scaled to4m ×4m; plain spans have no assembly joints. Lighting cannot supply missing construction. This wall prototype addresses only the wall component; ceiling remains open work after module review.

## One repeatable wall module

`Assets/Models/Floor4_CAD/f4_wall.glb` is a staged alternative, not installed. Both sides have replaceable roughly1m cassettes with18mm vertical /20mm horizontal fixing joints. A continuous protective plinth, top closure and edge profiles explain how the assembly terminates. Face sheets use a subdued grey-blue PBR material (metallic0.08, roughness0.60); folded profiles use satin metal. No decals, labels, random scratches, decorative bolts or noise layer. Backing/top/end surfaces stop at physical joints to avoid introducing another coplanar-overlap defect.

The original external envelope is preserved to7.45e-9m: X±2m, Unity Y0..4.8m, depth-0.1..0.1975m. Existing bounds-based colliders therefore retain their shape when rebuilt. No scene placement, collider, route, stair, station, lift, portal or lighting code changes. Mesh:4104tri versus1128 before, three material slots versus two. This is a prototype cost increase; profile before applying it to every wall. UV1, zero non-manifold edges, material backface culling enabled. `wall_face_audit.json` finds no positive-area same-facing coplanar axis-aligned face overlaps in34 plane groups.

`source_patches.json` contains exact guarded changes for the native generators. Complete staged generator copies and diffs are provided. The native `f4wall` reuses only the backing material `Gunmetal anodized`, preserving `DepartmentWallMaterialBuilder` slot lookup. Cassettes use a separate `Security cassette powdercoat`; shared `white` is neither reused nor mutated. Fresh CPU verification snapshots shared `white` and `black` before and after the wall builder and confirms exact equality in `shared_material_isolation_receipt.json`. An independent CPU rebuild from this staged native function reproduces material JSON, position/normal/index buffers and UV values exactly; see `source_rebuild_comparison.json`. Wall source patch is not applied to project. Glass patches are marked `already_applied` and should not be reapplied.

## Glass-frame defect: real overlap fixed, distinct from photographed F4 triangle

F2 `glazing`:4m-long transoms run through full-height mullions; both have exactly0.13m depth. F3 `cage` (also used by F4 polygraph):3m-long crossbars run through posts with the same0.13m depth. At every corner, separate front/back triangles occupy the same plane. This is a concrete z-fighting source at the observed frame tops, independent of ambient intensity.

The audit reads the real installed GLB buffers and clips coplanar frame triangles against each other. Each model has24 positive-area overlapping triangle pairs at depth±0.065m. Staged replacements shorten only horizontal crossbars to butt against the inner post faces: F2width3.88m, F3width2.88m. Same audit:24→0 in each. Glass dimensions, transparency, PBR/emission material JSON, primitive counts, triangle counts and outer bounds remain exact. F2mesh940tri; F3mesh1316tri. Zero non-manifold edges and UV1 remain.

Root integrated the glass source/GLBs. Live F4 A/B showed the photographed triangle remained, even with shadows disabled. These glass fixes remove real overlaps but do not close that screenshot defect. CPU projection subsequently identified the nearest screen-right post as `f4_room_header`: upright and lintel share the same end plane and overlap vertically. Its projected overlap matches the visible triangle at x1280..1343, y21..143 in the1920x1080 capture. `portal_fix/manifest.json` and the staged header shorten the upright to the lintel underside; coplanar overlap pairs8→0, exact bounds/materials and752tri retained. Root is conducting its separate live A/B. Do not conflate this header diagnosis with F2 portal acceptance.

## Root-only bounded acceptance

1. Import an isolated alternative wall asset for one matching corridor/perimeter exemplar; preserve its transform and collider snapshot. View front, back, end and top under current lighting, with no global wall swap first.
2. Compare entry camera with original, inspect physical seams at player height, confirm no floating sheets/coplanar shimmer. Check static batching/material count and frame time before multiplying the prototype.
3. Header A/B: same F4polygraph pose, look at nearest post/lintel joint and move view slightly to detect shimmer. Keep actual materials/light unchanged. The separate F2 portal fix requires its own live acceptance.
4. Ceiling is not fixed by this module. Address it only after this repeatable construction language is accepted.

CPU launcher uses Blender background/factory-startup, threads2, python-exit-code1 and subprocess hard timeout120s. Latest main geometry build took2.11s; native source reproduction took2.23s. Neither script calls render. Latest face audit:34 plane groups,0positive-area coplanar overlaps; cassette wall remains4104tri, UV1,0non-manifold edges,3material slots. Visual/performance acceptance remains root-owned.
