"""Blender 5.1 --background --factory-startup --threads 2 --python lounge_textiles.py
Freestanding oak linen console. Metres, Z up. The wool wraps the shelf edge.
"""
from pathlib import Path
import math
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, finish, slab, turned, export, dark, wood, metal, light

oak = finish("Honey ash", (.41, .21, .092), .44)
ivory = finish("Natural yarn", (.86, .754, .54), .97)
clay = finish("Madder wool", (.57, .091, .037), .98)
indigo = finish("Blue spruce", (.028, .129, .133), .96)
# Recessed plinth, radius worktop, tambour and inset pair of shelves.
slab((0, 0, .058), (1.29, .41, .116), dark, .009)
slab((0, 0, .127), (1.44, .496, .034), oak, .01)
slab((0, 0, .784), (1.475, .53, .052), oak, .018)
slab((0, .229, .45), (1.4, .024, .612), wood)
for x in (-.70, .062, .70):
    slab((x, 0, .45), (.04, .496, .612), oak, .009)
slab((-.318, -.218, .451), (.723, .04, .603), wood, .008)
for i in range(24):
    turned(-.663+i*.03, -.237, .451, .0125, .60, oak)
slab((-.034, -.259, .55), (.012, .031, .123), metal, .005)
slab((.381, 0, .418), (.6, .48, .029), oak, .006)
for i, m in enumerate((indigo, ivory, ivory, clay)):
    slab((.38+.011*math.cos(3*i), -.021, .196+(i//2)*.289+(i%2)*.10),
         (.523+.014*math.sin(5*i), .394, .103), m, .049)
# Two spare folded throws and a mushroom lamp, spun brass with a warm diffuser.
for i, m in enumerate((indigo, ivory)):
    slab((.173-.008*i, .002, .853+i*.086), (.69, .427, .092), m, .044)
turned(-.482, .036, .827, .121, .034, dark, .009)
turned(-.482, .036, .852, .095, .024, metal, .005)
turned(-.482, .036, 1.01, .016, .315, metal, .003)
turned(-.482, .036, 1.162, .146, .036, light, .01)
bpy.ops.mesh.primitive_uv_sphere_add(segments=36,ring_count=16,location=(-.482,.036,1.206))
bpy.context.object.scale = (.17,.17,.079)
bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
add(indigo)
turned(-.482,.036,1.166,.164,.014,metal,.003)
turned(-.482,.036,1.287,.017,.013,metal,.003)

# Continuous double-sided flannel with a rolled corner. Generate the yarn stripes
# in arc-length space so their width doesn't change across the waterfall fold.
S, C, pi = math.sin, math.cos, math.pi
def cloth(u, s):
    x = .16 + .382*u
    r = .083 + .014*u
    fold = .011*S(11*u+1.5*s) + .007*S(18*u+s) + .005*C(26*u-3*s)
    if s <= .409:
        return (x, .191-s, 1.003+fold*.42+.0025*S(s*29+u))
    arc = (s-.409)/r
    theta = min(arc, pi/2)
    hang = max(0, s-.409-pi*r*.5)
    y = -.218 - (r+fold)*S(theta) - .032*hang
    z = 1.003 - r + (r+fold*.42)*C(theta) - hang
    return (x+.024*hang*S(6*u), y, z)
rows = [i*.409/20 for i in range(21)] + [.409+.012*i for i in range(1,26)]
rows += [.716,.724,.733,.745,.754,.799,.808,.817,.827,.839,.85,.87,.89,.902]
verts, faces, dyes = [], [], []
n = 48
for j,s in enumerate(rows):
    for i in range(n+1):
        u = 2*i/n-1
        verts.append(cloth(u,s))
        if not i or not j: continue
        a = j*(n+1)+i
        faces.append((a-n-2, a-1, a, a-n-1))
        t = (rows[j-1]+s)/2
        dyes.append(2 if .754<t<.799 else int(.716<t<.724 or .733<t<.745 or .808<t<.817 or .827<t<.839 or i in (3,46)))
mesh = bpy.data.meshes.new("Warp and weft")
mesh.from_pydata(verts, [], faces)
ob = bpy.data.objects.new("Selvedge",mesh)
bpy.context.collection.objects.link(ob)
bpy.context.view_layer.objects.active = ob
add(clay)
mesh.materials.append(ivory)
mesh.materials.append(indigo)
for f, dye in zip(mesh.polygons,dyes):
    f.material_index=dye
    f.use_smooth=True
shell=ob.modifiers.new("Double cloth","SOLIDIFY")
shell.thickness=.013
bpy.ops.object.modifier_apply(modifier=shell.name)
for i in range(45):
    x,y,z = cloth((i-22)/22.4,.899)
    length = .061 + .009*C(i*4.77)
    slab((x,y+.004,z-.47*length),(.009,.009,length), ivory, 0)
    bpy.context.object.rotation_euler[1]=.098*S(i*4.1)
export("Floor2_Taxelle/f2_linen_console.glb")
