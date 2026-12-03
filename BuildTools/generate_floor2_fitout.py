"""Architectural fit-out, real hatch, joinery and desk equipment for Floor 2."""
import os,math,json,subprocess
from pathlib import Path
PROJECT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
SOURCE=Path(__file__).with_name('generate_floor2_cad.py')
exec(compile(SOURCE.read_text(encoding='utf-8').split("for name,builder in [")[0],str(SOURCE),'exec'))
OUT=Path(r'D:\Codex\2026-11-30\x20\work\staging\Assets\Models\Floor2_CAD');OUT.mkdir(parents=True,exist_ok=True)
QA=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-floor2-fitout';QA.mkdir(parents=True,exist_ok=True)
TEX=Path(r'D:\Codex\2026-11-30\x20\work\staging\Assets\Textures\Floor2');TEX.mkdir(parents=True,exist_ok=True)

def textures():
    code='''from PIL import Image,ImageDraw,ImageFilter
import numpy as np,random,sys
from pathlib import Path
p=Path(sys.argv[1]);n=1024;rng=np.random.default_rng(2026)
# Pale oak: elongated fibres, fine pores and natural colour variation. Seamless across x/y.
y,x=np.mgrid[0:n,0:n];grain=np.sin(x*.15+np.sin(y*.009)*1.3+np.sin(y*.027)*.25)*4+np.sin(x*.83+np.sin(y*.012))*.8
noise=rng.normal(0,1.15,(n,n));arr=np.stack([204+grain+noise,181+grain*.7+noise,143+grain*.5+noise],axis=2).clip(0,255).astype('uint8');im=Image.fromarray(arr);im.save(p/'pale_oak.png')
# Ten 200mm boards across a 2m repeat. Joints belong to albedo, never floating geometry.
floor_arr=arr.copy()
for board in range(10):
 x0=round(board*n/10);x1=round((board+1)*n/10)
 shift=[0,3,-2,2,-1][board%5]
 floor_arr[:,x0:x1,:]=np.clip(floor_arr[:,x0:x1,:].astype('int16')+shift,0,255)
 floor_arr[:,x0:x0+1,:]=np.clip(floor_arr[:,x0:x0+1,:].astype('int16')-12,0,255)
 end=(board*307)%n
 floor_arr[end:end+1,x0:x1,:]=np.clip(floor_arr[end:end+1,x0:x1,:].astype('int16')-12,0,255)
Image.fromarray(floor_arr).save(p/'oak_floor.png')
# Fine terrazzo, 1.2m tile with a 3.5mm joint. No giant eight-metre squares.
arr=(rng.normal(0,1.7,(n,n,1))+np.array([220,219,210])).clip(0,255).astype('uint8');im=Image.fromarray(arr);d=ImageDraw.Draw(im);r=random.Random(44)
for i in range(9500):
 x=r.randrange(n);y=r.randrange(n);s=r.choice([1,1,2,2,3,4]);c=r.choice([(192,191,180),(239,237,226),(201,200,189),(228,225,212)])
 d.polygon([(x,y-s),(x+s,y),(x+s//2,y+s),(x-s,y+s//2)],fill=c)
d.line((0,0,n,0),fill=(181,181,173),width=3);d.line((0,0,0,n),fill=(181,181,173),width=3);im.save(p/'terrazzo_1200.png')
# Warm woven acoustic rug.
arr=(rng.normal(0,2,(n,n,1))+np.array([134,143,128])).clip(0,255).astype('uint8');arr[::3,:,:]=np.maximum(arr[::3,:,:]-5,0);Image.fromarray(arr).save(p/'sage_weave.png')
'''
    subprocess.run(['python','-c',code,str(TEX)],check=True)

def textured(m,name):
    node=m.node_tree.nodes.new('ShaderNodeTexImage');node.image=bpy.data.images.load(str(TEX/name));node.image.pack()
    m.node_tree.links.new(node.outputs['Color'],m.node_tree.nodes['Principled BSDF'].inputs['Base Color'])

def fitmaterials():
    materials();textured(oak,'pale_oak.png');textured(stone,'terrazzo_1200.png');textured(sage,'sage_weave.png')

def floorfield():
    o=box('Terrazzo field',(0,0,-.06),(52,48,.12),stone,.003)
    uv=o.data.uv_layers.active
    for poly in o.data.polygons:
        for li in poly.loop_indices:
            v=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/1.2,v.y/1.2)

