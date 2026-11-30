"""From project root run boss_paint.py, this script in Blender, then pack_boss_armor.py."""
import bpy, math, json, tempfile, pathlib, bmesh
from mathutils import Vector,Matrix
from math import sin,cos,pi
D=pathlib.Path(tempfile.gettempdir()); out=pathlib.Path.cwd()/'Screenshots/Boss_v2_QC'
bpy.ops.wm.read_factory_settings(use_empty=True)
P={k:Vector(v) for k,v in json.loads((pathlib.Path(__file__).with_name('boss_bind_positions.json')).read_text()).items()}
M=[]
def mat(name,h,m,r,e=0):
 c=[int(h[i:i+2],16)/255 for i in (0,2,4)]; c=tuple(((v+.055)/1.055)**2.4 if v>.04045 else v/12.92 for v in c)+(1,)
 a=bpy.data.materials.new(name);a.use_nodes=True;a.use_backface_culling=True
 n=a.node_tree.nodes; links=a.node_tree.links; sh=n.get('Principled BSDF');sh.inputs['Base Color'].default_value=c;sh.inputs['Metallic'].default_value=m;sh.inputs['Roughness'].default_value=r
 if e:sh.inputs['Emission Color'].default_value=c;sh.inputs['Emission Strength'].default_value=e
 if name in ('Slate titanium','Matte ceramic'):
  key='slate' if name=='Slate titanium' else 'ceramic'
  def tex(file,linear):
   t=n.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(D/file),check_existing=True)
   if linear:t.image.colorspace_settings.name='Non-Color'
   return t.outputs['Color']
  links.new(tex(key+'.png',False),sh.inputs['Base Color'])
  nm=n.new('ShaderNodeNormalMap');links.new(tex('boss-panel-normal.png',True),nm.inputs['Color']);links.new(nm.outputs[0],sh.inputs['Normal'])
  sep=n.new('ShaderNodeSeparateColor');links.new(tex(key+'-mr.png',True),sep.inputs[0]);links.new(sep.outputs[1],sh.inputs['Roughness']);links.new(sep.outputs[2],sh.inputs['Metallic'])
 M.append(a)
for args in [('Slate titanium','4A525C',.12,.38),('Graphite chassis','1E2228',.90,.30),('Chrome','B8C2CC',.98,.14),('Carbon seals','10151B',.25,.53),('Amber locks','D99B26',.56,.32),('Crimson ordnance','C83226',.54,.33),('Visor','FF1A2A',.15,.2,6),('Reactor','00DC68',.15,.2,3.4),('Ion exhaust','20BFFF',.3,.28,3),('Matte ceramic','9CA4AE',.15,.62)]:mat(*args)
V=[]; F=[]; MI=[]; bones=[]
def cv(p):return (p[0],-p[2],p[1])
def loft(b,m,A,B,w,d,profile=None,n=8,roll=0):
 A,B=Vector(A),Vector(B);axis=(B-A).normalized();ref=Vector((1,0,0)) if abs(axis.x)<.9 else Vector((0,0,1));u=(ref-axis*ref.dot(axis)).normalized();v=axis.cross(u)
 if profile is None:profile=[(0,.76),(.09,1),(.76,.98),(1,.65)]
 start=len(V)
 for t,k in profile:
  for i in range(n):
   a=2*pi*(i+.5)/n+roll
   V.append(cv(A.lerp(B,t)+k*(w*cos(a)*u+d*sin(a)*v)));bones.append(b)
 rings=len(profile)
 def face(ids):F.append(tuple(start+i for i in ids));MI.append(m)
 face(reversed(range(n)));face(range((rings-1)*n,rings*n))
 for j in range(rings-1):
  for i in range(n):
   h=(i+1)%n;face([j*n+i,j*n+h,(j+1)*n+h,(j+1)*n+i])
def off(p,x=0,y=0,z=0):return Vector(p)+Vector((x,y,z))
def pin(b,m,A,B,r,n=14):loft(b,m,A,B,r,r,[(0,.83),(.07,1),(.93,1),(1,.83)],n)
def disc(b,m,p,r,depth,n=12):pin(b,m,p,off(p,z=depth),r,n)
def shell(b,m,p,w,h,d,lean=0,n=8):loft(b,m,off(p,y=-h/2),off(p,y=h/2,z=lean),w,d,n=n)
def limb(b,c,r):
 A=P[b];B=P[c];loft(b,1,A,B,r*.75,r*.73,n=12)
 loft(b,0,A.lerp(B,.13),A.lerp(B,.79),r,r*.91,[(0,.63),(.14,.99),(.36,1.05),(.87,.84),(1,.58)])
 for s in [-1,1]:
  a=off(A.lerp(B,.22),x=s*r*.64,z=-r*.4);z=off(A.lerp(B,.99),x=s*r*.52,z=-r*.45)
  pin(b,2,a,z,r*.125);pin(b,1,a,a.lerp(z,.58),r*.20)
 for t in [.24,.66]:disc(b,2,off(A.lerp(B,t),z=r*.84),r*.09,.005,8)
