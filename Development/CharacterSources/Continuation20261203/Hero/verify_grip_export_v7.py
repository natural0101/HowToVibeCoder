from pathlib import Path
import bpy,json
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;O=S/'grip_candidate/review_shotgun_v7'
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Shotgun_Review.blend'));bpy.context.scene.frame_set(1);deps=bpy.context.evaluated_depsgraph_get();trees={}
for o in bpy.data.objects:
 if o.type!='MESH' or not o.name.startswith('MODULE_'):continue
 eo=o.evaluated_get(deps);me=eo.to_mesh();trees[o.name]=BVHTree.FromPolygons([eo.matrix_world@v.co for v in me.vertices],[tuple(f.vertices) for f in me.polygons]);eo.to_mesh_clear()
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(O/'Hero_Shotgun_Rigged.glb'));bpy.context.scene.frame_set(1);bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();rows=[]
for o in bpy.data.objects:
 if o.type!='MESH' or o.name not in trees:continue
 eo=o.evaluated_get(deps);me=eo.to_mesh();dist=[trees[o.name].find_nearest(eo.matrix_world@v.co)[3] for v in me.vertices];rows.append({'name':o.name,'vertices':len(dist),'maxSurfaceError':max(dist)});eo.to_mesh_clear()
report={'modules':rows,'pass':len(rows)==10 and all(r['maxSurfaceError']<.00002 for r in rows)}
(O/'export_roundtrip.json').write_text(json.dumps(report,indent=2));print('ROUNDTRIP',json.dumps(report));assert report['pass'],'Rigged GLB posed surface differs from source'
