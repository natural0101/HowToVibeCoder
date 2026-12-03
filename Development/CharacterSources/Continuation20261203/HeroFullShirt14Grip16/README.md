# Hero full shirt14 and support grip16

**CANDIDATE VISUAL PASS; runtime and standalone pending.** Root viewed both fresh V16left/right images after the final semantic split and pose edit. Collar/body/layers and supporting grip passed the candidate gate. This archive is not an installed or gameplay-accepted character.

## Editable model and pose

- `Neutral/Hero_FullShirt14.blend` and `.glb`: neutral/rest character,49bones,33semantic modules,136302triangles. Never use a posed-only GLB as the hero.
- `Sources/hero_grip_v16/Hero_SupportGrip_ContactPreview.blend`: exact frozen visual candidate, all editable rig/garment/anatomical reference data retained. The complete sewn shirt stays hidden as an authoring source.
- `ShotgunPose/Hero_SupportGrip16_Animated.blend/.glb`: one newly keyed skeletal action, not a static baked replacement.
- `ShotgunPose/Shotgun_SupportGrip16_Profile.json`:49exporter-derived Unity rotation deltas plus fixed weapon matrix. Neutral model identity is SHA-linked.

Shirt has separate torso, left/right sleeves, left/right cuffs and physical collar; jacket already has separate authored body/sleeves/lapels/collar/pockets/buttons. Source topology, UV and skin remain editable. No duplicate visible body under clothing; full anatomy retained hidden as fitting reference.

## Evidence and limits

V14 neutral export/reimport passed49bones/33modules/all738shared weighted source positions, rest and posed seam gap0. No unweighted vertices. glTF exporter drops tiny weights≤0.0001 and renormalizes; actual changes and mathematical displacement bounds recorded. Semantic split preserves positions and weights exactly, copies source corner normals; Blender re-encoding produces measured maximum vector delta0.001178821 (~0.068degrees), not bit-exact normals.

V16 reload plus frames1/2/1 pose delta0. Original review action retained as historical source but detached from preview rig, preventing the V15reset defect. New animated GLB independently reimported with its own action; all33surfaces within exporter pruning bound+5micrometre numeric allowance. Max measured surface error14.75micrometres. Wrist forearm-to-palm angle17.66degrees. No vertex warping, bone-length editing, weapon movement or garment geometry change during grip work.

CPU hand contact reports no vertex deeper than2mm; max suspected overlap1.74mm. Visual candidate passed, but recoil/aiming/walking/downed/emotes/weapon switch and other weapons remain unaccepted. Inherited body deformation warnings remain applicable. Module count is not Unity renderer/draw-call count: multi-material primitives may produce additional renderer sections.

Sources retain their historical creation-time statuses. `ROOT_REVIEW.json` records the later visual gate and current acceptance boundary. All screenshots remain in TEMP; only paths/hashes retained. NoAssets edits, Unity launch, commit, push or release by this worker.

## Provenance

CC0 authored garments: Margaret Toigo/MRT Suit3 and MakeHuman system male_casualsuit03, including the latter's explicit September2020relicense. Full original meshes, UV/material metadata and acquisition receipts are preserved in immutable sibling `HeroFullShirt13`; its native anatomy/identity chain points to immutable sibling `HeroAuthorSuit10`. `SOURCE_DEPENDENCIES.json` SHA-links these existing repository sources. This avoids duplicating unchanged source archives while preserving reconstruction inputs.

Worker CPUgeometry2threads/hard120s. Root-only CPUrender2threads/8samples/oneview/hard90s. NoGPU jobs. Installed model, runtime verification, exact Windows EXE and installer are separate gates.