def panel(b,m,p,outline,depth):
 # stepped perimeter around inset face, defined in screen plane
 start=len(V);x,y,z=p;n=len(outline)
 for s,d in [(.84,-depth), (1,-depth*.72),(1,depth*.5),(.88,depth)]:
  for X,Y in outline:V.append(cv((x+s*X,y+s*Y,z+d)));bones.append(b)
 def face(f):F.append(tuple(start+i for i in f));MI.append(m)
 face(reversed(range(n)));face(range(3*n,4*n))
 for j in range(3):
  for i in range(n):h=(i+1)%n;face([j*n+i,j*n+h,(j+1)*n+h,(j+1)*n+i])
def shield(b,m,p,w,h,d,s=1):
 panel(b,m,p,[(s*w*x,h*y) for x,y in [(-.84,.56),(-.45,1),(.66,.82),(1,.22),(.78,-.68),(.02,-1),(-.8,-.55)]],d)
# central mass
shell('pelvis',1,(0,.994,.005),.183,.19,.118)
for depth in [.189,-.189]:
 panel('pelvis',0,(0,.975,depth),[(-.091,.062),(-.066,.089),(.066,.089),(.091,.062),(.061,-.047),(.026,-.09),(-.026,-.09),(-.061,-.047)],.024)
for i,b in enumerate(['spine_01','spine_02','spine_03']):
 y=1.065+i*.081;shell(b,3,(0,y,.014),.135+i*.017,.115,.103)
 shield(b,0,(0,y,.107),.091+i*.013,.053,.017)
 for s in [-1,1]:
  pin(b,2,(s*.116,y-.045,-.022),(s*.15,y+.046,.025),.012)
  for t in range(3):pin(b,1,(s*.087,y-.032+t*.018,.095),(s*.149,y-.012+t*.018,.041),.009)
b='spine_03';shell(b,1,(0,1.342,.022),.253,.227,.147)
for s in [-1,1]:
 shield(b,9,(s*.125,1.357,.138),.122,.112,.033,s)
 for j in range(3):pin(b,3,(s*.104,1.31+j*.016,.172),(s*.185,1.347+j*.016,.17),.006)
 for x,y in [(.065,1.425),(.201,1.38)]:disc(b,2,(s*x,y,.163),.006,.007,8)
disc(b,2,(0,1.333,.149),.074,.029,6);disc(b,3,(0,1.333,.178),.061,.012,6);disc(b,7,(0,1.333,.19),.044,.008,12)
# Radial collimator leaves six luminous apertures around the reactor spindle.
disc(b,1,(0,1.333,.197),.017,.004,6)
disc(b,7,(0,1.333,.201),.011,.003,6)
for i in range(6):
 a=(i+.5)*pi/3
 pin(b,1,(.015*cos(a),1.333+.015*sin(a),.2),(.044*cos(a+.18),1.333+.044*sin(a+.18),.201),.0024,8)
for s in [-1,1]:pin(b,1,(s*.03,1.30,.198),(s*.045,1.35,.2),.005)
shell(b,1,(0,1.344,-.113),.19,.235,.091)
for s in [-1,1]:
 shield(b,0,(s*.097,1.36,-.171),.081,.109,.031,s)
 for j in range(6):pin(b,2,(s*.060,1.306+j*.018,-.206),(s*.137,1.335+j*.018,-.197),.008)
 p=(s*.104,1.265,-.149);pin(b,1,p,off(p,y=-.06,z=-.037),.045);disc(b,8,off(p,y=-.047,z=-.055),.023,-.017)
 for j in range(3):pin(b,3,(s*.13,1.38+j*.011,-.16),(s*.223,1.422+j*.008,-.079),.008)
