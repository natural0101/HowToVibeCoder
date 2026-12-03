"""Blender 5.1: blender -b --python-exit-code 1 -P generate_anatomy.py
MPFB body topology and game-engine skin weights. Coordinates below are metres,
in game space (X, height, forward). Helpers supply joint centres only.
"""
import json
import math
import os
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector, Quaternion
from mathutils.bvhtree import BVHTree

V = Vector
DATA = Path(os.environ["APPDATA"]) / "Blender Foundation/Blender/5.1/extensions/blender_org/mpfb/data"
OUT = Path(__file__).resolve().parent / "assets/models"
BODY = []
BODY_UV = {}
TEXCOORDS = []
REST = []
LANDMARKS = {}
group = ""
for line in (DATA / "3dobjs/base.obj").read_text().splitlines():
    fields = line.split()
    if not fields:
        continue
    if fields[0] == "v":
        REST.append(V(tuple(float(value) * .1 for value in fields[1:4])))
    elif fields[0] == "vt":
        TEXCOORDS.append(tuple(map(float,fields[1:3])))
    elif fields[0] == "g":
        group = fields[1]
    elif fields[0] == "f" and (group == "body" or group.startswith("joint-")):
        face = tuple(int(c.split("/")[0]) - 1 for c in fields[1:])
        if group == "body":
            BODY.append(face)
            BODY_UV[face]=[TEXCOORDS[int(c.split("/")[1])-1] for c in fields[1:]]
        else:
            LANDMARKS.setdefault(group, set()).update(face)

used = sorted({i for f in BODY for i in f})
floor = min(REST[i].y for i in used)
for v in REST:
    v.y -= floor
JOINT = {name[6:]: sum((REST[i] for i in ids), V()) / len(ids)
         for name, ids in LANDMARKS.items()}
WEIGHTS = [[] for _ in REST]
for bone, entries in json.loads((DATA / "rigs/standard/weights.game_engine.json").read_text())["weights"].items():
    for i, w in entries:
        if w:
            WEIGHTS[i].append((bone, w))
DIGITS = ("thumb", "index", "middle", "ring", "pinky")

# Swatches in sRGB; glTF material factors are linear.
PALETTE = dict(skin="cc9d87", lip="9d574e", ivory="ebe5d5", iris="414334",
    hair="382b25", hairlight="51372b", coal="232732", onyx="1b2028",
    blue="426c97", navy="304d73", denim="37465c", sole="cec6b6",
    crimson="9d2543", lapel="bd3d54", plum="5f385e", velvet="512742",
    silk="83537e", gold="ce9951", teal="448f94", glass="33495a",
    laptop="929fa9", display="202f40", cyan="77c5be", wax="e7c59d",
    flame="fec45a", orb="9f87be", card="ddc49d", ink="53364a")
MATS = {}
PALETTE.update(fps_skin="ffffff",nail="cf9b8b",steel="8c9599",button="452a32",dial="1e3035",titanium="303a49",jointmetal="586879",neon="ff145f")


def hand_uv(uv):
    # Cropped UV islands from jartur69's CC0 skin in MakeHuman skins02.
    # Source and crop coordinates are recorded next to the texture.
    x,y=uv[0]*2048,(1-uv[1])*2048
    if y>1024: x,y=x-734,y-1638
    elif x<1024: x,y=x-12+840,y-279
    else: x,y=x-1467+840,y-279+160
    return x/928,1-y/400


def mat(key):
    if key not in MATS:
        rgb = bytes.fromhex(PALETTE[key])
        m = bpy.data.materials.new(key)
        m.diffuse_color = tuple(((x/255+.055)/1.055)**2.4 for x in rgb) + (1,)
        m.use_nodes = True
        shader = m.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = m.diffuse_color
        shader.inputs["Roughness"].default_value = .24 if key in ("gold","glass","orb","onyx","rosin_amber","rosin_gold") else .78
        if key in ("titanium","jointmetal","GunMetal","MachinedSteel","BrassBolt","solder","tin_cup"):
            shader.inputs["Metallic"].default_value = .90 if key in ("MachinedSteel","BrassBolt","solder","tin_cup") else .78
            shader.inputs["Roughness"].default_value = .18 if key in ("MachinedSteel","BrassBolt","solder","tin_cup") else .32
        if key in ("SelectorRed","SelectorWhite"):
            shader.inputs["Roughness"].default_value = .25
        if key=="neon":
            shader.inputs["Emission Color"].default_value=m.diffuse_color
            shader.inputs["Emission Strength"].default_value=2.5
        if key=="fps_skin":
            image=bpy.data.images.load(str(OUT.parent/"external_cc0/fps_skin/hands.jpg"),check_existing=True)
            tex=m.node_tree.nodes.new("ShaderNodeTexImage")
            tex.image=image
            m.node_tree.links.new(tex.outputs["Color"],shader.inputs["Base Color"])
        MATS[key] = m
    return MATS[key]


def xyz(p):
    return (p[0], -p[2], p[1])


def finish(obj, name, key):
    obj.name = name
    obj.data.materials.append(mat(key))
    return obj


def mesh(name, pts, faces, key):
    data = bpy.data.meshes.new(name)
    data.from_pydata([xyz(p) for p in pts], [], faces)
    data.update()
    if name in ("Black shirt","Notched lapel","Kangaroo pocket"):
        for poly in data.polygons:
            if poly.normal.y>0: poly.flip()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return finish(obj, name, key)


def box(name, p, size, key, bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=xyz(p))
    obj = bpy.context.object
    obj.dimensions = (size[0], size[2], size[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = obj.modifiers.new("Tailored edge", "BEVEL")
        mod.width, mod.segments = bevel, 1
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(obj, name, key)


def oval(name, p, radii, key):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, location=xyz(p))
    obj = bpy.context.object
    obj.scale = (radii[0], radii[2], radii[1])
    return finish(obj, name, key)


def wire(name, points, radius, key, closed=False):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions, curve.bevel_depth, curve.bevel_resolution = "3D", radius, 1
    spline = curve.splines.new("POLY")
    spline.points.add(len(points)-1)
    for v, p in zip(spline.points, points):
        v.co = (*xyz(p), 1)
    spline.use_cyclic_u = closed
    o = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(key))
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.convert(target="MESH")
    o.select_set(False)


def loft(name, rings, key, sides=20):
    pts = []
    for h, rx, rz, front in rings:
        for j in range(sides):
            a = j*math.tau/sides
            pts.append((rx*math.sin(a), h, front+rz*math.cos(a)))
    faces = [(j+sides*k, (j+1)%sides+sides*k, (j+1)%sides+sides*(k+1), j+sides*(k+1))
             for k in range(len(rings)-1) for j in range(sides)]
    faces += [tuple(reversed(range(sides))),tuple(range(len(pts)-sides,len(pts)))]
    return mesh(name, pts, faces, key)


def frame(forward, across):
    f = V(forward).normalized()
    a = (V(across) - f*f.dot(V(across))).normalized()
    return Matrix((f,a,f.cross(a))).transposed()


# Contact frames in the same metre-space as the four runtime weapon assemblies.
# X is mirrored once by VisualEngine3D.Arm, as for the original MPFB arms.
# Authored MPFB key poses in the arm-local coordinate system used by ArmAssembly.
# Each digit stores its knuckle offset from the wrist and three bone rotations
# (quaternions in w,x,y,z order). Flexion preserves the MPFB phalanx lengths.
CONTACT_KEYS = json.loads((OUT.parent / "poses/fps_grips.json").read_text())


def pistol_grip_right(kind):
    j = lambda key: JOINT["r-" + key]
    wrist_rest = j("hand")
    mid_rest = j("finger-3-1")
    f_rest = (mid_rest - wrist_rest).normalized()
    u_rest = (j("finger-2-1") - j("finger-5-1")) * (-1.0)
    a_rest = (u_rest - f_rest * f_rest.dot(u_rest)).normalized()
    palm_rest = f_rest.cross(a_rest).normalized()
    rest_frame = Matrix((f_rest, a_rest, palm_rest)).transposed()
    away_rest = (mid_rest - wrist_rest).cross(j("finger-2-1") - j("finger-5-1")).normalized()

    if kind == "fps_uzi":
        f_target = V((-0.22, -0.04, 0.975)).normalized()
        u_target = V((-0.04, -0.95, -0.31)).normalized()
        a_target = (u_target - f_target * f_target.dot(u_target)).normalized()
        palm_target = f_target.cross(a_target).normalized()
        hand_rot = Matrix((f_target, a_target, palm_target)).transposed() @ rest_frame.transposed()

        mid_knuckle = V((-0.215, -0.182, 0.672))
        dest_wrist = mid_knuckle - hand_rot @ (mid_rest - wrist_rest)
        dest_elbow = V((-0.365, -0.375, 0.355))

        digit_dirs = {
            "thumb": [
                (V(( 0.85,  0.25,  0.46)), V((-0.65,  0.65, -0.38))),
                (V(( 0.40,  0.08,  0.91)), V(( 0.35,  0.85, -0.38))),
                (V((-0.05,  0.04,  0.998)), V(( 0.65,  0.74, -0.15))),
            ],
            "index": [
                (V(( 0.02,  0.06,  0.998)), V((-0.95,  0.18,  0.22))),
                (V(( 0.38,  0.02,  0.925)), V((-0.82,  0.12,  0.56))),
                (V(( 0.96,  0.00,  0.280)), V(( 0.25,  0.10,  0.96))),
            ],
            "middle": [
                (V(( 0.58,  0.00,  0.815)), V((-0.78,  0.05,  0.62))),
                (V(( 0.92,  0.00, -0.390)), V(( 0.39,  0.05,  0.92))),
                (V(( 0.42,  0.02, -0.910)), V(( 0.91,  0.05,  0.42))),
            ],
            "ring": [
                (V(( 0.48,  0.00,  0.877)), V((-0.84,  0.00,  0.54))),
                (V(( 0.96,  0.00, -0.280)), V(( 0.28,  0.00,  0.96))),
                (V(( 0.52,  0.02, -0.850)), V(( 0.85,  0.00,  0.52))),
            ],
            "pinky": [
                (V(( 0.42,  0.00,  0.908)), V((-0.88, -0.05,  0.47))),
                (V(( 0.96,  0.02, -0.280)), V(( 0.28, -0.05,  0.96))),
                (V(( 0.62,  0.04, -0.780)), V(( 0.78, -0.05,  0.62))),
            ],
        }
    else:
        f_target = V((-0.18, -0.15, 0.972)).normalized()
        u_target = V((-0.03, -0.78, -0.625)).normalized()
        a_target = (u_target - f_target * f_target.dot(u_target)).normalized()
        palm_target = f_target.cross(a_target).normalized()
        hand_rot = Matrix((f_target, a_target, palm_target)).transposed() @ rest_frame.transposed()

        mid_knuckle = V((-0.213, -0.167, 0.642))
        dest_wrist = mid_knuckle - hand_rot @ (mid_rest - wrist_rest)
        dest_elbow = V((-0.345, -0.215, 0.325))

        digit_dirs = {
            "thumb": [
                (V(( 0.82,  0.44,  0.36)), V((-0.25,  0.65, -0.72))),
                (V(( 0.38,  0.18,  0.91)), V(( 0.55,  0.55, -0.62))),
                (V((-0.06,  0.12,  0.99)), V(( 0.95,  0.25, -0.08))),
            ],
            "index": [
                (V(( 0.06, -0.02,  0.998)), V((-0.95,  0.18,  0.24))),
                (V(( 0.52, -0.06,  0.852)), V((-0.80,  0.14,  0.58))),
                (V(( 0.95,  0.02, -0.310)), V(( 0.30,  0.12,  0.95))),
            ],
            "middle": [
                (V(( 0.95, -0.06,  0.30)), V((-0.28, -0.25,  0.92))),
                (V(( 0.74,  0.16, -0.65)), V(( 0.62, -0.20,  0.76))),
                (V(( 0.12,  0.24, -0.96)), V(( 0.96,  0.05,  0.15))),
            ],
            "ring": [
                (V(( 0.95, -0.06,  0.30)), V((-0.28, -0.25,  0.92))),
                (V(( 0.74,  0.16, -0.65)), V(( 0.62, -0.20,  0.76))),
                (V(( 0.14,  0.24, -0.96)), V(( 0.96,  0.05,  0.16))),
            ],
            "pinky": [
                (V(( 0.95, -0.05,  0.30)), V((-0.28, -0.25,  0.92))),
                (V(( 0.76,  0.16, -0.63)), V(( 0.60, -0.20,  0.77))),
                (V(( 0.18,  0.24, -0.95)), V(( 0.95,  0.05,  0.20))),
            ],
        }

    source = wrist_rest - j("elbow")
    axis = source.normalized()
    stretch = Matrix.Identity(3) + Matrix([list(axis * axis[n]) for n in range(3)]) * (
        (dest_wrist - dest_elbow).length / source.length - 1.0
    )
    fore_rot = source.rotation_difference(dest_wrist - dest_elbow).to_matrix()
    transforms = {
        "lowerarm_r": (j("elbow"), dest_elbow, fore_rot @ stretch),
        "hand_r": (wrist_rest, dest_wrist, hand_rot),
    }

    signet = None
    for d, name in enumerate(DIGITS, 1):
        pos = dest_wrist + hand_rot @ (j(f"finger-{d}-1") - wrist_rest)
        segs = digit_dirs[name]
        for k, (dir_v, dor_v) in enumerate(segs, 1):
            rest_start = j(f"finger-{d}-{k}")
            rest_end = j(f"finger-{d}-{k+1}")
            delta_rest = rest_end - rest_start
            along_rest = delta_rest.normalized()
            dorsal_rest = (away_rest - along_rest * along_rest.dot(away_rest)).normalized()
            rest_b = Matrix((along_rest, dorsal_rest, along_rest.cross(dorsal_rest)))

            along = dir_v.normalized()
            dorsal = (dor_v - along * along.dot(dor_v)).normalized()
            targ_b = Matrix((along, dorsal, along.cross(dorsal))).transposed()
            rot = targ_b @ rest_b

            transforms[f"{name}_{k:02}_r"] = (rest_start, pos.copy(), rot)
            delta = rot @ delta_rest
            if name == "ring" and k == 1:
                signet = (pos + delta * 0.28, delta.normalized())
            pos = pos + delta

    return transforms, signet


