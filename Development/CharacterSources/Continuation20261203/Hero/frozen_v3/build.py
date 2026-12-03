"""Modular protagonist: MPFB anatomy-derived garment, separate skinned modules.
No geometry from the rejected jacket is reused. Staging only.
"""
from pathlib import Path
import bpy,bmesh,json,runpy,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;R=S.parent/'hero_rebuild'
H=runpy.run_path(str(R/'source.py'))
def helper(n,*a,**kw):return H[n](*a,**kw)
bpy.ops.wm.open_mainfile(filepath=str(R/'anatomy.blend'))
bpy.context.scene.render.threads_mode='FIXED';bpy.context.scene.render.threads=2
bpy.context.scene.cycles.device='CPU'
d=json.loads((R/'base.json').read_text());rig=bpy.data.objects[d['rig']];body=bpy.data.objects[d['body']]
body.hide_set(False);body.hide_render=False
parts=[]
def mat(name,c,rough=.7,metal=0):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True
 p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
 return m
M={'coat':mat('Mat_Hero_Blazer',(.19,.012,.024)), 'lapel':mat('Mat_Hero_Lapel',(.155,.010,.018)), 'skin':mat('Mat_Hero_Hands',(.807,.540,.381),.55), 'shirt':mat('Mat_Hero_Shirt',(.82,.80,.73)), 'tie':mat('Mat_Hero_Tie',(.022,.028,.034)), 'trousers':mat('Mat_Hero_Trousers',(.024,.029,.038)), 'shoe':mat('Mat_Hero_Shoes',(.016,.012,.009),.3), 'gold':mat('Mat_Hero_Gold',(.48,.30,.105),.32,.82), 'clay':mat('AnatomyClay',(.24,.28,.31),.85)}
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def active(o):
 bpy.ops.object.select_all(action='DESELECT');o.hide_set(False);o.select_set(True);bpy.context.view_layer.objects.active=o
def apply(o):helper('apply_all_modifiers',o)
def finish(o,name,key,tag='torso',sub=0,thick=0,preserve_weights=False):
 o.name=name;active(o)
 if sub:
  m=o.modifiers.new('Garment quad subdivision','SUBSURF');m.levels=sub;apply(o)
 if thick:
  m=o.modifiers.new('Woven cloth thickness','SOLIDIFY');m.thickness=thick;m.offset=-1;apply(o)
 helper('fix_outward_normals',o);helper('set_smooth',o);o.data.materials.clear();o.data.materials.append(M[key])
 if not preserve_weights:
  helper('stamp_weight_tag_attr',o,tag);helper('assign_weights_from_tag_attr',o,rig)
 else:
  for v in o.data.vertices:
   vals=sorted([(g.group,g.weight) for g in v.groups if g.weight>1e-6],key=lambda t:-t[1])[:4]
   assert vals,('Unweighted anatomical cloth vertex',name,v.index)
   total=sum(w for _,w in vals)
   for g in o.vertex_groups:g.remove([v.index])
   for idx,w in vals:o.vertex_groups[idx].add([v.index],w/total,'REPLACE')
 o.parent=rig;m=o.modifiers.new('CommonSkeleton','ARMATURE');m.object=rig;parts.append(o);return o
def copy_mesh(src,name):
 ob=src.copy();ob.data=src.data.copy();ob.name=name;bpy.context.collection.objects.link(ob);ob.hide_set(False);ob.hide_render=False;ob.modifiers.clear();return ob
def write_bm(o,edit):
 bm=bmesh.new();bm.from_mesh(o.data);edit(bm);bm.to_mesh(o.data);bm.free();o.data.update()
def clean(bm):bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
def mesh(name,verts,faces):
 me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);return o
def panel(name,xzs,key,offset=.003,tag='torso'):
 verts=[(x,front(x,z)-offset,z) for x,z in xzs]
 o=mesh(name,verts,[tuple(range(len(verts)))])
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=5,use_grid_fill=True)
 for v in bm.verts:v.co.y=front(v.co.x,v.co.z)-offset
 bm.to_mesh(o.data);bm.free();return finish(o,name,key,tag,thick=.002)
