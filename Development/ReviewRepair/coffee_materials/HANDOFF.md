# Coffee material repair

Existing detailed CAD geometry retained byte-for-byte (49,630 triangles, 16 material primitives). Pivots, bounds, nodes, mesh indices, positions, normals and UVs unchanged. No scene fallback replacement.

Unity-friendly PBR: matte burgundy non-metallic enamel, neutral readable chrome, cream porcelain, moderate brass roughness; removed fake studio reflection albedo LUTs. Wood and stone lifted out of gamma-dark tones, gauge texture preserved. 3 embedded images; 1,817,560 bytes. No shared live textures modified.

Personally reviewed exported-GLB full/front close/back renders at 1920x1080 in TEMP/teamon-codex-artifacts/vibecoder-coffee/materials_*.png. Root must inspect actual Unity scene lighting after installation.

Install preflight: `python work/review_repair/coffee_materials/install.py`
Apply by root only: `python work/review_repair/coffee_materials/install.py --apply`
Backs up live asset and existing handoff, verifies SHA and readback. Root scoped optimizer may then extract/compress only this asset. Mirror under 3D_Handoff_Floor1/04_out_glb_from_3d_chat/Environment.