def _base_keyed_grip(kind, side):
    if kind in ("fps_shotgun", "fps_uzi") and side == "r":
        return pistol_grip_right(kind)
    key = CONTACT_KEYS[kind.removeprefix("fps_")][side]
    joint = lambda name: JOINT[f"{side}-{name}"]
    wrist, elbow = V(key["wrist"]), V(key["elbow"])
    source = joint("hand") - joint("elbow")
    axis = source.normalized()
    stretch = Matrix.Identity(3) + Matrix([list(axis*axis[n]) for n in range(3)]) * (
        (wrist-elbow).length/source.length - 1)
    transforms = {
        "lowerarm_"+side: (joint("elbow"), elbow, Quaternion(key["forearm"]).to_matrix() @ stretch),
        "hand_"+side: (joint("hand"), wrist, Quaternion(key["hand"]).to_matrix()),
    }
    if kind=="fps_uzi" and side=="l":
        org,pos,rotation=transforms["hand_l"]
        transforms["hand_l"]=org,pos+V((.007,-.004,0)),rotation
    signet = None
    for d, name in enumerate(DIGITS, 1):
        root, *rotations = key["digits"][name]
        pos = wrist + V(root)
        for k, rotation in enumerate(rotations, 1):
            rest = joint(f"finger-{d}-{k}")
            rot = Quaternion(rotation).to_matrix()
            transforms[f"{name}_{k:02}_{side}"] = (rest, pos, rot)
            delta = rot @ (joint(f"finger-{d}-{k+1}") - rest)
            if name == "ring" and k == 1:
                signet = (pos + delta*.42, delta.normalized())
            pos = pos + delta
    def aim_digit(digit,shift,tip_offset):
        root=transforms[f"{digit}_01_{side}"][1]
        origin,pos,rot=transforms[f"{digit}_03_{side}"]
        index=DIGITS.index(digit)+1
        tip=pos+rot@(joint(f"finger-{index}-4")-origin)
        turn=(tip-root).rotation_difference(tip+V(tip_offset)-root-V(shift)).to_matrix()
        for k in range(1,4):
            name=f"{digit}_{k:02}_{side}"
            origin,pos,rot=transforms[name]
            transforms[name]=origin,root+V(shift)+turn@(pos-root),turn@rot
    if side=="l" and kind=="fps_shotgun":
        aim_digit("pinky",(.006,0,0),(.015,.001,.002))
        aim_digit("thumb",(0,-.005,.005),(-.006,-.042,.034))
    if side=="l" and kind=="fps_uzi":
        aim_digit("pinky",(.018,.002,.007),(.029,.008,.012))
        aim_digit("middle",(.009,0,-.003),(.018,.005,-.008))
        aim_digit("index",(0,0,0),(.002,.005,-.006))
        aim_digit("thumb",(0,-.005,.005),(-.007,-.046,.038))
    return transforms, signet


def shotgun_contact_grip(side):
    J=JOINT;old=_base_keyed_grip
    # Exact coordinate map of the existing Unity weapon transform, no guessed grip origin.
    ry=Matrix.Rotation(math.radians(166),3,'Y')
    palm=V((.188,-.161,.609));handle=V((0,-.068,.061))
    pos=palm-ry@handle
    A=Matrix.Rotation(math.radians(-166),3,'Y');T=V((-pos.x,pos.y,pos.z))
    def ag(p):return T+A@p
    def rg(v):return A@v
    def oldgun(p):return V((-.18-p.x,p.y+.12,.66-p.z))
    O=Matrix.Diagonal((-1,1,-1))
    def frm(f,a):
     f=f.normalized();a=(a-f*a.dot(f)).normalized()
     return Matrix((f,a,f.cross(a))).transposed()
    def transform_chain(ts,side,digit,root,dirs):
     d=DIGITS.index(digit)+1
     away=(J[side+'-finger-3-1']-J[side+'-hand']).cross(J[side+'-finger-2-1']-J[side+'-finger-5-1']).normalized()
     if side=='l':away=-away
     p=root.copy()
     for k,(direction,dorsal) in enumerate(dirs,1):
      org=J[f'{side}-finger-{d}-{k}'];delta=J[f'{side}-finger-{d}-{k+1}']-org
      rot=frm(direction,dorsal)@frm(delta,away).transposed()
      ts[f'{digit}_{k:02}_{side}']=(org,ag(p),A@rot)
      p+=rot@delta
     return p
    metrics={}
    def new_grip(kind,side):
     if kind!='fps_shotgun':return old(kind,side)
     ts={};j=lambda k:J[side+'-'+k]
     if side=='r':
      fr=frm(j('finger-3-1')-j('hand'),j('finger-2-1')-j('finger-5-1'))
      target=frm(V((-.18,-.15,-.972)),V((0,.989,-.15)))
      hand=target@fr.transposed();mid=V((.029,-.044,.035))
      wrist=mid-hand@(j('finger-3-1')-j('hand'));elbow=V((.18,-.15,.36))
     else:
      oldts,_=old(kind,side)
      hand=O@oldts['hand_l'][2]
      wrist=oldgun(oldts['hand_l'][1])+V((.004,-.005,.035));elbow=V((-.40,-.26,.34))
     ts['hand_'+side]=(j('hand'),ag(wrist),A@hand)
     src=j('hand')-j('elbow');axis=src.normalized()
     stretch=Matrix.Identity(3)+Matrix([list(axis*axis[n]) for n in range(3)])*((wrist-elbow).length/src.length-1)
     ts['lowerarm_'+side]=(j('elbow'),ag(elbow),A@src.rotation_difference(wrist-elbow).to_matrix()@stretch)
     for d,name in enumerate(DIGITS,1):
      root=wrist+hand@(j(f'finger-{d}-1')-j('hand'))
      if side=='r' and name not in ('thumb','index'):
       axis=V((0,-.55,.835)).normalized();center=V((0,-.055,.050))
       center+=axis*(root-center).dot(axis);radial=root-center;radius=radial.length
       dirs=[]
       for k in range(1,4):
        length=(j(f'finger-{d}-{k+1}')-j(f'finger-{d}-{k}')).length
        target_radius=max(.029, radius-length+.002)
        cosine=max(-.99,min(.99,(radius*radius+target_radius*target_radius-length*length)/(2*radius*target_radius)))
        angle=-math.acos(cosine)
        nxt=(Quaternion(axis,angle)@radial)*(target_radius/radius)
        dirs.append((nxt-radial,(nxt+radial).normalized()));radial=nxt;radius=target_radius
      elif side=='r' and name=='index':
       dirs=[(V((0,-.50,-.866)),V((1,0,0))),(V((-.3,-.30,-.905)),V((.94,0,-.3))),(V((-.60,.15,-.786)),V((.79,0,-.6)))]
      elif side=='r':
       dirs=[(V((-.85,.10,-.5)),V((0,1,0))),(V((-.50,.15,-.85)),V((0,1,-.2))),(V((.3,-.2,-.93)),V((-1,0,0)))]
      elif name=='thumb':
       dirs=[(V((-.1,.68,-.72)),V((-1,.1,0))),(V((.12,.58,-.805)),V((-1,.3,0))),(V((.40,.35,-.846)),V((0,1,0)))]
      else:
       # Lay the phalanges around the forend cross-section, with their full rest lengths.
       c=V((0,-.002,root.z));rad=root-c;rad.z=0;radius=rad.length
       dirs=[]
       for k in range(1,4):
        length=(j(f'finger-{d}-{k+1}')-j(f'finger-{d}-{k}')).length
        target_radius=max(.039,radius-length+.002)
        cosine=max(-.99,min(.99,(radius*radius+target_radius*target_radius-length*length)/(2*radius*target_radius)))
        angle=math.acos(cosine)
        nxt=(Quaternion(V((0,0,1)),angle)@rad)*(target_radius/radius)
        dirs.append((nxt-rad,(nxt+rad).normalized()));rad=nxt;radius=target_radius
      tip=transform_chain(ts,side,name,root,dirs)
      metrics[side+'_'+name]={'root':list(root),'tip':list(tip)}
     org,p,rot=ts['ring_01_'+side];delta=rot@(j('finger-4-2')-org)
     return ts,(p+delta*.5,delta.normalized())

    return new_grip("fps_shotgun",side)

_SHOTGUN_CONTACT_TREE = None

def fit_shotgun_contact_pads(obj):
    """Compress sub-millimetre skin overlap against the authored stock triangles."""
    global _SHOTGUN_CONTACT_TREE
    if _SHOTGUN_CONTACT_TREE is None:
        import struct
        raw=(OUT/"weapon_shotgun_90s.glb").read_bytes()
        size=struct.unpack_from("<I",raw,12)[0]
        document=json.loads(raw[20:20+size]);blob=raw[28+size:]
        def accessor(index):
            a=document["accessors"][index];v=document["bufferViews"][a["bufferView"]]
            fmt={5126:"f",5125:"I",5123:"H",5121:"B"}[a["componentType"]]
            n={"VEC3":3,"SCALAR":1}[a["type"]];fmt="<"+fmt*n
            stride=v.get("byteStride",struct.calcsize(fmt));offset=v.get("byteOffset",0)+a.get("byteOffset",0)
            return [struct.unpack_from(fmt,blob,offset+i*stride) for i in range(a["count"])]
        vertices=[];faces=[]
        for node in document["nodes"]:
            if "mesh" not in node:continue
            if any(k in node for k in ("matrix","translation","rotation","scale")):
                raise ValueError("Shotgun source frame changed; recalibrate contact pose before export")
            for primitive in document["meshes"][node["mesh"]]["primitives"]:
                off=len(vertices);vertices.extend(V(p) for p in accessor(primitive["attributes"]["POSITION"]))
                ids=[x[0] for x in accessor(primitive["indices"])]
                faces.extend(tuple(off+x for x in ids[i:i+3]) for i in range(0,len(ids),3))
        _SHOTGUN_CONTACT_TREE=BVHTree.FromPolygons(vertices,faces)
    r=Matrix.Rotation(math.radians(166),3,"Y")
    p=V((.188,-.161,.609))-r@V((0,-.068,.061))
    a=Matrix.Rotation(math.radians(-166),3,"Y");t=V((-p.x,p.y,p.z))
    inv=a.inverted()
    for vertex in obj.data.vertices:
        co=vertex.co;point=inv@(V((co.x,co.z,-co.y))-t)
        if point.z<-.015:continue
        hit,normal,_,distance=_SHOTGUN_CONTACT_TREE.find_nearest(point)
        if 0<distance<.0016 and (point-hit).dot(normal)<0:
            vertex.co=xyz(t+a@(hit+normal*.00025))


