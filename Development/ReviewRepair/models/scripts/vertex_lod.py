"""LOD vertex albedo avoids UV collapse bleed and carries zero extra textures."""
import bpy,bmesh,numpy as np,sys,json
from pathlib import Path
src,outpath=sys.argv[sys.argv.index('--')+1:];out=Path(outpath).resolve();out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(Path(src).resolve()));rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action
rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
rig.data.pose_position='REST';meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get()];bpy.ops.object.select_all(action='DESELECT')
for ob in meshes:ob.select_set(True)
bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();body=bpy.context.object;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
for mod in list(body.modifiers):body.modifiers.remove(mod)
uvs=body.data.uv_layers.active.data;cache=[]
for mat in body.data.materials:
 p=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');inp=p.inputs['Base Color']
 if inp.is_linked and inp.links[0].from_node.type=='TEX_IMAGE':
  im=inp.links[0].from_node.image;w,h=im.size;a=np.empty(w*h*4,dtype=np.float32);im.pixels.foreach_get(a);cache.append((a.reshape(h,w,4),w,h,None))
 else:cache.append((None,0,0,np.array(inp.default_value[:],dtype=np.float32)))
attr=body.data.color_attributes.new(name='Color',type='FLOAT_COLOR',domain='CORNER');col=np.ones((len(body.data.loops),4),dtype=np.float32)
for f in body.data.polygons:
 tex,w,h,color=cache[f.material_index]
 for li in f.loop_indices:
  if tex is not None:
   uv=uvs[li].uv;u=(uv.x%1)*w-.5;v=(uv.y%1)*h-.5;x=int(np.floor(u));y=int(np.floor(v));tx=u-x;ty=v-y
   color=(tex[y%h,x%w]*(1-tx)+tex[y%h,(x+1)%w]*tx)*(1-ty)+(tex[(y+1)%h,x%w]*(1-tx)+tex[(y+1)%h,(x+1)%w]*tx)*ty
  col[li]=color
attr.data.foreach_set('color',col.ravel())
for layer in list(body.data.uv_layers):body.data.uv_layers.remove(layer)
bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000002);bm.to_mesh(body.data);bm.free()
mat=bpy.data.materials.new(out.stem+'_VertexAlbedo');mat.use_nodes=True;mat.use_backface_culling=True;p=mat.node_tree.nodes.get('Principled BSDF');p.inputs['Roughness'].default_value=.7;vertex=mat.node_tree.nodes.new('ShaderNodeVertexColor');vertex.layer_name='Color';mat.node_tree.links.new(vertex.outputs['Color'],p.inputs['Base Color']);body.data.materials.clear();body.data.materials.append(mat)
for f in body.data.polygons:f.material_index=0
mod=body.modifiers.new('DistanceLOD','DECIMATE');mod.ratio=55000/max(1,len(body.data.polygons));mod.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
mod=body.modifiers.new('Armature','ARMATURE');mod.object=rig;rig.data.pose_position='POSE';rig.animation_data.action=action
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')));bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('VERTEX_LOD',len(body.data.polygons),len(body.data.vertices))
