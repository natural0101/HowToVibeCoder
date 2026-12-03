import bpy,bmesh,sys,json,math
from pathlib import Path
from mathutils.kdtree import KDTree
from collections import defaultdict
src,out_path=sys.argv[sys.argv.index('--')+1:];out=Path(out_path);out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
if Path(src).suffix=='.blend':bpy.ops.wm.open_mainfile(filepath=src)
else:bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get())
action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();h=body.dimensions.z
original=[{body.vertex_groups[g.group].name:g.weight for g in v.groups} for v in body.data.vertices]
proxy=body.copy();proxy.data=body.data.copy();bpy.context.collection.objects.link(proxy);proxy.name='WeightingProxy';original_world=body.matrix_world.copy();proxy.parent=None;proxy.matrix_world=original_world
proxy.modifiers.clear();proxy.vertex_groups.clear()
bpy.ops.object.select_all(action='DESELECT');proxy.select_set(True);bpy.context.view_layer.objects.active=proxy
proxy.data.remesh_voxel_size=h*.006
bpy.ops.object.voxel_remesh()
bm=bmesh.new();bm.from_mesh(proxy.data)
remaining=set(bm.verts);islands=[]
while remaining:
 seed=remaining.pop();part={seed};stack=[seed]
 while stack:
  v=stack.pop()
  for edge in v.link_edges:
   other=edge.other_vert(v)
   if other in remaining:remaining.remove(other);part.add(other);stack.append(other)
 islands.append(part)
main=max(islands,key=len);discard=[v for part in islands if part is not main for v in part]
if discard:bmesh.ops.delete(bm,geom=discard,context='VERTS')
bm.to_mesh(proxy.data);bm.free()
print('PROXY_ISLANDS',len(islands),'REMOVED',len(discard))
if rig.data.bones.get('Root'):rig.data.bones['Root'].use_deform=False
smooth=proxy.modifiers.new('ProxySmooth','SMOOTH');smooth.factor=1;smooth.iterations=4;bpy.ops.object.modifier_apply(modifier=smooth.name)
bpy.ops.object.select_all(action='DESELECT');proxy.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
kd=KDTree(len(proxy.data.vertices))
for v in proxy.data.vertices:kd.insert(proxy.matrix_world@v.co,v.index)
kd.balance()
body.vertex_groups.clear()
groups={g.name:body.vertex_groups.new(name=g.name) for g in proxy.vertex_groups}
hipz=(rig.matrix_world@rig.data.bones['Hips'].head_local).z
for v in body.data.vertices:
 p=body.matrix_world@v.co
 values=defaultdict(float);total=0
 for _,i,d in kd.find_n(p,24):
  f=1/(d*d+(h*.006)**2);total+=f
  for g in proxy.data.vertices[i].groups:values[proxy.vertex_groups[g.group].name]+=g.weight*f
 values={n:w/total for n,w in values.items()}
 # Preserve proven original leg and head articulation, blend at waist.
 if p.z<hipz+h*.03 and 'cat_teamlead' not in out.stem and original[v.index]:
  t=max(0,min(1,(p.z-(hipz-h*.03))/(h*.06)));values={n:w*t for n,w in values.items()}
  for n,w in original[v.index].items():values[n]=values.get(n,0)+w*(1-t)
 if p.z>h*.845 and original[v.index]:values=original[v.index]
 top=sorted(values.items(),key=lambda kv:kv[1],reverse=True)[:4];total=sum(w for _,w in top)
 if total<=0:raise RuntimeError('Unweighted heat sample at '+str(tuple(p)))
 for n,w in top:
  if n not in groups:groups[n]=body.vertex_groups.new(name=n)
  groups[n].add([v.index],w/total,'REPLACE')
bpy.data.objects.remove(proxy,do_unlink=True)
if not any(m.type=='ARMATURE' for m in body.modifiers):
 mod=body.modifiers.new('Armature','ARMATURE');mod.object=rig
for img in bpy.data.images:
 if img.name not in {'Render Result','Viewer Node'} and max(img.size)>2048:img.scale(2048,2048);img.pack()
for m in body.data.materials:m.use_backface_culling=True
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
if action:rig.animation_data.action=action
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')))
bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('REHEAT_COMPLETE',out)