def path(name,coords,key,radius=.0005,tag='torso'):
 cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.bevel_depth=radius;cu.bevel_resolution=2;cu.use_fill_caps=True
 sp=cu.splines.new('POLY');sp.points.add(len(coords)-1)
 for p,co in zip(sp.points,coords):p.co=(*co,1)
 o=bpy.data.objects.new(name,cu);bpy.context.collection.objects.link(o);active(o);bpy.ops.object.convert(target='MESH');return finish(bpy.context.object,name,key,tag)

# Real body topology, retained separately as a hidden anatomical fitting reference.
body.name='REF_AnatomicalBody';body.data.materials.clear();body.data.materials.append(M['clay'])
body.vertex_groups.clear()
bm=bmesh.new();bm.from_mesh(body.data);deform=bm.verts.layers.deform.active
if deform:
 for v in bm.verts:v[deform].clear()
bm.to_mesh(body.data);bm.free()
active(body);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
assert all(sum(g.weight for g in v.groups)>0 for v in body.data.vertices),'Anatomy heat weights failed'

# New shell starts from anatomical quad torso/arms, not from former coat topology.
jacket=copy_mesh(body,'Jacket_NewAnatomicalBlock')
def crop_garment(bm):
 bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,.895),plane_no=(0,0,1),dist=.000001,clear_inner=True)
 bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,1.475),plane_no=(0,0,1),dist=.000001,clear_outer=True)
 for side,sg in [('L',1),('R',-1)]:
  wr=Vector(d['joints']['wrist.'+side][0]);el=Vector(d['joints']['lowerarm01.'+side][0]);axis=(wr-el).normalized();plane=wr-axis*.025
  region=[f for f in bm.faces if all(sg*v.co.x>.24 for v in f.verts)]
  geom=list({v for f in region for v in f.verts})+list({e for f in region for e in f.edges})+region
  bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=axis,dist=.000001)
  gone=[f for f in bm.faces if all(sg*v.co.x>.24 for v in f.verts) and (f.calc_center_median()-plane).dot(axis)>0]
  bmesh.ops.delete(bm,geom=gone,context='FACES')
 clean(bm)
write_bm(jacket,crop_garment)
active(jacket)
sm=jacket.modifiers.new('Release anatomy into fabric ease','SMOOTH');sm.factor=.65;sm.iterations=5;apply(jacket)
profile=[(.895,.183,.124,.130),(.94,.180,.126,.128),(1.04,.158,.116,.111),(1.14,.167,.122,.113),(1.24,.185,.134,.116),(1.31,.185,.124,.113),(1.39,.163,.090,.100),(1.43,.110,.075,.075),(1.46,.065,.060,.060),(1.485,.058,.055,.055)]
def prof(z,n):return float(np.interp(z,[r[0] for r in profile],[r[n] for r in profile]))
def sleeve_factor(p):return smooth(.17,.235,abs(p.x))
for v in jacket.data.vertices:
 p=v.co.copy();normal=v.normal.copy();f=sleeve_factor(p)
 # Anatomical sleeve silhouette: soft tailoring ease rather than inflated tubes.
 arm=p+normal*.010
 a=math.atan2(p.y-.047,p.x);rx=prof(p.z,1);ry=prof(p.z,3 if math.sin(a)>0 else 2)
 torso=Vector((rx*math.cos(a),.047+ry*math.sin(a),p.z))
 bodyblend=1-smooth(1.29,1.395,p.z)
 torso=p.lerp(torso,bodyblend)+normal*(.009*(1-bodyblend))
 v.co=torso.lerp(arm,f)
active(jacket);m=jacket.modifiers.new('Pattern subdivision','SUBSURF');m.levels=1;apply(jacket)
# New front: single-breasted two-button line, open quarters, no long coat hem.
def open_front(bm):
 for n,pc in [((1,0,-.28),(0,0,1.11)),((-1,0,-.28),(0,0,1.11)),((1,0,.22),(0,0,1.025)),((-1,0,.22),(0,0,1.025))]:
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=pc,plane_no=n,dist=.000001)
 gone=[]
 for f in bm.faces:
  p=f.calc_center_median()
  if p.y<-.01 and ((p.z>1.11 and abs(p.x)<.28*(p.z-1.11)-.000001) or (p.z<1.025 and abs(p.x)<.22*(1.025-p.z)-.000001)):gone.append(f)
 bmesh.ops.delete(bm,geom=gone,context='FACES');clean(bm)
