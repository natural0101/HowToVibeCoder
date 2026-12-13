"""Floor 2's distinct 2026 Scandinavian product/HR office, Blender 5.1 CAD kit."""
import os,sys,math,json,random
from pathlib import Path
PROJECT=Path(os.environ.get('VIBECODER_PROJECT',r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity'))
exec(compile((PROJECT/'BuildTools/generate_cad_peripherals.py').read_text(encoding='utf-8').split('SPECS=')[0],str(PROJECT/'BuildTools/generate_cad_peripherals.py'),'exec'))
ROOT=PROJECT
OUT=Path(os.environ.get('FLOOR2_OUT',str(PROJECT/'Assets/Models/Floor2_CAD')));OUT.mkdir(parents=True,exist_ok=True)
QA=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-floor2-cad';QA.mkdir(parents=True,exist_ok=True)
REPORT={}

def materials():
    global oak,white,black,sage,felt,stone,moss,clear,led,metal
    palette()
    oak=mat('Pale European oak',(190,162,117),0,.48)
    white=mat('Warm white mineral plaster',(231,231,218),0,.74)
    black=mat('Black anodized frame',(31,37,39),.72,.35)
    sage=mat('Sage acoustic textile',(119,143,122),0,.83)
    felt=mat('Oat wool upholstery',(178,171,153),0,.9)
    stone=mat('Honed white terrazzo',(211,213,201),0,.47)
    moss=mat('Preserved forest moss',(56,91,36),0,1)
    metal=mat('Satin aluminium',(157,170,174),.85,.3)
    clear=mat('Architectural glass',(195,222,222),0,.13)
    clear.diffuse_color=(.6,.8,.8,.12);clear.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value=.12
    clear.surface_render_method='DITHERED'
    led=mat('Warm white diffuser',(245,242,225),0,.3)
    led.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(1,.93,.78,1)
    led.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=2

def panel():
    box('Mineral wall',(0,0,2.2),(2,.16,4.4),white,.012)
    box('Oak skirting',(0,-.091,.055),(2,.035,.11),oak,.006)
    box('Ceiling reveal',(0,-.088,4.36),(2,.025,.035),black,.004)

def floor():
    box('Terrazzo floor tile',(0,0,-.06),(2,2,.12),stone,.006)

def ceiling():
    box('Acoustic ceiling',(0,0,0),(2,2,.08),white,.008)
    for x in [-.8,.8]:box('Recessed linear diffuser',(x,0,-.042),(.025,1.8,.008),led,.003)

def glazing():
    box('Laminated glass',(0,0,2.2),(3.86,.025,4.24),clear,.006)
    for x in [-1.97,1.97]:box('Facade mullion',(x,0,2.2),(.06,.13,4.4),black,.006)
    # Upper transom underside clears the ceiling soffit at 4.34 m.
    for z,height in [(.03,.06),(4.36,.08)]:box('Facade transom',(0,0,z),(3.88,.13,height),black,.005)

def slats():
    box('Acoustic backing',(0,.035,1.6),(2,.06,3.2),black,.005)
    for i in range(25):box('Oak flute',(-.96+i*.08,-.013,1.6),(.046,.060,3.2),oak,.009)

def mosswall():
    box('Moss tray',(0,0,1.2),(2.0,.11,2.4),black,.008)
    rng=random.Random(222)
    for row in range(18):
        for col in range(15):
            p=(-.93+col*.132+rng.uniform(-.026,.026),-.075, .07+row*.132+rng.uniform(-.025,.025))
            o=ellipsoid('Preserved moss tuft',p,(.10,.055+rng.random()*.025,.10),moss)
            dec=o.modifiers.new('Organic tuft facets','DECIMATE');dec.ratio=.14

def bar():
    box('Oak carcass',(0,0,.49),(3.2,.88,.98),oak,.035)
    box('Terrazzo counter',(0,-.02,1.01),(3.35,1.0,.08),stone,.028)
    box('Recessed black toe kick',(0,0,.065),(3.0,.72,.13),black,.012)
    for i in range(41):box('Fluted front',(-1.54+i*.077,-.455,.54),(.036,.035,.84),oak,.008)
    for x in [-1.3,1.3]:box('Side service panel',(x,.449,.54),(.5,.015,.72),white,.008)

def intake():
    # Swept reception counter, open toward the staff side.
    angles=[math.radians(15+i*150/48) for i in range(49)]
    for i in range(len(angles)-1):
        a,b=angles[i:i+2]
        mid=(a+b)/2;r=1.65
        o=box('Curved oak front',(r*math.cos(mid),-r*math.sin(mid)+.95,.52),(.11,.12,1.04),oak,.014);o.rotation_euler.z=mid-math.pi/2
    pts=[(1.65*math.cos(a),-1.65*math.sin(a)+.95,1.05) for a in angles]
    tube('Continuous solid surface countertop',pts,.13,stone,16)
    for x in [-1.42,1.42]:box('Counter return',(x,.49,.52),(.14,.7,1.04),oak,.015)

def archive():
    # Keep a 1.50 x 2.20 m footprint and the existing station collider. A solid
    # shell would hide the binders from the aisle; the back belongs behind them.
    liner=mat('Archive interior',(63,68,67),.05,.64)
    ink=mat('Deep eucalyptus',(46,77,73),.04,.59)
    rust=mat('Oxblood filing cloth',(135,68,53),0,.68)
    box('Backing',(0,.248,1.10),(1.5,.024,2.2),liner,.004)
    for x in (-.731,.731):
        box('End cheek',(x,-.012,1.10),(.038,.496,2.2),oak,.005)
    box('Recessed toe',(0,.01,.046),(1.424,.39,.092),liner,.004)
    box('Cap',(0,-.012,2.174),(1.424,.496,.052),oak,.005)
    rng=random.Random(938)
    runs=[(ink,ink,sage),(felt,rust,white),(sage,ink,ink),(rust,white,felt),(ink,sage,white)]
    for row in range(5):
        h=.092+row*.411
        box('Shelf',(0,-.012,h+.014),(1.424,.496,.028),oak,.004)
        box('Shelf nosing',(0,-.263,h+.014),(1.42,.006,.02),metal,0)
        x=-.676
        for group,count in enumerate(((5,3,4),(3,5,3),(4,4,5),(6,2,4),(4,5,3))[row]):
            for i in range(count):
                w=.092
                tall=rng.choice((.318,.335,.34))
                front=-.226+rng.uniform(-.011,.012)
                # Round the visible spine only; flat paper labels sit on it.
                spine=box('Lever file',(x+w/2,front+.18,h+.028+tall/2),(w,.36,tall),runs[row][group],.005)
                spine.modifiers[0].segments=1
                box('Index',(x+w/2,front-.0009,h+.028+tall-.082),(.058,.0018,.104),white if runs[row][group]!=white else felt,0)
                box('Tab',(x+w/2,front-.002,h+.028+tall-.061),(.040,.0007,.009),liner,0)
                hole=cyl('Pull',(x+w/2,front,h+.106),(x+w/2,front-.002,h+.106),.013,liner,verts=10)
                hole.modifiers.clear()
                x+=w+.006
            x+=.028
        if row in (1,4):
            for i in range(3):
                box('Folder',(x+.054,-.035,h+.041+i*.026),(.106,.35,.024),(sage,white,ink)[i],.002)

def pod():
    for x in [-1.6,1.6]:
        box('Pod acoustic wall',(x,0,1.35),(.11,2.5,2.7),sage,.02)
        for y in [-1.22,1.22]:box('Pod vertical frame',(x,y,1.35),(.075,.075,2.7),black,.006)
    box('Rear glass',(0,1.22,1.35),(3.12,.025,2.60),clear,.004)
    box('Front left glass',(-1.07,-1.22,1.35),(1.0,.025,2.60),clear,.004)
    box('Front right glass',(1.07,-1.22,1.35),(1.0,.025,2.60),clear,.004)
    box('Pod ceiling',(0,0,2.70),(3.3,2.6,.10),felt,.025)
    box('Interior task light',(0,0,2.64),(1.4,.035,.012),led,.004)

def ringlight():
    ringlightstand();ringlighthead(1.65)

def ringlightstand():
    for i in range(3):
        a=i*math.tau/3
        cyl('Tripod',(0,0,.18),(.30*math.cos(a),.30*math.sin(a),.012),.013,black)
    cyl('Telescopic mast',(0,0,.08),(0,0,1.55),.012,metal)
    box('Mast clutch',(0,0,.95),(.040,.035,.075),black,.008)

def ringlighthead(height=0):
    points=[(.235*math.cos(a),0,height+.235*math.sin(a)) for a in [i*math.tau/64 for i in range(65)]]
    tube('Aluminium ring',points,.023,black,12)
    tube('Opal ring diffuser',[(x,y-.020,z) for x,y,z in points],.013,led,12)
    box('Phone clamp',(0,0,height-.02),(.07,.025,.12),black,.008)

def microwave():
    box('Microwave shell',(0,0,.16),(.57,.40,.32),white,.022)
    box('Smoked glass door',(-.045,-.208,.17),(.40,.020,.245),black,.012)
    box('Door reveal',(-.045,-.221,.17),(.34,.008,.18),glass,.008)
    box('Handle',(.105,-.24,.17),(.018,.04,.16),metal,.006)
    box('Control display',(.223,-.209,.24),(.08,.010,.038),glass,.004)
    cyl('Encoder',(.222,-.21,.12),(.222,-.23,.12),.027,metal,verts=32)

def matcha():
    box('Ceramic service tray',(0,0,.008),(.4,.26,.016),stone,.025)
    for x in [-.12,.12]:
        cyl('Matcha bowl',(x,0,.02),(x,0,.12),.045,sage,r2=.06)
        cyl('Foamed matcha',(x,0,.118),(x,0,.12),.055,moss)
    for i in range(8):cyl('Bamboo whisk',(-.01+i*.003,.065,.016),(-.01+i*.003,.065,.15),.0014,oak,verts=8)

def foosball():
    for x in [-.52,.52]:
        for y in [-.26,.26]:box('Splayed table leg',(x,y,.36),(.08,.08,.72),black,.014)
    box('Solid oak table',(0,0,.79),(1.40,.80,.23),oak,.018)
    box('Recessed pitch',(0,0,.91),(1.25,.65,.012),sage,.008)
    for y in [-.36,.36]:box('Pitch rim',(0,y,.94),(1.4,.04,.12),oak,.009)
    for x in [-.66,.66]:box('Goal end',(x,0,.94),(.04,.76,.12),oak,.009)
    for j in range(8):
        x=-.52+j*.148
        cyl('Player rod',(x,-.54,.99),(x,.54,.99),.009,metal)
        cyl('Rubber handle',(x,-.58 if j%2 else .48,.99),(x,-.48 if j%2 else .58,.99),.022,black)
        for i in range(3):
            y=-.2+i*.2
            box('Table football figure',(x,y,.97),(.045,.037,.13),white if j%2 else black,.010)
    ellipsoid('Match ball',(.2,-.12,.931),(.019,.019,.019),white)

def beanbag():
    # Soft-sided lounge chair. Each ring wraps around the seat pan. Raising the
    # rear and side panels gives the chair one continuous, padded horseshoe rim.
    welt=mat('Flax cord',(182,140,90),0,.87)
    lining=mat('Hearth wool',(191,116,76),0,.96)
    n=96
    def profile(name,rows,cloth):
        vertices=[];faces=[];loops=[]
        for radius,height,raise_by in rows:
            loop=[]
            for i in range(n):
                t=math.tau*i/n
                x,y=math.cos(t),math.sin(t)
                arc=.5+.5*y
                taper=1-.045*y
                # Squared curves, eased corners and a narrow dart at each panel.
                sx=math.copysign(abs(x)**.79,x)
                sy=math.copysign(abs(y)**.79,y)
                dart=.012*max(0,math.cos(12*t))**7
                d=radius*(1-dart+.004*math.sin(5*t+height*4))
                p=(.55*d*sx*taper,.457*d*sy-.025*(1-radius),
                   height+raise_by*(.81*arc+.19*arc**4) + radius*raise_by*.009*math.sin(7*t))
                loop.append(p)
                vertices.append(p)
            loops.append(loop)
        for j in range(len(rows)-1):
            for i in range(n):
                a=j*n+i;b=j*n+(i+1)%n
                faces.append((a,b,b+n,a+n))
        for ring,cap in ((0,-1),(len(rows)-1,1)):
            k=len(vertices)
            vertices.append((0,-.025,rows[ring][1]))
            for i in range(n):
                faces.append((k,ring*n+i,ring*n+(i+cap)%n))
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(vertices,[],faces)
        obj=bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        for face in mesh.polygons:face.use_smooth=True
        finish(obj,name,cloth)
        return loops
    shell=profile('Wool shell',[(.63,.02,0),(.78,.02,0),(.88,.046,0),(.95,.11,.015),
        (.985,.175,.038),(1,.215,.11),(.996,.262,.245),(.972,.29,.377),(.938,.307,.43),
        (.883,.32,.459),(.836,.322,.456),(.78,.309,.431),(.733,.296,.352),
        (.69,.26,.23),(.665,.231,.113),(.64,.212,0),(.4,.212,0)],felt)
    seat=profile('Saddle cushion',[(.48,.20,0),(.665,.22,0),(.703,.265,.025),(.744,.301,.027),
        (.737,.349,.024),(.709,.382,.018),(.662,.408,.014),(.56,.426,.009),
        (.43,.421,.005),(.26,.401,0),(.12,.394,0)],lining)
    for loop in (shell[9],seat[5]):
        tube('Continuous piping',loop+[loop[0]],.006,welt,8)
    for i in range(0,n,12):
        tube('Panel dart',[loop[i] for loop in shell[2:10]],.0028,welt,6)

def hatch():
    for radius,z,thick,m in [(2.1,0,.11,metal),(2.0,-.11,.065,oak),(1.91,-.14,.026,led)]:
        points=[(radius*math.cos(a),radius*math.sin(a),z) for a in [i*math.tau/96 for i in range(97)]]
        tube('Hatch architectural ring',points,thick,m,16)
    for i in range(12):
        a=i*math.tau/12
        box('Radial hatch actuator',(1.8*math.cos(a),1.8*math.sin(a),.06),(.15,.16,.13),black,.02)

def bench():
    for i in range(25):
        a=math.radians(-38+i*76/24);r=5.8
        o=box('Amphitheatre oak slat',(r*math.sin(a),r*math.cos(a)-5.8,.42),(.27,.75,.10),oak,.02);o.rotation_euler.z=-a
        if i%6==0:
            o=box('Bench steel pedestal',(r*math.sin(a),r*math.cos(a)-5.8,.20),(.08,.58,.40),black,.015);o.rotation_euler.z=-a

def hoverchair():
    chair()
    for o in list(bpy.context.scene.objects):
        if any(s in o.name for s in ['five star','caster','Caster','Gas lift','Lift shroud']):bpy.data.objects.remove(o,do_unlink=True)
    cyl('Hover turbine plinth',(0,0,.03),(0,0,.18),.48,black,verts=64)
    cyl('Turbine lip',(0,0,.165),(0,0,.19),.43,metal,verts=64)
    cyl('Magnetic bearing',(0,0,.19),(0,0,.42),.075,metal)
    points=[(.32*math.cos(a),.32*math.sin(a),.195) for a in [i*math.tau/64 for i in range(65)]]
    tube('Hover ion ring',points,.014,led,12)
    for side in [-1,1]:tube('Monitor support arm',[(side*.17,.24,.70),(side*.53,.28,1.1),(side*.88,.12,1.31)],.027,black,12)

def monitor():
    box('Closed display housing',(0,0,0),(.86,.06,.55),black,.015)
    face=box('Integral display front',(0,-.032,0),(.824,.008,.510),white,.006)
    path=QA/'sprint_board.png'
    code="""from PIL import Image,ImageDraw,ImageFont
import sys
im=Image.new('RGB',(1400,850),(24,35,38));d=ImageDraw.Draw(im);font=sys.argv[2]
d.text((55,35),'ПЛАН СПРИНТА / 2026',font=ImageFont.truetype(font,46),fill=(233,239,229))
for i,(title,lines) in enumerate([('БЭКЛОГ',['Интервью','Новый сценарий']),('В РАБОТЕ',['Макет кабинета','Дизайн-система']),('ГОТОВО',['Проверка форм','Экран оплаты'])]):
 x=55+i*450;d.text((x,160),title,font=ImageFont.truetype(font,31),fill=(160,186,165))
 for j,text in enumerate(lines):
  y=240+j*230;d.rounded_rectangle((x,y,x+390,y+180),radius=8,fill=(59,74,75));d.text((x+22,y+35),text,font=ImageFont.truetype(font,29),fill=(228,232,218))
im.save(sys.argv[1])
"""
    subprocess.run(['python','-c',code,str(path),str(ROOT/'Assets/Fonts/Onest-SemiBold.ttf')],check=True)
    screen=mat('Embedded sprint display',(255,255,255),0,.24);p=screen.node_tree.nodes['Principled BSDF'];p.inputs['Emission Strength'].default_value=.65
    tex=screen.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(path));tex.image.pack()
    for slot in ['Base Color','Emission Color']:screen.node_tree.links.new(tex.outputs['Color'],p.inputs[slot])
    face.data.materials.append(screen);uv=face.data.uv_layers.active
    for poly in face.data.polygons:
        if poly.normal.y>-.9:continue
        poly.material_index=1
        for li in poly.loop_indices:
            v=face.data.vertices[face.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/.824+.5,v.z/.510+.5)

def export_cad(name):
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for o in objects:
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        for modifier in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=modifier.name)
        if not o.data.uv_layers:
            bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.01);bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bad=sum(not e.is_manifold for e in bm.edges);bm.to_mesh(o.data);bm.free()
    if bad:raise RuntimeError(name+': nonmanifold '+str(bad))
    path=OUT/(name+'.glb');bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_apply=True)
    o.data.calc_loop_triangles();REPORT[name]={'bytes':path.stat().st_size,'triangles':len(o.data.loop_triangles),'nonManifoldEdges':bad,'uvLayers':len(o.data.uv_layers)}
    if name in ['f2_matcha_bar','f2_foosball','f2_hover_chair','f2_wing_monitor','f2_interview_pod']:
        dims=tuple(o.dimensions);render(name,o,dims)

