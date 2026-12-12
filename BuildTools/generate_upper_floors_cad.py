"""Distinct Floor 3 fintech and Floor 4 security CAD. Closed meshes, PBR, embedded screen UVs."""
import os,math,json,random,subprocess
from pathlib import Path
PROJECT=Path(os.environ.get('VIBECODER_PROJECT',r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity'))
exec(compile((PROJECT/'BuildTools/generate_cad_peripherals.py').read_text(encoding='utf-8').split('SPECS=')[0],str(PROJECT/'BuildTools/generate_cad_peripherals.py'),'exec'))
ROOT=PROJECT
STAGE=Path(os.environ.get('UPPER_OUT',r'D:\Codex\2026-11-30\x20\work\staging\Assets\Models'))
QA=Path(os.environ.get('UPPER_QA',Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-upper-cad'));QA.mkdir(parents=True,exist_ok=True)
REPORT={}
TEX=STAGE.parent/'Textures'/'Upper';TEX.mkdir(parents=True,exist_ok=True)

def floormaterial(floor):
    # Mipmapped albedo carries service joints. No millimetre strips over a coplanar deck.
    path=TEX/('f%d_floor.png'%floor)
    code='''from PIL import Image,ImageDraw
import sys,random
path,floor=sys.argv[1:];floor=int(floor);n=1024
im=Image.new('RGB',(n,n),(43,49,53));d=ImageDraw.Draw(im)
d.rectangle((0,0,n-1,n-1),outline=(36,42,46),width=2)
if floor==3:
 for x in [round(.03*n),round(.97*n)]:d.rectangle((x-3,18,x+3,n-18),fill=(29,34,38))
else:
 x=round(.075*n);d.rectangle((x-6,20,x+6,n-20),fill=(215,227,233))
im.save(path)
'''
    subprocess.run(['python','-c',code,str(path),str(floor)],check=True)
    m=mat('Graphite service deck %d'%floor,(255,255,255),.08,.64)
    tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(path));tex.image.pack()
    m.node_tree.links.new(tex.outputs['Color'],m.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
    return m

def flooruv(o):
    uv=o.data.uv_layers.active
    for poly in o.data.polygons:
        for li in poly.loop_indices:
            v=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/2+.5,v.y/2+.5)

def materials():
    global graphite,white,copper,metal,clear,cyan,amber,red,black,rubber
    palette()
    graphite=mat('Graphite basalt',(43,49,53),.12,.43)
    white=mat('Ceramic security cladding',(215,227,233),.05,.34)
    copper=mat('Braided copper coolant circuit',(172,98,57),.88,.28)
    metal=mat('Brushed titanium',(111,129,138),.84,.32)
    black=mat('Gunmetal anodized',(22,27,32),.7,.3)
    clear=mat('Laminated safety glass',(186,217,225),0,.1)
    clear.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value=.10;clear.surface_render_method='DITHERED'
    cyan=emissive('Cryogenic status',(69,210,212),2.1)
    amber=emissive('GPU heat',(248,147,51),2.5)
    red=emissive('Security interlock',(255,36,45),2.4)

def emissive(name,color,strength):
    m=mat(name,color,0,.24);p=m.node_tree.nodes['Principled BSDF'];p.inputs['Emission Color'].default_value=p.inputs['Base Color'].default_value;p.inputs['Emission Strength'].default_value=strength;return m

def ring(name,center,radius,thickness,material,plane='XY',segments=40):
    points=[]
    for i in range(segments+1):
        a=i*math.tau/segments;c,s=radius*math.cos(a),radius*math.sin(a)
        points.append(tuple(center[j]+((c,s,0) if plane=='XY' else (c,0,s))[j] for j in range(3)))
    return tube(name,points,thickness,material,10)

def imageface(o,material_name,title,mode,w,h):
    target=QA/(material_name+'.png')
    code='''from PIL import Image,ImageDraw,ImageFont
import sys,random,math
path,font,title,mode=sys.argv[1:];im=Image.new('RGB',(1400,800),(11,24,31));d=ImageDraw.Draw(im)
f=lambda s:ImageFont.truetype(font,s)
d.text((55,35),title,font=f(46),fill=(209,235,237));d.line((55,113,1345,113),fill=(51,84,92),width=2)
if mode=='market':
 d.text((55,145),'TOKEN / USD     1.2847     +12.4%',font=f(34),fill=(76,214,177))
 for x in range(65,1340,110):d.line((x,220,x,660),fill=(22,51,60),width=1)
 for y in range(220,670,85):d.line((55,y,1340,y),fill=(22,51,60),width=1)
 rng=random.Random(44);value=535
 for i in range(52):
  x=65+i*24;old=value;value=max(260,min(620,value+rng.randint(-48,40)));c=(44,207,167) if value<old else (238,91,99)
  d.line((x,min(value,old)-17,x,max(value,old)+22),fill=c,width=2);d.rectangle((x-6,min(old,value),x+6,max(old,value)+3),fill=c)
 d.text((55,710),'ЭНТРОПИК / РЫНОЧНАЯ ЛИНИЯ 03',font=f(27),fill=(125,157,166))
elif mode=='polygraph':
 for j,c in enumerate([(65,211,198),(222,174,79),(125,163,232)]):
  y=240+j*150;pts=[(60+i,y+math.sin(i*.039+j)*22+math.sin(i*.13)*8) for i in range(1270)];d.line(pts,fill=c,width=3)
 d.text((55,710),'СЕССИЯ 04 / ПРОВЕРКА СОГЛАСИЯ',font=f(27),fill=(125,157,166))
else:
 for j,t in enumerate(['ИДЕНТИФИКАЦИЯ','ДОПУСК / УРОВЕНЬ 04','ПРИЛОЖИТЕ ЛАДОНЬ']):d.text((70,210+j*145),t,font=f(40),fill=(181,220,229))
im.save(path)
'''
    subprocess.run(['python','-c',code,str(target),str(PROJECT/'Assets/Fonts/Onest-SemiBold.ttf'),title,mode],check=True)
    m=mat(material_name,(255,255,255),0,.22);p=m.node_tree.nodes['Principled BSDF'];p.inputs['Emission Strength'].default_value=.8
    tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(target));tex.image.pack()
    for slot in ['Base Color','Emission Color']:m.node_tree.links.new(tex.outputs['Color'],p.inputs[slot])
    o.data.materials.append(m);uv=o.data.uv_layers.active
    for poly in o.data.polygons:
        if poly.normal.y>-.9:continue
        poly.material_index=1
        for li in poly.loop_indices:
            v=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/w+.5,v.z/h+.5)

def f3floor():
    flooruv(box('Graphite raised floor',(0,0,-.10),(2,2,.20),floormaterial(3),0))

def f3wall():
    box('Dark structural wall',(0,0,2.4),(4,.20,4.8),graphite,.018)
    for z in [.10,4.7]:box('Brushed service reveal',(0,-.11,z),(3.96,.025,.028),metal,.004)

def cage():
    box('Armoured glass',(0,0,1.5),(2.87,.025,2.95),clear,.006)
    for x in [-1.47,1.47]:box('Cage post',(x,0,1.5),(.06,.13,3),black,.005)
    for z in [.025,2.975]:box('Cage crossbar',(0,0,z),(2.88,.13,.05),black,.004)
    for x in [-1.35,1.35]:box('Server safety marker',(x,-.074,1.45),(.012,.008,.32),cyan,.002)

def gpu():
    for x in [-.49,.49]:
        for y in [-.43,.43]:box('Rack upright',(x,y,1.1),(.055,.055,2.2),black,.006)
    for z in [.035,2.165]:box('Rack chassis',(0,0,z),(1.04,.94,.07),metal,.012)
    for row in range(6):
        z=.23+row*.31
        box('GPU sled',(0,0,z),(.91,.82,.055),black,.007)
        box('GPU cooler array',(0,-.26,z+.115),(.85,.24,.20),metal,.008)
        for x in [-.23,.23]:
            cyl('Fan well',(x,-.395,z+.115),(x,-.415,z+.115),.086,black,verts=32)
            ring('Heated fan ring',(x,-.421,z+.115),.078,.005,amber,'XZ',28)
            for k in range(7):
                a=k*math.tau/7
                blade=box('Impeller blade',(x+.043*math.cos(a),-.426,z+.115+.043*math.sin(a)),(.052,.008,.016),black,.003);blade.rotation_euler.y=-a+.6
        tube('GPU coolant return',[(-.37,.1,z+.13),(-.42,.26,z+.13),(.36,.26,z+.13)],.013,copper,10)
    for side in [-1,1]:cyl('Coolant manifold',(side*.39,.36,.15),(side*.39,.36,2.05),.026,copper)
    box('GPU status rail',(.48,-.47,1.1),(.012,.015,1.9),amber,.002)

def coolant():
    cyl('Vacuum cryo vessel',(0,0,.15),(0,0,1.85),.40,metal,verts=48)
    for z in [.18,1.82]:ring('Vessel protective hoop',(0,0,z),.415,.028,black)
    for x in [-.28,.28]:box('Tank foot',(x,0,.09),(.12,.62,.18),black,.015)
    box('Tank status window',(0,-.405,1.05),(.10,.024,1.1),cyan,.012)
    tube('Insulated return',[(.35,0,1.65),(.65,0,1.65),(.65,0,.35),(.85,0,.35)],.055,copper,16)
    cyl('Outlet',(0,0,1.85),(0,0,2.02),.12,metal)

def valvebody():
    tube('Cryogenic feed',[(-.7,0,.12),(-.45,0,.12),(-.45,0,1),(.45,0,1),(.45,0,.12),(.7,0,.12)],.055,copper,16)
    for x in [-.30,.30]:cyl('Bolted pipe flange',(x-.04,0,1),(x+.04,0,1),.115,metal,verts=32)
    box('Valve body',(0,0,1),(.23,.18,.19),metal,.035)
    cyl('Valve spindle',(0,-.08,1),(0,-.28,1),.035,metal)
    for x in [-.45,.45]:box('Pipe anchor',(x,0,.04),(.22,.32,.08),black,.009)

def valvewheel():
    ring('Cryo valve handwheel',(0,0,0),.205,.019,cyan,'XZ',48)
    for i in range(4):
        a=i*math.tau/4;cyl('Handwheel spoke',(0,0,0),(.19*math.cos(a),0,.19*math.sin(a)),.009,metal)
    cyl('Handwheel hub',(0,.015,0),(0,-.025,0),.05,metal)

def pipe():
    for x in [-.22,.22]:
        cyl('Copper trunk',(x,0,.21),(x,4,.21),.055,copper,verts=24)
        for y in [.2,2,3.8]:ring('Trunk collar',(x,y,.21),.068,.011,metal,'XZ',24)
    for y in [.3,2,3.7]:box('Pipe saddle',(0,y,.10),(.72,.12,.20),black,.01)

def terminal():
    for x in [-1.2,1.2]:box('Trading desk plinth',(x,0,.39),(.10,.65,.78),black,.01)
    box('Trading desk',(0,0,.81),(2.8,.85,.10),graphite,.035)
    for i in [-1,0,1]:
        x=i*.89;y=abs(i)*.08
        face=box('Market display',(x,y,1.25),(.86,.06,.55),black,.012)
        imageface(face,'Exchange candle display','ЭНТРОПИК / КУРС','market',.86,.55)
        cyl('Display arm',(x,y,.86),(x,y,1.17),.025,metal)
    box('Input surface',(0,-.25,.875),(.52,.19,.025),black,.008)

def fuse():
    cyl('Ceramic GPU fuse',(0,0,0),(0,0,.18),.045,white,verts=24)
    for z in [.015,.165]:cyl('Fuse ferrule',(0,0,z-.015),(0,0,z+.015),.047,copper)
    box('Fuse inspection strip',(0,-.044,.09),(.015,.006,.09),cyan,.002)

def reactorcore():
    cyl('Exposed cryogenic core',(0,.10,0),(0,-.10,0),.38,cyan,verts=48)
    for y in [-.12,.12]:ring('Core copper containment',(0,y,0),.43,.045,copper,'XZ',48)
    for i in range(8):
        a=i*math.tau/8;x=.43*math.cos(a);z=.43*math.sin(a)
        cyl('Core containment rib',(x,-.12,z),(x,.12,z),.024,metal)

def livecable():
    tube('Insulated live power cable',[(-1.5,0,.025),(-.8,.12,.028),(-.3,-.13,.027),(.3,.08,.026),(.9,-.08,.025),(1.4,0,.026)],.024,rubber,12)
    for x in [-1.52,1.42]:
        for i in range(5):cyl('Exposed copper strand',(x,0,.027),(x+(-.16 if x<0 else .16),i*.008-.016,.030),.0035,copper,verts=8)

def power():
    box('Power distribution cabinet',(0,0,1),(.85,.35,2),black,.025)
    # A freestanding power island is seen from both sides of the trading floor.
    skin=mat('Satin anodised cabinet shell',(98,112,118),.32,.42)
    box('Ventilated access cover',(0,.178,1.04),(.79,.019,1.82),skin,.009)
    box('Status recess',(0,.189,1.56),(.735,.012,.175),black,.004)
    box('Amber status',(.18,.197,1.56),(.25,.008,.024),amber,.002)
    for x in (-.185,-.237,-.289):
        box('Witness light',(x,.197,1.56),(.022,.008,.024),cyan,.002)
    for row in range(8):
        for x in (-.175,.175):
            box('Louvred return',(x,.188,.31+row*.046),(.29,.012,.021),black,.003)
    for x in (-.352,.352):
        for z in (.19,1.02,1.896):
            box('Retainer',(x,.188,z),(.028,.01,.028),metal,.005)
    box('Service panel',(0,-.19,1),(.77,.025,1.78),metal,.015)
    for row in range(3):
        for col in range(3):box('Circuit breaker',(-.22+col*.22,-.225,.55+row*.31),(.13,.045,.20),black,.008)
    box('Isolator handle',(.24,-.26,1.65),(.12,.10,.25),red,.018)
    box('Load status bar',(-.16,-.211,1.72),(.37,.008,.035),cyan,.004)

def pitrim():
    for r in [3.7,3.9]:ring('Service pit edge',(0,0,0),r,.055,metal,segments=96)
    for i in range(24):
        a=i*math.tau/24
        slat=box('Pit rim tread',(3.8*math.cos(a),3.8*math.sin(a),.018),(.25,.20,.035),black,.006);slat.rotation_euler.z=a

def f4floor():
    flooruv(box('Resin security floor',(0,0,-.08),(2,2,.16),floormaterial(4),0))

def f4wall():
    # Replacement cassettes and real edge closures; preserve old collision envelope exactly.
    def _cassette_box(name,center,size,material,bevel=.004):
        o=box(name,center,size,material,bevel)
        for modifier in o.modifiers:
            if modifier.type=='BEVEL':modifier.segments=2
        return o
    backing=black # Preserve the exact material slot expected by DepartmentWallMaterialBuilder.
    panel=mat('Security cassette powdercoat',(178,190,196),.08,.60)
    edge=mat('Security folded edge metal',(91,105,114),.65,.42)
    # Substrate ends inside closure profiles: never overlap visible coplanar end/top faces.
    _cassette_box('Structural security wall',(0,0,2.3675),(3.964,.16,4.735),backing,.01)
    # 1m-wide replaceable cassettes on BOTH sides: no exposed blank back of corridor partitions.
    # 18mm vertical /20mm horizontal recessed fixing joints. No applied decals or decorative greebles.
    for side in [-1,1]:
        depth=.08 if side<0 else .02;center=-.12 if side<0 else .09
        for col,x in enumerate([-1.485,-.495,.495,1.485]):
            for row,z in enumerate([.7975,1.9225,3.0475,4.1725]):
                _cassette_box('Security removable cassette %d %d %d'%(side,col,row),(x,center,z),(.972,depth,1.105),panel,.004)
    # Wrapped end profiles make the partition thickness and finished top legible.
    for side in [-1,1]:
        _cassette_box('Security end closure',(side*1.991,-.04875,2.4),(.018,.2975,4.8),edge,.003)
    # Exact old envelope: X +/-2, Z0..4.8, depth -0.1975..+0.1 in Blender coordinates.
    _cassette_box('Security front plinth',(0,-.13875,.1075),(3.964,.1175,.215),edge,.004)
    _cassette_box('Security rear plinth',(0,.09,.1075),(3.964,.02,.215),edge,.004)
    _cassette_box('Security top closure',(0,-.04875,4.7675),(3.964,.2975,.065),edge,.004)

def rib():
    """Folded gate with mitred joints. Preserve the 4.10 m clear span and 300 mm depth."""
    # The five service shells meet on angle bisectors, not overlapping rotated boxes.
    # An inner solid core carries both faceplates and is exposed only in the expansion joints.
    path=[Vector((x,h)) for x,h in [(-2.2,0),(-2.2,3.6),(-1.6,4.3),(1.6,4.3),(2.2,3.6),(2.2,0)]]
    direction=[(q-p).normalized() for p,q in zip(path,path[1:])]
    normal=[Vector((d.y,-d.x)) for d in direction]
    mitres=[normal[0]]
    for a,b in zip(normal,normal[1:]):
        bisector=(a+b).normalized()
        mitres.append(bisector/bisector.dot(a))
    mitres.append(normal[-1])
    def extrusion(label,i,lo,hi,y0,y1,finish_mat,radius,start=.006,end=.006):
        points=[]
        for j,gap in [(i,start),(i+1,-end)]:
            for offset,depth in [(lo,y0),(hi,y0),(hi,y1),(lo,y1)]:
                p=path[j]+direction[i]*gap+mitres[j]*offset
                points.append((p.x,depth,p.y))
        faces=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
        mesh=bpy.data.meshes.new(label);mesh.from_pydata(points,[],faces);mesh.update()
        bm=bmesh.new();bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
        obj=bpy.data.objects.new(label,mesh);bpy.context.collection.objects.link(obj)
        finish(obj,label,finish_mat,radius)
        for mod in obj.modifiers:
            if mod.type=='BEVEL':mod.segments=2
    ceramic=mat('Porcelain coated scanner fascia',(211,215,213),.13,.37)
    satin=mat('Champagne titanium shoulder',(161,151,130),.66,.35)
    screen=mat('Black optical liner',(28,39,45),.22,.19)
    opal=emissive('Opal guide diffuser',(143,239,229),1.2)
    for i in range(5):
        bottom=.32 if i==0 else .006
        top=.32 if i==4 else .006
        extrusion('Continuous folded spine',i,-.136,.135,-.119,.119,dark,.004,.00025,.00025)
        extrusion('Titanium corner protector',i,-.148,-.127,-.127,.127,satin,.004,bottom,top)
        extrusion('Glazed inner return',i,.124,.148,-.140,.140,screen,.004,bottom,top)
        for side in (-1,1):
            def cover(name,lo,hi,y0,y1,m,r):
                extrusion(name,i,lo,hi,min(y0*side,y1*side),max(y0*side,y1*side),m,r,bottom,top)
            cover('Formed ceramic panel',-.146,.056,.117,.15,ceramic,.008)
            cover('Recessed lamp housing',.057,.132,.115,.128,black,.003)
            cover('Frosted light guide',.077,.106,.127,.144,opal,.004)
            cover('Inboard bead',.124,.148,.137,.15,metal,.003)
    for side in (-1,1):
        x=side*2.2
        box('Bolted floor socket',(x,0,.142),(.30,.292,.284),dark,.016)
        box('Socket reveal',(x,0,.297),(.294,.294,.026),satin,.005)
        # A replaceable flush access cover integrated into the protective boot, front and rear.
        for face in (-1,1):
            box('Service plate',(x,face*.147,.133),(.199,.006,.149),metal,.0008)
            for dx in (-.078,.078):
                cyl('Captive fastener',(x+dx,face*.148,.175),(x+dx,face*.151,.175),.008,black,verts=12)

def passagecove():
    """One modular 4 m luminaire; local -Y is the exposed face, Z=0 is the wall cap."""
    satin=mat('Satin folded light hood',(151,157,154),.49,.38)
    diffuser=emissive('Passage indirect diffuser',(255,236,205),1.55)
    box('Wall fixing channel',(0,-.041,-.168),(3.984,.082,.336),dark,.009)
    box('Ceiling return lip',(0,-.213,-.032),(3.984,.38,.064),metal,.011)
    box('Continuous folded nose',(0,-.396,-.137),(3.984,.074,.266),satin,.013)
    box('Recessed dark reveal',(0,-.391,-.282),(3.964,.066,.025),black,.004)
    box('Lower wall return',(0,-.061,-.319),(3.986,.118,.043),satin,.006)
    box('Reflector bed',(0,-.221,-.101),(3.94,.286,.095),steel,.008)
    box('Frosted downward aperture',(0,-.241,-.158),(3.792,.152,.029),diffuser,.009)
    for side in (-1,1):
        box('End cap',(side*1.966,-.219,-.159),(.038,.338,.202),metal,.006)

def passage_sign(kind):
    """Raised opal wayfinding on anodized carriers. Front is -Y, local origin sits on the wall."""
    enamel=mat('Abyss enamel',(19,40,47),.24,.39)
    edge=mat('Sign satin aluminium',(163,174,178),.72,.35)
    frost=emissive('Wayfinding opal acrylic',(199,237,233),.92)
    direction=emissive('Wayfinding bone acrylic',(247,226,194),.9)
    arrow={'bio':1,'pulse':-1,'audit':-1,'camera':0}[kind]
    width=1.72 if arrow else 1.06
    for z in (-.31,.31):
        box('Rear cleat',(0,-.021,z),(width-.19,.046,.054),dark,.005)
    box('Anodized carrier',(0,-.060,0),(width,.042,1.02),edge,.012)
    box('Enamel face',(0,-.086,0),(width-.042,.017,.978),enamel,.005)

    # Convex strokes sit proud of the enamel with their rear edges seated in the panel.
    def stroke(points,r=.021,closed=False,m=frost):
        if kind in ('pulse','camera'):
            # Sharp changes in direction need flat-cut mitres, not the frame transport
            # used for curved tubes. Keep the two sides equally far from each segment.
            points=[Vector((x-arrow*.29,y)) for x,y in points]
            ends=points[1:]+([points[0]] if closed else [])
            normals=[Vector((b.y-a.y,a.x-b.x)).normalized() for a,b in zip(points,ends)]
            vertices=[];faces=[]
            for i,p in enumerate(points):
                last=normals[i-1] if i or closed else normals[0]
                current=normals[min(i,len(normals)-1)]
                v=(last+current).normalized()
                v*=r/max(.52,v.dot(current))
                for q,y in [(p-v,-.091),(p+v,-.091),(p+v,-.119),(p-v,-.119)]:
                    vertices.append((q.x,y,q.y))
            for i in range(len(normals)):
                a=i*4;b=(i+1)%len(points)*4
                for j in range(4):faces.append((a+j,a+(j+1)%4,b+(j+1)%4,b+j))
            if not closed:
                v=len(vertices);faces.extend([(3,2,1,0),(v-4,v-3,v-2,v-1)])
            mesh=bpy.data.meshes.new('Routed opal');mesh.from_pydata(vertices,[],faces);mesh.update()
            bm=bmesh.new();bm.from_mesh(mesh)
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
            obj=bpy.data.objects.new('Routed opal',mesh);bpy.context.collection.objects.link(obj)
            # The pulse has two acute returns. Milling a radius there folds the inner faces;
            # leave those laser-cut profiles sharp and bevel only the camera outline.
            finish(obj,'Precision acrylic',m,0 if kind=='pulse' else .003)
            return
        points=[(x-arrow*.29,-.098,y) for x,y in points]
        if closed:points.append(points[0])
        tube('Raised routed acrylic',points,r,m,10)

    if arrow:
        # A continuous arrow with a machined triangular head, kept separate from the icon.
        def point(x,z):return (arrow*(.466+x),-.105,z)
        box('Direction stem',point(-.048,0),(.39,.026,.067),direction,.007)
        for side in (-1,1):
            o=box('Direction head',point(.118,side*.091),(.271,.026,.067),direction,.007)
            o.rotation_euler.y=side*arrow*math.pi/4
    if kind=='bio':
        # Nested, open papillary ridges with staggered cuts. No font or flat illustrated decal.
        for i in range(4):
            radius=.307-.075*i
            arc=[(radius*math.cos(a),.024+radius*math.sin(a))
                 for a in [math.pi*j/22 for j in range(23)]]
            a,b=arc[0],arc[-1]
            start=[(a[0]-.048,-.316), (a[0]-.019,-.236), (a[0]-.004,-.114)]
            end=[(b[0]+.006,-.104),(b[0]+.036,-.205),(b[0]+.091,-.287)]
            if i==0:stroke(start[2:]+arc[0:15]);stroke(arc[17:]+end[:1])
            elif i==1:stroke(start[1:]+arc+end[:2])
            elif i==2:stroke(start+arc+end)
            else:stroke(start[1:]+arc+end)
        stroke([(0,.005),(.002,-.107),(.022,-.216),(.063,-.32)])
    elif kind=='pulse':
        stroke([(-.37,.004),(-.23,.004),(-.168,.109),(-.092,-.088),
                (.001,.324),(.089,-.296),(.166,.003),(.357,.003)],.028)
    elif kind=='audit':
        stroke([(0,.341),(.288,.226),(.283,.01),(.261,-.094),(.209,-.187),
                (.128,-.262),(0,-.337),(-.128,-.262),(-.209,-.187),
                (-.261,-.094),(-.283,.01),(-.288,.226)],.025,True)
        stroke([(-.13,.013),(-.035,-.083),(.143,.109)],.029)
    else:
        # The same tilt as the ceiling camera, including the wall bracket and lens hood.
        stroke([(-.345,.146),(-.246,.311),(.342,.082),(.248,-.132),(-.302,.083)],.025,True)
        stroke([(.058,-.118),(.022,-.225),(-.262,-.225)],.025)
        stroke([(-.278,-.119),(-.278,-.328)],.027)
        stroke([(.349,-.063),(.296,-.189)],.023)

def passage_border():
    # A flush factory divider between the mineral walkway and darker perimeter resin.
    for side in (-1,1):
        box('Divider bed',(side*1.976,0,.0015),(.048,3.994,.005),dark,.001)
        box('Brushed inlay',(side*1.976,0,.0045),(.026,3.994,.003),steel,.0008)

def rail():
    box('Glass balustrade',(0,0,.57),(2.86,.025,1.03),clear,.006)
    for x in [-1.47,1.47]:box('Balustrade post',(x,0,.57),(.045,.065,1.14),metal,.006)
    box('Top rail',(0,0,1.15),(3,.07,.045),black,.008)
    box('Balustrade shoe',(0,0,.06),(3,.095,.12),metal,.008)

def stairs():
    for i in range(20):
        box('Folded stair tread',(0,i*.27,.08+i*.16),(2.2,.27,.12),graphite,.009)
        box('Stair nosing',(0,i*.27-.12,.15+i*.16),(2.16,.025,.014),white,.003)
    for x in [-1.08,1.08]:
        tube('Stair stringer',[(x,-.11,0),(x,5.25,3.18)],.095,black,4)
        tube('Stair handrail',[(x,-.11,1.0),(x,5.25,4.18)],.025,metal,12)
        for i in [0,5,10,15,19]:cyl('Handrail post',(x,i*.27,.16+i*.16),(x,i*.27,1+i*.16),.018,metal)

def biometric():
    box('Biometric pedestal',(0,0,.58),(.32,.28,1.16),black,.025)
    box('Biometric ceramic head',(0,-.02,1.28),(.36,.16,.38),white,.03)
    face=box('Biometric screen',(0,-.112,1.30),(.29,.012,.27),black,.008)
    imageface(face,'Biometric status','ДОПУСК 04','security',.29,.27)
    box('Palm reader',(0,-.10,1.03),(.22,.20,.025),cyan,.024)

def polygraph():
    box('Polygraph table',(0,0,.76),(1.65,.72,.08),white,.025)
    for x in [-.68,.68]:box('Polygraph leg',(x,0,.36),(.055,.60,.72),metal,.009)
    box('Polygraph analyser',(-.35,0,.87),(.58,.42,.14),black,.025)
    face=box('Polygraph display',(-.35,.10,1.13),(.56,.04,.32),black,.009)
    imageface(face,'Polygraph traces','ПОЛИГРАФ / 04','polygraph',.56,.32)
    for x in [.12,.22,.32,.42]:tube('Sensor lead',[(x,0,.82),(x,-.3,.81),(x,-.65,.67),(x+.04,-.85,.64)],.006,black,8)
    box('Sensor cuff',(.25,-.86,.64),(.18,.12,.07),black,.02)

def camera():
    box('Camera arm',(0,0,.12),(.08,.30,.08),metal,.008)
    box('Camera housing',(0,-.16,.15),(.20,.33,.15),white,.022)
    cyl('Optical barrel',(0,-.33,.15),(0,-.40,.15),.066,black,verts=32)
    cyl('Optical front',(0,-.399,.15),(0,-.405,.15),.048,glass,verts=32)
    box('Camera recording indicator',(.065,-.332,.19),(.012,.012,.012),red,.002)

def drone():
    box('Drone core',(0,0,0),(.40,.28,.14),black,.035)
    for x in [-.32,.32]:
        for y in [-.26,.26]:
            cyl('Drone arm',(0,0,0),(x,y,0),.025,metal)
            ring('Ducted rotor',(x,y,0),.17,.018,white,segments=32)
            cyl('Rotor motor',(x,y,-.015),(x,y,.025),.030,black)
            for a in [0,math.pi/2]:
                blade=box('Rotor blade',(x,y,.015),(.28,.023,.009),black,.004);blade.rotation_euler.z=a
    box('Gimbal camera',(0,-.05,-.15),(.17,.18,.13),white,.025)
    cyl('Gimbal lens',(0,-.14,-.15),(0,-.19,-.15),.054,black)
    cyl('Gimbal optical face',(0,-.19,-.15),(0,-.195,-.15),.040,glass)
    box('Drone tracking lamp',(0,-.146,-.10),(.06,.008,.014),red,.002)

def lectern():
    box('Contract lectern foot',(0,0,.06),(.62,.50,.12),black,.025)
    box('Contract lectern column',(0,.08,.56),(.16,.18,1),metal,.025)
    box('Contract lectern top',(0,0,1.08),(.76,.55,.06),white,.018)
    for i in range(7):box('Bound NDA pages',(0,-.04,1.13+i*.005),(.39,.29,.004),ivory,.001)
    box('NDA spine',(-.20,-.04,1.15),(.025,.31,.06),red,.005)

def shutter():
    for i in range(18):box('Armoured shutter blade',(0,0,.11+i*.20),(2.9,.10,.19),metal,.016)
    for x in [-1.52,1.52]:box('Shutter rail',(x,0,1.8),(.12,.20,3.6),black,.012)

def emitter():
    box('Laser sensor base',(0,0,1.0),(.16,.12,2),black,.012)
    for z in [.35,.85,1.35,1.85]:
        cyl('Laser collimator',(0,-.06,z),(0,-.12,z),.035,metal)
        cyl('Laser aperture',(0,-.121,z),(0,-.125,z),.014,red)

def ceiling(security=False):
    soffit=mat('Matte security soffit' if security else 'Matte graphite soffit',(215,227,233) if security else (43,49,53),0,.76)
    box('Continuous service soffit',(0,0,0),(4,4,.12),soffit,0)
    lamp=emissive('Recessed linear diffuser',(215,227,233),.7)
    box('Integral light housing',(-.9,0,-.073),(.18,2.4,.026),black,.005)
    box('Broad continuous diffuser',(-.9,0,-.090),(.12,2.32,.014),lamp,.004)
    # One compact HVAC cassette per 16m2. No full-width repeated ceiling grill.
    box('HVAC cassette',(1.1,1.1,-.078),(.60,.60,.036),black,.005)
    for i in range(6):box('Vent vane',(1.1,.89+i*.084,-.103),(.50,.042,.016),soffit,.003)

def securityceiling():ceiling(True)

SPECS=[('f3_floor',f3floor),('f3_wall',f3wall),('f3_server_cage',cage),('f3_gpu_rack',gpu),('f3_coolant_tank',coolant),('f3_valve_body',valvebody),('f3_valve_wheel',valvewheel),('f3_copper_trunk',pipe),('f3_trading_terminal',terminal),('f3_gpu_fuse',fuse),('f3_power_cabinet',power),('f3_pit_rim',pitrim),('f3_service_ceiling',ceiling),('f3_reactor_core',reactorcore),('f3_live_cable',livecable),('f4_floor',f4floor),('f4_wall',f4wall),('f4_portal_rib',rib),('f4_glass_rail',rail),('f4_staircase',stairs),('f4_biometric_reader',biometric),('f4_polygraph',polygraph),('f4_security_camera',camera),('f4_camera_drone',drone),('f4_contract_lectern',lectern),('f4_armoured_shutter',shutter),('f4_laser_emitter',emitter),('f4_service_ceiling',ceiling)]
SPECS=[(name,securityceiling if name=='f4_service_ceiling' else builder) for name,builder in SPECS]
SPECS.append(('f4_passage_cove', passagecove))
SPECS.append(('f4_passage_border', passage_border))
SPECS.extend(('f4_sign_'+kind,lambda kind=kind:passage_sign(kind)) for kind in ('bio','audit','pulse','camera'))

def export_upper(name):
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
    out=STAGE/('Floor3_CAD' if name.startswith('f3') else 'Floor4_CAD');out.mkdir(parents=True,exist_ok=True)
    path=out/(name+'.glb');bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_apply=True)
    o.data.calc_loop_triangles();REPORT[name]={'bytes':path.stat().st_size,'triangles':len(o.data.loop_triangles),'nonManifoldEdges':bad,'uvLayers':len(o.data.uv_layers),'dimensions':list(o.dimensions)}
    if os.environ.get('UPPER_NO_PREVIEW')!='1' and name in ['f3_gpu_rack','f3_coolant_tank','f3_valve_body','f3_trading_terminal','f3_reactor_core','f4_polygraph','f4_camera_drone','f4_staircase','f4_portal_rib']:
        low=Vector(tuple(min(v.co[i] for v in o.data.vertices) for i in range(3)));high=Vector(tuple(max(v.co[i] for v in o.data.vertices) for i in range(3)))
        o.location.x-=(low.x+high.x)*.5;o.location.y-=(low.y+high.y)*.5
        o.location.z-=min(v.co.z for v in o.data.vertices)
        render(name,o,tuple(o.dimensions))

for name,builder in SPECS:
    if os.environ.get('UPPER_ONLY') and name not in os.environ['UPPER_ONLY'].split(','):continue
    bpy.ops.wm.read_factory_settings(use_empty=True);materials();builder();export_upper(name)
    (QA/'metrics.json').write_text(json.dumps(REPORT,indent=2),encoding='utf-8')
print('UPPER_CAD_COMPLETE',len(REPORT))
