from pathlib import Path
import bpy,math,sys,os
from mathutils import Vector,Quaternion
S=Path(__file__).parent
Q=Path(r'C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-hero-rebuild');Q.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(S/os.environ.get('HERO_GLB','Hero90s_Unity.glb')))
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
prefs=bpy.context.preferences.addons['cycles'].preferences
try:
 prefs.compute_device_type='OPTIX';prefs.get_devices()
 for dev in prefs.devices:dev.use=dev.type!='CPU'
 sc.cycles.device='GPU'
except:pass
sc.render.resolution_x=1920;sc.render.resolution_y=1080;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.1,.12,.15,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.35
for pos,power,size in [((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';sc.camera=cam
rig=next(o for o in sc.objects if o.type=='ARMATURE')
views=[('front',(0,-4,1.05),(0,0,.9),2.02),('threequarter',(2.4,-3.5,1.25),(0,0,.9),2.02),('back',(1,4,1.15),(0,0,.9),2.02),('face',(1,-3,1.72),(0,-.015,1.56),.47),('tailoring',(.5,-3,1.48),(0,0,1.32),.86),('hands',(1,-3,1.1),(.29,-.06,.87),.35),('pose_aim',(2,-3,1.6),(0,-.1,1.1),1.5),('pose_walk',(2,-3,1.3),(0,0,.9),2.02)]
views += [('aim_back',(1.8,3,1.8),(0,0,1.28),.95),('neck_back',(1,3,1.75),(0,.03,1.47),.55)]
if '--' in sys.argv:
 requested=sys.argv[sys.argv.index('--')+1:];views=[v for v in views if v[0] in requested]
for name,pos,target,scale in views:
 for b in rig.pose.bones:b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion()
 bpy.context.view_layer.update()
 def rotate(bone,axis,angle):
  b=rig.pose.bones[bone];local=b.matrix.to_3x3().inverted()@Vector(axis);b.rotation_quaternion=b.rotation_quaternion@Quaternion(local,math.radians(angle));bpy.context.view_layer.update()
 if name in ['pose_aim','aim_back']:
  for side in ['Left','Right']:rotate(side+'UpperArm',(1,0,0),-60);rotate(side+'LowerArm',(1,0,0),-25)
 if name=='pose_walk':
  for side,sg in [('Left',1),('Right',-1)]:rotate(side+'UpperLeg',(1,0,0),sg*20);rotate(side+'LowerLeg',(1,0,0),-15 if sg==1 else 12);rotate(side+'UpperArm',(1,0,0),-sg*20)
 cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale*1920/1080;sc.render.filepath=str(Q/(name+'.png'));bpy.ops.render.render(write_still=True)
print('HERO_RENDER_READY',str(Q))
