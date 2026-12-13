"""Short segments of a suspended circular track outside the Max lift pocket.
Blender 5.1, factory startup. Local origin is the centre of the sliding ceiling hatch.
"""
from pathlib import Path
import math
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, finish, turned, export

shell = finish('Dark anodised aluminium', (.054,.061,.066), .36, .45)
satin = finish('Brushed bronze reveal', (.59,.365,.162), .36, .67)
glass = finish('Frosted acrylic', (.92,.89,.79), .37, glow=(.95,.86,.69))
wire = finish('Suspension wire', (.22,.23,.24), .47, .69)
radius = 4.66


def arc(name, r0, r1, bottom, top, start, end, mat, steps=32):
    verts, faces = [], []
    for i in range(steps+1):
        a = math.radians(start + (end-start)*i/steps)
        for r,z in ((r0,bottom),(r1,bottom),(r1,top),(r0,top)):
            verts.append((math.sin(a)*r,-math.cos(a)*r,z))
        if i:
            for j in range(4):
                p, q = (i-1)*4+j, (i-1)*4+(j+1)%4
                faces.append((p,q,q+4,p+4))
    n = 4*steps
    faces.extend([(3,2,1,0),(n,n+1,n+2,n+3)])
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],[tuple(reversed(f)) for f in faces])
    ob = bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    add(mat)


arc('Curved channel',4.548,4.772,3.789,3.882,-12,12,shell)
arc('Reveal',4.546,4.774,3.772,3.789,-12,12,satin)
arc('Diffuser',4.558,4.762,3.739,3.772,-11.94,11.94,glass)
arc('Inner baffle',4.546,4.568,3.715,3.745,-12,12,shell)
arc('Outer baffle',4.752,4.774,3.715,3.745,-12,12,shell)
for i in [-12,-6,0,6,12]:
    arc('Recess divider',4.568,4.752,3.715,3.739,i-.11,i+.11,shell,1)
for angle in [-8.65,8.65]:
    a = math.radians(angle)
    x,y = radius*math.sin(a), -radius*math.cos(a)
    turned(x,y,4.11,.007,.42,wire)
    turned(x,y,3.913,.022,.062,satin,.002)
    turned(x,y,4.297,.021,.036,satin,.002)
    turned(x,y,4.327,.055,.026,shell,.002)
export('Floor2_CAD/f2_pitch_arc_light.glb')
