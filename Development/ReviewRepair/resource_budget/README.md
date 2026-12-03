# Local resource budget — owner requested 2026-12-03

- Root live review only through live_editor.py: HTVC_AGENT_REVIEW=1, hard lifetime180s, owned descendants terminated on expiry. Do not extend or bypass this cap during unattended work.
- QA Play:20FPS, VSync off, medium preset in memory (2xMSAA,1024 additional shadow map, full render scale). Saved quality preferences unchanged. Set auto-tick interval50ms persist=false; stop/disable immediately after a capture/test.
- Runtime frame policy:60FPS Playing,30 menus,15 unfocused; saved VSync uses a compatible refresh divisor or software cap. QA20 overrides focus so private-desktop input checks can advance. VSync UI reads the saved preference, not the temporary budget divisor.
- No continuous reflection probe refresh or repeated camera capture loop. Full-quality acceptance remains a separate bounded capture; economy preview is not release art acceptance.
- Blender: no local GPU rendering unless owner explicitly approves a bounded run; CPU geometry jobs only,2threads,120s maximum. Agents notified.
- Existing QA saves/preferences snapshot required. Launcher now restores pending snapshot after owned Editor exit; prior receipts preserved. The first watchdog run predates this cleanup change; root restored that snapshot explicitly.

## Current evidence

Runtime+Editor offline compile PASS. Live QA:139frames/6.938seconds=20.03FPS, cap20/VSync0, MSAA2, shadows1024, scale1 confirmed. Ten whole-GPU samples34..42%, mean38%; earlier93% is not a controlled baseline. Other applications contribute to GPU usage.
Watchdog actual process exited after180s, nativeExitCode15; no Unity/Blender/game processes remained. Saved prefs/files restored exactly.

Standalone frame policy is compiled, not yet validated in a freshly built executable. No release/installer readiness claim.

Launcher additionally uses a Windows kill-on-close Job Object: losing/killing the launcher also ends its owned descendants. The process starts suspended until job assignment succeeds. CPU-only live job-close test PASS; no Unity launch needed for that mechanism.
