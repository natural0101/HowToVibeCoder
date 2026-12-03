from pathlib import Path
import bpy,bmesh,runpy,json,math,numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent
g=runpy.run_path(str(S/'source.py'));globals().update({k:v for k,v in g.items() if not k.startswith('__')})
bpy.ops.wm.open_mainfile(filepath=str(S/'anatomy.blend'))
d=json.loads((S/'base.json').read_text());joints={k:(Vector(v[0]),Vector(v[1]),Matrix(v[2])) for k,v in d['joints'].items()}
info=d['headinfo'];body=bpy.data.objects[d['body']];head=bpy.data.objects[d['head']];hands=bpy.data.objects[d['hands']];rig=bpy.data.objects[d['rig']]
hm=hands.modifiers.new('Anatomical hand production topology','DECIMATE');hm.ratio=min(1,16000/max(1,sum(len(p.vertices)-2 for p in hands.data.polygons)));apply_all_modifiers(hands)
for v in head.data.vertices:
 p=v.co
 if p.z<1.49 and not (p.z>1.465 and p.y<-.062):
  a=math.atan2(p.y-info['neck_cy'],p.x);t=min(1,max(0,(1.49-p.z)/.035))
  p.x=p.x*(1-t)+math.cos(a)*.050*t;p.y=p.y*(1-t)+(info['neck_cy']+math.sin(a)*.047)*t
for key in ['sclera','iris','pupil','catchlight']:
 for v in bpy.data.objects[d['eyes'][key]].data.vertices:v.co.y+=.007
for n in d['eyes']['lashes']:
 for v in bpy.data.objects[n].data.vertices:v.co.y+=.004
parts={k:[] for k in ['Mat_Hero_Skin','Mat_Hero_Hair','Mat_Hero_Sclera','Mat_Hero_Iris','Mat_Hero_Pupil','Mat_Hero_Catchlight','Mat_Hero_Blazer','Mat_Hero_Lapel','Mat_Hero_Shirt','Mat_Hero_Tie','Mat_Hero_Gold','Mat_Hero_Trousers','Mat_Hero_Shoes']}
def add(o,mat,tag):
 parts[mat].append(o);stamp_weight_tag_attr(o,tag);return o
add(head,'Mat_Hero_Skin','head_skin');add(hands,'Mat_Hero_Skin','hands_auto')
for n in d['hair']+d['eyes']['brows']:add(bpy.data.objects[n],'Mat_Hero_Hair','head_rigid')
for key,mat in [('sclera','Sclera'),('iris','Iris'),('pupil','Pupil'),('catchlight','Catchlight')]:add(bpy.data.objects[d['eyes'][key]],'Mat_Hero_'+mat,'head_rigid')
for n in d['eyes']['lashes']:add(bpy.data.objects[n],'Mat_Hero_Pupil','head_rigid')
for typ,mat in [('trousers','Trousers'),('shoes','Shoes'),('gold','Gold')]:
 for n in d['lower'][typ]:
  if n in ['TrousersPelvis','LeatherBelt','BeltBuckle']:
   bpy.data.objects.remove(bpy.data.objects[n],do_unlink=True);continue
  o=bpy.data.objects[n];tag='trousers' if typ!='shoes' or 'Belt' in n else ('shoe_L' if '_L' in n else 'shoe_R');add(o,'Mat_Hero_'+mat,tag)
  if n.startswith('TrouserLeg'):
   add_subsurf_and_apply(o,1)
   for v in o.data.vertices:
    p=v.co
    if .13<p.z<.27:
     fold=.0022*math.sin((p.z-.14)*110)*math.exp(-((p.z-.20)/.055)**2);p.y+=fold
for typ,mat in [('gold','Gold'),('shoes','Shoes'),('shirt','Shirt')]:
 for n in d['accessories'][typ]:add(bpy.data.objects[n],'Mat_Hero_'+mat,'hand_rigid_R' if 'Signet' in n else 'hand_rigid_L')

def finish(o,thick=0,bev=0,sub=0):
 if thick:
  m=o.modifiers.new('Tailored fabric thickness','SOLIDIFY');m.thickness=thick;m.offset=0;apply_all_modifiers(o)
 if bev:add_bevel_and_apply(o,bev,3)
 if sub:add_subsurf_and_apply(o,sub)
 fix_outward_normals(o);return o
