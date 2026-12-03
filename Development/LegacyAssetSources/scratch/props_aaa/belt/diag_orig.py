import bpy, bmesh, os, math, json
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

def unity_to_blender_vec(ux, uy, uz):
    # glTF (gx, gy, gz) -> Unity (-gx, gy, gz), Blender (gx, -gz, gy)
    # => bx = -ux, by = -uz, bz = uy
    return Vector((-ux, -uz, uy))

def unity_quat_to_blender_quat(u_axis, angle_deg):
    # Unity is left-handed; handedness flip (negate X) negates rotation angle around mapped axis!
    # Let's verify via 3x3 matrix conjugation: M_b = P * M_u * P^-1
    # P maps (ux,uy,uz) -> (-ux, -uz, uy):
    # P = [[-1, 0, 0], [0, 0, -1], [0, 1, 0]], det(P) = -1 (improper!)
    # Since det(P) = -1, a right-handed rotation in Unity (Wait: Unity AngleAxis is left-handed!).
    # In Unity left-handed: AngleAxis(theta, +X) rotates +Y toward +Z:
    #   y' = y cos - z sin? No! Left-handed thumb along +X: fingers curl +Y -> +Z!
    #   Wait: in LH: X x Y = -Z (or LH cross: X x_L Y = Z).
    #   Left hand thumb along +X, fingers curl from +Y to +Z:
    #   So (0,1,0) -> (0, cos t, sin t), (0,0,1) -> (0, -sin t, cos t).
    #   Check in Blender: P(0,1,0) = (0,0,1)=+Zb, P(0,0,1) = (0,-1,0)=-Yb.
    #   Mapped image of +Zb is (0, -sin t, cos t) = cos t (+Zb) + sin t (-Yb) -> rotates +Zb toward -Yb!
    #   Right-handed thumb along -Xb (= P(+Xu)): fingers curl +Zb -> -Yb?
    #   RH around +Xb: +Yb -> +Zb, +Zb -> -Yb!
    #   Wait: RH around +Xb rotates +Zb -> -Yb, so RH around -Xb rotates +Zb -> +Yb!
    #   So AngleAxis(+t, axis_u) in LH Unity maps to RH rotation by -t around P(axis_u), i.e., +t around -P(axis_u)!
    pass

def unity_axis_angle_mat(axis_u, deg):
    # Exact left-handed rotation matrix in Unity space:
    # +X: +Y->+Z, +Z->-Y; +Y: +Z->+X; +Z: +X->+Y — identical 3x3 matrix to Matrix.Rotation(+deg)!
    ax = Vector(axis_u).normalized()
    return Matrix.Rotation(math.radians(deg), 4, ax)

P = Matrix((
    (-1.0,  0.0,  0.0, 0.0),
    ( 0.0,  0.0, -1.0, 0.0),
    ( 0.0,  1.0,  0.0, 0.0),
    ( 0.0,  0.0,  0.0, 1.0),
))
P_inv = P.inverted()

def unity_mat_to_blender(M_u):
    return P @ M_u @ P_inv

# Build exact Unity transforms from WeaponSystem.cs:
# ViewmodelAnchor: pos = (0, -0.107, -0.175), rot = I
M_anchor_u = Matrix.Translation((0.0, -0.107, -0.175))

# slot (VM_Belt):
# rot = AngleAxis(-12.6, Z) * AngleAxis(27.5, Y) * AngleAxis(-67.6, X)
R_slot_u = unity_axis_angle_mat((0,0,1), -12.6) @ unity_axis_angle_mat((0,1,0), 27.5) @ unity_axis_angle_mat((1,0,0), -67.6)
grip_u = Vector((0.18, -0.15, 0.62))
pos_slot_u = Vector((0.34, 0.045, 0.655)) - (R_slot_u.to_3x3() @ grip_u)
M_slot_u = Matrix.Translation(pos_slot_u) @ R_slot_u

# weaponObj local to slot: pos = (0.18, -0.15, 0.62), rot = I, scale = 1
M_weap_local_u = Matrix.Translation((0.18, -0.15, 0.62))

M_slot_world_b = unity_mat_to_blender(M_anchor_u @ M_slot_u)
M_weap_world_b = unity_mat_to_blender(M_anchor_u @ M_slot_u @ M_weap_local_u)

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
out_dir = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt"

