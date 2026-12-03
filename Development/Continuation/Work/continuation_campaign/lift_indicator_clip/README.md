# Temporary cabin indicator clipping

This is the runtime `CabinFloorIndicator`, not the saved F2 entrance sign. The exact owning source places it at local Z -4.39 behind the facade reveal surface Z -4.36. Two-sided rays through the actual GLB triangles reproduce the horizontal cut seen in native arrivals084949 and100620. The staged source changes only local Z to -4.32; all scene files, anchors, colliders and doors remain unchanged.

Root may apply `indicator_depth.diff` after verifying the source SHA in `candidate_receipt.json`. Do not replace the source blindly after concurrent edits. Runtime compile is necessary but does not close visual acceptance.

Use the normal root-owned bounded launcher and a genuine native lift action. `read_indicator.cs` reads the existing temporary cabin and rendered TMP character bounds; it creates no scene fixture and throws if no real lift is active. Execute during moving `↑ 03` or `↑ 04`, then capture fresh pixels through the existing root capture tool and inspect with `view_image` at1920×1080 and1280×720. Check all arrow and digit glyphs, no top/bottom cut, no collision with reveal, and departure/arrival views. Compare anchors/colliders with the baseline snippet if available. The sole source diff already preserves those definitions.

Do not treat this repair as acceptance of permanent ENV-01 signs, all transitions, standalone or installer. No worker Unity launch, scene edit, save installation or live acceptance occurred.