def panel(name,pts,mat,tag='torso',thick=.002,bevel=.0006):
 me=bpy.data.meshes.new(name);me.from_pydata(pts,[],[list(range(len(pts)))]);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o)
 if name.startswith('CollarLeaf'):
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
 if name.startswith(('NotchedLapel','TieBlade','PocketFlap','BreastPocket','PocketSquare')):
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=8,use_grid_fill=True)
  for v in bm.verts:
   v.co.y=front(v.co.x,v.co.z)+(.003 if name=='TieBlade' else -.004)
   if name=='TieBlade' and v.co.z>1.28:v.co.y=min(v.co.y,-.073)
  bm.to_mesh(me);bm.free()
 return add(finish(o,thick,bevel),mat,tag)
def curve(name,pts,mat,radius=.0007,tag='torso'):
 cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.resolution_u=16;cu.bevel_depth=radius;cu.bevel_resolution=2
 sp=cu.splines.new('POLY');sp.points.add(len(pts)-1)
 for p,co in zip(sp.points,pts):p.co=(*co,1)
 o=bpy.data.objects.new(name,cu);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.convert(target='MESH');o.select_set(False);return add(o,mat,tag)

# Connected cloth shell: smoothly sampled tailored torso and sleeves, fused only
# at the armholes. Details are independent fitted pattern pieces, never remeshed.
cy=.047
profile=[(.795,.195,.154,.13),(.81,.195,.154,.13),(.85,.19,.15,.13),(.94,.177,.131,.12),(1.04,.165,.117,.11),(1.12,.172,.12,.113),(1.22,.19,.122,.114),(1.31,.207,.123,.116),(1.35,.207,.115,.111),(1.375,.192,.1,.10),(1.401,.14,.08,.08),(1.421,.060,.055,.055)]
def interp(z,i):
 if z<=profile[0][0]:return profile[0][i]
 if z>=profile[-1][0]:return profile[-1][i]
 k=next(k for k in range(len(profile)-1) if profile[k][0]<=z<profile[k+1][0]);a,b=profile[k],profile[k+1];dt=b[0]-a[0];t=(z-a[0])/dt
 prev=profile[max(0,k-1)];nxt=profile[min(len(profile)-1,k+2)];m0=(b[i]-prev[i])/(b[0]-prev[0]);m1=(nxt[i]-a[i])/(nxt[0]-a[0])
 return (2*t**3-3*t*t+1)*a[i]+(t**3-2*t*t+t)*dt*m0+(-2*t**3+3*t*t)*b[i]+(t**3-t*t)*dt*m1
def front(x,z):
 rx=interp(z,1);ry=interp(z,2)
 return cy-ry*math.sqrt(max(.08,1-(x/rx)**2))
rings=[]
for z in np.linspace(.795,1.421,70):
 rx=interp(z,1);rf=interp(z,2);rb=interp(z,3);row=[]
 for i in range(80):
  a=math.tau*i/80;x=rx*math.cos(a);y=cy+(rb if math.sin(a)>0 else rf)*math.sin(a)
  if math.sin(a)<-.3 and z>1.14:
   gap=.068*min(1,(z-1.14)/.26)
   if abs(x)<gap:y+=.055*(1-(abs(x)/max(gap,.0001))**2)
  row.append(Vector((x,y,float(z))))
 rings.append(row)
