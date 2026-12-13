"""West reception: folded ash and brass acoustic relief. Blender 5.1, metres."""
import sys
import math
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, slab, finish, export

felt = finish("Mineral felt", (.033, .049, .053), .85)
edge = finish("Blackened reveal", (.056, .073, .082), .36, .51)
ash = finish("Quarter sawn ash", (.42, .244, .114), .51)
grain = finish("Roasted edge grain", (.226, .105, .046), .53)
gilt = finish("Brushed brass edge", (.58, .34, .135), .32, .61)
lens = finish("Shielded wall grazer", (.85, .79, .64), .31, glow=(1, .77, .48))

# Negative Blender Y faces the room. Keep the existing 1.04 m stainless dado clear.
slab((0, -.024, 0), (12.52, .058, 3.04), edge, .014)
slab((0, -.056, 0), (12.36, .018, 2.92), felt, .008)
for side in (-1, 1):
    slab((side*6.225, -.082, 0), (.064, .12, 3.032), edge, .006)
    slab((side*6.225, -.144, 0), (.016, .006, 2.99), gilt, .002)
    slab((0, -.107, side*1.50), (12.48, .18, .056), edge, .009)
    slab((0, -.135, side*1.466), (12.27, .034, .012), lens, .003)

# One closed, individually profiled vane per station along a double wave.
# Narrow brass fillets catch the light; a routed edge opens the shadow gap.
verts, faces, slots = [], [], []
def face(loop, slot):
    faces.append(loop)
    slots.append(slot)

for i in range(-48, 49):
    x = i * .126
    u = i/49
    ease = math.cos(u*math.pi/2)**.64
    centre = ease*(.51*math.sin(1.09*x+.65)+.13*math.cos(1.86*x))
    span = .22+ease*(.59+.14*math.cos(1.18*x-.69))
    offset = .034 + .115*ease*(.5+.5*math.sin(1.47*x-.35))
    # Section runs from lower to upper tip. At the crown the fin projects towards the visitor.
    profile = [(-.041,0),(-.041,-.82),(-.034,-.94),(.015,-1),(.029,-.98),(.041,-.85),(.041,0)]
    n = len(profile)
    first = len(verts)
    steps = 8
    for j in range(steps+1):
        t = 2*j/steps-1
        reach = .034 + offset * (1-t*t)
        for dx, dy in profile:
            verts.append((x+dx,-.063+dy*reach,.91*(centre+t*span)))
        if not j: continue
        base = len(verts)-2*n
        for k, mat in enumerate((1,1,0,2,0,1,1)):
            a, b = base+k, base+(k+1)%n
            face((a,b,b+n,a+n),mat)
    face(tuple(reversed(range(first,first+n))),1)
    face(tuple(range(first+steps*n,first+(steps+1)*n)),1)

assert min(v[2] for v in verts)>-1.42 and max(v[2] for v in verts)<1.42
mesh = bpy.data.meshes.new("Bureau relief")
mesh.from_pydata(verts, [], faces)
obj = bpy.data.objects.new("Bureau relief",mesh)
bpy.context.collection.objects.link(obj)
bpy.context.view_layer.objects.active = obj
add(ash)
mesh.materials.append(grain)
mesh.materials.append(gilt)
for poly, slot in zip(mesh.polygons,slots):
    poly.material_index=slot
export('Floor4_CAD/f4_wave_relief.glb')
