"""Build the two single-sided North Lift combat props in metres."""
from pathlib import Path
from math import cos, sin, tau
import bpy
import bmesh

out = Path(__file__).resolve().parents[1] / "Assets/Models/Floor1_CAD/Combat"
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

def finish(name, rgb, metal, rough, glow=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = True
    p = m.node_tree.nodes.get("Principled BSDF")
    for key, val in [("Base Color", (*rgb,1)), ("Metallic",metal), ("Roughness",rough),
                     ("Emission Color",(*rgb,1)), ("Emission Strength",glow)]:
        p.inputs[key].default_value = val
    return m

gun = finish("Graphite titanium", (.075,.09,.105), .85,.29)
edge = finish("Diamond cut alloy", (.35,.4,.42), .92,.23)
white = finish("Ceramic armour", (.66,.72,.72), .52,.33)
red = finish("Vermilion enamel", (.56,.025,.01), .61,.3)
eye = finish("Scanner ruby", (1,.004,.012), .25,.18,5)
hot = finish("Ion amber", (1,.28,.026), .2,.24,6)

def shell(name, rings, material, bevel=.001):
    n = len(rings[0])
    faces = [tuple(reversed(range(n))),tuple(range((len(rings)-1)*n,len(rings)*n))]
    for j in range(len(rings)-1):
        for i in range(n):
            a=j*n+i
            b=j*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(sum(rings,[]),[],faces)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(material)
    mod=obj.modifiers.new("Machined edges","BEVEL")
    mod.width=bevel
    mod.segments=2
    obj.modifiers.new("Face normals","WEIGHTED_NORMAL")
    return obj

def profile(name, sections, mat, x=0,z=0,n=40):
    return shell(name,[[(x+r*cos(i*tau/n),-d,z+r*sin(i*tau/n)) for i in range(n)] for d,r in sections],mat)

def export(name):
    bpy.ops.export_scene.gltf(filepath=str(out/(name+".glb")),export_apply=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()

profile("Motor casing",[(-.313,.041),(-.267,.049),(.14,.049),(.182,.045)],gun)
profile("Ogive",[(.18,.045),(.215,.04),(.258,.029),(.303,.014),(.337,.001)],edge)
profile("Arming collar",[(.103,.05),(.147,.05)],red)
for d in [-.26,-.244,.15]:
    profile("Lock ring",[(d,.05),(d+.006,.05)],edge)
profile("Venturi",[(-.313,.041),(-.314,.034),(-.287,.021)],edge)
profile("Motor throat",[(-.289,.02),(-.288,.02)],hot)
for i in range(4):
    fin=shell("Swept stabilizer",[[(r,-d,w) for r,d in [(.043,-.13),(.096,-.263),(.095,-.302),(.044,-.278)]] for w in [-.0025,.0025]],gun)
    fin.rotation_euler.y=i*tau/4
export("f1_boss_rocket")

def plate(name, width, length, levels, mat):
    outline=[(-.52,1),(.52,1),(1,.44),(.85,-.72),(.45,-1),(-.45,-1),(-.85,-.72),(-1,.44)]
    return shell(name,[[(x*width*k,-y*length*k,h) for x,y in outline] for h,k in levels],mat,.002)
plate("Ballistic keel",.152,.185,[(-.069,.71),(-.035,1),(.025,1)],gun)
plate("Ceramic carapace",.147,.18,[(.024,1),(.061,.91),(.081,.6)],white)
plate("Dorsal access panel",.082,.12,[(.077,.85),(.086,.78)],gun)
for side in [-1,1]:
    x=side*.208
    profile("Duct armour",[(-.125,.043),(-.098,.067),(.083,.067),(.112,.055),(.108,.045)],gun,x,n=12)
    profile("Intake lip",[(.096,.063),(.115,.057),(.113,.045)],white,x,n=12)
    profile("Exhaust", [(-.127,.035),(-.126,.035)],hot,x)
    for j in range(5):
        blade=shell("Intake vane", [[(x+r*cos(j*tau/5+w),-d,r*sin(j*tau/5+w)) for r,w in [(.009,0),(.045,.3),(.045,.55),(.009,.5)]] for d in [.11,.113]],edge)
profile("Optical bezel",[(.157,.037),(.188,.033)],gun,z=-.009,n=12)
profile("Crimson optic",[(.188,.026),(.194,.022)],eye,z=-.009)
profile("Pulse emitter",[(-.059,.022),(.084,.027),(.106,.019)],edge,z=-.073,n=8)
export("f1_boss_drone")