for name,builder in [('f2_wall_panel',panel),('f2_floor_tile',floor),('f2_ceiling_tile',ceiling),('f2_window_bay',glazing),('f2_oak_slat_panel',slats),('f2_moss_wall',mosswall),('f2_matcha_bar',bar),('f2_intake_desk',intake),('f2_archive_cabinet',archive),('f2_interview_pod',pod),('f2_ring_light',ringlight),('f2_microwave',microwave),('f2_matcha_set',matcha),('f2_foosball',foosball),('f2_beanbag',beanbag),('f2_hatch_ring',hatch),('f2_pitch_bench',bench),('f2_hover_chair',hoverchair),('f2_wing_monitor',monitor)]:
    if os.environ.get('FLOOR2_ONLY') and name not in os.environ['FLOOR2_ONLY'].split(','):continue
    bpy.ops.wm.read_factory_settings(use_empty=True);materials();builder();export_cad(name)
    (QA/'metrics.json').write_text(json.dumps(REPORT,indent=2),encoding='utf-8')
print('FLOOR2_CAD_COMPLETE',len(REPORT))

for name,builder in [('f2_ring_light_stand',ringlightstand),('f2_ring_light_head',ringlighthead)]:
    if os.environ.get('FLOOR2_ONLY') and name not in os.environ['FLOOR2_ONLY'].split(','):continue
    bpy.ops.wm.read_factory_settings(use_empty=True);materials();builder();export_cad(name)
    (QA/'ring_metrics.json').write_text(json.dumps(REPORT,indent=2),encoding='utf-8')
