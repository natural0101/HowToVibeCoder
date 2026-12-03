# Correct pending-load owner

Run112329 never reached a driver launch. The first read-only query timed out, and V3 correctly retried within the bounded budget; the next query failed because its reflection looked for `_pendingLoad` on `GameStateManager`. The actual declaration is `private static SaveData _pendingLoad` in `GameSaveSystem`; the proven campaign driver already uses that owning type. NonPublic|Static flags were correct.

V4 changes only the owning type in the read-only snippet. `run_campaign_phase_padding_ready_v4.py` and `run_healing_f3_ready_v4.py` import `play_readiness_v4.py`. Query timing,12second overall limit, original age140/180 boundaries, two stable MainMenu frames, duplicate-driver guards and at-most-once mutation are byte-identical to V3.

Verification reads current source and executes a standalone CPU reflection program against the actual compiled Assembly-CSharp.dll. The old owner returns null; the correct owner returns the private static field. The program does not read or write the field value and starts no Unity/game. The corrected snippet compiles. The19prior readiness/launch tests apply by exact unchanged-function proof. V3's live failure is preserved; V4 remains CPU-only until root runs it.

112329 produced no campaign report, checkpoint or driver-launch attempt marker. Root confirms no driver started. Main campaign parent remains105110. Native exit/owner restoration is not inferred solely from missing files; use the root-owned launcher receipt.
