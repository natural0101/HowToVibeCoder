"""Clean, watertight desk peripherals. Run with Blender 5.1 -b -P this_file.

Maintains the previous GLB bounds and LOW_GAME root, writes both delivery folders,
and records topology/UV/bounds plus 1080p inspection renders outside the project.
"""
import bpy, bmesh, math, json, shutil, os, subprocess
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/Models/Floor1_AAA'
HANDOFF = ROOT / '3D_Handoff_Floor1/04_out_glb_from_3d_chat'
QA = Path(os.environ.get('TEMP', '.')) / 'teamon-codex-artifacts/vibecoder-cad'
QA.mkdir(parents=True, exist_ok=True)
REPORT = {}
LEGENDS=[]

def mat(name, rgb, metal=0, rough=.42):
    m=bpy.data.materials.new(name); m.use_nodes=True; m.use_backface_culling=True
    c=tuple(((v/255+.055)/1.055)**2.4 for v in rgb)+(1,)
    m.diffuse_color=c
    p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=c
    p.inputs['Metallic'].default_value=metal; p.inputs['Roughness'].default_value=rough
    return m

def palette():
    global dark, rubber, brass, ivory, steel, leather, glass
    dark=mat('Graphite anodized alloy',(43,47,50),.65,.32)
    rubber=mat('Soft touch black',(25,28,30),0,.57)
    brass=mat('Champagne brass',(168,132,78),.82,.29)
    ivory=mat('Warm key legends',(222,213,189),0,.42)
    steel=mat('Brushed stainless',(157,162,165),.85,.27)
    leather=mat('Deep forest upholstery',(32,53,46),0,.63)
    glass=mat('Optical smoke',(95,110,113),.15,.12)

def finish(o,name,m,bevel=0):
    o.name=name; o.data.materials.append(m)
    if bevel:
        b=o.modifiers.new('Machined radii','BEVEL'); b.width=bevel; b.segments=3
        o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL')
    return o

def box(name,p,s,m,b=.001):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p); o=bpy.context.object
    o.dimensions=s; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return finish(o,name,m,b)

def cyl(name,a,b,r,m,r2=None,verts=32):
    d=Vector(b)-Vector(a)
    bpy.ops.mesh.primitive_cone_add(vertices=verts,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(Vector(a)+Vector(b))/2)
    o=bpy.context.object; o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    for p in o.data.polygons: p.use_smooth=len(p.vertices)==4
    return finish(o,name,m,min(r*.1,.0015))

def ellipsoid(name,p,s,m):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,radius=1,location=p)
    o=bpy.context.object; o.scale=s
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for p in o.data.polygons:p.use_smooth=True
    return finish(o,name,m)

def tube(name,points,r,m,sides=10):
    points=[Vector(p) for p in points]; vs=[]; fs=[]
    closed=(points[0]-points[-1]).length<1e-8
    if closed:points=points[:-1]
    previous=None
    for i,p in enumerate(points):
        tangent=(points[(i+1)%len(points)]-points[(i-1)%len(points)]).normalized() if closed else (points[min(i+1,len(points)-1)]-points[max(0,i-1)]).normalized()
        if previous is None:
            reference=min([Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1))],key=lambda a:abs(tangent.dot(a)))
            u=tangent.cross(reference).normalized()
        else:u=(previous-tangent*previous.dot(tangent)).normalized()
        previous=u;v=tangent.cross(u).normalized()
        vs.extend(tuple(p+r*(math.cos(k*math.tau/sides)*u+math.sin(k*math.tau/sides)*v)) for k in range(sides))
    for j in range(len(points) if closed else len(points)-1):
        nxt=(j+1)%len(points)
        for k in range(sides):fs.append((j*sides+k,j*sides+(k+1)%sides,nxt*sides+(k+1)%sides,nxt*sides+k))
    if not closed:fs.extend([tuple(reversed(range(sides))),tuple((len(points)-1)*sides+k for k in range(sides))])
    mesh=bpy.data.meshes.new(name); mesh.from_pydata(vs,[],fs); mesh.update()
    o=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(o)
    for p in mesh.polygons:p.use_smooth=len(p.vertices)==4
    return finish(o,name,m)

