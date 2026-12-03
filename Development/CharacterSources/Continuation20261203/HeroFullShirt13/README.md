# Hero full shirt13 — archived candidate, not installed

**Right garment view partially passes. Left view rejected:** two white shirt penetrations remain at the hero's right shoulder beside the jacket collar and right armpit above the elbow. Overall garment and grip are NOT accepted. Do not copy intoAssets. Correct those layers and obtain both fresh views before grip work.

`Hero_FullShirt13.blend` is an editable neutral/rest49-bone source. `Hero_FullShirt13.glb` is a skinned rest model, not a posed-only bake;29modules,136302triangles, no animations. Original reviewed posed source, hidden editable author sources and exact previous construction inputs are under `Sources/`. Source meshes, UV and skin data remain editable. Full anatomical reference is retained in the blend as hidden fitting anatomy, not exported as duplicate visible skin.

`modules_manifest.json` lists actual modules/materials/UV/skin data. Shirt body is one sewn editable garment region; collar is a separate physically thick closed volume. Further subdivision into per-sleeve output modules is not claimed. `V13_PoseProfile.json` retains the49-bone review pose and unchanged weapon matrix; grip remains rejected.

## Verified export roundtrip

`export_roundtrip.json`: all29modules imported; one skin with49bones, neutral source pose, normalized weights, zero unweighted vertices.490weighted shared source positions retain zero seam gap in rest and after actual source articulation. Imported surface deviations remain within the explicit mathematical displacement bound from the standard exporter's tiny-weight filtering, plus5micrometres numeric allowance.

Blender5.1's glTF exporter drops weights≤0.0001 and normalizes. Checks compare the documented expected weights, recording raw differences and pose displacement bounds separately. Neither source weights nor installed exporter were modified. This verifies transfer, not game performance or visual acceptance. General body deformation warnings remain documented.

## Sources and limits

CC0: Margaret Toigo/MRT Suit3 and MakeHuman system male_casualsuit03 (explicit September2020relicense). Raw OBJ/MHCLO/MHMAT/thumbs, author/license metadata and download receipts are included. NoCC-BY garment used. V11/V12input blends remain explicitly rejected intermediate sources, not accepted deliverables. The existing immutable sibling `HeroAuthorSuit10` supplies native anatomy generator and v8identity/rig input; exact paths/hashes are in `SOURCE_DEPENDENCIES.json`.

All image resources are packed in blends/GLB. No QA screenshots, caches orPYC are archived. CPU workers2threads/120seconds; root alone renders atCPU2threads/8samples/oneview/90seconds via prepared launchers. NoAssets, commit, push or release publication by this package.
