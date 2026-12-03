"""Office bean-to-cup machine on retained art-deco cabinet. Staging only."""
from pathlib import Path
import bpy,bmesh,math,random,json,hashlib
from mathutils import Vector,Matrix
S=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
source=S.parent/'coffee_materials/prop_coffee_machine.glb'
bpy.ops.import_scene.gltf(filepath=str(source))
cabinet=next(o for o in bpy.context.scene.objects if o.type=='MESH')
cabinet.matrix_world=Matrix.Identity(4)
bm=bmesh.new();bm.from_mesh(cabinet.data)
remaining=set(bm.verts);keep=set()
while remaining:
 first=remaining.pop();component={first};stack=[first]
 while stack:
  for edge in stack.pop().link_edges:
   for v in edge.verts:
    if v in remaining:remaining.remove(v);component.add(v);stack.append(v)
 if min(v.co.z for v in component)<.88 and max(v.co.z for v in component)<=.889:keep.update(component)
bmesh.ops.delete(bm,geom=[v for v in bm.verts if v not in keep],context='VERTS')
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(cabinet.data);bm.free();cabinet.name='RetainedArtDecoCabinet'
parts=[cabinet]
for m in cabinet.data.materials:
 if m.name=='DarkMarble':
  p=m.node_tree.nodes.get('Principled BSDF')
  for link in list(p.inputs['Base Color'].links):m.node_tree.links.remove(link)
  p.inputs['Base Color'].default_value=(.32,.29,.24,1);p.inputs['Roughness'].default_value=.5
def mat(name,color,metal=0,rough=.5,emission=None):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 if emission:p.inputs['Emission Color'].default_value=(*emission,1);p.inputs['Emission Strength'].default_value=.5
 return m
M={'body':mat('Auto_BurgundyEnamel',(.18,.018,.028),0,.45),'black':mat('Auto_Graphite',(.020,.025,.028),0,.55),'chrome':mat('Auto_BrushedSteel',(.5,.53,.55),.9,.35),'brass':mat('Auto_SatinBrass',(.55,.35,.13),.85,.40),'porcelain':mat('Auto_CreamPorcelain',(.83,.78,.67),0,.32),'coffee':mat('Auto_Coffee',(.065,.024,.008),0,.45),'bean':mat('Auto_RoastedBean',(.042,.017,.007),0,.52),'hopper':mat('Auto_SmokedHopper',(.15,.105,.055),0,.38),'display':mat('Auto_DisplayGlass',(.012,.036,.027),0,.3),'lcd':mat('Auto_LCD',(.22,.45,.20),0,.6,(.15,.28,.10))}
M['clear']=mat('Auto_HopperLid',(.32,.27,.20),0,.22);M['clear'].surface_render_method='DITHERED';M['clear'].node_tree.nodes.get('Principled BSDF').inputs['Alpha'].default_value=.18
M['hopper'].surface_render_method='DITHERED';M['hopper'].node_tree.nodes.get('Principled BSDF').inputs['Alpha'].default_value=.32
def finish(o,name,key,bevel=0):
 o.name=name;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 for face in o.data.polygons:face.use_smooth=True
 if bevel:
  mod=o.modifiers.new('Machined edge radius','BEVEL');mod.width=bevel;mod.segments=5;bpy.ops.object.modifier_apply(modifier=mod.name)
  mod=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');mod.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=mod.name)
 o.data.materials.clear();o.data.materials.append(M[key]);parts.append(o);return o
def box(name,p,size,key,bev=.004):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.scale=size;return finish(o,name,key,bev)
def cylinder(name,p,r,depth,key,axis='Z',vertices=48):
 bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=r,depth=depth,location=p);o=bpy.context.object
 if axis=='Y':o.rotation_euler.x=math.pi/2
 bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
 for f in o.data.polygons:f.use_smooth=len(f.vertices)==4
 return finish(o,name,key,min(.0015,r*.1))
def curve(name,pts,r,key,cyclic=False):
 cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.resolution_u=12;cu.bevel_depth=r;cu.bevel_resolution=2;cu.use_fill_caps=True;sp=cu.splines.new('POLY');sp.points.add(len(pts)-1)
 for p,co in zip(sp.points,pts):p.co=(*co,1)
 sp.use_cyclic_u=cyclic;o=bpy.data.objects.new(name,cu);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.convert(target='MESH');return finish(bpy.context.object,name,key)
