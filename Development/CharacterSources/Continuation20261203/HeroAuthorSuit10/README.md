# Hero author suit10 — partial visual pass, incomplete character

Root reviewed the fresh `shotgun_left` image: substantial garment improvement, no previous torn white protrusions on lapels, collar or chest. **Only this garment view passes.** Full shirt, opposite angle and runtime acceptance remain open. Grip remains visually wrong and belongs to a separate task. No Assets installation or GLB package.

`ROOT_REVIEW.json` is the latest status; original CPU receipts and handoff describe the earlier pre-review checkpoint and are retained as evidence. The preview blend is byte-identical to the reviewed staging file. All11 image resources are packed inside it. Old/rejected sources were not deleted.

## Contents

- `Hero_Suit3_Preview.blend`: editable control cage and25derived garment modules on unchanged49-bone hero/shotgun pose.
- Original author cage:8527vertices/8125quads; global subdivision before partition preserves479seam vertices exactly in the current pose.
- `Inputs/Hero_Shotgun_Review_v8.blend`: immutable identity/rig/pose input, not an accepted old garment.
- `NativeBuilder/`: exact anatomy generator plus relative-path adapter; reconstructed13380body vertices match the current reference exactly.
- `SourceResearch/`: untouched CC0 OBJ/MHCLO/MHMAT/official thumbnails, source metadata, download receipts and research. No CC-BY garment assets included. Official thumbnails are source assets, not QA screenshots.
- Build/check/root-review scripts use archive-relative dependencies. Requires the established Blender5.1/MPFB environment. Native fit output is retained so reconstruction does not require network.
- `SHA256_MANIFEST.json`: per-file SHA256, source hashes and path-only adaptations. The manifest excludes itself.

## Resource and review contract

Worker scripts: CPU geometry only,2threads,120seconds hard limit. Root alone renders, one view per invocation, CPU2threads/8samples/90seconds via `run_root_review.py shotgun_left` or `shotgun_right`; output goes to TEMP. No local GPU, Unity or release publication by this archive.

## Remaining garment work

Suit3's shirt is an insert/collar, not a removable full back-and-sleeves garment. Next work must use an adequately licensed CC0 pattern with underlap, preserve anatomy and the partially accepted jacket's outer geometry, then pass a fresh root visual gate. Do not reinterpret a successful CPU check as character acceptance.
