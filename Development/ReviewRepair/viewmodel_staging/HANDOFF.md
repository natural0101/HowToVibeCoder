# MOD09 / MOD10 integration handoff

Status: staged assets verified; root owns Unity integration and live acceptance. Do not start a second Unity instance.

## Install

- `python work/review_repair/viewmodel_staging/install.py --weapons-only --apply` installs 16 FPS/weapon models.
- `python work/review_repair/viewmodel_staging/install.py --hero-only --apply` installs Hero separately.
- Without `--apply`, commands only verify SHA and source identity. Never bypass source SHA mismatch: inspect whether another worker already installed or changed the source.
- Installer backs up originals and mirrors exports under `3D_Handoff_Floor1/04_out_glb_from_3d_chat/<source-folder>/` with byte readback.
- `manifest.json` has staged/source SHA, triangle counts, dimensions of unique image payloads, and BC7/RGBA mip byte estimates. Root's existing GlbTextureOptimizer determines actual runtime compression; RGBA estimate alone is not a reason to reduce atlas resolution further.

## Verified changes

All 11 FPS models retain names and left/right hierarchy, now 23,997–24,000 triangles; all opaque exported materials single-sided. Solder/belt atlases share 1024 albedo + 512 normal with deduplicated texture objects. Albedo name remains `fps_skin_baked_albedo` for runtime skin tint. Explicit crimson/lapel/nail factors survive GLB export. Decimation precedes baking; coincident UV split vertices welded before decimation with loop UV preserved.

Shotgun fingers were severed by a source-generator posed-space wrist bisect. The repaired right hand trims forearm in bind space, preserving MPFB curved fingers, original grip, nails and sleeves. All final turnaround sheets and three 1080p Cycles shotgun/grip closeups inspected. Root must confirm actual in-game weapon and viewmodel framing.

Weapon belt textures reduced to 512 albedo/normal and 256 ORM; approximately 1 MiB BC7 with mipmaps. Uzi weapon preserves 27,908 triangles. Other weapons preserve source geometry except culling/appropriate texture optimization.

Hero preserves original geometry, UV and rig: 57,862 triangles, one GLB mesh, 19 bones, 15 single-sided materials, 9,296,336 bytes. Source skinning had hand vertices weighted to hips/upper legs, anatomical hand faces assigned trouser material, abrupt shoulder weight boundaries, and coat hem leg-weight bleed. Repair uses topology-connected hand components (including UV-seam adjacency), local hand/lower-arm blends, corrected face material assignment, coat weight cleanup and local shoulder smoothing. No broad spatial hand reassignment is used. Final natural arm pose front/back 1080p Cycles closeups and stress deformation sheet inspected: long wrist strips gone, shoulder outline coherent. Original faceted stylized anatomy is retained, not replaced by a newly sculpted character. Textures capped at 1024; estimated BC7 mip payload 13.75 MiB.

## Evidence and limits

`qa/` contains final exported/reimported turnaround, deformation, and closeup images. `hero_stretch.json` tests a natural arm pose; its filter reports edges longer than 0.12m, so do not claim a global maximum stretch ratio of 1.0. It confirms the pathological long strips no longer appear.

Independent Blender audit includes an import-generated hidden Icosphere bone shape (80 triangles), distorting aggregate bounds and mesh count. Use exact GLB manifest and Unity ModelReviewValidator for runtime geometry/bounds. This helper shape is absent from exported Hero GLB.

Actual Unity texture format/VRAM, feet placement, wardrobe and coop poses, FPS animation and live camera framing remain root's acceptance checks. Gameplay worker owns aniso=4, updateWhenOffscreen=false, and ModelReviewValidator; avoid duplicate changes.

## MOD10 archive

`python work/review_repair/viewmodel_staging/archive_unused.py` refreshes a read-only exact-name/GUID reference audit. Root can add `--apply` after inspection. It archives four unused GLBs plus metadata outside Assets, saves/prunes generated registry entries, and reads back SHA. Root then refreshes/rebuilds registry.

Candidates: three `*_pre_hairv2` Floor1 models plus full-body legacy `char_hr_veronika.glb`, total 68,640,940 bytes. Inventory-only REMOVE_UNUSED row in ModelReviewValidator is explicitly distinguished from a load reference. Preserve every legacy head/viseme/body/arms/hands asset: active fallback builders reference those parts. No archive applied by visual worker.