def oakfield():
    floor_oak=mat('Oak floor with integrated plank joints',(255,255,255),0,.62)
    textured(floor_oak,'oak_floor.png')
    o=box('Oak floor',(0,0,.005),(2,2,.010),floor_oak,0)
    uv=o.data.uv_layers.active
    for poly in o.data.polygons:
        for li in poly.loop_indices:
            v=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/2+.5,v.y/2+.5)

def inwardbench():
    # Unity's forward axis is Blender -Y. Ends bend toward the arena, not through its glass.
    r=4.8
    for i in range(23):
        a=math.radians(-35+i*70/22)
        o=box('Amphitheatre oak slat',(r*math.sin(a),r-r*math.cos(a),.42),(.26,.65,.10),oak,.014);o.rotation_euler.z=a
        if i%5==1:
            o=box('Bench steel pedestal',(r*math.sin(a),r-r*math.cos(a),.20),(.08,.51,.40),black,.010);o.rotation_euler.z=a

def loungesofa():
    for x in [-1.02,1.02]:
        for y in [-.29,.29]:box('Solid oak sofa foot',(x,y,.11),(.065,.065,.22),oak,.009)
    box('Oak sofa chassis',(0,0,.24),(2.34,.81,.11),oak,.022)
    box('Upholstered sofa back',(0,.30,.71),(2.40,.23,.70),sage,.065)
    for x in [-1.10,1.10]:box('Upholstered sofa arm',(x,-.01,.50),(.20,.80,.45),sage,.060)
    for x in [-.49,.49]:
        box('Removable seat cushion',(x,-.09,.39),(.96,.62,.20),sage,.052)
        cushion=box('Lumbar back cushion',(x,.18,.72),(.96,.20,.52),sage,.052);cushion.rotation_euler.x=math.radians(-7)

def lowtable():
    box('Oak conversation tabletop',(0,0,.405),(1.60,.70,.05),oak,.030)
    for x in [-.57,.57]:box('Table sled foot',(x,0,.20),(.075,.52,.39),oak,.018)

def acousticrug():
    rugmat=mat('Warm grey acoustic woven rug',(155,153,140),0,.95)
    box('Meeting zone woven rug',(0,0,.005),(3.8,4.6,.01),rugmat,.004)

def ceilingplain():box('Seamless gypsum soffit',(0,0,0),(2,2,.12),white,.002)

def hatchpanel():
    # Square-to-circle annulus: closed slab, actual round aperture, no hidden rectangular void.
    verts=[];faces=[];n=128
    for z in [-.06,.06]:
        for outer in [False,True]:
            for i in range(n):
                a=i*math.tau/n;r=6/max(abs(math.cos(a)),abs(math.sin(a))) if outer else 2.15
                verts.append((r*math.cos(a),r*math.sin(a),z))
    for i in range(n):
        j=(i+1)%n
        faces.extend([(i,j,n+j,n+i),(2*n+i,3*n+i,3*n+j,2*n+j),(i,2*n+i,2*n+j,j),(n+i,n+j,3*n+j,3*n+i)])
    mesh=bpy.data.meshes.new('Round aperture slab');mesh.from_pydata(verts,[],faces);mesh.update();o=bpy.data.objects.new('Square soffit with round shaft',mesh);bpy.context.collection.objects.link(o);o.data.materials.append(white)
    for r in [2.12,2.24]:tube('Recessed hatch trim',[(r*math.cos(i*math.tau/128),r*math.sin(i*math.tau/128),-.085) for i in range(129)],.026,oak,12)
    tube('Continuous warm hatch diffuser',[(2.19*math.cos(i*math.tau/128),2.19*math.sin(i*math.tau/128),-.10) for i in range(129)],.012,led,10)

def hatchlid():
    cyl('Retractable hatch lid',(0,0,.01),(0,0,.12),2.13,white,verts=128)
    for x in [-1,0,1]:box('Lid structural rib',(x,0,.16),(.055,3.55,.09),metal,.008)
    for x in [-2.05,2.05]:box('Hatch drive shoe',(x,0,.13),(.12,.45,.16),black,.015)

def lightstrip():
    box('Recessed light channel',(0,0,0),(.055,3.6,.045),black,.006)
    box('Microprismatic diffuser',(0,0,-.025),(.032,3.55,.006),led,.003)

