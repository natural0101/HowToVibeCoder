# Garment source selection — read-only research

V9 REJECTED. No new hero, mesh modification, Unity import or rendering in this research phase. Existing anatomy/head/hands untouched.

## Recommended first source trial

**Margaret Toigo — Men's Suit3 (`toigo_male_suit_3`)**, official MakeHuman `suits01` pack, CC0. Primary license evidence: https://static.makehumancommunity.org/assets/assetpacks/suits01.html ; pack `packs/suits01.json` identifies MargaretToigo/CC0, asset `.mhclo` header independently says `author MRT`, `license CC0`. Official pack source https://files.makehumancommunity.org/asset_packs/suits01/suits01_cc0.zip . Original individual node1733 currently404; maintained official pack is accessible.

OBJ inspected directly:8527vertices,8125quads (16250triangles),15connected components, UV coordinates present. Components by shape/bounds: main jacket4256verts, trousers2053, shirt-front/collar766, tie675, two cuffs96each, nine buttons65each. Full OBJ has no semantic object/group labels; names above are anatomical identifications from bounds/thumbnail, not named author groups. Jacket lapels/sleeves are connected to the main authored garment topology; separate them along existing edge loops only AFTER fitting and visual acceptance, preserving shared seam positions/weights. Do not recreate them as detached analytical surfaces.

Official thumbnail viewed: coherent three-button jacket, narrow notch lapels, proper shirt collar and tie; much better design basis than our rejected surfaces. Thumbnail is not game-quality acceptance. Author description explicitly says illustration used subdivision2 and slight collar adjustments; do not claim perfect automatic fit. Shirt part is a front insert/collar, NOT a complete removable shirt.

Proposed workflow after root selection: native MHCLO/hm08 fitting to the same anatomical base in rest state, retain original authored UV/topology and layer relationships; apply the same anatomy deformation to all garment parts, then transfer rig once. Preserve owner head/hands/grip. One fresh rest/upper-body visual gate BEFORE asset splitting/export proliferation. This is a proposal only, not executed.

## Alternative with independently separate knot

**Margaret Toigo — Suit Tie and Jacket (`toigo_male_suit_tie_and_jacket`)**, same official CC0 pack, original node1265 currently404.9980vertices,9601quads,7components: main jacket6425verts, trousers1129, tie blade731, shirt insert/collar691, knot426, two buttons289each. This has a separate knot already and a slightly broader classic jacket. Official thumbnail viewed, no deformed fit tested. Raw OBJ/MHCLO retained untouched.

## Complete standalone shirt option

**Elvaerwyn — `elvs_male_shirt_tie_tucked1`**, official https://static.makehumancommunity.org/assets/assetpacks/shirts02.html , CC-BY (attribution required; neither header nor pack specifies license version, so do not silently label4.0).2441vertices,2333quads,6components, including continuous torso/sleeve/collar shell1621verts, separate tie128verts, four button assemblies. This is a complete tucked shirt rather than insert. Official thumbnail inspected. Its collar and chest-pocket style is more casual, and pairing a different author's shirt with the Toigo jacket needs a real layer-clearance trial. Recommend CC0 matched suit first if full removable shirt is not required; select this only if actual full undergarment is needed and exact attribution/license version is resolved.

## Compared and not selected

- `male_elegantsuit01`: CC0 proven by official system-assets page and local `.mhclo`2020relicense notice.7613verts/7478quads, only2components (uppergarment6256, trousers1357). Less convenient for independent real shirt/tie modules.
- `male_casualsuit05`: CC0,3195verts/2998quads; thumbnail is field/casual jacket with patch pockets, unsuitable hero blazer styling.
- `elvs_male_shirt_untucked_bd1`: CC-BY,4685verts/4028quads; untucked hem and many button pieces add unnecessary work for this suit.

## Local inventory and acquisition scope

No garment MHCLO found in installed Blender5.1 MPFB add-on data or its hidden extension user-data tree, nor the old HowToVibeCoder checkout; staging previously had only hair MHCLOs. This is scoped search evidence, not a claim about every disk.

Only selected OBJ/MHCLO/MHMAT/thumb files and pack metadata fetched with HTTP Range (asserted206). Total selected compressed network payload2193564bytes, not the40/167/267MBpacks. No large textures downloaded. `source_download_receipt.json`, `system_download_receipt.json`, `shirt_download_receipt.json` record exact source URLs/entries/hashes. `topology_sources.json` records actual geometry/components/licenses. `sources/` files unmodified. No item installed into MPFB or Unity.
