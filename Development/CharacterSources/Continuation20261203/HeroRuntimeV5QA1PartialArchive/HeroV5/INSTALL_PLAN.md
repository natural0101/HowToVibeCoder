# Root install and rollback: hero V5

Frozen source26b passed scoped root CPU front/minus45-right pixel review. V5 changes the canonical neutral model and its exact modelSHA in the existing profile only. All32 other modules, their geometry/materials/embedded texture bytes, rig hierarchy/rest transforms/inverse bind matrices, grip/rigid profile values and runtime C# are proven identical to V4. The breast-pocket finding remains open and unchanged. Source pixels are not Unity or standalone acceptance.

## Preflight and install

From hero_modular: `python hero_runtime_v5/install_root.py preflight` is read-only. It checks every frozen file and exact installed V4 guard, including the registry and existing GUID files. Installation must run only by root with this project's Unity closed:

`python hero_runtime_v5/install_root.py install --root-authorized`

Only two manifest changedFiles are written, with same-directory atomic replacements and paired restoration on a copy failure. No runtime source, GUID, scene or registry write occurs in the installer. Existing source archives remain untouched. Then use normal save/preferences snapshot and bounded private-desktop20FPS/180s/Job Object launcher. Never extend the session or start a second Editor.

## Root acceptance

Each phase needs a fresh run ID and normally a fresh bounded session, plus exact save/preferences restore after exit. All phase entry points verify exact V5 payload hashes.

`python hero_runtime_v5/run_review_phase.py hardware --run-id hero-v5-hardware-live01`

This opens F1 from clean Edit Mode, performs scoped registry refresh before Play and records its post-hash, then exercises hardware. Driver/hardware production code is unchanged; this import check confirms the real imported V5 prefab still satisfies the contract.

`python hero_runtime_v5/run_review_phase.py neck --run-id hero-v5-neck-live01`

`python hero_runtime_v5/run_review_phase.py wardrobe --run-id hero-v5-wardrobe-live01`

`python hero_runtime_v5/run_review_phase.py runtime --run-id hero-v5-runtime-live01`

Neck applies pose/materials, waits6 advancing real frames, then captures original/no-normal/unlit/gray/geometric-normal front andminus45 views. Viewport guard plus actual green-neck mask must pass. Wardrobe preserves scoped canonical refresh/cosmetics/architecture tests, then waits6 real frames before neutral and each of8palettes. Runtime uses actual RemotePartnerAvatar,18frames per state, yaw/±45aim, grips/mount, rigid visibility and12exit/reset states. Wardrobe/runtime captures now also emit independent actual SMR neck masks. Every applicable color PNG and `_skin_mask.png` must be opened by root. A mask/viewport PASS does not replace visual acceptance.

After the real-frame settling interval, each capture first warms the actual renderer with one discarded render, then records color and same-renderer mask without pose writes. Neck/wardrobe deadlines65s; runtime75s. Root wrappers poll asynchronous final receipts and invoke scoped cleanup in finally. They do not launch or extend Unity. TEMP holds all pixels/receipts. Failed run folders cannot be overwritten. Hardware, registry, wardrobe, neck, runtime and cleanup snippets CPU compiled; no worker Unity run occurred.

Installer offline tests passed8scenarios on synthetic staging fixtures: exact baseline, foreign baseline rejection before writes, two-file install with preserved GUID, foreign payload rollback rejection, untracked registry rollback rejection, tracked registry restoration, paired restoration after an injected second-copy failure and frozen-file tamper rejection. No real repository writes occurred during tests.

The V4 ab03 rerun is unnecessary: accepted V4 front A/B established causes, while its posed ab01/ab02 images were invalid and remain preserved. V5 must prove actual frame/render correspondence with the new masks. Exact Windows EXE, installer and full campaign remain separate root gates.

## Rollback

With target Unity closed:

`python hero_runtime_v5/install_root.py rollback --root-authorized`

Rollback accepts only exact V4/V5 payload bytes, verifies preserved GUID/code files, and restores the original two files from root_rollback. If registry changed, it restores the baseline only when current bytes match the post-hash recorded by this package's successful registry phase; any untracked change blocks rollback for inspection. No files are deleted. Root must reimport and verify V4 afterward. No release publication is authorized.