shell=create_loft_mesh('TailoredCoatTorso',rings,True,True,True)
shells=[shell]
for side,sgn in [('L',1),('R',-1)]:
 sh=joints['upperarm01.'+side][0];el=joints['lowerarm01.'+side][0];wr=joints['wrist.'+side][0];axis=(wr-el).normalized()
 spine=[Vector((sgn*.155,sh.y,1.365)),sh+Vector((sgn*.012,0,-.015)),sh.lerp(el,.27),sh.lerp(el,.65),el,el.lerp(wr,.40),el.lerp(wr,.80),wr-axis*.025]
 radii=[(.052,.056),(.056,.059),(.055,.057),(.052,.053),(.047,.048),(.043,.044),(.037,.038),(.036,.037)]
 rr=sample_bone_path(spine,radii,segs=40,folds_fn=None)
 sleeve=create_loft_mesh('Sleeve_'+side,rr,True,True,True)
 for v in sleeve.data.vertices:v.co.z=min(v.co.z,1.405-.11*abs(v.co.x))
 add_subsurf_and_apply(sleeve,2);shells.append(sleeve)
 # Cuff opening and white shirt cuff, continuous ellipse perpendicular to wrist.
 u=Vector((0,1,0));u=(u-axis*u.dot(axis)).normalized();v=axis.cross(u).normalized()
 for name,start,end,rad,mat in [('ShirtCuff',-.027,-.006,.034,'Mat_Hero_Shirt')]:
  cuffrings=[]
  for t,r in [(start,rad),(start+.001,rad+.0007),(end-.001,rad+.0007),(end,rad),(end,rad-.003),(start,rad-.003),(start,rad)]:
   cuffrings.append([wr+axis*t+(u*math.cos(a)+v*math.sin(a))*r for a in np.linspace(0,math.tau,48,endpoint=False)])
  add(finish(create_loft_mesh(name+'_'+side,cuffrings,True)),mat,'sleeve_'+side)
 # Small sleeve buttons are real shallow discs, with bevels.
 for k in range(3):
  p=wr-axis*(.044+k*.013)+Vector((sgn*.034,0,0));bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,radius=1,location=p);o=bpy.context.object;o.name='CuffButton_'+side+str(k);o.scale=(.0015,.004,.004);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);add(o,'Mat_Hero_Gold','sleeve_'+side)
def surface(o):return BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
torso_surface=surface(shells[0]);sleeve_surfaces=[surface(o) for o in shells[1:]]
import importlib.util
spec=importlib.util.spec_from_file_location('coat_topology',S/'coat_topology.py');coat_module=importlib.util.module_from_spec(spec);spec.loader.exec_module(coat_module)
for old in shells:bpy.data.objects.remove(old,do_unlink=True)
shell=coat_module.build_coat(joints,interp,cy)
# Exact planar sleeve ends after voxel fusion; white cuffs overlap inside.
bm=bmesh.new();bm.from_mesh(shell.data)
for side,sgn in [('L',1),('R',-1)]:
 wr=joints['wrist.'+side][0];el=joints['lowerarm01.'+side][0];axis=(wr-el).normalized();plane=wr-axis*.025
 region=[f for f in bm.faces if all(sgn*v.co.x>.22 and v.co.z<1.08 for v in f.verts)]
 geom=list({v for f in region for v in f.verts})+list({e for f in region for e in f.edges})+region
 bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=axis,dist=.000001)
 gone=[f for f in bm.faces if all(sgn*v.co.x>.22 and v.co.z<1.08 for v in f.verts) and (f.calc_center_median()-plane).dot(axis)>.000001]
 bmesh.ops.delete(bm,geom=gone,context='FACES')
bm.to_mesh(shell.data);bm.free()
# Cut the jacket opening along exact diagonal planes after shell union.
bm=bmesh.new();bm.from_mesh(shell.data)
for normal in [(1,0,-.25),(-1,0,-.25)]:
 bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,1.14),plane_no=normal,dist=.000001)
gone=[]
for f in bm.faces:
 c=f.calc_center_median()
 if c.y<cy and c.z>1.14 and abs(c.x)<.25*(c.z-1.14)-.000001:gone.append(f)
bmesh.ops.delete(bm,geom=gone,context='FACES');bm.to_mesh(shell.data);bm.free()
# Replace the tiny capped neck seat by a fitted open jacket collar surface.
bm=bmesh.new();bm.from_mesh(shell.data)
bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,1.393),plane_no=(0,0,1),dist=.000001,clear_outer=True)
bm.to_mesh(shell.data);bm.free()
add(finish(shell),'Mat_Hero_Blazer','torso')
# Tag sleeves on a continuous shell; weights will be relaxed across tag transition.
attr=shell.data.attributes['weight_tag']
for vert in shell.data.vertices:
 x,y,z=vert.co
 # Exact continuous garment weights are assigned below; do not classify by x.