def keyed_grip(kind,side):
    if kind=="fps_shotgun":return shotgun_contact_grip(side)
    return _base_keyed_grip(kind,side)


def bare_hands_pose(side):
    sign = 1.0 if side == "l" else -1.0
    j = lambda key: JOINT[f"{side}-{key}"]
    wrist_rest = j("hand")
    mid_rest = j("finger-3-1")
    palm_sign = 1.0 if side == "l" else -1.0
    f_rest = (mid_rest - wrist_rest).normalized()
    u_rest = (j("finger-2-1") - j("finger-5-1")) * palm_sign
    a_rest = (u_rest - f_rest * f_rest.dot(u_rest)).normalized()
    palm_rest = f_rest.cross(a_rest).normalized()
    rest_frame = Matrix((f_rest, a_rest, palm_rest)).transposed()
    away_rest = -palm_rest

    f_target = V((-sign * 0.22, 0.24, 0.945)).normalized()
    palm_raw = V((-sign * 0.78, -0.35, 0.52)).normalized()
    palm_target = (palm_raw - f_target * f_target.dot(palm_raw)).normalized()
    a_target = palm_target.cross(f_target).normalized()
    target_frame = Matrix((f_target, a_target, palm_target)).transposed()
    hand_rot = target_frame @ rest_frame.transposed()

    mid_knuckle = V((sign * 0.165, -0.135, 0.625))
    dest_wrist = mid_knuckle - hand_rot @ (mid_rest - wrist_rest)
    dest_elbow = V((sign * 0.340, -0.320, 0.305))

    source = wrist_rest - j("elbow")
    axis = source.normalized()
    stretch = Matrix.Identity(3) + Matrix([list(axis * axis[n]) for n in range(3)]) * (
        (dest_wrist - dest_elbow).length / source.length - 1.0
    )
    across = j("finger-2-1") - j("finger-5-1")
    fore_rot = frame(dest_wrist - dest_elbow, hand_rot @ across) @ frame(source, across).transposed()
    transforms = {
        "lowerarm_" + side: (j("elbow"), dest_elbow, fore_rot @ stretch),
        "hand_" + side: (wrist_rest, dest_wrist, hand_rot),
    }

    idx_up = a_target * palm_sign
    dorsal_base = -palm_target
    signet = None
    for d, name in enumerate(DIGITS, 1):
        pos = dest_wrist + hand_rot @ (j(f"finger-{d}-1") - wrist_rest)
        if d == 1:
            segs = [
                (f_target * 0.65 + idx_up * 0.52 + palm_target * 0.55, idx_up * 0.75 - palm_target * 0.66),
                (f_target * 0.80 + idx_up * 0.22 + palm_target * 0.55, idx_up * 0.68 - palm_target * 0.73),
                (f_target * 0.66 - idx_up * 0.08 + palm_target * 0.75, idx_up * 0.62 - palm_target * 0.78),
            ]
        else:
            spread = (3.5 - d) * 0.085
            segs = []
            for k, curl in enumerate((0.26, 0.64, 0.96)):
                ca = curl + 0.04 * (d - 2)
                dir_v = f_target * math.cos(ca) + palm_target * math.sin(ca) + idx_up * (spread * math.cos(ca))
                dor_v = dorsal_base * math.cos(ca) + f_target * math.sin(ca)
                segs.append((dir_v, dor_v))

        for k, (dir_v, dor_v) in enumerate(segs, 1):
            rest_start = j(f"finger-{d}-{k}")
            rest_end = j(f"finger-{d}-{k+1}")
            delta_rest = rest_end - rest_start
            along_rest = delta_rest.normalized()
            dorsal_rest = (away_rest - along_rest * along_rest.dot(away_rest)).normalized()
            rest_b = Matrix((along_rest, dorsal_rest, along_rest.cross(dorsal_rest)))

            along = dir_v.normalized()
            dorsal = (dor_v - along * along.dot(dor_v)).normalized()
            targ_b = Matrix((along, dorsal, along.cross(dorsal))).transposed()
            rot = targ_b @ rest_b

            transforms[f"{name}_{k:02}_{side}"] = (rest_start, pos.copy(), rot)
            delta = rot @ delta_rest
            if name == "ring" and k == 1:
                signet = (pos + delta * 0.42, delta.normalized())
            pos = pos + delta

    return transforms, signet


def contact_pose(kind, side):
    if kind == "fps_bare":
        return bare_hands_pose(side)
    if kind not in ("fps_solder", "fps_net"):
        return keyed_grip(kind, side)
    j=lambda key: JOINT[side+"-"+key]
    axis=V((0,0,-1))
    if side=="r":
        # Arm mirrors X at draw time: (-X,+Y) puts the knuckles upper right.
        roll=math.radians(135)
        c=V((-.18,-.15,.62))
        radial,tangent=V((math.cos(roll),math.sin(roll),0)),V((-math.sin(roll),math.cos(roll),0))
    else:
        c,radial,tangent=V((.16,-.15,.70)),V((1,0,0)),V((0,1,0))
    wrist=j("hand"); mid=j("finger-3-1")
    # MPFB hands are mirrored: orient BOTH rest normals into the palm.
    palm_sign=1 if side=="l" else -1
    f_rest=(mid-wrist).normalized()
    u_rest=(j("finger-2-1")-j("finger-5-1"))*palm_sign
    a_rest=(u_rest-f_rest*f_rest.dot(u_rest)).normalized()
    palm_rest=f_rest.cross(a_rest).normalized()
    rest_frame=Matrix((f_rest,a_rest,palm_rest)).transposed()
    f_target=tangent.normalized()
    palm_target=(-radial).normalized()
    if side=="r":
        # Set the index-to-pinky axis first. Its projection follows the handle,
        # while the wrist sits below and behind the row of knuckles.
        f_target=V((.42,.65,.63)).normalized()
        palm_target=f_target.cross(axis).normalized()
    a_target=palm_target.cross(f_target).normalized()
    target_frame=Matrix((f_target,a_target,palm_target)).transposed()
    hand=target_frame@rest_frame.transposed()
    assert abs(hand.determinant()-1)<1e-6
    assert (hand@palm_rest).dot(palm_target)>.999999
    if side=="r":
        knuckle=c+V((-.033,.017,.009))
    else:
        knuckle=c+radial*.044-tangent*.003
    dest_wrist=knuckle-hand@(mid-wrist)
    dest_elbow=dest_wrist+V((-.26,-.09,-.21) if side=="r" else (.15,-.19,-.28))
    transforms={}
    for name,a,b,p,q in [("upperarm",j("shoulder"),j("elbow"),dest_elbow-V((0,0,.2)),dest_elbow),
                         ("lowerarm",j("elbow"),wrist,dest_elbow,dest_wrist)]:
        src=b-a; dst=q-p; u=src.normalized()
        stretch=Matrix.Identity(3)+Matrix([list(u*u[n]) for n in range(3)])*(dst.length/src.length-1)
        # Preserve the palm roll through the forearm. Shortest-arc rotation alone
        # leaves a 90-degree twist at the wrist and collapses weighted vertices.
        across=j("finger-2-1")-j("finger-5-1")
        rotation=frame(dst,hand@across)@frame(src,across).transposed()
        transforms[name+"_"+side]=(a,p,rotation@stretch)
    transforms["hand_"+side]=(wrist,dest_wrist,hand)
    signet=None
    for d,name in enumerate(DIGITS,1):
        chain=[j(f"finger-{d}-{k}") for k in range(1,5)]
        metacarpal=hand@(chain[0]-wrist)
        pos=dest_wrist+metacarpal
        if side=="r" and d==1:
            # Oppose the mobile thumb metacarpal before curling its phalanges.
            pos=c+V((-.046,-.026,.012))
        if side=="r" and d>=2:
            along=(.030,.009,-.011,-.031)[d-2]
            azimuth=math.radians((142,146,143,132)[d-2])
            radius=(.036,.037,.034,.028)[d-2]
            pos=c+V((radius*math.cos(azimuth),radius*math.sin(azimuth),along))
        thumb_direction=(c+axis*.035+radial*.032+tangent*.025-pos).normalized()
        total_angle=0
        parent=hand
        for k in range(3):
            rest=chain[k+1]-chain[k]
            if side=="r" and d==1:
                # Oppose the thumb along the exposed side, aiming at the guard.
                target=c+V(((-.024,-.026,.025),(.011,-.018,.036),(.022,.006,.038))[k])
                direction=(target-pos).normalized()
            elif side=="r":
                # The transverse chord is fixed by bone length and axial travel.
                # Solve its sweep so each successive joint wraps under the tape.
                next_radius=((.024,.021,.019) if d==5 else (.027,.023,.021))[k]
                dz=-rest.length*.08
                chord_sq=rest.length_squared-dz*dz
                cos_sweep=(radius**2+next_radius**2-chord_sq)/(2*radius*next_radius)
                azimuth-=math.acos(max(-1,min(1,cos_sweep)))
                joint=c+V((next_radius*math.cos(azimuth),next_radius*math.sin(azimuth),pos.z-c.z+dz))
                direction=(joint-pos).normalized()
                radius=next_radius
            elif d==1:
                direction=(thumb_direction-axis*(.12*k)-radial*(.12*k)).normalized()
            else:
                total_angle+=(.85,1.10,.75)[k]
                direction=tangent*math.cos(total_angle)-radial*math.sin(total_angle)
            rot=(parent@rest).rotation_difference(direction).to_matrix()@parent
            if side=="r":
                parent=rot
            transforms[f"{name}_{k+1:02}_"+side]=(chain[k],pos.copy(),rot)
            delta=rot@rest
            assert abs(delta.length-rest.length)<1e-6
            assert rot.determinant()>.999
            if d==4 and k==0: signet=(pos+delta*.42,delta.normalized())
            pos+=delta
    return transforms,signet


def solder_palm_fit(p):
    # Flesh conforms to the cylindrical tape. Allow for the chords between
    # neighbouring skin vertices as well as the raised edge of the tape.
    x,y=p.x+.18,p.y+.15
    r=math.hypot(x,y)
    if .55 < p.z < .684 and 0 < r < .0142:
        return V((-.18+x*.0142/r,-.15+y*.0142/r,p.z))
    return p


