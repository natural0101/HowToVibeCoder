"""One metre cash-in bay. Blender 5.1. Front towards -Y. Origin at the terminal base."""
import sys
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, finish, slab, metal, dark, wood, light, export

felt = finish("Pine enamel", (.009,.042,.034), .35, .19)
white = finish("Bone inlay", (.805,.723,.538), .38)
# Slatted back secured to the face of the existing display case. Keep the
# clear region around the entire 750 x 620 mm free-standing hopper.
slab((0,.445,1.005),(1.074,.095,2.01),dark,.022)
slab((0,.493,1.01),(.982,.01,1.90),wood,.004)
slab((0,.394,1.04),(1.028,.018,1.85),wood,.005)
for i in range(-12,13):
    slab((i*.04,.378, .852),(.024,.022,1.44),wood,.004)
for side in (-1,1):
    x=side*.51
    slab((x,.379,1.016),(.025,.056,1.942),metal,.004)
    slab((x,.337,.082),(.06,.17,.164),dark,.012)
    slab((x,.335,.164),(.062,.174,.009),metal,.002)
# Narrow internally lit valance; typography is localised by Unity.
slab((0,.316,1.787),(1.09,.176,.502),dark,.036)
slab((0,.228,1.787),(1.054,.024,.469),metal,.012)
slab((0,.217,1.787),(1.033,.016,.449),felt,.007)
slab((0,.306,1.536),(.878,.08,.008),light,.003)
slab((.013,.207,1.783),(.862,.003,.004),metal,.001)
# A little brass frog with enamel eyes, echoing the engraved HR tray.
def boss(x,z,rx,rz,y,depth,m):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,location=(x,y,z))
    ob=bpy.context.object
    ob.scale=(rx,depth,rz)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for face in ob.data.polygons: face.use_smooth=True
    add(m)

boss(-.35,1.653,.086,.055,.209,.009,metal)
for sign in (-1,1):
    x=-.35+sign*.046
    boss(x,1.696,.031,.029,.208,.009,metal)
    boss(x,1.697,.019,.018,.2,.004,white)
    boss(x,1.699,.009,.009,.196,.002,felt)
    boss(-.35+sign*.019,1.641,.0045,.005,.199,.002,dark)
export("Environment/f1_exchange_bay.glb")