# Shirt front lies inside the coat opening. No floating rectangular patch.
rows=[]
for z in np.linspace(1.13,1.414,24):
 w=.015+.051*max(0,min(1,(z-1.14)/.25));row=[]
 for x in np.linspace(-w,w,20):
  oldy=front(float(x),float(z))+.009;lift=math.exp(-(float(x)/.027)**4) if z>1.28 else 0
  row.append(Vector((float(x),oldy*(1-lift)+min(oldy,-.067)*lift,float(z))))
 rows.append(row)
add(finish(create_loft_mesh('ShirtFront',rows),.0015),'Mat_Hero_Shirt','torso')
# Thin collar band with separately cut pointed leaves, not padded blocks.
neckcy=info['neck_cy'];nr=info['neck_rx'];ny=info['neck_ry']
rows=[]
for z,rx,ry in [(1.400,.062,.070),(1.426,.061,.077)]:
 rows.append([Vector((rx*math.cos(a),.012+ry*math.sin(a),z)) for a in np.linspace(0,math.tau,72,endpoint=False)])
add(finish(create_loft_mesh('CollarStand',rows,True),.0018,.0006),'Mat_Hero_Shirt','torso')
rows=[]
for t in np.linspace(0,1,7):
 z=1.390+.029*t;rx=interp(1.390,1)*(1-t)+.068*t;ry=interp(1.390,3)*(1-t)+.064*t;yc=cy*(1-t)+neckcy*t
 a0=-1.20+.40*t
 rows.append([Vector((rx*math.cos(a),yc+ry*math.sin(a),z)) for a in np.linspace(a0,math.pi-a0,72)])
add(finish(create_loft_mesh('JacketCollarRoll',rows),.001),'Mat_Hero_Blazer','torso')
for sg,side in [(1,'L'),(-1,'R')]:
 # Full-size pointed spread collar, front edge descends along chest.
 panel('CollarLeaf_'+side,[(sg*.014,-.068,1.423),(sg*.058,-.026,1.423),(sg*.067,-.069,1.389),(sg*.037,-.077,1.367)],'Mat_Hero_Shirt',thick=.0018)
 # Notched lapel with a restrained roll and crisp outer edge.
 xz=[(.058,1.406),(.09,1.390),(.095,1.370),(.123,1.379),(.144,1.355),(.036,1.155),(.005,1.14),(.053,1.351)]
 pts=[(sg*x,front(sg*x,z)-.003-(.002 if i in (0,1,7) else 0),z) for i,(x,z) in enumerate(xz)]
 panel('NotchedLapel_'+side,pts,'Mat_Hero_Lapel',thick=.0026,bevel=.0008)
 # Collar back joins lapels around neck, beneath shirt collar.
 # Distinct but low-contrast tailoring stitch follows the outer lapel edge.
 curve('LapelPickStitch_'+side,[(sg*x,front(sg*x,z)-.005,z) for x,z in [(.126,1.365),(.149,1.341),(.038,1.162)]],'Mat_Hero_Blazer',.00045)
 # Flap pockets fit the torso curvature with precise thin edges.
 xx=[sg*.085,sg*.151];zz=.974
 panel('PocketFlap_'+side,[(xx[0],front(xx[0],zz)-.002,zz),(xx[1],front(xx[1],zz)-.002,zz),(xx[1],front(xx[1],zz-.021)-.002,zz-.021),(xx[0],front(xx[0],zz-.021)-.002,zz-.021)],'Mat_Hero_Blazer',thick=.0025,bevel=.001)
for z in [1.124,1.027,.93]:
 for x in [-.052,.052]:
  bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,radius=1,location=(x,front(x,z)-.003,z));o=bpy.context.object;o.name='BlazerButton';o.scale=(.006,.002,.006);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);add(o,'Mat_Hero_Gold','torso')
