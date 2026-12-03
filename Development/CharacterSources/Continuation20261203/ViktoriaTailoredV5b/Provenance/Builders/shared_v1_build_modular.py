"""Independent tailored female modules on a common anatomical rig. CPU geometry only."""
from pathlib import Path
import bpy,bmesh,json,math,hashlib
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;d=json.loads((O/'anatomy.json').read_text());J={k:(Vector(v[0]),Vector(v[1]),Matrix(v[2])) for k,v in d['joints'].items()}
bpy.ops.wm.open_mainfile(filepath=str(O/'anatomy.blend'));body=bpy.data.objects[d['body']]
def active(o):
 bpy.ops.object.select_all(action='DESELECT');o.hide_set(False);o.select_set(True);bpy.context.view_layer.objects.active=o
def apply(o,m):active(o);bpy.ops.object.modifier_apply(modifier=m.name)
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def clean(bm):
 loose=[v for v in bm.verts if not v.link_faces]
 if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
def bisect(bm,p,n,inner=False,outer=False,geom=None):bmesh.ops.bisect_plane(bm,geom=geom or list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=p,plane_no=n,dist=.000001,clear_inner=inner,clear_outer=outer)
# Canonical names, source-anatomical segment endpoints, real finger chains.
arm=bpy.data.armatures.new('ViktoriaSkeleton');rig=bpy.data.objects.new('Armature',arm);bpy.context.scene.collection.objects.link(rig);active(rig);bpy.ops.object.mode_set(mode='EDIT')
def bone(name,h,t,parent=None,rot=None):
 b=arm.edit_bones.new(name);b.head=h;b.tail=t
 if (b.tail-b.head).length<.003:b.tail=b.head+Vector((0,0,.01))
 if parent:b.parent=arm.edit_bones[parent]
 if rot is not None:b.align_roll(rot@Vector((0,0,1)))
 return b
bone('Hips',J['spine05'][0],J['spine03'][0]);bone('Spine',J['spine03'][0],J['spine02'][0],'Hips');bone('Chest',J['spine02'][0],Vector((0,.045,1.475)),'Spine');bone('Neck',Vector((0,.045,1.475)),Vector((0,.025,1.545)),'Chest');bone('Head',Vector((0,.025,1.545)),Vector((0,.025,1.755)),'Neck')
mapgroup={'root':'Hips','pelvis.L':'Hips','pelvis.R':'Hips','spine05':'Hips','spine04':'Spine','spine03':'Spine','spine02':'Chest','spine01':'Chest','neck01':'Neck','neck02':'Neck','neck03':'Neck','head':'Head'}
for side,short in [('Left','L'),('Right','R')]:
 bone(side+'Shoulder',J['clavicle.'+short][0],J['upperarm01.'+short][0],'Chest',J['clavicle.'+short][2])
 for name,a,b,parent in [('UpperArm','upperarm01','lowerarm01','Shoulder'),('LowerArm','lowerarm01','wrist','UpperArm'),('Hand','wrist','finger3-1','LowerArm'),('UpperLeg','upperleg01','lowerleg01',None),('LowerLeg','lowerleg01','foot','UpperLeg'),('Foot','foot','toe1-1','LowerLeg')]:
  bone(side+name,J[a+'.'+short][0],J[b+'.'+short][0],side+parent if parent else 'Hips',J[a+'.'+short][2])
 for n in J:
  if not n.endswith('.'+short):continue
  if n.startswith(('clavicle','shoulder')):mapgroup[n]=side+'Shoulder'
  if n.startswith('upperarm'):mapgroup[n]=side+'UpperArm'
  if n.startswith('lowerarm'):mapgroup[n]=side+'LowerArm'
  if n.startswith(('wrist','metacarpal')):mapgroup[n]=side+'Hand'
  if n.startswith('upperleg'):mapgroup[n]=side+'UpperLeg'
  if n.startswith('lowerleg'):mapgroup[n]=side+'LowerLeg'
  if n.startswith(('foot','toe')):mapgroup[n]=side+'Foot'
 for f,digit in enumerate(['Thumb','Index','Middle','Ring','Little'],1):
  parent=side+'Hand'
  for s,segment in enumerate(['Proximal','Intermediate','Distal'],1):
   raw=f'finger{f}-{s}.{short}';name=side+digit+segment;bone(name,J[raw][0],J[raw][1],parent,J[raw][2]);parent=name;mapgroup[raw]=name
