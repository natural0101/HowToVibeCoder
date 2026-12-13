"""Front inserts for the three fuse cabinets and the master bus, in metres.
Blender 5.1. Origin on the existing cabinet floor centre. -Y faces the user.
"""
import math
from pathlib import Path
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, slab, finish, turned, export

ceramic = finish("Ivory moulded breaker", (.65, .66, .602), .37)
nickel = finish("Pale nickel", (.42, .47, .52), .29, .62)
graphite = finish("Switchgear graphite", (.023, .031, .037), .39, .1)
brass = finish("Brushed gold socket", (.67, .30, .065), .3, .64)
insulator = finish("Blue black insulator", (.019, .060, .075), .3)
caution = finish("Amber switch lock", (.82, .29, .028), .46)

def fastener(x, y, z):
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=.010, depth=.005,
        location=(x,y,z), rotation=(math.pi/2, 0, 0))
    add(nickel)
    slab((x, y-.003, z), (.012, .002, .0025), graphite, 0)

def front(master):
    # Recessed trim, door seams and ventilation above the service cover.
    for sign in (-1, 1):
        slab((sign*.374, -.21, 1.0), (.009, .014, 1.69), nickel, .002)
        for z in (.17, 1.82):
            fastener(sign*.349,-.207,z)
    for i in range(5):
        slab((0, -.213, .194+i*.031), (.619, .019, .012), graphite, .002)
    for z in (.55,.86,1.17):
        slab((0,-.214,z-.115),(.704,.02,.018),nickel,.003)
        for x in (-.22,0,.22):
            if not master and z==1.17 and x==0: continue
            # The black breaker housings are part of the existing cabinet.
            slab((x,-.251,z),(.113,.012,.175),ceramic,.006)
            slab((x,-.26,z+.006),(.079,.014,.101),graphite,.006)
            slab((x,-.273,z+.025),(.074,.023,.032),insulator,.004)
            slab((x,-.286,z+.019),(.055,.004,.006),caution,.001)
            for s in (-1,1):
                slab((x+s*.021,-.258,z-.062),(.027,.005,.006),graphite,0)
    # Reveal around the existing red interlock and engraved load scale.
    slab((.24,-.208,1.65),(.151,.011,.282),graphite,.005)
    for i in range(13):
        slab((-.332+i*.0286,-.211,1.766),(.006,.013,.024 if i%3==0 else .012),nickel,.001)
    if master:
        # Three labelled bays receive the dynamic latch indicators in Unity.
        slab((0,-.221,1.409),(.687,.032,.222),graphite,.012)
        for x in (-.22,0,.22):
            slab((x,-.242,1.387),(.186,.021,.129),nickel,.009)
            slab((x,-.254,1.387),(.161,.017,.106),insulator,.006)
            slab((x,-.266,1.387),(.117,.012,.074),graphite,.005)
    else:
        # The pickup is 188 mm across. Edge clips retain the copper ends,
        # leaving the inspection strip and the middle of the fuse visible.
        slab((0,-.252,1.33),(.228,.012,.474),insulator,.006)
        for z in (1.116,1.544):
            slab((0,-.294,z),(.219,.17,.047),graphite,.009)
            for s in (-1,1):
                fastener(s*.077,-.381,z)
            h=z + (.024 if z<1.33 else -.024)
            turned(0,-.30,h,.105,.017,brass,.003)
            turned(0,-.30,h+(.009 if z<1.33 else -.009),.082,.009,nickel,.002)
        for z in (1.18,1.48):
            for sign in (-1,1):
                slab((sign*.099,-.289,z),(.014,.092,.047),brass,.004)

front(False)
export("Floor3_CAD/f3_fuse_cradle.glb")
front(True)
export("Floor3_CAD/f3_switch_bank.glb")
