"""F3 broker archive. Blender 5.1, factory-empty background session only.

All dimensions are metres. Along the existing wall use scene X, height and
projection from Z=23.80 into the room. Keep three archival units in place.
"""
from pathlib import Path
import math
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import office_joinery as j

(j.ROOT / "Floor3_CAD").mkdir(parents=True, exist_ok=True)
ink, bronze, brass, oak, opal = j.ceramic, j.dark, j.metal, j.wood, j.light
stone = j.finish("Honed oyster limestone", (.48, .43, .35), .59)
sage = j.finish("Celadon book cloth", (.155, .273, .241), .74)
linen = j.finish("Unbleached vellum", (.71, .66, .52), .78)
drawer_centres = (-22., -18., -14.)
origin = -16.


def box(lo, hi, base, top, back, front, material, bevel=0):
    """Front is the furthest point into the room. Blender -Y becomes Unity -Z at yaw 180."""
    assert -25.501 < lo < hi < -6.999 and 0 <= base < top <= 3.301
    assert 0 <= back < front <= 1.201
    if base < 2.101 and front > .56:
        for x in drawer_centres:
            assert hi <= x-.54+.0001 or lo >= x+.54-.0001, (lo, hi, x)
    j.slab(((hi+lo)/2-origin, -(back+front)/2, (base+top)/2),
           (hi-lo, front-back, top-base), material, bevel)


def extrusion(name, vertices, faces, material, bevel=0):
    mesh = j.bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    obj = j.bpy.data.objects.new(name, mesh)
    j.bpy.context.collection.objects.link(obj)
    j.bpy.ops.object.select_all(action="DESELECT")
    j.bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    j.add(material, bevel)


def fins(lo, hi, y0, y1, depth, count):
    # Rebated, chamfered timber blades over a dark ground. Side light catches
    # the alternating chamfers even along the oblique approach from the lift.
    pitch = (hi-lo)/count
    vertices, faces = [], []
    w = pitch*.32
    # Six-sided section, not 41 fully bevelled boxes. Front facets are 11 mm wide.
    for i in range(count):
        x = lo+pitch*(i+.5)-origin
        k = len(vertices)
        for z in (y0, y1):
            for dx, d in ((-w, 0), (-w, .064), (-w+.011, .075),
                          (w-.011, .075), (w, .064), (w, 0)):
                vertices.append((x+dx, -depth-d, z))
        faces.append(tuple(range(k+5, k-1, -1)))
        faces.append(tuple(range(k+6, k+12)))
        for p in range(6):
            a, b = k+p, k+(p+1)%6
            faces.append((a, b, b+6, a+6))
    extrusion("Fluted end", vertices, faces, oak)


def credenza(lo, hi, count):
    # Rear carcass, recessed toe, finger channel, no protruding handles.
    box(lo, hi, .002, .089, .52, 1.037, bronze)
    box(lo, hi, .089, .875, .52, 1.091, bronze)
    for i in range(count):
        x = lo+(hi-lo)*i/count
        box(x+.004, x+(hi-lo)/count-.004, .096, .82, 1.091, 1.134, oak, .005)
    box(lo, hi, .823, .835, 1.091, 1.122, brass)
    box(lo, hi, .875, .919, .52, 1.20, stone, .007)


def folios(x, base, front, count, reverse=False):
    # A short run of bound daily ledgers between folded bookends.
    for i in range(count):
        h = base+(.319 if i < count-1 else .284)
        cloth = (sage, ink, sage, sage, bronze)[(count-i if reverse else i) % 5]
        box(x, x+.063, base, h, front-.244, front, cloth)
        box(x+.008, x+.055, h-.117, h-.082, front, front+.002, linen)
        box(x+.003, x+.06, h-.048, h-.043, front, front+.002, brass)
        x += .066
    box(x, x+.008, base, base+.221, front-.208, front-.012, bronze)
    box(x+.008, x+.091, base, base+.008, front-.208, front-.012, bronze)


def tray(x, base, levels):
    # Tabloid-width archive trays. Paper rests on the beds, never on a vertical
    # surface. A simple folded brass tab does not suggest a clickable screen.
    for level in range(levels):
        h = base+.103*level
        box(x-.224, x+.224, h, h+.012, .70, 1.045, ink, .003)
        for side in (-1, 1):
            edge = x+side*.218
            box(edge-.006, edge+.006, h+.012, h+.103, .70, 1.025, ink)
        box(x-.212, x+.212, h+.012, h+.089, .70, .713, ink)
        box(x-.212, x+.212, h+.012, h+.048, 1.024, 1.042, ink)
        box(x-.048, x+.048, h+.026, h+.043, 1.042, 1.048, brass)
        if level == levels-1:
            box(x-.173, x+.173, h+.012, h+.055, .731, 1.005, linen)
            box(x-.179, x+.179, h+.055, h+.062, .727, 1.01, sage)