# Tie knot and tapered flat silk blade; no swollen torus-like knot.
def ty(z):return front(0,z)+.004
panel('TieBlade',[(-.012,ty(1.394),1.394),(.012,ty(1.394),1.394),(.025,ty(1.19),1.19),(0,ty(1.166),1.166),(-.025,ty(1.19),1.19)],'Mat_Hero_Tie',thick=.003,bevel=.0006)
panel('TieKnot',[(-.018,-.073,1.423),(.018,-.073,1.423),(.011,-.073,1.392),(-.011,-.073,1.392)],'Mat_Hero_Tie',thick=.006,bevel=.0012)
panel('TieBar',[(-.018,ty(1.275)-.004,1.278),(.018,ty(1.275)-.004,1.278),(.018,ty(1.275)-.004,1.273),(-.018,ty(1.275)-.004,1.273)],'Mat_Hero_Gold',thick=.002,bevel=.0005)
panel('BreastPocket',[(.085,front(.085,1.274)-.003,1.274),(.141,front(.141,1.274)-.003,1.274),(.141,front(.141,1.266)-.003,1.266),(.085,front(.085,1.266)-.003,1.266)],'Mat_Hero_Blazer',thick=.002)
panel('PocketSquare',[(.091,front(.091,1.274)-.001,1.274),(.135,front(.135,1.274)-.001,1.274),(.126,front(.126,1.294)-.001,1.294),(.114,front(.114,1.281)-.001,1.281),(.101,front(.101,1.291)-.001,1.291)],'Mat_Hero_Shirt',thick=.001)

# Neutral, tintable materials. Geometry is approved before final texture bake.
for mat in ['Mat_Hero_Trousers','Mat_Hero_Shoes','Mat_Hero_Gold']:
 for o in parts[mat]:
  if o.name not in ['TrousersPelvis','LeatherBelt','BeltBuckle']:continue
  for v in o.data.vertices:
   p=v.co
   if p.z>.79 and p.y<cy:p.y=max(p.y,front(p.x,max(.8,min(1.0,p.z)))+.018)
colors={'Skin':(.68,.40,.26,1),'Hair':(.018,.012,.01,1),'Sclera':(.84,.80,.74,1),'Iris':(.12,.06,.025,1),'Pupil':(.004,.003,.003,1),'Catchlight':(1,1,1,1),'Blazer':(.30,.012,.026,1),'Lapel':(.24,.009,.02,1),'Shirt':(.88,.85,.77,1),'Tie':(.018,.021,.029,1),'Gold':(.7,.44,.13,1),'Trousers':(.022,.028,.039,1),'Shoes':(.012,.009,.008,1)}
# Keep the established protagonist's recognizable HD face/hair. Its former
# generated jacket and hands are discarded completely; these are new geometry.
for key in ['Mat_Hero_Hair','Mat_Hero_Sclera','Mat_Hero_Iris','Mat_Hero_Pupil','Mat_Hero_Catchlight']:
 for o in parts[key]:bpy.data.objects.remove(o,do_unlink=True)
 parts[key]=[]
