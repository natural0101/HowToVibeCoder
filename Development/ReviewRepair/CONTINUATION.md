# Review repair – live continuation

Goal remains active: all 28 findings, real 4-floor input playthrough, final fresh Windows EXE and installer; no Steam/GitHub publication. Root owns Unity exclusively. Project: C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity. Root work: this directory. Original review: outputs/independent_review/review_20261201_0215. The tracking.json still requires evidence-based updates; do not infer acceptance from pending/agent reports.

## Verified before current work

- UI-01 real Editor test PASS 676, original failure and after evidence under outputs/review_repair/evidence/UI-01.
- Wave1 runtime fixture test PASS172 (GP001-005, PERF002 etc), evidence outputs/review_repair/evidence/wave1. This is not a full normal-input playthrough.
- AUD-001 real playback/clock tests PASS, evidence outputs/review_repair/evidence/AUD-001. Audio/localization integrated.
- FPS overlay/wall handling integrated; before/after five-weapon captures exist under outputs/review_repair/evidence/FPS-01. Need final 95-degree +16:10 coverage after viewmodel replacement.
- Secondary UI theme integrated; preserve canonical MainMenu.
- GP006 different upper-floor objectives and upgrade spending integrated.
- Visual package integrated 03:12, initial environment frames in %TEMP%/teamon-codex-artifacts/vibecoder-review-environment/first. F2-F4 mechanical sign checks passed, but root viewed 8 shots and rejected density/light as below 4/5.

## Current root changes, 03:27 MSK

- Root installed model_audit source package (5 source files). Import settings and actual runtime texture audit still pending; default RGBA textures may exceed BC7 estimates.
- Root installed environment_density source package (6 Editor files). Gameplay agent owns original staging. New live builds/visual acceptance pending.
- First normal-input driver run `qa/run_20261201_032109` FAILED at basement entrance after falling through absent ground. No fixture/mutation workaround used.
- Root proved GroundHall and SplitFloor absent: Floor1SceneBuilder.BuildAll did not call the geometry that previously only existed in ApplySprint2SceneUpdates. Refactored shared ApplySprint2Layout and called it from full BuildAll before baking. Preserve this repair when touching F1 sources. Backups: backups/build_and_shadow.
- Root proved shadow budget wrote wrong field: URP Custom reads Light m_Shadows.m_Resolution, not shadowCustomResolution. Public enum setter rejects 512 in current Unity, so use SerializedObject exact Inspector field. Live write/read verified all four scenes: F1 3 maps at512, F2-F4 4 maps at512. Latest helper refresh_shadow_scenes.cs checks actual values.
- Root currently running rebuild_review_scenes.py: F1 BuildAll(true)+SceneFixes then F2/F3/F4 BuildAll. This also verifies shared F1 entrance call. Check rebuild-report.json and running shell before another Unity operation.

## Agents

- colab_gpu_assets owns character model repairs. Only imported batch was models/handoff/batch2_vram (5 GLBs); do NOT import cat batch1, revoked. Cat v4, Designer, Victoria, Coach/Remote/NDA/Max still undergoing genuine deformation/face repair. Await candidate manifest + inspected frames. L4 23GB Colab active, 96GB unavailable so far; no claim of 96GB use.
- visual_cad owns MOD09 hands/weapons/Hero and MOD10 archive. Latest optimized hands24k and atlases undergoing final closeups. archive_unused.py dry-run ready for four verified zero-reference old models; root has not applied. Their env CAD package already integrated earlier.
- gameplay_gamefeel delivered model_audit and environment_density; currently idle. Both source packages root-integrated, no live acceptance implied.

## Unity control and state

- Unity Editor main PID35708, launched on private desktop by live_editor.py (Python holder PID3732). Use cli.py/evaluate. After source mutations call AssetDatabase.Refresh explicitly; hidden Editor autoRefresh alone does not compile promptly. Inspect console/status after refresh.
- cli.py parses one JSON value; avoid directly returning arrays (CLI emits NDJSON). Wrap arrays as `new {items=...}`. Failed parser does NOT mean eval failed; read back before rerunning mutations.
- Snapshot work/qa-session-state.pickle exists, final restore only after exiting owned Unity and Player. Do not overwrite it. It holds original game prefs/save.
- QA driver prepare_input_run.py creates external launch-full-run.cs; requires fresh F1 MainMenu, HasStartedShift=false. Initial Play callback only; all later actions InputSystem mouse/keyboard. Failure screens and CSV are real input evidence, not visually posed captures.
- Start input QA after scene rebuild: open F1 outside Play; set_auto_tick and set_run_in_background; editor.playmode start; prepare_input_run.py; eval launch-full-run.cs. Read report path. Driver own stop restores saved bytes. Need inspect and correct production or navigation causes on failures, never inject progression/HP/inventory.

