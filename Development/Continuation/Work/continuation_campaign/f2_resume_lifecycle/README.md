# F2 Continue lifecycle diagnostic

Candidate only; no live acceptance yet. Frozen predecessor: `boss_los_route`.

091447 compared F2 cash 0/HP 100 against genuine084949 cash1575/HP81 before native restore had necessarily finished. F2 ConfigureScene sets Playing in Start; GameStateManager.Start yields one frame before ApplyPendingLoad, whose coroutine resumes after driver Update. Root's end-of-frame screenshot displayed Save loaded. This supports a timing hypothesis, not proof of a runtime save defect or a proven fix.

The candidate reads `_pendingLoad` through reflection and waits at most15s for the native pending restore to finish in the changed scene. It never waits for expected values. The exact original floor/cash/weapon-mask/health/position comparison remains byte-identical. Missing lifecycle field fails closed. Expected, actual, deltas, per-field checks, scene and per-frame pending state are recorded in the report before failure or acceptance. Gameplay/navigation/combat routines are unchanged.

Root must use approved live_editor with snapshot/restore and the genuine084949 parent report. `prepare_segment.py` only installs saves on explicit `--install-checkpoint`; worker checks never use that flag. Compile/mutation checks are CPU only. No Assets changes proposed until fresh live evidence distinguishes harness timing from real restore failure.
