import bpy,bmesh,numpy as np
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_anatomy_heat'/(name+'.glb')));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=[body.matrix_world@v.co for v in body.data.vertices];tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;w,h=tex.size;px=np.empty(w*h*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(h,w,4);labels=[]
for f in body.data.polygons:
 p=sum((coords[i] for i in f.vertices),Vector())/len(f.vertices);cs=[]
 for li in f.loop_indices:u,v=body.data.uv_layers.active.data[li].uv;cs.append(px[int(v*h)%h,int(u*w)%w,:3])
 r,g,b=np.mean(cs,axis=0);green=g>r and g>b*.98;labels.append(.32<p.z<.81 and (green or abs(p.x)<.14))
cloth=body.copy();cloth.data=body.data.copy();cloth.name='IndependentVestAndShirt';bpy.context.collection.objects.link(cloth)
for ob,keep in [(body,False),(cloth,True)]:
 bm=bmesh.new();bm.from_mesh(ob.data);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[f for f,l in zip(bm.faces,labels) if l!=keep],context='FACES');loose=[v for v in bm.verts if not v.link_faces]
 if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
 bm.to_mesh(ob.data);bm.free()
cloth.vertex_groups.clear();cloth.vertex_groups.new(name='Hips');cloth.vertex_groups.new(name='Chest')
for v in cloth.data.vertices:
 p=cloth.matrix_world@v.co;t=max(0,min(1,(p.z-.43)/.23));cloth.vertex_groups['Hips'].add([v.index],1-t,'REPLACE');cloth.vertex_groups['Chest'].add([v.index],t,'REPLACE')
rig.animation_data.action=action;bpy.ops.object.select_all(action='DESELECT');body.select_set(True);cloth.select_set(True);rig.select_set(True);out=root/'candidates/cat_separate_cloth';out.mkdir(exist_ok=True);bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
