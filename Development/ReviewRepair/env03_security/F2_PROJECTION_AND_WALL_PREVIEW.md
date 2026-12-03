# F2 triangle: candidate identity checked, root live diagnosis remains

Personally inspected `interior-fill-v4/Floor2_HR/f2_entry.png` at1920x1080. The sawtooth black patch is around x1790..1825, y50..135. Source camera: position(0,1.66,19), lookAt(-7,1.6,6), verticalFOV80. `project_f2_entry.py` reads saved prefab positions, rotations, scales and exact GLB bounds. It verifies the architecture parent has identity transform and no parent; relevant instances have no mesh/material overrides.

The nearest `f2_door_portal` at(-9,0,18) projects to x1837..1939, y141..371 across its top and lintel envelope. It cannot be the observed upper triangle. The staged portal overlap fix remains independently valid but must not be presented as fixing this screenshot.

Two `f2_window_bay` instances at(-4.9375,0,18) and(-6.8125,0,18), each scaled X0.46875, meet at world x=-5.875. The projected seam top spans x1769..1806, y47..73, matching the dark patch's top. Full projected instance data and corner coordinates are in `f2_entry_projection.json`.

This establishes the implicated window-bay junction, not a fully proven shading cause. Original rail/post coplanar overlap occupies only the top60mm; the longer sawtooth patch may be a cast-shadow artifact. `interior-fill-v4` predates the root-installed glass joint fixes. Root next checks the same pose with current imported meshes, then shadows disabled if the patch persists. No portal installation is justified by this screenshot alone. A current live sharedMesh readback and matching capture resolve whether the existing glass fix already removed it.

# One-instance wall preview: prepared, not executed

`wall_preview_manifest.json` maps the staged candidate to the separate import path `Assets/Models/ReviewCandidates/f4_wall_cassette_preview.glb`. Copy/import only that candidate, preserving the production `f4_wall.glb`. Source geometry SHA256 is included.

Evaluate `preview_one_wall.cs` only in root-owned Floor4_Security Play with the gameplay screen active. It requires exactly one original corridor wall at(-7,0,14) directly under Floor4_Architecture. It retains the original GameObject, transform and colliders; only temporarily hides its renderer while a transient candidate occupies the identical transform. Candidate geometry is checked against original renderer bounds within0.1mm. It uses the original structural backing material without mutating it; the new cassette material remains independent.

Four paired1920x1080 captures: front, back, end and top. All temporary objects and camera changes are restored in finally. Receipt verifies original transform, bounds, serialized colliders and every sibling wall's renderer/material/transform state. No scene save, asset save, production model replacement or mass scene change. No performance claim: root profiles before any broader integration.

`compile_preview.py` compiled the script wrapper with the project's installed Unity references through offline Roslyn: exit0. Neither script evaluation nor Unity/rendering was executed by this agent.
