# Full shirt CC0 trial — not installed or visually accepted

Source: `male_casualsuit03`, original MakeHuman system asset. The selected connected upper-garment component contains full torso/front/back, collar and long sleeves:1613vertices,1544quads. The separate886-vertex trousers component is unused. Official thumbnail was viewed before selection. Original OBJ and MHCLO explicitly record the September2020release toCC0, copyright holders Data Collection AB, Joel Palmius and Jonas Hauquier. Pack metadata also statesCC0.

Official catalog: https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html

Official archive: https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip

Raw source and retrieval SHA256 remain at `../hero_author_suit_v10/fullshirt_research/`. No CC-BY source used. This is native author topology fitted using MHCLO on the exact same reconstructed hm08/pose, not an analytical torso or front panel.

The original1613-vertex author cage is retained hidden in `SOURCE_FullShirt_CC0_Cage`. One global subdivision precedes module partition; six separate body/collar/L-Rsleeve/L-Rcuff modules preserve shared positions/normals/weights. Original shirt geometry is projected inward only where an existing jacket/trouser shell covers it, with2.5mm rest clearance. Covered fabric shares the outer shell's skin field to reduce cuff intersections under arm posing. Front opening/collar are still real author pattern surfaces.

`Hero_FullShirt_Preview.blend` replaces v10shirt insert/collar/cuffs only. **All outer jacket/lapel/sleeve geometry and skin weights are hash-identical to partially acceptedv10.** Head, hair, hands, shoes, weapon, native anatomy and49-bone rest/pose are unchanged. No anatomy was removed. Source full shirt and per-module UVs remain editable.

Root specifically observed white/red sleeve intersections near the left cuff in the v10right view. This candidate targets that interface, but CPU layer fitting is not visual proof. Root should first inspect `shotgun_right`, including cuff and collar/tie layers. Do not claim the full-shirt blocker visually resolved until the actual pixels pass.

Root review command: `python run_root_review.py shotgun_right`. CPU2threads/8samples/oneview/90seconds, TEMP output. Worker did not render. NoGLB/Assets/Unity changes or Git publication. V10archive remains frozen and unchanged by this new source trial.
