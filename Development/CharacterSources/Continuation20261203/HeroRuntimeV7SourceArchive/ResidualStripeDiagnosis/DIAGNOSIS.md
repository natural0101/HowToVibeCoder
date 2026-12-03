# V6 residual side-neck stripes

## Observed evidence

Fresh root V6 neck01 original, gray-original, unlit and posed gray images were opened. Thin bright vertical strokes remain at screen-right lower neck near the collar. V6 has not removed all neck banding. Gray geometric diagnostic now has zero zero-normals; its broader old banding is a separate expected consequence of raw area normals.

No source, frozen package, Assets, runtime code or material was modified by this diagnosis. No Unity, GPU or render was launched.

## Demonstrated mechanism

Source27's analytic normal field is continuous at vertices and across the head/neck material seam, but continuity at vertices is insufficient. Around z1.475–1.495 the Hermite-derived vertical normal component is strongly nonlinear. The existing lower-head triangulation has irregular upper corners spanning z1.482–1.491 from the seam ring z1.475. Rasterization interpolates the corner normals linearly through those triangles, missing the continuous field differently for adjacent triangles. This creates narrow vertical triangular lobes in the normal field.

Using the exact V6 GLB, root's recorded camera and the stage's source-defined translation/yaw, CPU ray correspondence maps the affected pixels to these lower-head triangles. This transform is reconstructed, not a new live transform readback. Its material/silhouette classification matches 189/190 actual red/green/black mask samples; the one mismatch is at the head/neck seam edge. Samples span 54 triangles, z1.47478–1.49006. They lie below the old-normal fade start z1.495, so simply shifting that upper fade cannot fix them.

At pixel (1070,600), lower-head triangle14051 interpolation differs from the intended field by1.99°. At (1080,600), triangle14247 differs by6.88°. The ROI maximum is7.87°. Each triangle corner follows source27's field, while the error grows inside the triangle: neither a material seam discontinuity nor an encoded-normal precision problem explains this.

After removing a cubic low-frequency baseline across x1030–1090 at y600, brightness correlates with the interpolated vertical normal at0.948 in gray-original,0.954 in original and0.930 without normal maps. Unlit correlation is0.059; continuous-field correlation is only0.324/0.233/0.217 for the three lit modes. Similar correlations occur at y580. This ties the numeric interpolation lobes to the actual bright stripes. See pixel_field_correlation.json and screen_correspondence.json for raw data and image hashes.

The recorded live source vertex count12014 matches V6's export split-vertex count; source27 export_delta_audit already proves unchanged triangle corner positions/UV/weights/materials and all other32modules. A new V6 actual sharedMesh dump was not requested/executed; the prior V5 importer proof alone is not claimed as V6 readback.

## Targeted proposal only

Flatten the excessive height curvature of the lateral lower-neck normal field, keeping geometry, UV, skin weights, materials, rig and all other modules exact. A numerical proposal interpolates unit normals between z1.455 and1.515, with broad smooth angular taper (full lateral effect at abs(sin(theta))>=.65, no effect<=.35) and smooth height fades1.455–1.466/1.495–1.515. Both sides use the same formula; the shared seam remains one field. Front center and normals above1.515 remain unchanged.

On78 critical samples the interpolation mismatch drops from mean4.179°/max7.875° to mean0.052°/max0.197°. Across the entire sampled ROI the proposal's maximum is0.298°. This is a numerical experiment, not an edited source or visual acceptance. A narrow taper retained the old interpolation error on its transition, so the proposal uses a broad taper; do not silently substitute the rejected narrow taper.

If root authorizes candidate creation, create a new source28 normal-only candidate; preserve source27 and V6. Verify all corner deltas, seam/fade and unaffected data, then root reviews the same revealing original/gray front and posed view. No new seven-phase blanket is needed to diagnose this change. Do not mark the stripes fixed from numerical metrics alone.