write_bm(jacket,open_front)
jacket=finish(jacket,'MODULE_JacketBody','coat',thick=.0025,preserve_weights=True)

# Fitted garment front queries ignore the opening itself and use the analytic block.
def front(x,z):
 rx=prof(z,1);rf=prof(z,2)
 return .047-rf*math.sqrt(max(.08,1-(x/rx)**2))
# Shirt and tie are fitted to the canonical neck, independently of jacket geometry.
collar=runpy.run_path(str(S/'collar.py'))
collar_result=collar['build'](R,front,finish,mesh,lambda *a,**kw:helper('create_loft_mesh',*a,**kw))
# Separate tailored collar roll bridges jacket neck edge to shirt stand.
rows=[]
for t in np.linspace(0,1,7):
 rx=.084*(1-t)+.063*t;ry=.073*(1-t)+.059*t;z=1.451+.031*t
 rows.append([Vector((rx*math.cos(a),.024+ry*math.sin(a),z)) for a in np.linspace(-.9,math.pi+.9,64)])
finish(helper('create_loft_mesh','JacketCollarRoll',rows),'MODULE_JacketCollar','coat',thick=.002)
for sg,side in [(1,'L'),(-1,'R')]:
 # Notched lapel with a real break line; less wide than previous double-breasted coat.
 panel('MODULE_Lapel_'+side,[(sg*x,z) for x,z in [(.057,1.464),(.092,1.440),(.084,1.415),(.111,1.421),(.132,1.390),(.040,1.180),(.007,1.14),(.044,1.350)]],'lapel',.005)
 panel('MODULE_PocketFlap_'+side,[(sg*x,z) for x,z in [(.075,1.035),(.149,1.035),(.149,1.016),(.075,1.016)]],'coat',.003)
 # Visible shoulder seam follows a plausible tailored seam over the clavicle.
 # Shoulder seams will be placed against the final surface, never floating cords.
 wr=Vector(d['joints']['wrist.'+side][0]);el=Vector(d['joints']['lowerarm01.'+side][0]);axis=(wr-el).normalized();u=Vector((0,1,0));u=(u-axis*u.dot(axis)).normalized();v=axis.cross(u).normalized()
 rings=[]
 for along,r in [(-.030,.029),(-.029,.031),(-.006,.031),(-.005,.028),(-.030,.028)]:
  rings.append([wr+axis*along+(u*math.cos(a)+v*math.sin(a))*r for a in np.linspace(0,math.tau,48,endpoint=False)])
 finish(helper('create_loft_mesh','ShirtCuff',rings,True),'MODULE_Cuff_'+side,'shirt','sleeve_'+side)
for z in [1.112,1.044]:
 x=.012;bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,radius=1,location=(x,front(x,z)-.003,z));o=bpy.context.object;o.scale=(.006,.002,.006);active(o);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);finish(o,'MODULE_JacketButton','gold')

# Hands remain anatomical continuous surfaces with five digits, separate L/R modules.
for side,sg in [('L',1),('R',-1)]:
 o=copy_mesh(bpy.data.objects[d['hands']],'Hand_'+side)
 def cut_hand(bm):
  bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.x*sg<0],context='VERTS')
 write_bm(o,cut_hand)
 finish(o,'MODULE_Hand_'+side,'skin','hand_'+side)

# New continuous trousers follow the same anatomical pelvis, no floating pelvis box.
pants=copy_mesh(body,'TrousersAnatomicalBlock')
def crop_pants(bm):
 for z,outer in [(1.025,True),(.13,False)]:
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,z),plane_no=(0,0,1),dist=.000001,clear_outer=outer,clear_inner=not outer)
 # Forearm/finger islands are outside the trouser silhouette.
 bmesh.ops.delete(bm,geom=[v for v in bm.verts if abs(v.co.x)>.23],context='VERTS');clean(bm)
write_bm(pants,crop_pants)
for v in pants.data.vertices:
 v.co+=v.normal*.009
 if v.co.z>.89:
  x,y,z=v.co;angle=math.atan2(y-.047,x);rx=prof(z,1)*.86;ry=prof(z,3 if math.sin(angle)>0 else 2)*.86
  ell=Vector((rx*math.cos(angle),.047+ry*math.sin(angle),z))
  v.co=v.co.lerp(ell,smooth(.89,.94,z))
