import bpy,bmesh,math,numpy as np
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/viktoria_head_matte/viktoria_head_matte.glb'));body=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=body;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
# Remove only the original eye surfaces, retaining the modeled eyelids.
bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000003);remove=[]
for f in bm.faces:
 p=f.calc_center_median()
 if p.y<-.23 and ((abs(p.x)-.101)/.043)**2+((p.z-.090)/.0145)**2<1:remove.append(f)
bmesh.ops.delete(bm,geom=remove,context='FACES')
for sign in [-1,1]:
 cx=sign*.101;candidates={v for v in bm.verts if v.co.y<-.15 and abs(v.co.x-cx)<.07 and .05<v.co.z<.14 and any(e.is_boundary for e in v.link_edges)};components=[]
 while candidates:
  seed=candidates.pop();component={seed};stack=[seed]
  while stack:
   v=stack.pop()
   for e in v.link_edges:
    if not e.is_boundary:continue
    q=e.other_vert(v)
    if q in candidates:candidates.remove(q);component.add(q);stack.append(q)
  components.append(component)
 exterior=min((c for c in components if len(c)>3),key=lambda c:min(v.co.y for v in c))
 print('EXTERIOR_RIM',sign,len(exterior))
 for v in exterior:
  p=v.co;dx=p.x-cx;dz=p.z-.090;a=math.atan2(dz/.0145,dx/.043);dx=.043*math.cos(a);dz=.0145*math.sin(a);p.x=cx+dx;p.z=.090+dz;p.y=-.245-math.sqrt(max(.00001,.046**2-dx**2-(dz-.002)**2))-.0015
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free()
def material(name,color,rough):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=rough;bs.inputs['Specular IOR Level'].default_value=.16;return m
white=material('WarmSclera',(.50,.47,.41),.53);iris=material('GreyBrownIris',(.055,.042,.030),.58);limbal=material('IrisOuterRing',(.022,.019,.016),.6);pupil=material('SinglePupil',(.0015,.0013,.0012),.55)
lidmat=material('SoftBrownUpperLid',(.038,.018,.012),.8);body.data.materials.append(lidmat);mi=len(body.data.materials)-1
tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;tw,th=tex.size;px=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(th,tw,4);bm=bmesh.new();bm.from_mesh(body.data);uv=bm.loops.layers.uv.active;lidfaces=[]
for f in bm.faces:
 p=f.calc_center_median()
 if p.y>-.22 or ((abs(p.x)-.101)/.056)**2+((p.z-.092)/.026)**2>1:continue
 cs=[]
 for l in f.loops:u,v=l[uv].uv;cs.append(px[int(v*th)%th,int(u*tw)%tw,:3])
 c=np.mean(cs,axis=0)
 if c.max()-c.min()<.12 and c.mean()<.42:f.material_index=mi;lidfaces.append(f)
edges=list({e for f in lidfaces for e in f.edges});bmesh.ops.subdivide_edges(bm,edges=edges,cuts=2,use_grid_fill=True,smooth=.3)
for f in bm.faces:f.smooth=True
bm.to_mesh(body.data);bm.free()
for sign in [-1,1]:
 center=Vector((sign*.101,-.245,.092));r=.046
 bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=32,radius=r,location=center);ob=bpy.context.object;ob.name='Sclera'+str(sign);ob.data.materials.append(white)
 for f in ob.data.polygons:f.use_smooth=True
 for name,radius,rad,mat in [('Iris',r+.00035,.021,iris),('Pupil',r+.0007,.0082,pupil)]:
  verts=[tuple(center+Vector((0,-radius,0)))];faces=[];rows=12;n=64;angle=math.asin(rad/radius)
  for j in range(1,rows+1):
   t=angle*j/rows
   for i in range(n):
    a=math.tau*i/n;verts.append(tuple(center+Vector((radius*math.sin(t)*math.cos(a),-radius*math.cos(t),radius*math.sin(t)*math.sin(a)))))
  for i in range(n):faces.append((0,1+i,1+(i+1)%n))
  for j in range(rows-1):
   for i in range(n):a=1+j*n+i;b=1+j*n+(i+1)%n;faces.append((a,a+n,b+n,b))
  me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();ob=bpy.data.objects.new(name+str(sign),me);bpy.context.collection.objects.link(ob);me.materials.append(mat)
  if name=='Iris':me.materials.append(limbal)
  for f in me.polygons:
   f.use_smooth=True
   if name=='Iris' and f.index>=n+(rows-2)*n:f.material_index=1
out=root/'candidates/viktoria_spherical_eyes';out.mkdir(exist_ok=True);bpy.ops.wm.save_as_mainfile(filepath=str(out/'viktoria_spherical_eyes.blend'));bpy.ops.export_scene.gltf(filepath=str(out/'viktoria_spherical_eyes.glb'),export_format='GLB');print('EYE_SURFACE_REMOVED',len(remove))