def doorway():
    for x in [-1.25,1.25]:box('Door portal jamb',(x,0,1.6),(.07,.17,3.2),black,.007)
    box('Door portal head',(0,0,3.2),(2.57,.17,.07),black,.007)
    box('Door transom infill',(0,0,3.8),(2.57,.16,1.2),white,.012)

def desks():
    box('Pale oak desktop',(0,0,.72),(1.60,.78,.06),oak,.012)
    for x in [-.69,.69]:
        box('Desk steel leg',(x,0,.35),(.045,.65,.70),white,.007)
    box('Cable tray',(0,.2,.61),(1.15,.22,.07),black,.008)

def intakecounter():
    def arcsolid(name,r0,r1,z0,z1,material):
        n=64;vertices=[];faces=[]
        for z in [z0,z1]:
            for r in [r0,r1]:
                for i in range(n+1):
                    a=math.radians(15+i*150/n);vertices.append((r*math.cos(a),-r*math.sin(a)+.95,z))
        k=n+1
        for i in range(n):faces.extend([(i,i+1,k+i+1,k+i),(2*k+i,3*k+i,3*k+i+1,2*k+i+1),(i,2*k+i,2*k+i+1,i+1),(k+i,k+i+1,3*k+i+1,3*k+i)])
        faces.extend([(0,k,3*k,2*k),(n,2*k+n,3*k+n,k+n)])
        mesh=bpy.data.meshes.new(name);mesh.from_pydata(vertices,[],faces);mesh.update();o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);o.data.materials.append(material)
    arcsolid('Curved oak reception cabinet',1.50,1.76,.04,1.02,oak)
    arcsolid('Flat solid-surface reception top',1.38,1.89,1.02,1.09,stone)
    for x in [-1.57,1.57]:box('Reception return',(x,.45,.53),(.26,.65,.98),oak,.018)

def credenza():
    box('Joinery carcass',(0,0,.48),(2.4,.48,.96),oak,.018)
    for x in [-.8,0,.8]:box('Recessed oak door',(x,-.25,.49),(.785,.025,.79),oak,.008)
    box('Stone worktop',(0,0,.99),(2.45,.52,.06),stone,.013)
    for x in [-.8,0,.8]:box('Finger pull',(x,-.266,.86),(.26,.008,.014),black,.003)

def shelf():
    for x in [-1.18,1.18]:box('Shelf support',(x,0,.66),(.035,.035,1.32),black,.005)
    for z in [.12,.66,1.2]:box('Oak floating shelf',(0,-.12,z),(2.4,.28,.035),oak,.008)
    for x in [-.9,-.6,.2,.6,.9]:
        cyl('Ceramic matcha vessel',(x,-.13,1.22),(x,-.13,1.39),.055,sage,verts=24)

def tabletop():
    cyl('Cafe table',(0,0,.69),(0,0,.74),.48,oak,verts=48)
    cyl('Cafe pedestal',(0,0,.04),(0,0,.69),.035,black)
    cyl('Cafe base',(0,0,.02),(0,0,.045),.28,black)

def glassarc():
    n=24;verts=[];faces=[];angles=[math.radians(-10+i*20/n) for i in range(n+1)]
    for z in [0,3.15]:
        for r in [5.985,6.015]:
            for a in angles:verts.append((r*math.sin(a),-r*math.cos(a),z))
    k=n+1
    for i in range(n):faces.extend([(i,i+1,k+i+1,k+i),(2*k+i,3*k+i,3*k+i+1,2*k+i+1),(i,2*k+i,2*k+i+1,i+1),(k+i,k+i+1,3*k+i+1,3*k+i)])
    faces.extend([(0,k,3*k,2*k),(n,2*k+n,3*k+n,k+n)])
    mesh=bpy.data.meshes.new('Curved laminated glass');mesh.from_pydata(verts,[],faces);mesh.update();o=bpy.data.objects.new('Pitch arena curved glazing',mesh);bpy.context.collection.objects.link(o);o.data.materials.append(clear)
    for z in [.035,3.15]:tube('Curved glazing rail',[(6*math.sin(a),-6*math.cos(a),z) for a in angles],.025,black,10)
    for a in [angles[0],angles[-1]]:box('Arena mullion',(6*math.sin(a),-6*math.cos(a),1.575),(.045,.045,3.15),black,.005)

