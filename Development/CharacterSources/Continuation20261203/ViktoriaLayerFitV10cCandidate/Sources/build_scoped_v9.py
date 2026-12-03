"""CPU scoped V9: restore missing anatomical wrist continuation, separate upper cloth-rim normals."""
from pathlib import Path
import bpy,bmesh,json,math,hashlib,struct
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;base=s.parent.parent/'models/candidates';src=base/'viktoria_cloth_edges_v8_20261203/Viktoria_LOD0_Idle.blend';out=base/'viktoria_wrist_neckline_v9_20261203';out.mkdir(exist_ok=True);assert not (out/'Viktoria_LOD0_Idle_Time0.glb').exists()
bpy.ops.wm.open_mainfile(filepath=str(src));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
reference=bpy.data.objects['REFERENCE_Anatomy'];reference.data.calc_loop_triangles();P=[v.co.copy() for v in reference.data.vertices];T=[tuple(t.vertices) for t in reference.data.loop_triangles];W=[{reference.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in reference.data.vertices];tree=BVHTree.FromPolygons(P,T,all_triangles=True)
def weights(point):
 hit,no,ti,d=tree.find_nearest(point);a,b,c=[P[i] for i in T[ti]];u=b-a;v=c-a;w=hit-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 if abs(den)<1e-16:f=[1.,0.,0.]
 else:
  bb=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;cc=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den;f=[max(0.,1-bb-cc),max(0.,bb),max(0.,cc)]
 result={}
 for i,factor in zip(T[ti],f):
  for name,value in W[i].items():result[name]=result.get(name,0)+factor*value
 result=sorted(result.items(),key=lambda x:-x[1])[:4];total=sum(w for n,w in result);assert total>0 and all(n in rig.data.bones for n,w in result);return [(n,w/total) for n,w in result if w>1e-8]
reports=[]
for short,side in [('L','Left'),('R','Right')]:
 o=bpy.data.objects['Hand_'+short];before=[tuple(v.co) for v in o.data.vertices];beforePolys=[tuple(p.vertices) for p in o.data.polygons];beforeNormals=[n.vector.copy() for n in o.data.corner_normals];count=len(before);axis=(rig.data.bones[side+'LowerArm'].tail_local-rig.data.bones[side+'LowerArm'].head_local).normalized();wr=rig.data.bones[side+'Hand'].head_local
 bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table();edges=[e for e in bm.edges if e.is_boundary];boundary={v for e in edges for v in e.verts};assert len(edges)==len(boundary) and all(sum(e.is_boundary for e in v.link_edges)==2 for v in boundary);assert all(-.0041<(v.co-wr).dot(axis)<-.0039 for v in boundary)
 # Deterministic oriented loop; retain exact old boundary vertices and all existing faces.
 first=min(boundary,key=lambda v:v.index);order=[first];prev=None;cur=first
 while True:
  nxt=next(v for e in cur.link_edges if e.is_boundary for v in e.verts if v!=cur and v!=prev)
  if nxt==first:break
  order.append(nxt);prev,cur=cur,nxt
 assert len(order)==len(boundary);originalBoundary={v.index for v in order};prevrow=order;newweights={}
 for along in [-.016,-.028,-.040]:
  row=[]
  for v in order:
   delta=v.co-wr;radial=delta-axis*delta.dot(axis);direction=radial.normalized();center=wr+axis*along;point,n,ti,d=tree.ray_cast(center,direction,.08);assert point is not None,('Missing anatomical cross-section',side,along);nv=bm.verts.new(point);row.append(nv);newweights[nv]=weights(point)
  for k in range(len(row)):bm.faces.new((prevrow[k],prevrow[(k+1)%len(row)],row[(k+1)%len(row)],row[k]))
  prevrow=row
 bm.verts.index_update();weightrows={v.index:w for v,w in newweights.items()};bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
 assert before==[tuple(v.co) for v in o.data.vertices[:count]];assert beforePolys==[tuple(p.vertices) for p in o.data.polygons[:len(beforePolys)]]
 for index,ws in weightrows.items():
  for group in o.vertex_groups:group.remove([index])
  for name,value in ws:o.vertex_groups[name].add([index],value,'REPLACE')
 # Preserve all old shading except the shared wrist seam, whose new geometric fan is now continuous.
 for p in o.data.polygons:p.use_smooth=True
 o.data.update();normals=[]
 for li,loop in enumerate(o.data.loops):normals.append((0,0,0) if loop.vertex_index in originalBoundary or li>=len(beforeNormals) else beforeNormals[li])
 o.data.normals_split_custom_set(normals);reports.append({'module':o.name,'oldVertices':count,'addedVertices':len(o.data.vertices)-count,'addedFaces':len(o.data.polygons)-len(beforePolys),'oldGeometryExact':True,'wristBoundaryVertices':len(order),'extensionEndAlongWristMm':-40,'newWeightsFromReferenceAnatomy':True})
# The shoulder is a closed thin shell: separate incompatible corner normals locally.
body=bpy.data.objects['Jacket_Body'];old=[n.vector.copy() for n in body.data.corner_normals];body.data.calc_loop_triangles();links=[[] for v in body.data.vertices];cross=[]
for tri in body.data.loop_triangles:
 a,b,c=[body.data.vertices[i].co for i in tri.vertices];cross.append((b-a).cross(c-a))
 for vi in tri.vertices:links[vi].append(tri.index)
new=old[:];changed=0
for p in body.data.polygons:
 for li in p.loop_indices:
  vi=body.data.loops[li].vertex_index;co=body.data.vertices[vi].co;r=math.hypot(co.x,co.y-.035)
  if co.z<=1.449 or r>=.142:continue
  total=sum((cross[ti] for ti in links[vi] if body.data.loop_triangles[ti].normal.dot(p.normal)>.70710678),Vector((0,0,0)))
  if total.length<=1e-12:continue
  new[li]=total.normalized()
  if new[li].angle(old[li],0)>.001:changed+=1
body.data.normals_split_custom_set(new)
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];assert len(meshes)==29 and len(rig.data.bones)==49;bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD0_Idle.blend'));bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD0_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
report={'status':'NARROW_ANATOMICAL_WRIST_AND_NECKLINE_NORMAL_CANDIDATE_ROOT_PENDING','base':str(src),'handRepairs':reports,'bodyUpperCornerNormalsChanged':changed,'bodyGeometryUnchanged':True,'cuffGeometryUnchanged':True,'sleeveGeometryUnchanged':True,'materialChanges':False,'rigBones':49,'moduleCount':29,'rootLiveAttribution':'cuff black band hits sleeve through missing forearm; collar dark edge hits closed jacket body shell; neckline normal change remains a scoped causal probe'};(out/'source_repair_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
