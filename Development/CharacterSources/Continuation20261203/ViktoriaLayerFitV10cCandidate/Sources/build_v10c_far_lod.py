"""Equivalent source correction on each preserved V7b far LOD. CPU geometry only."""
from pathlib import Path
import bpy,bmesh,json,math,hashlib,struct
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';out=base/'viktoria_layer_fit_v10c_lods_20261203';out.mkdir(exist_ok=True)
assert lod in [1,2]
src=base/'viktoria_collar_v7b_20261203'/f'Viktoria_LOD{lod}_Idle.blend';dest=out/f'Viktoria_LOD{lod}_Idle_Time0.glb';assert not dest.exists()
bpy.ops.wm.open_mainfile(filepath=str(src));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')]
def signature(o):
 return hashlib.sha256(json.dumps({'p':[list(v.co) for v in o.data.vertices],'f':[list(p.vertices) for p in o.data.polygons],'n':[list(n.vector) for n in o.data.corner_normals],'w':[[(o.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in o.data.vertices],'m':[m.name for m in o.data.materials]},sort_keys=True).encode()).hexdigest()
changedNames=['Jacket_Body','Jacket_Collar','Hand_L','Hand_R','Shirt_Cuff_L','Shirt_Cuff_R'];untouched={o.name:signature(o) for o in meshes if o.name not in changedNames}
body=bpy.data.objects['Jacket_Body'];bodypositions=[tuple(v.co) for v in body.data.vertices];bodyweights_before=[[(g.group,g.weight) for g in v.groups] for v in body.data.vertices]
# Reuse the inspected LOD0 correction algorithms against this LOD's own geometry.
v8=(s/'build_scoped_v8.py').read_text();part=v8[v8.index("body=bpy.data.objects['Jacket_Body']"):v8.index('from io_scene_gltf2')];part=part.replace("assert unchanged=={o.name:sig(o) for o in meshes if o.name in unchanged}",'')
exec(part);hemChanged=changed
v9=(s/'build_scoped_v9.py').read_text();exec(v9[v9.index("reference=bpy.data.objects['REFERENCE_Anatomy']"):v9.index('# The shoulder is a closed thin shell')]);handReports=reports
v10b=(s/'build_scoped_v10b.py').read_text();exec(v10b[v10b.index('def smooth('):v10b.index('from io_scene_gltf2')]);cuffReports=cuffreports
o=bpy.data.objects['Jacket_Collar'];oldpos=[tuple(v.co) for v in o.data.vertices];oldweights=[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices]
v10c=(s/'build_scoped_v10c.py').read_text();exec(v10c[v10c.index('bm=bmesh.new()'):v10c.index(';bpy.context.preferences.filepaths.save_version')])
assert untouched=={o.name:signature(o) for o in meshes if o.name in untouched}
assert bodypositions==[tuple(v.co) for v in body.data.vertices] and bodyweights_before==[[(g.group,g.weight) for g in v.groups] for v in body.data.vertices]
assert len(meshes)==29 and len(rig.data.bones)==49
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
bpy.context.preferences.filepaths.save_version=0;bpy.context.scene.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(out/f'Viktoria_LOD{lod}_Idle.blend'));bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(dest),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
report={'status':'FAR_LOD_EQUIVALENT_CORRECTION_CANDIDATE_CHECKS_PENDING','lod':lod,'source':str(src),'sourceSha256':hashlib.sha256(src.read_bytes()).hexdigest(),'changedModules':changedNames,'unchanged23SourceMeshSignatures':untouched,'bodyGeometryAndCanonicalWeightsExact':True,'hemCornerNormalsChanged':hemChanged,'hands':handReports,'cuffs':cuffReports,'collarTopRollPreserved':True,'collarClosedFacingAndThicknessRetained':True,'materialsRigAndIdleUnchanged':True,'animationTimeSlideToZero':True,'assetWrites':False}
(out/f'lod{lod}_source_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='unchanged23SourceMeshSignatures'}))
