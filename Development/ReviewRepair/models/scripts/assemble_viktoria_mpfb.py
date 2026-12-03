import bpy,bmesh,sys,numpy as np,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f4_hr_viktoria';master=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters')/(name+'.glb')
lod='--lod' in sys.argv
if lod:master=root/'candidates/native_lod/f4_hr_viktoria_lod1.glb'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(master));rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();bm=bmesh.new();bm.from_mesh(body.data);remove=[]
tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;tw,th=tex.size;pixels=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4);uv=bm.loops.layers.uv.active
for f in bm.faces:
 p=body.matrix_world@f.calc_center_median();cs=[]
 for l in f.loops:u,v=l[uv].uv;cs.append(pixels[int(v*th)%th,int(u*tw)%tw,:3])
 r,g,b=np.mean(cs,axis=0);skin=r>.25 and r>b*1.15
 if p.z>1.54 or (p.z>1.49 and abs(p.x)<.080 and skin):remove.append(f)
bmesh.ops.delete(bm,geom=remove,context='FACES');bm.to_mesh(body.data);bm.free()
before=set(bpy.context.scene.objects);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/viktoria_mpfb/viktoria_mpfb.glb'));parts=[o for o in bpy.context.scene.objects if o not in before and o.type=='MESH'];head=next(o for o in parts if o.name.startswith('viktoria_HeadSkin'))
# Cut off generated white bust flange; new neck seats inside existing collar.
bpy.context.view_layer.objects.active=head;bpy.ops.object.select_all(action='DESELECT');head.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bm=bmesh.new();bm.from_mesh(head.data);res=bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,plane_co=(0,0,-.34),plane_no=(0,0,1),clear_inner=True,clear_outer=False)
edges=[e for e in bm.edges if e.is_boundary and all(abs(v.co.z+.34)<.0001 for v in e.verts)];ex=bmesh.ops.extrude_edge_only(bm,edges=edges)
for v in ex['geom']:
 if isinstance(v,bmesh.types.BMVert):v.co.z=-.52
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(head.data);bm.free();rm=edges
for ob in parts:
 bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 for v in ob.data.vertices:
  v.co=Vector((v.co.x*.35,v.co.y*.27+.015,v.co.z*.35+1.60))
  if ob==head and v.co.z<1.54:
   t=max(0,min(1,(1.54-v.co.z)/.075));v.co.x*=1-.60*t;v.co.y=.015+(v.co.y-.015)*(1-.78*t)
 ob.vertex_groups.clear();neck=ob.vertex_groups.new(name='Neck');hg=ob.vertex_groups.new(name='Head')
 for v in ob.data.vertices:
  t=max(0,min(1,(v.co.z-1.49)/.05));t=t*t*(3-2*t);neck.add([v.index],1-t,'REPLACE');hg.add([v.index],t,'REPLACE')
 mod=ob.modifiers.new('HeadRig','ARMATURE');mod.object=rig;ob.parent=rig
 for f in ob.data.polygons:f.use_smooth=True
# Eliminate isolated source vertices; keep all UV loops.
for ob in [body]+parts:
 bm=bmesh.new();bm.from_mesh(ob.data);loose=[v for v in bm.verts if not v.link_faces]
 if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
 bm.to_mesh(ob.data);bm.free()
 for mat in ob.data.materials:mat.use_backface_culling=True
if lod:
 for ob in parts:
  bpy.context.view_layer.objects.active=ob;mod=ob.modifiers.new('HeadLOD','DECIMATE');tris=sum(len(f.vertices)-2 for f in ob.data.polygons);mod.ratio=min(1,(7500 if ob==head else 700)/tris);bpy.ops.object.modifier_apply(modifier=mod.name)
for im in bpy.data.images:
 if im.name not in {'Render Result','Viewer Node'} and max(im.size)>(1024 if lod else 2048):im.scale(1024 if lod else 2048,1024 if lod else 2048);im.pack()
rig.animation_data.action=action;bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
for ob in parts:ob.select_set(True)
name=name+('_lod1' if lod else '');out=root/('candidates/viktoria_mpfb_lod' if lod else 'candidates/viktoria_mpfb_assembled');out.mkdir(exist_ok=True);bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')));bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('HEAD_ASSEMBLED',len(remove),len(rm))




