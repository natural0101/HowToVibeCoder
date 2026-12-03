import bpy,bmesh,json,sys
from pathlib import Path
from mathutils import Vector
p=Path(__file__).parents[1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(p/'backups/f2_employee_cat_teamlead.glb'))
o=next(o for o in bpy.context.scene.objects if o.type=='MESH' and any(m.type=='ARMATURE' for m in o.modifiers))
bm=bmesh.new();bm.from_mesh(o.data)
for v in bm.verts:v.co=o.matrix_world@v.co
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0001)
remaining=set(bm.faces);parts=[]
while remaining:
 f=remaining.pop();component={f};todo=[f]
 while todo:
  f=todo.pop()
  for v in f.verts:
   for n in v.link_faces:
    if n in remaining:remaining.remove(n);component.add(n);todo.append(n)
 if len(component)<200:
  vs=set(v for f in component for v in f.verts);lo=Vector(tuple(min(v.co[i] for v in vs) for i in range(3)));hi=Vector(tuple(max(v.co[i] for v in vs) for i in range(3)))
  if lo.z>.68 and hi.z<.98:parts.append({'faces':len(component),'lo':list(lo),'hi':list(hi)})
print('PARTS',json.dumps(parts))
