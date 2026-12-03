from pathlib import Path
import bpy,json,math,hashlib
from mathutils import Vector
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';src=base/'viktoria_inner_shirt_fit_v11d_lods_20261203';out=base/'viktoria_lod2_cap_adjacency_v11e_20261203';out.mkdir(exist_ok=False);bpy.ops.wm.open_mainfile(filepath=str(src/'Viktoria_LOD2_Idle.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
def signature(o):return hashlib.sha256(json.dumps({'p':[list(v.co) for v in o.data.vertices],'f':[list(p.vertices) for p in o.data.polygons],'n':[list(n.vector) for n in o.data.corner_normals],'w':[[(o.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in o.data.vertices],'m':[m.name for m in o.data.materials]},sort_keys=True).encode()).hexdigest()
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];untouched={o.name:signature(o) for o in meshes if o.name!='Jacket_Body'};o=bpy.data.objects['Jacket_Body'];geometry=[list(v.co) for v in o.data.vertices];faces=[list(p.vertices) for p in o.data.polygons];weights=[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices];o.data.calc_loop_triangles();old=[n.vector.copy() for n in o.data.corner_normals];minz=min(v.co.z for v in o.data.vertices);caps=[p for p in o.data.polygons if p.normal.z<-.9 and max(o.data.vertices[i].co.z for i in p.vertices)<minz+.001];assert caps
capvertices=set(i for p in caps for i in p.vertices);sums=[Vector((0,0,0)) for v in o.data.vertices]
for t in o.data.loop_triangles:
 if abs(t.normal.z)<.3:
  a,b,c=[o.data.vertices[i].co for i in t.vertices];cross=(b-a).cross(c-a)
  for i in t.vertices:sums[i]+=cross
new=old[:];changed=[]
for p in o.data.polygons:
 for li in p.loop_indices:
  vi=o.data.loops[li].vertex_index
  if vi not in capvertices:continue
  if abs(p.normal.z)<.3:assert sums[vi].length>1e-12;new[li]=sums[vi].normalized()
  elif p in caps:new[li]=p.normal.copy()
  if new[li].angle(old[li],0)>.001:changed.append({'loop':li,'vertex':vi,'z':o.data.vertices[vi].co.z,'beforeToFaceDeg':math.degrees(old[li].angle(p.normal,0)),'afterToFaceDeg':math.degrees(new[li].angle(p.normal,0))})
o.data.normals_split_custom_set(new);assert geometry==[list(v.co) for v in o.data.vertices] and faces==[list(p.vertices) for p in o.data.polygons] and weights==[[(g.group,g.weight) for g in v.groups] for v in o.data.vertices];assert untouched=={m.name:signature(m) for m in meshes if m.name!='Jacket_Body'}
bad=[]
for p in o.data.polygons:
 if abs(p.normal.z)<.3:
  for li in p.loop_indices:
   vi=o.data.loops[li].vertex_index
   if o.data.vertices[vi].co.z<1.035:
    angle=math.degrees(o.data.corner_normals[li].vector.angle(p.normal,0))
    if angle>25:bad.append([li,angle])
assert not bad,bad
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD2_Idle.blend'));bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for m in meshes:m.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD2_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
rig.animation_data_clear()
for b in rig.pose.bones:b.matrix_basis.identity()
for a in list(bpy.data.actions):bpy.data.actions.remove(a)
bpy.context.scene.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD2_Neutral.blend'));bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD2_Neutral.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=False)
report={'status':'V11E_LOD2_BODY_HEM_NORMAL_ONLY_CANDIDATE_ROOT_VISUAL_PENDING','source':(src/'Viktoria_LOD2_Idle.blend').as_posix(),'sourceSha256':hashlib.sha256((src/'Viktoria_LOD2_Idle.blend').read_bytes()).hexdigest(),'rootCause':'Six decimated bottom vertices exceeded old absolute z0.93502 cutoff, leaving25side corners tilted43to47degrees. Cap adjacency includes those actual bottom-edge vertices.','minimumZ':minz,'capFaces':len(caps),'capVertices':len(capvertices),'changedCorners':changed,'lowerSideCornersOver25DegAfter':0,'positionsFacesWeightsExact':True,'unrelated28ModulesExact':True,'noMaterialsRigOrSkinChanges':True,'assetsWritten':False};(out/'source_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='changedCorners'}));print('changedCorners',len(changed))
