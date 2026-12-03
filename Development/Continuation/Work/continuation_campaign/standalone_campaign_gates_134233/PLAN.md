# GP-001 / GP-003: exact Windows acceptance still required

Read-only audit,3Dec after panel134233. No Unity/player launches, save installs, Assets edits or finding closure. `AUDIT.json` records actual source and checkpoint hashes. `parent_gates.py` accepts six exact purpose-bound parents and rejects all30cross-purpose combinations.

## Evidence already accepted in Editor

| Scope | Native evidence | Remaining distinction |
|---|---|---|
| F2 combat station denial |101002 from093303: E87/3 unchanged; H100/2; E2/E3 unchanged, bossactive | Exact release still open; F2 postboss refill not shown by this probe |
| F3 combat station denial |114318 from103329: nativeBossStart, actual100→80damage, E/H/E/E | Exact release still open; F3 postboss refill not shown |
| F4 combat station denial |122357 from120841: exposed rear route, actual100→83, E/H/E/E | Exact release still open; glass rail formerly prevented damage at old waiting point |
| F4 station after defeat |123955 HP83/charges2→100/3; whole run laterSTOPPED without checkpoint | Scoped refill accepted, not a successful complete run |
| F4 valid pre-final parent |124825 native fight/health70→100 and authored save | Charges already3; do not claim charge refill in this run |
| Victory resume |122102 from121658 reachedVictory on resume |121658 is already inside opened exit; no new final passage or final-save/menu proof |
| Cabin panel |134233 six1080/720 native frames andF3arrival | Editor design accepted; other ENV-01 signs and exact release open |

Current code checks BossActive before each F2/F3/F4station refill. F4CompleteFloor requires defeated boss and verdict, setsFinished, saves, then opensVictory; savedFinished restoresVictory. Source support is not native release proof.

## Build and input gate

Current exact release Assembly-CSharp SHA remains `6feb4a0ae02881829b3abded54eca4c99a4fbf024411b97a1f769ab41d5275a9`, matching old6581e46 build receipt. It predates current panel/character integration. Final root must build approved current sources and record source/scene/model manifest, EXE, Assembly-CSharp, data hashes; confirm shipped files match the tested artifact. Installer must be rebuilt from that exact payload and installed-file hashes compared.

Ordinary WindowsBuildPipeline uses CleanBuildCache|DetailedBuildReport, no Development flag. Exact release has no Unity.Pipeline.dll. The Editor-only C# observer cannot be run against it without changing the product. Do not silently add Pipeline, inject a driver, invoke gameplay callbacks, fabricate save fields or call menu capture/Play callback a native campaign test.

Use a bounded root-owned Windows input harness on the exact player window/PID with actual foreground. Abort immediately on foreground loss; historical foreground failures remain real and must be solved before route input. Private-desktop screenshot/Play readiness alone does not solve native keyboard/mouse control. Root owns launch/timeout/exit/restore; keep existing resource ceilings, one game process, no concurrent Editor.

Before each route: snapshot both game/editor preferences, save/main+bak+tmp and character.json using current protection logic; install only exact genuine checkpoint bytes; record parent report+checkpoint hashes; verify no active game/Editor and no pending owned snapshot race. After exit: exact byte/preferences restoration and native process outcome. Store screenshots only in TEMP, no recovery/saves in repo.

Existing `release_checkpoint_audit/audit_release_checkpoint.py` is a reference, **not ready for these routes**: accepts older watcher manifests, hardcodes older menu coordinates, lacks character.json backup and current TEMP-run exclusion, and only performs W/S/look/save. A new sibling should import these purpose gates, validate current UI coordinates from fresh images and implement the requested route. No blindly reusing old launch commands.

## GP-001 route

Use `parent_gates.py finale_continuous_passage`:124825 SHA958987915dcbd35a705f6e938ada53903d545c7f22ee69f4dde89da86185011c. Boss defeated/inactive, Verdict0, Finishedfalse, noExitOpened, at medical station outside final portal. NativeContinue must first match floor/inventory/health/position. Do not use121658 for this test.

1. Walk to Viktoria and sign one actual verdict by nativeE. Record the chosen result. No directSignVerdict/CompleteFloor.
2. Walk to final exit and pressE once to begin the actual presentation. Observe opening, then physically pass through the exit. Do not pressE again to use the explicit accessible skip, and do not pause-save mid-exit: that previously split the observed transition.
3. Keep observing untilVictory. Capture fresh1080/720, correct final tower/selected-verdict text, stats and usable buttons. Read the actual game-authored save: CurrentFloor4, BossDefeatedtrue, Verdictmatches, Finishedtrue, preserved progress/inventory and valid positions. Archive only provenance/SHA, keep save bytes outside repo.
4. Click nativeVictory MainMenu, then nativeContinue: returns to the completed campaign screen with the final state. Close and relaunch the **same fingerprinted EXE** with this exact final save and verify the same result. This creates the eligible final-restart parent; none of the six pre-final parents substitutes for it.
5. Test NewGame as a separate guarded branch after preserving final save. Require normalF1start and expected reset, then restore owner data. Both verdict branches are valuable; do not manufacture a second verdict by editing JSON.

121658/122102 remain a separate legitimate already-entered-open-exit resume regression, never continuous-pass evidence. Full1→2→3→4 campaign remains another overall acceptance gate; checkpoint routes cannot close it.

## GP-003 routes

| Purpose-bound parent | Route |
|---|---|
|093303 F2activeMax, HP87/coffee3 | NativeContinue, allow neutral grounding (saved pose is airborne), walk to actualCoffee. E must not heal/refill; nativeH consumes one existing charge; E2/E3 separated≥1.2s must not refill. No shots needed. |
|103329 F3ready objectives, bossinactive | NativeContinue, ordinaryBossStartE, wait for realdamage, walk toCoffee; E/H/E/E as above. Failing to receive damage is inconclusive, never fake damage. |
|120841 F4activeWarden, HP100/coffee3 | NativeContinue, ground naturally, move via actual rear connection near(10,3.25,-22) to exposed drone fire. Old front/east rail location blocks projectiles. After realdamage walk toMedical; E/H/E/E. |

Each gate needs actual active undefeated boss, station interaction identity/prompt, missingHP beforeE1, unchangedHP (damage may reduce it) and charges afterE, explicit refusal text, one-chargeH consumption, no charge refill in laterE attempts. In exact release use fresh HUD/banner pixels and genuinely authored nativePauseSave readbacks when needed; no runtime introspection/injection. Actual input and saved observations must agree. Keep the boss alive during the denial probe.

Then verify noncombat availability with genuinely missing health/charges. F2prelift125705 has missingHP74 and can test postboss health before exiting. F3needs a new native postboss branch before verdict/exit, or a separately scoped precombat availability check; no existing postbossF3parent is asserted here. F4Editorpostboss restoration is proven by123955; exact release should repeat naturally from120841 through defeat, then station before verdict. FullHP/fullcharges cannot prove refill. Each new authored checkpoint must receive its own receipt/SHA/purpose gate.

## Closure

GP-001 needs final passage→Victory, final save persistence, native menu/Continue and exact currentEXE. GP-003 needs all three active-combat release probes plus unaffected noncombat supplies evidence. Record scopedPASS/FAIL; do not close either from compilation, startup, Editor-only screenshots or old installed payload. No new Unity/player session or save installation was performed by this audit.
