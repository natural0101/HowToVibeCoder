# Asset-specific lessons

## Generated furniture and plants

- Build separate chair, counter, table, arch and lamp assets; don't ask a single-image 3D model to reconstruct an entire office.
- Preserve raw cloud output and receipts outside `Assets`. A 230k-triangle, 46 MB chair is an editable source, not a game-ready model.
- TRELLIS can assign near-metallic ORM values to cloth. Check actual B metallic/G roughness channels over occupied UV areas, plus glTF factors; don't diagnose by appearance alone. The raw cloud chair's fabric metallic mean was about 0.945, so making that fabric dielectric was justified.
- Do not multiply a colored albedo by the same colored factor twice. Check exported GLB JSON and embedded image pixels before changing tint. Dark plant leaves were NOT a metallic-factor bug: root live readback showed metallicFactor=0 and the correct ORM maps; weak scene light was a separate issue.
- Unconstrained decimation of a densely packed generated UV atlas can sample black padding and create visible torn-looking patches. Clearing custom normals alone did not repair the chair. Prefer simplifying the geometry BEFORE unwrap/bake from the retained decoded representation. A 4k remesh with transferred UVs failed visibly; don't meet a triangle target at the expense of texture continuity.
- Compare winding, face/vertex normals, degenerate triangles, non-manifold edges, silhouette and UV continuity, then inspect actual Unity pixels. A flat-face cloud renderer cannot by itself prove imported smooth-normal shading.
- LODs can share LOD0 materials ONLY when their UVs still address the SAME atlas. Geometry-only distant GLBs work for preserved UVs; independently unwrapped/baked LODs require their own compact atlas or a real reprojection onto a shared UV space. Never force one material just to reduce a VRAM metric.
- Material-name reuse must be scoped per species. Calathea and Pachira both contain `MatteCeramic` and `DarkSoil` but have different pots.
- Poly Haven CC0 sources were acquired for Haworthia, Calathea and Pachira; attribution, publisher hashes and source URLs are preserved in Development. Check foliage alpha/double-sided settings, pot/soil intersections, smooth pot normals and actual placement; a desktop plant initially intersected the shelf above it.

## Physical office detail

Taxelle felt arch originally had narrow steep grooves that became dashed black artifacts at gameplay distance. Neither disabling shadow casting nor moving it away from the wall fixed it. Wider shallow grooves (60mm pitch, 18mm width, 1.6mm depth) and no tangent normal map removed the artifact in the reviewed view. Don't replace this evidence with a generic shadow diagnosis.

The reception seating was outside its spot light's cone. Its nearest existing fill had intensity0.35. Changing only that existing fill to neutral1.2/range8/no shadows made the new fabric readable, without adding lights. Check actual light cones before globally changing exposure or whitening correct materials.

Keep functional stations, named NPCs, door portals, collision envelopes and interaction targets when replacing visuals. Physical signs, monitors, folders and pots must actually rest on the new supporting surface.

## Characters and hands

MPFB selection groups such as `body`, `Left`, `Right`, `fingernails` were incorrectly treated as hand deform weights in the hero pipeline. Only actual deform groups should transfer. Finger correction must rotate anatomical chains; don't warp the gun, hide hands or accept one good camera angle.

Shotgun v5 is a staged complete pose with exporter-derived quaternion deltas and roundtrip metrics, NOT finished runtime IK. Inspect left/right front closeups, wrist/forearm alignment, rest pose and animation. Static posed GLB must not replace a skeletal character. Uzi grip needs its own review.

Viktoria v2 helmet/profile and v3 sharp ear-edge teeth were rejected. V4 changed208 hair-edge vertices and has CPU evidence; it still needs fresh front and profile visual review.

## UI and behavioral checks

The accepted-in-Editor weapon dock uses ordinary cached nine-slice uGUI sprites, not an expensive blur/refraction pass. Don't call it a full Liquid Glass implementation. Preserve five-slot ownership, empty-slot selection, carrying/bare-hands suppression and hidden price labels. Check 1080/720, pause/reentry and actual backgrounds after the last edit.

Employee route bug: route advance radius0.12m conflicted with generic combat Move stop radius0.20m. Exact bounded waypoint motion fixed it; combat movement remained unchanged. CPU tests alone initially missed the live stall. Root observed reaching the reception, glass LOS=false, doorway LOS=true and pause freeze. Return destination completion and fresh player-build checks are separate evidence.
