"""Close the actual missing lower facing of the folded collar, preserving a manifold thickness shell."""
from pathlib import Path
import bpy,bmesh,json
s=Path(__file__).parent;base=s.parent.parent/'models/candidates';src=base/'viktoria_layer_fit_v10b_20261203';out=base/'viktoria_layer_fit_v10c_20261203';out.mkdir(exist_ok=True);assert not (out/'Viktoria_LOD0_Idle_Time0.glb').exists();bpy.ops.wm.open_mainfile(filepath=str(src/'Viktoria_LOD0_Idle.blend'));rig=bpy.data.objects['Armature'];o=bpy.data.objects['Jacket_Collar'];oldpos=[tuple(v.co) for v in o.data.vertices];oldweights=[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices];bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table();remove=[]
for f in bm.faces:
 ids=[v.index for v in f.verts];local=[i%1356 for i in ids]
 if (all(i<113 for i in local) or all(i>=1243 for i in local)) and any(i<1356 for i in ids) and any(i>=1356 for i in ids):remove.append(f)
assert len(remove)==224,len(remove);bmesh.ops.delete(bm,geom=remove,context='FACES_ONLY')
for offset in [0,1356]:
 for i in range(112):bm.faces.new(tuple(bm.verts[offset+j] for j in [1243+i,1243+i+1,i+1,i]))
for i in [0,112]:bm.faces.new(tuple(bm.verts[j] for j in [i,1243+i,1356+1243+i,1356+i]))

for edge in list(bm.edges):
 if not edge.link_faces:bm.edges.remove(edge)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));assert all(e.is_manifold for e in bm.edges),'Collar facing must be closed manifold';bm.to_mesh(o.data);bm.free();o.data.update();assert oldpos==[tuple(v.co) for v in o.data.vertices] and oldweights==[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices]
for p in o.data.polygons:p.use_smooth=True
o.data.normals_split_custom_set([(0,0,0) for l in o.data.loops]);bpy.context.preferences.filepaths.save_version=0;bpy.context.scene.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD0_Idle.blend'))
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts));meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD0_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
r=json.loads((src/'source_repair_receipt.json').read_text());r['collar']['lowerFacing']='Closed lower outerFall-to-hiddenSeam facing: outer and inner cloth surfaces plus2endcaps, same vertices/thickness/weights, closed manifold';r['collar']['oldSeparateRimCapsReplaced']=224;r['collar']['netAddedTriangles']=4;r['status']='GEOMETRY_LAYER_FIT_AND_SEWN_FACING_CANDIDATE_ROOT_PENDING';(out/'source_repair_receipt.json').write_text(json.dumps(r,indent=2));print(r['collar'])
