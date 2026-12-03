from pathlib import Path
S=Path(__file__).parent
p=(S/'root_review.py').read_text()
p=p.replace("choices={'viktoria_front','viktoria_profile_left','viktoria_profile_right','shotgun_left','shotgun_right'}", "choices={'assembled_front','assembled_profile','assembled_turn','assembled_full'}")
a=p.index("if view.startswith('viktoria'):");b=p.index('bpy.ops.wm.open_mainfile',a)
p=p[:a]+"path=S.parent/'models/candidates/viktoria_assembled_v4_20261203/f4_hr_viktoria_v4.blend'\n"+p[b:]
a=p.index("if view.startswith('viktoria'):");b=p.index('for pos,power,size in lights:',a)
p=p[:a]+'''target=Vector((0,.015,1.57));pos=(.20,-3,1.61);scale=.65
if view=='assembled_profile':pos=(3,.015,1.61)
if view=='assembled_full':target=Vector((0,0,.90));pos=(0,-4,1.0);scale=1.96
if view=='assembled_turn':
 from mathutils import Quaternion
 import math
 rig=next(o for o in sc.objects if o.type=='ARMATURE');rig.animation_data.action=None
 for b in rig.pose.bones:b.matrix_basis.identity()
 b=rig.pose.bones['Head'];axis=b.matrix.to_3x3().inverted()@Vector((0,0,1));b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(35));bpy.context.view_layer.update()
camdata=bpy.data.cameras.new('RootReviewCamera');cam=bpy.data.objects.new('RootReviewCamera',camdata);sc.collection.objects.link(cam)
cam.location=pos;cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=scale;sc.camera=cam
lights=[((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]
'''+p[b:]
(S/'root_assembled_review.py').write_text(p)
r=(S/'run_root_review.py').read_text().replace("{'viktoria_front','viktoria_profile_left','viktoria_profile_right','shotgun_left','shotgun_right'}","{'assembled_front','assembled_profile','assembled_turn','assembled_full'}").replace("with_name('root_review.py')","with_name('root_assembled_review.py')")
(S/'run_root_assembled_review.py').write_text(r)
