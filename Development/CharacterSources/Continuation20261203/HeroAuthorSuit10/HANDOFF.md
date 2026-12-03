# Suit3 native fitting — one preview, not acceptance

Root selected Margaret Toigo's Men's Suit3 after analytical tailoring v9 was rejected. This is a new source pipeline, not a v9 overlay. Preview: `Hero_Suit3_Preview.blend`, inherited `Grip_LeftFront` / `Grip_RightFront` cameras and shotgun pose. No rendering, GLB export or Unity Assets writes by worker.

## Source and rights

- Author: Margaret Toigo / MRT.
- Asset: `toigo_male_suit_3`, Men's Suit3.
- License: **CC0**, independently present in official pack metadata and original MHCLO header.
- Official description: https://static.makehumancommunity.org/assets/assetpacks/suits01.html
- Official archive: https://files.makehumancommunity.org/asset_packs/suits01/suits01_cc0.zip
- Original individual URL now404: http://www.makehumancommunity.org/node/1733
- Untouched source and download receipts remain at `../hero_tailoring_v9/source_research/`. The folder name is historical; raw CC0 source itself was not the rejected v9 mesh.

## Correspondence and editable source

Recreated the exact MPFB macro/targets/native rig pose and normalization from the saved hero builder. Original MHCLO fits to unmasked hm08 with helpers before the native armature pose. Native MPFB cloth weights bake that pose. After the same normalization and neck/head boost, all13380 body vertices match current `REF_AnatomicalBody` with **zero maximum delta**. No old front panels are reused.

Original8527-vertex/8125-quad authored topology, original UVs and fitted coordinates are retained in hidden `SOURCE_Suit3_AuthoredCage`. Shared49-bone skin weights are sampled once from the exact current anatomical body and normalized to four influences; collar Head influence transfers to Neck. One global Catmull-Clark subdivision produces32500quads before semantic splitting. Modules follow original UV-island seams; no independent smoothing after splitting. Shared seam coordinates, weights and corner normals are copied identically. `WeldedSourceVertex` attributes retain reassembly correspondence.

Separate derived modules: jacket body, L/R sleeves, L/R lapels, jacket collar, trousers, shirt insert, shirt collar/back, L/R cuffs, tie blade/knot, three jacket buttons and six cuff buttons, breast and hip pockets. Shirt front collar tips remain in author's front insert UV-island; the separate shirt collar module is its rear collar island. This is not a claim that the author supplied fully independent shirt-pattern pieces.

Protected head, hair, hands, shoes, weapon, anatomical body and49-bone rest/pose hashes remain unchanged. Anatomical body retains its inherited hidden reference status; no anatomy is deleted or replaced to conceal garment problems. Rejectedv9 remains untouched outside Assets.

## Explicit blocker

**This source contains a shirt insert/collar, not a complete removable shirt with back and sleeves.** No unrelated analytical shirt was added and no CC-BY source of unspecified version used. Root may accept the source fitting direction separately, but full modular-character acceptance remains blocked pending a compatible full CC0 shirt or a properly authored extension of this pattern with underlap.

## Checks and next gate

`preview_receipt.json` records author source, exact body correspondence, protected hashes and module decomposition. `cpu_check.json` reloads the actual preview and checks finite coordinates, weights, shared rig, UV, rest/posed degenerates and exact posed seam correspondence. CPU pass is not visual acceptance.

Root alone should render one inherited close-up first under the existing CPU2threads/8samples/90s ceiling, open the fresh pixels, and decide whether native source fitting is sound. Do not install or export a package before that gate.
