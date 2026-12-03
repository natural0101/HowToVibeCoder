"""Root-only source close-up; explicit evaluated posed neck bounds."""
from pathlib import Path
import bpy,sys,os,json,hashlib,math
from mathutils import Vector,Matrix,Quaternion
args=sys.argv[sys.argv.index('--')+1:]
assert len(args)==3 and args[0]=='--allow-root-render' and args[2] in ('front','minus45_right')
package=Path(args[1]);view=args[2];manifest=json.loads((package/'manifest.json').read_text());source=package/manifest['sourceFile']
assert hashlib.sha256(source.read_bytes()).hexdigest()==manifest['sourceSha256']
bpy.ops.wm.open_mainfile(filepath=str(source));sc=bpy.context.scene;rig=bpy.data.objects['Armature'];rig.animation_data_clear()
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
if view=='minus45_right':
 basis=json.loads((package/'bone_basis.json').read_text())
 for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
 chest=rig.pose.bones['Chest'];axis=chest.parent.bone.matrix_local.inverted().to_3x3()@Vector((1,0,0));chest.rotation_mode='QUATERNION';chest.rotation_quaternion=Quaternion(axis,math.radians(-45))
for ob in list(sc.objects):
 if ob.type=='LIGHT':bpy.data.objects.remove(ob,do_unlink=True)
 elif ob.name.startswith(('REF_','SOURCE_')) or ob.name=='Shotgun_SawedOff_90s':ob.hide_render=True
bpy.context.view_layer.update();head=bpy.data.objects['MODULE_Head'];ev=head.evaluated_get(bpy.context.evaluated_depsgraph_get());mesh=ev.to_mesh()
ni=next(i for i,m in enumerate(head.data.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
ids={i for p in mesh.polygons if p.material_index==ni for i in p.vertices};points=[head.matrix_world@mesh.vertices[i].co for i in ids]
target=sum(points,Vector())/len(points)+Vector((0,0,.025));ev.to_mesh_clear()
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=8;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=960;sc.render.resolution_y=960;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False;sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('NeckReviewWorld');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.13,.15,.18,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.4
data=bpy.data.cameras.new('NeckReviewCamera');camera=bpy.data.objects.new('NeckReviewCamera',data);sc.collection.objects.link(camera)
camera.location=target+(Vector((0,-1,.02)) if view=='front' else Vector((-1.4,-1,.18)));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=.285;sc.camera=camera
for pos,power,size in [((2,-3,4),330,3),((-3,-1,2),180,3),((1,3,3),360,2)]:
 data=bpy.data.lights.new('ReviewArea','AREA');ob=bpy.data.objects.new('ReviewArea',data);sc.collection.objects.link(ob);ob.location=pos;ob.rotation_euler=(target-ob.location).to_track_quat('-Z','Y').to_euler();data.energy=power;data.shape='DISK';data.size=size
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/hero-neck-source-review'/package.name;out.mkdir(parents=True,exist_ok=True)
sc.render.filepath=str(out/(view+'.png'));assert not Path(sc.render.filepath).exists(),'Preserve previous source pixels'
bpy.context.view_layer.update();bpy.ops.render.render(write_still=True);print('ROOT_REVIEW_PNG',sc.render.filepath)
