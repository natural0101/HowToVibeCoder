import bpy,json,math
from pathlib import Path
S=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(S/'models/Hero90s_Unity.glb'))
o=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.name=='Hero90s_Mesh');arm=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
for side in ['Left','Right']:
 b=arm.pose.bones[side+'UpperArm'];b.rotation_mode='XYZ';b.rotation_euler=(math.radians(48),0,math.radians(12 if side=='Left' else -12))
 b=arm.pose.bones[side+'LowerArm'];b.rotation_mode='XYZ';b.rotation_euler=(math.radians(45),0,0)
bpy.context.view_layer.update();ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh()
mat={}
for f in o.data.polygons:
 for v in f.vertices:mat[v]=o.data.materials[f.material_index].name
rows=[]
for e in o.data.edges:
 a,b=e.vertices;rest=(o.data.vertices[a].co-o.data.vertices[b].co).length;posed=(me.vertices[a].co-me.vertices[b].co).length
 if posed<.12 or rest<1e-6:continue
 rows.append(dict(ratio=posed/rest,posed=posed,rest=rest,ends=[dict(id=i,mat=mat[i],xyz=list(o.data.vertices[i].co),weights={o.vertex_groups[g.group].name:g.weight for g in o.data.vertices[i].groups}) for i in [a,b]]))
(S/'hero_stretch.json').write_text(json.dumps(sorted(rows,key=lambda x:-x['ratio'])[:30],indent=2))
