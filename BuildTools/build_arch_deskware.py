import bpy, math
from pathlib import Path
out=Path.cwd()/'Assets/Models/Floor1_AAA/Arch_Detail'
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
def finish(name,color,metal=0):
    m=bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
    p=m.node_tree.nodes.get("Principled BSDF"); p.inputs['Base Color'].default_value=(*color,1); p.inputs['Metallic'].default_value=metal
    return m
ivory=finish('Bone porcelain',(.78,.71,.55)); paper=finish('Paper edges',(.71,.65,.50)); green=finish('Forest bookcloth',(.026,.085,.069)); brass=finish('Oxidised brass',(.39,.22,.074),.75); coffee=finish('Espresso',(.026,.012,.005))
def box(name,xyz,size,m,r):
    bpy.ops.mesh.primitive_cube_add(size=1,location=xyz); o=bpy.context.object;o.name=name;o.dimensions=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(m)
    b=o.modifiers.new('Edge radius','BEVEL');b.width=r;b.segments=3
    o.modifiers.new('Normals','WEIGHTED_NORMAL')
def export(name):
    bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',export_apply=True);bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
box('Bookcloth cover',(0,0,.009),(.14,.195,.018),green,.004)
box('Pages',(.002,0,.016),(.134,.187,.013),paper,.002)
box('Top cover',(0,0,.024),(.14,.195,.003),green,.002)
for i in range(12):
    bpy.ops.mesh.primitive_torus_add(major_segments=16,minor_segments=6,major_radius=.009,minor_radius=.0012,location=(-.065,-.081+i*.0145,.019),rotation=(math.pi/2,0,0));bpy.context.object.data.materials.append(brass)
export('spiral_ledger')
# Lathed ceramic wall, lip, glazed interior and liquid surface.
profile=[(0,0),(.031,0),(.034,.006),(.040,.090),(.039,.094),(.036,.094),(.034,.088),(.032,.014),(0,.014)]
v=[];f=[]
for r,h in profile:
    for i in range(48):
        a=i*math.tau/48;v.append((r*math.cos(a),r*math.sin(a),h))
for j in range(len(profile)-1):
    for i in range(48):
        k=(i+1)%48;f.append((48*j+i,48*j+k,48*(j+1)+k,48*(j+1)+i))
me=bpy.data.meshes.new('Porcelain');me.from_pydata(v,[],f);o=bpy.data.objects.new('Cup',me);bpy.context.collection.objects.link(o);me.materials.append(ivory)
for p in me.polygons:p.use_smooth=True
bpy.ops.mesh.primitive_torus_add(major_radius=.024,minor_radius=.006,location=(.041,0,.052),rotation=(math.pi/2,0,0));bpy.context.object.data.materials.append(ivory)
bpy.ops.mesh.primitive_cylinder_add(vertices=48,radius=.0355,depth=.002,location=(0,0,.077));bpy.context.object.data.materials.append(coffee)
export('porcelain_cup')

# Lift indicator. All engraved cells share a single mesh at export.
housing=finish('Oxidised stainless',(.057,.061,.064),.76)
glass=finish('Smoked instrument glass',(.009,.006,.006),.31)
red=finish('Amber red LED',(.95,.032,.008))
shader=red.node_tree.nodes.get('Principled BSDF')
shader.inputs['Emission Color'].default_value=(1,.023,.004,1)
shader.inputs['Emission Strength'].default_value=2.3
box('Recessed transom cassette',(0,0,0),(.58,.055,.195),housing,.012)
box('Smoked lens',(0,-.032,0),(.55,.015,.165),glass,.009)
glyphs={'E':['111','100','110','100','111'],'R':['110','101','110','101','101']}
for letter,char in enumerate('ERR'):
    for row,line in enumerate(glyphs[char]):
        for col,cell in enumerate(line):
            if cell=='1':
                box('LED',((letter*4+col-5)*.023,-.042,(2-row)*.024),(.018,.004,.018),red,.003)
export('lift_indicator_err')

# A4 case files, a folded steel clip and the pad at actual sheet size.
kraft=finish('Kraft folder',(.42,.23,.10)); ochre=finish('Ochre paper',(.78,.56,.19))
for i in range(2):
    h=.012*i
    box('Folder',(.007*i,0,h+.004),(.221,.307,.008),kraft,.003)
    box('Documents',(.007*i,0,h+.009),(.212,.296,.005),paper,.002)
box('Clipboard',(.008,-.005,.027),(.223,.308,.005),green,.004)
box('Clip',(.008,.125,.035),(.079,.024,.011),brass,.004)
export('intake_folders')
box('Gummed sheets',(0,0,.0035),(.068,.068,.007),ochre,.001)
export('memo_pad')
strip=finish('Graphite sockets',(.037,.043,.045))
box('Power bar',(0,0,.023),(.275,.065,.046),ivory,.008)
for x in [-.084,0,.084]:
    bpy.ops.mesh.primitive_cylinder_add(vertices=20,radius=.025,depth=.002,location=(x,0,.047))
    bpy.context.object.data.materials.append(strip)
    for dx in [-.009,.009]:
        bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=.003,depth=.002,location=(x+dx,0,.049))
        bpy.context.object.data.materials.append(brass)
export('power_bar')

steel=finish('Satin stainless',(.32,.35,.38),.78)
box('Brushed face',(0,0,0),(.203,.020,.474),steel,.009)
box('Badge window',(0,-.013,-.142),(.142,.008,.076),glass,.005)
def stroke(name,x,z,dx,dz,material):
    box(name,(x,-.024,z),(.008,.003,(dx*dx+dz*dz)**.5),material,.001)
    bpy.context.object.rotation_euler.y=math.atan2(dx,dz)
for z,d in [(.065,1),(-.032,-1)]:
    bpy.ops.mesh.primitive_cylinder_add(vertices=40,radius=.036,depth=.012,location=(0,-.014,z),rotation=(math.pi/2,0,0));bpy.context.object.data.materials.append(housing)
    for sign in [-1,1]:stroke('Direction',sign*.007,z,sign*.014,-d*.014,ivory)
for dx in [-.03,.03]:stroke('Fault cross',0,.163,dx,.03,red)
export('lift_call_station')

# Metre-wide stock, scalable in plan while retaining the 32 mm edge depth.
edge=finish('Brushed champagne bronze',(.43,.245,.090),.78)
box('Bevelled escutcheon',(0,0,0),(1,.032,.40),edge,.009)
export('plaque_bezel')
bpy.ops.mesh.primitive_cylinder_add(vertices=24,radius=.008,depth=.006,rotation=(math.pi/2,0,0))
o=bpy.context.object;o.name='Countersunk screw';o.data.materials.append(steel)
b=o.modifiers.new('Machined edge','BEVEL');b.width=.001;b.segments=2
box('Slot',(0,-.0032,0),(.010,.001,.0016),housing,.0003)
export('plaque_pin')
