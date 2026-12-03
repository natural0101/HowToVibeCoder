# V7b installation v4: validated 0–3s Idle

Status: prepared, not installed. V3 rig mapping, exact anchor lifecycle, all49-bone/REST/bind/weights checks and strict3-second loop guard remain unchanged. Candidate LOD0 now references the timing-only derived GLB; lower neutral LOD references are unchanged. Existing controller variants and builder logic remain untouched.

## Root launch and transaction

1. Take the normal exact QA preference/save snapshot.
2. Launch `python -X utf8 run_root_editor.py --allow-root-install` instead of directly launching live_editor.py. This wrapper executes the existing approved live_editor.py unchanged: private desktop, Job Object,20FPS/180s budget, post-exit QA-state restore.
3. Use the existing live evaluation connection to open clean F4 and run `atomic_check.cs`, then `atomic_install.cs`. After any error, close the private Editor. The existing watchdog also bounds the session.
4. The wrapper's finally runs only after Editor exits. Failed/incomplete transactions are restored through the root-proven closed-Editor restoration script, then every original touched file/hash or expected absence is verified. Successful transactions get exact installed-file hashes checked after exit; any post-exit drift triggers original-file restoration and exit2.

An in-Editor failure writes `closed-editor-restore-required.json` with the original exception and authoritative backup. No unload/native-cache gate blocks restoration and no in-Editor rollback is attempted. Final failure recovery is `root-wrapper-result.json` plus `post-exit-verification.json`. Successful file verification remains `POST_EXIT_INSTALL_FILES_VERIFIED_VISUAL_PENDING`.

The post-exit decision module has isolated branch tests: success keeps installed files; missing success or hash drift invokes restore+verify; failed restore never produces an accepted result. Tests never launch Unity or touch the real project.

## Timing evidence

Original binary keys begin1/24s and end73/24s. Derived keys begin0 and end3 exactly; only input times/accessor bounds changed. All geometry, skin, textures/materials and animation output samples stay byte-identical. Root live import/clone regression reproduced original3.0416667s failure and corrected3s looping pass; CopySerialized curve replacement is exact and persistent controller/clip assets remain unchanged during probes.

Fresh installed front/profile/LOD/Idle screenshots and standalone remain pending. The frozen V7b and V1–V3 packages are preserved.
