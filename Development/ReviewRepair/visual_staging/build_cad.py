"""One independently manufactured prop per invocation; no live-project writes."""
import sys,os,json,math,hashlib
from pathlib import Path
import bpy,bmesh
from mathutils import Vector
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
exec(compile((P/'BuildTools/generate_cad_peripherals.py').read_text(encoding='utf-8').split('\nSPECS=')[0],str(P/'BuildTools/generate_cad_peripherals.py'),'exec'))
S=Path(__file__).parent
OUT=S/'models';OUT.mkdir(exist_ok=True)
QA=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-cad';QA.mkdir(parents=True,exist_ok=True)
name=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.read_factory_settings(use_empty=True);palette()
white=mat('Warm ceramic powdercoat',(202,208,204),.15,.42)
red=mat('Oxblood archive binding',(95,31,34),.05,.43)
copper=mat('Brushed copper',(173,103,63),.88,.28)
def glow(n,c,s):
 m=mat(n,c,0,.35);p=m.node_tree.nodes['Principled BSDF'];p.inputs['Emission Color'].default_value=p.inputs['Base Color'].default_value;p.inputs['Emission Strength'].default_value=s;return m
cyan=glow('Reactor ceramic channels',(74,179,174),.85)
def texmat(n,file,emit=.5):
 m=mat(n,(255,255,255),0,.38);p=m.node_tree.nodes['Principled BSDF'];t=m.node_tree.nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(S/'textures'/file));t.image.pack();m.node_tree.links.new(t.outputs['Color'],p.inputs['Base Color'])
 if emit:m.node_tree.links.new(t.outputs['Color'],p.inputs['Emission Color']);p.inputs['Emission Strength'].default_value=emit
 return m
def front_uv(o,m):
 o.data.materials.append(m);uv=o.data.uv_layers.active;xs=[v.co.x for v in o.data.vertices];zs=[v.co.z for v in o.data.vertices]
 for p in o.data.polygons:
  if p.normal.y>-.9:continue
  p.material_index=len(o.data.materials)-1
  for li in p.loop_indices:
   v=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=((v.x-min(xs))/(max(xs)-min(xs)),(v.z-min(zs))/(max(zs)-min(zs)))
def monitor(x,y,z,w,h,art,stand=True,tableZ=None):
 # Opaque chassis behind a glass matrix; front lips project 8mm beyond the matrix.
 box('Ventilated rear shell',(x,y+.024,z),(w,.072,h),dark,.016)
 face=box('Recessed LCD matrix',(x,y-.017,z),(w-.034,.009,h-.037),glass,.003)
 front_uv(face,texmat('LCD '+art,art))
 for side in (-1,1):
  box('Satin side bezel',(x+side*(w/2-.009),y-.022,z),(.018,.026,h),dark,.004)
  box('Satin horizontal bezel',(x,y-.022,z+side*(h/2-.009)),(w-.026,.026,.018),dark,.004)
  for j in range(9):box('Rear ventilation slot',(x+side*(w/2-.045),y+.061,z-h*.31+j*h*.072),(.034,.003,.009),rubber,.001)
 box('Power indicator',(x+w*.37,y-.037,z-h*.46),(.015,.003,.003),cyan,.001)
 if stand:
  cyl('Tilt hinge',(x-.065,y+.045,z-h*.15),(x+.065,y+.045,z-h*.15),.026,steel)
  baseZ=z-h*.5-.108 if tableZ is None else tableZ+.0095
  bottom=baseZ+.008;top=z-h*.15
  box('Cast monitor upright',(x,y+.045,(bottom+top)/2),(.064,.061,top-bottom),dark,.012)
  box('Weighted display base',(x,y+.025,baseZ),(w*.48,.20,.019),dark,.012)
def keyboard_simple(x,y,z):
 box('Compact keyboard aluminium tray',(x,y,z+.012),(.38,.145,.024),dark,.008)
 for row in range(5):
  for col in range(14):
   if row==4 and 3<=col<=9:continue
   box('Doubleshot PBT key',(x-.17+col*.026,y-.052+row*.025,z+.029),(.022,.021,.014),ivory if col==0 else rubber,.003)
 box('Space key',(x-.014,y+.048,z+.029),(.174,.021,.014),rubber,.003)
 ellipsoid('Optical mouse shell',(x+.27,y,z+.025),(.032,.054,.024),dark)
 cyl('Mouse scroll wheel',(x+.266,y-.022,z+.048),(x+.274,y-.022,z+.048),.006,steel,verts=16)
def ring(n,c,r,t,m):
 pts=[(c[0]+r*math.cos(i*math.tau/64),c[1],c[2]+r*math.sin(i*math.tau/64)) for i in range(65)];return tube(n,pts,t,m,10)
