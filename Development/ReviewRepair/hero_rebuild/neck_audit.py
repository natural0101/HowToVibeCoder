import bpy
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath='D:/Codex/2026-11-30/x20/work/review_repair/hero_rebuild/Hero90s_Unity.glb')
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
ids={i for p in o.data.polygons if o.data.materials[p.material_index].name in ['Mat_Hero_Skin','Mat_Hero_Skin_Neck'] for i in p.vertices}
for z in [1.46,1.475,1.49,1.50,1.51]:
 vs=[o.data.vertices[i].co for i in ids if abs(o.data.vertices[i].co.z-z)<.004]
 print('NECK',z,len(vs),[(min(v[k] for v in vs),max(v[k] for v in vs)) for k in range(3)] if vs else '')
