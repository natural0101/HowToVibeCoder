"""Taxelle kitchen insert. Blender 5.1 --background --factory-startup --threads 2.
Separate datums for the existing F2 meshes. Metres, Z up. After glTFast conversion:
Blender (x,y,z) -> Unity (-x,z,-y). No custom importer or generated textures.
"""
from pathlib import Path
import math
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import ROOT, bpy, bmesh, parts, finish, add, slab, turned, metal, dark, wood, light

silver = finish("Pewter silk", (.54, .58, .60), .27, .73)
basin = finish("Cold drawn nickel", (.32, .36, .38), .38, .56)
coal = finish("Rubber seal", (.021, .025, .023), .63)
sage = finish("Juniper stoneware", (.101, .183, .122), .32)
milk = finish("Ivory glaze", (.82, .76, .64), .26)
ink = finish("Espresso frame", (.052, .063, .061), .38, .56)
bottle = finish("Amber refill", (.255, .069, .019), .3)
nodes = []


def pack(name):
    # Keep one renderer per physical anchor, not one per material or fastener.
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.name = ob.data.name = name
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges), name
    assert min(f.calc_area() for f in bm.faces) > 1e-11, name
    assert bm.calc_volume(signed=True) > 0, name
    bm.free()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(island_margin=.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.data.calc_loop_triangles()
    print("SINK_NODE", name, len(ob.data.loop_triangles), tuple(round(d, 5) for d in ob.dimensions))
    nodes.append(ob)
    parts.clear()


def shell(rings, material, *, hollow=False, smooth=True):
    """CCW perimeter swept up the outside and down the inside; all seams welded."""
    n, rows = len(rings[0]), len(rings)
    assert all(len(row) == n for row in rings)
    faces = []
    for row in range(rows if hollow else rows - 1):
        a, b = row*n, ((row+1) % rows)*n
        for i in range(n):
            j = (i+1) % n
            faces.append((a+i, a+j, b+j, b+i))
    if not hollow:
        faces.extend([tuple(reversed(range(n))), tuple(range((rows-1)*n, rows*n))])
    mesh = bpy.data.meshes.new("Formed section")
    mesh.from_pydata([v for ring in rings for v in ring], [], faces)
    mesh.update()
    assert not mesh.validate()
    obj = bpy.data.objects.new("Section", mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    if smooth:
        for poly in mesh.polygons:
            poly.use_smooth = len(poly.vertices) == 4
    add(material)


def rectangle(a, b, r, h):
    # Half widths. Two flat spans per axis and 32 curved segments per ring.
    perimeter = []
    for corner in range(4):
        x = (a-r) * (1 if corner in (0, 3) else -1)
        y = (b-r) * (1 if corner in (0, 1) else -1)
        for i in range(9):
            angle = math.pi*.5*(corner+i/8)
            perimeter.append((x+r*math.cos(angle), y+r*math.sin(angle), h))
    return perimeter


def lathe(x, y, profile, mat, hollow=False):
    shell([[(x+r*math.cos(i*math.tau/32), y+r*math.sin(i*math.tau/32), z)
            for i in range(32)] for r, z in profile], mat, hollow=hollow)


def bow(point, tangent, radius, count, mat):
    """Circular tube swept in YZ, +X is the binormal."""
    rings = []
    for i in range(count+1):
        t = i/count
        x, y, z = point(t)
        dy, dz = tangent(t)
        length = math.hypot(dy, dz)
        ring = []
        for j in range(16):
            u = j*math.tau/16
            q = radius*math.sin(u)/length
            ring.append((x+radius*math.cos(u), y+dz*q, z-dy*q))
        rings.append(ring)
    shell(rings, mat)


# Recessed 660 x 366 bowl. The rolled edge overlaps the 700 x 420 cutout
# on all four sides. The counter is the datum, not the top of the old plate.
shell([rectangle(*p) for p in (
    (.376,.235,.047,0), (.379,.238,.050,.001), (.380,.239,.051,.0035),
    (.379,.238,.050,.005), (.374,.233,.045,.006), (.344,.197,.049,.006),
    (.338,.191,.043,.005), (.333,.186,.038,.003), (.330,.183,.035,0)
)], silver, hollow=True)
pack("DropInFlange")

shell([rectangle(*p) for p in (
    (.265,.118,.020,-.188), (.293,.146,.022,-.186), (.312,.165,.025,-.174),
    (.320,.173,.027,-.160), (.337,.190,.041,0), (.330,.183,.035,0),
    (.328,.181,.034,-.006), (.313,.166,.024,-.152), (.309,.162,.022,-.165),
    (.301,.154,.021,-.173), (.287,.140,.020,-.179), (.274,.127,.019,-.180)
)], basin)
turned(0, -.040, -.179, .053, .002, coal)
lathe(0, -.040, [(.052,-.178), (.051,-.176), (.042,-.1755), (.039,-.178)], silver, True)
turned(0, -.040, -.1765, .021, .003, silver, .001)
for i in range(12):
    a = i * math.tau/12
    slab((.031*math.cos(a), -.040+.031*math.sin(a), -.1768), (.021,.004,.0024), basin, .0005)
    parts[-1].rotation_euler.z = a
pack("PressedBowl")

# Deck mixer: faucet pivot on the rear ledge; the spout and aerator
# terminate inside the bowl. Separate base, neck and tip preserve QA subjects.
turned(0, 0, .002, .036, .004, coal, .0008)
lathe(0, 0, [(.035,.004),(.035,.009),(.032,.012),(.021,.014),(.021,.133),
             (.020,.138),(.018,.141),(.014,.142)], silver)
turned(0, 0, .118, .0216, .004, metal, .0006)
turned(-.030, 0, .088, .017, .039, silver, .002)
parts[-1].rotation_euler.y = math.pi/2
turned(-.047, 0, .088, .0178, .011, metal, .0015)
parts[-1].rotation_euler.y = math.pi/2
slab((-.048, .014, .135), (.008,.012,.099), silver, .003)
parts[-1].rotation_euler.x = -.29
pack("MixerFoot")

turned(0, 0, .221, .013, .158, silver)
bow(lambda t: (0, .107*(1-math.cos(math.pi*t)), .300+.107*math.sin(math.pi*t)),
    lambda t: (math.sin(math.pi*t), math.cos(math.pi*t)), .013, 32, silver)
turned(0, .214, .281, .013, .038, silver)
pack("SwanNeck")
turned(0, .214, .259, .014, .006, metal, .0007)
turned(0, .214, .247, .015, .018, silver, .0012)
turned(0, .214, .237, .011, .002, coal)
pack("Aerator")

lathe(0, 0, [(.034,0),(.041,.003),(.043,.011),(.043,.120),
             (.041,.127),(.020,.135),(.016,.143),(.016,.151)], bottle)
turned(0, 0, .156, .018, .013, metal, .001)
turned(0, 0, .174, .007, .023, coal)
slab((.024,.012,.187), (.079,.016,.010), ink, .003)
parts[-1].rotation_euler.z = .38
pack("AmberPump")

# Coffee bridge, spanning the actual appliance and two sealed bean canisters.
# The continuous back rail ties the uprights together. Front lens 70 mm in
# front of the espresso machine's controls. One warm, shielded task spot.
for side in (-1, 1):
    y = side*1.065
    slab((0, y, .006), (.608,.088,.012), ink, .002)
    for x in (-.263, .255):
        slab((x, y, .4125), (.026,.031,.801), ink, .003)
        slab((x, y, .027), (.031,.036,.030), metal, .001)
    slab((.040, y, .819), (.704,.045,.012), ink)
slab((-.259, 0, .790), (.024,2.1,.035), ink)
slab((.045, 0, .844), (.715,2.30,.038), wood, .005)
slab((.392, 0, .831), (.017,2.28,.012), metal, .002)
slab((.365, 0, .818), (.038,2.03,.014), ink, .002)
slab((.365, 0, .810), (.026,2.01,.003), light, .0007)
pack("EspressoBridge")

# Ceramic cups replace the sealed cylinders. To the right of them the small
# lidded sugar jar and spoon tray break up the rhythm of the service run.
lathe(0, 0, [(.025,0),(.030,.001),(.031,.006),(.034,.009),(.040,.027),(.043,.082),
             (.042,.086),(.039,.086),(.037,.082),(.034,.027),(.030,.015),(.023,.011)], milk)
bow(lambda t: (0, .036+.031*math.sin(t*math.pi), .047-.025*math.cos(t*math.pi)),
    lambda t: (.031*math.cos(t*math.pi), .025*math.sin(t*math.pi)), .005, 16, milk)
pack("StonewareCup")

slab((0, 0, .008), (.304,.433,.016), dark, .006)
for y, h, glaze in ((-.103, .184, sage), (.105, .135, milk)):
    lathe(0,y,[(.060,.016),(.068,.019),(.070,.025),(.070,h-.010),
               (.065,h),(.062,h+.006)], glaze)
    turned(0,y,h+.011,.066,.010,wood,.002)
    turned(0,y,h+.025,.014,.018,metal,.002)
pack("CondimentTray")

assert len(nodes) == 9
bpy.ops.object.select_all(action="DESELECT")
for ob in nodes:
    ob.select_set(True)
bpy.context.view_layer.objects.active = nodes[0]
bpy.ops.export_scene.gltf(filepath=str(ROOT / "Floor2_CAD/f2_sink_insert.glb"),
                          export_format="GLB", export_yup=True, use_selection=True,
                          export_animations=False)
