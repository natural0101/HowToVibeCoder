"""Root only: one fresh CPU view, no saved source modification."""
from pathlib import Path
import bpy,sys,os
from mathutils import Vector
O=Path(__file__).parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if len(args)!=2 or args[0]!='--allow-root-render' or args[1] not in {'shotgun_left','shotgun_right'}:
    raise RuntimeError('Root authorization and one approved view required')
view=args[1]
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_SupportGrip_ContactPreview.blend'));sc=bpy.context.scene;sc.frame_set(1)
for o in list(sc.objects):
    if o.type=='LIGHT':bpy.data.objects.remove(o,do_unlink=True)
    elif o.name.startswith(('REF_','SOURCE_')):o.hide_render=True
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=8;sc.cycles.use_denoising=True
sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=960;sc.render.resolution_y=960;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False;sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('BoundedReviewWorld');sc.world.use_nodes=True
bg=sc.world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.13,.15,.18,1);bg.inputs[1].default_value=.4
target=Vector((-.04,-.235,1.27));sc.camera=bpy.data.objects['Grip_LeftFront' if view=='shotgun_left' else 'Grip_RightFront']
for pos,power,size in [((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]:
    data=bpy.data.lights.new('ReviewArea','AREA');o=bpy.data.objects.new('ReviewArea',data);sc.collection.objects.link(o)
    o.location=pos;o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler();data.energy=power;data.shape='DISK';data.size=size
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-hero-supportgrip-v16-20261203';out.mkdir(parents=True,exist_ok=True)
sc.render.filepath=str(out/(view+'.png'));bpy.ops.render.render(write_still=True)
print('ROOT_REVIEW_PNG',sc.render.filepath)
