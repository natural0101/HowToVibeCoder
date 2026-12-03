import bpy,bmesh,numpy as np,math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_green_full'/(name+'.glb')))
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.context.view_layer.update();coords=[body.matrix_world@v.co for v in body.data.vertices]
pbs=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED');tex=pbs.inputs['Base Color'].links[0].from_node.image;w,h=tex.size;pixels=np.empty(w*h*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(h,w,4)
remove=[]
for f in body.data.polygons:
 c=sum((coords[i] for i in f.vertices),Vector())/len(f.vertices);cols=[]
 for li in f.loop_indices:
  uv=body.data.uv_layers.active.data[li].uv;cols.append(pixels[int(uv.y*h)%h,int(uv.x*w)%w,:3])
 r,g,b=np.mean(cols,axis=0)
 if .15<abs(c.x)<.36 and .60<c.z<.80 and not (g>r*1.08 and g>b*1.03):remove.append(f.index)
bm=bmesh.new();bm.from_mesh(body.data);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[bm.faces[i] for i in remove],context='FACES');bm.to_mesh(body.data);bm.free()
material=bpy.data.materials.new('CreamCottonSleeves');material.use_nodes=True;material.use_backface_culling=True;p=material.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(.69,.64,.50,1);p.inputs['Roughness'].default_value=.86
parts=[]
for side in ['Left','Right']:
 b=rig.data.bones[side+'UpperArm'];start=rig.matrix_world@b.head_local;end=rig.matrix_world@b.tail_local;axis=(end-start).normalized();u=axis.cross(Vector((0,1,0))).normalized();v=axis.cross(u).normalized()
 verts=[];faces=[];rows=12;around=40
 for j in range(rows):
  t=j/(rows-1);center=start+axis*(-.03+.14*t);radius=.079-.011*t
  for i in range(around):
   a=math.tau*i/around;pt=center+radius*(math.cos(a)*u+math.sin(a)*v);verts.append(tuple(pt))
 for j in range(rows-1):
  for i in range(around):n=(i+1)%around;a=j*around+i;bb=j*around+n;faces.append((a,bb,bb+around,a+around))
 mesh=bpy.data.meshes.new(side+'Sleeve');mesh.from_pydata(verts,[],faces);mesh.update();bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free();ob=bpy.data.objects.new(side+'Sleeve',mesh);bpy.context.collection.objects.link(ob);ob.data.materials.append(material)
 for f in mesh.polygons:f.use_smooth=True
 for n in ['Chest',side+'Shoulder',side+'UpperArm']:ob.vertex_groups.new(name=n)
 for i in range(len(verts)):
  t=(i//around)/(rows-1);a=min(1,t*3);ob.vertex_groups['Chest'].add([i],(1-a)*.5,'REPLACE');ob.vertex_groups[side+'Shoulder'].add([i],(1-a)*.5,'REPLACE');ob.vertex_groups[side+'UpperArm'].add([i],a,'REPLACE')
 mod=ob.modifiers.new('SleeveSkin','ARMATURE');mod.object=rig;parts.append(ob)
rig.animation_data.action=action
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
for ob in parts:ob.select_set(True)
out=root/'candidates/cat_sleeves_anatomy';out.mkdir(exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('REBUILT_SLEEVES',len(remove))

