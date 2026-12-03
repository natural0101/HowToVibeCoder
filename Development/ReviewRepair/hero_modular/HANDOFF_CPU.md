# Modular Hero — CPU geometry checkpoint

## Collar revision

After root's CPU tailoring render rejected the shirt collar, Shirt/Tie were rebuilt in `collar.py`: the closed stand follows the actual canonical neck with 2.8mm clearance, the turn-down collar wraps continuously around it with tapered front tips, the shirt bib meets the lower stand, and a closed knot volume overlaps the blade. No local render was run for this revision. Latest triangle count:138,039; see current `audit.json` SHA. Root owns the next single-frame visual check.

`jacket_comparison.json` confirms unchanged jacket vertex coordinates/weights, face sets, materials and UVs per face against the pre-collar blend backup. Face order differs and normals differ only by1.19e-7 numerical rounding; the shoulder geometry is unchanged.

## Scope and status

New modular construction in staging only. **Not visually accepted and not an install candidate yet.** The rejected jacket geometry was not reused. The latest CPU version has not been rendered because root owns the separately bounded render session.

Editable assembly: `Hero_Modular.blend`. Delivery prototype: `Hero_Modular.glb`. Source: `build.py`. Static/deformation evidence: `audit.json`, `modules.json`.

## Construction

Ten independently skinned modules: Head, Hair, Hand_L, Hand_R, Jacket, Shirt, Tie, Trousers, Shoe_L, Shoe_R. They share one exported skin and the same 19 named bones. Jacket details stay with the Jacket module; head eyes and brows stay with Head. Anatomical fitting body remains a hidden editable reference in the blend and is excluded from GLB.

New jacket starts from continuous MPFB anatomical torso/arm quads, with pattern shaping, a shorter single-breasted hem, front opening, separate lapels, collar, pockets and cuffs. Old full-body jacket shell is not a source. New trousers use the same anatomical pelvis/legs; the old floating pelvis box and belt were removed. Canonical head/hair identity and existing Oxford parts are reused as distinct modules.

The first discarded modular draft had three verified visual defects: the neck cut plane removed shoulder tops, old pelvis geometry appeared in front of the jacket, and coordinate-only sleeve weights pulled out the underarm. Current source moves the neck cut above the shoulders, adds the collar roll, places trousers beneath the coat, and derives garment weights from a freshly bound anatomical body. Stale MPFB deform indices were explicitly cleared before binding. Head-neck boundary vertices are welded for shared smooth normals without merging the entire character.

## CPU verification

Build uses background Blender, CPU, threads2, bounded to120seconds by `run_cpu.ps1`; current build completed in approximately7seconds and audit in4seconds. No GPU or render was started during this CPU revision.

Export/reimport audit: 131,491 triangles, ten mesh modules, one shared skin, nineteen bones, normalized maximum-four influences, zero invalid/unweighted vertices. Rest/aim/walk evaluated on CPU with finite positions. Largest jacket edge increase in aim is10.8mm; max stretch for edges over5mm is2.04x. Small cut edges can reach8.87x, so these metrics explicitly do not establish visual deformation acceptance.

Hands currently preserve the common wrist-only rig; actual equipped-weapon grip is not established by these open-hand poses.

## Root visual checkpoint

The old `%TEMP%/teamon-codex-artifacts/vibecoder-hero-modular/` images belong to the rejected first modular draft. **Do not use them to evaluate this CPU revision.**

`render.py` now refuses to run without `--allow-render`, defaults to CPU threads2/eight samples, and requires exactly one requested view. Root must run any render inside its own short hard-timeout process. Example Blender arguments: `--python render.py -- --allow-render tailoring`. Recommended separate views: `tailoring`, `pose_aim`, `aim_back`, `hands`, then `front`. New output folder: `%TEMP%/teamon-codex-artifacts/vibecoder-hero-modular-cpu-v2/`.

Root must inspect shoulder/collar closure, shirt/tie fit, waist/trouser overlap, cuff/wrist joins and actual aim silhouette before any installation. There is deliberately no live installer at this checkpoint. Existing Hero and installed coffee assets were not touched.