def desk(w=1.65,d=.72):
 box('Honed composite worktop',(0,0,.76),(w,d,.07),white,.023)
 box('Shadow-line edge',(0,0,.717),(w-.035,d-.025,.016),dark,.006)
 for x in (-w*.4,w*.4):
  for y in (-d*.36,d*.36):
   box('Tapered square steel leg',(x,y,.357),(.048,.048,.714),steel,.008)
   box('Adjustable rubber foot',(x,y,.013),(.058,.058,.026),rubber,.009)
 box('Rear cable trough',(0,d*.27,.645),(w*.8,.16,.07),dark,.011)
 box('Graphite writing mat',(.35,-.06,.799),(.58,.41,.007),leather,.014)

if name=='f1_noc_display':
 monitor(0,0,0,.70,.38,'noc.png',False)
 for side in (-1,1):
  box('Rack fastening ear',(side*.376,.022,0),(.066,.035,.38),steel,.008)
  for z in (-.13,.13):cyl('Captive rack screw',(side*.374,-.006,z),(side*.374,-.015,z),.014,dark,verts=16)
elif name=='f2_retro_terminal':
 monitor(0,0,.305,.60,.36,'retro.png')
 box('Touch console base',(0,0,.01),(.40,.27,.02),dark,.014)
elif name=='f3_valve_sign_bracket':
 box('Floor anchor',(-1.0,0,.015),(.24,.24,.03),dark,.008)
 cyl('Sign post',(-1.0,0,.025),(-1.0,0,.65),.018,steel)
 box('Sign mounting plate',(-1.0,-.095,.65),(.39,.06,.14),dark,.005)
 for x in (-.92,-1.08):cyl('Plate mounting boss',(x,0,.65),(x,-.085,.65),.012,steel,verts=16)
elif name=='f4_room_header':
 for x in (-1.25,1.25):box('Suite entry upright',(x,0,1.255),(.06,.12,2.51),steel,.008)
 box('Suite lintel',(0,0,2.65),(2.56,.20,.28),dark,.01)
 box('Lintel brushed reveal',(0,-.106,2.79),(2.5,.018,.012),steel,.003)
elif name=='f4_polygraph':
 desk()
 box('Polygraph acquisition chassis',(-.40,.07,.852),(.60,.37,.11),dark,.022)
 box('Front instrument fascia',(-.40,-.12,.856),(.56,.016,.076),steel,.005)
 for i in range(4):
  x=-.61+i*.12;cyl('Sensor socket',(x,-.126,.855),(x,-.139,.855),.017,rubber,verts=20)
  cyl('Jack connector',(x,-.14,.855),(x,-.18,.855),.010,steel,verts=16)
  tube('Flexible sensor cable',[(x,-.18,.855),(x+.05,-.28,.815),(.12+i*.07,-.32,.81),(.27+i*.05,-.22,.818)],.0035,rubber,8)
 monitor(-.4,.08,1.13,.57,.34,'polygraph.png',False)
 cyl('Instrument display hinge',(-.56,.13,.95),(-.24,.13,.95),.024,steel)
 box('Display hinge pedestal',(-.40,.13,.928),(.13,.08,.046),dark,.006)
 box('Finger sensor docking tray',(.36,-.14,.815),(.29,.11,.025),dark,.01)
 for i in range(3):box('Spring finger electrode',(.26+i*.09,-.15,.841),(.047,.063,.029),steel,.012)
 tube('Arm cuff cable',[(.62,.12,.805),(.70,.20,.81),(.76,.12,.82),(.67,-.10,.83)],.004,rubber,10)
 box('Velcro pressure cuff',(.49,.16,.827),(.27,.12,.045),leather,.016)
 for i in range(9):box('Analyser side cooling slit',(-.708,-.065+i*.031,.852),(.002,.016,.039),rubber,.001)
elif name=='f4_contract_lectern':
 box('Weighted pedestal foot',(0,0,.035),(.62,.50,.07),dark,.02)
 for x in (-.055,.055):box('Folded steel pedestal web',(x,.08,.56),(.025,.17,.99),steel,.008)
 box('Document worktop',(0,0,1.08),(.76,.55,.06),white,.019)
 box('Leather document rest',(-.04,-.015,1.115),(.52,.39,.010),leather,.008)
 box('Oxblood folio cover',(-.05,-.02,1.126),(.43,.32,.014),red,.005)
 pages=box('Bound contract paper',(-.04,-.021,1.142),(.40,.30,.018),ivory,.003)
 paper=texmat('Printed agreement','agreement.png',0);pages.data.materials.append(paper)
 for p in pages.data.polygons:
  if p.normal.z>.9:
   p.material_index=1
   for li in p.loop_indices:
    v=pages.data.vertices[pages.data.loops[li].vertex_index].co;pages.data.uv_layers.active.data[li].uv=(v.x/.4+.5,v.y/.3+.5)
 for y in (-.15,.11):box('Folio stitched seam',(-.05,y,1.134),(.41,.002,.001),brass,.0003)
 cyl('Fountain pen barrel',(.27,-.17,1.122),(.27,.08,1.122),.0065,dark,verts=20)
 cyl('Pen brass cap',(.27,.025,1.122),(.27,.08,1.122),.0072,brass,verts=20)
 for z in (1.134,1.139,1.144):box('Cut paper edge',(-.04,-.173,z),(.398,.001,.001),white,.0002)
