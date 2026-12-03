# Standalone menu QA v2: asynchronous screenshot completion

Staging sibling of frozen v1. Only root installs the replacement `StandaloneMenuReview.cs` and rebuilds. The launcher `run_menu_review.py` is byte-identical to v1. No Assets or live process was changed by the worker.

## Observed cause

Root's first exact-player run `20261203_142740_0e97b033` completed 11 rows, then exited12 because v1 checked screenshot existence after only0.3seconds/3frames. The failed `playing_fixture.png` did arrive:2,724,701bytes, valid1920x1080PNG, personally viewed as actual Playing/F1HUD.

- FAIL receipt write UTC:2026-12-03T11:28:09.551080.
- PNG final write UTC:2026-12-03T11:28:09.617395.
- PNG arrived66.315milliseconds after the failure receipt.
- Player log contains the QA failure and no other exception/crash evidence. Product prefs, Editor prefs and all saves/character restored=true.

The failure was a premature asynchronous-file check, not evidence that the game failed to render or load the scene.

## Changed capture handshake

Every request uses a fresh `name.attempt1.png`; one retry may use `name.attempt2.png` after2seconds. Total wait is at most5seconds. A candidate file needs the PNG signature, expected IHDR dimensions and complete IEND footer, then unchanged length and modification time for at least0.2seconds and two frames. The accepted attempt is copied once to canonical `name.png`; a late abandoned attempt cannot overwrite the accepted canonical file.

Between request and acceptance, every Update verifies expected screen/page, scene handle, state/UI instance IDs, ScreenChangedFrame and actual resolution. Pause must still be frozen; Playing/Eyecatch must still have a started shift. Any state change fails rather than accepting a screenshot from a previous screen. Receipt rows now include identity, request/completion frames, wait duration and attempts.

25route states, the explicit Playing/Pause fixtures, all prior authorization gates,85second runtime deadline and110second launcher watchdog remain unchanged. This is callback/render coverage; native input remains outside the claim.

## Verification

- Current player P.rsp CPU compilation:exit0. The fresh build removed Editor E.rsp, so no new Editor-context compile is claimed.
- Exact pure C# gate extracted from this candidate:21CPU checks passed. Cases cover the observed late-write reproduction, truncatedPNG, retry once, late first request, resolution mismatch, screen/scene/manager changes, minimumstableframes and5second deadline.
- The first test-harness compile attempted native runtime DLL references and failed before execution; it was corrected to reference only the required managed CoreLib/Runtime/Console/IO assemblies. Candidate player compilation passed.
- Test fixture images, generated testCS/DLL/RSP/runtimeconfig and binaries are intermediate staging only. Do not archive them.

Root must replace only the QA component, rebuild, run the unchanged launcher at both resolutions, inspect fresh screenshots and verify exact restore before acceptance. v1's failed live receipt remains failed and is not relabeled by this fix.
