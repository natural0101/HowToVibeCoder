# Root-only combined diagnostic and V11e capture

Run only in a fresh root-owned bounded private Editor, using the existing root wrapper with its90-second phase ceiling and the unchanged180-second Editor watchdog:

`python D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_v11e_combined_probe/run_combined_phase.py --run-id v11e-combined-live01`

The sibling phase limits itself to min(80seconds, Editor age135seconds) and refuses an initial remaining work window under50seconds. It never starts/exits Unity itself; the existing root wrapper owns graceful exit and live_editor owns exact preference/save restoration. Inspect both afterward.

Order: exact12-file V7b guards, clean F4 Edit, baseline console counts, `dirty_read_probe.cs` **before State/preflight or Play**, verify the returned output file and copy its complete JSON, advancing Play frames, then only three transient V11e views (collarExtreme, hemMid, fullIdleMid). No installation, AssetDatabase import/save or dirty reset is present. Existing frozen phases and candidate files are unchanged.

Every run requires a fresh ID. The phase copies capture snippets into its own unique run folder, changing only output paths to a matching unique TEMP folder. Original capture scripts are hash guarded. PNG, inner capture JSON and outer preview JSON must all exist; both JSON readbacks must match the returned results. PNGs stay in TEMP; their hashes and paths are recorded.

`runs/<run-id>/phase.json` is written atomically at start, after the probe, after each capture, and in finally on success/failure. It includes the copied dirty-probe file/hash, three capture JSON copies, source hashes and all12 owning-file before/after hashes. A populated report does not imply visual acceptance; root must open the fresh PNGs. Dirty flags are diagnostic output, not permission to clear or bypass them.

The output JSON may report RUNNING if an external watchdog kills the Python process before finally. Do not treat that as completion; the root wrapper receipt remains authoritative for phase termination. Offline tests cover returned probe path/file/JSON/count checks and guaranteed failure-report persistence without Unity.
