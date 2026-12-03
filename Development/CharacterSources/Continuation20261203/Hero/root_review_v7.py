"""Root-only single-frame CPU visual review. Never saves or edits source assets."""
from pathlib import Path
import bpy,sys,os
from mathutils import Vector
S=Path(__file__).parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if len(args)!=2 or args[0]!='--allow-root-render':raise RuntimeError('Root authorization and one exact view required')
view=args[1]
choices={'viktoria_front','viktoria_profile_left','viktoria_profile_right','shotgun_left','shotgun_right'}
if view not in choices:raise ValueError(view)
if view.startswith('viktoria'):
 path=S.parent/'models/candidates/viktoria_modular_cpu_v4_20261203/portrait_candidate.blend'
else:path=S/'grip_candidate/review_shotgun_v7/Hero_Shotgun_Review.blend'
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
if view.startswith('viktoria'):
 target=Vector((0,-.12,.03))
 pos={'viktoria_front':(0,-3,.06),'viktoria_profile_left':(-3,-.12,.06),'viktoria_profile_right':(3,-.12,.06)}[view]
 camdata=bpy.data.cameras.new('RootReviewCamera');cam=bpy.data.objects.new('RootReviewCamera',camdata);sc.collection.objects.link(cam)
 cam.location=pos;cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=1.05;sc.camera=cam
 lights=[((2,-3,3),260,3),((-2,-1,1),130,2.5),((1,2,2),240,2)]
else:
 target=Vector((-.04,-.235,1.27));sc.camera=bpy.data.objects['Grip_LeftFront' if view=='shotgun_left' else 'Grip_RightFront']
 lights=[((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]
for pos,power,size in lights:
 data=bpy.data.lights.new('ReviewArea','AREA');o=bpy.data.objects.new('ReviewArea',data);sc.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler();data.energy=power;data.shape='DISK';data.size=size
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-characters-v7-20261203';out.mkdir(parents=True,exist_ok=True)
sc.render.filepath=str(out/(view+'.png'));bpy.ops.render.render(write_still=True)
print('ROOT_REVIEW_PNG',sc.render.filepath)
