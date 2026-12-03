import bpy,json
from pathlib import Path
root=Path(r'D:\Codex\2026-11-30\x20\work\review_repair\models\candidates\office_plants_cc0_20261203')
for path in sorted(root.glob('*/*_LOD[12].glb')):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path))
    out=path.with_name(path.stem+'_geometry.glb')
    bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',export_materials='PLACEHOLDER')
    print('GEOMETRY_LOD',out.name,out.stat().st_size,flush=True)
