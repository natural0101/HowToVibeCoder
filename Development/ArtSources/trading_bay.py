"""Blender 5.1. Flush ceiling cassette and inlaid textile, four metre repeat.
Run with --background --factory-startup --threads 2 --python trading_bay.py.
"""
from pathlib import Path
import numpy as np
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, slab, turned, export, finish, wood, dark, metal, light

def texture(material, name, data):
    height, width = data.shape[:2]
    image = bpy.data.images.new(name, width=width, height=height, alpha=False)
    buf = np.ones((height, width, 4), dtype=np.float32)
    buf[:,:,:3] = data
    image.pixels.foreach_set(buf.ravel())
    image.pack()
    tree = material.node_tree
    tex = tree.nodes.new("ShaderNodeTexImage")
    tex.image = image
    tree.links.new(tex.outputs["Color"], tree.nodes.get("Principled BSDF").inputs["Base Color"])


def timber():
    # Optical finish is all in the surface, not a row of parallel painted strokes.
    rng = np.random.default_rng(42)
    y,x = np.mgrid[:256,:1024]
    grain = y + 1.8*np.sin(x*.006+y*.069) + .28*np.cos(.017*x-.3*y)
    lines = .028*np.sin(grain*1.6)+.012*np.cos(grain*3.1)
    tint = .031*np.sin(grain*.21)+lines+rng.normal(0,.013,grain.shape)
    texture(wood,'Quarter cut oak',np.array([.48,.315,.21])+tint[:,:,None])


timber()
# Coffer grid clears the existing air returns, linear lights and service cables.
for x in (-3.68,-1.84,0,1.84,3.68):
    slab((x,0,-.139),(.072,3.997,.276),wood,.004)
    if abs(x)>3:
        slab((x,0,-.286),(.082,3.997,.018),metal)
for y in (-1.96,0):
    for x in (-2.76,-.92,.92,2.76):
        slab((x,y,-.132),(1.766,.069,.258),wood,.004)
# Downlights: spun lip, black baffle, opal inset. Separate the copper route and the trading bank.
for side in (-1,1):
    for y in (-1,1):
        x=2.76*side
        turned(x,y,-.121,.084,.242,dark,.004)
        turned(x,y,-.249,.089,.016,metal,.003)
        turned(x,y,-.265,.073,.018,light,.003)
    slab((3.58*side,0,-.072),(.055,3.99,.062),dark)
    slab((3.58*side,0,-.107),(.044,3.974,.012),light)
export("Floor3_CAD/f3_concourse_coffer.glb")

# Loom: two alternating runs of tuft, staggered pile and inset brass edge binding.
weave = finish("Herringbone", (.12,.13,.14),.87)
rng=np.random.default_rng(710)
n=1024
y,x=np.mgrid[:n,:n]
direction=np.where((x//64)%2==0,1,-1)
brushed=(x*direction+y)%64
base=np.where(brushed<32,.01,-.01)+.023*np.cos(x*np.pi/2)+rng.normal(0,.026,(n,n))
base+=rng.normal(0,.016,(1,n))
floor=np.array([.24,.281,.292])+base[:,:,None]
floor[:, :16]*=.56
floor[:, -16:]*=.56
texture(weave,"Graphite twill",floor.clip(0,1))
slab((0,0,.005),(3.96,4,.008),weave,0)
for x in (-1.992,1.992):
    slab((x,0,.006),(.024,3.999,.011),metal,.001)
export("Floor3_CAD/f3_concourse_weave.glb", floor=True)