bpy.ops.object.mode_set(mode='OBJECT')
rawgroups=[g.name for g in body.vertex_groups];rawweights=[]
for v in body.data.vertices:
 w={}
 for g in v.groups:
  dest=mapgroup.get(rawgroups[g.group]);src=rawgroups[g.group]
  if dest and (not (dest.startswith('Left') and v.co.x<-.01) and not (dest.startswith('Right') and v.co.x>.01)):w[dest]=w.get(dest,0)+g.weight
 if not w:w={'Head' if v.co.z>1.50 else 'Chest' if v.co.z>1.15 else 'Hips':1.}
 vals=sorted(w.items(),key=lambda x:-x[1])[:4];total=sum(w for n,w in vals);rawweights.append({n:w/total for n,w in vals})
body.vertex_groups.clear()
for b in rig.data.bones:body.vertex_groups.new(name=b.name)
for v,w in zip(body.data.vertices,rawweights):
 for n,ww in w.items():body.vertex_groups[n].add([v.index],ww,'REPLACE')
# Reference BVH supplies continuous deformation weights to independent cloth/details.
body.data.calc_loop_triangles();P=[v.co.copy() for v in body.data.vertices];T=[tuple(t.vertices) for t in body.data.loop_triangles];tree=BVHTree.FromPolygons(P,T,all_triangles=True)
def transfer(o):
 o.vertex_groups.clear()
 for b in rig.data.bones:o.vertex_groups.new(name=b.name)
 for v in o.data.vertices:
  p,n,ti,dist=tree.find_nearest(v.co);ids=T[ti];a,b,c=[P[i] for i in ids];u=b-a;vv=c-a;w=p-a;den=u.dot(u)*vv.dot(vv)-u.dot(vv)**2
  if abs(den)<1e-16:factors=[1,0,0]
  else:
   bb=(vv.dot(vv)*w.dot(u)-u.dot(vv)*w.dot(vv))/den;cc=(u.dot(u)*w.dot(vv)-u.dot(vv)*w.dot(u))/den;factors=[max(0,1-bb-cc),max(0,bb),max(0,cc)];total=sum(factors);factors=[f/total for f in factors]
  weights={}
  for i,factor in zip(ids,factors):
   for name,ww in rawweights[i].items():weights[name]=weights.get(name,0)+ww*factor
  vals=sorted([(name,ww) for name,ww in weights.items() if ww>1e-6],key=lambda x:-x[1])[:4];total=sum(ww for name,ww in vals)
  for name,ww in vals:o.vertex_groups[name].add([v.index],ww/total,'REPLACE')
def mat(name,c,rough=.7,metal=0):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal;return m
M={'navy':mat('Viktoria_Navy_Wool',(.020,.036,.060),.78),'lapel':mat('Viktoria_Navy_Lapel',(.016,.029,.048),.72),'shirt':mat('Viktoria_Warm_Ivory_Cotton',(.59,.57,.51),.83),'skin':mat('Viktoria_Hand_Skin',(.57,.40,.31),.57),'shoe':mat('Viktoria_Black_Leather',(.016,.018,.022),.38),'sole':mat('Viktoria_Rubber_Sole',(.010,.012,.014),.85),'button':mat('Viktoria_Horn_Buttons',(.035,.040,.048),.4)}
modules=[]
def finish(o,name,key,sub=0,thick=0,weights=True):
 o.name=name
 if sub:m=o.modifiers.new('Tailoring subdivision','SUBSURF');m.levels=sub;apply(o,m)
 if thick:m=o.modifiers.new('Woven cloth thickness','SOLIDIFY');m.thickness=thick;m.offset=-1;apply(o,m)
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));clean(bm);bm.to_mesh(o.data);bm.free()
 for f in o.data.polygons:f.use_smooth=True
 o.data.materials.clear();o.data.materials.append(M[key])
 if weights:transfer(o)
 o.parent=rig;m=o.modifiers.new('Common anatomical skeleton','ARMATURE');m.object=rig;modules.append(o);return o