def pose(kind, side, support_wrist=None):
    if kind.startswith("fps_"): return contact_pose(kind,side)
    sign = 1 if side=="l" else -1
    j = lambda key: JOINT[side+"-"+key]
    shoulder, elbow, wrist = [j(k) for k in ("shoulder","elbow","hand")]
    if kind=="fps":
        dest_elbow = V((.28,-.40,.26) if sign==1 else (-.38,-.40,.22))
        dest_wrist = V((-.085,-.185,.68) if sign==1 else (-.20,-.22,.54))
        if support_wrist is not None: dest_wrist = support_wrist.copy()
    elif kind=="partner":
        dest_elbow = V((sign*.235,1.09,.12))
        dest_wrist = V((-.018,1.245,.36) if sign==1 else (-.122,1.21,.235))
    elif kind=="coder_seated":
        # The chair and keyboard remain full size in the level. Raise the forearms
        # in model space so the scaled fingertips still rest on the keys.
        dest_elbow, dest_wrist = V((sign*.22,.925,.23)), V((sign*.12,1.012,.49))
    elif kind=="boss":
        dest_elbow = V((sign*.36,1.08,.12 if sign==1 else -.04))
        dest_wrist = V((sign*.30,1.04,.43 if sign==1 else .27))
    elif kind=="coder":
        dest_elbow, dest_wrist = V((sign*.235,1.02,.105)),V((sign*.145,1.020,.274))
    else:
        dest_elbow, dest_wrist = V((sign*.25,1.15,.12)),V((sign*.155,1.31,.30))
    transforms = {}
    def put(name, origin, dest, rot):
        transforms[name+"_"+side] = (origin,dest,rot)
    def limb(name, a,b, c,d):
        src, dst = b-a,d-c
        rotation = src.rotation_difference(dst).to_matrix()
        # Stretch along bone axis only; retain the anatomical cross section.
        u = src.normalized()
        stretch = Matrix.Identity(3) + Matrix([list(u*u[n]) for n in range(3)])*(dst.length/src.length-1)
        put(name,a,c,rotation@stretch)
    shoulder_dest = shoulder + seated_shift() if kind=="coder_seated" else shoulder
    limb("upperarm",shoulder,elbow,shoulder_dest,dest_elbow)
    limb("lowerarm",elbow,wrist,dest_elbow,dest_wrist)
    mid, index, pinky = [j(f"finger-{d}-1") for d in (3,2,5)]
    if kind in ("fps","partner"):
        direction = (-.26,.30,.92) if sign==1 else (.18,.36,.92)
        across = (.18,.24,-.95) if sign==1 else (0,.98,.10)
        # Lay the support palm below the prop, its fingers turning around the side.
        if sign==1: direction=(-.52,.20,.80); across=(.75,.0,.65)
    elif kind=="coder_seated":
        direction=(0,-.07,1); across=(-sign,0,0)
    else:
        direction=(-sign*.46,.07,.88) if kind=="coder" else (-sign*.61,-.20,.78)
        across=(sign*.85,.03,.45) if kind=="coder" else (-sign*.75,.02,-.59)
    hand = frame(direction,across) @ frame(mid-wrist,index-pinky).transposed()
    put("hand",wrist,dest_wrist,hand)
    signet = None
    for d, name in enumerate(DIGITS,1):
        chain=[j(f"finger-{d}-{k}") for k in range(1,5)]
        pos = dest_wrist+hand@(chain[0]-wrist)
        for k in range(3):
            rest = chain[k+1]-chain[k]
            if kind in ("fps","partner") and d>1:
                if sign==-1:
                    goals=[(.75,.02,.66),(.91,.05,-.30),(.22,.09,-.96)]
                    if d==2: goals=[(.32,.12,.94),(.40,.0,.91),(.60,-.16,.76)]
                else:
                    goals=[(-.85,.32,.42),(-.30,.90,.18),(.55,.77,-.10)]
                target=V(goals[k]).normalized()
            elif kind in ("fps","partner") and d==1:
                goals = [(-.10,.49,.83),(-.45,.65,.56),(-.70,.68,.20)] if sign==1 else [
                    (.38,.66,.62),(.18,.44,.89),(.08,.22,.97)]
                target=V(goals[k]).normalized()
            elif kind=="coder":
                # Both thumbs sit alongside the deck. The other fingers extend
                # beneath it and support its underside on the distal pads.
                target=V((-sign*.35,.01,.94) if d==1 else (-sign*.78,.11-.075*k,.63)).normalized()
            elif kind=="coder_seated" and d>1:
                target=V((0,-.10-.14*k,1)).normalized()
            else:
                target=(hand@rest).normalized()
                if kind=="seer" and d>1: target=(target+V((0,-.20*k,0))).normalized()
            rot=(hand@rest).rotation_difference(target).to_matrix()@hand
            put(f"{name}_{k+1:02}",chain[k],pos,rot)
            if d==4 and k==0:
                signet=(pos+target*rest.length*.45,target)
            pos=pos+target*rest.length
    return transforms,signet


def seated_shift():
    return V((0,.615-JOINT["l-upper-leg"].y,0))


def lower_pose(kind):
    """Joint-space sitting / staggered combat stance, never squash the body."""
    transforms={}
    if kind=="coder_seated":
        for entries in WEIGHTS:
            for bone,_ in entries:
                transforms[bone]=(V(),seated_shift(),Matrix.Identity(3))
    for side,sign in (("l",1),("r",-1)):
        hip,knee,ankle=[JOINT[side+"-"+j] for j in ("upper-leg","knee","ankle")]
        if kind=="coder_seated":
            h=hip+seated_shift(); k=V((h.x,h.y,h.z+.40)); a=V((h.x,.105,k.z))
            assert abs((k-h).normalized().dot((a-k).normalized()))<1e-6
        else:
            h=hip; k=V((sign*.23,.49,.13 if sign==1 else -.10))
            a=V((sign*.30,ankle.y,.22 if sign==1 else -.16))
        for bone,start,end,dest,target in (("thigh",hip,knee,h,k),("calf",knee,ankle,k,a)):
            src=end-start; dst=target-dest; u=src.normalized()
            stretch=Matrix.Identity(3)+Matrix([list(u*u[n]) for n in range(3)])*(dst.length/src.length-1)
            transforms[bone+"_"+side]=(start,dest,src.rotation_difference(dst).to_matrix()@stretch)
        for bone in ("foot","ball"):
            transforms[bone+"_"+side]=(ankle,a,Matrix.Identity(3))
    return transforms


def walnut_fit(p):
    # The soft pads flatten against the oval sections of the authored wooden grip.
    # This is a positional correction in arm space, applied before AO and nails.
    profiles = (
        (-0.112, 0.104, 0.023, 0.021),
        (-0.100, 0.095, 0.024, 0.021),
        (-0.086, 0.085, 0.023, 0.021),
        (-0.065, 0.0685, 0.0225, 0.0215),
        (-0.042, 0.0495, 0.0215, 0.0215),
        (-0.020, 0.0270, 0.0210, 0.0232),
        (-0.004, 0.0060, 0.0225, 0.0242),
        ( 0.015,-0.0150, 0.0235, 0.0250),
    )
    h = p.y + 0.12
    for (a, za, xa, ra), (b, zb, xb, rb) in zip(profiles, profiles[1:]):
        if a <= h <= b:
            t = (h - a) / (b - a)
            z = 0.66 - (za + (zb - za) * t)
            rx = (xa + (xb - xa) * t) + 0.0038
            rz = (ra + (rb - ra) * t) + 0.0052
            x, d = p.x + 0.18, p.z - z
            r = math.hypot(x / rx, d / rz)
            if 0 < r < 1:
                p = V((-0.18 + x / r, p.y, z + d / r))
            break
    if p.y > -0.1345 and 0.655 < p.z < 0.755 and -0.206 < p.x < -0.154:
        p = V((p.x, -0.1348, p.z))
    if -0.163 < p.y < -0.128 and 0.686 < p.z < 0.722 and -0.189 < p.x < -0.171:
        if p.z > 0.704:
            p = V((p.x, p.y, 0.7225))
        else:
            p = V((-0.1895, p.y, p.z))
    return p


def polymer_fit(p):
    if not -0.269 < p.y < -0.125:
        return p
    cx = -0.180
    if p.y > -0.168 and p.z > 0.680:
        tx = p.x + 0.180
        tz = p.z - 0.719
        if -0.160 < p.y < -0.138 and abs(tx) < 0.0065 and abs(tz) < 0.0075:
            if tz > -0.002:
                return V((p.x, p.y, 0.7268))
            return V((-0.1868, p.y, p.z))
    cz = 0.6625
    hx = 0.0290
    top_blend = max(0.0, min(1.0, (p.y - (-0.168)) / 0.020))
    z_front = 0.6943 + 0.0032 * top_blend
    z_rear = 0.6252
    hz = (cz - z_rear) if p.z < cz else (z_front - cz)
    dx = (p.x - cx) / hx
    dz = (p.z - cz) / hz
    r4 = (dx ** 4 + dz ** 4) ** 0.25
    if 0.0 < r4 < 1.0:
        nz = cz + (p.z - cz) / r4
        ny = p.y - (0.42 * (p.z - nz) if p.y > -0.165 and nz < p.z else 0.0)
        p = V((cx + (p.x - cx) / r4, ny, nz))
    if p.y < -0.204 and 0.595 < p.z < 0.634 and p.x > -0.195:
        p = V((-0.195, p.y, min(p.z, 0.624)))
    return p


