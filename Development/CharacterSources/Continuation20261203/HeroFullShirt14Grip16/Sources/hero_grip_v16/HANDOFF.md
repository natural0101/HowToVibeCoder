# V16 support-grip candidate — root visual gate pending

Frozen source: `Hero_SupportGrip_ContactPreview.blend`, SHA256 `cb086054233691e2b70f7a49b0e99bd5f8e6760b129346e328b75d98dad06d30`.

Root-only bounded renderer: `python run_root_review.py shotgun_left` and separate invocation `shotgun_right`.2CPUthreads/8samples/hard90s/oneview. Output in TEMP/teamon-codex-artifacts/vibecoder-hero-supportgrip-v16-20261203.

## Changes and invariants

Source is semantic33-module V14. Only left arm/hand/finger pose changed. All38mesh geometry+weights+transforms digests match; jacket/shirt/head/anatomy/weapon rest geometry unchanged. Bone lengths preserved (<0.2micrometre numeric delta), weapon matrix fixed. Wrist forearm-to-palm angle17.66degrees. Finger chains wrap around the fore-end without vertex warping.

V15 reset cause fixed: active inherited `Shotgun_Equipped_Review` action detached; original action retained as editable historical datablock. `reload_verification.json` verifies reopening and frames1/2/1 against saved intended matrices with maxdelta0. No active action in frozen preview.

Dense CPU contact audit: no vertex deeper than2mm; maximum suspected overlap1.74mm, all five distal pads have vertices within3mm. Contact metrics are not visual acceptance. Fore-end and hand self-contact still need actual pixels; root may reject.

## Portable pose

`package/Hero_SupportGrip16_Animated.blend/.glb` contains exactly one newly keyed action `Shotgun_SupportGrip16`; this is an optional portable skeletal pose, not a posed-only replacement.

Neutral/rest model remains sibling `hero_fullshirt_v14/package/Hero_FullShirt14.glb` (SHA `70bfb98515e858d8dbaedc4b6db731775e97d9f7a93fdb06b3b27d1826cc0a0c`).33modules/49bones. `Shotgun_SupportGrip16_Profile.json` contains exporter-derived49Unity quaternion deltas and exact weapon world matrix. GLBanimation independently reimported at frame1, all33surfaces within documented tiny-weight-pruning displacement bound+5micrometre numeric allowance. Max measured surface error14.75micrometres. This verifies portability, not visual/runtime readiness.

No Assets, Unity launch, renderer, commit or push performed by worker. All geometry jobs2threads/hard120s.