bpy.data.objects.remove(head,do_unlink=True);parts['Mat_Hero_Skin']=[];parts['Mat_Hero_Hands']=[hands];colors['Hands']=colors['Skin']
prior=set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=str(S.parent/'viewmodel_staging/models/Hero90s_Unity.glb'))
imported=set(bpy.data.objects)-prior;oldmesh=next(o for o in imported if o.type=='MESH' and len(o.data.vertices)>1000)
headmats={}
for idx,oldmat in enumerate(oldmesh.data.materials):
 base=oldmat.name.split('.')[0]
 if base not in ['Mat_Hero_Skin','Mat_Hero_Hair','Mat_Hero_Sclera','Mat_Hero_Iris','Mat_Hero_Pupil','Mat_Hero_Catchlight','Mat_Hero_Brows']:continue
 me=oldmesh.data.copy();ob=bpy.data.objects.new('Retained_'+base,me);bpy.context.collection.objects.link(ob)
 bm=bmesh.new();bm.from_mesh(me)
 gone=[f for f in bm.faces if f.material_index!=idx or any(v.co.z<1.405 for v in f.verts)]
 bmesh.ops.delete(bm,geom=gone,context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
 bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0002)
 # Neat neck foot sits inside the new collar; untouched face above jaw.
 if base=='Mat_Hero_Skin':
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,1.475),plane_no=(0,0,1),dist=.000001,clear_inner=True)
  for _ in range(8):
   vv=[v for v in bm.verts if not v.is_boundary and ((v.co.z<1.515 and v.co.y>-.09) or (v.co.z<1.53 and v.co.y>-.025))]
   bmesh.ops.smooth_vert(bm,verts=vv,factor=.55,use_axis_x=True,use_axis_y=True,use_axis_z=True)
  for _ in range(24):
   vv=[v for v in bm.verts if not v.is_boundary and v.co.z<1.565 and v.co.y>.005]
   bmesh.ops.smooth_vert(bm,verts=vv,factor=.45,use_axis_x=True,use_axis_y=True,use_axis_z=True)
  boundary=[v for v in bm.verts if v.is_boundary and abs(v.co.z-1.475)<.00001]
  boundary.sort(key=lambda v:math.atan2(v.co.y-neckcy,v.co.x))
  neckrings=[[v.co.copy() for v in boundary]]
  for z,t in [(1.466,.35),(1.455,.7),(1.44,1),(1.42,1)]:
   row=[]
   for v in boundary:
    a=math.atan2(v.co.y-neckcy,v.co.x);row.append(Vector((v.co.x*(1-t)+.050*math.cos(a)*t,v.co.y*(1-t)+(neckcy+.047*math.sin(a))*t,z)))
   neckrings.append(row)
  neck=create_loft_mesh('AnatomicalNeck',neckrings,True,False,True)
  nm=bpy.data.materials.new('Mat_Hero_Skin_Neck');nm.use_nodes=True;nm.use_backface_culling=True;npbr=nm.node_tree.nodes.get('Principled BSDF');npbr.inputs['Base Color'].default_value=(.807,.540,.381,1);npbr.inputs['Roughness'].default_value=.55;assign_mat(neck,nm)
  parts['Mat_Hero_Skin_Neck']=[neck];headmats['Mat_Hero_Skin_Neck']=nm;stamp_weight_tag_attr(neck,'head_skin')
 bm.to_mesh(me);bm.free()
 for p in me.polygons:p.material_index=0
 me.materials.clear();oldmat.name='Discarded_'+base;mat=oldmat.copy();mat.name=base;mat.use_backface_culling=True;me.materials.append(mat)
 if base=='Mat_Hero_Skin':
  for node in mat.node_tree.nodes:
   if node.type=='NORMAL_MAP':node.inputs['Strength'].default_value=.22
  spec=importlib.util.spec_from_file_location('neck_surface',S/'neck_surface.py');neck_module=importlib.util.module_from_spec(spec);spec.loader.exec_module(neck_module);neck_module.clean_neck(ob,mat)
 if base=='Mat_Hero_Hair':
  # Close the inherited split scalp patches without changing the hairstyle.
  bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
  thick=ob.modifiers.new('Scalp seam closure','SOLIDIFY');thick.thickness=.002;thick.offset=0;apply_all_modifiers(ob)
  ob.data.remesh_voxel_size=.0012;bpy.ops.object.voxel_remesh()
  sm=ob.modifiers.new('Scalp seam relaxation','SMOOTH');sm.factor=.6;sm.iterations=20;apply_all_modifiers(ob)
  bm=bmesh.new();bm.from_mesh(ob.data)
  vv=[v for v in bm.verts if 1.64<v.co.z<1.735 and v.co.y>.005]
  for _ in range(150):bmesh.ops.smooth_vert(bm,verts=vv,factor=.65,use_axis_x=True,use_axis_y=True,use_axis_z=True)
  bm.to_mesh(ob.data);bm.free()
  dec=ob.modifiers.new('Hair surface topology','DECIMATE');dec.ratio=min(1,9000/max(1,sum(len(p.vertices)-2 for p in ob.data.polygons)));apply_all_modifiers(ob)
  pbr=mat.node_tree.nodes.get('Principled BSDF')
  for socket in ['Base Color','Normal']:
   for link in list(pbr.inputs[socket].links):mat.node_tree.links.remove(link)
  pbr.inputs['Base Color'].default_value=(.018,.012,.009,1);pbr.inputs['Roughness'].default_value=.65
 parts.setdefault(base,[]).append(ob);headmats[base]=mat;stamp_weight_tag_attr(ob,'head_skin' if base=='Mat_Hero_Skin' else 'head_rigid')
