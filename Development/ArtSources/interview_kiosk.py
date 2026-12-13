"""Freestanding confirmation terminal, F2. Run with Blender 5.1, factory-empty.
Dimensions in millimetres, Unity local axes. The front looks towards +Z.
The fitted screen takes live Unity text; no lettering baked into the model.
"""
from pathlib import Path
import math
import sys

SIN, COS = math.sin(math.radians(12)), math.cos(math.radians(12))


def head(x, v, d):
    """Origin at the centre of the LCD surface, positive depth towards viewer."""
    return x, 1370 + COS*v + SIN*d, -SIN*v + COS*d


def sole(x, z, y):
    return x, y, z


def contour(width, height, radius, steps):
    """Rounded rectangle, CCW. Fall back to an actual circle for button caps."""
    a, b = width/2 - radius, height/2 - radius
    assert min(a, b) >= 0 and radius > 0
    if a == b == 0:
        for i in range(steps*4):
            t = math.tau*i/(steps*4)
            yield radius*math.cos(t), radius*math.sin(t)
        return
    assert min(a, b) > 0
    for side, (sx, sy) in enumerate(((1,1), (-1,1), (-1,-1), (1,-1))):
        for i in range(steps+1):
            t = (side + i/steps)*math.pi/2
            yield sx*a + radius*math.cos(t), sy*b + radius*math.sin(t)


def build():
    pieces = []

    def press(frame, mat, x, y, rings, steps=4):
        # Successive tangent rings form a drafted shell, including the edge rolls.
        points = []
        faces = []
        for k, (depth, width, height, radius) in enumerate(rings):
            section = [frame(x+u, y+v, depth) for u, v in contour(width, height, radius, steps)]
            n = len(section)
            assert len(points) == k*n
            points.extend(section)
            if not k:
                faces.append(tuple(reversed(range(n))))
                continue
            for i in range(n):
                a, b = (k-1)*n+i, (k-1)*n+(i+1)%n
                faces.append((a, b, b+n, a+n))
        faces.append(tuple(range(len(points)-n, len(points))))
        # The imported X reflection flips winding. Horizontal pressings also
        # exchange the vertical and depth axes; the two changes cancel out.
        if frame is head:
            faces = [f[::-1] for f in faces]
        pieces.append((mat, [(-a*.001, -c*.001, b*.001) for a,b,c in points], faces))

    # Screw-down plinth with a shadow gap and a narrow bright edge.
    press(sole, 'ink', 0, -4, [(0,330,254,66), (8,330,254,66)])
    press(sole, 'bronze', 0, -4, [(8,350,274,76), (14,350,274,76),
                                (19,342,266,72), (24,298,222,58)])
    press(sole, 'alloy', 0, -4, [(24,298,222,58), (26,294,218,56)])
    press(sole, 'ink', 0, -4, [(26,176,112,34), (40,166,102,29), (43,160,96,26)])

    # Rounded fin in smoked ash between two bronze rails. Its lower reveal
    # follows the chamfer in the plinth. The narrow carrier fits the underside
    # of the tilted head exactly, without extending through the bezel.
    press(sole, 'wood', 0, -4, [(43,154,90,25), (1128,130,80,22)])
    for side in (-1,1):
        def rail(u, v, y):
            return u + side*(69-12*(y-43)/1085), y, v
        press(rail, 'bronze', 0, -4, [(43,20,78,9), (1128,20,68,9)])
    press(sole, 'alloy', 0, -4, [(1128,136,82,23), (1132,136,82,23)])
    press(sole, 'ink', 0, -4, [(1132,136,82,23), (1143,124,78,21)])
    def knuckle(x, z, t):
        height = 1370 + (SIN*z - 190)/COS
        return x, 1143 + t*(height-1143), z
    press(knuckle, 'ink', 0, 20.5, [(0,102,16,6), (1,102,16,6)])

    # Cast back, bronze return, metal binding and a single low-reflection LCD.
    press(head, 'bronze', 0, -30, [(-56,408,260,32), (-54,419,271,37),
                                  (-37,460,312,34), (-29,468,320,31), (-13,468,320,31)], 7)
    press(head, 'alloy', 0, -30, [(-13,468,320,31), (-9,468,320,31), (-6,462,314,28)], 7)
    press(head, 'ink', 0, -30, [(-6,462,314,28), (-4,462,314,28), (-3,460,312,27)], 7)
    press(head, 'lcd', 0, 0, [(-3,416,212,14), (-1,416,212,14), (0,414,210,13)], 6)
    # A recessed card slot under a single opal status light. The diffuser has
    # its own material so a Unity property block can change just this part.
    press(head, 'bronze', 124, -155, [(-3,112,16,6), (0,110,14,5)], 3)
    press(head, 'lcd', 124, -155, [(0,100,6,2), (1,100,6,2)], 3)
    press(head, 'signal', 124, -134, [(-3,58,8,3), (0,56,6,2)], 4)
    # Separate tactile key, satin rim, ink cap, inlaid check mark.
    press(head, 'alloy', -160, -146, [(-3,48,48,24), (1,48,48,24), (3,44,44,22)], 9)
    press(head, 'ink', -160, -146, [(3,37,37,18.5), (5,37,37,18.5), (6,35,35,17.5)], 9)
    # One continuous concave inlay; no coplanar overlapping logo strokes.
    mark = [(-10, -1), (-8, 1), (-3,-4), (8,7), (10,5), (-3,-8)]
    n = len(mark)
    points = [head(-160-x,-146+y,d) for d in (6,6.6) for x,y in mark]
    faces = [tuple(range(n)), tuple(reversed(range(n, 2*n)))]
    for i in range(n):
        k = (i+1)%n
        faces.append((k,i,i+n,k+n))
    pieces.append(('alloy', [(-a*.001,-c*.001,b*.001) for a,b,c in points], faces))
    return pieces


def export(geometry):
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import office_joinery as j
    (j.ROOT / "Floor2_CAD").mkdir(parents=True, exist_ok=True)
    finishes = {
        'wood': j.wood, 'bronze': j.dark, 'alloy': j.metal, 'ink': j.ceramic,
        'lcd': j.finish("Interview glass", (.009,.017,.022), .34, .05),
        'signal': j.finish("Interview signal", (.032,.034,.033), .62, glow=(.14,.20,.27)),
    }
    for key, mat in finishes.items():
        vertices, polygons = [], []
        for choice, points, faces in geometry:
            if choice != key:
                continue
            offset = len(vertices)
            vertices.extend(points)
            polygons.extend(tuple(offset+i for i in face) for face in faces)
        mesh = j.bpy.data.meshes.new(key)
        mesh.from_pydata(vertices, [], polygons)
        mesh.update()
        obj = j.bpy.data.objects.new(key, mesh)
        j.bpy.context.collection.objects.link(obj)
        j.bpy.context.view_layer.objects.active = obj
        j.add(mat)
    j.export("Floor2_CAD/f2_interview_kiosk.glb")


if __name__ == "__main__":
    export(build())
