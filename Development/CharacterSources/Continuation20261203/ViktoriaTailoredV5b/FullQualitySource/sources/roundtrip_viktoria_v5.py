"""CPU rest + root deformation roundtrip for the partial v5 package."""
from pathlib import Path
import bpy,json,math
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent.parent/'models/candidates/viktoria_tailored_modular_v5_20261203';manifest=json.loads((O/'module_manifest.json').read_text());names=[o['name'] for o in manifest['modules']]
def pose(state):
 rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
 if rig.animation_data:rig.animation_data.action=None
 for b in rig.pose.bones:b.matrix_basis.identity()
 bpy.context.view_layer.update()
 if state=='root_deform':
  for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
   b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
 return rig
results=[]
for state in ['rest','root_deform']:
 bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_Tailored_Modular_v5.blend'));pose(state);dg=bpy.context.evaluated_depsgraph_get();trees={}
 for name in names:
  o=bpy.data.objects[name];o.data.calc_loop_triangles();ev=o.evaluated_get(dg);me=ev.to_mesh()
  # glTF triangulates in rest space BEFORE skin deformation. Re-tessellating a
  # posed nonplanar quad can choose the opposite diagonal and invent an error.
  trees[name]=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(t.vertices) for t in o.data.loop_triangles],all_triangles=True);ev.to_mesh_clear()
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(O/'Viktoria_Tailored_Modular_v5.glb'));rig=pose(state);assert len(rig.data.bones)==49;dg=bpy.context.evaluated_depsgraph_get();rows=[]
 for name in names:
  ev=bpy.data.objects[name].evaluated_get(dg);me=ev.to_mesh();errors=[trees[name].find_nearest(ev.matrix_world@v.co)[3] for v in me.vertices];rows.append({'name':name,'vertices':len(errors),'maxSurfaceErrorMetres':max(errors)});ev.to_mesh_clear()
 maximum=max(r['maxSurfaceErrorMetres'] for r in rows);results.append({'state':state,'maxSurfaceErrorMetres':maximum,'modules':rows,'pass':maximum<.00002})
report={'status':'PARTIAL_VISUAL_PASS_NOT_INSTALLED','pass':all(r['pass'] for r in results),'commonRigBones':49,'independentModules':29,'roundtrips':results,'renderRuns':0}
(O/'export_roundtrip.json').write_text(json.dumps(report,indent=2));print('V5_ROUNDTRIP',json.dumps({**report,'roundtrips':[{k:v for k,v in r.items() if k!='modules'} for r in results]}));assert report['pass']
