"""Half-open delivery carton. Blender 5.1; share the office_joinery exporter.

All dimensions in mm. Work in (Unity X, Unity Z, height), facing the
open edge at -Z. The scene supplies the translation and 24 degree yaw.
"""
from pathlib import Path
from math import cos, sin, radians, tau, pi
from random import Random
import sys

C, S = cos(radians(34)), sin(radians(34))
FINISHES = {
    'board': ("Unbleached kraft", (.44, .274, .142), .87),
    'edge': ("Fluted core", (.222, .101, .043), .94),
    'ink': ("Oxide block print", (.187, .019, .011), .83),
    'paper': ("Greaseproof paper", (.74, .654, .507), .74),
    'bread': ("Toasted edge", (.59, .238, .061), .76),
    'sauce': ("Roast tomato", (.56, .064, .013), .45),
    'cheese': ("Melted mozzarella", (.88, .588, .203), .51),
    'salami': ("Cured pepperoni", (.366, .033, .012), .42),
}


def tray(x, z, y):
    return x, z, y


def lid(x, v, h):
    # RaisedLid: Unity local position (0,105,270), Euler(-34,0,0).
    return x, 270 + C*v - S*h, 105 + S*v + C*h


def build():
    pieces = []
    rng = Random(829)
    jitter = rng.uniform

    def loft(key, rings):
        n = len(rings[0])
        verts = []
        faces = [tuple(reversed(range(n)))]
        for k, ring in enumerate(rings):
            assert len(ring) == n
            verts.extend((-x*.001, -z*.001, y*.001) for x,z,y in ring)
            if k:
                for i in range(n):
                    a, b = (k-1)*n+i, (k-1)*n+(i+1)%n
                    faces.append((a, b, b+n, a+n))
        faces.append(tuple(range(len(verts)-n, len(verts))))
        pieces.append((key, verts, faces))

    def cut(frame, key, outline, bottom, top):
        area = sum(x*b-z*a for (x,z),(a,b) in zip(outline, outline[1:] + outline[:1]))
        if area < 0:
            outline = outline[::-1]
        loft(key, [[frame(x,z,y) for x,z in outline] for y in (bottom,top)])

    def rect(frame, key, x0, x1, z0, z1, h0, h1):
        cut(frame, key, [(x0,z0), (x1,z0), (x1,z1), (x0,z1)], h0,h1)

    # E-flute tray. Rolled-over side walls and a die-cut finger pull.
    rect(tray, 'edge', -190,190, -190,190, -13,-10)
    rect(tray, 'board', -190,190, 186,190, -10,13)
    def front(x, height, depth):
        return x, -depth, height
    pull = [(25*cos(i*pi/12), 13-13*sin(i*pi/12)) for i in range(13)]
    apron = [(-190,-10), (190,-10), (190,13)] + pull + [(-190,13)]
    cut(front, 'board', apron, 186,190)
    for side in (-1,1):
        # Reverse depth on the reflected side to preserve winding.
        def rail(z, h, x):
            return side*x, side*z, h
        rect(rail, 'board', -186,186, -10,13, 186,190)
        cut(rail, 'edge', [(-185,-10), (185,-10), (185,4), (177,12),
                           (-177,12), (-185,4)], 183,186)
        cut(front, 'edge', [(side*x,h) for x,h in
                            [(181,-9), (141,-9), (141,4), (149,12), (181,12)]], 182,186)

    # The lid pivot is inset, not on the back rail. Fold a narrow pocket
    # around its foot, leaving the raised panel clear of the food.
    rect(tray, 'edge', -181,181, 111,117, -10,-2)
    rect(tray, 'board', -181,181, 109,111, -10,3)
    rect(tray, 'board', -180,180, 118,121, -10,-1)
    rect(lid, 'edge', -181,181, -190,-183, -1.5,2)
    rect(lid, 'board', -181,181, -183,119, -1.5,2)
    # Two real steam vents. The sides of each cut taper into the sheet.
    for sign in (-1,1):
        cut(lid, 'board', [(sign*x,v) for x,v in
                           [(150,119), (181,119), (181,130), (150,130),
                            (154,127), (154,122)]], -1.5,2)
    cut(lid, 'board', [(-93,119), (93,119), (89,122), (89,127), (93,130),
                       (-93,130), (-89,127), (-89,122)], -1.5,2)
    rect(lid, 'board', -181,181, 130,158, -1.5,2)
    rect(lid, 'edge', -169,169, 158,160, -1.5,1.5)
    def tab(x, v, h):
        return lid(x, v, h + (v-160)*.15)
    cut(tab, 'board', [(-169,160), (169,160), (169,176), (155,190),
                       (-155,190), (-169,176)], -1.5,1.5)
    for side in (-1,1):
        # Tuck-in wings, with a scoring line along the fold.
        def wing(v, h, x):
            return lid(side*x, side*v, h)
        rect(wing, 'edge', -150,149, -1.5,1.7, 181,183)
        cut(wing, 'board', [(-150,-1.5), (-132,-6), (137,-6), (149,-1.5),
                            (149,2), (-150,2)], 183,190)

    # One-colour landscape stamp. Leave the river and the sun's rim unprinted.
    def stamp(shape):
        cut(lid, 'ink', [(x,v-21) for x,v in shape], 2,2.38)
    stamp([(53*cos(i*pi/22), 15+53*sin(i*pi/22)) for i in range(23)])
    stamp([(-114,14), (-90,9), (-65,3), (-45,-4), (-23,-13), (-1,-23),
           (-23,-38), (-42,-56), (-60,-77), (-81,-61), (-97,-41), (-108,-19)])
    stamp([(114,14), (111,-9), (103,-29), (91,-49), (76,-66), (56,-81),
           (32,-92), (7,-96), (-19,-94), (-42,-87), (-17,-62), (9,-41),
           (35,-24), (61,-10), (87,2)])
    stamp([(-35,3), (-9,6), (15,5), (46,0), (17,-13), (11,-17), (-13,-6)])
    # Single keyline arch following the outside silhouette.
    stamp([(115*cos(i*pi/34), 25+87*sin(i*pi/34)) for i in range(35)] +
          [(106*cos(i*pi/34), 25+78*sin(i*pi/34)) for i in range(34,-1,-1)])

    # Folded parchment with irregular corners, lifted clear of the tray floor.
    rect(tray, 'paper', -150,150, -178,106, -10,-9.3)
    for side in (-1,1):
        loft('paper', [[(side*x,z,y) for z,y in
                        [(lo,h-.7), (hi,h-.7), (hi,h), (lo,h)]][::side]
                       for x,lo,hi,h in [(150,-178,106,-9.3), (161,-176,105,-8.4),
                                        (175,-169,100,side*3-3.5)]])

    # Six separate slices. The large gap faces the counter edge; pull two
    # slices farther out and rotate a little rather than using a radial array.
    def oval(key, x,z, major,minor, ang, bottom,top, n=7):
        line = []
        for i in range(n):
            t = i*tau/n
            a, b = major*cos(t)*jitter(.88,1.08), minor*sin(t)*jitter(.81,1.15)
            line.append((x+a*cos(ang)-b*sin(ang), z+a*sin(ang)+b*cos(ang)))
        cut(tray, key, line, bottom,top)

    for heading, offset in [(-34,10), (13,3), (58,4), (104,2), (149,6), (196,9)]:
        bearing = radians(heading)
        ox, oz = offset*cos(bearing), -38 + offset*sin(bearing)
        def polar(r,t):
            return ox+r*cos(bearing+t), oz+r*sin(bearing+t)
        spread = radians(21.3)
        angles = [spread*(i/5-1) for i in range(11)]
        def wedge(r, inset, start, wobble):
            arc = [polar(r+jitter(-wobble,wobble), t*inset) for t in angles]
            return [polar(start,-.24)] + arc + [polar(start,.24)]
        cut(tray, 'bread', wedge(133,1, 4,1), -9.3,-1.7)
        cut(tray, 'sauce', wedge(125,.98, 6,1), -1.7,.1)
        # A scalloped exposed edge reveals the layer of tomato underneath.
        cheese = [polar(r,jitter(-.37,-.31)) for r in (9,29,53,79,98)]
        cheese += [polar(jitter(116,124), t*.94) for t in angles]
        cheese += [polar(r,jitter(.31,.37)) for r in (99,76,51,24,9)]
        cut(tray, 'cheese', cheese, .1,2.1)
        # Rounded cornicione, pinched at the two cuts and blistered along
        # the top. Sweep backwards so the outward normal points up.
        crust = []
        for t in reversed(angles):
            outer = 130+jitter(-1.6,1.5)
            rise = jitter(8.7,11.8) - 2*abs(t/spread)**5
            width = jitter(9.4,11.5)
            crust.append([(*polar(outer+width*u,t), -8.7+(rise+8.7)*v) for u,v in
                          [(1,.46), (.93,.75), (.58,.95), (-.03,1), (-.65,.91),
                           (-1,.63), (-.88,.27), (-.35,.04), (.54,0), (.86,.14)]])
        loft('bread', crust)
        for i in range(rng.randint(3,5)):
            t = jitter(-.26,.26)
            x,z = polar(jitter(102,110),t)
            oval('bread', x,z, jitter(4,10), jitter(2,5), bearing+t+2*i, 2.1,2.5+.18*i)
        x,z = polar(jitter(28,36),jitter(-.1,.1))
        oval('bread', x,z, jitter(3,6), jitter(1,3), bearing, 2.1,2.5)
        for r,t in ((jitter(49,58), jitter(-.048,.06)),
                    (jitter(86,96), jitter(-.214,-.155)),
                    (jitter(82,98), jitter(.145,.213))):
            x,z = polar(r,t)
            # Thin cured rounds cup as they bake, leaving an uneven lip.
            radius = jitter(12,14)
            phase = jitter(0,tau)
            coin = []
            for scale, h, curl in ((.93,2.1,0), (1,5,1.3), (.8,4.7,.92), (.64,4,0)):
                points = []
                for i in range(12):
                    a = i*tau/12
                    rad = scale*radius*(1+.05*sin(3*a+phase))
                    points.append((x+rad*cos(a), z+rad*sin(a), h+curl*sin(2*a+phase)))
                coin.append(points)
            loft('salami',coin)
            for i in range(rng.randint(1,3)):
                angle = phase+i*2.15
                oval('sauce', x+5*cos(angle),z+5*sin(angle), jitter(1.3,2.7),
                     jitter(1,1.5), phase+i, 4,4.3, 5)

    # Crumbs and a small piece of browned cheese in the empty quarter.
    for x,z,r in [(-39,-148,3), (-26,-133,5), (-21,-139,1.6), (44,-127,3),
                  (26,-110,2), (4,-102,1.5), (-45,-155,2.1)]:
        oval('bread', x,z, r,.6*r, jitter(0,tau), -9.3,-9.3+.64*r, 5)
    oval('cheese', -33,-126, 8,3, .56, -9.3,-8, 7)
    return pieces


def export(geometry):
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import office_joinery as j
    (j.ROOT / "Floor2_CAD").mkdir(parents=True, exist_ok=True)
    for key, finish in FINISHES.items():
        vertices, polygons, smooth = [], [], []
        for choice, points, faces in geometry:
            if choice != key:
                continue
            offset = len(vertices)
            vertices.extend(points)
            if (key == 'bread' and len(points) > 100) or key == 'salami':
                smooth.extend(range(len(polygons)+1, len(polygons)+len(faces)-1))
            polygons.extend(tuple(offset+i for i in face) for face in faces)
        mesh = j.bpy.data.meshes.new(key)
        mesh.from_pydata(vertices, [], polygons)
        mesh.update()
        for index in smooth:
            mesh.polygons[index].use_smooth = True
        obj = j.bpy.data.objects.new(key, mesh)
        j.bpy.context.collection.objects.link(obj)
        j.bpy.context.view_layer.objects.active = obj
        j.add(j.finish(*finish))
    j.export("Floor2_CAD/f2_lunch_box.glb")


if __name__ == "__main__":
    export(build())
