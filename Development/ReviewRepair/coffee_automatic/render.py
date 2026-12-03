from pathlib import Path
import bpy,math
from mathutils import Vector
S=Path(__file__).parent
Q=Path(r'C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-coffee-automatic');Q.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(S/'prop_coffee_machine.glb'))
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=32;sc.cycles.use_denoising=True
prefs=bpy.context.preferences.addons['cycles'].preferences
try:
 prefs.compute_device_type='OPTIX';prefs.get_devices()
 for dev in prefs.devices:dev.use=dev.type!='CPU'
 sc.cycles.device='GPU'
except:pass
sc.render.resolution_x=1920;sc.render.resolution_y=1080;sc.render.resolution_percentage=100;sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.16,.19,.23,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.5
for pos,power,size in [((2,-3,4),380,3),((-3,-1,2),220,3),((1,3,3),330,2)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.size=size;o.rotation_euler=(Vector((0,0,.9))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';sc.camera=cam
for name,pos,target,scale in [('automatic_full',(2,-3,1.8),(0,0,.7),1.65),('automatic_close',(1.2,-3,1.9),(0,-.04,1.12),.88),('automatic_back',(-2,3,1.8),(0,0,.7),1.65)]:
 cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale*1920/1080;sc.render.filepath=str(Q/(name+'.png'));bpy.ops.render.render(write_still=True)
print('COFFEE_RENDER_READY')
