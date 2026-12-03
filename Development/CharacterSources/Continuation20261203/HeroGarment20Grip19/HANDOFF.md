# HeroGarment20 / Grip19 editable source archive

Root accepted fresh R4 shotgun left/right pixels after the scoped button and pocket repair. Neutral geometry is identical to accepted R3. GLB neutral/skin/material/profile/mount roundtrip checks pass. This is a staged archive; Unity and standalone acceptance are still pending.

Open `Neutral/Hero_Garment20_Neutral.blend` for the editable complete character. `ShotgunPose/Hero_Shotgun19_Animated.glb` is a separate portable pose artifact; it must not replace the neutral runtime model. The JSON config retains its existing `v16` filename intentionally to avoid changing runtime lookup paths, while its content is grip19 and the new model SHA.

The retained original source archive `Development/CharacterSources/Continuation20261203/HeroFullShirt14Grip16` supplies the earlier CC0 Suit3/MakeHuman and original head/hand source provenance. R4 modifies their garment pattern, weights and neck material continuity; it does not replace anatomy, weapon geometry or the 49-bone rig. Source scripts are preserved as the actual staging versions and may reference their original staging/previous-source paths. `Intermediate/Hero_Garment19_ReviewedR3.blend` preserves the predecessor used by the final accessory weight repair.

33 semantic modules / 49 bones / 39 exported primitives / 158056 triangles. Root alone installs `Neutral/Hero90s_Unity.glb` and `ShotgunPose/hero_shotgun_grip_v16.json` while preserving existing meta GUIDs. See staging `hero_runtime_v3/INSTALL_PLAN.md` for exact targets and rollback.

Evidence records explicit limits: nine checked cloth self-intersection states pass and cuff/jacket crossings are zero; raw hidden non-cuff underlap/inner-bend shirt/jacket crossings remain recorded. Blender pixels and CPU checks do not imply Unity, standalone or whole-game acceptance.
