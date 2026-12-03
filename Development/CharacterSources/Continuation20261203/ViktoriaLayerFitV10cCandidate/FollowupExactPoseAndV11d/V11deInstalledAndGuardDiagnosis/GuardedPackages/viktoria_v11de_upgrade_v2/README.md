# V11de guarded in-place upgrade, scope correction V2

Status: staged and offline compiled. Not installed or standalone accepted.

## Why V2

The first global IsDirty gate rejected a clean fresh root session before backup or import. The metadata-only probe recorded 637 persistent dirty objects before opening F4: 15 canonical Viktoria materials and 622 unrelated objects, including Unity builtin scripts, shader resources, font atlases and other scene GLB materials. Treating every engine dirty bit as an owning-file edit was an overbroad guard. No ClearDirty, SaveAssets or blanket ID whitelist is introduced.

Strict dirty validation applies to the original twelve owning files. Known dirty material identities and all full normalized properties must match the frozen material contract; any other owning dirty asset rejects. Unrelated persistent dirty objects are not modified: metadata/dirty identities, full material digests, texture content/update markers and actual source-file hashes must match before/after. New dirty objects or any drift reject. Mesh fingerprints use read-only native buffers and variable bone-weight APIs. Mesh JSON serialization and legacy boneWeights are forbidden.

All twelve source/meta/scene/native-animation files are backed up and verified before importing the unchanged canonical LOD0 file. The predicted clean state of all fifteen materials must match in full, dirty owning assets must be zero, and exact original geometry/weights must validate. Only then can install mode copy exactly three candidate GLBs in the same evaluator call. Failures require closed-Editor recovery through this package's wrapper. Root owns all launches and writes.

## Root commands

Use a fresh normal QA snapshot. Launch through this package run_root_editor.py --allow-root-install, which invokes the unmodified approved live_editor.py (20 FPS, private desktop, 180-second watchdog and exact preference/save restoration).

Inside that owned Editor run:

python -X utf8 D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v11de_upgrade_v2/run_atomic_phase.py --mode check --run-id v11de-atomic-v2-check01

The phase reserves at least 35 seconds before the watchdog and queues Exit. After actual check success and root wrapper recovery/restore verification, a fresh session can use --mode install with a fresh run ID. Review only the affected installed cloth scopes using the already compiled installed_review helper in sibling viktoria_v11de_upgrade; its exact installed source hashes match this mixed candidate.

## Exact payload and acceptance

LOD0 V11d Time0, LOD1 V11d Neutral, LOD2 V11e cap-adjacency Neutral. Existing scene, metas, one49-bone rig, three29-module LODs,15 shared materials and native three-second Idle must remain unchanged. Root accepted fresh transient collar, hem and idle views by scope. Dark/mottled skin and two pre-existing far sleeve extreme pose inversions remain open. No whole-character, natural LOD switch, installed, standalone or owner acceptance is implied.

## Checks

Offline Unity-reference C# compile passed for all five source files. The unchanged actual C# material policy passed9 positive/negative cases; unchanged recovery routing passed6 cases. Actual recorded global inventory partition passed637=15+622, with no dropped persistent dirty objects. All twelve owning hashes and six candidate/patch hashes verified. V1 frozen sixteen-file package is unchanged. Check01 failure and the global inventory remain in V1 as append-only evidence.
