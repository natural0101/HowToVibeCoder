# Compact physical lift display — staged candidate v2

Status: CPU placement/font verification and Runtime/Editor compilation passed. Not installed, not visually accepted, not standalone verified. Root owns installation and live review.

The original giant thin TMP number overlaps the cabin ceiling seam. Candidate retains the native phase strings and all travel/camera/door timing, replacing only the indicator with a compact physical fixture and the existing Onest-Bold family.

## Exact placement

- Root-local panel center `(0, 2.66, -4.408)`; dimensions 720 × 200 × 32 mm.
- Actual support in the new lower band is `elevator_cabin_upper_shell` at z=-4.41. All 63 tested points agree. Back clearance is 2 mm. The facade reveal at -4.36 belongs to the old higher-text region; it is not the support for this panel.
- Front rim z=-4.376, recessed dark face z=-4.378, text z=-4.374. Text and complete panel rectangle have clear sampled camera rays.
- Top y=2.76 stays below the observed seam around2.82; bottom y=2.56 stays above the door opening. Native images remain the deciding evidence.
- The 48-triangle bevelled housing has structural sides and one continuous brass rim. Reuses `mat_cabin_steel`, `mat_cabin_brass`, `mat_cabin_dark` from the actual control panel. No added bolts, dots, ornaments or primitive fallback.
- Display face reuses the hidden authored facade marquee's shared mesh, normalized via `mesh.bounds`. No readable-mesh assumption, no old textured signage, no duplicated control-panel buttons. Source +Z normals and glTFast's X-axis conversion were inspected.

## Typography and lifetime

Explicit registered Onest-Bold, with verified digits0..9, up arrow and space. Size1.4, world-text scale0.1, Midline geometry alignment, no runtime auto-size/wrapping. Native departure/moving/arrival strings unchanged.

90-point sampling and9-pixel padding in one512×512 atlas. Populate required glyphs, then switch to Static. Source TTF data is included in its importer and referenced by GameAssetRegistry. No OS font or silent thin fallback. TrueType outline estimate: ~25px glyph height at720; padded vertical extent0.12936m within0.148m rect and0.176m physical aperture. Moving-state padded half-width0.18837m fits0.348m aperture with ample lateral margins. Native FontEngine rounding/shader sampling still require readback.

The temporary lift owns its small font atlas/material and housing mesh and destroys them in OnDestroy. Existing shared model meshes/materials are never destroyed or changed.

## Verification and next gate

`verify_geometry_font.py` reads actual GLB triangles and TrueType bounds. It confirms 63 unoccluded panel samples, 63 matching support samples, every required glyph, and all two-digit/arrow strings fitting. CPU geometric rays are two-sided and are not visual proof.

`compile_staged.py` uses current Unity response files with just this staged runtime replacement. Runtime and Editor compiler exit0; no warnings or errors. CPU-only2threads with120-second subprocess timeout. This is not a player build.

Source guard: before file SHA256 `08b6e90ca918f9aec2715035c04b69bc51bc0445c2450b046c8b644871f96006`.
Candidate SHA256 `db9b05612313b8bc627507c879a00d36e9c5cb78ee1b2c77201c0faf7e4eca2c`.

After root installs this exact candidate, create a NEW native observer sibling with the new source guard. Keep old observer frozen. Continue from genuine F2 prelift125705; capture departure, moving, arrival at1080/720 with actual LiftPassengerCamera; inspect all6images and native glyph/font/panel readback. Confirm seating, culling, alignment, legibility, no clipping/overflow, normal F3 arrival and zero consoleerrors. Root launch/exit/exact restore mandatory. Exact standalone remains a separate gate; no ENV-01 blanket closure.

Rejected v1 is preserved in sibling directory: it incorrectly assumed lower support z=-4.36 and would leave a52mm gap. Never installed.
