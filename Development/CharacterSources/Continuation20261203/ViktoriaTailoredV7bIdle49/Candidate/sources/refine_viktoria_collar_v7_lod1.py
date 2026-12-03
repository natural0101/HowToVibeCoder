"""One local LOD1 neck skin-field repair; frozen v6 remains unchanged."""
from pathlib import Path
import bpy,json,shutil,hashlib,struct,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;BASE=S.parent/'models/candidates';OLD=BASE/'viktoria_collar_v6_20261203';O=BASE/'viktoria_collar_v7_20261203'
assert not O.exists(),'Candidate path must be fresh';O.mkdir()
for lod in [0,1,2]:
 for ext in ['blend','glb']:shutil.copy2(OLD/f'Viktoria_LOD{lod}_Idle.{ext}',O/f'Viktoria_LOD{lod}_Idle.{ext}')
bpy.ops.wm.open_mainfile(filepath=str(OLD/'Viktoria_LOD0_Idle.blend'));source=bpy.data.objects['Jacket_Body'];source.data.calc_loop_triangles();P=[v.co.copy() for v in source.data.vertices];T=[tuple(t.vertices) for t in source.data.loop_triangles];W=[{source.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in source.data.vertices];tree=BVHTree.FromPolygons(P,T,all_triangles=True)
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def transfer(p):
 hit,no,ti,d=tree.find_nearest(p);a,b,c=[P[i] for i in T[ti]];u=b-a;v=c-a;w=hit-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 if abs(den)<1e-16:f=[1,0,0]
 else:
  b1=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;c1=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den;f=[max(0,1-b1-c1),max(0,b1),max(0,c1)];f=[x/sum(f) for x in f]
 values={}
 for i,k in zip(T[ti],f):
  for n,x in W[i].items():values[n]=values.get(n,0)+x*k
 return values
bpy.ops.wm.open_mainfile(filepath=str(OLD/'Viktoria_LOD1_Idle.blend'));rig=bpy.data.objects['Armature'];o=bpy.data.objects['Jacket_Body'];before=hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest();center=Vector((.06090327,.03120667,1.47220925));changed=[]
for v in o.data.vertices:
 amount=1-smooth(.002,.006,(v.co-center).length)
 if amount<=0:continue
 old={o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8};new=transfer(v.co);mixed={n:(1-amount)*old.get(n,0)+amount*new.get(n,0) for n in old.keys()|new.keys()};mixed=sorted([(n,x) for n,x in mixed.items() if x>1e-8],key=lambda t:-t[1])[:4];total=sum(x for n,x in mixed);mixed={n:x/total for n,x in mixed}
 for group in list(v.groups):o.vertex_groups[group.group].remove([v.index])
 for n,x in mixed.items():o.vertex_groups[n].add([v.index],x,'REPLACE')
 changed.append({'vertex':v.index,'position':list(v.co),'old':old,'new':mixed,'blend':amount})
assert before==hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest()
bpy.context.scene.frame_set(1);bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(O/'Viktoria_LOD1_Idle.blend'))
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts
fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for m in bpy.context.scene.objects:
 if m.type=='MESH' and m.parent==rig and not m.name.startswith('REFERENCE'):m.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(O/'Viktoria_LOD1_Idle.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1)
report={'status':'LOCAL_LOD1_WEIGHTS_CANDIDATE_CHECKS_PENDING','cause':'Neckline rest-position compression retained old weight-field spacing and inverted one tiny LOD1 triangle in the 35-degree stress pose.','method':'Barycentric LOD0 corrected neckline skin field, smooth 2-6 mm support around the one affected triangle','restGeometryUnchanged':True,'changedVertices':changed,'lod0AndLod2ByteIdenticalToV6':all((OLD/f'Viktoria_LOD{l}_Idle.{e}').read_bytes()==(O/f'Viktoria_LOD{l}_Idle.{e}').read_bytes() for l in [0,2] for e in ['blend','glb'])}
(O/'lod1_neck_weight_refinement.json').write_text(json.dumps(report,indent=2));print('LOD1_LOCAL_FIELD',len(changed),report['lod0AndLod2ByteIdenticalToV6'])
