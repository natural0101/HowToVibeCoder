from pathlib import Path
import bpy,json,hashlib,struct
from mathutils import Vector
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Inputs/Hero_Shotgun_Review_v8.blend'))
fit=json.loads((O/'native_fit.json').read_text());ref=bpy.data.objects['REF_AnatomicalBody']
assert len(ref.data.vertices)==len(fit['body'])
delta=[(v.co-Vector(p)).length for v,p in zip(ref.data.vertices,fit['body'])]
rows=[]
for o in bpy.data.objects:
    if o.type=='MESH':
        rows.append(dict(name=o.name,vertices=len(o.data.vertices),polys=len(o.data.polygons),materials=[m.name for m in o.data.materials],matrix=[list(r) for r in o.matrix_world],modifiers=[(m.name,m.type) for m in o.modifiers],hidden=o.hide_render))
report=dict(nativeBodyDeltaMax=max(delta),objects=rows,refGroups=[g.name for g in ref.vertex_groups],bones=[b.name for b in bpy.data.objects['Armature'].data.bones])
(O/'current_inspection.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
