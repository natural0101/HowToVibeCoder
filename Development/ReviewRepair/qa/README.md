# Full campaign input QA

External C# driver for an already running Editor Play Mode or desktop Development Player with Unity Pipeline. Nothing here launches Unity, edits runtime source, teleports the player, awards money, injects inventory, disables AI/hazards, resets the RNG, overrides time, or calls damage/progression methods.

Only the initial `Btn_Play` callback is invoked directly, as explicitly authorized. All later menus use synthetic mouse position/down/up; movement, looking, interaction, weapon selection, fire, reload, jump, coffee and soldering use `InputSystem.QueueStateEvent`.

## Prepare

Start the intended game manually through the root agent. Required initial state: fresh Floor 1 Main Menu, `HasStartedShift == false`; GP006 and its rebuilt scenes should already be integrated for the default run. No automatic scene reset occurs.

```powershell
python D:/Codex/2026-11-30/x20/work/review_repair/qa/prepare_input_run.py
```

The command performs a static mutation audit, creates `launch-full-run.cs`, `status.cs`, `stop.cs` (the CLI `--file` accepts `.cs`, not `.csx`), and a timestamped output folder plus source hash manifest. It does not execute the game. Use `--legacy-flow` only for comparison with pre-GP006 scenes; that run does not accept GP006.

## Editor Play Mode

Run from the actual Unity project folder, or add its explicit `--project-path` to the CLI invocation:

```powershell
unity command script eval --file D:/Codex/2026-11-30/x20/work/review_repair/qa/launch-full-run.cs --timeout 30
unity command script eval --file D:/Codex/2026-11-30/x20/work/review_repair/qa/status.cs
```

The launch only attaches the external driver and returns the report path. The actual run advances with normal frames and can take tens of minutes. No `BatchPlayModeLoop`, `-quit`, `--async-method`, Editor-only tick pump, or long blocking eval is involved. Keep the Editor ticking in the background using its existing Pipeline setting.

## Desktop Development Player

Use the exact running process name discovered by the root agent, replacing `HowToVibeCoder` below. The runtime Pipeline must already be enabled in that Development build.

```powershell
unity command script eval --runtime HowToVibeCoder --file D:/Codex/2026-11-30/x20/work/review_repair/qa/launch-full-run.cs --timeout 30
unity command script eval --runtime HowToVibeCoder --file D:/Codex/2026-11-30/x20/work/review_repair/qa/status.cs
```

The script has no UnityEditor API dependency. Whether a particular build exposes the required managed game types through its Pipeline evaluator must be confirmed by the root's first launch; a Roslyn compile does not prove that integration.

## Stop and inspect

```powershell
unity command script eval --file D:/Codex/2026-11-30/x20/work/review_repair/qa/stop.cs
python D:/Codex/2026-11-30/x20/work/review_repair/qa/analyze_input_run.py D:/Codex/2026-11-30/x20/work/review_repair/qa/run_TIMESTAMP
```

Add the same `--runtime` for a Player stop. Stop removes the QA input devices and event handlers and restores original save/bak/tmp bytes. The last visible game state remains available for review. The evidence GameObject deliberately remains, preventing accidental duplicate drivers; after inspection the root may remove only `FullCampaignInputQA` before a new fresh run.

## Sequence and deadlines

1. Play, actual introduction, walk both basement stair flights (90 s).
2. Visit Veronika, catch/deposit live frogs, buy net, earn $1370, buy soldering iron, Micro-Uzi and security pass through the shop (1800 s).
3. Walk to repair panel, input the soldering sequence, defeat F1 boss with live weapon fire, mouse-click dossier verdict (600 s).
4. Actual lift to F2 (60 s).
5. Frog intake, microwave/foosball/blanket/ring-light counters, live fire on four employees, E processing, archive and interview (900 s).
6. Live fire on Max's monitors/body, E verdict (450 s).
7. Actual lift to F3 (60 s).
8. Real fuse pickups, power panel, valves II/III/I, quote confirmation (600 s).
9. Wait for natural overheating, E cryo valve, live core fire, settlement (500 s).
10. Actual lift to F4 (60 s).
11. Three remote audit terminals, service-token conclusion, two keys, polygraph, three live laser controls (750 s).
12. Start Warden, physically climb stairs, shoot camera drones, descend stairs, live body fire, E verdict and exit, visible final Victory (600 s).

