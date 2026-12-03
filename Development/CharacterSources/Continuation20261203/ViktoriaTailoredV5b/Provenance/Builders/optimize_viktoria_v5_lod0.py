"""CPU LOD0 candidate. Sew all shared garment seams BEFORE reduction,
then partition the same reduced surface back into independent modules.
Full-quality v5 is immutable. No render, Unity or Assets writes.
"""
from pathlib import Path
import bpy,bmesh,json,math,hashlib
import numpy as np
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;BASE=S.parent/'models/candidates';SOURCE=BASE/'viktoria_tailored_modular_v5_20261203';O=BASE/'viktoria_optimized_v5a_20261203';O.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'Viktoria_Tailored_Modular_v5.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
LOD_LEVEL=int(globals().get('LOD_LEVEL',0));assert LOD_LEVEL in [0,1,2]
# Exact root review pose, used only to preserve bends during reduction.
action=rig.animation_data.action;rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis.identity()
for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
 b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
poseMatrices={b.name:np.asarray(b.matrix@b.bone.matrix_local.inverted()) for b in rig.pose.bones}
for b in rig.pose.bones:b.matrix_basis.identity()
rig.animation_data.action=action;bpy.context.scene.frame_set(1)
def inverted_faces(o):
 o.data.calc_loop_triangles();p=np.asarray([v.co[:] for v in o.data.vertices]);mat=np.zeros((len(p),4,4))
 for v in o.data.vertices:
  for g in v.groups:mat[v.index]+=g.weight*poseMatrices[o.vertex_groups[g.group].name]
 moved=np.einsum('nij,nj->ni',mat,np.column_stack([p,np.ones(len(p))]))[:,:3];ids=np.array([t.vertices[:] for t in o.data.loop_triangles]);n=np.cross(p[ids[:,1]]-p[ids[:,0]],p[ids[:,2]]-p[ids[:,0]]);nn=np.cross(moved[ids[:,1]]-moved[ids[:,0]],moved[ids[:,2]]-moved[ids[:,0]]);expected=np.einsum('nij,nj->ni',mat[ids].mean(axis=1)[:,:3,:3],n);dot=np.einsum('ni,ni->n',nn,expected)
 return {o.data.loop_triangles[int(i)].polygon_index for i in np.flatnonzero(dot<-1e-14)}
def active(o):
 bpy.ops.object.select_all(action='DESELECT');o.hide_set(False);o.select_set(True);bpy.context.view_layer.objects.active=o
def apply(o,m):active(o);bpy.ops.object.modifier_apply(modifier=m.name)
def triangles(o):return sum(len(p.vertices)-2 for p in o.data.polygons)
def clear_normals(o):
 if o.data.has_custom_normals:
  active(o);bpy.ops.mesh.customdata_custom_splitnormals_clear()
def normalize(o):
 # Decimation interpolates compatible source weights. Ignore numeric dust only.
 for v in o.data.vertices:
  vals=sorted([(g.group,g.weight) for g in v.groups if g.weight>1e-8],key=lambda x:-x[1])[:4];total=sum(w for g,w in vals)
  for group in list(v.groups):o.vertex_groups[group.group].remove([v.index])
  for group,w in vals:o.vertex_groups[group].add([v.index],w/total,'REPLACE')
def reduce(o,target):
 before=triangles(o)
 if before<=target:return
 m=o.modifiers.new('Controlled source reduction','DECIMATE');m.decimate_type='COLLAPSE';m.ratio=target/before;m.use_collapse_triangulate=True;apply(o,m);normalize(o)