for socketname in d['sockets']:
 old=next((o for o in imported if o.name.split('.')[0]==socketname),None)
 if old:bpy.data.objects[socketname].matrix_world=old.matrix_world.copy()
for ob in imported:bpy.data.objects.remove(ob,do_unlink=True)
for m in list(bpy.data.materials):
 if m.users==0 and m not in headmats.values():bpy.data.materials.remove(m)
for m in list(bpy.data.materials):
 if m not in headmats.values():m.name='Discarded_'+m.name
for n,m in headmats.items():m.name=n
joined=[]
yy,xx=np.mgrid[0:512,0:512].astype(np.float32)
weave=.96+.012*np.sin((xx+yy)*math.pi/2)+.006*np.sin((xx-yy)*math.pi/3)
cloth_image=create_textured_image('Hero_Tailoring_Neutral_Weave',np.stack([weave,weave,weave],axis=-1),'Hero_Tailoring_Neutral_Weave.png')
cloth_factors={}
for matname,objs in parts.items():
 if not objs:continue
 o=join_objects(objs,'Part_'+matname)
 marker=o.data.attributes.new(name='tailored_body',type='INT',domain='POINT');marker.data.foreach_set('value',[0 if matname in headmats else 1]*len(o.data.vertices))
 if matname in headmats:
  assign_mat(o,headmats[matname]);joined.append(o);continue
 m=bpy.data.materials.new(matname);m.use_nodes=True;m.use_backface_culling=True
 p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=colors[matname.replace('Mat_Hero_','')];p.inputs['Roughness'].default_value=.65
 if matname.endswith('Gold'):p.inputs['Metallic'].default_value=.85;p.inputs['Roughness'].default_value=.28
 if matname.endswith('Shoes'):p.inputs['Roughness'].default_value=.28
 if matname.endswith('Skin'):p.inputs['Roughness'].default_value=.48
 if matname.endswith('Hands'):p.inputs['Base Color'].default_value=(.807,.540,.381,1);p.inputs['Roughness'].default_value=.55
 if matname in ['Mat_Hero_Blazer','Mat_Hero_Lapel','Mat_Hero_Trousers']:p.inputs['Roughness'].default_value=.82;p.inputs['Specular IOR Level'].default_value=.25
 if matname in ['Mat_Hero_Blazer','Mat_Hero_Lapel','Mat_Hero_Trousers','Mat_Hero_Shirt']:
  cloth_factors[matname]=list(p.inputs['Base Color'].default_value)
  tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=cloth_image;m.node_tree.links.new(tex.outputs['Color'],p.inputs['Base Color'])
 assign_mat(o,m);smart_uv_unwrap(o);joined.append(o)
hero=join_objects(joined,'Hero90s_Mesh');assign_weights_from_tag_attr(hero,rig)
# Relax garment shoulder weight changes without moving a single geometric vertex.
shellids={v.index for p in hero.data.polygons if hero.data.materials[p.material_index].name.split('.')[0]=='Mat_Hero_Blazer' for v in [hero.data.vertices[i] for i in p.vertices]}
assert len(shellids)>1000,'Missing tailored garment weights'
adj={i:set() for i in shellids}
for e in hero.data.edges:
 a,b=e.vertices
 if a in adj and b in adj:adj[a].add(b);adj[b].add(a)