def archive_bay(x, mirrored):
    lo, hi = x-1.385, x+1.385
    credenza(lo, hi, 4)
    # Continuous opaque liners close the gap down to the working surface.
    box(lo, hi, .919, 2.13, .52, .554, ink)
    box(lo, hi, 1.482, 1.52, .554, 1.055, oak, .004)
    box(lo+.009, hi-.009, 1.493, 1.504, 1.055, 1.06, brass)
    box(lo+.052, hi-.052, 1.466, 1.482, .914, .947, opal)
    side = -1 if mirrored else 1
    tray(x+side*.86, .919, 3 if mirrored else 2)
    folios(x-side*.87-.201, 1.52, .961, 6 if mirrored else 8, mirrored)
    if not mirrored:
        tray(x+.467, 1.52, 2)
    else:
        folios(x+.554, .919, 1.01, 4)
    # A single bank of ribs between shelf stock and the uninterrupted dark field.
    fins(x-.22, x+.22, 1.52, 2.13, .554, 5)


def market_line():
    # Bent brass strip, solid section, mitred corners. One architectonic relief
    # rather than another LCD, printed numbers or waypoint arrow.
    points = [(-12.28, 1.51), (-11.76, 1.51), (-11.26, 1.93), (-11.01, 1.72),
              (-10.75, 1.79), (-10.13, 2.28), (-9.88, 2.06), (-9.68, 2.06),
              (-9.24, 2.44), (-8.92, 2.29), (-8.21, 2.29)]
    normals = []
    for (x, y), (a, b) in zip(points, points[1:]):
        length = math.hypot(a-x, b-y)
        normals.append(((y-b)/length, (a-x)/length))
    vertices, faces = [], []
    for i, (x, y) in enumerate(points):
        a, b = normals[max(0, i-1)], normals[min(i, len(normals)-1)]
        factor = .033/(1+a[0]*b[0]+a[1]*b[1])
        dx, dy = (a[0]+b[0])*factor, (a[1]+b[1])*factor
        for sign, depth in ((-1, .622), (1, .622), (1, .663), (-1, .663)):
            vertices.append((x+sign*dx-origin, -depth, y+sign*dy))
        if i:
            row = (i-1)*4
            for k in range(4):
                first, second = row+k, row+(k+1)%4
                faces.append((first, second, second+4, first+4))
    end = len(vertices)-4
    faces.extend([(3, 2, 1, 0), (end, end+1, end+2, end+3)])
    extrusion("Settlement relief", vertices, faces, brass, .005)


# 35 mm service backing behind the three real drawer cabinets. Face Z=23.28,
# 45 mm clear of the cabinet backs. Neither cabinet surfaces nor pulls are cloned.
box(-25.435, -7.065, .002, 3.30, .485, .52, bronze)
for x in (-25.5, -7.065):
    box(x, x+.065, .002, 3.30, 0., 1.158, oak, .005)
# The cabinet voids stay open down to the existing floor, including their plinths.
for x in drawer_centres:
    for edge in (x-.615, x+.54):
        box(edge, edge+.075, .002, 2.13, .52, 1.159, oak, .004)
        box(edge+.027, edge+.048, .052, 2.105, 1.159, 1.164, brass)
    box(x-.54, x+.54, 2.108, 2.13, .52, 1.15, bronze)
archive_bay(-20., False)
archive_bay(-16., True)
# Long head, deep shadow line, three subtle horizontal rails cut short of each end.
box(-22.615, -13.385, 2.13, 2.968, .52, 1.066, bronze)
for x in (-20., -16.):
    box(x-1.305, x+1.305, 2.111, 2.13, .938, 1.006, opal)
for y in (2.287, 2.51, 2.733):
    box(-22.604, -13.396, y-.087, y+.087, 1.066, 1.105, oak, .005)
# Far end reads as a warm acoustic screen beside the existing west wall slats.
box(-25.435, -22.615, .002, 2.968, .52, 1.027, bronze)
fins(-25.415, -22.635, .098, 2.954, 1.027, 19)
box(-25.397, -22.653, .068, .087, 1.027, 1.059, brass)
# The approach end holds a single recessed long console with a market relief.
for lo, hi in ((-13.385, -12.676), (-7.81, -7.065)):
    box(lo, hi, .002, 2.968, .52, 1.026, bronze)
    fins(lo, hi, .098, 2.954, 1.026, 6)
credenza(-12.676, -7.81, 6)
box(-12.676, -7.81, .919, 2.968, .52, .622, ink)
market_line()
box(-12.676, -7.81, 2.865, 2.968, .622, 1.149, oak, .008)
box(-12.573, -7.913, 2.847, 2.865, .996, 1.066, opal)
# A single continuous cornice ties the three different rhythms back to the ceiling.
box(-25.435, -7.065, 2.968, 3.30, .52, 1.073, bronze)
box(-25.435, -7.065, 2.984, 3.012, 1.073, 1.15, brass, .003)
box(-25.435, -7.065, 3.021, 3.295, 1.073, 1.125, oak, .006)
j.export("Floor3_CAD/f3_trade_archive.glb")