def arenafloor():cyl('Circular oak arena',(0,0,.001),(0,0,.015),6.1,oak,verts=128)

def laptop():
    box('Laptop aluminium base',(0,0,.012),(.34,.235,.024),metal,.012)
    box('Keyboard well',(0,.015,.025),(.29,.12,.005),black,.005)
    for row in range(5):
        for col in range(12):box('Laptop key',(-.132+col*.024,-.027+row*.023,.029),(.020,.017,.004),black,.002)
    box('Trackpad',(0,-.078,.026),(.105,.055,.003),metal,.004)
    screen=box('Laptop screen',(0,.112,.14),(.34,.018,.245),black,.011)
    screen.rotation_euler.x=math.radians(-10)
    lcd=box('Integral LCD display',(0,.099,.142),(.305,.004,.205),black,.005);lcd.rotation_euler.x=math.radians(-10)
    path=QA/'remote_lcd.png'
    code='''from PIL import Image,ImageDraw,ImageFont
import sys
im=Image.new('RGB',(1400,940),(23,33,39));d=ImageDraw.Draw(im);f=lambda s:ImageFont.truetype(sys.argv[2],s)
d.rounded_rectangle((590,260,760,380),radius=15,outline=(153,174,177),width=8);d.polygon([(760,290),(830,260),(830,380),(760,350)],outline=(153,174,177),width=8);d.line((560,400,850,230),fill=(216,158,132),width=12)
d.text((700,500),'КАМЕРА ВЫКЛЮЧЕНА',font=f(48),anchor='mm',fill=(222,230,226));d.text((700,600),'ОЖИДАНИЕ СОБЕСЕДОВАНИЯ',font=f(30),anchor='mm',fill=(126,151,154));im.save(sys.argv[1])
'''
    subprocess.run(['python','-c',code,str(path),str(PROJECT/'Assets/Fonts/Onest-SemiBold.ttf')],check=True)
    display=mat('Remote laptop embedded display',(255,255,255),0,.28);node=display.node_tree.nodes.new('ShaderNodeTexImage');node.image=bpy.data.images.load(str(path));node.image.pack();p=display.node_tree.nodes['Principled BSDF'];p.inputs['Emission Strength'].default_value=.6
    for socket in ['Base Color','Emission Color']:display.node_tree.links.new(node.outputs['Color'],p.inputs[socket])
    lcd.data.materials.append(display);uv=lcd.data.uv_layers.active
    for polygon in lcd.data.polygons:
        if polygon.normal.y>-.9:continue
        polygon.material_index=1
        for li in polygon.loop_indices:
            v=lcd.data.vertices[lcd.data.loops[li].vertex_index].co;uv.data[li].uv=(v.x/.305+.5,v.z/.205+.5)

textures();REPORT={}
specs=[('f2_floor_field',floorfield),('f2_oak_floor_section',oakfield),('f2_ceiling_plain',ceilingplain),('f2_hatch_ceiling_panel',hatchpanel),('f2_hatch_lid',hatchlid),('f2_ceiling_light',lightstrip),('f2_door_portal',doorway),('f2_oak_desk',desks),('f2_credenza',credenza),('f2_matcha_shelf',shelf),('f2_cafe_table',tabletop),('f2_arena_glass_arc',glassarc),('f2_arena_oak_floor',arenafloor),('f2_laptop',laptop),('f2_intake_desk',intakecounter)]
specs.append(('f2_pitch_bench',inwardbench))
specs.extend([('f2_lounge_sofa',loungesofa),('f2_low_table',lowtable),('f2_acoustic_rug',acousticrug)])
for name,builder in specs:
    if os.environ.get('FITOUT_ONLY') and name not in os.environ['FITOUT_ONLY'].split(','):continue
    bpy.ops.wm.read_factory_settings(use_empty=True);fitmaterials();builder();export_cad(name)
    (QA/'metrics.json').write_text(json.dumps(REPORT,indent=2),encoding='utf-8')
    if name in ['f2_hatch_ceiling_panel','f2_laptop','f2_credenza','f2_intake_desk','f2_lounge_sofa','f2_low_table']:
        o=bpy.context.object;dims=tuple(o.dimensions);o.location.z-=min(v.co.z for v in o.data.vertices);render(name,o,dims)
print('FLOOR2_FITOUT_COMPLETE',len(REPORT))