elif name=='f4_archive_cabinet':
 box('Archive welded carcass',(0,0,1.05),(.98,.56,2.10),dark,.018)
 for x in (-.49,.49):box('Powdercoat outer panel',(x,0,1.06),(.035,.57,2.08),white,.009)
 for row in range(5):
  z=.25+row*.39
  box('Flush archive drawer',(0,-.294,z),(.93,.034,.36),white,.009)
  box('Label holder recess',(-.22,-.315,z+.05),(.19,.012,.062),dark,.004)
  box('Index card',(-.22,-.323,z+.05),(.163,.002,.038),ivory,.002)
  for j in range(row+1):box('Drawer index bar',(-.281+j*.026,-.325,z+.05),(.010,.001,.024),dark,.001)
  tube('Brushed pull handle',[(-.10,-.32,z-.06),(-.10,-.36,z-.06),(.23,-.36,z-.06),(.23,-.32,z-.06)],.010,steel,10)
  cyl('Drawer lock',(.37,-.32,z+.07),(.37,-.327,z+.07),.016,steel,verts=20)
 for x in (-.38,.38):box('Level foot',(x,0,.025),(.12,.42,.05),rubber,.009)
elif name.startswith('f3_trading_terminal'):
 variant=3*int(name.rsplit('_',1)[1]) if name[-1].isdigit() else 0
 desk(2.8,.85)
 for i in (-1,0,1):monitor(i*.90,.12+abs(i)*.07,1.25,.84,.51,f'market_{(variant+i+1)%6}.png',tableZ=.795)
 keyboard_simple(0,-.25,.795)
 for x in (-1.05,1.05):box('Desk cable grommet',(x,.29,.798),(.09,.05,.009),rubber,.013)
elif name=='upgrade_terminal' or name.startswith('audit_terminal_'):
 box('Weighted service pedestal foot',(0,0,.025),(.52,.46,.05),dark,.018)
 box('Folded service pedestal',(0,.05,.59),(.22,.20,1.14),steel,.018)
 box('Terminal shelf',(0,-.02,1.18),(.61,.39,.035),dark,.012)
 box('Fixed terminal display mount',(0,.085,1.26),(.08,.07,.17),dark,.01)
 monitor(0,.045,1.42,.57,.34,('audit_'+name.rsplit('_',1)[1]+'.png') if name.startswith('audit_') else 'upgrade.png',False)
 box('RFID reader surround',(.20,-.16,1.209),(.09,.10,.018),dark,.007)
 box('RFID reader',(.20,-.16,1.22),(.056,.067,.006),cyan,.004)
 for x in (-.18,.18):cyl('Service fixing',(x,-.15,.048),(x,-.15,.055),.013,steel,verts=16)
elif name=='f2_product_board':
 box('Powdercoat presentation board',(0,0,1.45),(1.6,.045,.94),white,.012)
 board=box('Cork working surface',(0,-.029,1.45),(1.52,.012,.86),ivory,.007)
 front_uv(board,texmat('Sprint workboard','product_board.png',0))
 for x in (-.64,.64):
  box('Presentation board upright',(x,.05,.88),(.035,.035,1.72),steel,.006)
  box('Stable cross foot',(x,.05,.035),(.07,.55,.055),dark,.012)
  for y in (-.17,.25):cyl('Board caster',(x-.045,y,.039),(x+.045,y,.039),.038,rubber,verts=24)
 box('Marker tray',(0,-.063,.956),(1.48,.10,.025),steel,.007)
elif name=='f4_evidence_bench':
 desk(1.8,.72)
 box('Antistatic evidence mat',(0,0,.803),(1.3,.52,.008),leather,.008)
 for i in range(3):
  x=-.47+i*.47;box('Sealed evidence case',(x,.02,.876),(.36,.34,.132),dark,.018)
  box('Case gasket',(x,.02,.945),(.362,.342,.009),rubber,.008)
  box('Reinforced case lid',(x,.02,.963),(.37,.35,.03),dark,.013)
  for xx in (x-.11,x+.11):
   box('Front case latch',(xx,-.165,.941),(.04,.035,.053),steel,.006)
   cyl('Case hinge pin',(xx-.023,.200,.947),(xx+.023,.200,.947),.009,steel,verts=16)
  tube('Folded carrying handle',[(x-.065,-.163,.879),(x-.065,-.205,.879),(x+.065,-.205,.879),(x+.065,-.163,.879)],.008,rubber,8)
  tag=box('Tamper label',(x,-.02,.981),(.15,.16,.003),ivory,.003)
  for j in range(i+1):box('Evidence index',(x-.045+j*.035,-.02,.983),(.015,.07,.001),dark,.001)
  box('Tamper seal',(x+.105,.015,.983),(.025,.25,.004),red,.002)
