"""Generate a vertical, metre-scale pane and a watertight radial cell partition."""
from math import cos, sin, tau
from pathlib import Path
import bpy

OUT = Path(__file__).resolve().parents[1] / "Assets/Models/Floor1_CAD/Glass"
OUT.mkdir(parents=True, exist_ok=True)
SQUARE = [(-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5)]
HIT = (.12, .08)


def clip(poly, normal, limit):
    result = []
    for a, b in zip(poly, poly[1:] + poly[:1]):
        da, db = [sum(n * (x - h) for n, x, h in zip(normal, p, HIT)) - limit for p in (a, b)]
        if da <= 0:
            result.append(a)
        if (da < 0 < db) or (db < 0 < da):
            result.append(tuple(x + (y - x) * da / (da - db) for x, y in zip(a, b)))
    return result


def solid(name, poly, bevel):
    n = len(poly)
    cx, cz = (sum(p[i] for p in poly) / n for i in (0, 1))
    verts = [(x-cx, y, z-cz) for y in (-.005, .005) for x, z in poly]
    faces = [tuple(range(n)), tuple(reversed(range(n, n*2)))]
    faces += [(i, i+n, (i+1)%n+n, (i+1)%n) for i in range(n)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    for label in ("GlassFace", "GlassEdge"):
        mat = bpy.data.materials.get(label) or bpy.data.materials.new(label)
        mesh.materials.append(mat)
    for face in mesh.polygons:
        face.material_index = int(face.index >= 2)
    uv = mesh.uv_layers.new()
    for face in mesh.polygons:
        for loop in face.loop_indices:
            v = mesh.vertices[mesh.loops[loop].vertex_index].co
            uv.data[loop].uv = (v.x+cx+.5, v.z+cz+.5) if face.index < 2 else (
                v.x*face.normal.z-v.z*face.normal.x, v.y+.005)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = (cx, 0, cz)
    mod = obj.modifiers.new("Polished arris", "BEVEL")
    mod.width, mod.segments = bevel, 1


def export(kind):
    bpy.ops.export_scene.gltf(filepath=str(OUT / f"f1_glass_pane_{kind}.glb"), export_apply=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()


bpy.ops.wm.read_factory_settings(use_empty=True)
solid("Pane", SQUARE, .0007)
export("intact")
angles = [tau*i/7+j for i, j in enumerate([.08, -.09, .16, -.06, .05, -.12, .12])]
area = 0
for i, a in enumerate(angles):
    b = angles[i+1] if i < 6 else angles[0]+tau
    wedge = clip(clip(SQUARE, (sin(a), -cos(a)), 0), (-sin(b), cos(b)), 0)
    axis = (cos((a+b)/2), sin((a+b)/2))
    near, far = .09+.025*(i%3), .30+.035*(i%2)
    for j, poly in enumerate([clip(wedge, axis, near),
                              clip(clip(wedge, axis, far), tuple(-k for k in axis), -near),
                              clip(wedge, tuple(-k for k in axis), -far)]):
        area += sum(x*v-y*u for (x,y),(u,v) in zip(poly, poly[1:]+poly[:1]))/2
        role = "Rim" if j == 2 and i not in (1, 4) else "Dynamic"
        solid(f"Shard_{role}_{i}{j}", poly, .00018)
assert abs(area-1) < 1e-8
export("shattered")