def mesh(name,verts,faces):
 me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(o);return o
def loft(name,rows,closed=True,caps=False):
 n=len(rows[0]);vs=[tuple(v) for row in rows for v in row];fs=[]
 for r in range(len(rows)-1):
  for c in range(n if closed else n-1):a=r*n+c;b=r*n+(c+1)%n;fs.append((a,b,b+n,a+n))
 if caps:fs.extend([tuple(reversed(range(n))),tuple((len(rows)-1)*n+i for i in range(n))])
 return mesh(name,vs,fs)
def copybody(name):
 o=body.copy();o.data=body.data.copy();o.modifiers.clear();o.name=name;bpy.context.scene.collection.objects.link(o);return o
def edit(o,fn):
 bm=bmesh.new();bm.from_mesh(o.data);fn(bm);clean(bm);bm.to_mesh(o.data);bm.free();o.data.update()
def cropz(bm,low,high):bisect(bm,(0,0,low),(0,0,1),inner=True);bisect(bm,(0,0,high),(0,0,1),outer=True)
def armcut(bm,short,keep_arm=False,overlap=0):
 sg=1 if short=='L' else -1;sh=J['upperarm01.'+short][0];el=J['lowerarm01.'+short][0];axis=(el-sh).normalized();plane=sh+axis*(.01-overlap)
 reg=[f for f in bm.faces if all(sg*v.co.x>.12 for v in f.verts)];geom=list({v for f in reg for v in f.verts})+list({e for f in reg for e in f.edges})+reg
 bisect(bm,plane,axis,geom=geom)
 gone=[]
 for f in bm.faces:
  p=f.calc_center_median();onarm=sg*p.x>.12 and (p-plane).dot(axis)>0
  if (not onarm if keep_arm else onarm):gone.append(f)
 bmesh.ops.delete(bm,geom=gone,context='FACES')
def ease(o,amount):
 m=o.modifiers.new('Relax anatomical detail into cloth','SMOOTH');m.factor=.65;m.iterations=5;apply(o,m)
 for v in o.data.vertices:v.co+=v.normal*amount
# Full shirt torso provides actual coverage under jacket; no disconnected narrow bib.
shirt=copybody('ShirtBody')
def cutshirt(bm):cropz(bm,.95,1.485);armcut(bm,'L');armcut(bm,'R')
edit(shirt,cutshirt);ease(shirt,.006);finish(shirt,'Shirt_Body','shirt',sub=1,thick=.0012)
jacket=copybody('JacketShell')
def cutjacket(bm):
 cropz(bm,.92,1.485);armcut(bm,'L');armcut(bm,'R')
edit(jacket,cutjacket);ease(jacket,.016)
for v in jacket.data.vertices:
 if v.co.z<1.17:v.co.x*=1+.04*(1-smooth(1.04,1.17,v.co.z))
m=jacket.modifiers.new('Tailored shell subdivision','SUBSURF');m.levels=1;apply(jacket,m)
def frontopening(bm):
 for sg in [-1,1]:bisect(bm,(0,0,1.105),(sg,0,-.27))
 gone=[f for f in bm.faces if f.calc_center_median().y<.025 and f.calc_center_median().z>1.105 and abs(f.calc_center_median().x)<.27*(f.calc_center_median().z-1.105)-.00001]
 bmesh.ops.delete(bm,geom=gone,context='FACES')
