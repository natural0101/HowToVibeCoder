import bpy,sys,importlib.util,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1]
src,label=sys.argv[sys.argv.index('--')+1:]
spec=importlib.util.spec_from_file_location('audit',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
m.setup_scene();bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');m.clear_pose_and_actions([rig]);m.add_studio_lights(Vector((0,0,1.5)),.5);cam=m.create_camera()
out=root/'evidence'/label;out.mkdir(parents=True,exist_ok=True)
angles=[(0,0,0),(0,45,0),(0,-45,0),(25,0,0),(-25,0,0),(20,35,0)];tiles=[]
for rx,ry,rz in angles:
    m.clear_pose_and_actions([rig]);m.rotate_bone_local(rig.pose.bones['Head'],rx,ry,rz);m.rotate_bone_local(rig.pose.bones['Neck'],rx*.25,ry*.25,rz);bpy.context.view_layer.update()
    target=Vector((0,-.015,1.59));tiles.append(m.render_tile(cam,target,target+Vector((.12,-.80,.015)),55,str(out/'_tmp.png')))
m.save_sheet([tiles[:3],tiles[3:]],str(out/'neck_stress.png'))
(out/'angles.json').write_text(json.dumps({'head_local_degrees':angles,'neck_multiplier':.25,'source':src},indent=2))
print('NECK_STRESS_COMPLETE',out)