Every low-level navigation/interaction/combat operation also has a bounded timeout. Global wall-clock limit is two hours. Pause and Settings send neutral input and suspend the driver’s coroutine and local deadlines; the operator resumes through the normal game UI. The global wall limit continues during pauses. Death, runtime error, no physical route or failed action produces `FAIL` and a screenshot; there is no silent reset, heal, flag fix, teleport or direct damage fallback. Initial movement policy uses collision-tested grid routes, with explicit coordinates only for authored stair flights. Moving targets cause bounded replanning.

## Evidence and limits

`campaign-input-report.json` records every stage, actual floor changes, real `OnWeaponFired` events, earned-cash events and banners. `frames.csv` records real elapsed frame time, position, health, cash, weapon, fire/keys and boss HP each frame. PNGs capture the existing player view at transitions, stage starts/ends and failures; no camera is moved for screenshots. Save files are backed up in memory and restored on stop/completion; abrupt process termination cannot execute cleanup, so the root should retain its normal external save backup as well.

Planning and file logging have overhead. The analyzer excludes planning/menu frames but this remains a diagnostic trace, not release performance certification. Visual acceptance requires opening the recorded PNGs. Source audit and offline compilation only establish a runnable candidate: the complete route and tactics require a fresh live pass. A failure is an exact reproducible stopping point to repair, not permission to insert fixtures.

Existing `PlaythroughValidator` was unsuitable as full acceptance: it uses `Pose`, direct `CharacterController.Move`, direct equipment and an alternate-ending fixture. `Floor2NavigationValidator` and `UpperFloorsNavigationValidator` inject real movement/E but directly aim the camera and subdue AI/disable hazards. Their geometry algorithms informed this driver; their bypasses were not copied.

References read: installed Pipeline `Documentation~/commands/scripts.md`, `Documentation~/runtime-setup.md`; Unity craft `playable-loop.md`; current `GameInput`, `PlayerFPSController`, `WeaponSystem`, station/director and navigation-validator source.


## Preflight repairs after GP006 integration

- Launch requires the actual Floor1_Entropic scene, a fresh menu, all four loadable
  campaign scenes and GP006 API/enums for the default flow. Exactly one initial
  Btn_Play callback is allowed; later callbacks are prohibited by the static audit.
- Gameplay mouse fire and movement are gated to Playing outside the lift. Modal
  transitions cannot convert a held Uzi trigger into a UI click. UI click holds are
  bound to the exact screen where the click began.
- Pause/Settings send neutral input and suspend the driver’s own virtual deadline
  clock, without changing Time.timeScale or any game state. Normal game time and
  real wall time are never overwritten. The CSV fire column records injected fire.
- F1 second stair flight reaches its full-height top before turning into the office.
  Every waypoint verifies actual floor height; the driver never repairs the pose.
- F4 staircase entrances and upper galleries use collision/ground-tested grid
  routes. Only the authored stair flight itself uses sequential walking waypoints.
  Automatic combat jumping is suppressed while walking stairs or using cryo valves.
- Hidden boss entrance colliders are waited on rather than treated as unreachable.
  A camera-off employee who hides again is revealed through a real ring-light E
  interaction; moving employees trigger fresh line-of-sight navigation.
- Every lift arrival verifies a new scene handle and the expected canonical scene.

These are static/source checks and offline compilation only. Live route, UI hit
testing, enemy tactics and player survival still require the root-owned full run.
Use the fresh `.cs` scripts. Old `.csx` files are archived under backup_preflight.
