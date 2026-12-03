"""V10 fixes measured inter-layer intersections; preserves full cloth shells and anatomical V9 wrists."""
from pathlib import Path
import bpy,json,math,struct,hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;base=s.parent.parent/'models/candidates';out=base/'viktoria_layer_fit_v10b_20261203';out.mkdir(exist_ok=True);assert not (out/'Viktoria_LOD0_Idle_Time0.glb').exists()
bpy.ops.wm.open_mainfile(filepath=str(base/'viktoria_cloth_edges_v8_20261203/Viktoria_LOD0_Idle.blend'));acceptedBodyNormals=[n.vector.copy() for n in bpy.data.objects['Jacket_Body'].data.corner_normals]
bpy.ops.wm.open_mainfile(filepath=str(base/'viktoria_wrist_neckline_v9_20261203/Viktoria_LOD0_Idle.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1);body=bpy.data.objects['Jacket_Body'];assert len(acceptedBodyNormals)==len(body.data.loops);body.data.normals_split_custom_set(acceptedBodyNormals)
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def treeof(o):return BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
def radii(tree,center,direction):
 result=[];cursor=center.copy();traveled=0
 for k in range(6):
  p,n,ti,d=tree.ray_cast(cursor,direction,.09-traveled)
  if p is None:break
  traveled+=d;result.append(traveled);cursor=p+direction*.000001;traveled+=.000001
 return result
cuffreports=[]
for side,short in [('Left','L'),('Right','R')]:
 cuff=bpy.data.objects['Shirt_Cuff_'+short];sleeve=bpy.data.objects['Jacket_Sleeve_'+short];ct=treeof(cuff);st=treeof(sleeve);wr=rig.data.bones[side+'Hand'].head_local;axis=(rig.data.bones[side+'LowerArm'].tail_local-rig.data.bones[side+'LowerArm'].head_local).normalized();old=[v.co.copy() for v in cuff.data.vertices];low=min((p-wr).dot(axis) for p in old);high=max((p-wr).dot(axis) for p in old);moves=[]
 for vertex,p in zip(cuff.data.vertices,old):
  along=(p-wr).dot(axis);blend=1-smooth(-.025,-.020,along)
  if blend<=0:continue
  radial=p-wr-axis*along;direction=radial.normalized();sample=min(along,-.0254);hits=radii(st,wr+axis*sample,direction);assert hits,('No sleeve inner wall',side,along);inner=min(hits);chits=radii(ct,wr+axis*max(low+.0015,min(high-.0015,along)),direction);assert chits,('No cuff outer wall',side,along);outer=max(chits);delta=max(0,outer-(inner-.00125))*blend;assert delta<.006,(side,delta);vertex.co-=direction*delta
  if delta>1e-8:moves.append(delta)
 cuff.data.update();cuff.data.normals_split_custom_set([(0,0,0) for l in cuff.data.loops]);cuffreports.append({'module':cuff.name,'movedVertices':len(moves),'maxRadialMoveMm':max(moves)*1000,'minimumSleeveInnerRadialClearanceTargetMm':1.25,'wristEndAfterMinus20mmUntouched':all(cuff.data.vertices[i].co==p for i,p in enumerate(old) if (p-wr).dot(axis)>=-.020),'facesAndThicknessShellRetained':True})
# Outer collar fall must sit outside the shoulder. The hidden return remains sewn inside.
collar=bpy.data.objects['Jacket_Collar'];old=[v.co.copy() for v in collar.data.vertices];assert len(old)==2712;bt=treeof(body);body.data.calc_loop_triangles();P=[v.co.copy() for v in body.data.vertices];T=[tuple(t.vertices) for t in body.data.loop_triangles];wt=BVHTree.FromPolygons(P,T,all_triangles=True);BW=[{body.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in body.data.vertices]
def bodyweights(p):
 q,n,ti,d=wt.find_nearest(p);a,b,c=[P[i] for i in T[ti]];u=b-a;v=c-a;w=q-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 if abs(den)<1e-16:f=[1.,0.,0.]
 else:
  bb=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;cc=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den;f=[max(0.,1-bb-cc),max(0.,bb),max(0.,cc)]
 r={}
 for i,k in zip(T[ti],f):
  for name,value in BW[i].items():r[name]=r.get(name,0)+k*value
 total=sum(r.values());return {n:w/total for n,w in r.items()}
oldweights=[{collar.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in collar.data.vertices];moves=[];wchanged=0
for i in range(113):
 fall=old[1243+i];hit,n,fi,d=bt.ray_cast(Vector((fall.x,fall.y,1.60)),Vector((0,0,-1)),.25);delta=hit.z+.0013-fall.z if hit is not None else 0;assert abs(delta)<.018,(i,delta)
 for row in range(12):
  index=row*113+i;u=max(0,(row-3)/8);dz=delta*u
  if row>3:
   p=old[index];h,n,fi,d=bt.ray_cast(Vector((p.x,p.y,1.60)),Vector((0,0,-1)),.25)
   if h is not None:dz=max(dz,h.z+.0013-p.z)
  for offset in [0,1356]:
   collar.data.vertices[index+offset].co.z+=dz
   if abs(dz)>1e-8:moves.append(dz)
  blend=(1-row/3)**2 if row<=3 else u*u
  if blend<=0:continue
  target=bodyweights(collar.data.vertices[index].co);start=oldweights[index];merged={n:start.get(n,0)*(1-blend)+target.get(n,0)*blend for n in start.keys()|target.keys()};merged=sorted([(n,w) for n,w in merged.items() if w>1e-8],key=lambda x:-x[1])[:4];total=sum(w for n,w in merged)
  for offset in [0,1356]:
   vi=index+offset
   for group in list(collar.data.vertices[vi].groups):collar.vertex_groups[group.group].remove([vi])
   for name,value in merged:collar.vertex_groups[name].add([vi],value/total,'REPLACE')
   wchanged+=1
collar.data.update();collar.data.normals_split_custom_set([(0,0,0) for l in collar.data.loops]);assert all(collar.data.vertices[i].co==old[i] for i in list(range(339,452))+list(range(1695,1808)))
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];assert len(meshes)==29 and len(rig.data.bones)==49;bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out/'Viktoria_LOD0_Idle.blend'));bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(out/'Viktoria_LOD0_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
report={'status':'ACTUAL_INTERSECTION_DRIVEN_LAYER_FIT_CANDIDATE_ROOT_PENDING','cuffs':cuffreports,'collar':{'maxOuterFallMoveMm':max(abs(x) for x in moves)*1000,'topRollUnchanged':True,'hiddenReturnGeometryUnchanged':True,'seamWeightsAnchoredToBodyVertices':wchanged,'outerFallVerticalClearanceMm':1.3,'fullThicknessShellRetained':True},'v9AnatomicalWristsPreserved':True,'v9UpperBodyNormalsHypothesisRevertedToV8':True,'bodyGeometryUnchanged':True,'materialsUnchanged':True,'moduleCount':29,'boneCount':49,'assetWrites':False};(out/'source_repair_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
