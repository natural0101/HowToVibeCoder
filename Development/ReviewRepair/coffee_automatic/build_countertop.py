"""Derive actual countertop machine from the reviewed full GLB, staging only."""
from pathlib import Path
import bpy,bmesh,json,hashlib
from mathutils import Vector
S=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
source=S/'prop_coffee_machine.glb'
bpy.ops.import_scene.gltf(filepath=str(source))
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
bm=bmesh.new();bm.from_mesh(o.data)
faces=[f for f in bm.faces if not o.data.materials[f.material_index].name.startswith('Auto_')]
bmesh.ops.delete(bm,geom=faces,context='FACES')
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
# The separate reserve cup lived on the discarded cabinet; keep only the serving cup/tray.
remaining=set(bm.verts);remove=[]
while remaining:
 seed=remaining.pop();comp={seed};stack=[seed]
 while stack:
  for e in stack.pop().link_edges:
   for v in e.verts:
    if v in remaining:remaining.remove(v);comp.add(v);stack.append(v)
 if max(v.co.x for v in comp)<-.25:remove.extend(comp)
bmesh.ops.delete(bm,geom=remove,context='VERTS')
floor=min(v.co.z for v in bm.verts)
for v in bm.verts:v.co-=Vector((.055,0,floor))
bm.to_mesh(o.data);bm.free();o.name='CoffeeAutomaticCountertop'
for attr in list(o.data.color_attributes):o.data.color_attributes.remove(attr)
bpy.context.view_layer.objects.active=o;o.select_set(True)
bpy.ops.object.material_slot_remove_unused()
bpy.ops.wm.save_as_mainfile(filepath=str(S/'CoffeeAutomaticCountertop.blend'))
dest=S/'prop_coffee_automatic_countertop.glb'
bpy.ops.export_scene.gltf(filepath=str(dest),export_format='GLB',use_selection=True,export_yup=True)
print('COUNTERTOP_READY',hashlib.sha256(dest.read_bytes()).hexdigest(),'removedFloor',floor)