elif name=='f3_reactor_core':
 # Open containment ring reveals depth; no solid luminous disk.
 for y in (-.10,.10):
  ring('Gunmetal containment cage',(0,y,0),.43,.045,dark)
  ring('Copper coolant manifold',(0,y,0),.36,.018,copper)
  ring('Ceramic carrier ring',(0,y,0),.25,.017,steel)
 for i in range(8):
  a=i*math.tau/8;x=.43*math.cos(a);z=.43*math.sin(a)
  cyl('Titanium structural rib',(x,-.10,z),(x,.10,z),.024,steel,verts=20)
 for i in range(12):
  a=i*math.tau/12;x=.25*math.cos(a);z=.25*math.sin(a)
  cyl('Ceramic heat exchanger rod',(x,-.075,z),(x,.09,z),.025,cyan,verts=16)
 for y in (-.075,-.02,.04,.09):ring('Inner helical coil',(0,y,0),.18,.012,copper)
 cyl('Reactor magnetic spindle',(0,-.06,0),(0,.08,0),.06,steel,verts=24)
 for i in range(8):
  a=i*math.tau/8;c,s=math.cos(a),math.sin(a)
  cyl('Radial carrier spoke',(.06*c,.10,.06*s),(.43*c,.10,.43*s),.012,steel,verts=16)
  cyl('Front cage captive bolt',(.43*c,-.15,.43*s),(.43*c,-.135,.43*s),.016,steel,verts=16)
else:raise ValueError(name)

# Apply manufacturing modifiers, join by material, and verify true closed topology.
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in meshes:
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 for m in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=m.name)
 if not o.data.uv_layers:
  o.data.uv_layers.new(name='UVMap')
  for poly in o.data.polygons:
   for li in poly.loop_indices:
    v=o.data.vertices[o.data.loops[li].vertex_index].co;o.data.uv_layers.active.data[li].uv=(v.x+v.y,v.z+v.y)
bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bm=bmesh.new();bm.from_mesh(o.data);bad=sum(not e.is_manifold for e in bm.edges);bm.free();assert bad==0,(name,bad)
o.data.calc_loop_triangles();tris=len(o.data.loop_triangles)
lo=[min(v.co[k] for v in o.data.vertices) for k in range(3)];hi=[max(v.co[k] for v in o.data.vertices) for k in range(3)]
target=OUT/(name+'.glb');bpy.ops.export_scene.gltf(filepath=str(target),export_format='GLB',use_selection=True,export_apply=True,export_yup=True)
report=dict(name=name,triangles=tris,nonManifoldEdges=bad,uvLayers=len(o.data.uv_layers),materials=len(o.data.materials),boundsBlender=[lo,hi],sha256=hashlib.sha256(target.read_bytes()).hexdigest(),bytes=target.stat().st_size)
(OUT/(name+'.json')).write_text(json.dumps(report,indent=2))
# Render the exact export reimported, so transforms/UV/culling are inspected after serialization.
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(target))
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=12;scene.cycles.use_denoising=True
scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Studio world');scene.world.color=(.20,.20,.20);scene.view_settings.view_transform='AgX'
center=Vector(tuple((lo[i]+hi[i])*.5 for i in range(3)));size=max(hi[i]-lo[i] for i in range(3))
# Tall architecture is inspected frontally; furniture gets a restrained three-quarter angle.
direction=Vector((.45,-1,.40 if size<2.8 else .18)).normalized()
bpy.ops.object.camera_add(location=center+direction*size*2.15);cam=bpy.context.object;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=max(size*1.35,(hi[2]-lo[2])*2.25);scene.camera=cam
for delta,power,area in [((2,-3,4),950,4),((-3,-1,2),650,3),((1,3,3),1050,3)]:
 bpy.ops.object.light_add(type='AREA',location=center+Vector(delta)*max(.5,size*.55));l=bpy.context.object;l.data.energy=power*max(.3,size*.7);l.data.shape='DISK';l.data.size=area*max(.3,size*.5);l.rotation_euler=(center-l.location).to_track_quat('-Z','Y').to_euler()
scene.render.filepath=str(QA/(name+'.png'));bpy.ops.render.render(write_still=True)
print('CAD_READY',json.dumps(report))
