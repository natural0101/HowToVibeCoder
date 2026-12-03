"""Deterministic mesh LOD with CPU nearest-surface albedo reprojection."""
import bpy,bmesh,numpy as np,sys,json,time
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
src,outpath=sys.argv[sys.argv.index('--')+1:];out=Path(outpath).resolve();out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(Path(src).resolve()))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
rig.data.pose_position='REST';meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get()];bpy.ops.object.select_all(action='DESELECT')
for ob in meshes:ob.select_set(True)
bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();high=bpy.context.object
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
for mod in list(high.modifiers):high.modifiers.remove(mod)
coords=[v.co.copy() for v in high.data.vertices];faces=[list(f.vertices) for f in high.data.polygons];bvh=BVHTree.FromPolygons(coords,faces,all_triangles=True);uv=high.data.uv_layers.active.data
tri_uv=[[Vector((*uv[li].uv,0)) for li in f.loop_indices] for f in high.data.polygons]
materials=[]
for mat in high.data.materials:
 p=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');inp=p.inputs['Base Color']
 if inp.is_linked and inp.links[0].from_node.type=='TEX_IMAGE':
  im=inp.links[0].from_node.image;w,h=im.size;a=np.empty(w*h*4,dtype=np.float32);im.pixels.foreach_get(a);materials.append((a.reshape(h,w,4),w,h,None))
 else:materials.append((None,0,0,np.array(inp.default_value[:],dtype=np.float32)))
face_mats=np.array([p.material_index for p in high.data.polygons]);low=high.copy();low.data=high.data.copy();bpy.context.collection.objects.link(low);low.name=out.stem+'_Body'
bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
bm=bmesh.new();bm.from_mesh(low.data);oldverts=len(bm.verts);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.000002);bm.to_mesh(low.data);bm.free();print('LOD_WELD',oldverts,len(low.data.vertices),flush=True)
# Preserve facial and hand structure while allocating most simplification to garments.
zmax=max(v.co.z for v in low.data.vertices);vg=low.vertex_groups.new(name='LODDetail')
for v in low.data.vertices:
 head=v.co.z>zmax*.86;hand=any('Hand' in low.vertex_groups[g.group].name and g.weight>.3 for g in v.groups)
 if head or hand:vg.add([v.index],1,'REPLACE')
dec=low.modifiers.new('LODGeometry','DECIMATE');dec.ratio=52000/max(1,len(low.data.polygons));dec.use_collapse_triangulate=True;dec.vertex_group='' 
bpy.ops.object.modifier_apply(modifier=dec.name);low.vertex_groups.remove(low.vertex_groups['LODDetail'])
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.0008,margin_method='FRACTION');bpy.ops.object.mode_set(mode='OBJECT')
size=1024;output=np.zeros((size,size,4),dtype=np.float32);filled=np.zeros((size,size),dtype=bool);luvs=low.data.uv_layers.active.data;t=time.time();count=0
for fi,f in enumerate(low.data.polygons):
 if len(f.vertices)!=3:raise RuntimeError('Nontriangle low mesh')
 tuv=np.array([luvs[li].uv[:] for li in f.loop_indices])*size;lo=np.maximum(0,np.floor(tuv.min(0)).astype(int));hi=np.minimum(size-1,np.ceil(tuv.max(0)).astype(int))
 if np.any(hi<lo):continue
 xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5);q=np.stack([xx.ravel(),yy.ravel()],1);a,b,c=tuv;det=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
 if abs(det)<1e-8:continue
 wb=((q[:,0]-a[0])*(c[1]-a[1])-(q[:,1]-a[1])*(c[0]-a[0]))/det;wc=((b[0]-a[0])*(q[:,1]-a[1])-(b[1]-a[1])*(q[:,0]-a[0]))/det;wa=1-wb-wc;inside=(wa>=0)&(wb>=0)&(wc>=0)
 ids=np.flatnonzero(inside)
 if not len(ids):continue
 vertices=np.array([low.data.vertices[i].co[:] for i in f.vertices]);positions=wa[ids,None]*vertices[0]+wb[ids,None]*vertices[1]+wc[ids,None]*vertices[2]
 for qi,point in zip(ids,positions):
  hit,normal,idx,d=bvh.find_nearest(Vector(point))
  if idx is None:continue
  tex,w,h,color=materials[face_mats[idx]]
  if tex is not None:
   ia,ib,ic=faces[idx];uvw=barycentric_transform(hit,coords[ia],coords[ib],coords[ic],*tri_uv[idx]);u=(uvw.x%1)*w-.5;v=(uvw.y%1)*h-.5;x=int(np.floor(u));y=int(np.floor(v));tx=u-x;ty=v-y
   color=(tex[y%h,x%w]*(1-tx)+tex[y%h,(x+1)%w]*tx)*(1-ty)+(tex[(y+1)%h,x%w]*(1-tx)+tex[(y+1)%h,(x+1)%w]*tx)*ty
  px,py=q[qi].astype(int);output[py,px]=color;filled[py,px]=True;count+=1
 if fi%10000==0:print('PROJECTING',fi,len(low.data.polygons),count,round(time.time()-t),flush=True)
# Pad the atlas; only propagate into empty texels, never across occupied islands.
for _ in range(10):
 total=np.zeros_like(output);n=np.zeros_like(filled,dtype=np.float32)
 for axis,shift in [(0,1),(0,-1),(1,1),(1,-1)]:
  mask=np.roll(filled,shift,axis);total+=np.roll(output,shift,axis)*mask[:,:,None];n+=mask
 add=(~filled)&(n>0);output[add]=total[add]/n[add,None];filled|=add
output[:,:,3]=1
image=bpy.data.images.new(out.stem+'_Albedo',width=size,height=size,alpha=True);image.pixels.foreach_set(output.ravel());image.update();image.pack()
mat=bpy.data.materials.new(out.stem+'_Surface');mat.use_nodes=True;mat.use_backface_culling=True;pbs=mat.node_tree.nodes.get('Principled BSDF');pbs.inputs['Roughness'].default_value=.72;node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=image;mat.node_tree.links.new(node.outputs['Color'],pbs.inputs['Base Color']);low.data.materials.clear();low.data.materials.append(mat)
for f in low.data.polygons:f.material_index=0;f.use_smooth=True
bpy.data.objects.remove(high,do_unlink=True);mod=low.modifiers.new('Armature','ARMATURE');mod.object=rig;rig.data.pose_position='POSE'
if action:rig.animation_data.action=action
bpy.ops.object.select_all(action='DESELECT');low.select_set(True);rig.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')));bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('CPU_LOD_FINISHED',len(low.data.polygons),count,time.time()-t)
