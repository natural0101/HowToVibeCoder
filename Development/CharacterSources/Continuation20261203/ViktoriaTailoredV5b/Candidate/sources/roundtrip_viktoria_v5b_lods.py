from pathlib import Path
import bpy,json,math,ast
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;O=S.parent/'models/candidates/viktoria_optimized_v5b_20261203';manifest=json.loads((O/'optimized_manifest.json').read_text());names=[o['name'] for o in manifest['lods'][0]['modules']]
source=ast.parse((S/'roundtrip_viktoria_v5.py').read_text());exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef) and n.name=='pose'],type_ignores=[]),'<root-pose>','exec'))
results=[]
for level in [0,1,2]:
 for state in ['rest','root_deform']:
  bpy.ops.wm.open_mainfile(filepath=str(O/f'Viktoria_LOD{level}.blend'));pose(state);dg=bpy.context.evaluated_depsgraph_get();trees={}
  for name in names:
   o=bpy.data.objects[name];o.data.calc_loop_triangles();ev=o.evaluated_get(dg);me=ev.to_mesh();trees[name]=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(t.vertices) for t in o.data.loop_triangles],all_triangles=True);ev.to_mesh_clear()
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(O/f'Viktoria_LOD{level}.glb'));rig=pose(state);assert len(rig.data.bones)==49;dg=bpy.context.evaluated_depsgraph_get();rows=[]
  for name in names:
   ev=bpy.data.objects[name].evaluated_get(dg);me=ev.to_mesh();errors=[trees[name].find_nearest(ev.matrix_world@v.co)[3] for v in me.vertices];rows.append({'name':name,'vertices':len(errors),'maxSurfaceErrorMetres':max(errors)});ev.to_mesh_clear()
  maximum=max(r['maxSurfaceErrorMetres'] for r in rows);results.append({'lod':level,'state':state,'maxSurfaceErrorMetres':maximum,'modules':rows,'pass':maximum<.00002})
report={'status':'CPU_ROUNDTRIP_ONLY_ROOT_VISUAL_REQUIRED','pass':all(r['pass'] for r in results),'commonRigBones':49,'independentModules':29,'roundtrips':results,'renderRuns':0}
(O/'export_roundtrip.json').write_text(json.dumps(report,indent=2));print('LOD_ROUNDTRIPS',json.dumps([{k:v for k,v in r.items() if k!='modules'} for r in results]));assert report['pass']