def fitted_sleeve(side, transforms):
    origin, wrist, hand = transforms["hand_"+side]
    elbow = transforms["lowerarm_"+side][1]
    backwards = (hand @ (JOINT[side+"-elbow"]-origin)).normalized()
    # Start perpendicular to the wrist, then bend the cloth around the forearm.
    direction = (elbow-wrist).normalized()
    length = max(.44,(elbow-wrist).length+.12)
    end = wrist+direction*length
    lateral = hand @ (JOINT[side+"-finger-2-1"]-JOINT[side+"-finger-5-1"])
    def section(d):
        bend = math.exp(-d/.075)
        center = wrist+d*(direction+(backwards-direction)*bend)
        tangent = direction+(backwards-direction)*bend*(1-d/.075)
        basis = frame(tangent,lateral)
        return center,basis.col[1],basis.col[2]
    def shell(name, profile, material, cloth=False):
        verts,faces=[],[]
        n=40
        for d,rx,ry in profile:
            c,u,v=section(d)
            for j in range(n):
                a=j*math.tau/n
                dr=0
                if cloth:
                    fold=d+.015*math.sin(a+.45)
                    dr=.022*math.cos(5*a+7*d)+.015*math.sin(3*a-21*d)
                    dr+=.073*math.exp(-((fold-.107)/.012)**2)-.046*math.exp(-((fold-.123)/.011)**2)
                    dr+=.052*math.exp(-((fold-.228)/.022)**2)*math.sin(a-.4)
                verts.append(c+(u*(rx*math.cos(a))+v*(ry*math.sin(a)))*(1+dr))
        for k in range(len(profile)-1):
            for j in range(n):
                a=k*n+j; b=k*n+(j+1)%n
                faces.append((a,b,b+n,a+n))
        faces.extend((tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))))
        obj=mesh(name,verts,faces,material)
        if cloth:
            uv=obj.data.uv_layers.new(name="ViewModel")
            for loop in obj.data.loops:
                uv.data[loop.index].uv=(2+(loop.vertex_index%n)/n,1-profile[loop.vertex_index//n][0]/length)
        return obj
    cuff=.044 if side=="l" else .024
    poplin_start=.021 if side=="l" else .008
    shell("Double folded poplin",[(poplin_start,.0345,.0265),(poplin_start+.002,.037,.0285),(poplin_start+.005,.0375,.029),
        (cuff+.012,.0395,.0315)],"ivory")
    shell("Tailored jacket",[(cuff,.0395,.032),(cuff+.002,.0435,.0355),(cuff+.006,.0445,.0365),
        (.069,.045,.037),(.091,.046,.038),(.105,.046,.039),(.116,.047,.040),(.129,.047,.041),(.141,.048,.042),(.154,.048,.042),(.175,.050,.044),
        (.24,.056,.050),(.29,.059,.052),(.34,.064,.055),(length,.074,.064)],"crimson",True)
    # A recessed sleeve vent and three dark horn buttons, on the camera-facing panel.
    def trim(d,radius):
        c,u,v=section(d)
        front=V((0,.55,-1))
        n=(u*front.dot(u)+v*front.dot(v)).normalized()
        return c+n*radius,n
    wire("Sleeve vent",[trim(d,r)[0] for d,r in ((cuff+.005,.043),(cuff+.032,.0445),(cuff+.060,.0455),(cuff+.090,.047))],.0008,"lapel")
    for d in (cuff+.020,cuff+.035,cuff+.050):
        at,n=trim(d,.0455)
        oval("Horn button",at,(.0042,.0034,.0042),"button")
        oval("Button thread",at+n*.0028,(.0013,.0009,.0011),"lapel")
    if side=="l":
        # Sleek 90s Gold Oyster wristwatch seated flush on bare wrist skin cleanly ahead of the white shirt cuff!
        shell("Watch bracelet",[(.0055,.0322,.0248),(.0065,.0334,.0258),(.0135,.0334,.0258),(.0145,.0322,.0248)],"gold")
        for bd in (.0080,.0100,.0120):
            shell("Watch link seam",[(bd-.0004,.0333,.0257),(bd+.0004,.0333,.0257)],"steel")
        c,u,v=section(.010)
        # Project viewer-top normal into wrist cross-section (u, v) and seat case at EXACT ellipse surface radius!
        top=V((0,1,-.35))
        n=(u*top.dot(u)+v*top.dot(v)).normalized()
        across=n.cross(backwards).normalized()
        axis=across.cross(n).normalized()
        if axis.dot(backwards)<0: axis=-axis; across=-across
        nu,nv=n.dot(u),n.dot(v)
        r_surf=1.0/math.sqrt((nu/.0334)**2+(nv/.0258)**2)
        at=c+n*(r_surf-.0010)
        def dial(name,r,h,depth,key):
            verts=[at+n*(h+k*depth)+r*(axis*math.cos(a*math.tau/40)+across*math.sin(a*math.tau/40))
                   for k in (0,1) for a in range(40)]
            faces=[(i,(i+1)%40,(i+1)%40+40,i+40) for i in range(40)]
            return mesh(name,verts,faces+[tuple(reversed(range(40))),tuple(range(40,80))],key)
        # Compact classic 31mm brushed-gold case + stepped bezel + sunken midnight enamel dial
        dial("Watch case back",.0150,-.0006,.0020,"steel")
        dial("Chamfered case",.0156,.0010,.0032,"gold")
        dial("Fluted gold bezel",.0148,.0040,.0015,"gold")
        dial("Dial inner rim",.0129,.0048,.0008,"steel")
        dial("Enamel dial",.0123,.0052,.0005,"dial")
        # 4 sculpted tapered lugs bridging case smoothly into the gold bracelet
        for s_ax in (-1,1):
            for s_ac in (-1,1):
                lug_pos=at+n*.0016+axis*(s_ax*.0098)+across*(s_ac*.0140)
                oval("Watch lug",lug_pos,(.0028,.0022,.0040),"gold")
        # Knurled winding crown on the hand-facing (3 o'clock) edge of the case
        crown_pos=at+n*.0026-axis*.0163
        oval("Watch crown",crown_pos,(.0022,.0020,.0020),"gold")
        face=at+n*.0060
        # Crisp 12 gold baton hour markers (12/3/6/9 slightly bolder)
        for j in range(12):
            ray=axis*math.cos(math.tau*j/12)+across*math.sin(math.tau*j/12)
            r_in=.0088 if j%3==0 else .0098
            w_idx=.00060 if j%3==0 else .00040
            wire("Index",[face+ray*r_in,face+ray*.0114],w_idx,"gold")
        # Classic 10:10 watchmaker hero hands + central gold pinion cap
        h_vec=axis*math.cos(math.radians(150))+across*math.sin(math.radians(150))
        m_vec=axis*math.cos(math.radians(30))+across*math.sin(math.radians(30))
        s_vec=axis*math.cos(math.radians(-60))+across*math.sin(math.radians(-60))
        wire("Hour hand",[face-h_vec*.0014,face+h_vec*.0068],.00062,"ivory")
        wire("Minute hand",[face-m_vec*.0016,face+m_vec*.0100],.00048,"ivory")
        wire("Second hand",[face-s_vec*.0020,face+s_vec*.0104],.00024,"gold")
        oval("Pinion cap",face+n*.0005,(.0011,.0011,.0007),"gold")
    # Vent stitching and buttons must follow the same section as their cloth.
    bpy.context.view_layer.update()
    for obj in bpy.context.scene.objects:
        if not obj.name.startswith(("Horn button","Button thread","Sleeve vent")): continue
        if obj.data.uv_layers.get("ViewModel"): continue
        for layer in list(obj.data.uv_layers): obj.data.uv_layers.remove(layer)
        uv=obj.data.uv_layers.new(name="ViewModel")
        centers=[V(xyz(section(i*.001)[0])) for i in range(18,143)]
        for loop in obj.data.loops:
            pos=obj.matrix_world@obj.data.vertices[loop.vertex_index].co
            d=(18+min(range(len(centers)),key=lambda j:(centers[j]-pos).length_squared))*.001
            uv.data[loop.index].uv=(2,1-d/length)
    return end


def skin_detail(obj, transforms, side):
    # Bake short-range AO and circulation into the deforming surface. Neighbouring
    # knuckles and the finger webs cast soft contact shadows even in bright rooms.
    obj.data.update()
    verts=obj.data.vertices
    tree=BVHTree.FromPolygons([v.co for v in verts],[tuple(f.vertices) for f in obj.data.polygons])
    joints=[V(xyz(transforms[f"{d}_{k:02}_{side}"][1])) for d in DIGITS for k in (1,2,3)]
    colors=obj.data.color_attributes.new(name="Skin tones",type="BYTE_COLOR",domain="POINT")
    for v in verts:
        n=v.normal.normalized()
        basis=frame(n, (1,0,0) if abs(n.x)<.85 else (0,1,0))
        ao=0
        for j in range(10):
            a=j*2.39996
            ray=(n*.48+basis.col[1]*math.cos(a)+basis.col[2]*math.sin(a)).normalized()
            hit=tree.ray_cast(v.co+n*.00025,ray,.022)[3]
            if hit is not None: ao+=(1-hit/.022)/10
        rosy=math.exp(-min((v.co-p).length_squared for p in joints)/.00016)
        shade=1-.64*ao
        colors.data[v.index].color=(shade,shade*(1-.14*rosy),shade*(1-.17*rosy),1)
    # Nail plates follow the distal bone's dorsal surface, including its roll.
    org=JOINT[side+"-hand"]
    away=(JOINT[side+"-finger-3-1"]-org).cross(JOINT[side+"-finger-2-1"]-JOINT[side+"-finger-5-1"]).normalized()
    if side=="l": away.negate()
    for i,d in enumerate(DIGITS,1):
        origin,pos,rot=transforms[f"{d}_03_{side}"]
        delta=rot@(JOINT[f"{side}-finger-{i}-4"]-origin)
        along=delta.normalized()
        dorsal=rot@away
        dorsal=(dorsal-along*dorsal.dot(along)).normalized()
        across=along.cross(dorsal).normalized()
        verts2=[]; faces=[]
        # Slightly domed, trimmed squoval nail with a narrower cuticle.
        for row,width in ((.38,.62),(.44,.92),(.57,1),(.70,1),(.78,.85),(.81,.63)):
            for col in (-1,-.5,0,.5,1):
                mid=pos+delta*row+across*(.0049*width*col*(1.19 if i==1 else .85 if i==5 else 1))
                hit=tree.ray_cast(V(xyz(mid)),V(xyz(dorsal)),.014)[0]
                if hit is None: break
                verts2.append(V((hit.x,hit.z,-hit.y))+dorsal*.00032)
        if len(verts2)==30:
            faces=[(j,j+1,j+6,j+5) for j in range(25) if j%5!=4]
            mesh("Nail plate",verts2,faces,"nail")


def human(kind):
    fps = kind.startswith("fps")
    transforms = lower_pose(kind) if kind in ("coder_seated","boss") else {}
    wardrobe = "coder" if kind=="coder_seated" else ("partner" if kind=="boss" else kind)
    rings = {}
    for side in ("l","r"):
        arm, rings[side] = pose(kind,side)
        transforms.update(arm)
    pieces = {}
    tailored=kind.startswith("fps_")
    for side in (("l","r") if fps else ("body",)):
        objects_before=set(bpy.context.scene.objects)
        faces = BODY
        if fps:
            sign = 1 if side=="l" else -1
            elbow, wrist = JOINT[side+"-elbow"], JOINT[side+"-hand"]
            axis = (wrist-elbow).normalized()
            faces = [f for f in BODY if all(sign*REST[i].x>.25 and REST[i].y>.90 and
                     (REST[i]-elbow).dot(axis)>( (wrist-elbow).length-.060 if tailored else .001) for i in f)]
        if kind == "fps_shotgun":
            # Trim in rest space: closed fingers can lie behind the posed wrist.
            faces=[f for f in faces if all((REST[i]-wrist).dot(axis)>-.030 for i in f)]
        ids = sorted({i for face in faces for i in face})
        lookup = {old:i for i,old in enumerate(ids)}
        pts = []
        for i in ids:
            p = REST[i].copy()
            b = max(WEIGHTS[i],key=lambda a:a[1])[0] if WEIGHTS[i] else ""
            if not tailored and b.startswith(("upperarm","lowerarm")):
                # Broad tailored sleeve, tapering sharply at the shirt cuff.
                s = b[-1]
                a,c = (JOINT[s+"-elbow"],JOINT[s+"-hand"]) if b.startswith("lower") else (JOINT[s+"-shoulder"],JOINT[s+"-elbow"])
                axis = (c-a).normalized()
                centre = a+axis*(p-a).dot(axis)
                fullness=.25 if kind=="seer" else .48
                if kind in ("fps_solder","fps_net") and s=="r":
                    fullness*=max(0,min(1,(c-p).dot(axis)/.065))
                p+=(p-centre)*fullness
            if REST[i].y<.91 and abs(REST[i].x)<.27:
                p.x*=1.06
                p.z=(p.z-.03)*1.12+.03
            out = V()
            total = 0
            for bone, w in WEIGHTS[i]:
                if tailored and bone.startswith(("upperarm","lowerarm","clavicle")):
                    bone="hand_"+side
                if fps and bone.startswith(("upperarm","clavicle")):
                    bone="lowerarm_"+side
                if bone in transforms:
                    org,dest,rot = transforms[bone]
                    local=p-org
                    if kind in ("fps_solder","fps_net") and side=="r" and bone.split("_")[0] in DIGITS:
                        digit, segment, _ = bone.split("_")
                        tip = JOINT[f"r-finger-{DIGITS.index(digit)+1}-{int(segment)+1}"]
                        axis = (tip-org).normalized()
                        local += (local-axis*local.dot(axis))*.14
                    out+=(dest+rot@local)*w
                else: out+=p*w
                total+=w
            pts.append(out/total if total else p)
        obj=mesh("MPFB "+side,pts,[tuple(lookup[i] for i in f) for f in faces],"skin")
        if tailored:
            obj.data.materials[0]=mat("fps_skin")
            uv=obj.data.uv_layers.new(name="ViewModel")
            for poly,face in zip(obj.data.polygons,faces):
                for loop,coord in zip(poly.loop_indices,BODY_UV[face]):
                    uv.data[loop].uv=hand_uv(coord)
        slots={"skin":0}
        for poly,face in zip(obj.data.polygons,faces):
            p=sum((REST[i] for i in face),V())/len(face)
            arm=abs(p.x)>.205 and p.y>.90
            sidekey="l" if p.x>0 else "r"
            wrist=JOINT[sidekey+"-hand"]
            fore=(wrist-JOINT[sidekey+"-elbow"]).normalized()
            along=(p-wrist).dot(fore)
            coat={"seer":"silk","partner":"crimson","coder":"blue","fps":"crimson"}["fps" if fps else wardrobe]
            if arm:
                key= "skin" if along>-.004 else ("ivory" if along>-.031 and (kind=="partner" or fps) else coat)
            elif p.y<.115: key="sole" if p.y<.033 else ("navy" if wardrobe=="coder" else "coal")
            elif p.y<.927: key="plum" if kind=="seer" else ("denim" if wardrobe=="coder" else "coal")
            elif p.y<1.388: key=coat
            elif p.y>1.574+.030*min(1,max(-1,(p.z-.06)/.09)): key="hair"
            else: key="skin"
            if tailored: key="skin"
            if kind=="boss": key="titanium" if key!="skin" else "jointmetal"
            if key not in slots:
                slots[key]=len(obj.data.materials)
                obj.data.materials.append(mat(key))
            poly.material_index=slots[key]
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        if fps:
            sub=obj.modifiers.new("Smooth anatomical contours","SUBSURF")
            sub.levels=1
            bpy.ops.object.modifier_apply(modifier=sub.name)
            if tailored:
                # Keep skin just inside the rigid cuff, with no bare forearm protruding.
                org,w,rotation=transforms["hand_"+side]
                axis=rotation@(org-JOINT[side+"-elbow"]).normalized()
                bm=bmesh.new(); bm.from_mesh(obj.data)
                # Trim only proximal skin; the curl of a digit may cross this plane.
                plane=V(xyz(w-axis*(.034 if side=="l" else .021)))
                normal=V(xyz(axis))
                region=[f for f in bm.faces if all((v.co-V(xyz(w))).length<.081 for v in f.verts)]
                edges={e for f in region for e in f.edges}
                geom=region+list(edges)+list({v for e in edges for v in e.verts})
                if kind != "fps_shotgun":
                    bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=normal,clear_inner=True)
                bm.to_mesh(obj.data); bm.free()
                for poly in obj.data.polygons: poly.use_smooth=True
                if kind == "fps_uzi" and side=="r":
                    fit=walnut_fit if kind=="fps_shotgun" else polymer_fit
                    for vertex in obj.data.vertices:
                        x,y,z=vertex.co
                        vertex.co=xyz(fit(V((x,z,-y))))
                if kind=="fps_shotgun":fit_shotgun_contact_pads(obj)
                skin_detail(obj,transforms,side)
                sleeve_end=fitted_sleeve(side,transforms)
                extras=set(bpy.context.scene.objects)-objects_before-{obj}
                # Primitive UVs are reserved for authored sleeve weights in the FPS shader.
                for part in extras:
                    if not part.data.uv_layers.get("ViewModel"):
                        for layer in list(part.data.uv_layers): part.data.uv_layers.remove(layer)
                    attr=part.data.color_attributes.new(name="Skin tones",type="BYTE_COLOR",domain="POINT")
                    for datum in attr.data: datum.color=(1,1,1,1)
                pieces[side]=join([obj]+sorted(extras,key=lambda o:o.name),"MPFB "+side)
                pieces[side].data["sleeveEnd"]=list(sleeve_end)
                continue
            fore=transforms["lowerarm_"+side]
            start=fore[1]
            end=transforms["hand_"+side][1]
            aim=(end-start).normalized()
            bm=bmesh.new()
            bm.from_mesh(obj.data)
            normal=V(xyz(aim))
            for dist,trim in ((.042,True),((end-start).length-.034,False),((end-start).length-.006,False)):
                at=V(xyz(start+aim*dist))
                cut=bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                    plane_co=at,plane_no=normal,clear_inner=trim,dist=.00001)
                if trim:
                    edges=[e for e in cut["geom_cut"] if isinstance(e,bmesh.types.BMEdge) and e.is_boundary]
                    if edges: bmesh.ops.holes_fill(bm,edges=edges)
            for face in bm.faces:
                # A curled finger can sit behind the wrist plane. It is still skin.
                if face.material_index==slots["skin"] and (kind,side)!=("fps_solder","r"): continue
                distance=(face.calc_center_median()-V(xyz(end))).dot(normal)
                key="skin" if distance>=-.006 else ("ivory" if distance>=-.034 else "crimson")
                face.material_index=slots[key]
            bm.to_mesh(obj.data)
            bm.free()
        else:
            dec=obj.modifiers.new("Anatomical planes","DECIMATE")
            dec.ratio=.18
            bpy.ops.object.modifier_apply(modifier=dec.name)
            tri=obj.modifiers.new("Facets","TRIANGULATE")
            bpy.ops.object.modifier_apply(modifier=tri.name)
        for poly in obj.data.polygons: poly.use_smooth=fps
        pieces[side]=obj
    if fps:
        # Anchor to the final proximal ring-finger transform, then fit the band
        # to the skinned surface (joint centres alone omit the skin envelope).
        origin,start,rotation=transforms["ring_01_r"]
        delta=rotation@(JOINT["r-finger-4-2"]-JOINT["r-finger-4-1"])
        pos,axis=start+delta*(.78 if kind in ("fps_solder","fps_net") else .5),delta.normalized()
        rings["r"]=(pos,axis)
        basis=frame(axis,(0,1,0))
        skin=pieces["r"]
        tree=BVHTree.FromPolygons([v.co for v in skin.data.vertices],
            [tuple(f.vertices) for f in skin.data.polygons])
        def surface(direction):
            hit,_,_,distance=tree.ray_cast(V(xyz(pos)),V(xyz(direction)),.025)
            assert hit is not None and distance<.018,(kind,"ring outside finger",distance)
            return pos+direction*(distance+.0003)
        wire("Gold ring band",[surface(basis.col[1]*math.cos(i*math.tau/32)+
             basis.col[2]*math.sin(i*math.tau/32)) for i in range(32)],.0012,"gold",True)
        outward=rotation@V((-1,0,0))
        if kind in ("fps_solder","fps_net"):
            outward=pos-V((-.18,-.15,pos.z))
            outward.z=-outward.length
        outward=(outward-axis*outward.dot(axis)).normalized()
        if kind in ("fps_shotgun","fps_uzi","fps_bare"):
            facing=V((-.88,.10,.46)) if kind != "fps_bare" else V((-.78,.35,-.52))
            outward=(facing-axis*facing.dot(axis)).normalized()
        top=surface(outward)
        oval("Signet setting",top,(.005,.004,.006),"gold")
        oval("Onyx stone",top+outward*.0017,(.0034,.0029,.0043),"onyx")
        if tailored:
            for part in bpy.context.scene.objects:
                if part in pieces.values(): continue
                for layer in list(part.data.uv_layers): part.data.uv_layers.remove(layer)
                attr=part.data.color_attributes.new(name="Skin tones",type="BYTE_COLOR",domain="POINT")
                for datum in attr.data: datum.color=(1,1,1,1)
    return pieces


