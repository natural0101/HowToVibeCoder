"""Fit the actual protruding shirt layer beneath the jacket neckline; retain cloth shell and anatomy."""
from pathlib import Path
import bpy,json,math,hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';src=base/'viktoria_layer_fit_v10c_lods_20261203';out=base/'viktoria_inner_shirt_fit_v11d_lods_20261203';out.mkdir(exist_ok=True);assert not (out/f'Viktoria_LOD{lod}_Idle_Time0.glb').exists();bpy.ops.wm.open_mainfile(filepath=str(src/f'Viktoria_LOD{lod}_Idle.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
t=(s/'build_scoped_v11a.py').read_text();exec(t[t.index('normalrows=[]'):t.index("collar=bpy.data.objects")])
body=bpy.data.objects['Jacket_Body'];shirt=bpy.data.objects['Shirt_Body'];body.data.calc_loop_triangles();P=[v.co.copy() for v in body.data.vertices];T=[tuple(t.vertices) for t in body.data.loop_triangles];bt=BVHTree.FromPolygons(P,T,all_triangles=True);st=BVHTree.FromPolygons([v.co.copy() for v in shirt.data.vertices],[tuple(p.vertices) for p in shirt.data.polygons]);BW=[{body.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in body.data.vertices];old=[v.co.copy() for v in shirt.data.vertices];oldfaces=[tuple(p.vertices) for p in shirt.data.polygons];oldnormals=[n.vector.copy() for n in shirt.data.corner_normals];center=Vector((0,.035,1.40));moves=[];moved=set()
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def hits(tree,direction):
 cursor=center.copy();traveled=0.;result=[]
 for k in range(8):
  p,n,ti,d=tree.ray_cast(cursor,direction,.3-traveled)
  if p is None:break
  traveled+=d;result.append((traveled,p,ti));cursor=p+direction*.000001;traveled+=.000001
 return result
def weights(p,ti):
 a,b,c=[P[i] for i in T[ti]];u=b-a;v=c-a;w=p-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 if abs(den)<1e-16:f=[1.,0.,0.]
 else:
  bb=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;cc=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den;f=[max(0.,1-bb-cc),max(0.,bb),max(0.,cc)]
 r={}
 for i,k in zip(T[ti],f):
  for name,value in BW[i].items():r[name]=r.get(name,0)+k*value
 total=sum(r.values());return {n:w/total for n,w in r.items()}
for v,p in zip(shirt.data.vertices,old):
 blend=smooth(1.425,1.45,p.z)*smooth(.040,.055,abs(p.x))
 if blend<=0:continue
 direction=(p-center).normalized();bh=hits(bt,direction);sh=hits(st,direction)
 if not bh or not sh:continue
 inner,contact,ti=min(bh,key=lambda h:h[0]);outer=max(h[0] for h in sh);delta=max(0,outer-(inner-.002))*blend
 if delta<=1e-8:continue
 assert delta<.025,(v.index,delta);v.co-=direction*delta;moved.add(v.index);moves.append({'vertex':v.index,'moveMm':delta*1000,'source':list(p),'target':list(v.co)})
shirt.data.update();affected=set(moved)
for p in shirt.data.polygons:
 if any(i in moved for i in p.vertices):affected.update(p.vertices)
shirt.data.normals_split_custom_set([(0,0,0) if l.vertex_index in affected else oldnormals[l.index] for l in shirt.data.loops]);assert oldfaces==[tuple(p.vertices) for p in shirt.data.polygons]
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts;fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out/f'Viktoria_LOD{lod}_Idle.blend'));bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(out/f'Viktoria_LOD{lod}_Idle_Time0.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)
report={'status':'V11D_SHIRT_LAYER_FIT_CANDIDATE_CHECKS_PENDING','base':'V10c own farLOD','lod':lod,'normalFixes':normalrows,'shirtMovedVertices':len(moved),'shirtMaxMoveMm':max(r['moveMm'] for r in moves),'shirtFitMethod':'Upper lateral shirt z>1.425m, abs(x)>.04m: spherical radial fit beneath actual jacket inner surface with2mm clearance, original shirt skin weights retained, smooth boundary feather. Faces retained; central shirt front and neck stand untouched.','collarV10cExact':True,'shirtFacesRetained':True,'anatomyMaterialsCuffsUnchanged':True,'assetWrites':False};(out/f'lod{lod}_source_repair_receipt.json').write_text(json.dumps(report,indent=2));(out/f'lod{lod}_shirt_vertex_changes.json').write_text(json.dumps(moves,indent=2));print(json.dumps(report))
