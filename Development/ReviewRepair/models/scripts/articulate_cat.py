import bpy,bmesh,numpy as np,math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_cloth'/(name+'.glb')));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=[body.matrix_world@v.co for v in body.data.vertices];tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;w,h=tex.size;px=np.empty(w*h*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(h,w,4);parts={};labels=[]
for f in body.data.polygons:
 p=sum((coords[i] for i in f.vertices),Vector())/len(f.vertices);c=np.mean([px[int(body.data.uv_layers.active.data[li].uv.y*h)%h,int(body.data.uv_layers.active.data[li].uv.x*w)%w,:3] for li in f.loop_indices],axis=0);r,g,b=c;x=abs(p.x);label=None
 if x>.205 and .31<p.z<.80 and p.y<.10 and not(g>r*1.08 and g>b*1.03) and (c.mean()>.24 or p.z>.56):
  side='Left' if p.x>0 else 'Right';label=side+('UpperArm' if x<.342 else 'LowerArm' if x<.435 else 'Hand')
 labels.append(label)
for label in sorted(set(labels)-{None}):
 ob=body.copy();ob.data=body.data.copy();bpy.context.collection.objects.link(ob);ob.name='Articulated_'+label
 bm=bmesh.new();bm.from_mesh(ob.data);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[f for f,l in zip(bm.faces,labels) if l!=label],context='FACES');bm.to_mesh(ob.data);bm.free()
 for vg in list(ob.vertex_groups):ob.vertex_groups.remove(vg)
 ob.vertex_groups.new(name=label).add(list(range(len(ob.data.vertices))),1,'REPLACE');parts[label]=ob
bm=bmesh.new();bm.from_mesh(body.data);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[f for f,l in zip(bm.faces,labels) if l],context='FACES');bm.to_mesh(body.data);bm.free()
# Collar and outer armholes follow the clavicle, avoiding a disconnected shoulder.
for vertex in body.data.vertices:
 p=body.matrix_world@vertex.co;x=abs(p.x)
 if .11<x<.28 and .64<p.z<.82 and p.y<.12:
  a=max(0,min(1,(x-.11)/.10))*max(0,min(1,(p.z-.64)/.08));side='Left' if p.x>0 else 'Right'
  old={body.vertex_groups[g.group].name:g.weight for g in vertex.groups}
  for vg in list(vertex.groups):body.vertex_groups[vg.group].remove([vertex.index])
  for n,ww in old.items():
   if ww*(1-a)>1e-5:body.vertex_groups[n].add([vertex.index],ww*(1-a),'REPLACE')
  body.vertex_groups[side+'Shoulder'].add([vertex.index],a,'REPLACE')
fur=bpy.data.materials.new('FurJoint');fur.use_nodes=True;p=fur.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(.24,.23,.20,1);p.inputs['Roughness'].default_value=.85
for side in ['Left','Right']:
 for joint,r in [('LowerArm',.062),('Hand',.045)]:
  bone=rig.data.bones[side+joint];center=rig.matrix_world@bone.head_local;bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=16,radius=r,location=center);ob=bpy.context.object;ob.name=side+joint+'Joint';bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);ob.data.materials.append(fur)
  for f in ob.data.polygons:f.use_smooth=True
  ob.vertex_groups.new(name=side+joint).add(list(range(len(ob.data.vertices))),1,'REPLACE');mod=ob.modifiers.new('Armature','ARMATURE');mod.object=rig;parts[ob.name]=ob
rig.animation_data.action=action;out=root/'candidates/cat_articulated';out.mkdir(exist_ok=True);bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
for ob in parts.values():ob.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('ARTICULATED_CAT',len(parts))
