# Standalone menu QA candidate v1

Staging only. No Unity, player or build was launched by the worker. No Assets file was changed.

## Why a new opt-in route is necessary

The installed `GameUIManager` supports only `-captureMenuShot`: MainMenu screenshot, Play callback, exit. It exposes no external route to Settings, Pause or Wardrobe. The release excludes Unity.Pipeline; a development player with injected tooling would not prove the exact release. Two foreground attempts already failed. Posted Win32 messages on a private desktop are not established native InputSystem input and are not repeated.

`StandaloneMenuReview.cs` is an isolated proposed extension, not a change to the appearance or normal callbacks. Root decides whether to include it in the next exact player. It is dormant unless BOTH `HTVC_AGENT_REVIEW=1` and `-reviewMenuSuite <existing TEMP evidence folder>` are present; it returns immediately in Editor. It has no eval, network, arbitrary button, scene or path interface. All routes are fixed. Invalid paths/reparse points, pre-existing receipt and legacy hook collision reject execution. The runtime deadline is 85 seconds; the wrapper kills only its owned job at 110 seconds. Two CPU cores and 20 FPS are QA limits, not performance acceptance.

## Coverage and limits

- 25 actual render captures per resolution, 1920x1080 and 1280x720 in separate processes.
- MainMenu; Settings Audio/Video/Controls/Coop from MainMenu and Pause; both Wardrobe tabs from MainMenu and Pause; Play, Resume and return-to-main callbacks.
- Before each callback: active/interactable button, on-screen center, live EventSystem GraphicRaycaster first hit must belong to that same button. Then the actual `Button.onClick` runs. Every transition asserts the resulting screen and relevant active page.
- Playing and Pause entry are explicit `SetScreen` fixtures after the real Play callback. This does NOT verify Escape input, intro completion, native mouse/keyboard dispatch or campaign progression. It does NOT change settings values, connect LAN, exercise save/load, start Steam sessions or buy equipment. Other gameplay menus (Shop/Contracts/etc.) remain separate scope.
- The success status deliberately remains `CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING`. Root must view fresh actual screenshots, especially all four settings tabs and both wardrobe tabs at both resolutions, before visual acceptance.

## Root integration and execution

1. Review the isolated source and current repository state. If chosen, install only `StandaloneMenuReview.cs` into `Assets/Scripts/Runtime/QA/` and allow Unity to create its meta in the owned session. Include it in the new exact non-development player build. This changes the player fingerprint; never present results as covering the old executable.
2. Editor/player must have exited and the previous root `qa-session-state.pickle` must have been restored. Do not start a second state-using process while this driver runs.
3. Use the actual newly built or installed executable. Read SHA256 of its `HowToVibeCoder_Data/Managed/Assembly-CSharp.dll`, then run once per resolution:

```powershell
$player = 'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Builds/Win64/HowToVibeCoder.exe'
$assembly = Join-Path (Split-Path $player) 'HowToVibeCoder_Data/Managed/Assembly-CSharp.dll'
$expected = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash.ToLowerInvariant()
python 'D:/Codex/2026-11-30/x20/work/review_repair/continuation_campaign/standalone_menu_qa_v1/run_menu_review.py' --exe $player --assembly-sha256 $expected --resolution 1920x1080
# Inspect first receipt and restore result before the next invocation.
python 'D:/Codex/2026-11-30/x20/work/review_repair/continuation_campaign/standalone_menu_qa_v1/run_menu_review.py' --exe $player --assembly-sha256 $expected --resolution 1280x720
```

The driver never switches the visible desktop. It hashes the complete player payload before/after, snapshots both product and Editor prefs and the three save variants plus `character.json`, and restores exact bytes/values only after the owned process has exited and no other Editor/player is present. If a concurrent process appears, restore is refused and the private recovery snapshot remains in TEMP for root; do not start a new session until resolved. Snapshot, screenshots, logs and receipts are TEMP evidence and must not enter Git. The helper imports registry/save utilities from the existing staging `work/smoke_standalone.py`.

## CPU verification

`check_candidate.py` compiles against both current Editor and player response files without launching Unity. Roslyn uses two cores and a 120-second subprocess timeout. `check_guards.py` invokes real argument/guard code for wrong product, wrong assembly, active process, existing root snapshot and busy lock with native process creation prohibited. No user state is changed by those checks.

Docs read: project production skill/resources, Unity create-ui/uGUI guide; installed uGUI Button, EventSystem, InputModules and GraphicRaycaster pages. Exact installed project version is 6000.3.29f1; package code/docs take precedence over the generic skill's newer-version examples.

Do not archive generated DLL/PDB/RSP, guard-fixture EXEs, __pycache__, screenshots or recovery snapshots. Source, README, compile logs and JSON check receipts are allowed.
