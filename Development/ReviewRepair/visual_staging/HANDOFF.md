# Visual environment package — staged only

Ready for root integration. No live project files were written by this package.

## Verified

- 64 exact replacements across 9 source files; read-only installer preflight passes against current project (58 destination files).
- 16 GLBs, total 9,107,340 bytes, verified SHA256, UVs and zero non-manifold edges. All material faces single-sided.
- Every exported/reimported final GLB rendered at 1920×1080 and visually inspected. Corrected monitor stems, polygraph hinge and kiosk mounts; final evidence cases include latches, lid seams, hinges and handles.
- Editor sources and new helpers compile against GP006 staged Runtime: zero errors. Existing PlaythroughValidator.contractsPaid CS0649 warning remains.
- 30 EN/ZH screen textures, 15 material mapping rules in bitmap_rules.txt. Localization generator asserts zero untranslated Cyrillic.

## Integration order

1. Integrate GP006 department_depth Runtime, boss_reactor_material Runtime, audio_localization WorldSignLocalizer (with all 15 bitmap_rules entries).
2. Run `python -X utf8 install_visual_stage.py` for fresh read-only preflight, then root may run `--apply`. Installer verifies all replacements before writing, makes timestamped backups, and reads all written files back. Do not copy entire edited sources over parallel changes.
3. Rebuild F1 with Floor1SceneBuilder.BuildAll, F2 with Floor2SceneBuilder.BuildAll, F3/F4 with UpperFloorSceneBuilder.BuildFloor3/BuildFloor4. Rebuild registry. Refresh-only F1 path must also call SceneShadowBudget.Apply(1) and refresh the NOC display; full build already does both.
4. Run EnvironmentReviewValidator.Capture(path) on each scene and inspect fresh native 1080p screenshots. Run playthrough and final Win64 smoke/atlas logs through root's normal acceptance.

## Scope

ENV-01: 11 sign issues addressed, including F1 east/west column clearance, central gate mullion bridge, north lintel placement, ExitBlade rods and ceiling clearance, stair arrow font refresh, F2 entrance standoff and width, F2 workstation sign, F3 freestanding valve brackets, F4 archive/title heights and supply desk stands.

ENV-02: NOC screen is now real CAD housing, not a Unity Quad; F4 furniture replaced with detailed closed CAD. Existing ContactShadowAO Quad in SceneFixesUtility is a floor decal and must remain.

ENV-03: F2 sunset matches F1. F2 reception/product detail, F3 trading terminals with six screen contents and service-wall detail, F4 archive/evidence/intake fixtures. F3/F4 tables/cabinets face the room. Detailed reactor channels use the material name `Reactor ceramic channels` expected by staged runtime pulse changes.

LIVE-01/PERF-001: preserves baked and directional lighting; removes realtime point shadows; limits selected realtime spots to four at 512 resolution. F1 review's 104 shadow lights included 99 baked rectangle lights; actual atlas pressure includes StudioLight_Key point cubemap. Runtime wardrobe key now remains shadowless. KYC hologram clones preserve all maps and reduce only emission. Narrow static batching affects fixed architecture only, excluding door/hatch/shutter ancestors.

The helper's mechanical report is supplementary. It explicitly does not grant visual acceptance; root must capture all changed areas in the running game, including each new terminal, F1 signs, F2 sunset, F3 reactor and F4 archive/intake.

## Evidence

Per-model metrics and final asset hashes: manifest.json and models/*.json.
Final 1080p renders: C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-review-cad\*.png.
Original snapshots and exact source replacements are preserved beside this document.