def footwear(kind):
    for side in (-1,1):
        # Outward stance follows the MPFB ankle and toe axes.
        def shell(name, rings, key):
            pts=[]
            for h,rx,rz,cx,cz in rings:
                for j in range(20):
                    a=j*math.tau/20
                    x,z=rx*math.sin(a),rz*math.cos(a)
                    pts.append((side*(cx+x+.14*z),h,cz+z))
            faces=[(k*20+j,k*20+(j+1)%20,(k+1)*20+(j+1)%20,(k+1)*20+j)
                   for k in range(len(rings)-1) for j in range(20)]
            faces.extend([tuple(range(19,-1,-1)),tuple(range(len(pts)-20,len(pts)))])
            if side<0: faces=[tuple(reversed(f)) for f in faces]
            return mesh(name,pts,faces,key)
        base=(.238,.074)
        shell("Outsole",[(.0,.063,.146,*base),(.023,.066,.147,*base),
              (.032,.064,.145,*base)],"sole" if kind=="coder" else "coal")
        shell("Upper",[(.025,.065,.146,*base),(.052,.064,.140,*base),
              (.080,.055,.101,.232,.045),(.119,.047,.063,.225,.001)],
              "navy" if kind=="coder" else "onyx")
        if kind=="coder":
            for j in range(3):
                z=.067+j*.017
                wire("Lace",[(side*.207,.095-j*.006,z),(side*.256,.095-j*.006,z+.012)],.003,"sole")
        if kind!="seer":
            shell("Trouser leg",[(.107,.055,.060,.223,.002),(.132,.058,.063,.223,.006),
                  (.345,.065,.068,.197,.004),(.468,.068,.073,.167,.028),
                  (.57,.079,.090,.148,.036),(.733,.089,.103,.119,.025),
                  (.850,.097,.113,.096,.015)],"denim" if kind=="coder" else "coal")


def clothing(kind):
    coat = {"coder":"blue","partner":"crimson","seer":"silk"}[kind]
    widths = [( .875,.176,.137,.03),(.904,.178,.139,.03),(1.03,.16,.128,.04),
              (1.19,.185,.127,.051),(1.31,.207,.114,.025),(1.369,.188,.086,.018),
              (1.401,.075,.072,.042)]
    loft("Cut of jacket",widths,coat)
    if kind=="partner":
        mesh("Black shirt",[(-.072,1.393,.10),(.072,1.393,.10),(.062,1.327,.143),
              (0,1.095,.178),(-.062,1.327,.143)],[(0,1,2),(0,2,4),(2,3,4)],"coal")
        for s in (-1,1):
            pp=[(s*.065,1.395,.108),(s*.128,1.345,.112),(s*.097,1.316,.140),
                (s*.119,1.303,.138),(s*.008,1.093,.180)]
            mesh("Notched lapel",pp,[(0,1,2),(0,2,4),(2,3,4)],"lapel")
        for h in (.99,1.057):
            oval("Horn button",(.019,h,.175),(.007,.007,.005),"onyx")
    elif kind=="coder":
        oval("Folded hood",(0,1.332,-.070),(.156,.095,.081),"navy")
        loft("Ribbed hem",[(.877,.18,.14,.03),(.911,.18,.14,.03)],"navy")
        for s in (-1,1):
            wire("Drawstring",[(s*.056,1.38,.107),(s*.043,1.315,.145),(s*.048,1.247,.17)],.003,"ivory")
        mesh("Kangaroo pocket",[(-.112,.943,.149),(.112,.943,.149),(.080,1.032,.161),(-.08,1.032,.161)],[(0,1,2,3)],"navy")
    else:
        loft("Gored skirt",[(.11,.262,.21,.01),(.13,.261,.21,.01),
            (.56,.214,.177,.02),(.84,.182,.148,.03),(1.027,.153,.125,.041)],"plum")
        loft("Woven sash",[(.967,.166,.135,.04),(1.014,.164,.131,.041)],"gold")
    if kind!="coder":
        wire("Neck chain",[(-.065,1.405,.103),(-.048,1.365,.141),(0,1.329,.155),
             (.048,1.365,.141),(.065,1.405,.103)],.004,"gold")
    # Eyes fill the real eyelid openings. Hair cap on the skull, real ears left exposed.
    for side in ("l","r"):
        p=JOINT[side+"-eye"]
        oval("Eye",p+V((0,.001,.003)),(.012,.010,.014),"ivory")
        oval("Iris",p+V((0,.001,.015)),(.006,.006,.003),"iris")
    oval("Crown hair",(0,1.594,.054),(.080,.081,.104),"hair")
    if kind=="seer":
        oval("Chignon",(0,1.619,-.042),(.067,.065,.059),"hairlight")
        wire("Mystic circlet",[(.079*math.sin(t*.19635),1.582-.019*max(0,math.cos(t*.19635))**6,
             .058+.097*math.cos(t*.19635)) for t in range(32)],.004,"gold",True)
        oval("Forehead jewel",(0,1.56,.155),(.007,.012,.005),"teal")
        for side in (-1,1):
            wire("Eyebrow",[(side*.012,1.563,.149),(side*.033,1.568,.147),(side*.052,1.562,.137)],.0025,"hair")
            oval("Earring",(side*.080,1.508,.052),(.006,.011,.005),"gold")
        wire("Lip colour",[(-.019,1.478,.150),(-.007,1.479,.157),(0,1.478,.159),
            (.007,1.479,.157),(.019,1.478,.150)],.0022,"lip")
    else:
        for s in (-1,1):
            oval("Curved lens",(s*.034,1.549,.145),(.038,.023,.012),"teal" if kind=="coder" else "glass")
            wire("Temple",[(s*.065,1.552,.143),(s*.079,1.55,.117),(s*.081,1.535,.060)],.004,"coal")
        wire("Bridge",[(-.014,1.55,.151),(0,1.551,.158),(.014,1.55,.151)],.005,"coal")
        if kind=="coder":
            lens=[(-.079,1.563,.123),(-.044,1.572,.155),(0,1.571,.159),
                  (.044,1.572,.155),(.079,1.563,.123),(.069,1.542,.133),
                  (.035,1.533,.157),(0,1.541,.162),(-.035,1.533,.157),(-.069,1.542,.133)]
            visor=mesh("Wraparound AR visor",lens,[(0,9,8,1),(1,8,7,2),(2,7,6,3),(3,6,5,4)],"teal")
            for poly in visor.data.polygons:
                if poly.normal.y>0: poly.flip()
            wire("Visor rim",lens[:5],.003,"coal")
            for s in (-1,1):
                oval("Over-ear cup",(s*.086,1.539,.056),(.024,.040,.036),"coal")
                oval("Cup inset",(s*.104,1.539,.056),(.010,.029,.027),"navy")
            wire("Padded headphone band",[(.092*math.cos(i*math.pi/16),1.548+.132*math.sin(i*math.pi/16),.054)
                 for i in range(17)],.011,"coal")


def laptop():
    bottom=1.052
    deck_top=bottom+.016
    width=.389
    hinge=.457
    box("Laptop deck",(0,bottom+.008,.347),(width,.016,.224),"laptop",.006)
    box("Keyboard",(0,deck_top+.0005,.371),(.309,.002,.093),"coal",.002)
    box("Trackpad",(0,deck_top+.0005,.281),(.121,.001,.055),"glass",.002)
    for row in range(4):
        for col in range(12):
            box("Key",((col-5.5)*.024,deck_top+.002,.341+row*.020),(.020,.002,.014),"glass")
    lean=math.radians(14)
    def lid_point(x,h,depth=0):
        return (x,deck_top+h*math.cos(lean)-depth*math.sin(lean),
                hinge+h*math.sin(lean)+depth*math.cos(lean))
    lid=box("Open lid",lid_point(0,.112),(width,.224,.009),"laptop",.005)
    lid.rotation_euler.x=lean
    screen=box("Terminal",lid_point(0,.113,-.0045),(.363,.198,.002),"display",.002)
    screen.rotation_euler.x=lean
    for i in range(5):
        line=box("Terminal line",lid_point(-.074,.065+i*.018,-.006),(.08+.014*(i%3),.003,.001),"cyan")
        line.rotation_euler.x=lean
    emblem=oval("Lid emblem",lid_point(0,.112,.005),(.020,.017,.002),"ivory")
    emblem.rotation_euler.x=lean