edit(jacket,frontopening);finish(jacket,'Jacket_Body','navy',thick=.0025)
for short in ['L','R']:
 sleeve=copybody('Sleeve')
 def cutsleeve(bm):
  armcut(bm,short,True,overlap=.012);wr=J['wrist.'+short][0];el=J['lowerarm01.'+short][0];axis=(wr-el).normalized();bisect(bm,wr-axis*.025,axis,outer=True)
 edit(sleeve,cutsleeve);ease(sleeve,.011);finish(sleeve,'Jacket_Sleeve_'+short,'navy',sub=1,thick=.002)
 hand=copybody('Hand')
 def cuthand(bm):
  sg=1 if short=='L' else -1;bmesh.ops.delete(bm,geom=[v for v in bm.verts if sg*v.co.x<.20],context='VERTS');wr=J['wrist.'+short][0];el=J['lowerarm01.'+short][0];axis=(wr-el).normalized();bisect(bm,wr-axis*.004,axis,inner=True)
 edit(hand,cuthand);finish(hand,'Hand_'+short,'skin',sub=1)
 wr=J['wrist.'+short][0];axis=(wr-J['lowerarm01.'+short][0]).normalized();u=Vector((0,1,0));u=(u-axis*u.dot(axis)).normalized();v=axis.cross(u);rows=[]
 for along,r in [(-.030,.029),(-.029,.031),(-.004,.031),(-.003,.028)]:rows.append([wr+axis*along+(u*math.cos(a)+v*math.sin(a))*r for a in [i*math.tau/48 for i in range(48)]])
 finish(loft('Cuff',rows),'Shirt_Cuff_'+short,'shirt',thick=.001)
# Current garment surface supports independent lapels and pockets.
def front(x,z,offset=.003):
 hit=tree.ray_cast(Vector((x,-.5,z)),Vector((0,1,0)))[0]
 return (hit.y if hit is not None else -.055)-.018-offset
def panel(name,outline,key,offset=.003):
 o=mesh(name,[(x,front(x,z,offset),z) for x,z in outline],[tuple(range(len(outline)))]);bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=5,use_grid_fill=True)
 for v in bm.verts:v.co.y=front(v.co.x,v.co.z,offset)
 bm.to_mesh(o.data);bm.free();return finish(o,name,key,thick=.0018)
for sg,short in [(1,'L'),(-1,'R')]:
 panel('Jacket_Lapel_'+short,[(sg*x,z) for x,z in [(.048,1.481),(.082,1.453),(.077,1.434),(.105,1.441),(.123,1.412),(.044,1.222),(.014,1.151),(.045,1.375)]],'lapel',.005)
 panel('Jacket_PocketFlap_'+short,[(sg*x,z) for x,z in [(.061,1.043),(.137,1.043),(.137,1.024),(.061,1.024)]],'navy',.004)
# Clean collar follows the approved head's actual neck surface.
with bpy.data.libraries.load(str(O.parent/'viktoria_modular_cpu_v4_20261203/portrait_candidate.blend'),link=False) as (src,dst):dst.objects=list(src.objects)
headparts=[]
for o in dst.objects:
 if o is not None and o.type=='MESH':bpy.context.scene.collection.objects.link(o);headparts.append(o)
head=next(o for o in headparts if o.name.startswith('viktoria_HeadSkin'))
for o in headparts:
 active(o);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 for v in o.data.vertices:v.co=v.co*.35+Vector((0,.04,1.60))
# Head neck boundary extends below the collar; only anatomical neck, never old generated skin.
edit(head,lambda bm:bisect(bm,(0,0,1.455),(0,0,1),inner=True))
headtree=BVHTree.FromPolygons([v.co.copy() for v in head.data.vertices],[tuple(p.vertices) for p in head.data.polygons])
def neck(a,z,clear=.0025):
 direction=Vector((math.cos(a),math.sin(a),0));hit=headtree.ray_cast(Vector((0,.035,z)),direction,.30)[0]
 if hit is None:raise RuntimeError(('No neck surface',a,z))
 return hit+direction*clear
angles=[i*math.tau/96 for i in range(96)];rows=[]
for z in [1.476,1.478,1.499,1.501]:rows.append([neck(a,z) for a in angles])
finish(loft('Stand',rows),'Shirt_CollarStand','shirt',thick=.0012)
for sg,short in [(1,'L'),(-1,'R')]:
 # Stand-attached turned collar leaf, separate from lapel and blouse torso.
 aa=[(-math.pi/2+.11)+i*(math.pi/2-.05)/24 for i in range(25)]
 if sg<0:aa=[-math.pi-a for a in aa]
 rows=[]
 for step in range(7):
  t=step/6;row=[]
  for i,a in enumerate(aa):
   p=neck(a,1.500,.003);q=p+Vector((math.cos(a)*.010,math.sin(a)*.015,-.029-.026*math.exp(-i/5)));row.append(p.lerp(q,t))
  rows.append(row)
 finish(loft('CollarLeaf',rows,False),'Shirt_CollarLeaf_'+short,'shirt',thick=.0012)
