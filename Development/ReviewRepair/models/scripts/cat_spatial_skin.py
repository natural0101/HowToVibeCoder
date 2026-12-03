import bpy,math
from pathlib import Path
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_anatomy_heat'/(name+'.glb')));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
for v in body.data.vertices:
 p=body.matrix_world@v.co;x=abs(p.x)
 if not(.32<p.z<.80 and x<.31):continue
 factor=smooth(.15,.295,x)*smooth(.50,.73,p.z)
 if x>.27:factor=max(factor,smooth(.27,.31,x))
 old={body.vertex_groups[g.group].name:g.weight for g in v.groups};new={};lost=0
 for n,w in old.items():
  if any(k in n for k in ['Shoulder','UpperArm','LowerArm','Hand']):new[n]=w*factor;lost+=w*(1-factor)
  else:new[n]=w
 new['Chest']=new.get('Chest',0)+lost
 for g in list(v.groups):body.vertex_groups[g.group].remove([v.index])
 for n,w in new.items():
  if w>1e-6:body.vertex_groups[n].add([v.index],w,'REPLACE')
rig.animation_data.action=action;out=root/'candidates/cat_spatial';out.mkdir(exist_ok=True);bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=body;bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False);bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
