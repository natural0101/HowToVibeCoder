import bpy,bmesh,sys
from pathlib import Path
root=Path(__file__).parents[1];name='f3_hr_kristina';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/native_lod'/(name+'_lod1.glb')))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
old=set(bpy.context.scene.objects);bpy.ops.import_scene.gltf(filepath=str(Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Floor3_Characters')/(name+'.glb')));new=[o for o in bpy.context.scene.objects if o not in old];oldrig=next(o for o in new if o.type=='ARMATURE');oldrig.animation_data.action=None
for pb in oldrig.pose.bones:pb.matrix_basis.identity()
eyes=next(o for o in new if o.type=='MESH' and o.visible_get());bm=bmesh.new();bm.from_mesh(eyes.data);bm.faces.ensure_lookup_table();remove=[f for f in bm.faces if eyes.data.materials[f.material_index].name.startswith('Material_0')];bmesh.ops.delete(bm,geom=remove,context='FACES');bm.to_mesh(eyes.data);bm.free();eyes.name='MasterEyes_LOD1'
for v in eyes.data.vertices:v.co.z-=.006
world=eyes.matrix_world.copy();eyes.parent=rig;eyes.matrix_world=world
for mod in eyes.modifiers:
 if mod.type=='ARMATURE':mod.object=rig
for ob in new:
 if ob!=eyes:bpy.data.objects.remove(ob,do_unlink=True)
rig.animation_data.action=action
out=root/'candidates/native_final';out.mkdir(exist_ok=True);bpy.ops.object.select_all(action='DESELECT');body.select_set(True);eyes.select_set(True);rig.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'_lod1.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('MASTER_EYES_RESTORED',len(eyes.data.polygons))
