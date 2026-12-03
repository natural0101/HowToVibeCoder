import bpy
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath='D:/Codex/2026-11-30/x20/work/review_repair/coffee_materials/prop_coffee_machine.glb');o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
print('MATRIX',o.matrix_world)
print('LOCAL',[(min(v.co[k] for v in o.data.vertices),max(v.co[k] for v in o.data.vertices)) for k in range(3)])
print('WORLD',[(min((o.matrix_world@v.co)[k] for v in o.data.vertices),max((o.matrix_world@v.co)[k] for v in o.data.vertices)) for k in range(3)])
print('COLORS',[(a.name,a.domain,a.data_type) for a in o.data.color_attributes])
