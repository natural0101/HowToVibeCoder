"""Targeted hidden undercollar + tailored neckline; no face/hair/source edits."""
from pathlib import Path
import bpy,bmesh,json,math,hashlib,struct
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;BASE=S.parent/'models/candidates';OLD=BASE/'viktoria_idle49_v1_20261203';O=BASE/'viktoria_collar_v6_20261203';O.mkdir(exist_ok=True)
def sig(o):return hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest()
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts
fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
# Source collar carries the continuous cloth weight field, before decimation.
bpy.ops.wm.open_mainfile(filepath=str(BASE/'viktoria_tailored_modular_v5_20261203/Viktoria_Tailored_Modular_v5.blend'))
old=bpy.data.objects['Jacket_Collar'];old.data.calc_loop_triangles();P=[v.co.copy() for v in old.data.vertices];T=[tuple(t.vertices) for t in old.data.loop_triangles];W=[{old.vertex_groups[g.group].name:g.weight for g in v.groups} for v in old.data.vertices];weighttree=BVHTree.FromPolygons(P,T,all_triangles=True)
def weights(p):
 hit,no,ti,dist=weighttree.find_nearest(p);a,b,c=[P[i] for i in T[ti]];u=b-a;v=c-a;w=hit-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 if abs(den)<1e-16:f=[1,0,0]
 else:
  b1=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;c1=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den;f=[max(0,1-b1-c1),max(0,b1),max(0,c1)];f=[x/sum(f) for x in f]
 values={}
 for i,k in zip(T[ti],f):
  for n,x in W[i].items():values[n]=values.get(n,0)+x*k
 values=sorted([(n,x) for n,x in values.items() if x>1e-8],key=lambda t:-t[1])[:4];total=sum(x for n,x in values);return [(n,x/total) for n,x in values]
reports=[]
for lod in [0,1,2]:
 bpy.ops.wm.open_mainfile(filepath=str(OLD/f'Viktoria_LOD{lod}_Idle.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
 untouched={o.name:sig(o) for o in bpy.context.scene.objects if o.type=='MESH' and o.name not in ['Jacket_Body','Jacket_Collar']}
 head=bpy.data.objects['viktoria_HeadSkin'];headtree=BVHTree.FromPolygons([v.co.copy() for v in head.data.vertices],[tuple(p.vertices) for p in head.data.polygons])
 def neck(a,z,clear):
  d=Vector((math.cos(a),math.sin(a),0));p=headtree.ray_cast(Vector((0,.035,z)),d,.3)[0]
  if p is None:raise RuntimeError(('neck missed',a,z))
  return p+d*clear
 # Tuck only the original raw neckline beneath the collar roll. Shoulder/sleeve
 # seams are outside this compact radial patch and retain their exact vertices.
 body=bpy.data.objects['Jacket_Body'];changed=[];changedids=set();originalnormals=[n.vector.copy() for n in body.data.corner_normals]
 for v in body.data.vertices:
  p=v.co.copy();r=math.hypot(p.x,p.y-.035);factor=smooth(1.449,1.486,p.z)*(1-smooth(.102,.142,r))
  if factor<=0:continue
  a=math.atan2(p.y-.035,p.x);target=neck(a,1.477,.0085);rr=math.hypot(target.x,target.y-.035)
  if r<=rr:continue
  d=Vector((math.cos(a),math.sin(a),0));v.co-=d*((r-rr)*factor);v.co.z-=.010*factor;changed.append((v.co-p).length);changedids.add(v.index)
 body.data.update()
 # Recompute only changed faces' normals. Preserve custom seam normals on all
 # untouched jacket/sleeve regions; zero-vector asks Blender for geometric normal.
 changedloops={i for p in body.data.polygons if any(v in changedids for v in p.vertices) for i in p.loop_indices}
 body.data.normals_split_custom_set([(0,0,0) if i in changedloops else n for i,n in enumerate(originalnormals)])
 oldcollar=bpy.data.objects['Jacket_Collar'];material=oldcollar.data.materials[0];bpy.data.objects.remove(oldcollar,do_unlink=True)
 count=113;angles=[-.5+(math.pi+1)*i/(count-1) for i in range(count)];rails=[]
 for i,a in enumerate(angles):
  end=1-smooth(0,.15,min(i,count-1-i)/(count-1));d=Vector((math.cos(a),math.sin(a),0));roll=neck(a,1.491,.0062);fall=neck(a,1.468,.0062)+d*.014;fall.z=1.468
  roll=roll.lerp(Vector(((1 if math.cos(a)>0 else -1)*.047,-.021,1.478)),end)
  fall=fall.lerp(Vector(((1 if math.cos(a)>0 else -1)*.081,-.020,1.438)),end)
  seam=roll.lerp(fall,.75)-d*.004-Vector((0,0,.006));rails.append((seam,roll,fall))
 rows=[]
 for j in range(4):rows.append([seam.lerp(roll,j/3) for seam,roll,fall in rails])
 for j in range(1,9):
  u=j/8;rows.append([roll.lerp(fall,u)+Vector((math.cos(a),math.sin(a),0))*(.001*math.sin(math.pi*u)) for (seam,roll,fall),a in zip(rails,angles)])
 verts=[tuple(p) for row in rows for p in row];faces=[]
 for r in range(len(rows)-1):
  for c in range(count-1):a=r*count+c;faces.append((a,a+1,a+1+count,a+count))
 me=bpy.data.meshes.new('TailoredHiddenUndercollar');me.from_pydata(verts,[],faces);me.update();collar=bpy.data.objects.new('Jacket_Collar',me);bpy.context.scene.collection.objects.link(collar)
 bpy.ops.object.select_all(action='DESELECT');collar.select_set(True);bpy.context.view_layer.objects.active=collar;m=collar.modifiers.new('Woven cloth thickness','SOLIDIFY');m.thickness=.0013;m.offset=-1;bpy.ops.object.modifier_apply(modifier=m.name)
 bm=bmesh.new();bm.from_mesh(collar.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(collar.data);bm.free()
 for p in collar.data.polygons:p.use_smooth=True
 collar.data.materials.append(material)
 for b in rig.data.bones:collar.vertex_groups.new(name=b.name)
 for v in collar.data.vertices:
  for name,value in weights(v.co):collar.vertex_groups[name].add([v.index],value,'REPLACE')
 collar.parent=rig;m=collar.modifiers.new('Common anatomical skeleton','ARMATURE');m.object=rig
 assert untouched=={o.name:sig(o) for o in bpy.context.scene.objects if o.type=='MESH' and o.name in untouched}
 bpy.context.preferences.filepaths.save_version=0;bpy.context.scene.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Idle.blend'))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')]
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in meshes:o.select_set(True)
 bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.gltf(filepath=str(O/f'Viktoria_LOD{lod}_Idle.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1)
 reports.append({'lod':lod,'necklineChangedVertices':len(changed),'necklineMaxMoveMm':max(changed)*1000,'unchangedOtherMeshHashes':untouched,'commonRigBones':len(rig.data.bones),'modules':len(meshes),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes)})
 print('COLLAR_V6_CANDIDATE',lod,len(changed),max(changed)*1000,flush=True)
(O/'repair_manifest.json').write_text(json.dumps({'status':'COLLAR_GEOMETRY_CANDIDATE_CPU_AND_ROOT_PENDING','diagnosis':'Visible undercollar shelf and intersecting raw neckline, present in full source before LOD reduction','changed':['Jacket_Collar','Jacket_Body upper neckline and local face normals only'],'lods':reports},indent=2))
