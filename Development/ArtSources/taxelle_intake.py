"""Frog intake at Alice's counter. 510 mm lacquered collection tray. Blender 5.1."""
import math
import sys
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, finish, slab, turned, export

# Facing the lift side of the counter, -Y towards the visitor.
shell = finish("Bottle green enamel", (.017,.109,.084), .28, .18)
rim = finish("Honey brass", (.68,.402,.132), .30, .71)
cork = finish("Ochre felt", (.244,.153,.079), .88)
black = finish("Soft gaskets", (.012,.026,.021), .63)
ivory = finish("Warm enamel", (.918,.806,.535), .34)
def rail(width, depth, r, bottom, top, mat):
    # A bent sheet bead rather than overlapping boxes at the corners.
    rings = []
    for side in range(4):
        for i in range(9):
            a = (side + i/8)*math.pi/2
            c, s = math.cos(a), math.sin(a)
            x = (1 if side in (0,3) else -1)*(width/2-r)
            y = (1 if side in (0,1) else -1)*(depth/2-r)
            rings.append([(x+(r+k)*c, y+(r+k)*s, z)
                          for k,z in [(0,bottom),(0,top),(-.009,top),(-.009,bottom)]])
    fs = []
    count = len(rings)*4
    for i in range(0,count,4):
        for j in range(4):
            a = i+j
            b = i+(j+1)%4
            fs.append((a,(a+4)%count,(b+4)%count,b))
    mesh=bpy.data.meshes.new("Rolled lip")
    mesh.from_pydata([p for ring in rings for p in ring], [], fs)
    ob=bpy.data.objects.new("Rolled lip",mesh)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob
    add(mat,.0009)

for x in (-.185,.185):
    for y in (-.132,.132):
        turned(x,y,.004,.018,.008,black,.001)
slab((0,0,.026),(.500,.382,.036),shell,.016)
slab((0,0,.046),(.478,.362,.006),cork,.003)
rail(.51,.39,.032,.030,.097,shell)
rail(.511,.391,.0325,.097,.102,rim)
# Two fluted cheeks and the front legend carrier. The text is localised by Unity.
slab((0,-.195,.078),(.432,.012,.116),black,.005)
slab((0,-.202,.078),(.418,.003,.103),shell,.001)
for i in (-1,1):
    for z in (.042,.113):
        slab((i*.193,-.205,z),(.009,.004,.009),rim,.0015)
    for k in range(7):
        slab((i*.255,.019*k-.057,.065),(.005,.007,.048),rim,.002)
# Brass frog motif set into the felt. A shallow relief, not a second pickup.
def oval(x,y,z,rx,ry,h,mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,location=(x,y,z))
    ob=bpy.context.object
    ob.scale=(rx,ry,h)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for f in ob.data.polygons: f.use_smooth=True
    add(mat)
oval(0,0,.049,.091,.058,.005,rim)
for x in (-.051,.051):
    oval(x,.044,.049,.031,.028,.005,rim)
    oval(x,.044,.053,.019,.017,.002,ivory)
    oval(x,.044,.055,.009,.009,.001,black)
for x in (-.025,.025):
    oval(x,-.013,.054,.004,.005,.001,black)
export("Floor2_CAD/f2_intake_tray.glb")
