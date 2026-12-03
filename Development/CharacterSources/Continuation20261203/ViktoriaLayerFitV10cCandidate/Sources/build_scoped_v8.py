"""CPU scoped candidate: hem split normals + collar seated lower rails. No Assets writes."""
from pathlib import Path
import bpy,json,math,hashlib,struct
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;src=s.parent.parent/'models/candidates/viktoria_collar_v7b_20261203/Viktoria_LOD0_Idle.blend';out=s.parent.parent/'models/candidates/viktoria_cloth_edges_v8_20261203';out.mkdir(exist_ok=True)
assert not (out/'Viktoria_LOD0_Idle_Time0.glb').exists(),'Immutable candidate already exists'
bpy.ops.wm.open_mainfile(filepath=str(src));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];assert len(meshes)==29 and len(rig.data.bones)==49
# Preserve geometry/weights/materials/normals on all unrelated modules.
def sig(o):
 return hashlib.sha256(json.dumps({'p':[list(v.co) for v in o.data.vertices],'f':[list(p.vertices) for p in o.data.polygons],'n':[list(n.vector) for n in o.data.corner_normals],'w':[[(o.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in o.data.vertices],'m':[m.name for m in o.data.materials]},sort_keys=True).encode()).hexdigest()
unchanged={o.name:sig(o) for o in meshes if o.name not in ['Jacket_Body','Jacket_Collar']}
body=bpy.data.objects['Jacket_Body'];collar=bpy.data.objects['Jacket_Collar'];body_geometry=[tuple(v.co) for v in body.data.vertices];original_body_normals=[n.vector.copy() for n in body.data.corner_normals]
# Separate smooth cloth sides from the horizontal lower thickness cap.
body.data.calc_loop_triangles();side_sum=[Vector((0,0,0)) for v in body.data.vertices]
for t in body.data.loop_triangles:
 a,b,c=[body.data.vertices[i].co for i in t.vertices];cross=(b-a).cross(c-a)
 if abs(t.normal.z)<.3:
  for i in t.vertices:side_sum[i]+=cross
changed=0;newnormals=original_body_normals[:]
for p in body.data.polygons:
 for li in p.loop_indices:
  vi=body.data.loops[li].vertex_index
  if body.data.vertices[vi].co.z>=.93502:continue
  if abs(p.normal.z)<.3 and side_sum[vi].length>1e-12:newnormals[li]=side_sum[vi].normalized()
  elif p.normal.z<-.9:newnormals[li]=p.normal.copy()
  if newnormals[li].angle(original_body_normals[li],0)>.001:changed+=1
body.data.normals_split_custom_set(newnormals);assert body_geometry==[tuple(v.co) for v in body.data.vertices]
# Retain the collar roll and x/y silhouette. Seat only its hanging lower edge,
# and deepen hidden seam overlap into actual jacket surface, not an arbitrary z plane.
assert len(collar.data.vertices)==2712
btree=BVHTree.FromPolygons([v.co.copy() for v in body.data.vertices],[tuple(p.vertices) for p in body.data.polygons])
rail_rows=[];deltas=[];beforecollar=[v.co.copy() for v in collar.data.vertices]
for i in range(113):
 ds=[]
 for name,offset,clearance in [('hiddenSeam',0,-.0025),('outerFall',11*113,.0016)]:
  p=beforecollar[offset+i];hit,n,fi,d=btree.ray_cast(Vector((p.x,p.y,1.6)),Vector((0,0,-1)),.25)
  dz=min(0.,hit.z+clearance-p.z) if hit is not None else 0.
  assert abs(dz)<.006,(name,i,dz)
  ds.append(dz);rail_rows.append({'rail':i,'kind':name,'deltaMm':dz*1000,'gapBeforeMm':(p.z-hit.z)*1000 if hit else None,'targetClearanceMm':clearance*1000})
 seam_dz,fall_dz=ds
 for row in range(12):
  if row<=3:delta=seam_dz*(1-row/3)
  else:delta=fall_dz*((row-3)/8)
  for offset in [0,1356]:
   idx=offset+row*113+i;collar.data.vertices[idx].co.z+=delta
   if abs(delta)>1e-9:deltas.append({'vertex':idx,'deltaZ':delta})
collar.data.update()
# Keep a smooth folded cloth surface but split the sharp inner/outer rim normals.
collar.data.calc_loop_triangles();links=[[] for v in collar.data.vertices];crosses=[]
for t in collar.data.loop_triangles:
 a,b,c=[collar.data.vertices[i].co for i in t.vertices];cross=(b-a).cross(c-a);crosses.append(cross)
 for i in t.vertices:links[i].append(t.index)
cn=[]
for p in collar.data.polygons:
 for li in p.loop_indices:
  vi=collar.data.loops[li].vertex_index;total=sum((crosses[ti] for ti in links[vi] if collar.data.loop_triangles[ti].normal.dot(p.normal)>.70710678),Vector((0,0,0)))
  assert total.length>1e-12;cn.append(total.normalized())
collar.data.normals_split_custom_set(cn)
assert unchanged=={o.name:sig(o) for o in meshes if o.name in unchanged}
assert all(collar.data.vertices[i].co==beforecollar[i] for i in list(range(339,452))+list(range(1695,1808))), 'Top roll changed'
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts
fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD0_Idle.blend'))
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD0_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
report={'status':'SCOPED_CLOTH_SOURCE_CANDIDATE_ROOT_VISUAL_PENDING','source':str(src),'sourceSha256':hashlib.sha256(src.read_bytes()).hexdigest(),'changedModules':['Jacket_Body normals only','Jacket_Collar lower rails and rim normals'],'unchangedModules':unchanged,'hemCornerNormalsChanged':changed,'bodyGeometryUnchanged':True,'collarVertexMoves':len(deltas),'collarMaxMoveMm':max(abs(r['deltaZ']) for r in deltas)*1000,'collarTopRollUnchanged':True,'collarRails':rail_rows,'rigBones':49,'modules':29,'animationExportSlideToZero':True,'cuffsUnchanged':True,'assetWrites':False,'renders':0}
(out/'source_repair_receipt.json').write_text(json.dumps(report,indent=2));(out/'collar_vertex_deltas.json').write_text(json.dumps(deltas));print(json.dumps({k:v for k,v in report.items() if k not in ['unchangedModules','collarRails']},indent=2))
