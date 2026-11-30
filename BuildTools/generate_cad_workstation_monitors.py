"""Blender 5.1: blender -b -P BuildTools/generate_cad_workstation_monitors.py"""
import math
import shutil
import subprocess
import tempfile
from pathlib import Path
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
MODELS = ROOT/'Assets/Models/Floor1_AAA'
HANDOFF = ROOT/'3D_Handoff_Floor1/04_out_glb_from_3d_chat'


def material(name, rgb, metallic, rough):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = True
    p = m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value = tuple(((v/255+.055)/1.055)**2.4 for v in rgb)+(1,)
    p.inputs['Metallic'].default_value = metallic
    p.inputs['Roughness'].default_value = rough
    return m


def finish(obj, name, mat, bevel=0):
    obj.name = name
    obj.data.materials.append(mat)
    if bevel:
        mod = obj.modifiers.new('Machined edges','BEVEL')
        mod.width, mod.segments = bevel, 3
        obj.modifiers.new('Face normals','WEIGHTED_NORMAL')
    return obj


def box(name, pos, size, mat, bevel):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    o=bpy.context.object
    o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return finish(o,name,mat,bevel)


def turned(name, a, b, r1, r2, mat, bevel=.001):
    d=Vector(b)-Vector(a)
    bpy.ops.mesh.primitive_cone_add(vertices=64,radius1=r1,radius2=r2,depth=d.length,location=(Vector(a)+Vector(b))/2)
    o=bpy.context.object
    o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    for p in o.data.polygons:
        p.use_smooth=len(p.vertices)==4
    return finish(o,name,mat,bevel)


def mesh(name, verts, faces):
    m=bpy.data.meshes.new(name)
    m.from_pydata(verts,[],faces)
    m.update()
    o=bpy.data.objects.new(name,m)
    bpy.context.collection.objects.link(o)
    return o


def monitor(w,h,top,curved,texture):
    frame=material('Anodized charcoal',(24,27,32),.75,.32)
    metal=material('Brushed alloy',(184,190,198) if curved else (79,84,93),.9,.24)
    glass=material('Screen_38' if curved else 'Screen_27_Vert',(255,255,255),0,.14)
    p=glass.node_tree.nodes.get('Principled BSDF')
    tex=glass.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image=bpy.data.images.load(str(texture))
    for socket in ('Base Color','Emission Color'):
        glass.node_tree.links.new(tex.outputs['Color'],p.inputs[socket])
    p.inputs['Emission Strength'].default_value=1.15
    # Sweep the panel cross section. The last strip is the display itself.
    verts=[]
    faces=[]
    n=24 if curved else 1
    for i in range(n+1):
        u=i/n
        for width,z,depth in ((w-.012,top-h+.006,.002),(w-.012,top-h+.006,0),
                (w,top-h,0),(w,top-h,.017),(w,top,.017),(w,top,0),
                (w-.012,top-.006,0),(w-.012,top-.006,.002)):
            x=(u-.5)*width
            verts.append((x,depth-(2.3-math.sqrt(2.3**2-x*x) if curved else 0),z))
        if i:
            for j in range(8):
                k=(j+1)%8
                faces.append(((i-1)*8+j,(i-1)*8+k,i*8+k,i*8+j))
    # The closing strip runs down then right, giving the glass a -Y normal.
    o=mesh('OLED assembly',verts,faces)
    o.data.materials.append(frame); o.data.materials.append(glass)
    uv=o.data.uv_layers.new()
    for poly in o.data.polygons:
        if poly.index%8==7:
            poly.material_index=1
            for li in poly.loop_indices:
                vi=o.data.loops[li].vertex_index
                uv.data[li].uv=(vi//8/n,1 if vi%8==7 else 0)
    for sign in (-1,1):
        x=sign*(w/2-.003)
        y=-(2.3-math.sqrt(2.3**2-x*x)) if curved else 0
        box('Side rail',(x,y+.008,top-h/2),(.006,.016,h-.001),frame,.0008)
    mid=top-h*.59
    box('VESA back cover',(0,.023,mid),(.18,.034,.12),frame,.008)
    for i in range(12):
        box('Vent louvre',((i-5.5)*.012,.041,mid+.03),(.008,.003,.026),metal,.001)
    box('Foot',(0,.034,.006),(.29 if curved else .20,.18,.012),metal,.005)
    for x in (-.013,.013):
        turned('Neck rail',(x,.065,.012),(x,.046,mid),.011,.007,metal)
    box('Cable aperture bridge',(0,.061,.039),(.033,.018,.017),metal,.003)
    turned('Tilt hinge',(-.043,.045,mid),(.043,.045,mid),.017,.017,metal)


def export(name, lamp=False):
    path=(MODELS/'Arch_Detail' if lamp else MODELS)/(name+'.glb')
    bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',export_apply=True)
    if not lamp:
        shutil.copy2(path,HANDOFF/path.name)
    bpy.ops.wm.read_factory_settings(use_empty=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
with tempfile.TemporaryDirectory() as tmp:
    subprocess.run(['python',str(ROOT/'BuildTools/draw_workstation_screens.py'),tmp],check=True)
    monitor(.89,.382,.54,True,Path(tmp)/'ide.png')
    export('f1_monitor_38')
    monitor(.34,.5655,.58,False,Path(tmp)/'terminal.png')
    export('f1_monitor_27_vert')

brass=material('Satin brass',(176,137,77),.82,.27)
enamel=material('British racing green',(22,67,51),.46,.24)
bulb=material('Opal diffuser',(250,222,173),0,.25)
p=bulb.node_tree.nodes.get('Principled BSDF')
p.inputs['Emission Color'].default_value=(1,.51,.20,1)
p.inputs['Emission Strength'].default_value=1.6
turned('Ballasted plinth',(0,0,0),(0,0,.014),.063,.063,brass,.003)
turned('Stepped foot',(0,0,.014),(0,0,.026),.059,.033,brass)
turned('Raked upright',(0,0,.025),(0,.032,.252),.008,.006,brass)
turned('Cantilever',(0,.032,.252),(0,-.042,.285),.006,.006,brass)
turned('Shade cap',(0,-.042,.276),(0,-.042,.296),.027,.014,brass)
turned('Spun enamel shade',(0,-.042,.208),(0,-.042,.277),.081,.026,enamel,.003)
turned('Rolled brass lip',(0,-.042,.204),(0,-.042,.209),.082,.082,brass)
turned('Warm inner lens',(0,-.042,.202),(0,-.042,.204),.076,.076,bulb)
export('f1_cad_desk_lamp',True)