def legend(text,p,size,m= None):
    # Print directly into the existing closed keycap mesh's top UV, never a decal plane.
    o=bpy.context.object
    index=len(LEGENDS);LEGENDS.append({'text':text,'brass':o.data.materials[0]==brass})
    material=bpy.data.materials.get('Doubleshot PBT legends')
    if not material:material=mat('Doubleshot PBT legends',(255,255,255),.1,.42)
    o.data.materials.append(material)
    uv=o.data.uv_layers.active or o.data.uv_layers.new(name='UVMap')
    xs=[v.co.x for v in o.data.vertices];ys=[v.co.y for v in o.data.vertices]
    for poly in o.data.polygons:
        if poly.normal.z<.9:continue
        poly.material_index=1
        for li in poly.loop_indices:
            v=o.data.vertices[o.data.loops[li].vertex_index].co
            u=(v.x-min(xs))/(max(xs)-min(xs));w=(v.y-min(ys))/(max(ys)-min(ys))
            uv.data[li].uv=((index%16+u)/16,(7-index//16+w)/8)

def bake_legends():
    data=QA/'key_legends.json';data.write_text(json.dumps(LEGENDS),encoding='utf-8')
    atlas=QA/'key_legends.png'
    code="""from PIL import Image,ImageDraw,ImageFont
import json,sys
items=json.load(open(sys.argv[1]));im=Image.new('RGB',(2048,1024),(43,47,50));d=ImageDraw.Draw(im)
for i,item in enumerate(items):
 x=(i%16)*128;y=(i//16)*128
 if item['brass']:d.rectangle((x,y,x+127,y+127),fill=(168,132,78))
 font=ImageFont.truetype(sys.argv[3],47 if len(item['text'])==1 else 28)
 d.text((x+64,y+64),item['text'],font=font,fill=(222,213,189) if not item['brass'] else (35,35,30),anchor='mm')
im.save(sys.argv[2])
"""
    subprocess.run(['python','-c',code,str(data),str(atlas),str(ROOT/'Assets/Fonts/Podkova-SemiBold.ttf')],check=True)
    m=bpy.data.materials['Doubleshot PBT legends'];node=m.node_tree.nodes.new('ShaderNodeTexImage');node.image=bpy.data.images.load(str(atlas));node.image.pack()
    m.node_tree.links.new(node.outputs['Color'],m.node_tree.nodes['Principled BSDF'].inputs['Base Color'])

def keyboard():
    box('Aluminium lower case',(0,0,.012),(.33,.1586,.024),dark,.006)
    box('Brass perimeter seam',(0,0,.024),(.327,.1556,.003),brass,.004)
    box('Switch plate',(0,0,.028),(.323,.1516,.007),rubber,.003)
    pitch=.019
    rows=[[(c,1) for c in '`1234567890-=']+[('BACK',2)],
          [('TAB',1.5)]+[(c,1) for c in 'QWERTYUIOP[]']+[('\\',1.5)],
          [('CAPS',1.75)]+[(c,1) for c in "ASDFGHJKL;'"]+[('ENTER',2.25)],
          [('SHIFT',2.25)]+[(c,1) for c in 'ZXCVBNM,./']+[('SHIFT',1.75),('UP',1)],
          [('CTRL',1.25),('WIN',1.25),('ALT',1.25),('',6.25),('ALT',1.25),('FN',1.25),('LEFT',1),('DOWN',1),('RIGHT',1)]]
    for row,keys in enumerate(rows):
        y=.039-row*.022;cursor=-.15
        for label,width in keys:
            x=cursor+width*pitch/2;cursor+=width*pitch
            box('PBT key '+label,(x,y,.039),(width*pitch-.002,.018,.017),brass if not label else dark,.0026)
            if label:legend(label,(x,y,.04755),.006)
    for i,label in enumerate(['ESC','F1','F2','F3','F4','F5','F6','F7','F8','F9','F10','F11','F12','DEL']):
        x=-.1405+i*.0212
        box('Function key',(x,.065,.037),(.017,.012,.014),brass if i==0 else dark,.002)
        legend(label,(x,.065,.0441),.0033)
    for x in [-.135,.135]:
        for y in [-.055,.055]:box('Anti slip foot',(x,y,.0015),(.035,.013,.003),rubber,.001)
    box('USB C socket',(0,.0788,.015),(.010,.001,.004),rubber,.001)

def mouse():
    # One continuous moulded shell with cut parting lines, not raised button appliques.
    count=64;rings=18;vs=[(0,0,.038)];faces=[]
    for j in range(1,rings+1):
        radius=j/rings
        for i in range(count):
            a=i*math.tau/count
            x=.0325*radius*math.cos(a);y=.0575*radius*math.sin(a)
            z=.003+.035*math.sqrt(max(0,1-radius*radius))
            vs.append((x,y,z))
    for i in range(count):faces.append((0,1+i,1+(i+1)%count))
    for j in range(rings-1):
        for i in range(count):
            a=1+j*count+i;b=1+j*count+(i+1)%count
            faces.append((a,a+count,b+count,b))
    faces.append(tuple(reversed([1+(rings-1)*count+i for i in range(count)])))
    mesh=bpy.data.meshes.new('Continuous injection moulded shell');mesh.from_pydata(vs,[],faces);mesh.update()
    shell=bpy.data.objects.new('Continuous shell and flush buttons',mesh);bpy.context.collection.objects.link(shell)
    shell.data.materials.append(dark)
    for poly in mesh.polygons:poly.use_smooth=len(poly.vertices)<5
    # Slots stop above the chassis, so the shell remains one closed manufactured part.
    for pos,size in [((0,-.006,.039),(.080,.0011,.050)),((0,-.036,.039),(.0011,.060,.050)),((0,-.025,.037),(.0074,.018,.025))]:
        cutter=box('Parting-line tool',pos,size,rubber,0)
        mod=shell.modifiers.new('Moulded parting line','BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
        bpy.context.view_layer.objects.active=shell;bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(cutter,do_unlink=True)
    cyl('Fine scroll wheel',(-.003,-.025,.030),(.003,-.025,.030),.0068,rubber,verts=48)
    for x in [-.002,0,.002]:cyl('Scroll wheel rib',(x-.0002,-.025,.030),(x+.0002,-.025,.030),.0069,steel,verts=32)
    # Recessed PTFE feet stay wholly within the footprint, unseen from normal tabletop views.
    for y in [-.031,.031]:box('Recessed glide',(0,y,.0015),(.021,.009,.003),rubber,.001)
    box('Optical sensor',(0,.008,.002),(.009,.011,.002),glass,.001)


def chair():
    for i in range(5):
        a=i*math.tau/5+.3
        end=Vector((.29*math.cos(a),.29*math.sin(a),.10))
        tube('Cast five star spoke',[(0,0,.18),tuple(end*.55+Vector((0,0,.045))),tuple(end)],.023,steel,12)
        tangent=Vector((-math.sin(a),math.cos(a),0))
        for side in [-1,1]:
            p=end+tangent*side*.021;p.z=.035
            cyl('Twin caster',p-tangent*.010,p+tangent*.010,.035,rubber,verts=24)
        cyl('Caster stem',end-Vector((0,0,.04)),end+Vector((0,0,.012)),.012,dark)
    cyl('Gas lift', (0,0,.12),(0,0,.40),.032,steel)
    cyl('Lift shroud',(0,0,.13),(0,0,.27),.041,rubber)
    box('Tilt mechanism',(0,0,.405),(.20,.20,.060),dark,.013)
    box('Seat frame',(0,-.02,.45),(.48,.45,.045),dark,.020)
    box('Upholstered seat',(0,-.025,.488),(.485,.46,.075),leather,.035)
    for side in [-1,1]:
        tube('Arm support',[(side*.17,.025,.435),(side*.285,.025,.46),(side*.285,.025,.66)],.018,steel,12)
        box('Armrest pad',(side*.285,-.025,.68),(.082,.25,.04),rubber,.018)
    tube('Reclining spine',[(0,.15,.41),(0,.24,.55),(0,.25,.89)],.027,dark,12)
    o=box('Backrest frame',(0,.22,.79),(.445,.055,.48),dark,.045);o.rotation_euler.x=-.11
    o=box('Lumbar upholstery',(0,.181,.79),(.410,.056,.44),leather,.045);o.rotation_euler.x=-.11
    for x in [-.17,.17]:
        tube('Back seam',[(x,.143,.61),(x,.15,.78),(x,.177,.97)],.0018,brass,8)
    for x in [-.075,.075]:cyl('Headrest telescopic support',(x,.22,.98),(x,.24,1.10),.011,steel)
    o=box('Headrest',(0,.22,1.115),(.285,.09,.13),leather,.035);o.rotation_euler.x=-.12
    cyl('Tilt lever',(.08,-.06,.40),(.26,-.06,.40),.008,steel)
    box('Tilt paddle',(.27,-.06,.40),(.055,.025,.02),rubber,.008)

def headphones():
    points=[(.074*math.cos(a),0,.119+.084*math.sin(a)) for a in [i*math.pi/32 for i in range(33)]]
    tube('Spring steel headband',points,.008,steel,12)
    inner=[(.070*math.cos(a),0,.116+.077*math.sin(a)) for a in [i*math.pi/32 for i in range(33)]]
    tube('Leather headband cushion',inner,.011,leather,12)
    for side in [-1,1]:
        cyl('Yoke slide',(side*.074,0,.095),(side*.074,0,.137),.007,brass)
        o=ellipsoid('Ear cup',(side*.075,0,.065),(.014,.044,.058),dark)
        ellipsoid('Memory foam pad',(side*.060,0,.065),(.012,.041,.054),rubber)
        ellipsoid('Inner acoustic cloth',(side*.047,0,.065),(.002,.026,.037),leather)
        cyl('Cup pivot',(side*.078,-.01,.12),(side*.078,.01,.12),.009,steel)

def badge():
    box('Polycarbonate holder',(0,0,.048),(.064,.006,.096),dark,.004)
    card=box('Ivory printed ID card',(0,-.004,.047),(.058,.002,.088),ivory,.003)
    path=QA/'badge_print.png'
    code="""from PIL import Image,ImageDraw,ImageFont
import sys
im=Image.new('RGB',(512,768),(222,213,189));d=ImageDraw.Draw(im)
for text,y,size in [('ЭНТРОПИК',72,49),('ГОСТЬ',280,87),('ПРОПУСК',385,33),('ЭТАЖ 01',560,37),('001',666,54)]:
 d.text((256,y),text,font=ImageFont.truetype(sys.argv[2],size),fill=(34,47,41),anchor='mm')
im.save(sys.argv[1])
"""
    subprocess.run(['python','-c',code,str(path),str(ROOT/'Assets/Fonts/Podkova-SemiBold.ttf')],check=True)
    printed=mat('Printed guest credentials',(255,255,255),0,.46)
    tex=printed.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(path));tex.image.pack()
    printed.node_tree.links.new(tex.outputs['Color'],printed.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
    card.data.materials.append(printed);uv=card.data.uv_layers.active
    for poly in card.data.polygons:
        if poly.normal.y>-.9:continue
        poly.material_index=1
        for li in poly.loop_indices:
            v=card.data.vertices[card.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/.058+.5,v.z/.088+.5)
    box('Steel clip',(0,.002,.103),(.021,.010,.014),steel,.002)
    cyl('Lanyard eye',(-.006,-.004,.108),(.006,-.004,.108),.0025,brass)

def glasses():
    # Closed frame sweep, optical lens volumes, temples and separate hinge barrels.
    optical=mat('Clear optical polycarbonate',(233,247,247),0,.085)
    optical.diffuse_color=(.82,.93,.93,.065)
    optical.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value=.065
    optical.surface_render_method='DITHERED'
    for side in [-1,1]:
        cx=side*.035
        pts=[(cx+.032*math.cos(a),-.049+.004*math.cos(a),.035+.026*math.sin(a)) for a in [i*math.tau/40 for i in range(41)]]
        # End caps touch exactly; bevel seam remains closed and welded on finalize.
        tube('Acetate rim',pts,.0024,dark,10)
        ellipsoid('Optical lens',(cx,-.047,.035),(.030,.0015,.024),optical)
        tube('Temple',[(side*.067,-.047,.044),(side*.071,-.034,.046),(side*.071,.055,.042),(side*.065,.071,.025)],.0028,dark,10)
        cyl('Brass hinge',(side*.068,-.044,.039),(side*.068,-.044,.049),.0026,brass)
        ellipsoid('Nose pad',(side*.009,-.043,.022),(.003,.003,.006),ivory)
    tube('Bridge',[(-.008,-.049,.039),(0,-.050,.043),(.008,-.049,.039)],.0018,brass,10)

def export(name,dimensions):
    if LEGENDS:bake_legends()
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for o in meshes:
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        for modifier in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=modifier.name)
        bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
        topology=bmesh.new();topology.from_mesh(o.data)
        bmesh.ops.remove_doubles(topology,verts=list(topology.verts),dist=.0000001)
        topology.to_mesh(o.data);topology.free()
        if not o.data.uv_layers:
            bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();o=bpy.context.object;o.name='LOW_GAME'
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # Match the original source's dimensions, origin at centre in plan, bottom at zero.
    vs=[v.co for v in o.data.vertices];low=Vector(tuple(min(v[i] for v in vs) for i in range(3)));high=Vector(tuple(max(v[i] for v in vs) for i in range(3)))
    scale=Vector(tuple(dimensions[i]/(high[i]-low[i]) for i in range(3)))
    center=Vector(((high.x+low.x)/2,(high.y+low.y)/2,low.z))
    for v in o.data.vertices:v.co=(v.co-center)*scale
    bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bad=sum(not e.is_manifold for e in bm.edges)
    bm.to_mesh(o.data);bm.free()
    if bad:raise RuntimeError(f'{name}: {bad} non-manifold edges')
    o.data.calc_loop_triangles()
    path=OUT/(name+'.glb')
    bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_apply=True)
    shutil.copy2(path,HANDOFF/path.name)
    REPORT[name]={'bytes':path.stat().st_size,'triangles':len(o.data.loop_triangles),'vertices':len(o.data.vertices),'nonManifoldEdges':bad,'uvLayers':len(o.data.uv_layers),'dimensionsBlenderXYZ':list(dimensions),'root':'LOW_GAME','materials':len(o.data.materials),'allBackfaceCulling':all(m.use_backface_culling for m in o.data.materials)}
    render(name,o,dimensions)

def render(name,o,dimensions):
    scene=bpy.context.scene
    # Model sits on a neutral photographic sweep. This geometry is never exported.
    largest=max(dimensions); z=dimensions[2]
    backdrop=mat('QA sweep',(77,80,81),0,.8)
    box('QA plinth',(0,0,-.012*largest),(largest*200,largest*200,.02*largest),backdrop,0)
    world=bpy.data.worlds.new('Studio');world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.24,.24,.24,1);world.node_tree.nodes['Background'].inputs[1].default_value=.5;scene.world=world
    target=Vector((0,0,z*.46))
    for pos,power,size in [((-1.7,-2.1,3.0),350,2.4),((2.3,-.4,1.3),220,1.7),((0,2,2.2),400,1.5)]:
        data=bpy.data.lights.new('Softbox','AREA');data.energy=power*largest**2;data.shape='DISK';data.size=size*largest
        light=bpy.data.objects.new('Softbox',data);scene.collection.objects.link(light);light.location=Vector(pos)*largest;light.rotation_euler=(target-light.location).to_track_quat('-Z','Y').to_euler()
    camera=bpy.data.objects.new('QA camera',bpy.data.cameras.new('QA camera'));scene.collection.objects.link(camera)
    camera.location=target+Vector((1.1,-1.7,1.55 if 'keyboard' in name or 'mouse' in name else .8))*largest
    camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=largest*(2.25 if z/largest>.7 else 1.65);scene.camera=camera
    scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
    scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
    scene.view_settings.view_transform='AgX';scene.render.filepath=str(QA/(name+'.png'))
    bpy.ops.render.render(write_still=True)

SPECS=[('f1_keyboard_75',keyboard,(.33,.15864296,.04851143)),('f1_mouse',mouse,(.065,.115,.038)),('f1_ergo_chair',chair,(.6957487,.6834504,1.18)),('f1_acc_vibecoder_headphones',headphones,(.17877166,.09974226,.21)),('f1_acc_rfid_badge',badge,(.063999,.01676982,.11)),('f1_acc_veronika_glasses',glasses,(.145,.12901907,.06906817))]
for name,builder,dimensions in SPECS:
    if os.environ.get('CAD_ONLY') and name not in os.environ['CAD_ONLY'].split(','):continue
    LEGENDS.clear();bpy.ops.wm.read_factory_settings(use_empty=True);palette();builder();export(name,dimensions)
    (QA/'cad_metrics.json').write_text(json.dumps(REPORT,indent=2),encoding='utf-8')
shutil.copy2(OUT/'f1_boss_ai_agent_v01.glb',HANDOFF/'f1_boss_ai_agent_v01.glb')
print('CAD_PACKAGE_COMPLETE',json.dumps(REPORT))
