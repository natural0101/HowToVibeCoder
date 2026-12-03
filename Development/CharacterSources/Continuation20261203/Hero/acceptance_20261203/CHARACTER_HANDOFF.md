# Character continuation archive — actual state 2026-12-03

Owner requested synchronization before further work. Worker stopped after the last bounded CPU process, all its jobs terminal. No Unity, rendering or local GPU job was launched by this worker. No Assets/repository files changed by worker.

## Current candidates

- Viktoria portrait v4: root viewed front and profile; allowed as a head module for trial assembly. Not full NPC acceptance.
- Viktoria assembled v4 and v4b: REJECTED BY OWNER ENTIRELY, because they reused fused/generated body and suit. Do not repair or install. Original directories preserved with REJECTED.md.
- Viktoria tailored modular v1: newly generated female MPFB anatomical base, 28 independent meshes, 49-bone common rig, own simple Idle action. No polygon from old fused body. Source blend, rigged assembled GLB, 28 individual module GLBs, module_manifest.json and structural_check.json. Geometry/weights passed; root visual/full/front/profile/deformation and Unity acceptance still required. 289432 triangles total, with the original high-detail portrait retained. LOD optimization still pending.
- Hero v6: fixed 8 right-hand vertices carrying tiny left-middle-finger source influences. Anatomical side filter is implemented in build_fingers_v6.py; older files preserved. Full posed rig and export roundtrip passed.
- Hero v7: enlarged actual shirt underlap, connected lapel/collar skinning to supporting shell. Root viewed left: large black gap gone; small apparent pinhole remained. Roundtrip all 10 modules passed. No runtime install.
- Hero v8: source notch refit and further independent clothing parts prepared in separate directory. Rest .blend/.glb and posed .blend exist. FINAL PACKAGE/ROUNDTRIP/VISUAL NOT RUN when owner requested synchronization. Do not treat v8 as accepted. package_shotgun_v8.py is prepared but not executed. The support-vertex counters in notch_repair.json were not populated; only maxDepthChange and reports are real.

## Diagnoses and remaining work

- Hero black chest gap was a too-narrow shirt bib: raycasts hit rear jacket through absent shirt area. Fresh v7 rays now hit shirt.
- Small v7 spot corresponds to the intentionally cut notch outline, but analytical lapel depth leaves a deep cavity. v8 attempts fitting the same notch to actual supporting shell at 3mm clearance; no acceptance yet.
- Hero current installed model has 19 bones; candidate uses 49. Existing runtime co-op arm motion and weapon sockets do not yet apply candidate grips; FPS hands are separate static geometry. Uzi left hand is disabled in current WeaponSystem; separate Uzi grip still pending.
- User requires all suit parts editable/separate. Viktoria v1 does this; hero v8 separates lapels/collar/pockets/buttons/shirt components, but original torso/sleeve shell still needs source-level separation before full compliance.

## Root render entry points (not executed by worker)

- run_root_viktoria_modular_review.py modular_full | modular_front | modular_profile | modular_deform
- run_root_review_v7.py shotgun_left | shotgun_right
- Existing v4/v4b renderers are historical rejected evidence only.

Each runner: one view, Cycles CPU, 2 threads, 8 samples, 90-second hard timeout. Outputs only TEMP/teamon-codex-artifacts. No source mutation.

## Source dependencies

The MPFB helper from older checkout is copied as an immutable source dependency only. Development work occurred in allowed external staging, not that checkout. Its absolute import path remains in build_anatomy.py; adapt to archived dependency if relocating. Installed MPFB Blender addon is an environment dependency, not included. Common geometry runner is archived in Dependencies. No image proof is included in Git archive; root images stay TEMP.
