"""Folded-metal acoustic rafts for the security hall. Metres; origin at slab soffit.

Blender 5.1 --background --factory-startup --threads 2 --python-exit-code 1
            --python Development/ArtSources/security_ceiling.py
"""
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import add, bmesh, bpy, export, finish, slab


pearl = finish("Porcelain acoustic pan", (.70, .713, .70), .74, .06)
alloy = finish("Brushed reveal", (.39, .404, .398), .38, .52)
felt = finish("Carbon acoustic backing", (.036, .049, .058), .88)
# The original central line has an emissive factor of .48/.54/.57. The lateral
# diffusers are deliberately softer: they should frame, not compete with, it.
opal = finish("Prismatic recessed lens", (.77, .81, .79), .42, glow=(.18, .202, .21))


def section(side, profile, half_length, material, centre=0):
    """Extrude a folded section. Each (edge, drop) is measured from the soffit."""
    n = len(profile)
    points = [(x * side, centre + y, -drop)
              for y in (-half_length, half_length) for x, drop in profile]
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
    mesh = bpy.data.meshes.new(material.name)
    mesh.from_pydata(points, [], faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert bm.calc_volume(signed=True) > 0
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(material.name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    add(material)


for hand in (-1, 1):
    # Leave the centre unobstructed. The existing HVAC case reaches 1.40 m
    # from the axis. Raked inner returns echo the scanner portals below.
    slab((hand * 3.75, 0, -.048), (4.38, 3.996, .096), felt, 0)
    for station in (-1, 1):
        section(hand, [(1.52, .096), (1.52, .132), (1.626, .241),
                       (1.64, .247), (2.326, .247), (2.34, .233), (2.34, .096)],
                .989, pearl, station)
        section(hand, [(2.62, .096), (2.62, .233), (2.634, .247),
                       (4.056, .247), (4.07, .233), (4.07, .096)], .989, pearl, station)
        section(hand, [(4.25, .096), (4.25, .233), (4.264, .247),
                       (5.804, .247), (5.818, .241), (5.98, .132), (5.98, .096)],
                .989, pearl, station)
    # A true recess: the lens sits 49 mm above the faces, with inclined
    # reflector cheeks and solid end blanks, not a luminous stripe on a tile.
    slab((hand * 2.48, 0, -.136), (.28, 3.976, .08), alloy, 0)
    section(hand, [(2.34, .176), (2.34, .248), (2.354, .248),
                   (2.387, .199), (2.387, .176)], 1.988, alloy)
    section(hand, [(2.573, .176), (2.573, .199), (2.606, .248),
                   (2.62, .248), (2.62, .176)], 1.988, alloy)
    section(hand, [(2.387, .176), (2.387, .193), (2.399, .199),
                   (2.561, .199), (2.573, .193), (2.573, .176)], 1.54, opal)
    for end in (-1, 1):
        slab((hand * 2.48, end * 1.764, -.19), (.186, .448, .028), alloy, 0)
    # Two narrow air-return slots with a central extruded deflector.
    section(hand, [(4.145, .096), (4.145, .211), (4.126, .234),
                   (4.126, .244), (4.194, .244), (4.194, .234),
                   (4.175, .211), (4.175, .096)], 1.988, alloy)

export("Floor4_CAD/f4_security_raft.glb")