def tarot():
    # Draped scallops and a narrow sewn border on a small reading table.
    rings=[(.18,.84,.37,.40),(.78,.82,.35,.40),(.936,.79,.335,.40)]
    loft("Velvet drape",rings,"velvet",32)
    loft("Gold piping",[(.918,.796,.34,.40),(.935,.797,.34,.40)],"gold",32)
    loft("Cloth top",[(.934,.803,.343,.40),(.953,.801,.343,.40)],"plum",32)
    oval("Brass plinth",(0,.983,.357),(.090,.032,.090),"gold")
    oval("Faceted crystal",(0,1.092,.357),(.110,.112,.110),"orb")
    for i in range(4):
        x=(i-1.5)*.121
        o=box("Tarot card",(x,.956,.60-.04*abs(i-1.5)),(.088,.004,.134),"card",.002)
        o.rotation_euler.z=(i-1.5)*.10
        oval("Card seal",(x,.960,.60-.04*abs(i-1.5)),(.021,.002,.031),"ink")
    for x,h,z in [(-.55,.17,.39),(-.64,.12,.46),(.56,.20,.40),(.67,.11,.47)]:
        oval("Candle holder",(x,.964,z),(.041,.013,.041),"gold")
        bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=.023,depth=h,location=xyz((x,.971+h/2,z)))
        finish(bpy.context.object,"Beeswax","wax")
        oval("Flame",(x,.981+h,z),(.010,.023,.010),"flame")


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects: obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.join()
    obj=bpy.context.object
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    obj.name=obj.data.name=name
    obj.select_set(False)
    return obj


def boss_armor():
    """Fitted curved exoskeleton over the full deformed MPFB human surface."""
    loft("Thoracic titanium cuirass",[(.94,.18,.15,.03),(1.07,.20,.165,.04),
        (1.24,.265,.18,.03),(1.36,.24,.14,.025),(1.40,.10,.09,.025)],"titanium")
    for side,sign in (("l",1),("r",-1)):
        transforms,_=pose("boss",side)
        legs=lower_pose("boss")
        for bone,joint,end,radius in (("upperarm","shoulder","elbow",.105),
                ("lowerarm","elbow","hand",.115),("thigh","upper-leg","knee",.115),
                ("calf","knee","ankle",.09)):
            org,dest,rot=(transforms if bone in ("upperarm","lowerarm") else legs)[bone+"_"+side]
            target=dest+rot@(JOINT[side+"-"+end]-org)
            obj=oval("Articulated "+bone+" plate",(dest+target)/2,(radius,(target-dest).length*.43,radius),"titanium")
            obj.rotation_mode="QUATERNION"
            obj.rotation_quaternion=V((0,0,1)).rotation_difference(V(xyz(target-dest)))
            oval("Exoskeleton joint",dest,(radius*.87,)*3,"jointmetal")
        wrist=transforms["hand_"+side][1]
        oval("Manipulator gauntlet",wrist+V((0,0,.04)),(.095,.074,.12),"jointmetal")
        for n in range(4):
            wire("Manipulator finger",[wrist+V((sign*(n-1.5)*.034,0,.10)),
                wrist+V((sign*(n-1.5)*.034,-.025,.18)),
                wrist+V((sign*(n-1.5)*.034,-.075,.20))],.015,"titanium")
        # Turbine axis faces forward. Concentric rings and individual fan blades.
        c=V((sign*.30,1.40,-.015))
        oval("Shoulder turbine housing",c,(.16,.15,.19),"titanium")
        for z,r in ((.16,.12),(.18,.097)):
            wire("Turbine intake rim",[c+V((r*math.cos(i*math.tau/32),r*math.sin(i*math.tau/32),z)) for i in range(32)],.012,"jointmetal",True)
        for i in range(8):
            angle=i*math.tau/8
            wire("Server cooling fin",[c+V((.04*math.cos(angle),.04*math.sin(angle),.18)),
                c+V((.10*math.cos(angle+.3),.10*math.sin(angle+.3),.18))],.007,"neon")
        for h in (1.06,1.12,1.18):
            wire("Rib cooling channel",[(sign*.08,h,.209),(sign*.18,h+.025,.18)],.009,"neon")
        a=legs["foot_"+side][1]
        oval("Armored boot",a+V((0,-.025,.07)),(.085,.075,.17),"titanium")
    oval("Cranial armor",(0,1.565,.047),(.104,.126,.12),"titanium")
    wire("Crimson cyber visor",[(-.092,1.56,.13),(-.055,1.555,.164),
        (0,1.549,.177),(.055,1.555,.164),(.092,1.56,.13)],.020,"neon")
    oval("Reactor armored socket",(0,1.24,.202),(.092,.105,.035),"jointmetal")
    wire("Reactor luminous ring",[(.065*math.cos(i*math.tau/32),1.24+.065*math.sin(i*math.tau/32),.239)
        for i in range(32)],.009,"neon",True)
    oval("Reactor core",(0,1.24,.24),(.035,.047,.012),"neon")


def export(kind, filename):
    if kind == "boss":
        import runpy
        runpy.run_path(str(Path(__file__).resolve().parent / "assets/external_cc0/office/build_escaped_ai_boss.py"), run_name="__main__")
        return
    if kind in ("coder", "coder_seated"):
        import sys
        office_dir = str(Path(__file__).resolve().parent / "assets/external_cc0/office")
        if office_dir not in sys.path:
            sys.path.insert(0, office_dir)
        import build_vibe_coders
        build_vibe_coders.export_vibe_coder(sys.modules[__name__], kind, filename)
        return
    if kind == "seer":
        import sys
        office_dir = str(Path(__file__).resolve().parent / "assets/external_cc0/office")
        if office_dir not in sys.path:
            sys.path.insert(0, office_dir)
        import build_hr_veronika
        if "--veronika-lipsync-only" in sys.argv:
            build_hr_veronika.export_veronika_lipsync_heads(sys.modules[__name__])
        else:
            build_hr_veronika.export_all_veronika_models(sys.modules[__name__])
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    pieces=human(kind)
    if kind.startswith("fps"):
        join([pieces["r"]]+[o for o in bpy.context.scene.objects if o not in pieces.values()],"Right")
        pieces["l"].name=pieces["l"].data.name="Left"
    elif kind=="boss":
        boss_armor()
        body=join(list(bpy.context.scene.objects),filename)
        body.scale=(1.35,)*3
        bpy.context.view_layer.objects.active=body; body.select_set(True)
        bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
        body["source"]="MPFB 3dobjs/base.obj"
        body["anatomical_scale"]=1.35
    elif kind=="coder_seated":
        before=set(bpy.context.scene.objects)
        clothing("coder")
        for obj in set(bpy.context.scene.objects)-before:
            obj.location+=V(xyz(seated_shift()))
        before=set(bpy.context.scene.objects)
        footwear("coder")
        legs=lower_pose(kind)
        for obj in set(bpy.context.scene.objects)-before:
            if obj.name.startswith("Trouser leg"):
                bpy.data.objects.remove(obj,do_unlink=True)
                continue
            # Shoe meshes have world-space vertices; select the matching ankle.
            centre=sum((obj.matrix_world@v.co for v in obj.data.vertices),V())/len(obj.data.vertices)
            side="l" if centre.x>0 else "r"
            org,dest,_=legs["foot_"+side]
            obj.location+=V(xyz(dest-org))
        body=join(list(bpy.context.scene.objects),filename)
        body["pose"]="Hip and knee 90 degrees; hands on workstation keyboard; no laptop"
    else:
        clothing(kind)
        footwear(kind)
        if kind=="coder": laptop()
        if kind=="seer": tarot()
        if kind=="partner":
            # The existing game prop points along -Z in glTF.
            bpy.ops.import_scene.gltf(filepath=str(OUT/"weapon_uzi_90s.glb"))
            props=list(bpy.context.selected_objects)
            gun=join([o for o in props if o.type=="MESH"],"Micro SMG")
            # Runtime hideProp in VisualEngine3D expects exactly 3 weapon material primitives on char_partner_90s:
            # GunMetal, Gold90s, and PolymerGrip.
            # NOTE: gun.data.materials.clear() resets poly.material_index to 0 in Blender!
            # So we compute the new indices first, clear & append the 3 materials, and THEN set poly.material_index!
            old_to_new = {}
            three_mats = {}
            for idx, m_slot in enumerate(gun.data.materials):
                bname = m_slot.name.split(".")[0]
                if bname in ("MachinedSteel", "BrassBolt", "SelectorWhite"):
                    tname = "Gold90s"
                elif bname in ("PolymerGrip", "SelectorRed"):
                    tname = "PolymerGrip"
                else:
                    tname = "GunMetal"
                if tname not in three_mats:
                    m_slot.name = tname
                    three_mats[tname] = (len(three_mats), m_slot)
                old_to_new[idx] = three_mats[tname][0]
            new_poly_indices = [old_to_new.get(poly.material_index, 0) for poly in gun.data.polygons]
            gun.data.materials.clear()
            for _, m_obj in sorted(three_mats.values(), key=lambda x: x[0]):
                gun.data.materials.append(m_obj)
            for poly, new_idx in zip(gun.data.polygons, new_poly_indices):
                poly.material_index = new_idx
            gun.location=xyz((-.095,1.308,.325))
            gun.rotation_euler.z=math.pi
            gun.scale=(.57,)*3
        join(list(bpy.context.scene.objects),filename)
    if kind.startswith("fps_"):
        for obj in bpy.context.scene.objects:
            side="l" if obj.name=="Left" else "r"
            arm=contact_pose(kind,side)[0]
            wrist=arm["hand_"+side][1]
            elbow=arm["lowerarm_"+side][1]
            sleeve_end=V(obj.data["sleeveEnd"])
            if kind in ("fps_solder","fps_net") and side=="r":
                for vertex in obj.data.vertices:
                    x,y,z=vertex.co
                    vertex.co=xyz(solder_palm_fit(V((x,z,-y))))
                wrist=solder_palm_fit(wrist)
                sleeve_end=solder_palm_fit(sleeve_end)
            obj.data["wrist"]=list(wrist)
            obj.data["sleeveEnd"]=list(sleeve_end)
    for obj in bpy.context.scene.objects:
        assert obj.type=="MESH" and len(obj.data.polygons)>0
        bm=bmesh.new();bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0000001)
        bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.0000001)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(obj.data);bm.free();obj.data.update()
        if kind.startswith("fps"):
            for poly in obj.data.polygons: poly.use_smooth=True
        assert all(math.isfinite(c) for v in obj.data.vertices for c in v.co)
    bpy.ops.export_scene.gltf(filepath=str(OUT/(filename+".glb")),export_format="GLB",
        export_vertex_color="ACTIVE" if kind.startswith("fps_") else "MATERIAL",
        export_normals=True,export_texcoords=kind.startswith("fps_"),export_animations=False,export_cameras=False,export_lights=False,export_extras=True)
    print("STAGE4",filename,len(BODY),"source body faces")


