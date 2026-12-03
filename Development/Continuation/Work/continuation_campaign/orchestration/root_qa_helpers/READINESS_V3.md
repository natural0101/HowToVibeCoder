# Read-only eval timeout correction

Root observed a post-Play read-only capture eval failing with `script eval did not complete within its2.699s timeout. It may still be running`; a later read-only attempt with a longer timeout succeeded. V2 would treat that known CLI timeout as fatal and used a2second eval timeout. V3 supersedes that unaccepted candidate without overwriting its historical source/receipt hashes.

New root helpers: `run_campaign_phase_padding_ready_v3.py` and `run_healing_f3_ready_v3.py`; both import `play_readiness_v3.py`. Each readiness eval gets an adaptive integer1..6second timeout, reduced to the remaining original12second total window and age140 exit reserve. The subprocess timeout is also bounded by remaining time. Recognized read-only eval timeout text, connection loss and subprocess timeout reset continuity and permit another read-only snapshot. Unrecognized errors remain fatal.

All two-frame/MainMenu/PID/no-driver/no-compilation guards remain. The C# read-only snippet, guarded launch and entire `launch_driver_once` function exactly match V2. A timeout on that mutating launch remains outcome unknown with no retry.19offline cases passed, including known-timeout recovery,6second→5second budget reduction, age140 reserve and the same known timeout forbidding a second mutation. Existing C# compilation acceptance is reused by exact unchanged-source proof; no redundant compile or Unity launch was performed.

This is CPU-only before root live acceptance. Original accepted helpers, V2 archive, original drivers, saves, Assets and watchdog limits remain unchanged.
