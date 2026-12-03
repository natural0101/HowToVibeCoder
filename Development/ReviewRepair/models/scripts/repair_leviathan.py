import bpy,bmesh,math,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f3_boss_leviathan';out=root/'candidates'/name;out.mkdir(exist_ok=True)
src=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Floor3_Characters')/(name+'.glb')
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(src))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action
rig.animation_data.action=None
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.context.view_layer.update()
def mat(name,color,metal,rough):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough;return m
steel=mat('BearingSteel',(.035,.04,.045),.8,.4);capmat=mat('BearingCap',(.065,.07,.075),.8,.38)
changed=[]
for old in list(bpy.context.scene.objects):
 if old.type!='MESH' or 'Bearing' not in old.name:continue
 coords=[old.matrix_world@v.co for v in old.data.vertices];center=sum(coords,Vector())/len(coords);r=max(old.dimensions)/2
 first=old.data.vertices[0];bone=old.vertex_groups[max(first.groups,key=lambda g:g.weight).group].name;oname=old.name
 parts=[]
 for label,rad,depth,offset,ma in [('Housing',r,r*.86,0,steel),('Cap',r*.68,r*.14,-r*.49,capmat),('Bolt',r*.23,r*.08,-r*.59,steel)]:
  bpy.ops.mesh.primitive_cylinder_add(vertices=6 if label=='Bolt' else 32,radius=rad,depth=depth,location=center+Vector((0,offset,0)),rotation=(math.pi/2,0,0));ob=bpy.context.object;ob.name=label;ob.data.materials.append(ma)
  bevel=ob.modifiers.new('MachinedEdge','BEVEL');bevel.width=r*.08;bevel.segments=3;bpy.ops.object.modifier_apply(modifier=bevel.name)
  for f in ob.data.polygons:f.use_smooth=True
  normal=ob.modifiers.new('FaceNormals','WEIGHTED_NORMAL');normal.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=normal.name)
  parts.append(ob)
 bpy.ops.object.select_all(action='DESELECT')
 for ob in parts:ob.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();ob=parts[0]
 ob.vertex_groups.new(name=bone).add(list(range(len(ob.data.vertices))),1,'REPLACE');mod=ob.modifiers.new('JointSkin','ARMATURE');mod.object=rig
 bpy.data.objects.remove(old,do_unlink=True);ob.name=oname;changed.append({'name':oname,'bone':bone,'center':list(center)})
invalid=0
for ob in bpy.context.scene.objects:
 if ob.type!='MESH' or not ob.visible_get():continue
 bm=bmesh.new();bm.from_mesh(ob.data);bad=[e for e in bm.edges if not e.is_manifold and not e.is_boundary]
 invalid+=len(bad)
 if bad:bmesh.ops.split_edges(bm,edges=bad)
 bm.to_mesh(ob.data);bm.free()
 for m in ob.data.materials:
  if m:m.use_backface_culling=True
for img in bpy.data.images:
 if img.name not in {'Render Result','Viewer Node'} and max(img.size)>2048:img.scale(2048,2048);img.pack()
rig.animation_data.action=action
bpy.ops.object.select_all(action='DESELECT')
for ob in bpy.context.scene.objects:
 if ob.type=='ARMATURE' or ob.type=='MESH' and ob.visible_get():ob.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
(out/'repair_metrics.json').write_text(json.dumps({'replaced_bearings':changed,'split_nonmanifold':invalid},indent=2));print('LEVIATHAN_REPAIR',len(changed),invalid)
