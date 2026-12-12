"""Blender 5.1 --background --factory-startup --threads 2 --python reception_joinery.py
Metres, +Z up, front towards -Y (Unity +Z). No light or camera imports.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, bmesh, slab, turned, race, add, export, ceramic, wood, dark, metal, light

# The linear ceiling strip runs between the two canopy mounts.
for x in (-.81, .81):
    turned(x, 0, 1.635, .098, .046, dark, .006)
    turned(x, 0, 1.611, .076, .012, metal, .003)
    slab((x, 0, .13), (.037, .692, .028), metal, .006)
    turned(x, 0, .88, .005, 1.48, dark)
    turned(x, 0, .191, .015, .104, metal, .003)
race(.087, .333, .995, .042, dark)
race(.067, .363, .995, .012, metal)
race(.009, .333, .995, .047, light)
export("Floor2_Taxelle/f2_halo.glb")

# Recess with separate kick, gilded shelf lip, under-shelf light and a coffee pictogram.
slab((0, -.024, 1.17), (1.32, .045, 2.34), dark, .012)
slab((0, -.053, 1.52), (1.187, .024, 1.52), ceramic, .005)
for side in (-1, 1):
    slab((.62*side, -.19, 1.16), (.066, .368, 2.32), wood, .013)
    slab((.62*side, -.376, 1.16), (.019, .008, 2.26), metal, .003)
    for k in range(4):
        slab((side*(.455+.035*k), -.073, 1.515), (.024, .023, 1.51), wood, .005)
slab((0, -.194, 2.315), (1.215, .38, .05), wood, .009)
slab((0, -.339, 2.287), (.99, .043, .011), light, .004)
slab((0, -.385, 2.307), (1.222, .008, .015), metal)
slab((0, -.067, .069), (1.18, .07, .138), dark)
# Rounded, continuous brass embossing rather than an image on the wall.
def stroke(points, radius=.009):
    cu = bpy.data.curves.new("Inlay", type='CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = radius
    cu.bevel_resolution = 2
    cu.use_fill_caps = True
    cu.resolution_u = 6
    spline = cu.splines.new('BEZIER')
    spline.bezier_points.add(len(points)-1)
    for b,(x,z) in zip(spline.bezier_points, points):
        b.co = (x, -.071, z)
        b.handle_left_type = b.handle_right_type = 'AUTO'
    ob = bpy.data.objects.new("Inlay",cu)
    bpy.context.collection.objects.link(ob)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    # Blender emits separate end cap loops for bevelled 3D curves.
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.000001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    add(metal)
stroke([(-.138,1.9),(-.126,1.81),(-.071,1.751),(0,1.743),(.071,1.751),(.126,1.81),(.138,1.9)])
stroke([(-.138,1.9),(.138,1.9)])
stroke([(-.136,1.879),(-.199,1.853),(-.17,1.798),(-.116,1.798)])
stroke([(-.171,1.722),(0,1.708),(.171,1.722)])
for x in (-.04,.04):
    stroke([(x,1.947),(x+.014,1.989),(x-.012,2.035),(x,2.074)],.007)
export("Environment/f1_coffee_alcove.glb")
