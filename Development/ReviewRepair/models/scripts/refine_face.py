import bpy,sys,math,json,numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
src,out_path,ez,ex,er=sys.argv[sys.argv.index('--')+1:];ez=float(ez);ex=float(ex);er=float(er);out=Path(out_path);out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=src)
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);h=coords[:,2].max()-coords[:,2].min()
bvh=BVHTree.FromPolygons([Vector(p) for p in coords],[list(p.vertices) for p in body.data.polygons])
parts=[]
def mat(name,color,rough):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Roughness'].default_value=rough;return m
white=mat('NaturalSclera',(.73,.73,.68),.3);iris=mat('HazelIris',(.025,.055,.045),.28);pupil=mat('DarkPupil',(.001,.001,.001),.24);liner=mat('UpperLid',(.028,.018,.015),.75)
placements=[]
for sign in [-1,1]:
 x=sign*ex*h;z=ez*h;hit,_,_,_=bvh.ray_cast(Vector((x,-h,z)),Vector((0,1,0)))
 if hit is None:raise RuntimeError('No face hit')
 r=er*h;center=hit+Vector((0,r*.65,0));placements.append(list(hit))
 for name,offset,scale,material in [('Sclera',0,(r,r,r*.55),white),('Iris',-r*.93,(r*.43,r*.12,r*.43),iris),('Pupil',-r*1.04,(r*.20,r*.06,r*.23),pupil)]:
  bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,location=center+Vector((0,offset,0)))
  ob=bpy.context.object;ob.name=name+str(sign);ob.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);ob.data.materials.append(material)
  for f in ob.data.polygons:f.use_smooth=True
  ob.vertex_groups.new(name='Head').add(list(range(len(ob.data.vertices))),1,'REPLACE');mod=ob.modifiers.new('EyeSkin','ARMATURE');mod.object=rig;parts.append(ob)
 # Thin upper eyelid restores an almond outline over the symmetric eyeball.
 cu=bpy.data.curves.new('UpperLidCurve','CURVE');cu.dimensions='3D';cu.resolution_u=1;cu.bevel_depth=h*.00036;cu.bevel_resolution=2;sp=cu.splines.new('POLY');sp.points.add(24)
 for i,pt in enumerate(sp.points):
  a=math.pi*i/24;dx=math.cos(a)*r*.90;dz=math.sin(a)*r*.42
  yy=center.y-r*math.sqrt(max(.02,1-(dx/r)**2-(dz/(r*.55))**2))-h*.0004
  pt.co=(center.x+dx,yy,center.z+dz,1)
 ob=bpy.data.objects.new('UpperEyelid',cu);bpy.context.collection.objects.link(ob);ob.data.materials.append(liner);bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob;bpy.ops.object.convert(target='MESH');ob=bpy.context.object
 ob.vertex_groups.new(name='Head').add(list(range(len(ob.data.vertices))),1,'REPLACE');mod=ob.modifiers.new('EyelidSkin','ARMATURE');mod.object=rig;parts.append(ob)
# Material-space under-eye cleanup: UV raster uses world-coordinate ellipses,
# leaves eyelid line/iris and eyebrow untouched, blends into sampled cheek skin.
material=body.data.materials[0];pbs=next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED');tex=pbs.inputs['Base Color'].links[0].from_node.image
if max(tex.size)>2048:tex.scale(2048,2048)
w,hh=tex.size;pixels=np.empty(w*hh*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(hh,w,4);samples=[]
uvs=body.data.uv_layers.active.data
for f in body.data.polygons:
 p=coords[list(f.vertices)].mean(axis=0)/h
 if ez-.045<p[2]<ez-.025 and .012<abs(p[0])<.035 and p[1]<-.015:
  for li in f.loop_indices:
   u,v=uvs[li].uv;c=pixels[int(v*hh)%hh,int(u*w)%w,:3]
   if c[0]>.25 and c[0]>c[2]*1.05:samples.append(c.copy())
skin=np.percentile(np.array(samples),85,axis=0) if samples else np.array([.76,.59,.51]);changed=0
for f in body.data.polygons:
 if len(f.vertices)!=3:continue
 ps=coords[list(f.vertices)]/h
 if ps[:,2].max()<ez-.018 or ps[:,2].min()>ez+.010 or ps[:,1].min()>-.01:continue
 uv=np.array([uvs[li].uv[:] for li in f.loop_indices])*[w,hh];lo=np.maximum(0,np.floor(uv.min(axis=0)).astype(int));hi=np.minimum([w-1,hh-1],np.ceil(uv.max(axis=0)).astype(int))
 if np.any(hi<lo):continue
 xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5);q=np.stack([xx.ravel(),yy.ravel()],axis=1)
 a,b,c=uv;det=np.cross(b-a,c-a)
 if abs(det)<1e-8:continue
 wb=((q[:,0]-a[0])*(c[1]-a[1])-(q[:,1]-a[1])*(c[0]-a[0]))/det;wc=((b[0]-a[0])*(q[:,1]-a[1])-(b[1]-a[1])*(q[:,0]-a[0]))/det;wa=1-wb-wc
 inside=(wa>=-.02)&(wb>=-.02)&(wc>=-.02);world=wa[:,None]*ps[0]+wb[:,None]*ps[1]+wc[:,None]*ps[2]
 ellipse=((np.abs(world[:,0])-ex)/.016)**2+((world[:,2]-(ez-.003))/.012)**2
 mask=np.clip((1-ellipse)*3,0,1)*inside*(world[:,1]<-.01)
 inds=np.flatnonzero(mask>0)
 if not len(inds):continue
 px=np.floor(q[inds,0]).astype(int);py=np.floor(q[inds,1]).astype(int);old=pixels[py,px,:3]
 darkness=np.clip((skin.mean()*.92-old.mean(axis=1))/(skin.mean()*.45),0,1)
 amt=(mask[inds]*darkness*.90)[:,None];pixels[py,px,:3]=old*(1-amt)+skin*amt;changed+=int(np.sum(amt>0))
tex.pixels.foreach_set(pixels.ravel());tex.update();tex.pack()
for img in bpy.data.images:
 if img.name not in {'Render Result','Viewer Node'} and max(img.size)>2048:img.scale(2048,2048);img.pack()
for m in body.data.materials:m.use_backface_culling=True
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
for ob in parts:ob.select_set(True)
if action:rig.animation_data.action=action
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')))
bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('FACE_REPAIR',json.dumps({'eyes':placements,'skin_sample':skin.tolist(),'painted_uv_texels':changed}))

