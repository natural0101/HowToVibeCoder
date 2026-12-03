import bpy,math,runpy,sys
from pathlib import Path
from mathutils import Vector,Matrix
S=Path(__file__).parent
name=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(S/'models'/(name+'.glb')))
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.use_denoising=True
scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.2,.2,.2)
scene.view_settings.view_transform='AgX'
if name=='fps_hands_shotgun':
 bpy.ops.import_scene.gltf(filepath=str(S.parent/'viewmodel_staging/models/weapon_shotgun_90s.glb'))
 M=Matrix(((-1,0,0),(0,0,1),(0,-1,0)));r=M.inverted()@Matrix.Rotation(math.radians(166),3,'Y')@M
 palm=M.inverted()@Vector((.188,-.161,.609));handle=M.inverted()@Vector((0,-.068,.061))
 for o in bpy.context.selected_objects:o.matrix_world=Matrix.Translation(palm-r@handle)@r.to_4x4()@o.matrix_world
 target=Vector((-.20,-.61,-.18));positions=[Vector((.09,-.22,.08)),Vector((-.46,-.44,-.06)),Vector((-.16,-.88,-.24))];size=.60
else:
 arm=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
 for side in ['Left','Right']:
  b=arm.pose.bones[side+'UpperArm'];b.rotation_mode='XYZ';b.rotation_euler=(math.radians(48),0,math.radians(12 if side=='Left' else -12))
  b=arm.pose.bones[side+'LowerArm'];b.rotation_mode='XYZ';b.rotation_euler=(math.radians(45),0,0)
 target=Vector((0,0,1.22));positions=[Vector((1,-2,1.55)),Vector((-1,1.5,1.5))];size=1.1
for delta,power in [((2,-3,4),500),((-3,-1,2),350),((1,3,3),500)]:
 bpy.ops.object.light_add(type='AREA',location=target+Vector(delta)*size*.6);o=bpy.context.object;o.data.energy=power*size;o.data.size=2*size;o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=size;scene.camera=cam
for i,pos in enumerate(positions):
 cam.location=pos;cam.rotation_euler=(target-pos).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(Path(r'C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-grips')/('final_'+str(i)+'.png'));bpy.ops.render.render(write_still=True)
