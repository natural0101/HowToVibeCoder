import bpy,sys
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1]
for label,height in [('body25',3.4),('arm8',1.8)]:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root.parents[1]/'colab/downloads/review'/('repair_leviathan_'+label+'.glb')));obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];bpy.ops.object.select_all(action='DESELECT')
 for o in obs:o.select_set(True)
 bpy.context.view_layer.objects.active=obs[0];bpy.ops.object.join();o=bpy.context.object;o.name='CandidateBody';bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);p=[v.co for v in o.data.vertices];mn=Vector([min(x[i] for x in p) for i in range(3)]);mx=Vector([max(x[i] for x in p) for i in range(3)]);center=Vector(((mn.x+mx.x)/2,(mn.y+mx.y)/2,mn.z));scale=height/(mx.z-mn.z)
 for v in o.data.vertices:v.co=(v.co-center)*scale
 for f in o.data.polygons:f.use_smooth=True
 for m in o.data.materials:m.use_backface_culling=True
 bpy.ops.object.camera_add(location=(0,-8,2));bpy.context.scene.camera=bpy.context.object;out=root/'candidates/leviathan_lod_parts';out.mkdir(exist_ok=True);bpy.ops.wm.save_as_mainfile(filepath=str(out/(label+'.blend')))
