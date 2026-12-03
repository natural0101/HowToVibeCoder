# F2 window triangle: retained conclusions, 2026-12-03

No geometry edits by this auditor. Root live isolation found the black top-right F2 entry triangle persists without shadows/ceiling and disappears when two windows in x(-8,-4), z(17,19) are hidden. This narrows the responsible objects but does not prove a specific mesh defect.

CPU audit of 112 serialized windows completed in about 1.14 seconds, 720 candidate pairs. audit_f2_window_joints.py now sets numeric-library thread limits to two before NumPy and runs its worker under a hard 120-second subprocess timeout. Vectorized normals/plane bins/projected bounds replace the old slow pairwise clipping search. No Unity/Blender/GPU work was launched.

Observed 24 small same-facing coplanar patches at perpendicular corner (-4,18), horizontal y=4.34/4.4. The collinear seam x=-5.875,z=18 between window centers (-4.9375,0,18) and (-6.8125,0,18) has only opposing endcaps. Internal frame overlap audit found 16 opposing-facing joins, not same-facing z-fighting.

With camera (0,1.66,19), target (-7,1.6,6), FOV80 and 1920x1080, black pixels around (1815,80)/(1824,96) project to the ordinary lower face of the upper beam in window centered (-6.8125,0,18), world y=4.34, combined triangle929. Face/shading normal agreement exceeds .99999. The corner overlaps are therefore not proven to cause the visible triangle.

Raw GLB has one identity mesh node, and the scene architecture parent identity was checked. Projection does not explicitly model imported glTF handedness conversion; symmetric raw geometry is useful evidence but not definitive imported-render proof. Standalone and current imported material/culling state still need checking.

Portal audit found F4 room header zero same-facing overlaps and F2 door portal24; neither has been correlated with the target pixels. Do not repair by raw overlap count alone. Next diagnostic if resumed: isolate each implicated window separately, then frame flat-Unlit versus glass. Owner currently prioritized synchronization; no additional experiment scheduled here.

Evidence retained: env03_security/f2_window_joints.json, continuation_frame_overlap.json, portal_joint_continuation.json, f2_entry_projection.json; audit_f2_window_joints.py, audit_frame_overlap.py, audit_portal_joints.py, project_f2_entry.py. Screenshots remain in local QA storage and are excluded from the source manifest.
