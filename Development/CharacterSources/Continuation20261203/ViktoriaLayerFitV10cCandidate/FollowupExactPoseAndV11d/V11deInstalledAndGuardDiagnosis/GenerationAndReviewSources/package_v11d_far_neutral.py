from pathlib import Path
import bpy,json,hashlib
O=Path(__file__).parent.parent.parent/'models/candidates/viktoria_inner_shirt_fit_v11d_lods_20261203'
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts
fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
for lod in [1,2]:
 assert not (O/f'Viktoria_LOD{lod}_Neutral.blend').exists()
 bpy.ops.wm.open_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Idle.blend'));rig=bpy.data.objects['Armature'];rig.animation_data_clear()
 for b in rig.pose.bones:b.matrix_basis.identity()
 for a in list(bpy.data.actions):bpy.data.actions.remove(a)
 bpy.context.scene.frame_set(1);bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Neutral.blend'))
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in bpy.context.scene.objects:
  if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE'):o.select_set(True)
 bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.gltf(filepath=str(O/f'Viktoria_LOD{lod}_Neutral.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=False)
 print('NEUTRAL_SAVED',lod,flush=True)
