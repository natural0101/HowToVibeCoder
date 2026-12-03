# V13 physical collar — fresh root visual gate required

One candidate: `Hero_PhysicalCollar_Preview.blend`. Root launcher: `python run_root_review.py shotgun_right`; strictCPU2threads/8samples/oneview/90seconds, TEMP output. Worker did not render, exportGLB, installAssets or publishGit.

## Exact black-collar diagnosis

`collar_diagnosis.json` reads actual V10/V12evaluated meshes at the black pixels. Material stayed `Mat_Hero_Shirt`, Principled base(.82,.80,.73), no normal map or additional shader nodes, culling enabled. At845,170the V12face pointed away from camera (`faceDotRay=+0.925`) while custom shading normals pointed opposite to the face (`cornerDotFace≈-0.9998`). The physically folded collar exposes the reverse side of a thin sheet. Preserving its old outward custom normals after orienting the shared shirt surface created the black result.

## Physical correction

The collar now has1304outer faces,1304inner faces and228closed edge quads, with0.8mm real fabric thickness. The outer facing retains the exact original V10surface vertices and weights; the inner facing moves inward. One vertex-only contact was split into separate face fans before thickening, avoiding a four-face vertical edge. `MODULE_ShirtCollar_Fabric` is a closed manifold volume with geometric split normals and sharp55-degree folds. This is not a two-sided material or duplicate coplanar facing.

`MODULE_ShirtBody_Sewn` retains exact V12body/placket/sleeve/cuff positions, weights and custom shading normals. The collar has100coincident weighted attachment vertices. Source V12mesh remains hidden and editable. Outer jacket, lapels, head/hair/hands, shoes, weapon and full anatomy hashes are unchanged; no anatomy removed.

## Targeted verification and limits

Reloaded `cpu_check.json`: collar zero boundary/nonmanifold/winding/degenerate faces and zero negative corner normals in rest and current pose. All four formerly black sample rays now hit front-facing white collar with `cornerDotFace≥0.997`; `collar_verification.json` records actual material and normals. Material culling remains enabled.

This is a collar correction, **not acceptance of general body deformation**. The unchanged V12body still has93rest/118posed negative corner-normal warnings, recorded honestly in the same CPUreport. An intermediate automatic-normal body diagnostic (`body_fold_normals.json`) localized arm/underarm folding but was not retained as a torso change. Root must assess the fresh collar pixels before further deformation or export work.

V11/V12remain rejected, retained outsideAssets. The clean torso/placket/cuff construction fromV12is preserved; V11open placket and wrong collar are not restored. Opposite angles, shirt-only views, broader animation, modular export and runtime remain separate gates.

Sources remain CC0: Margaret Toigo/MRT Suit3 front/collar and MakeHuman system male_casualsuit03 back/sleeves. Exact source URLs/license headers/download receipts are in V10archive and `../hero_author_suit_v10/fullshirt_research/`. This source correction does not change provenance or use a CC-BY asset.
