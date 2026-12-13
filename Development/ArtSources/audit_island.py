"""Audit island. Blender 5.1 background, --factory-startup --threads 2.
Units: metres. Paired with SecurityAuditIsland in the fourth floor builder.
"""
from pathlib import Path
import math
import sys
import numpy as np
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import bpy, add, slab, finish, turned, export

graphite = finish('Midnight extrusion', (.041,.058,.068),.37,.48)
steel = finish('Satin suspension', (.38,.403,.395),.38,.68)
ash = finish('Honey ash louvres', (.42,.235,.112),.52)
opal = finish('Microprism perimeter', (.89,.84,.71),.35,glow=(.86,.76,.58))


def tray(name, width, depth, radius, bottom, top, mat, inset=0):
    """Press a radiused solid sheet or fold a continuous hollow perimeter."""
    verts, faces = [], []
    for pad, height in [(0,bottom),(0,top)]+([(inset,top),(inset,bottom)] if inset else []):
        for corner in range(4):
            u = (width/2-radius)*(1 if corner in (0,3) else -1)
            v = (depth/2-radius)*(1 if corner in (0,1) else -1)
            for k in range(10):
                a = math.pi*.5*(corner+k/9)
                verts.append((u+math.cos(a)*(radius-pad),v+math.sin(a)*(radius-pad),height))
    n = 40
    for ring in range(4 if inset else 1):
        for i in range(n):
            j = (i+1)%n
            p, q = ring*n, (ring+1)%4*n
            faces.append((p+i,p+j,q+j,q+i))
    if not inset:
        faces.extend([tuple(reversed(range(n))),tuple(range(n,2*n))])
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    ob=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob
    add(mat)


# Soft suspended edge, a dark shadow gap between two rolled profiles, recessed luminous skirt.
tray('Absorber',5.26,3.30,.42,.174,.26,graphite)
tray('Outer band',5.30,3.34,.44,.058,.235,graphite,.055)
tray('Return lip',5.302,3.342,.441,.047,.061,steel,.052)
tray('Warm perimeter',5.186,3.226,.383,.060,.175,opal,.079)
tray('Recess',5.024,3.064,.302,.038,.175,graphite,.038)
for i in range(-19,20):
    x=i*.124
    cut=max(abs(x)-2.134,0.)
    length=2*(1.223+math.sqrt(.256**2-cut**2))
    slab((x,0,.108),(.054,length,.133),ash,.004)
# Four dropped rods with separate ferrules, compression nuts and ceiling rosettes.
for x in (-1.92,1.92):
    for y in (-1.15,1.15):
        turned(x,y,1.80,.018,3.08,steel)
        turned(x,y,.30,.043,.08,graphite,.003)
        turned(x,y,3.32,.072,.04,graphite,.003)
        turned(x,y,3.26,.034,.08,steel,.003)
export('Floor4_CAD/f4_audit_cloud.glb')

# Low-pile carpet island. Two coloured yarns, a directional nap, woven border and a bound edge.
pile=finish('Audit slate weave',(.25,.33,.365),.95)
h,w=768,1024
y,x=np.mgrid[:h,:w]
rng=np.random.default_rng(413)
grain=rng.normal(0,.034,(h,w))+.012*np.sin((x+y%4)*2.1)+rng.normal(0,.014,(1,w))
d=np.minimum(np.minimum(x,w-x-1)*6.15/w,np.minimum(y,h-y-1)*4.45/h)
colour=np.array([.315,.396,.405])+grain[:,:,None]
colour[d<.12]*=.73
colour[(d>.125)&(d<.145)]=(.61,.55,.42)
colour[(d>.16)&(d<.18)]*=.78
img=bpy.data.images.new('Woven selvage',width=w,height=h,alpha=False)
buf=np.ones((h,w,4),dtype=np.float32)
buf[:,:,:3]=colour.clip(0,1)
img.pixels.foreach_set(buf.ravel())
img.pack()
tree=pile.node_tree
tex=tree.nodes.new('ShaderNodeTexImage')
tex.image=img
tree.links.new(tex.outputs['Color'],tree.nodes.get('Principled BSDF').inputs['Base Color'])
# The helper maps a 3.96 x 4 m UV domain; fit that domain to the island in the scene.
slab((0,0,.004),(3.96,4,.008),pile,0)
export('Floor4_CAD/f4_audit_weave.glb',floor=True)
# Two sizes of spun enamel shades. The inner return, diffuser and canopy are
# separate profiles so the opal surface is never visible through the metal rim.
def spun(name, x, height, size):
    profile=[(.0,.673,0),(.046,.673,0),(.046,.586,0),(.064,.576,1),
             (.067,.522,1),(.101,.487,0),(.198,.431,0),(.295,.351,0),
             (.374,.260,0),(.426,.154,0),(.45,.047,0),(.451,.012,0),
             (.451,.0,1),(.433,.0,1),(.433,.015,1),(.403,.052,2),
             (.325,.058,2),(.0,.058,2)]
    n=48
    verts,faces,slots=[],[],[]
    for i,(r,z,slot) in enumerate(profile[1:-1]):
        for j in range(n):
            angle=math.tau*j/n
            verts.append((x+size*r*math.cos(angle),size*r*math.sin(angle),height+size*z))
            if i:
                a=(i-1)*n+j
                b=(i-1)*n+(j+1)%n
                faces.append((a,a+n,b+n,b))
                slots.append(slot)
    faces.extend((tuple(range(n)),tuple(reversed(range(len(verts)-n,len(verts))))))
    slots.extend((0,2))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    ob=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob
    add(graphite)
    mesh.materials.append(steel)
    mesh.materials.append(opal)
    for face,slot in zip(mesh.polygons,slots):
        face.material_index=slot
        face.use_smooth=slot==0
    start=height+size*.673
    turned(x,0,(start+7.08)*.5,.012,7.08-start,graphite)
    turned(x,0,7.084,.033,.036,steel,.003)
    turned(x,0,7.12,.09,.04,graphite,.004)


spun('Reading shade',-.58,2.38,.79)
spun('Low shade',.58,2.16,.60)
export('Floor4_CAD/f4_waiting_pendants.glb')