weights={i:{g.group:g.weight for g in hero.data.vertices[i].groups} for i in shellids}
vgmap={v.name:v.index for v in hero.vertex_groups}
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
for i in shellids:
 p=hero.data.vertices[i].co;z=p.z;side='Left' if p.x>0 else 'Right';sfx='L' if p.x>0 else 'R'
 if z<1.07:
  t=smooth(.94,1.07,z);ww={'Hips':1-t,'Spine':t}
 else:
  t=smooth(1.09,1.25,z);ww={'Spine':1-t,'Chest':t}
 torso_distance=torso_surface.find_nearest(p)[3];sleeve_distance=min(tree.find_nearest(p)[3] for tree in sleeve_surfaces)
 upper=smooth(1.14,1.30,z)
 f=smooth(.175-.055*upper,.245+.025*upper,abs(p.x))
 if z<1.13:f=smooth(-.015,.015,torso_distance-sleeve_distance)
 if 'coat_arm_blend' in hero.data.attributes:f=hero.data.attributes['coat_arm_blend'].data[i].value
 sh=joints['upperarm01.'+sfx][0];el=joints['lowerarm01.'+sfx][0];wr=joints['wrist.'+sfx][0];u=(el-sh).normalized();l=(wr-el).normalized();a=(u+l).normalized();low=smooth(-.05,.05,(p-el).dot(a));shoulder=(1-smooth(0,.1,(p-sh).dot(u)))*.25
 aw={side+'Shoulder':(1-low)*shoulder,side+'UpperArm':(1-low)*(1-shoulder),side+'LowerArm':low}
 ww={k:v*(1-f) for k,v in ww.items()}
 for k,v in aw.items():ww[k]=ww.get(k,0)+f*v
 if z<.96:
  follow=.22*smooth(.96,.8,z)*smooth(.015,.09,abs(p.x));ww={k:v*(1-follow) for k,v in ww.items()};ww[side+'UpperLeg']=follow
 weights[i]={vgmap[k]:v for k,v in ww.items() if v>1e-6}
for _ in range(25):
 nw={}
 for i,ns in adj.items():
  v=hero.data.vertices[i]
  if not ns or v.co.z<1.15:continue
  keys=set(weights[i])
  for n in ns:keys.update(weights[n])
  nw[i]={k:.35*weights[i].get(k,0)+.65*sum(weights[n].get(k,0) for n in ns)/len(ns) for k in keys}
 weights.update(nw)
for i,ww in weights.items():
 for vg in hero.vertex_groups:vg.remove([i])
 vals=sorted(ww.items(),key=lambda x:-x[1])[:4];total=sum(w for _,w in vals)
 for k,w in vals:
  if w>1e-5:hero.vertex_groups[k].add([i],w/total,'REPLACE')
hero.parent=rig;m=hero.modifiers.new('Armature','ARMATURE');m.object=rig;set_smooth(hero)
# Raise the newly tailored shoulder/neck seat to the established HD head.
# Its identity, face proportions, hair and accessory world anchors are unchanged.
def seat(z):return z+float(np.interp(z,[0,1.05,1.35,1.44,1.488,2],[0,0,.055,.060,0,0]))
marker=hero.data.attributes['tailored_body']
for v in hero.data.vertices:
 if marker.data[v.index].value:v.co.z=seat(v.co.z)
hero.data.attributes.remove(marker)
anchors={n:bpy.data.objects[n].matrix_world.copy() for n in d['sockets']}
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
for b in rig.data.edit_bones:
 b.head.z=seat(b.head.z);b.tail.z=seat(b.tail.z)
bpy.ops.object.mode_set(mode='OBJECT')
for n,mat in anchors.items():bpy.data.objects[n].matrix_world=mat
# Source body is a modeling reference only, never exported or rendered.
bpy.data.objects.remove(body,do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=str(S/'Hero90s_Tailored.blend'))
bpy.ops.object.select_all(action='DESELECT');hero.select_set(True);rig.select_set(True)
for n in d['sockets']:bpy.data.objects[n].select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(S/'Hero90s_Unity.glb'),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_def_bones=False,export_all_influences=False)
# Explicit glTF factors preserve independent wardrobe tint over a neutral weave.
import struct
path=S/'Hero90s_Unity.glb';payload=path.read_bytes();jlen=struct.unpack_from('<I',payload,12)[0];root=json.loads(payload[20:20+jlen]);tail=payload[20+jlen:]
for m in root['materials']:
 if m['name'] in cloth_factors:m['pbrMetallicRoughness']['baseColorFactor']=cloth_factors[m['name']]
j=json.dumps(root,separators=(',',':')).encode();j+=b' '*((-len(j))%4);path.write_bytes(struct.pack('<III',0x46546c67,2,20+len(j)+len(tail))+struct.pack('<II',len(j),0x4e4f534a)+j+tail)
print('HERO_REBUILT',sum(len(p.vertices)-2 for p in hero.data.polygons),'triangles')
