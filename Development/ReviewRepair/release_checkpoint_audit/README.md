# Exact release checkpoint resume audit

## Evidence boundary
Current WindowsBuildPipeline makes ordinary non-development BuildOptions.CleanBuildCache|DetailedBuildReport. ProjectSettings scriptingDefineSymbols is empty. Pipeline assembly constraints exclude Unity.Pipeline.dll from this release. Unity.Pipeline.Attributes.dll alone is expected and is not the runtime server. Adding ENABLE_RUNTIME_PIPELINE would change the build and is not used.

The full external C# input campaign runs in Editor. This harness separately audits genuine saves in the exact release EXE with ordinary Windows keyboard/mouse events. It must not be reported as a continuous EXE playthrough. No QA code goes into Assets or shipped Managed assemblies. No save JSON fields are edited.

## Capture genuine checkpoints while Editor input run is active

    python -X utf8 watch_genuine_saves.py --run PATH_TO_ACTIVE_INPUT_RUN

Read-only25ms watcher, snapshots only new byte hashes while report RUNNING, preserves actual autosaves from departures/arrivals/final into run/genuine-checkpoints with source timestamps, hashes, stage and floor. Stop before a second watcher starts. Capture output from a failed run remains valid checkpoint provenance but does not mean campaign PASS.

## Root-only native release check after fresh build and Editor run ends

    python -X utf8 audit_release_checkpoint.py --checkpoint RUN/genuine-checkpoints/NNN_floorX_HASH.json --out NEW_OUTPUT_DIR --dry-run
    python -X utf8 audit_release_checkpoint.py --checkpoint RUN/genuine-checkpoints/NNN_floorX_HASH.json --out NEW_OUTPUT_DIR

Run one checkpoint per invocation; prefer latest F2 arrival, F3 arrival, F4 arrival and final Finished=true. F1 departure verdict can be visually checked as well. Operator must allow the game to own the foreground during each bounded~35second audit. Foreground loss aborts input; active recent Editor input campaign blocks launch. No private-desktop simulated keyboard, no injected DLL or callback, no development server.

Sequence: genuine save installed verbatim with full product prefs/save backup; exact release fingerprint; launch1920x1080 with audio; native Continue click; capture; F2-F4 live W/S+mouse input; Pause/Save using native click; read back actual authored save and confirm floor/inventory/yaw/nearby position; Resume; screenshots; close owned Player and restore original bytes/preferences. Final Finished checkpoint captures victory without pretending pause-save is applicable.

UI coordinates derived from current GameUIManager1920x1080 canvas: Continue232,415; PauseSave955,516. Native save readback fails if layout changes invalidate clicks. Final screenshot requires root visual verification of actual full-campaign victory. All screenshot frames must be viewed by root; script status EVIDENCE_READY_VISUAL_REVIEW_REQUIRED is not visual PASS. Exception/crash/prefs restoration errors make FAIL.

No player launched during preparation. Python syntax and imports checked. Live check awaits genuine saves and root launch. Existing smoke_standalone.py remains the separate8-second readiness/health smoke; its old -captureMenuShot route invokes Play callback and exits, so it is not used for this release interaction audit.
