"""Correct actual hidden-return attachment and remaining side-hem normals. No anatomy/material masking."""
from pathlib import Path
import bpy,json,math,hashlib
from mathutils import Vector
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';src=base/'viktoria_layer_fit_v10c_20261203';out=base/'viktoria_sewn_return_v11a_20261203';out.mkdir(exist_ok=True);assert not (out/'Viktoria_LOD0_Idle_Time0.glb').exists();bpy.ops.wm.open_mainfile(filepath=str(src/'Viktoria_LOD0_Idle.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
normalrows=[]
for name in ['Jacket_Sleeve_L','Jacket_Sleeve_R']:
 o=bpy.data.objects[name];oldpos=[tuple(v.co) for v in o.data.vertices];oldweights=[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices];oldnormals=[n.vector.copy() for n in o.data.corner_normals];o.data.calc_loop_triangles();side_sum=[Vector((0,0,0)) for v in o.data.vertices]
 for t in o.data.loop_triangles:
  a,b,c=[o.data.vertices[i].co for i in t.vertices];cross=(b-a).cross(c-a)
  if abs(t.normal.z)<.3:
   for i in t.vertices:side_sum[i]+=cross
 new=oldnormals[:];changed=0
 for p in o.data.polygons:
  for li in p.loop_indices:
   vi=o.data.loops[li].vertex_index
   if o.data.vertices[vi].co.z>=.93502:continue
   if abs(p.normal.z)<.3 and side_sum[vi].length>1e-12:new[li]=side_sum[vi].normalized()
   elif p.normal.z<-.9:new[li]=p.normal.copy()
   if new[li].angle(oldnormals[li],0)>.001:changed+=1
 o.data.normals_split_custom_set(new);assert oldpos==[tuple(v.co) for v in o.data.vertices] and oldweights==[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices];normalrows.append({'module':name,'changedLowerHemCornerNormals':changed,'geometryAndWeightsExact':True})
collar=bpy.data.objects['Jacket_Collar'];old=[v.co.copy() for v in collar.data.vertices];oldweights=[{collar.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in collar.data.vertices];moves=[]
for i in range(113):
 fall=old[1243+i];radial=Vector((fall.x,fall.y-.035,0));radial.normalize();target=fall-radial*.0006-Vector((0,0,.004));delta=target-old[i]
 for row in range(3):
  blend=1-row/3
  for offset in [0,1356]:
   vi=offset+row*113+i;collar.data.vertices[vi].co+=delta*blend;moves.append((delta*blend).length)
   merged={n:oldweights[vi].get(n,0)*(1-blend)+oldweights[1243+i].get(n,0)*blend for n in oldweights[vi].keys()|oldweights[1243+i].keys()};merged=sorted([(n,w) for n,w in merged.items() if w>1e-8],key=lambda x:-x[1])[:4];total=sum(w for n,w in merged)
   for g in list(collar.data.vertices[vi].groups):collar.vertex_groups[g.group].remove([vi])
   for name,w in merged:collar.vertex_groups[name].add([vi],w/total,'REPLACE')
collar.data.update();collar.data.normals_split_custom_set([(0,0,0) for l in collar.data.loops]);assert all(collar.data.vertices[i].co==old[i] for i in range(len(old)) if i%1356>=339)
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD0_Idle.blend'));bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD0_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
report={'status':'V11A_SOURCE_CORRECTION_CANDIDATE_CHECKS_PENDING','base':'V10c','normalFixes':normalrows,'collarHiddenReturnMovedVertices':len(moves),'collarMaxMoveMm':max(moves)*1000,'collarTopRollAndOuterFallGeometryExact':True,'collarHiddenReturnMethod':'Attach lower return0.6mm inward and4mm below outer fall; same fall skin field at seam, feather over hidden rows1/2. Former return was inside neck aperture,6-9mm away from jacket in measured extreme pose.','materialsAnatomyCuffsUnchanged':True,'assetWrites':False};(out/'source_repair_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
