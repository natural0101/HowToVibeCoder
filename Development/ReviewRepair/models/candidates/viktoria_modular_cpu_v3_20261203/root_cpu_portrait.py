import bpy, importlib.util, os, sys
from pathlib import Path
from mathutils import Vector
s = Path(__file__).parent
p = s.parents[1] / 'scripts/audit_reference.py'
spec = importlib.util.spec_from_file_location('audit', p)
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
m.setup_scene()
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.render.threads_mode = 'FIXED'
sc.render.threads = 2
sc.cycles.samples = 8
sc.render.resolution_x = 768
sc.render.resolution_y = 896
bpy.ops.import_scene.gltf(filepath=str(s / 'portrait_candidate.glb'))
meshes = [o for o in sc.objects if o.type == 'MESH']
mn, mx = m.get_mesh_bounds(meshes)
height = mx.z - mn.z
ctr = (mn + mx) / 2
ctr.z = mx.z - height * .40
m.add_studio_lights(ctr, height * .8)
cam = m.create_camera()
view = sys.argv[-1] if '--' in sys.argv else 'portrait'
direction = Vector((1, -.25, 0)) if view == 'profile' else Vector((.22, -1, 0))
out = Path(os.environ['TEMP']) / 'teamon-codex-artifacts/vibecoder-viktoria-modular-cpu-v3'
out.mkdir(parents=True, exist_ok=True)
m.render_tile(cam, ctr, ctr + direction * height * 2.45, 72, str(out / (view + '.png')))
print('CPU_PORTRAIT', out)
