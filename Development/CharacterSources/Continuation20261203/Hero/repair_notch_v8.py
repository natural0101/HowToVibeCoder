"""Independent garment parts; rebuild true notched lapels fitted to supporting cloth."""
from pathlib import Path
import bpy,bmesh,json,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate';O=G/'review_shotgun_v8';O.mkdir(exist_ok=True)
def active(o):bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
def components(o):
 adj=[[] for v in o.data.vertices]
 for e in o.data.edges:a,b=e.vertices;adj[a].append(b);adj[b].append(a)
 seen=set();parts=[]
 for i in range(len(adj)):
  if i in seen:continue
  todo=[i];seen.add(i);ids=[]
  while todo:
   v=todo.pop();ids.append(v)
   for n in adj[v]:
    if n not in seen:seen.add(n);todo.append(n)
  parts.append(ids)
 return parts
def split(o,names):
 comps=components(o);assert len(comps)==len(names),(o.name,len(comps));results=[]
 for ids,name in zip(comps,names):
  copy=o.copy();copy.data=o.data.copy();copy.name=name;bpy.context.scene.collection.objects.link(copy);keep=set(ids)
  bm=bmesh.new();bm.from_mesh(copy.data);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in keep],context='VERTS');bm.to_mesh(copy.data);bm.free();results.append(copy)
 bpy.data.objects.remove(o,do_unlink=True);return results
def repair():
 rig=bpy.data.objects['Armature']
 jacket=split(bpy.data.objects['MODULE_Jacket'],['MODULE_JacketBody','MODULE_JacketCollar','MODULE_Lapel_L','MODULE_Pocket_L','MODULE_Lapel_R','MODULE_Pocket_R','MODULE_Button_1','MODULE_Button_2'])
 split(bpy.data.objects['MODULE_Shirt'],['MODULE_ShirtStand','MODULE_ShirtCollarFold','MODULE_ShirtBody','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R'])
 # The old torso/arms remain editable source; sleeves separated along the existing anatomical shell later.
 shell=jacket[0];shell.data.calc_loop_triangles();P=[v.co.copy() for v in shell.data.vertices];T=[tuple(t.vertices) for t in shell.data.loop_triangles];tree=BVHTree.FromPolygons(P,T,all_triangles=True);rows=[]
 for short,sg in [('L',1),('R',-1)]:
  old=bpy.data.objects['MODULE_Lapel_'+short];material=next(m for m in old.data.materials if 'Lapel' in m.name)
  outline=[(.057,1.464),(.092,1.440),(.084,1.415),(.111,1.421),(.132,1.390),(.040,1.180),(.007,1.14),(.044,1.350)]
  # Keep the canonical notch pattern; replace the detached analytic depth with real shell support.
  oldtree=BVHTree.FromPolygons([v.co.copy() for v in old.data.vertices],[tuple(p.vertices) for p in old.data.polygons])
  stats={'module':short,'supportedVertices':0,'unsupportedVertices':0,'maxDepthChange':0}
  def surface(x,z):
   p=tree.ray_cast(Vector((x,-.4,z)),Vector((0,1,0)),.55)[0]
   if p is not None and p.y<.08:return p.y-.003
   q=oldtree.ray_cast(Vector((x,-.4,z)),Vector((0,1,0)),.55)[0]
   return q.y if q is not None else -.04
  me=bpy.data.meshes.new('SupportedNotch_'+short);me.from_pydata([(sg*x,surface(sg*x,z),z) for x,z in outline],[],[tuple(range(len(outline)))]);ob=bpy.data.objects.new('NEW_Lapel_'+short,me);bpy.context.scene.collection.objects.link(ob)
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=7,use_grid_fill=True)
  for v in bm.verts:
   oldy=v.co.y;v.co.y=surface(v.co.x,v.co.z);stats['maxDepthChange']=max(stats['maxDepthChange'],abs(oldy-v.co.y))
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();active(ob);mod=ob.modifiers.new('Wool lapel thickness','SOLIDIFY');mod.thickness=.0018;mod.offset=-1;bpy.ops.object.modifier_apply(modifier=mod.name)
  # Same anatomical surface transfers skin weights to the new independent lapel.
  for b in rig.data.bones:ob.vertex_groups.new(name=b.name)
  for v in me.vertices:
   p,n,ti,dist=tree.find_nearest(v.co);ids=T[ti];a,b,c=[P[i] for i in ids];u=b-a;vv=c-a;w=p-a;den=u.dot(u)*vv.dot(vv)-u.dot(vv)**2
   if abs(den)<1e-16:fs=[1,0,0]
   else:
    bb=(vv.dot(vv)*w.dot(u)-u.dot(vv)*w.dot(vv))/den;cc=(u.dot(u)*w.dot(vv)-u.dot(vv)*w.dot(u))/den;fs=[max(0,1-bb-cc),max(0,bb),max(0,cc)];sm=sum(fs);fs=[f/sm for f in fs]
   weights={}
   for i,f in zip(ids,fs):
    for g in shell.data.vertices[i].groups:
     name=shell.vertex_groups[g.group].name;weights[name]=weights.get(name,0)+g.weight*f
   vals=sorted([(n,w) for n,w in weights.items() if w>1e-6],key=lambda t:-t[1])[:4];sm=sum(w for n,w in vals)
   for n,w in vals:ob.vertex_groups[n].add([v.index],w/sm,'REPLACE')
  ob.data.materials.append(material)
  for f in ob.data.polygons:f.use_smooth=True
  ob.parent=rig;mod=ob.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig;bpy.data.objects.remove(old,do_unlink=True);ob.name='MODULE_Lapel_'+short;rows.append(stats)
 return rows
reports=[]
for src,out in [(G/'review_shotgun_v7/Hero_Fingers_Cloth_v7.blend',O/'Hero_Modular_v8.blend'),(G/'review_shotgun_v7/Hero_Shotgun_Review.blend',O/'Hero_Shotgun_ClothPose.blend')]:
 bpy.ops.wm.open_mainfile(filepath=str(src));reports.append(repair());bpy.ops.wm.save_as_mainfile(filepath=str(out))
 if 'Modular' in out.name:
  bpy.ops.object.select_all(action='DESELECT');rig=bpy.data.objects['Armature']
  for o in bpy.data.objects:
   if o.name.startswith('MODULE_') or o==rig or o.name.startswith('Socket_'):o.select_set(True)
  bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(O/'Hero_Modular_v8.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=False)
(O/'notch_repair.json').write_text(json.dumps({'cause':'Notch was author-pattern geometry, but detached analytical lapel depth exposed a deep black cavity instead of supported cloth','fix':'Rebuilt identical notch outline against actual jacket support, 3mm clearance; independent collar/lapels/pockets/buttons/shirt components','reports':reports,'status':'ROOT_VISUAL_REVIEW_REQUIRED'},indent=2));print('V8_PREPARED',json.dumps(reports))
code=(S/'package_shotgun_v7.py').read_text().replace('review_shotgun_v7','review_shotgun_v8').replace("O/'Hero_Fingers_Cloth_v7.glb'","O/'Hero_Modular_v8.glb'")
(S/'package_shotgun_v8.py').write_text(code)
