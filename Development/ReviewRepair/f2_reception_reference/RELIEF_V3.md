# Felt raster revision

Current delivery is `assets/f2_taxelle_felt_arch.glb`, SHA 76b6e642a25c706aecc5917406caf838754eacf7dcbc755535a64496b1d8b0fa.

Root's live A/B ruled out cast shadows and contact with the room wall: the dark dashed lines persisted with ShadowCastingOff and 100 mm clearance. The old export has no flipped normals or missing UV. Its narrow groove edges, however, turn almost sideways: measured frontal normal angle reaches 86.75 degrees, with 95th percentile 70.9 degrees. Those thin dark faces are a plausible raster aliasing source; this is a geometric diagnosis, not a claim that the latest live result has already been accepted.

The new single closed shell uses 36 grooves with 60 mm pitch, 18 mm width and 1.6 mm smooth depth. Frontal normal angle now stays below 17.27 degrees (95th percentile 12.66). The nested-arch zones and outer 2.15 x 3.25 x .039 m outline remain. The felt material retains its raspberry albedo and .97 roughness; the tangent-space normal map is completely omitted to exclude that channel. No emission or unlit workaround was added.

Export/reimport topology passes, zero non-manifold edges. `relief_aliasing_contract.json` records actual exported normal angles. Root must confirm the new panel with a live image at the same viewpoint and at about 3 m.

Optional A/B assets, with the old geometry unchanged:
- `diagnostic_relief/old_relief_no_normal.glb`: remove only the tangent normal map.
- `diagnostic_relief/old_relief_constant_material.glb`: remove all textures, use a constant raspberry PBR factor.

These are diagnostic alternatives, not extra objects for the reception scene. Only the felt production GLB changed in this revision; the chair and four other CAD assets did not.
