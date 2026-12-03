# V12 sewn full shirt — one corrected preview awaiting root pixels

`Hero_SewnShirt_Preview.blend` replaces the rejected V11 shirt construction. No Assets, GLB export, Unity, rendering or Git publication by worker.

## Diagnosed cause

V11 reused system03's open placket and different collar; it left no shirt surface behind the tie at the defect ray. Its body-only collision limits omitted actual lapels/pocket flaps, allowing the shirt2.4mm in front of the lapel and2.5mm in front of the pocket. V11 remains explicitly rejected in its own folder.

## Connected pattern repair

- Preserve V10's2924front/collar vertices,2784faces, exact positions,49-rig weights and per-vertex corner shading normals.
- Use CC0system03's authored full back/body/sleeves and cleaner cuffs. Close its lower open placket with a real edge-to-edge sewing strip. Cut an opening guided by the original V10insert perimeter.
- Connect the152-vertex V10perimeter and93-vertex body opening with245sewing triangles. This is one connected mesh, not disconnected overlay planes. Both original patterned surfaces remain editable. `PatternPiece` face attribute and `pattern_labels` retain separate collar/front/body/sleeve/cuff/seam regions for later derived module splitting after this visual gate.
- Refit only inner shirt torso under the exact existing outer jacket/lapels/pockets. Preserved jacket, head/hair/hands, shoes, weapon and full anatomy hashes are unchanged. No anatomy deleted.
- Detected92inherited winding-conflict edges in the original Suit3shirt folds. Reoriented1304source faces consistently while keeping their vertex coordinates, weights, UV and shading-normal assignments. No double-sided concealment.

## Reloaded CPU evidence

`cpu_check.json`:8504vertices, one connected component, zero loose vertices, zero nonmanifold edges, zero winding conflicts, zero degenerate rest/posed faces, finite coordinates, maximum4influences, weights normalized. Four boundary loops are the original neck opening, hem and two wrists.

`regression_rays.json`: at785,235the shirt hit behind the tie is exactly the V10hit; at805,310the layer order and shirt hit behind the lapel are exactlyV10. At900,925and925,945the pocket is first and shirt now3.6–4.1mm behind it, rather than in front. This is targeted geometric evidence, not visual acceptance.

Root review: `python run_root_review.py shotgun_right`. Existing strictCPU2threads/8samples/oneview/90seconds, TEMP output. Worker prepared launcher and never rendered. Root must open the fresh right frame; opposite angle, shirt-only views, runtime deformation and final modular export remain separate gates. Grip was not changed and is not accepted by this work.

## Source rights

Margaret Toigo/MRT Men's Suit3 (`toigo_male_suit_3`):CC0, archive https://files.makehumancommunity.org/asset_packs/suits01/suits01_cc0.zip ; catalog https://static.makehumancommunity.org/assets/assetpacks/suits01.html . Source and verified provenance are archived in the repository's `HeroAuthorSuit10/SourceResearch`.

MakeHuman system `male_casualsuit03`:explicit September2020CC0 release in OBJ/MHCLO, copyright holders Data Collection AB, Joel Palmius and Jonas Hauquier. Archive https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip ; catalog https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html . Raw files/receipts remain under `../hero_author_suit_v10/fullshirt_research/`. No CC-BY source used.
