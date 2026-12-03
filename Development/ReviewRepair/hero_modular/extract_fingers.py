"""CPU reconstructs source anatomical joints/weights, never the frozen v3 asset."""
from pathlib import Path
import bpy,json,runpy,ast
S=Path(__file__).parent
H=runpy.run_path(str(S.parent/'hero_rebuild/source.py'))
source=H['text']
source=source.replace('for jn in joint_names:', 'joint_names += [f"finger{finger}-{segment}.{side}" for side in ("L","R") for finger in range(1,6) for segment in range(1,4)]\n    for jn in joint_names:')
source=source.replace('bpy.data.objects.remove(human, do_unlink=True)', 'body_obj["mpfb_group_names"] = json.dumps({g.index:g.name for g in human.vertex_groups})\n    bpy.data.objects.remove(human, do_unlink=True)')
tree=ast.parse(source);tree.body=[n for n in tree.body if not (isinstance(n,ast.FunctionDef) and n.name=='main') and not (isinstance(n,ast.If) and '__name__' in ast.unparse(n.test))]
exec(compile(tree,'mpfb_finger_source','exec'),H)
body,joints=H['build_mpfb_hero']()
names=json.loads(body['mpfb_group_names'])
payload={'joints':{n:[list(h),list(t),[list(r) for r in rot]] for n,(h,t,rot) in joints.items()},'handSourceVertices':[],'triangles':[]};lookup={}
for v in body.data.vertices:
 if abs(v.co.x)>.30 and v.co.z<1.02:
  lookup[v.index]=len(payload['handSourceVertices'])
  payload['handSourceVertices'].append({'co':list(v.co),'weights':{names[str(g.group)]:g.weight for g in v.groups if g.weight>.00001}})
body.data.calc_loop_triangles()
for tri in body.data.loop_triangles:
 if all(i in lookup for i in tri.vertices):payload['triangles'].append([lookup[i] for i in tri.vertices])
(S/'finger_anatomy.json').write_text(json.dumps(payload,separators=(',',':')))
print('FINGER_ANATOMY_READY',len([n for n in joints if n.startswith('finger')]),len(payload['handSourceVertices']))
