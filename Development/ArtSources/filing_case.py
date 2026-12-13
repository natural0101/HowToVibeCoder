"""Freestanding HR archive surround. Blender 5.1, factory-empty background session.
Millimetres in Unity axes. The four existing 1500 x 2200 cases are NOT part of this asset.
Place at (-15.6, 0, -4) with identity rotation. Lettering and case count belong to Unity.
"""
import math
import sys
from pathlib import Path


def build():
    items = []

    def loft(mat, rings):
        # Closed return, mitred transitions and outward winding, in Blender axes.
        n = len(rings[0])
        verts, faces = [], []
        for k, ring in enumerate(rings):
            assert len(ring) == n
            verts.extend((-x*.001, -z*.001, y*.001) for x,y,z in ring)
            if k:
                for i in range(n):
                    a, b = (k-1)*n+i, (k-1)*n+(i+1)%n
                    faces.append((a,b,b+n,a+n))
        faces.append(tuple(reversed(range(n))))
        faces.append(tuple(range(len(verts)-n,len(verts))))
        def det(a,b,c):
            return sum(a[i]*(b[(i+1)%3]*c[(i+2)%3]-b[(i+2)%3]*c[(i+1)%3]) for i in range(3))
        volume6 = sum(det(verts[f[0]], verts[f[i]], verts[f[i+1]]) for f in faces for i in range(1,len(f)-1))
        assert abs(volume6) > 1e-8
        if volume6 < 0:
            faces = [f[::-1] for f in faces]
        items.append((mat, verts, faces))

    def length(mat, x0, x1, section):
        loft(mat, [[(x,y,z) for y,z in section] for x in (x0,x1)])

    # A single bent-oak surround. The cheeks stay shallow at the visitor's
    # shoulders and roll forward above head height to shade the continuous lamp.
    path = [(3152,68,1,0,330)]
    for i in range(13):
        t = i/12
        path.append((3152,1850+352*t,1,0,330+260*t*t*(3-2*t)))
    for i in range(1,17):
        angle = math.pi*i/32
        u,v = math.cos(angle),math.sin(angle)
        path.append((3100+52*u,2202+52*v,u,v,590))
    path += [(-x,y,-u,v,z) for x,y,u,v,z in reversed(path)]

    def bend(mat, profile):
        loft(mat, [[(x+a*u, y+a*v, z) for a,z in profile(front)] for x,y,u,v,front in path])
    bend('oak', lambda z: [(0,-254),(6,-260),(78,-260),(84,-254),
                            (84,z-10),(81,z-4),(75,z),(9,z),(3,z-4),(0,z-10)])
    bend('brass', lambda z: [(56,z),(67,z),(66,z+2),(57,z+2)])

    # Scribe panels close only the existing 100 mm gaps. The original binders,
    # shelf edging and lightmapped faces all remain exposed in the four openings.
    for x in (-1600,0,1600):
        length('green',x-48,x+48,[(0,-260),(2202,-260),(2202,227),(0,227)])
    length('green',-3099,3099,[(2202,-260),(2254,-260),(2254,232),(2202,232)])
    for x in (-3194,3194):
        length('green',x-42,x+42,[(0,-256),(68,-256),(68,324),(63,328),(0,328)])
    length('green',-3152,3152,[(0,268),(86,268),(86,280),(81,285),(0,285)])

    # The backs face a public aisle. Return the oak around a recessed acoustic
    # lining, rather than exposing the unfinished dark faces of the four cases.
    # Maximum 24 mm proud, within the reveal of the carpet behind the case.
    length('green',-3230,3230,[(30,-268),(2326,-268),(2326,-260),(30,-260)])
    for i in range(8):
        x = (i-3.5)*798
        length('felt',x-393,x+393,[(112,-272),(2198,-272),(2201,-269),
                                   (2201,-268),(109,-268),(109,-269)])
    for i in range(9):
        x = (i-4)*798
        loft('oak', [[(x+a,y,z) for a,z in [(-16,-268),(-16,-280),(-12,-284),
                      (12,-284),(16,-280),(16,-268)]] for y in (90,2220)])
    for y,h in ((66,48),(2220,104)):
        length('oak',-3208,3208,[(y,-278),(y+4,-282),(y+h-4,-282),
                                  (y+h,-278),(y+h,-268),(y,-268)])

    # Continuous under-cornice optic and rolled shield. Two broad end washes
    # supplement the original centre key in Unity, not one bulb per shelf.
    length('bronze',-3050,3050,[(2254,493),(2254,588),(2233,588),
                                (2229,584),(2229,579),(2238,579),(2238,502),(2229,502),(2229,493)])
    length('opal',-3044,3044,[(2238,503),(2238,578),(2229,578),(2224,573),(2224,513),(2232,503)])

    # Formed index tab, not a separate signboard. The right edge as seen from
    # the aisle steps down like a file divider, while the other end rolls over.
    def tab(inset, z):
        section = [(2130-inset,2338,z)]
        def arc(x,y,r,start):
            for i in range(13):
                t = (start+i/12)*math.pi/2
                section.append((x+r*math.cos(t), y+r*math.sin(t), z))
        arc(2000,2692,130-inset,0)
        section.append((-1810,2822-inset,z))
        for i in range(1,33):
            t = i/32
            s = t*t*(3-2*t)
            section.append((-1810-794*t,2822-inset-(484-inset)*s,z))
        return section

    loft('green',[tab(8,254),tab(0,262),tab(0,564),tab(5,570),tab(10,572)])
    # One brass separator between the permanent title and the changing count.
    length('brass',-825,-813,[(2420,572),(2728,572),(2725,576),(2423,576)])
    return items


def export():
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import office_joinery as j
    (j.ROOT / "Floor2_CAD").mkdir(parents=True,exist_ok=True)
    finishes = {
        'oak':j.finish("Filing pale European oak",(.515,.361,.178),.48),
        'green':j.finish("Filing eucalyptus",(.019,.066,.049),.93),
        'brass':j.metal, 'bronze':j.dark,
        'opal':j.finish("Filing opal wash",(.94,.84,.71),.37,glow=(1,.76,.48)),
        'felt':j.finish("Filing sage felt",(.15,.206,.175),.96)
    }
    parts = build()
    for key, mat in finishes.items():
        vertices,polygons = [],[]
        for name,points,faces in parts:
            if key != name:
                continue
            offset = len(vertices)
            vertices.extend(points)
            polygons.extend(tuple(offset+i for i in f) for f in faces)
        mesh = j.bpy.data.meshes.new(key)
        mesh.from_pydata(vertices,[],polygons)
        mesh.update()
        ob = j.bpy.data.objects.new(key,mesh)
        j.bpy.context.collection.objects.link(ob)
        j.bpy.context.view_layer.objects.active = ob
        j.add(mat)
    j.export("Floor2_CAD/f2_filing_case.glb")


if __name__ == "__main__":
    export()
