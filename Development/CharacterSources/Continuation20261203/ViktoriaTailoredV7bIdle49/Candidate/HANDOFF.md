# Viktoria collar v7b — frozen candidate

Current acceptance: CPU pass and inherited LOD0 front partial pass only. Root profile, stress deformation pixels, far LOD visuals and Unity remain pending. See FROZEN_MANIFEST.json for exact viewed-image hash and acceptance wording. Do not overwrite any model here; use a new candidate directory for later changes.

The visible light plates came from an exposed horizontal undercollar allowance, not a lighting-only problem. It was already present in full v5 source. V6 reconstructs the allowance below the folded collar and tucks the local Jacket_Body neckline underneath. Only those two meshes changed. Face/hair and all other geometry hashes were preserved; untouched jacket/sleeve seam normals were retained. Root saw the plates removed in V6 front, but the right inner light edge remains a profile-review item.

V6 LOD1 then showed one tiny neckline triangle inversion during the existing stress pose. Copying neighboring LOD0 weights (failed v7, preserved separately) did not fix the causal spacing error: the tucked neckline still held shoulder influence from its previous wider coordinates. V7b re-evaluates the source cloth arm gate smooth(.055,.105,abs(x)) at the new positions, affecting 184 LOD1 neckline vertices and folding released arm weight into Chest. No rest geometry, neck weights or animation changed in this repair. LOD0 and LOD2 blend/GLB bytes are exactly V6.

All three LODs pass Head35/LeftUpperArm-45/LeftLowerArm-30/RightUpperArm-20 with zero inverted body/collar/sleeve/head triangles. Nine Idle phases pass weights, seams, loop and export correspondence; LOD1 was rerun after the fix, while identical LOD0/2 retain their V6 receipts. Neutral and animated pairs are preserved separately and have identical mesh attributes/indices/materials. Original Idle is three seconds, 49-bone rig, 29 independent meshes.

Root-only single-view CPU review (two threads, eight samples, hard 90 seconds):

`python hero_modular/run_root_viktoria_collar_v7b_review.py 0 19 modular_profile`

`python hero_modular/run_root_viktoria_collar_v7b_review.py 0 1 modular_deform`

Also accepts LOD1/2 and modular_front/modular_full. Worker has not rendered or run Unity. Source snapshots retain original staging dependencies. Screenshots remain TEMP-only. V5b repository archive and runtime Assets were not changed.