## Remaining acceptance

1. Finish rebuild and inspect env density after frames; ensure F1 signage/ServerRack included and canon intact. Correct collisions at source if fitout guard fails.
2. Start normal-input campaign and follow it; reserve Editor while running. Independently inspect models/docs while it plays.
3. Integrate final character/viewmodel candidates after visual acceptance; importer anisotropy/bounds/LOD + live GPU format/memory budget. Rebuild affected scenes and registry.
4. Final FOV/aspect, UI theme, ZH all floors, all sign closeups, boss pre/intro/defeated frames. Final required regressions once coherent.
5. Fresh standalone build, real Player.log shadow/perf measurements each floor and live checks. Fresh installer built+smoked with original state restored; only then close findings against their exact criteria.

## Latest verified update — 03:50 MSK

Owner's newest request: main Hero must be rebuilt to production quality; old weight-only repair is visually REJECTED. Root inspected both Blender closeups and fresh Unity wardrobe: melted jacket/lapels, pillow-like collar, faceted hands. `visual_cad` now rebuilds from original MPFB anatomy + new tailored jacket geometry, preserving 19 bones, Mat_Hero_* and sockets. Fresh BEFORE: %TEMP%/teamon-codex-artifacts/vibecoder-review-ui/hero-before-rebuild/wardrobe_1920x1080.png. Do not mark the current Hero accepted.

Root integrated 17 viewmodel/Hero GLBs with install.py (backup 20261201_033952), plus batch3_leviathan. Examined Leviathan turnaround, arm deformation and joint closeup; candidate is in Unity, final runtime acceptance pending. MOD10 archived exactly 4 proven-unused GLBs + meta with archive_unused.py (68,640,940 bytes) into project AssetArchive/Review_MOD10_20261201_034001; active fallback parts retained. Rebuilt registry. Source import/compilation clean.

Integrated task_lighting/apply_lighting.py and rebuilt F3/F4. Captures/locale+mechanical checks: %TEMP%/teamon-codex-artifacts/vibecoder-review-environment/tasklights. Root viewed F3 trading and F4 archive; cabinet fronts clearer, still needs final environment score. All 3 locale checks PASS.

Root added `GlbTextureOptimizer.OptimizeSelected(string[] paths,int maxTextureSize=4096)` through scoped_texture_patch.py (already applied; do not rerun). It validates exact paths, backs up GLB/meta, uses isolated Review_<max> texture dir and explicit Standalone BC7 preserving source resolution; skips remap probe to preserve existing maps. Applied to 16 weapons/FPS + batch2_vram + batch3_leviathan. Probe actual fps_hands_belt GPU payload 5.0 -> 1.6667 MiB with same 24k tris and weights. Matrix-covered 15 assets 223.542 ->58.253 MiB; other 7 selected models need custom coverage beyond historical matrix. Records in backups/scoped_textures. Hero excluded from texture pass pending rebuild. `ModelReviewImportSettings.Preview/Apply` still NOT run; all imported aniso still1 and many offscreen policies need work. Wait for final character candidates before full import policy pass.

HUD simplification is live and compiled: permanent cash+heart/health; conditional stamina/coffee/bait. `%TEMP%/teamon-codex-artifacts/vibecoder-simple-hud/evidence.json` has fixture checks; root viewed calm1080/hurt720. Not a campaign proof. Do not rerun simplify_hud.py.

Latest normal-input run qa_tactics/run_20261201_034424 FAIL at21.39s: purchase net then immediate BFS cannot route to MacBook because real WestGate opens over .8s. No health/AI/etc bypass. gameplay worker produced qa_tactics_gatewait/launch-full-run.cs and prepared output run_20261201_034903 with actual WestGate.IsOpen wait. NOT launched yet. Existing run ended; original qa driver must not replace newer gatewait variant.

CURRENT ROOT OPERATION: FPS fixture capture running shell session8216 with fps_capture_final.py imported-models (40 frames, 60/74/95 plus wall at74, 16:9 +16:10). Leaves Play running, restores timeScale1/player enabled at end. Output `%TEMP%/teamon-codex-artifacts/vibecoder-review-fps/imported-models`. Viewed net74 clear1080 and belt95 clear1200; net left hand overlaps corner of slot1 (needs consideration); belt looks clean. After capture finishes, stop Play, open fresh F1, start tick/background/play, then launch gatewait input driver. Do not run imports or fixtures during normal input run.

Unity remains PID35708, hidden owned desktop. Console cursor2101 before texture scoped pass, zero errors then. Original prefs/save snapshot work/qa-session-state.pickle still must be restored after final checks, with owned Editor/Player closed. Goal active, no findings fully closed, no fresh final EXE/installer built.
