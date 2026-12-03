"""Root-only single-frame CPU visual review. Never saves or edits source assets."""
from pathlib import Path
import bpy,sys,os
from mathutils import Vector
S=Path(__file__).parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if len(args)!=2 or args[0]!='--allow-root-render':raise RuntimeError('Root authorization and one exact view required')
view=args[1]
choices={'modular_front','modular_profile','modular_deform','modular_full'}
if view not in choices:raise ValueError(view)
path=S.parent/'models/candidates/viktoria_tailored_modular_v5_20261203/Viktoria_Tailored_Modular_v5.blend'
bpy.ops.wm.open_mainfile(filepath=str(path));sc=bpy.context.scene;sc.frame_set(1)
for o in list(sc.objects):
 if o.type=='LIGHT':bpy.data.objects.remove(o,do_unlink=True)
 if o.name.startswith('REF_'):o.hide_render=True
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=8;sc.cycles.use_denoising=True
sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=960;sc.render.resolution_y=960;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('BoundedReviewWorld');sc.world.use_nodes=True
bg=sc.world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.13,.15,.18,1);bg.inputs[1].default_value=.4
target=Vector((0,.015,1.57));pos=(.20,-3,1.61);scale=.65
if view=='modular_profile':pos=(3,.015,1.61)
if view=='modular_full':target=Vector((0,0,.90));pos=(0,-4,1.0);scale=1.96
if view=='modular_deform':
 from mathutils import Quaternion
 import math
 rig=next(o for o in sc.objects if o.type=='ARMATURE');rig.animation_data.action=None
 for b in rig.pose.bones:b.matrix_basis.identity()
 b=rig.pose.bones['Head'];axis=b.matrix.to_3x3().inverted()@Vector((0,0,1));b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(35));bpy.context.view_layer.update()
 for name,angle in [('LeftUpperArm',-45),('LeftLowerArm',-30),('RightUpperArm',-20)]:
  b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector((1,0,0));b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
camdata=bpy.data.cameras.new('RootReviewCamera');cam=bpy.data.objects.new('RootReviewCamera',camdata);sc.collection.objects.link(cam)
cam.location=pos;cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=scale;sc.camera=cam
lights=[((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]
for pos,power,size in lights:
 data=bpy.data.lights.new('ReviewArea','AREA');o=bpy.data.objects.new('ReviewArea',data);sc.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler();data.energy=power;data.shape='DISK';data.size=size
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-viktoria-modular-v5-20261203';out.mkdir(parents=True,exist_ok=True)
sc.render.filepath=str(out/(view+'.png'));bpy.ops.render.render(write_still=True)
print('ROOT_REVIEW_PNG',sc.render.filepath)




