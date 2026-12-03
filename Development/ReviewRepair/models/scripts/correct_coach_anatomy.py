import bpy,numpy as np,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f2_employee_resource_coach';src=root/'candidates/coach_face'/(name+'.glb');bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(src));rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT');inverse=rig.matrix_world.inverted();changes={}
def put(n,a,b):
 ob=rig.data.edit_bones[n];changes[n]={'old':[list(ob.head),list(ob.tail)],'new':[a,b]};ob.use_connect=False;ob.head=inverse@Vector(a);ob.tail=inverse@Vector(b)
for n in ['Hips','Spine','Chest','Neck','Head']:
 ob=rig.data.edit_bones[n];a=list(rig.matrix_world@ob.head);b=list(rig.matrix_world@ob.tail)
 for p in [a,b]:
  q=coords[(abs(coords[:,0])<.055)&(abs(coords[:,2]-p[2])<.025)]
  if len(q)>5:p[1]=float((np.percentile(q[:,1],5)+np.percentile(q[:,1],95))/2)
 put(n,a,b)
for side,sign in [('Left',1),('Right',-1)]:
 a=(sign*.22,.09,1.485);e=(sign*.283,.07,1.16);w=(sign*.37,-.015,.92);tip=(sign*.395,-.01,.75);chest=list(rig.matrix_world@rig.data.edit_bones['Chest'].tail);chest[0]=sign*.047
 put(side+'Shoulder',chest,a);put(side+'UpperArm',a,e);put(side+'LowerArm',e,w);put(side+'Hand',w,tip)
bpy.ops.object.mode_set(mode='OBJECT');rig.animation_data.action=action;out=root/'candidates/coach_anatomy';out.mkdir(exist_ok=True);bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);(out/'anatomy.json').write_text(json.dumps(changes,indent=2))
