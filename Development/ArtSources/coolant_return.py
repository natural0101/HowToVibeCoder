"""Round the two exposed cooling runs down to their service collars, in metres."""
import math
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import office_joinery as j

copper = j.finish("Braided copper coolant circuit", (.412543, .122139, .040915), .28, .88)
titanium = j.finish("Brushed titanium", (.158961, .219526, .254152), .32, .84)
seal = j.finish("Gunmetal anodized", (.008023, .01096, .014444), .30, .7)


def elbow(x):
    # Tangent leaves the straight trunk at Y=210 mm and ends vertically at 70 mm.
    radius, bore, steps, n = .14, .055, 12, 24
    vertices, faces = [], []
    for i in range(steps+1):
        a = i * math.pi / (2*steps)
        for k in range(n):
            angle = math.tau * k/n
            r = radius + bore*math.sin(angle)
            vertices.append((x+bore*math.cos(angle), -r*math.sin(a), .07+r*math.cos(a)))
            if i:
                start = (i-1)*n
                u, v = start+k, start+(k+1)%n
                faces.append((u, v, v+n, u+n))
    faces.extend((tuple(reversed(range(n))), tuple(range(steps*n, (steps+1)*n))))
    mesh = j.bpy.data.meshes.new("Quarter bend")
    mesh.from_pydata(vertices, [], faces)
    obj = j.bpy.data.objects.new(mesh.name, mesh)
    j.bpy.context.collection.objects.link(obj)
    j.bpy.ops.object.select_all(action="DESELECT")
    j.bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    for poly in mesh.polygons:
        poly.use_smooth = len(poly.vertices) == 4
    j.add(copper)
    j.turned(x, -radius, .062, .066, .016, titanium, .0015)
    j.turned(x, -radius, .040, .071, .028, seal, .002)
    j.turned(x, -radius, .020, .114, .012, titanium, .0015)
    for i in range(6):
        a = math.tau*i/6
        j.bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=.009, depth=.010,
            location=(x+.091*math.cos(a), -radius+.091*math.sin(a), .031))
        j.add(seal)


j.slab((0, -.14, .007), (.756, .28, .014), seal, .003)
for offset in (-.22, .22):
    elbow(offset)
j.export("Floor3_CAD/f3_coolant_return.glb")