for j in range(8):shell(b,2,(0,1.24+j*.025,-.188),.03,.019,.022)
shell('neck_01',3,(0,1.473,.067),.06,.12,.062)
b='Head';shell(b,1,(0,1.574,.086),.107,.174,.094)
shield(b,0,(0,1.615,.119),.105,.078,.047)
for s in [-1,1]:
 shield(b,0,(s*.079,1.566,.125),.033,.064,.026,s)
 for m,r,z in [(3,.015,.163),(6,.006,.177)]:pin(b,m,(s*.006,1.561,z),(s*.084,1.594,z-.013),r)
shield(b,1,(0,1.539,.158),.041,.04,.021)
for j in range(3):pin(b,2,(-.021,1.526+j*.009,.179),(.021,1.526+j*.009,.179),.0025)
for i in range(2):pin(b,1,((1-2*i)*.084,1.615,.075-i*.022),((1-2*i)*.108,1.74-i*.027,.024-i*.018),.0045)
for s,side in [(1,'l'),(-1,'r')]:
 def name(v):return v+'_'+side
 arm,fore,hand,thigh,calf,foot=map(name,['upperarm','lowerarm','hand','thigh','calf','foot'])
 for k,r in [(arm,.095),(fore,.065),(thigh,.091),(calf,.083),(foot,.062)]:
  p=P[k];pin(k,1,off(p,x=-r*.75),off(p,x=r*.75),r,20);pin(k,2,off(p,x=s*r*.7),off(p,x=s*r*.86),r*.67,16)
 limb(arm,fore,.072);limb(fore,hand,.077);limb(thigh,calf,.112);limb(calf,foot,.092)
 p=P[arm];shell(arm,2,off(p,y=.006),.106,.105,.111);shell(arm,9,off(p,y=.037),.119,.131,.122)
 for j in range(3):pin(arm,4,off(p,x=s*(.046+j*.016),y=.023,z=.102),off(p,x=s*(.06+j*.016),y=.042,z=.102),.006)
 # dorsal articulated pod yoke and six inset barrel mouths
 b=name('clavicle');p=Vector((s*.245,1.555,-.077));pin(b,2,off(p,y=-.124),off(p,y=-.034),.031)
 loft(b,0,off(p,y=.016,z=-.086),off(p,z=.069),.082,.057,[(0,.79),(.08,1),(.88,1),(1,.92)],8)
 for row in [-1,1]:
  for col in [-1,0,1]:
   q=off(p,x=.043*col,y=.021*row,z=.064)
   disc(b,2,q,.021,.012);disc(b,3,off(q,z=.012),.016,.002);disc(b,5,off(q,z=.014),.008,.005)
 for k,r in [(fore,.068),(calf,.083)]:
  p=P[k].lerp(P[hand if k==fore else foot],.41)
  for j in range(4):pin(k,1,off(p,x=-.026,y=j*.011,z=r*.88),off(p,x=.026,y=j*.011+.01,z=r*.88),.004)
 p=P[calf];shield(calf,9,off(p,z=.064),.083,.099,.042,s)
 for face in [-1,1]:
  shield('pelvis',0,(s*.132,.997,face*.175),.070,.084,.020,s)
  for j in [-1,1]:
   disc('pelvis',2,(s*(.132+j*.030),1.037,face*.195),.005,face*.003,8)
  pin('pelvis',1,(s*.103,.984,face*.195),(s*.155,1.001,face*.195),.0035)
 # Spacer rails carry the outer skirt past the forward hip actuator.
 for j in [-1,1]:
  pin('pelvis',1,(s*.132,1.028,j*.073),(s*.132,1.028,j*.176),.020)
 p=P[foot];x,_,z=p;shell(foot,3,(x,.042,z+.027),.099,.084,.159)
 for j in [-1,1]:shell(foot,0,(x+j*.041,.065,z+.095),.048,.079,.093,.018)
 shell(foot,2,(x,.042,z-.084),.074,.084,.059)
 p=P[hand];shell(hand,1,off(p,y=-.038),.051,.095,.044);shield(hand,0,off(p,y=-.039,z=.029),.047,.049,.012,s)
 for f in ['thumb','index','middle','ring','pinky']:
  for i in [1,2,3]:
   k=name(f+'_%02d'%i);c=name(f+('_04_leaf' if i==3 else '_%02d'%(i+1)));a=P[k];z=P[c];pin(k,3,a,z,.0105);loft(k,2,a.lerp(z,.08),a.lerp(z,.78),.012,.013,n=8)