# Small real buttons, independent objects with no painted shadows or smeared texture.
for index,z in enumerate([1.123,1.066]):
 x=.009;y=front(x,z,.005);bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,location=(x,y,z));o=bpy.context.object;o.scale=(.006,.002,.006);active(o);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);finish(o,'Jacket_Button_'+str(index+1),'button')
# Anatomical trousers retain one joined crotch; garments and hands never merged.
pants=copybody('Trousers')
def cutpants(bm):
 cropz(bm,.095,1.035);bmesh.ops.delete(bm,geom=[v for v in bm.verts if abs(v.co.x)>.235],context='VERTS')
edit(pants,cutpants);ease(pants,.012);finish(pants,'Trousers','navy',sub=1,thick=.0018)
# Individually editable shoe uppers and soles. Source foot geometry determines fit.
for short in ['L','R']:
 sg=1 if short=='L' else -1;ft=J['foot.'+short][0];cx=ft.x;cy=ft.y
 stations=[(.060,.028,.065),(.035,.040,.097),(0,.043,.100),(-.040,.045,.080),(-.085,.047,.060),(-.13,.043,.043),(-.17,.029,.032),(-.185,.009,.025)]
 rows=[];soles=[]
 for y,w,top in stations:
  rows.append([Vector((cx+math.cos(a)*w,cy+y,.018+(math.sin(a)+1)*.5*(top-.018))) for a in [i*math.tau/32 for i in range(32)]])
  soles.append([Vector((cx+math.cos(a)*(w+.003),cy+y,.004+(math.sin(a)+1)*.5*.015)) for a in [i*math.tau/24 for i in range(24)]])
 finish(loft('ShoeUpper',rows,True,True),'Shoe_Upper_'+short,'shoe',sub=1)
 finish(loft('ShoeSole',soles,True,True),'Shoe_Sole_'+short,'sole')
for o in headparts:
 o.vertex_groups.clear();ng=o.vertex_groups.new(name='Neck');hg=o.vertex_groups.new(name='Head')
 for v in o.data.vertices:
  t=smooth(1.49,1.55,v.co.z) if o==head else 1
  if t<1:ng.add([v.index],1-t,'REPLACE')
  if t>0:hg.add([v.index],t,'REPLACE')
 o.parent=rig;m=o.modifiers.new('Common anatomical skeleton','ARMATURE');m.object=rig;modules.append(o)
body.hide_render=True;body.hide_set(True);body.name='REFERENCE_Anatomy'
# Explicit modest idle on common rig, no imported fused character action.
scene=bpy.context.scene;scene.frame_start=1;scene.frame_end=61
for name in ['Chest','Head']:
 b=rig.pose.bones[name];b.rotation_mode='XYZ'
 for f,a in [(1,0),(31,.008 if name=='Chest' else -.006),(61,0)]:b.rotation_euler=(a,0,0);b.keyframe_insert(data_path='rotation_euler',frame=f,group=name)
rig.animation_data.action.name='Idle';scene.frame_set(1)
(O/'modules').mkdir(exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Viktoria_Tailored_Modular.blend'))
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in modules:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(O/'Viktoria_Tailored_Modular.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_force_sampling=True)
manifest={'status':'CPU_CANDIDATE_ROOT_VISUAL_REQUIRED','sourceBody':'MPFB female anatomical quad topology, newly generated','reusedFusedBody':False,'commonRigBones':len(rig.data.bones),'modules':[{'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'materials':[m.name for m in o.data.materials],'skin':'Armature'} for o in modules],'editableBlend':'Viktoria_Tailored_Modular.blend','renders':0}
(O/'module_manifest.json').write_text(json.dumps(manifest,indent=2));print('TAILORED_MODULES',len(modules),sum(x['triangles'] for x in manifest['modules']))
