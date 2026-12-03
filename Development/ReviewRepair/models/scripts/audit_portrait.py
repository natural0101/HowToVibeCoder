import bpy,sys,importlib.util
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];src,label=sys.argv[sys.argv.index('--')+1:]
spec=importlib.util.spec_from_file_location('audit',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
m.setup_scene();bpy.ops.import_scene.gltf(filepath=src);bpy.context.scene.render.resolution_x=768;bpy.context.scene.render.resolution_y=896
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];mn,mx=m.get_mesh_bounds(meshes);height=mx.z-mn.z;ctr=(mn+mx)/2;ctr.z=mx.z-height*.40
m.add_studio_lights(ctr,height*.8);cam=m.create_camera();out=root/'evidence'/label;out.mkdir(parents=True,exist_ok=True)
dist=height*2.45;tiles=[]
for direction in (Vector((.03,-1,0)),Vector((1,0,0))):tiles.append(m.render_tile(cam,ctr,ctr+direction*dist,72,str(out/'_tmp.png')))
m.save_sheet([tiles],str(out/'portrait_profile.png'));print('PORTRAIT_COMPLETE',out)