def lathe(name,xy,profile,key):
 if profile[-1]!=profile[0]:profile=profile+[profile[0]]
 n=48;verts=[(xy[0]+r*math.cos(math.tau*i/n),xy[1]+r*math.sin(math.tau*i/n),z) for r,z in profile for i in range(n)];faces=[]
 for j in range(len(profile)-1):
  for i in range(n):a=j*n+i;b=j*n+(i+1)%n;faces.append((a,b,b+n,a+n))
 me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001);bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000001);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True)
 for f in me.polygons:f.use_smooth=True
 return finish(o,name,key)
cx=.055
# Real U-shaped dispensing bay, not a hollow-looking texture on a closed box.
box('RearGrinderAndBrewHousing',(cx,.103,1.105),(.50,.225,.422),'body',.024)
for sg in [-1,1]:
 box('SideColumn_'+str(sg),(cx+sg*.218,-.080,1.102),(.066,.205,.415),'body',.017)
 box('SideAccessPanel_'+str(sg),(cx+sg*.251,-.020,1.104),(.006,.29,.34),'black',.002)
box('ControlBridge',(cx,-.105,1.242),(.49,.19,.132),'body',.019)
box('BrewBayBack',(cx,-.019,1.082),(.369,.018,.258),'black',.008)
box('MachineBase',(cx,-.055,.918),(.505,.425,.055),'black',.014)
box('GroundsDrawer',(cx+.13,-.271,.918),(.165,.013,.037),'body',.005)
box('GroundsDrawerPull',(cx+.13,-.281,.922),(.076,.007,.006),'chrome',.002)
box('DripTray',(cx,-.193,.948),(.36,.185,.021),'chrome',.009)
box('DripTrayWell',(cx,-.194,.960),(.328,.155,.006),'black',.005)
for i in range(17):box('DripGrille_'+str(i),(cx-.15+i*.0187,-.193,.965),(.006,.144,.006),'chrome',.002)
# Sliding dual spout and its visible height rail.
box('SpoutHeightRail',(cx,-.057,1.136),(.042,.019,.145),'chrome',.004)
box('SlidingCoffeeOutlet',(cx,-.148,1.162),(.126,.128,.071),'black',.012)
box('OutletFace',(cx,-.215,1.164),(.116,.011,.055),'chrome',.006)
for sg in [-1,1]:
 cylinder('TwinSpout_'+str(sg),(cx+sg*.031,-.186,1.120),.010,.041,'chrome')
 cylinder('SpoutBore_'+str(sg),(cx+sg*.031,-.186,1.098),.007,.003,'black')
# Recessed green display and physical one-touch drink selectors.
box('DisplayBezel',(cx,-.205,1.271),(.192,.018,.049),'black',.008)
box('RecessedDisplayGlass',(cx,-.215,1.272),(.167,.005,.029),'display',.003)
def text(label,p,size,key):
 cu=bpy.data.curves.new(label,'FONT');cu.body=label;cu.size=size;cu.align_x='CENTER';cu.align_y='CENTER';cu.extrude=.0003
 cu.font=bpy.data.fonts.load('C:/Windows/Fonts/arial.ttf')
 o=bpy.data.objects.new(label,cu);bpy.context.collection.objects.link(o);o.location=p;o.rotation_euler=(math.pi/2,0,0);bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.ops.object.convert(target='MESH');return finish(bpy.context.object,'Display_'+label,key)
text('ГОТОВ',(cx,-.219,1.272),.018,'lcd')
for i,x in enumerate([cx-.137,cx,cx+.137]):
 box('DrinkSelector_'+str(i),(x,-.207,1.218),(.097,.024,.040),'black',.009)
 # Raised cup silhouettes: espresso, long coffee, two servings. No flat decals.
 copies=2 if i==2 else 1
 for q in range(copies):
  xx=x+(q-.5)*.032 if copies==2 else x
  h=.014 if i==0 else .020;w=.019 if copies==2 else .025
  curve('CupIcon',[(xx-w/2,-.221,1.224),(xx-w*.34,-.221,1.224-h),(xx+w*.34,-.221,1.224-h),(xx+w/2,-.221,1.224)],.0012,'porcelain')
  curve('CupIconHandle',[(xx+w/2,-.221,1.221),(xx+w*.8,-.221,1.221),(xx+w*.8,-.221,1.215),(xx+w*.4,-.221,1.215)],.001,'porcelain')
 cylinder('SelectorStatus_'+str(i),(x+.034,-.221,1.228),.0025,.001,'lcd',axis='Y',vertices=20)
