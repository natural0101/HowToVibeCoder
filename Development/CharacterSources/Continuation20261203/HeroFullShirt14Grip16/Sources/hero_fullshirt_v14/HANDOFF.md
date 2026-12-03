# V14 garment and semantic module candidate

Root observed both `Hero_LayerClearance_Preview.blend` views and reported garment PASS. This is before semantic partition; final split/grip pixels still require root review.

## Correction

Only 221 inner shirt vertices and their local enclosing-shell skin field changed:111 shoulder and110 right armhole. Shoulder was outside the old z1.445 projection gate. The concave armhole's closest sleeve surface was not its enclosing jacket sidewall. The corrected projection chooses the actual enclosing layer. No outer jacket, collar, anatomy, weapon, materials or rig-rest changes.

Ten diagnosed camera rays now hit outer jacket before shirt. `build_receipt.json`, `layer_diagnosis.json`, `layer_after.json` contain exact evidence. Geometry-only workers used2threads/hard120s. No worker renderer or Assets writes.

## Semantic split

`Hero_ModularShirt_Preview.blend` partitions the original PatternPiece faces into torso, L/R sleeves and L/R cuffs. Physical collar remains separate. `SOURCE_ShirtBody_Sewn_V14` preserves the connected corrected shirt hidden. Original positions, UVs and weights copied; no independent smoothing. Split rest/posed positions and skin weights are exact.248new shared seams.

Blender re-encodes custom normals against split fan bases. Input normals copied from source, output not bit-exact: max vector delta0.001178821 (~0.068degrees). `split_receipt.json` records each part; do not claim perfect normal identity.

Neutral package: `package/Hero_FullShirt14.blend`, `.glb`.49bones/33modules/136302triangles. All738weighted shared source-position groups roundtrip with rest/posed gap0; no unweighted vertices. glTF exporter pruning≤0.0001 documented and verified with displacement bounds. `package/export_roundtrip.json` PASS is geometry/skin evidence, not visual/runtime acceptance.

Root render entry in this directory still targets pre-split `Hero_LayerClearance_Preview.blend`. New split/grip candidate resides in sibling `hero_grip_v16`; use its renderer for final two-view acceptance.