def render_diag(hands_fn, out_png, apply_slot_xform=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.render.resolution_x = 900
    scene.render.resolution_y = 600

    # Import hands
    bpy.ops.import_scene.gltf(filepath=os.path.join(base, hands_fn))
    hands_objs = list(bpy.context.scene.objects)
    hand_right = None
    for o in hands_objs:
        if o.name == "Left":
            o.hide_render = True
            o.hide_viewport = True
        if o.name == "Right":
            hand_right = o
        if apply_slot_xform:
            o.matrix_world = M_slot_world_b @ o.matrix_world

    # Import belt
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(base, "weapon_belt_90s.glb"))
    belt_objs = [o for o in bpy.context.scene.objects if o not in before]
    for o in belt_objs:
        if apply_slot_xform:
            o.matrix_world = M_weap_world_b @ o.matrix_world
        else:
            o.matrix_world = unity_mat_to_blender(M_weap_local_u) @ o.matrix_world

    # Check clipping between belt and Right hand
    bpy.context.view_layer.update()
    clip_count = 0
    total_belt_verts = 0
    if hand_right and belt_objs:
        deps = bpy.context.evaluated_depsgraph_get()
        bm_h = bmesh.new()
        bm_h.from_mesh(hand_right.data)
        bm_h.transform(hand_right.matrix_world)
        bm_h.normal_update()
        bvh = BVHTree.FromBMesh(bm_h)
        for bo in belt_objs:
            if bo.type != 'MESH': continue
            for v in bo.data.vertices:
                total_belt_verts += 1
                p = bo.matrix_world @ v.co
                loc, norm, idx, dist = bvh.find_nearest(p)
                if loc is not None and dist < 0.04:
                    # Inside test: dot(p - loc, norm) < 0
                    if (p - loc).dot(norm) < -0.0005:
                        clip_count += 1
        bm_h.free()

    # Camera at origin looking down Unity +Z -> Blender -Y!
    # Unity camera: pos=(0,0,0), forward=+Z, up=+Y, right=+X
    # Blender camera default looks down -Z with up=+Y, right=+X.
    # In Blender space: forward = P(0,0,1) = (0,-1,0), up = P(0,1,0) = (0,0,1), right = P(1,0,0) = (-1,0,0)!!
    # WAIT: det(P) = -1, so in Blender space right-hand side of screen is -X, wait NO!
    # In Blender camera looking along -Y with +Z up, camera's +X (screen right) is (-1, 0, 0)??
    # Let's check: cross(right, up) = forward_cam? No, Blender cam looks along -Z_cam, so right x up = +Z_cam = -forward!
    # If forward = (0,-1,0), -forward = (0,1,0). With up=(0,0,1):
    # right = up x (-forward)? Wait: right x up = (0,1,0) => right = (1,0,0)!
    # WAIT A SECOND! If right = (+1,0,0) in Blender, then Blender -X is screen LEFT, not RIGHT!
    # Let's double check glTFast!
    # In glTF: +X is RIGHT when looking toward -Z (glTF camera looks -Z).
    # In Unity: +X is RIGHT when looking toward +Z!
    # When glTFast imports a glTF mesh into Unity, it mirrors X (ux = -gx) AND keeps Z (uz = gz), wait:
    # Let's check fps_hands_solder.glb in Blender:
    # Right hand bbox in Blender is bx in [-0.65, -0.15], by in [-0.66, -0.23], bz in [-0.38, -0.11]!
    # And Left hand bbox in Blender is bx in [+0.14, +0.46]!
    # That means in Blender, if you stand at (0,0,0) and look toward -Y (by = -0.6),
    # your RIGHT is +X and your LEFT is -X! Wait:
    # Stand at origin facing -Y with +Z up:
    # Forward = (0,-1,0), Up = (0,0,1) => Right = Forward x Up = (0,-1,0) x (0,0,1) = (-1, 0, 0)!!
    # YES!! Facing -Y with +Z up, (-1, 0, 0) IS TO YOUR RIGHT!!
    # Check: Right hand is at bx = -0.35 (which IS to your right!), Left hand is at bx = +0.30 (which IS to your left!)
    # AND Blender camera default: looks -Z_c, +Y_c up, +X_c right.
    # For cam to have +X_c = (-1,0,0), +Y_c = (0,0,1), -Z_c = (0,-1,0) => +Z_c = (0,1,0):
    # Check det([X_c, Y_c, Z_c]) = det([[-1,0,0],[0,0,1],[0,1,0]]) = +1!! PROPER ROTATION!!
    cam_data = bpy.data.cameras.new("FPSCam")
    cam_data.lens_unit = 'FOV'
    cam_data.angle = math.radians(65.0) # vertical/horizontal ~ Unity 60 deg vFOV
    cam_data.sensor_fit = 'VERTICAL'
    cam_data.angle = math.radians(60.0)
    cam_data.clip_start = 0.01
    cam = bpy.data.objects.new("FPSCam", cam_data)
    scene.collection.objects.link(cam)
    cam.matrix_world = Matrix((
        (-1.0,  0.0,  0.0, 0.0),
        ( 0.0,  0.0,  1.0, 0.0),
        ( 0.0,  1.0,  0.0, 0.0),
        ( 0.0,  0.0,  0.0, 1.0),
    ))
    scene.camera = cam

    # Warm studio lighting
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.18, 0.14, 0.11, 1.0)
    bg.inputs[1].default_value = 0.8

    for name, loc, energy, col in [
        ("Key", (-0.5, -0.2, 0.6), 45.0, (1.0, 0.92, 0.82)),
        ("Fill", (0.6, -0.3, 0.2), 18.0, (0.8, 0.88, 1.0)),
        ("Rim", (-0.2, -1.1, 0.4), 25.0, (1.0, 0.85, 0.65)),
    ]:
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = 0.5
        ld.color = col
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        direction = Vector((-0.25, -0.5, -0.05)) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    scene.render.filepath = os.path.join(out_dir, out_png)
    bpy.ops.render.render(write_still=True)
    print(f"DIAG {hands_fn} (slot_xform={apply_slot_xform}): belt_verts={total_belt_verts}, clipping_verts={clip_count}")

render_diag("fps_hands_solder.glb", "diag_orig_solder_belt.png", True)
render_diag("fps_hands_belt.glb", "diag_orig_belt_hand_noslot.png", False)
