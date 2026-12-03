# GP-001: exact-release final passage candidate

Prepared by worker without launching Unity/player, changing Assets, product saves or preferences. The code is a candidate until root performs its first native session. No existing receipt is relabeled. Default command is read-only.

## Root phase

1. Finish the current owned Editor; verify the exact restoration receipt. Do not run this alongside Unity or any other player. Do not rebuild/install concurrently.
2. Read `preflight.py` output. This phase is locked to the currently stable installed release with Assembly-CSharp SHA `4592bad6a1954bd246ae97210954dbf33a9f2a323fb2668a06fdc0a9b544c4a6`. Later source Hero changes are not in that assembly/player payload; this is a final-campaign gate on that exact release only.
3. Root launches `python run_finale.py --run` from this folder. One global 180-second ceiling includes both player launches. Root alone launches. Ordinary visible desktop is necessary for real OS input; this is intentionally not the menu callback private-desktop method.
4. The player gets normal visible startup. There is no `SetForegroundWindow`, Alt retry, desktop switching or input injection into Unity. If natural owned focus is absent after five seconds, or is lost later, the run aborts immediately and restores state. Do not repeat forced-focus experiments. A root/operator-launched focused session would be a distinct next approach, not an automatic retry.
5. Read the resulting receipt, exact restoration, complete payload equality, logs and exit codes. Open every important fresh frame using `view_image`: loaded F4, verdict prompt, closed exit, actual leaves during opening, cabin entry, Victory, MainMenu, Continue and fresh-process Continue. Source coordinates are used for buttons and authored save changes verify their effect; screenshots still require visual acceptance. A screenshot filename is never screen-state proof.

The launcher has two CPU affinity bits, two job workers and kill-on-close Job Objects. It snapshots both product and Editor prefs, all three save variants and character.json before installing the exact genuine checkpoint. Recovery snapshots stay private in TEMP. All process-tree members must be gone before restoration. Current shipping FrameBudgetController caps focused Playing at60FPS and menu at30FPS; the environment flag only caps Editor at20FPS. This phase does not claim20FPS or performance headroom and does not change shipping code to obtain a different cap.

## Genuine parent and scope

Parent124825 is living F4, HP100, charges3, cash6125, owned63, boss defeated/inactive, Verdict0, Finishedfalse, no ExitOpened and position(16.211,.08,-2.746). Parent hash `958987915dcbd35a705f6e938ada53903d545c7f22ee69f4dde89da86185011c` is validated against its original successful report. Original parent121658 is specifically ineligible: its exit was already open and player already inside. Run122102 proves resume of that state only.

Native route follows actual historical ground-level trajectory samples from124825 reversed back to the arena, then121658's verdict approach. These are hints, not a guarantee of current collision clearance. The new route uses keyboard/mouse only, and Pause Save provides game-authored pose readbacks. No runtime reflection, callbacks, fields, teleport or injected QA component. A bounded missed waypoint or aim aborts with evidence; no blind jump recovery.

At the left lectern, real E signs Verdict1 and cash becomes7925. A repeated E must leave cash unchanged. Then native movement reaches(0,-20.4), faces the exit, and authors the last pre-exit save. Continuous stage starts with exactly one E on ExitStation. It has no Pause/Save/reload/second E until Victory. Runtime source gives9.5seconds dialogue,2seconds actual leaf travel and6.3seconds final thanks; a second E would be the accessible skip and is excluded here. Screenshots every2seconds document opening. After14seconds, native W crosses the cabin boundary; final save must be authored by CompleteFloor with Finished=true, Verdict1, ExitOpened and positioninside(|x|<1.15,z between−27.3 and−23.55).

Finale saves before showing Victory. MainMenu/Continue and a second process/Continue must display Victory again with unchanged final save bytes. Any `[LunExit]` fallback, crash, exception or save failure invalidates this gate. Final-save booleans alone do not prove visible Victory or opening: root reviews pixels.

This is targeted postboss F4 acceptance, not a continuous full four-floor standalone campaign, boss/healing test, asset acceptance or performance benchmark. Fresh source changes require a separate rebuilt exact-player gate.

## CPU checks

`python check_contract.py` covers parent eligibility, false-positive rejection for saved pose/door/finish/verdict/reward/HP/inventory/coffee and absence of force-focus calls. `python run_finale.py` is read-only preflight. No live-run success is inferred from either.