# Overlapping applique plates follow the slope of each primary casting.
for s,side in [(1,'l'),(-1,'r')]:
 def bn(k):return k+'_'+side
 for a,c,r in [('thigh','calf',.112),('calf','foot',.092),('upperarm','lowerarm',.072),('lowerarm','hand',.077)]:
  b=bn(a);A=P[b];B=P[bn(c)];q=A.lerp(B,.43)
  # asymmetric inset maintenance door, titanium rail and quarter-turn catches
  q=off(q,x=s*r*.27,z=r*.76)
  shield(b,1,q,r*.54,r*.84,.010,s)
  shield(b,0,off(q,x=s*.002,y=.005,z=.009),r*.45,r*.69,.007,s)
  for jj in [-1,1]:
   v=off(q,x=s*r*.24,y=jj*r*.48,z=.017);disc(b,2,v,.005,.003,8)
  pin(b,2,off(A.lerp(B,.22),x=s*r*.88,z=.01),off(A.lerp(B,.66),x=s*r*.82,z=.025),.008)
 b=bn('upperarm');p=P[b]
 shield(b,1,off(p,x=s*.049,y=.02,z=.083),.071,.062,.016,s)
 shield(b,0,off(p,x=s*.052,y=.032,z=.092),.070,.054,.013,s)
 for jj in range(3):
  u=off(p,x=s*(.024+jj*.018),y=.007,z=.113);pin(b,4,u,off(u,x=s*.012,y=.019),.005)
 b=bn('clavicle');q=Vector((s*.245,1.555,-.077))
 for jj in range(3):
  pin(b,1,off(q,x=s*.073,y=.026,z=-.061+jj*.028),off(q,x=s*.079,y=-.018,z=-.055+jj*.028),.004)
 b='spine_03'
 for jj in range(3):
  q=Vector((s*(.117+jj*.014),1.401,.173));pin(b,1,q,off(q,x=s*.009,y=.017),.003)
 pin(b,2,(s*.065,1.433,.158),(s*.176,1.417,.162),.005)
 b='Head'
 # layered brow spans the optic, leaving a narrow luminous channel
 panel(b,1,(s*.048,1.580,.169),[(s*x,y) for x,y in [(-.046,-.024),(.044,.011),(.045,.029),(-.035,.007)]],.010)
 pin(b,6,(s*.003,1.564,.183),(s*.084,1.596,.18),.0045)
 shield(b,0,(s*.045,1.617,.157),.052,.032,.014,s)
 for jj in range(2):
  q=Vector((s*.082,1.544+jj*.014,.15));pin(b,1,q,off(q,x=s*.012,y=.009),.004)
 b=bn('foot');p=P[b]
 for jj in [-1,1]:
  for iz in range(3):
   q=Vector((p.x+jj*.043,.1,p.z+.06+iz*.017));pin(b,1,off(q,x=-.019),off(q,x=.019),.0038)
for i,b in enumerate(['spine_01','spine_02','spine_03']):
 y=1.065+i*.081
 for sign in [-1,1]:
  disc(b,2,(sign*.06,y+.012,.125),.005,.004,8)
  pin(b,1,(sign*.025,y-.023,.125),(sign*.059,y-.021,.126),.0028)
for sign,side in [(1,'l'),(-1,'r')]:
 b='spine_03'
 for i in range(3):
  chain=[(sign*(.092+i*.013),1.422,-.203),(sign*(.13+i*.012),1.47,-.15),(sign*(.167+i*.011),1.483,-.045),(sign*(.17+i*.011),1.455,.053),(sign*(.15+i*.011),1.421,.13)]
  for A,B in zip(chain,chain[1:]):
   pin(b,3,A,B,.006,12)
   for t in [.2,.5,.8]:pin(b,1,Vector(A).lerp(Vector(B),t),Vector(A).lerp(Vector(B),t+.07),.0067,10)
 for i in range(6):
  a=i*pi/3
  disc(b,2,(.064*cos(a),1.333+.064*sin(a),.179),.0045,.004,8)
 b='lowerarm_'+side
 q=P[b].lerp(P['hand_'+side],.4)
 shell(b,1,off(q,x=sign*.067,z=.023),.027,.16,.034)
 for i in range(6):shell(b,2,off(q,x=sign*.086,y=(i-2.5)*.019,z=.023),.011,.006,.03)
 for joint,nextjoint,r in [('calf','foot',.078),('upperarm','lowerarm',.065)]:
  b=joint+'_'+side; A=P[b]; B=P[nextjoint+'_'+side]
  u=off(A.lerp(B,.06),x=sign*r,z=-.045);v=off(A.lerp(B,.83),x=sign*r,z=-.05)
  pin(b,2,u,v,.011);pin(b,1,u,u.lerp(v,.53),.018)
 disc('Head',6,(sign*.073,1.575,.181),.005,.004)
 panel('Head',0,(sign*.052,1.554,.162),[(sign*x,y) for x,y in [(-.029,-.036),(.002,-.046),(.039,.006),(.029,.018)]],.009)
 # Flank guard bridges the hip bearing, front and rear.
 shell('pelvis',0,(sign*.145,.99,-.003),.055,.149,.102,-.012)
 for y in [.95,1.024]:
  pin('pelvis',2,(sign*.184,y,-.024),(sign*.193,y,-.024),.009,8)
 # Swept occipital scales and external cheek hinge.
 for j in range(3):
  panel('Head',0,(sign*.046,1.55+j*.027,.002+j*.003),[(sign*x,y) for x,y in [(-.045,.018),(.01,.024),(.042,.003),(.036,-.015),(-.03,-.007)]],.011)
 pin('Head',2,(sign*.082,1.56,.099),(sign*.099,1.56,.099),.016,12)
