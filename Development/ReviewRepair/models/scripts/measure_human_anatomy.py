import bpy,numpy as np,json
from pathlib import Path
root=Path(__file__).parents[1];proj=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models');report={}
for folder,name in [('Floor2_Characters','f2_employee_resource_coach'),('Floor2_Characters','f2_employee_remote'),('Floor2_Characters','f2_boss_max_torso'),('Floor4_Characters','f4_boss_nda_warden')]:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(proj/folder/(name+'.glb')));rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig.animation_data.action=None
 for pb in rig.pose.bones:pb.matrix_basis.identity()
 bpy.context.view_layer.update();p=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);h=p[:,2].max()-p[:,2].min();entry={'height':h,'bones':{},'sections':[]}
 for n in ['LeftShoulder','LeftUpperArm','LeftLowerArm','LeftHand']:
  b=rig.data.bones[n];a=rig.matrix_world@b.head_local;z=rig.matrix_world@b.tail_local;entry['bones'][n]=[list(a),list(z)]
 for x in np.linspace(p[:,0].max()*.35,p[:,0].max()*.9,6):
  q=p[(abs(p[:,0]-x)<h*.012)&(p[:,2]>h*.42)];entry['sections'].append({'x':x,'median':np.median(q,axis=0).tolist() if len(q) else []})
 report[name]=entry
(root/'human_anatomy.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
