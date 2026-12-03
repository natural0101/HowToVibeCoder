"""Root only. One CPU image from a hash-frozen source; never saves the scene."""
from pathlib import Path
import bpy,sys,os,json,hashlib,math
from mathutils import Vector,Matrix,Quaternion
O=Path(__file__).parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
views={'neutral_front','neutral_left','shotgun_left','shotgun_right','armsweep_right','shotgun_plus45_left','shotgun_minus45_left','shotgun_plus45_right','shotgun_minus45_right'}
if len(args)!=3 or args[0]!='--allow-root-render' or args[2] not in views:raise RuntimeError('Root authorization, frozen package and one approved view required')
package=Path(args[1]);view=args[2];manifest=json.loads((package/'manifest.json').read_text())
source=package/manifest.get('sourceFile','Hero_Garment18_Neutral.blend')
assert hashlib.sha256(source.read_bytes()).hexdigest()==manifest['sourceSha256']
bpy.ops.wm.open_mainfile(filepath=str(source));sc=bpy.context.scene
rig=bpy.data.objects['Armature'];rig.animation_data_clear()
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
gun=bpy.data.objects['Shotgun_SawedOff_90s'];world=gun.matrix_world.copy()
if view.startswith('shotgun'):
    basis=json.loads((package/'bone_basis.json').read_text())
    for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
elif view=='armsweep_right':rig.pose.bones['RightUpperArm'].matrix_basis=Quaternion(Vector((1,0,0)),math.radians(30)).to_matrix().to_4x4()
gun.hide_render=not view.startswith('shotgun');gun.matrix_world=Matrix(manifest['weaponWorldMatrix']) if view.startswith('shotgun') and 'weaponWorldMatrix' in manifest else world
if 'plus45' in view or 'minus45' in view:
    pitch=math.radians(45 if 'plus45' in view else -45)
    chest=rig.pose.bones['Chest'];pivot=rig.matrix_world@chest.bone.head_local
    axis=chest.parent.bone.matrix_local.inverted().to_3x3()@Vector((1,0,0))
    chest.rotation_mode='QUATERNION';chest.rotation_quaternion=Quaternion(axis,pitch)
    turn=Matrix.Translation(pivot)@Matrix.Rotation(pitch,4,'X')@Matrix.Translation(-pivot)
    gun.matrix_world=turn@gun.matrix_world
# Prototype identical 3-vertex rigid-frame contract planned for runtime.
# Only the disposable render scene changes; the frozen source is never saved.
if manifest.get('rigidAttachmentPrototype'):
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
    for row in json.loads((package/'button_attachments.json').read_text())['attachments']:
        support=bpy.data.objects[row['supportModule']].evaluated_get(deps)
        a,b,c=[support.matrix_world@support.data.vertices[i].co for i in row['vertexIds']]
        x=(b-a).normalized();z=x.cross(c-a).normalized();y=z.cross(x)
        posed=Matrix((x,y,z)).transposed().to_4x4();posed.translation=sum((p*k for p,k in zip([a,b,c],row['barycentric'])),Vector())
        ob=bpy.data.objects[row['module']]
        for modifier in ob.modifiers:
            if modifier.type=='ARMATURE':modifier.show_viewport=False;modifier.show_render=False
        ob.matrix_world=posed@Matrix(row['restFrame']).inverted()@Matrix(row['restObjectMatrix'])

for ob in list(sc.objects):
    if ob.type=='LIGHT':bpy.data.objects.remove(ob,do_unlink=True)
    elif ob.name.startswith(('REF_','SOURCE_')):ob.hide_render=True
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=8;sc.cycles.use_denoising=True
sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=960;sc.render.resolution_y=960;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False;sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('BoundedReviewWorld');sc.world.use_nodes=True
bg=sc.world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.13,.15,.18,1);bg.inputs[1].default_value=.4
target=Vector((0,0,1.30))
if view.startswith('shotgun'):sc.camera=bpy.data.objects['Grip_LeftFront' if view.endswith('left') else 'Grip_RightFront']
else:
    data=bpy.data.cameras.new('GarmentReviewCamera');camera=bpy.data.objects.new('GarmentReviewCamera',data);sc.collection.objects.link(camera)
    camera.location={'neutral_front':(0,-3.4,1.35),'neutral_left':(2.5,-3.2,1.55),'armsweep_right':(-2.2,2.4,1.45)}[view]
    camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=1.04;sc.camera=camera
for pos,power,size in [((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]:
    data=bpy.data.lights.new('ReviewArea','AREA');ob=bpy.data.objects.new('ReviewArea',data);sc.collection.objects.link(ob)
    ob.location=pos;ob.rotation_euler=(target-ob.location).to_track_quat('-Z','Y').to_euler();data.energy=power;data.shape='DISK';data.size=size
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-hero-garment18'/package.name;out.mkdir(parents=True,exist_ok=True)
sc.render.filepath=str(out/(view+'.png'));bpy.context.view_layer.update();bpy.ops.render.render(write_still=True)
print('ROOT_REVIEW_PNG',sc.render.filepath)