def game_prop():
    import runpy
    runpy.run_path(str(Path(__file__).resolve().parent / "assets/external_cc0/office/build_smooth_uzi.py"), run_name="__main__")
    return
    # High-contrast 90s IMI Micro-Uzi (weapon_uzi_90s.glb).
    # Note: in first-person view (+X in this local space faces the camera, -Z is muzzle forward).
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    metal   = "GunMetal"
    trim    = "MachinedSteel"
    polymer = "PolymerGrip"
    brass   = "BrassBolt"
    red_m   = "SelectorRed"
    white_m = "SelectorWhite"
    PALETTE.update(
        GunMetal="38414c",
        MachinedSteel="54606b",
        PolymerGrip="292d32",
        BrassBolt="f2be3f",
        SelectorRed="f5222d",
        SelectorWhite="f4f7fb",
    )
    def detail(label, p, size, key, bevel=.003):
        obj = box(label, p, size, key)
        bpy.context.view_layer.objects.active = obj
        mod = obj.modifiers.new("Stamped rounded edges", "BEVEL")
        mod.width, mod.segments = bevel, 2
        bpy.ops.object.modifier_apply(modifier=mod.name)
        return obj
    def cut(obj, p, size):
        cutter = box("Vent cutter", p, size, metal, .002)
        bpy.context.view_layer.objects.active = obj
        mod = obj.modifiers.new("Through ventilation window", "BOOLEAN")
        mod.operation, mod.object = 'DIFFERENCE', cutter
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(cutter, do_unlink=True)
    def tube(label, z, length, radius, key, y=.018):
        bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=radius, depth=length,
            location=xyz((0,y,z)), rotation=(math.pi/2,0,0))
        obj = finish(bpy.context.object,label,key)
        for face in obj.data.polygons: face.use_smooth = len(face.vertices)==4
        return obj

    # 1) Blued Stamped Steel Upper Receiver with Sloping Rear Weld & End Cap
    receiver=detail("Slim stamped receiver",(0,.007,.014),(.038,.046,.296),metal,.005)
    for v in receiver.data.vertices:
        if v.co.y < -.10: v.co.y += max(0,v.co.z)*.45

    # 2) Bright Milled Steel Top Cover (светлая фрезерованная сталь затворной крышки)
    arc=[(.0195*math.cos(i*math.pi/24),.029+.0185*math.sin(i*math.pi/24)) for i in range(25)]
    pts=[(x,y,z) for z in (-.124,.140) for x,y in arc]
    faces=[(i,i+1,26+i,25+i) for i in range(24)]
    faces += [tuple(reversed(range(25))),tuple(range(25,50)),(0,25,49,24)]
    cover=mesh("MilledSteelBoltCover",pts,faces,trim)
    for face in cover.data.polygons[:24]: face.use_smooth=True
    # Top cover longitudinal stiffening ribs & latch release button
    for sx in (-.009, .009):
        detail("TopCoverRib",(sx,.046,.008),(.003,.003,.230),metal,.001)
    tube("RecoilSpringEndButton",.158,.010,.0085,trim,y=.016)
    detail("RearReceiverEndPlate",(0,.008,.156),(.036,.038,.006),trim,.002)

    # Classic Uzi Top Cocking Knob with Sighting Slot
    detail("TopCockingSliderBase",(0,.048,-.035),(.018,.006,.034),metal,.002)
    cock_knob = detail("TopCockingKnob",(0,.056,-.035),(.026,.012,.024),trim,.003)
    cut(cock_knob, (0,.059,-.035), (.008,.010,.030))

    # 3) Deep Stamped Reinforcing Ribs on Both Receiver Sides (глубокие штампованные ребра жесткости)
    for side in (-1, 1):
        sx = side * .0195
        # Lower full-length stamped corrugation rib + bright milled edge catch
        detail(f"StampedRibLong_{side}", (sx, -.006, .012), (.0045, .0065, .248), metal, .002)
        detail(f"StampedRibHighlight_{side}", (side*.0212, -.004, .012), (.0018, .0022, .242), trim, .0006)
        # Rear upper parallel stamped ribs behind the ejection port
        for ry in (.006, .018):
            detail(f"StampedRibRear_{side}_{ry}", (sx, ry, .092), (.0045, .0055, .086), metal, .0018)
            detail(f"StampedRibRearEdge_{side}_{ry}", (side*.0212, ry+.001, .092), (.0016, .0018, .082), trim, .0005)
        # Front stamped rib ahead of ejection window
        detail(f"StampedRibFront_{side}", (sx, .012, -.076), (.0045, .0060, .074), metal, .0018)
        detail(f"StampedRibFrontEdge_{side}", (side*.0212, .013, -.076), (.0016, .0020, .070), trim, .0005)

    # 4) Open Ejection Window with Gleaming Polished Brass Bolt (латунный затвор в окне выброса)
    cut(receiver, (.019, .014, .010), (.012, .022, .068))
    detail("EjectionPortRim", (.0185, .014, .010), (.003, .024, .072), trim, .001)
    detail("PolishedBrassBolt", (.0145, .014, .010), (.007, .020, .066), brass, .002)
    detail("BrassExtractorSlot", (.0178, .016, .022), (.003, .005, .028), metal, .001)
    detail("BoltRecoilRod", (.0165, .021, -.005), (.003, .004, .058), trim, .001)

    # 5) Lower Receiver Frame, Fire Selector Housing & Red/White S / R / A Markings
    detail("LowerReceiverFrame",(0,-.025,.010),(.036,.025,.194),metal,.006)
    for side in (-1, 1):
        sx = side * .019
        detail(f"SelectorHousing_{side}", (sx, -.024, .048), (.005, .018, .054), trim, .002)
        detail(f"SelectorSliderSwitch_{side}", (side*.0215, -.026, .046), (.004, .010, .014), polymer, .0015)
        # S (White Safe), R (Red Semi), A (Red Auto) markings + engraved letter bars
        detail(f"Mark_S_Dot_{side}", (side*.0215, -.018, .065), (.0025, .0045, .0045), white_m, .001)
        detail(f"Mark_R_Dot_{side}", (side*.0215, -.018, .048), (.0025, .0048, .0048), red_m,   .001)
        detail(f"Mark_A_Dot_{side}", (side*.0215, -.018, .031), (.0025, .0052, .0052), red_m,   .001)
        # Crisp 3D letter strokes below/beside the dots
        detail(f"Letter_S_{side}", (side*.0215, -.026, .065), (.0022, .0065, .0035), white_m, .0006)
        detail(f"Letter_R_{side}", (side*.0215, -.026, .048), (.0022, .0070, .0038), red_m,   .0006)
        detail(f"Letter_A_{side}", (side*.0215, -.026, .031), (.0022, .0075, .0042), red_m,   .0006)
        # Assembly pins
        for pz in (-.058, .088):
            bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=.0038, depth=.044,
                location=xyz((0, -.025, pz)), rotation=(0, math.pi/2, 0))
            finish(bpy.context.object, f"ReceiverPin_{pz}", trim)

    # 6) Ergonomic Polymer Pistol Grip, Steel Magazine Housing & Extended Magazine
    detail("GripFrameStamping",(0,-.118,.018),(.044,.185,.058),metal,.008)
    detail("PolymerGripPanels",(0,-.124,.018),(.057,.208,.070),polymer,.015)
    detail("GripSafetyBar",(0,-.088,.054),(.028,.082,.010),trim,.003)
    detail("ExtendedSteelMag",(0,-.236,.019),(.036,.065,.048),metal,.004)
    detail("MagazineFloorPlate",(0,-.264,.019),(.044,.012,.056),trim,.003)
    for side in (-1,1):
        for i in range(8):
            detail("GripGroove",(side*.0285,-.062-i*.017,.020),(.003,.0035,.046),metal,.001)
        for sy in (-.072, -.168):
            bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=.0042, depth=.062,
                location=xyz((0, sy, .020)), rotation=(0, math.pi/2, 0))
            finish(bpy.context.object, f"GripEscutcheonScrew_{sy}", trim)

    guard=[(0,-.040,-.035),(0,-.046,-.088),(0,-.057,-.102),
           (0,-.084,-.102),(0,-.097,-.088),(0,-.097,-.025)]
    wire("TriggerGuard",guard,.0042,trim)
    wire("SteelTrigger",[(0,-.044,-.048),(0,-.065,-.066),(0,-.080,-.060)],.0034,brass)

    # 7) Perforated Front Barrel Shroud, Finned Barrel Nut & Slotted Muzzle Compensator
    shroud=detail("PerforatedBarrelShroud",(0,.018,-.173),(.039,.050,.115),metal,.010)
    cut(shroud,(0,.018,-.173),(.028,.036,.140))
    for z in (-.140,-.169,-.198):
        cut(shroud,(0,.018,z),(.100,.022,.015))
        cut(shroud,(0,.043,z),(.019,.022,.015))
    detail("RibbedForearm",(0,-.015,-.164),(.038,.019,.102),polymer,.006)
    for z in (-.125,-.139,-.153,-.167,-.181,-.195):
        detail("ForearmRib",(0,-.022,z),(.041,.005,.004),trim,.0015)

    # Bright Milled Steel Barrel Retaining Collar Nut
    tube("MilledBarrelNut", -.234, .022, .0165, trim)
    tube("InnerChromedBarrel", -.248, .085, .0115, metal)

    # Heavy Bright Milled Cylindrical Muzzle Compensator with Slotted Gas Ports & Brass Ring
    comp=tube("MilledMuzzleCompensator", -.288, .068, .0185, trim)
    tube("CompensatorBrassCollar", -.258, .008, .0192, brass)
    bpy.ops.mesh.primitive_cylinder_add(vertices=32,radius=.0095,depth=.090,
        location=xyz((0,.018,-.288)),rotation=(math.pi/2,0,0))
    bore=bpy.context.object
    bpy.context.view_layer.objects.active=comp
    mod=comp.modifiers.new("OpenMuzzleBore","BOOLEAN"); mod.object=bore; mod.operation='DIFFERENCE'
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(bore,do_unlink=True)
    for z in (-.272,-.288,-.304):
        cut(comp,(0,.030,z),(.060,.012,.0065))

    # 8) Crisp High-Visibility Iron Sights (Protective Ears + White/Red Sight Posts)
    for z, base_mat in ((-.126, metal), (.126, metal)):
        detail(f"SightBlock_{z}", (0, .038, z), (.034, .014, .022), base_mat, .003)
        wire(f"SightEars_{z}",[(-.017,.036,z),(-.017,.056,z),
            (0,.060,z),(.017,.056,z),(.017,.036,z)],.0036,trim)
    detail("FrontSightBlade",(0,.048,-.126),(.004,.016,.005),white_m,.001)
    detail("FrontSightRedDot",(0,.054,-.126),(.0045,.0045,.0055),red_m,.001)
    detail("RearPeepAperture",(0,.049,.126),(.010,.012,.005),white_m,.001)

    # 9) Side-Folding Skeleton Stock (positioned cleanly on outer -X side + bright rear hinge)
    detail("RearStockHingeBlock",(.002,.008,.154),(.028,.034,.022),trim,.004)
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=.0065, depth=.044,
        location=xyz((0, .008, .154)), rotation=(0, math.pi/2, 0))
    finish(bpy.context.object, "StockHingeLockButton", brass)
    for y in (.024, -.012):
        wire(f"FoldedStockStrut_{y}",[(-.020,y,.150),(-.030,y,.112),(-.030,y,-.110)],.0038,trim)
    wire("FoldedButtplate",[(-.030,.026,-.110),(-.035,.020,-.142),
        (-.035,-.018,-.142),(-.030,-.014,-.110)],.0045,polymer)

    gun=join(list(bpy.context.scene.objects),"SMG")
    bm=bmesh.new();bm.from_mesh(gun.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0000001)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.0000001)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.calc_area()<1e-12],context='FACES')
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(gun.data);bm.free();gun.data.update()
    bpy.ops.export_scene.gltf(filepath=str(OUT/"weapon_uzi_90s.glb"),export_format="GLB",
        export_texcoords=kind.startswith("fps_"),export_animations=False)


if __name__ == "__main__":
    if "--firearm-hands-only" not in __import__("sys").argv and "--solder-only" not in __import__("sys").argv and "--hands-only" not in __import__("sys").argv and "--coders-only" not in __import__("sys").argv and "--net-and-bare-only" not in __import__("sys").argv and "--veronika-only" not in __import__("sys").argv and "--veronika-lipsync-only" not in __import__("sys").argv:
        game_prop()
    for kind, filename in [("boss","escaped_ai_boss"),("coder_seated","char_vibe_coder_seated"),
                           ("coder","char_vibe_coder"),("partner","char_partner_90s"),
                           ("seer","char_hr_veronika"),("fps","fps_hands_cs2"),
                           ("fps_bare","fps_hands_bare"),("fps_net","fps_hands_net"),
                           ("fps_belt","fps_hands_belt"),("fps_solder","fps_hands_solder"),
                           ("fps_uzi","fps_hands_uzi"),("fps_shotgun","fps_hands_shotgun")]:
        if "--veronika-only" in __import__("sys").argv or "--veronika-lipsync-only" in __import__("sys").argv:
            if kind == "seer": export(kind,filename)
        elif "--net-and-bare-only" in __import__("sys").argv:
            if kind in ("fps_bare","fps_net"): export(kind,filename)
        elif "--solder-only" in __import__("sys").argv:
            if kind == "fps_solder": export(kind,filename)
        elif "--coders-only" in __import__("sys").argv:
            if kind in ("coder","coder_seated"): export(kind,filename)
        elif "--weapons-and-hands" in __import__("sys").argv:
            if kind == "partner" or kind.startswith("fps"): export(kind,filename)
        elif "--hands-only" in __import__("sys").argv:
            if kind.startswith("fps_"): export(kind,filename)
        elif "--workshop6" in __import__("sys").argv:
            if kind == "partner": export(kind,filename)
        elif "--firearm-hands-only" in __import__("sys").argv:
            if kind in ("fps_uzi","fps_shotgun"): export(kind,filename)
        elif "--workshop5" in __import__("sys").argv:
            if kind in ("partner","fps_uzi","fps_shotgun"): export(kind,filename)
        elif "--uzi-only" not in __import__("sys").argv:
            export(kind,filename)