# Integrated top hopper, exposed bean bed under a shallow protective lid.
lathe('IntegratedBeanHopper',(cx-.075,.073),[(.077,1.304),(.089,1.326),(.092,1.375),(.086,1.378),(.082,1.331),(.072,1.308)],'hopper')
cylinder('BeanBed',(cx-.075,.073,1.330),.078,.043,'bean')
random.seed(90)
for i in range(48):
 a=random.uniform(0,math.tau);r=math.sqrt(random.random())*.075
 bpy.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=8,radius=1,location=(cx-.075+r*math.cos(a),.073+r*math.sin(a),1.354+random.uniform(-.005,.005)))
 o=bpy.context.object;o.scale=(.008,.005,.004);o.rotation_euler.z=random.uniform(0,math.pi);finish(o,'CoffeeBean_'+str(i),'bean')
lathe('HopperLidRim',(cx-.075,.073),[(.088,1.378),(.094,1.378),(.094,1.384),(.088,1.384),(.088,1.378)],'black')
cylinder('ClearHopperLid',(cx-.075,.073,1.382),.089,.004,'clear')
box('WaterTankLid',(cx+.141,.074,1.316),(.112,.21,.019),'black',.008)
box('WaterTankPull',(cx+.141,.075,1.329),(.045,.018,.010),'chrome',.004)
# Compact side vents and rear service panel.
for k in range(8):box('CoolingSlot_'+str(k),(cx+.254,.090,1.000+k*.014),(.003,.084,.004),'black',.001)
box('RearServicePanel',(cx,.219,1.096),(.37,.009,.29),'black',.008)
for x in [cx-.16,cx+.16]:
 for z in [.977,1.216]:cylinder('ServiceScrew',(x,.226,z),.004,.003,'chrome',axis='Y',vertices=24)
# Porcelain cup naturally placed below both nozzles, plus a small reserve stack.
def cup(name,x,y,z):
 lathe(name,(x,y),[(.018,z),(.026,z+.004),(.033,z+.058),(.031,z+.061),(.028,z+.056),(.022,z+.009),(.018,z+.009)],'porcelain')
 curve(name+'Handle',[(x+.031+math.cos(a)*.016,y,z+.035+math.sin(a)*.019) for a in [math.pi/2-j*math.pi/20 for j in range(21)]],.004,'porcelain')
 lathe(name+'Saucer',(x,y),[(0,z-.004),(.037,z-.004),(.047,z-.001),(.047,z+.002),(.034,z+.001),(0,z+.001)],'porcelain')
cup('DispensedCup',cx,-.187,.969)
cylinder('CoffeeSurface',(cx,-.187,1.021),.028,.002,'coffee')
cup('ReserveCup',-.315,.0,.894)
# Export one static mesh, preserve the cabinet's original ground pivot.
for ob in parts[1:]:
 for srcattr in cabinet.data.color_attributes:
  attr=ob.data.color_attributes.get(srcattr.name) or ob.data.color_attributes.new(srcattr.name,srcattr.data_type,srcattr.domain)
  attr.data.foreach_set('color',[1.0]*(len(attr.data)*4))
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=cabinet;bpy.ops.object.join();o=bpy.context.object;o.name='OfficeBeanToCupStation'
# Cabinet UVs remain intact; new CAD surfaces use uniform PBR factors.
bpy.ops.wm.save_as_mainfile(filepath=str(S/'OfficeBeanToCup.blend'))
dest=S/'prop_coffee_machine.glb';bpy.ops.export_scene.gltf(filepath=str(dest),export_format='GLB',use_selection=True,export_yup=True)
report={'sourceCabinet':str(source),'stagedSha256':hashlib.sha256(dest.read_bytes()).hexdigest(),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'bounds':[[min(v.co[k] for v in o.data.vertices) for k in range(3)],[max(v.co[k] for v in o.data.vertices) for k in range(3)]],'design':'Integrated bean-to-cup grinder, drink selectors, dual adjustable nozzle, grounds drawer, drip tray. No portafilters or steam levers.'}
(S/'audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