finish(pants,'MODULE_Trousers','trousers',sub=1,thick=.002,preserve_weights=True)
for name in d['lower']['shoes']:
 if name=='LeatherBelt':continue
 o=bpy.data.objects[name];side='L' if '_L' in name else 'R';finish(o,'MODULE_'+name,'shoe','torso' if name=='LeatherBelt' else 'shoe_'+side)

# Keep canonical identity as separately replaceable head/eye/hair modules only.
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(R/'Hero90s_Unity.glb'));imported=set(bpy.data.objects)-before
old=max((o for o in imported if o.type=='MESH'),key=lambda o:len(o.data.vertices))
for idx,m in enumerate(old.data.materials):
 base=m.name.split('.')[0]
 if base not in ['Mat_Hero_Skin','Mat_Hero_Skin_Neck','Mat_Hero_Hair','Mat_Hero_Sclera','Mat_Hero_Iris','Mat_Hero_Pupil','Mat_Hero_Catchlight','Mat_Hero_Brows']:continue
 o=copy_mesh(old,'MODULE_'+base)
 def isolate(bm):
  bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index!=idx],context='FACES');clean(bm)
 write_bm(o,isolate)
 o.parent=None;o.matrix_world.identity()
 for f in o.data.polygons:f.material_index=0
 o.data.materials.clear();o.data.materials.append(m)
 helper('stamp_weight_tag_attr',o,'head_skin' if 'Skin' in base else 'head_rigid');helper('assign_weights_from_tag_attr',o,rig)
 o.parent=rig;mod=o.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig;parts.append(o)
for ob in imported:bpy.data.objects.remove(ob,do_unlink=True)
# Delivery modules stay independent. Small pattern details remain in each garment,
# with one common skeleton and unchanged vertex weights across the join.
module_groups={}
for o in parts:
 n=o.name
 if n.startswith('MODULE_Mat_Hero_'):
  group='Hair' if n=='MODULE_Mat_Hero_Hair' else 'Head'
 elif 'Hand_L' in n:group='Hand_L'
 elif 'Hand_R' in n:group='Hand_R'
 elif 'Oxford' in n:group='Shoe_L' if '_L' in n else 'Shoe_R'
 elif 'Trousers' in n:group='Trousers'
 elif 'Tie' in n:group='Tie'
 elif any(s in n for s in ['Shirt','CollarStand','Cuff_']):group='Shirt'
 else:group='Jacket'
 module_groups.setdefault(group,[]).append(o)
parts=[]
for group,objects in module_groups.items():
 o=helper('join_objects',objects,'MODULE_'+group)
 # Sharing the neck boundary removes an artificial hard normal seam between
 # anatomical neck and canonical head while preserving independent materials.
 if group=='Head':
  bm=bmesh.new();bm.from_mesh(o.data)
  bmesh.ops.remove_doubles(bm,verts=[v for v in bm.verts if v.co.z<1.50],dist=.00001)
  bm.to_mesh(o.data);bm.free();helper('set_smooth',o)
 o.parent=rig
 if not any(m.type=='ARMATURE' for m in o.modifiers):
  mod=o.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig
 parts.append(o)
# Remove discarded objects; anatomical reference remains in editable .blend only.
keep=set(parts+[body,rig]+[bpy.data.objects[n] for n in d['sockets']])
for ob in list(bpy.data.objects):
 if ob not in keep:bpy.data.objects.remove(ob,do_unlink=True)
body.hide_render=True;body.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(S/'Hero_Modular.blend'))
bpy.ops.object.select_all(action='DESELECT')
for o in parts+[rig]+[bpy.data.objects[n] for n in d['sockets']]:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(S/'Hero_Modular.glb'),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_def_bones=False,export_all_influences=False)
(S/'modules.json').write_text(json.dumps({'modules':[{'name':o.name,'tris':sum(len(f.vertices)-2 for f in o.data.polygons)} for o in parts],'sourceAnatomy':str(R/'anatomy.blend'),'rejectedJacketGeometryReused':False},indent=2))
print('MODULAR_BUILD_READY',len(parts),'modules')
