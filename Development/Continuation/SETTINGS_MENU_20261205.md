# Display, menu seam and quiet startup — 2026-12-05

## Installed source

- Display modes come from the monitor, deduplicated by dimensions, plus desktop/current dimensions. The compact selector stays within the existing cream settings row. Actual window mode drives the fullscreen toggle and label, including externally changed modes. Window resizing/maximization enabled in project settings and production builder.
- All four audio defaults and invalid-value fallbacks are 50%. Existing saved choices are not migrated or reset. MainMenu track has a separate 0.25 amplitude trim, applied before Play and retained on outgoing crossfade decks. Existing 1.25s SmoothStep starts from zero; Office/Boss track gains unchanged.
- F1 OfficePortal_SolidHeader width reduced from 3.76 to 3.70 in one serialized transform and its builder. Removes 30mm coplanar overlap with neighbouring walls. No scene rebuild, material replacement, camera/artwork/model redesign.

## Observed verification

- Editor A/B: same camera, original and transient candidate, main/close-up. Root opened all four frames. Native exit0, exact owner restore, no source drift. Candidate removes the ragged overlapping seam.
- Fresh QA02: setup/build PASS, native exit0 and exact restore; original project settings restored. No BuildReport warnings.
- Native display writer/read: 24 monitor dimensions offered, actual 1080/720 windows, sizing/maximize window styles, resolution arrow callbacks, fullscreen callback, stale-preference regression, native 2560x1440 fullscreen. Distinct second process restores actual native fullscreen without intervening preference injection. Root opened 720/fullscreen/restart frames.
- Native audio defaults: real loaded 0.5 values, four actual sliders and 50% labels, actual three-deck volume traces, smooth fade, office/boss/menu transitions. Root opened fresh audio-settings PNG.
- Native saved audio: four real slider callbacks, Save, exit0, distinct new reader retains 1/1/0.85/0.95. No preference injection between processes; raw registry type/length/bytes and saves restored exactly. Root opened reader PNG.
- Native installed-source seam QA: unchanged 3.70 header and flush neighbours, main/close-up frames opened by root, native exit0/exact restore, clean log.
- Shipping build: production WindowsBuildPipeline, no Runtime Pipeline/Roslyn payload, zero build warnings, native exit0/exact restore. Isolated installer payload/shortcuts/uninstall restoration PASS. Exact shipping1080 and installed720 menu/Play-callback smokes PASS, fresh frames opened by root, no runtime/shadow-atlas findings. Package and smoke identities are collected in the companion receipt.

## Evidence boundaries and retained failures

QA is development instrumentation, not the shipping installer. Callbacks/window-state observations are not native OS mouse/keyboard tests. No new earned campaign claim. Audio source/DSP traces prove levels and progression, not subjective listening or observation of the earliest process audio buffers; first-call behavior is additionally checked against actual extracted production methods offline.

QA01 phase timed out and is not accepted; same editor exited0/restored state, its build/log preserved. Superseded by newly requested 50% defaults and fresh QA02, not resubmitted. Initial video report omitted nested fields through external JsonUtility; initial reader failed. Fixed external serialization to typed Newtonsoft, then reran both processes. Initial synthetic saved-high registry encoding was invalid; discarded and replaced by actual native slider writer/restart/reader. Original FAIL receipts remain unchanged. No product fix was hidden by these harness corrections.

Initial installed720 capture correctly used the owner's saved1920 mode instead of command-line720; dimension gate failed. Separate scoped display smoke removed only the three temporary display preference keys after raw backup, then verified actual720 pixels and exact raw restoration. The original FAIL/canonical summary remain unchanged; accepted run uses `smoke-display-installed720-01.json`. No shipping code/payload modification or screenshot resizing.

## Separate new requests

Owner requests Google Music for office ambience. Do not substitute downloaded libraries or procedural sine/noise assets. Generation candidates and their provenance remain separate from this settings build until reviewed/integrated. Owner requested a proposal for progressive F1 office opening, not automatic changes to story/gates/rewards. Total planned game:10 floors, first5 are the beginning; currently built4.

External staging: `D:/Codex/2026-11-30/x20/work/review_repair/`. Runs: `windows_qa_run_settings_menu02`, `windows_shipping_run_settings_menu01`. Native receipts/screenshots remain under TEMP; no private registry/save snapshots committed.
