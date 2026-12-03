# F4 wall package — frozen, not installed

Priority moved to F2. These helpers were compiled offline with the project's Unity references, exit0. Neither installer nor profiler has been executed. Root has already visually accepted one-instance construction, with RESTORED=true and zero console errors. This is not permission to skip performance or reimport acceptance.

Saved scene contains60 wall instances:44 full-width tall perimeter,4 narrow tall perimeter,10 corridor partitions,2 upper headers. No current m_Mesh overrides. Only Floor4_Security references the production model GUID. Geometry1128→4104tri each; full scene67,680→246,240tri, delta178,560. Sections120→180, delta60. These are geometric/material-section counts, not measured batches. See source_cost_audit.json.

## Root profiling before installation

The separate candidate is already at Assets/Models/ReviewCandidates/f4_wall_cassette_preview.glb. During disposable F4 Play with Playing screen, evaluate launch-profiler.cs. It returns immediately; report.json updates in its fresh timestamped folder. Hard watchdog90s, default720frames (~36s at20FPS), root may call F4WallTransientProfiler.Instance.Stop(). No FPS, quality or VSync settings are increased. Gameplay time is temporarily frozen, then restored.

Two camera poses, six phases each: original, equal original-mesh clones, one candidate, all candidates, repeat clone baseline, repeat original. Candidate phases must be compared primarily against equal clone baseline to avoid confusing static-batching loss with geometry cost. Reports include main/render-thread nanoseconds, batch/draw/setpass/triangle counts, frame interval and GPU timing when supported. Null GPU timing means unavailable; capped frame interval alone does not establish spare performance. Clone results can be pessimistic versus installed static batching. No release performance claim.

## Root installation only after profiling acceptance

Stop Play. Open only clean saved Floor4_Security. Evaluate check-install.cs first: all files must still match manifest hashes. Regenerate the package manifest only after reviewing any intentional intervening edits; never bypass a stale guard silently.

Evaluate launch-install.cs. It creates a fresh backup outside the project before any write, including scene/model/source/material and all tracked meta files/config sources. It preserves model GUID, patches only the guarded f4wall function, synchronously imports the production model, reloads the scene and rebinds each existing prefab from its current source. Only mesh/material overrides are cleared; the structural backing override is rebuilt by finding Gunmetal anodized in the NEW source materials, never by carrying an old slot index. Transforms, collider serialized settings, renderer settings, bounds and instance IDs are verified.

After saving, it deliberately reimports the model again and reloads the saved scene. It demands zero m_Mesh overrides, exact source sharedMesh bindings and exactly the intended backing material override. Any failure restores all guarded files from verified backup, reimports the old model and verifies original scene invariants. Backup receipts distinguish INSTALLED_REIMPORT_RELOAD_VERIFIED from ROLLED_BACK_VERIFIED. A rollback exception requires root inspection before continuing.

No ceiling changes, extra detail, asset generation, collider rebuild, mass prefab recreation or scene-builder execution. Root still owns live console, visuals, actual batches/frame cost and post-install Player acceptance.