# Narrow the face and sweep its crown back.
V=[(x*.78,y+max(0,z-1.593)*.44,z) if b=='Head' else (x,y,z) for (x,y,z),b in zip(V,bones)]
# orient all disconnected shells outward and UV map by dominant normal
top=max(p[2] for p in V)
V=[(x,y,1.70+(z-1.70)*.04/(top-1.70) if z>1.70 else z) for x,y,z in V]
me=bpy.data.meshes.new('Segmented armor');me.from_pydata(V,[],F);me.update();o=bpy.data.objects.new('Mech',me);bpy.context.collection.objects.link(o)
for m in M:me.materials.append(m)
for f,idx in zip(me.polygons,MI):f.material_index=idx
bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();me.update()
uv=me.uv_layers.new()
for f in me.polygons:
 axis=max(range(3),key=lambda i:abs(f.normal[i]));u,v=[i for i in range(3) if i!=axis]
 for li in f.loop_indices:
  co=me.vertices[me.loops[li].vertex_index].co;uv.data[li].uv=(co[u]*4,co[v]*4)
# temporary matching joint labels for glTF export
arm=bpy.data.armatures.new('Bind');rig=bpy.data.objects.new('Bind',arm);bpy.context.collection.objects.link(rig);bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
for k in sorted(set(bones)):
 bone=arm.edit_bones.new(k);bone.head=cv(P[k]);bone.tail=bone.head+Vector((0,0,.025))
bpy.ops.object.mode_set(mode='OBJECT')
for k in set(bones):o.vertex_groups.new(name=k).add([i for i,n in enumerate(bones) if n==k],1,'REPLACE')
bpy.context.view_layer.objects.active=o
for f in me.polygons:f.use_smooth=True
me.set_sharp_from_angle(angle=math.radians(35))
bevel=o.modifiers.new('Machined chamfers','BEVEL');bevel.width=.0018;bevel.segments=2;bevel.limit_method='ANGLE';bevel.angle_limit=math.radians(25)
bpy.ops.object.modifier_apply(modifier=bevel.name)
norm=o.modifiers.new('Face weighted normals','WEIGHTED_NORMAL');norm.keep_sharp=True
bpy.ops.object.modifier_apply(modifier=norm.name)
mod=o.modifiers.new('Articulation','ARMATURE');mod.object=rig;o.parent=rig
bpy.ops.export_scene.gltf(filepath=str(D/'mech-shell.glb'),export_animations=False)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=12;scene.cycles.use_denoising=True;scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
world=bpy.data.worlds.new('Softbox');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.38,.41,.45,1);world.node_tree.nodes['Background'].inputs[1].default_value=.38
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.001));floor=bpy.context.object;floor.data.materials.append(bpy.data.materials.new('Backdrop'));floor.active_material.diffuse_color=(.075,.084,.10,1)
def aim(o,at):o.rotation_euler=(Vector(at)-o.location).to_track_quat('-Z','Y').to_euler()
for loc,energy,size in [((-2,-3,4),210,1.5),((2,-1,2.5),72,1.4),((1,2,3),275,1.1)]:
 bpy.ops.object.light_add(type='AREA',location=loc);l=bpy.context.object;l.data.energy=energy;l.data.shape='DISK';l.data.size=size;aim(l,(0,0,1))
bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=3.42
for label,loc in [('front',(.53,-4,1.45)),('back',(-.66,4,1.49))]:
 cam.location=loc;aim(cam,(0,0,.87));scene.render.filepath=str(out/('boss_v2_pass2_'+label+'.png'));bpy.ops.render.render(write_still=True)
