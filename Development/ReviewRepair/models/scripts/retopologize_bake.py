import bpy,bmesh,sys,math,json
from pathlib import Path
src,out_path,target=sys.argv[sys.argv.index('--')+1:];out=Path(out_path);out.parent.mkdir(parents=True,exist_ok=True);target=int(target)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());h=body.dimensions.z
high=body.copy();high.data=body.data.copy();bpy.context.collection.objects.link(high);high.name='TextureSource'
high.modifiers.clear();body.modifiers.clear();body.vertex_groups.clear()
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
body.data.remesh_voxel_size=h*.0025;body.data.use_remesh_preserve_volume=True
bpy.ops.object.voxel_remesh()
sm=body.modifiers.new('CleanSurface','SMOOTH');sm.factor=.35;sm.iterations=2;bpy.ops.object.modifier_apply(modifier=sm.name)
tris=sum(len(p.vertices)-2 for p in body.data.polygons)
dec=body.modifiers.new('SurfaceBudget','DECIMATE');dec.ratio=target/tris;dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
for p in body.data.polygons:p.use_smooth=True
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(65),island_margin=.005);bpy.ops.object.mode_set(mode='OBJECT')
mat=bpy.data.materials.new(out.stem+'_Retopology');mat.use_nodes=True;mat.use_backface_culling=True
body.data.materials.clear();body.data.materials.append(mat)
for p in body.data.polygons:p.material_index=0
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=1
try:
 prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='CUDA';prefs.get_devices()
 for d in prefs.devices:d.use=d.type=='CUDA'
 scene.cycles.device='GPU'
except Exception as e:print('CPU_BAKE',str(e))
scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=h*.015;scene.render.bake.max_ray_distance=h*.03;scene.render.bake.margin=8
pbs=mat.node_tree.nodes.get('Principled BSDF')
sources=[]
for m in high.data.materials:
 nt=m.node_tree;p=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED');output=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL');em=nt.nodes.new('ShaderNodeEmission');nt.links.new(em.outputs[0],output.inputs['Surface']);sources.append((nt,p,em))
for label,socket in [('BaseColor','Base Color'),('Roughness','Roughness')]:
 img=bpy.data.images.new(out.stem+'_'+label,width=2048,height=2048,alpha=False)
 if label!='BaseColor':img.colorspace_settings.name='Non-Color'
 node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=img;mat.node_tree.nodes.active=node
 for nt,p,em in sources:
  for l in list(em.inputs['Color'].links):nt.links.remove(l)
  inp=p.inputs[socket]
  if inp.is_linked:nt.links.new(inp.links[0].from_socket,em.inputs['Color'])
  else:
   v=inp.default_value;em.inputs['Color'].default_value=v if hasattr(v,'__len__') else (v,v,v,1)
 bpy.ops.object.select_all(action='DESELECT');high.select_set(True);body.select_set(True);bpy.context.view_layer.objects.active=body
 bpy.ops.object.bake(type='EMIT');img.pack();mat.node_tree.links.new(node.outputs['Color'],pbs.inputs[socket])
bpy.data.objects.remove(high,do_unlink=True)
mod=body.modifiers.new('Armature','ARMATURE');mod.object=rig
# Export an unweighted surface together with original rest skeleton; next step
# computes continuous weights on this watertight topology before any use.
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
if action:rig.animation_data.action=action
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')))
bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('RETOPO_BAKED',len(body.data.vertices),len(body.data.polygons))