def sewn_group(names,target):
 originals=[bpy.data.objects[n] for n in names];points=[];faces=[];owner=[];sourceWeights=[];before=sum(triangles(o) for o in originals)
 for num,o in enumerate(originals):
  offset=len(points);points.extend([v.co.copy() for v in o.data.vertices]);o.data.calc_loop_triangles();faces.extend([tuple(i+offset for i in t.vertices) for t in o.data.loop_triangles]);owner.extend([num]*len(o.data.loop_triangles))
  sourceWeights.extend([{o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in o.data.vertices])
  o.modifiers.clear()
 tree=BVHTree.FromPolygons(points,faces,all_triangles=True);active(originals[0])
 for o in originals:o.select_set(True)
 bpy.ops.object.join();merged=bpy.context.object;clear_normals(merged)
 bm=bmesh.new();bm.from_mesh(merged.data);beforeverts=len(bm.verts);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(merged.data);bm.free();welded=beforeverts-len(merged.data.vertices)
 reduce(merged,target)
 # Evaluate the accepted source skin field at the reduced surface. Collapse's
 # generic attribute averaging is not accurate enough near a thin bent sleeve.
 merged.vertex_groups.clear()
 for b in rig.data.bones:merged.vertex_groups.new(name=b.name)
 def assign_source(v):
  for g in list(v.groups):merged.vertex_groups[g.group].remove([v.index])
  p,normal,ti,d=tree.find_nearest(v.co);ids=faces[ti];a,b,c=[points[i] for i in ids];u=b-a;vv=c-a;w=p-a;den=u.dot(u)*vv.dot(vv)-u.dot(vv)**2
  if abs(den)<1e-16:factors=[1.,0.,0.]
  else:
   bb=(vv.dot(vv)*w.dot(u)-u.dot(vv)*w.dot(vv))/den;cc=(u.dot(u)*w.dot(vv)-u.dot(vv)*w.dot(u))/den;factors=[max(0.,1-bb-cc),max(0.,bb),max(0.,cc)]
  weights_={}
  for i,factor in zip(ids,factors):
   for bone,wgt in sourceWeights[i].items():weights_[bone]=weights_.get(bone,0)+wgt*factor
  vals=sorted(weights_.items(),key=lambda x:-x[1])[:4];total=sum(w for n,w in vals)
  for bone,wgt in vals:
   if wgt>1e-8:merged.vertex_groups[bone].add([v.index],wgt/total,'REPLACE')
 for v in merged.data.vertices:assign_source(v)
 refinements=[]
 if LOD_LEVEL>0:
  for attempt in range(5):
   bad=inverted_faces(merged)
   if not bad:break
   assert len(bad)<2000,('Excessive reduced pose damage',len(bad))
   bm=bmesh.new();bm.from_mesh(merged.data);bm.faces.ensure_lookup_table();beforeCoords={tuple(v.co) for v in bm.verts};edges={e for i in bad for e in bm.faces[i].edges};bmesh.ops.subdivide_edges(bm,edges=list(edges),cuts=1,use_grid_fill=True);newverts=[v for v in bm.verts if tuple(v.co) not in beforeCoords]
   bm.normal_update()
   for v in newverts:
    # Thin cloth has two nearby surfaces. Nearest projection can jump from
    # the outer shell to its lining; keep the oriented side of this face.
    direction=v.normal.normalized();p,n,ti,d=tree.ray_cast(v.co+direction*.008,-direction,.016)
    v.co=p if p is not None and n.dot(direction)>.2 else tree.find_nearest(v.co)[0]
   newCoords={tuple(v.co) for v in newverts};bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(merged.data);bm.free();merged.data.update()
   for v in merged.data.vertices:
    if tuple(v.co) in newCoords:assign_source(v)
   refinements.append({'badFacesBefore':len(bad),'newVertices':len(newCoords)})
 for p in merged.data.polygons:p.use_smooth=True
 merged.data.update();normals=[v.normal.copy() for v in merged.data.vertices];weights=[[(merged.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in merged.data.vertices];bins=[[] for n in names]
 for p in merged.data.polygons:
  center=sum((merged.data.vertices[i].co for i in p.vertices),Vector())/len(p.vertices);hit,normal,ti,d=tree.find_nearest(center);bins[owner[ti]].append(tuple(p.vertices))
 material=merged.data.materials[0];outputs=[]
 for name,fs in zip(names,bins):
  ids=sorted({i for f in fs for i in f});imap={src:i for i,src in enumerate(ids)};me=bpy.data.meshes.new(name+'_LOD0');me.from_pydata([merged.data.vertices[i].co for i in ids],[],[tuple(imap[i] for i in f) for f in fs]);me.update();o=bpy.data.objects.new(name+'_Reduced',me);bpy.context.scene.collection.objects.link(o);o.data.materials.append(material)
  for p in me.polygons:p.use_smooth=True
  me.normals_split_custom_set_from_vertices([normals[i] for i in ids])
  for b in rig.data.bones:o.vertex_groups.new(name=b.name)
  for i,src in enumerate(ids):
   for bone,w in weights[src]:o.vertex_groups[bone].add([i],w,'REPLACE')
  o.parent=rig;m=o.modifiers.new('Common anatomical skeleton','ARMATURE');m.object=rig;outputs.append((name,o))
 bpy.data.objects.remove(merged,do_unlink=True)
 for name,o in outputs:o.name=name
 return {'modules':names,'sourceTriangles':before,'targetTriangles':target,'actualTriangles':sum(triangles(o) for n,o in outputs),'seamDuplicatesWeldedBeforeReduction':welded,'adaptivePoseRefinements':refinements,'method':'single sewn mesh reduction before exact face repartition'}
# Retain the proven 6500-triangle shirt on all LODs. A more aggressive thin
# shell produced unstable bends; that small cost is preferable to damaged cloth.
groups=[sewn_group(['Jacket_Body','Jacket_Sleeve_L','Jacket_Sleeve_R'],[35000,18000,6000][LOD_LEVEL]),sewn_group(['Shirt_Body','Shirt_CollarStand'],6500)]
targets={'viktoria_HeadSkin':30000,'Hand_L':5000,'Hand_R':5000,'Trousers':6000,'Viktoria_HairCap_Retopology_CANDIDATE':12672,'Viktoria_eye_l':2200,'Jacket_Collar':1800,'Shirt_CollarLeaf_L':600,'Shirt_CollarLeaf_R':600,'Viktoria_LowBun_CANDIDATE':1000,'Viktoria_TaperedBrows_CANDIDATE':800,'Shoe_Upper_L':800,'Shoe_Upper_R':800,'Shirt_Cuff_L':350,'Shirt_Cuff_R':350,'Jacket_Button_1':180,'Jacket_Button_2':180}
if LOD_LEVEL==1:targets.update({'viktoria_HeadSkin':16000,'Hand_L':2500,'Hand_R':2500,'Trousers':3500,'Viktoria_eye_l':1400,'Jacket_Collar':1100,'Shirt_CollarLeaf_L':400,'Shirt_CollarLeaf_R':400,'Viktoria_LowBun_CANDIDATE':700,'Viktoria_TaperedBrows_CANDIDATE':500,'Shoe_Upper_L':500,'Shoe_Upper_R':500,'Shirt_Cuff_L':250,'Shirt_Cuff_R':250,'Jacket_Button_1':120,'Jacket_Button_2':120})
if LOD_LEVEL==2:targets.update({'viktoria_HeadSkin':6000,'Hand_L':1000,'Hand_R':1000,'Trousers':1600,'Viktoria_eye_l':600,'Jacket_Collar':450,'Shirt_CollarLeaf_L':200,'Shirt_CollarLeaf_R':200,'Viktoria_LowBun_CANDIDATE':350,'Viktoria_TaperedBrows_CANDIDATE':200,'Shoe_Upper_L':300,'Shoe_Upper_R':300,'Shirt_Cuff_L':150,'Shirt_Cuff_R':150,'Jacket_Button_1':60,'Jacket_Button_2':60,'Jacket_Lapel_L':250,'Jacket_Lapel_R':250,'Shoe_Sole_L':180,'Shoe_Sole_R':180,'viktoria_MouthCavity':140,'Jacket_PocketFlap_L':100,'Jacket_PocketFlap_R':100})
rows=[]
for name,target in targets.items():
 o=bpy.data.objects[name];before=triangles(o)
 # The source armature remains; simplify only undeformed rest geometry.
 arm=[m for m in o.modifiers if m.type=='ARMATURE']
 for m in arm:o.modifiers.remove(m)
 reduce(o,target);m=o.modifiers.new('Common anatomical skeleton','ARMATURE');m.object=rig
 rows.append({'module':name,'sourceTriangles':before,'targetTriangles':target,'actualTriangles':triangles(o),'uvLayersPreserved':[uv.name for uv in o.data.uv_layers]})
objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];total=sum(triangles(o) for o in objects)
assert len(objects)==29 and len(rig.data.bones)==49
bpy.ops.wm.save_as_mainfile(filepath=str(O/f'Viktoria_LOD{LOD_LEVEL}.blend'))
report={'status':f'LOD{LOD_LEVEL}_CPU_CANDIDATE_FRESH_ROOT_REVIEW_REQUIRED','sourceImmutable':str(SOURCE/'Viktoria_Tailored_Modular_v5.blend'),'sourceTriangles':636348,'totalTriangles':total,'commonRigBones':49,'independentModules':29,'sewnGroups':groups,'individualReductions':rows,'modules':[{'name':o.name,'vertices':len(o.data.vertices),'triangles':triangles(o)} for o in objects],'renders':0,'installed':False}
(O/f'lod{LOD_LEVEL}_manifest.json').write_text(json.dumps(report,indent=2));print('VIKTORIA_LOD',LOD_LEVEL,total,'triangles',json.dumps(groups))
