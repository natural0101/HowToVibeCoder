"""F3, removable ventilated enclosure for the sixteen upper GPU racks.
Blender 5.1, factory-empty background session. No textures, lights, labels or colliders.
All dimensions below are in millimetres in the ORIGINAL RACK'S UNITY LOCAL AXES.
"""
from pathlib import Path
import math
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import office_joinery as j

(j.ROOT / "Floor3_CAD").mkdir(parents=True, exist_ok=True)
titanium = j.finish("Satin titanium skin", (.226, .288, .316), .36, .44)
graphite = j.finish("Folded graphite grille", (.032, .046, .057), .5, .21)
copper = j.finish("Brushed copper catches", (.576, .216, .072), .35, .63)
batches = {mat: ([], []) for mat in (titanium, graphite, copper)}


def prism(profile, delta, material):
    """Folded sheet profile as a solid with proper end caps. Reflect X once on export."""
    vertices, faces = batches[material]
    # Blender coordinates (-X,-Z,Y) map to (X,Y,Z) in this project's glTF importer.
    def blender(x, y, z):
        return (-x*.001, -z*.001, y*.001)

    points = [blender(*p) for p in profile]
    vector = blender(*delta)
    # Prism normals must point outwards on both mirrored side doors.
    area = [0., 0., 0.]
    for p, q in zip(points, points[1:]+points[:1]):
        for i in range(3):
            a, b = (i+1)%3, (i+2)%3
            area[i] += p[a]*q[b]-p[b]*q[a]
    volume = sum(a*b for a,b in zip(area, vector))*.5
    assert abs(volume) > 1e-10
    if volume < 0:
        points.reverse()
    n, start = len(points), len(vertices)
    vertices.extend(points)
    vertices.extend(tuple(a+b for a,b in zip(point, vector)) for point in points)
    faces.append(tuple(range(start+n-1, start-1, -1)))
    faces.append(tuple(range(start+n, start+2*n)))
    for i in range(n):
        a, b = start+i, start+(i+1)%n
        faces.append((a, b, b+n, a+n))


def upright(profile, y0, y1, material):
    prism([(x, y0, z) for x,z in profile], (0, y1-y0, 0), material)


def blade_row(origin, span):
    # Twenty-four true open vanes, four per 310 mm tray pitch. Folded drip edge
    # catches the existing aisle light, the gap looks into the actual interior.
    for i in range(24):
        y = 170+i*77.5
        blade = [(0, 69), (6, 72), (37, 16), (37, 4), (31, 4), (31, 14)]
        prism([origin(u, y+v) for u,v in blade], span, graphite)


def side_skin(s):
    def rail(profile, y0=70, y1=2130, material=titanium):
        upright([(s*x,z) for x,z in profile], y0, y1, material)

    # Real rails stop at |Z|=402.5. Stay 1.5 mm inside them, leaving both front
    # and back uprights visible. The centre fold forms a recessed latch channel.
    rail([(461,56), (495,56), (503,64), (503,253), (492,264),
          (492,331), (503,342), (503,394), (496,401), (461,401)])
    rail([(461,-401), (495,-401), (503,-393), (503,-342), (495,-334), (461,-334)])
    for base in (70,2030):
        rail([(461,-334),(490,-334),(490,56),(461,56)], base, base+100)
    blade_row(lambda u,y: (s*(462+u), y, -334), (0,0,390))
    # A thin copper edge identifies the service side, never another powered LED.
    rail([(503,77), (505,77), (505,88), (503,88)], 107, 2093, copper)
    for y in (355,1845):
        rail([(492,273),(500,273),(503,276),(503,319),(500,322),(492,322)],
             y-64, y+64, graphite)
        rail([(503,285),(508,285),(511,288),(511,307),(508,310),(503,310)],
             y-31, y+31, copper)


def coupling(x, y0, y1):
    # Land the existing Ø52 copper riser on the bottom and top deck via a
    # compression fitting. No new pipe occupying the donor's centreline.
    def collar(y, height, radius, sides, material):
        cross = [(x+radius*math.cos(math.tau*i/sides),
                  -360+radius*math.sin(math.tau*i/sides)) for i in range(sides)]
        upright(cross, y, y+height, material)
    collar(y0, 23, 31, 12, titanium)
    collar(y0+23, y1-y0-46, 37, 6, copper)
    collar(y1-23, 23, 31, 12, titanium)


for sign in (-1, 1):
    side_skin(sign)
    coupling(sign*390, 70, 150)
    coupling(sign*390, 2050, 2130)
    # Leave an inspection slot on either side of the rear screen: the original
    # copper risers remain visible and the airflow path is not a painted grid.
    upright([(sign*x,z) for x,z in [(297,-413), (326,-413), (326,-450),
             (320,-456), (297,-456)]], 70, 2130, titanium)

for base in (70, 2030):
    upright([(-297,-413), (297,-413), (297,-450), (-297,-450)], base, base+100, titanium)
blade_row(lambda u,y: (-297, y, -413-u), (594,0,0))

for mat, (vertices, faces) in batches.items():
    mesh = j.bpy.data.meshes.new(mat.name)
    mesh.from_pydata(vertices, [], faces)
    mesh.uv_layers.new(name="UVMap")
    obj = j.bpy.data.objects.new(mat.name, mesh)
    j.bpy.context.collection.objects.link(obj)
    j.bpy.ops.object.select_all(action="DESELECT")
    j.bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    j.add(mat)
j.export("Floor3_CAD/f3_rack_service_skin.glb")
