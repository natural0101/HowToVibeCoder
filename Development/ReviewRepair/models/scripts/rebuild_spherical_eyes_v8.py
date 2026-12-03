import bpy,bmesh,math,numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
root=Path(__file__).parents[1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/viktoria_head_matte/viktoria_head_matte.glb'));body=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=body;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bvh=BVHTree.FromPolygons([v.co.copy() for v in body.data.vertices],[list(f.vertices) for f in body.data.polygons]);tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;tw,th=tex.size;pixels=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4)
def sample_skin(x,z):
 hit,_,fi,_=bvh.ray_cast(Vector((x,-2,z)),Vector((0,1,0)))
 f=body.data.polygons[fi];cols=[]
 for li in f.loop_indices:u,v=body.data.uv_layers.active.data[li].uv;cols.append(pixels[int(v*th)%th,int(u*tw)%tw,:3])
 return np.power(np.mean(cols,axis=0),2.2)
def material(name,color,rough):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=rough;bs.inputs['Specular IOR Level'].default_value=.16;return m
white=material('WarmSclera',(.42,.40,.36),.53);iris=material('GreyBrownIris',(.055,.042,.030),.58);limbal=material('IrisOuterRing',(.022,.019,.016),.6);pupil=material('SinglePupil',(.0015,.0013,.0012),.55);lash=material('NaturalLash',(.035,.019,.013),.72)
for sign in [-1,1]:
 cx=sign*.101;center=Vector((cx,-.245,.092));r=.046;skin=sample_skin(cx,.026);skinmat=material('SkinEyelids'+str(sign),skin,.64);print('EYELID_SKIN',sign,skin.tolist())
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
bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0015);print('WELDED_BODY',len(bm.verts));rm=[]
for f in bm.faces:
 p=f.calc_center_median()
 if p.y<-.15 and ((abs(p.x)-.101)/.060)**2+((p.z-.092)/.034)**2<1:rm.append(f)
bmesh.ops.delete(bm,geom=rm,context='FACES');cl=bm.loops.layers.float_color.new('LidColor');uv=bm.loops.layers.uv.active
lidmat=material('IntegratedSkinEyelids',(1,1,1),.64);bs=lidmat.node_tree.nodes.get('Principled BSDF');vc=lidmat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='LidColor';lidmat.node_tree.links.new(vc.outputs['Color'],bs.inputs['Base Color']);body.data.materials.append(lidmat);mi=len(body.data.materials)-1
for sign in [-1,1]:
 cx=sign*.101;skin=sample_skin(cx,.026)
 boundary=[v for v in bm.verts if v.co.y<-.15 and abs(v.co.x-cx)<.08 and .04<v.co.z<.15 and any(e.is_boundary for e in v.link_edges)]
 candidates=set(boundary);components=[]
 while candidates:
  seed=candidates.pop();component={seed};stack=[seed]
  while stack:
   v=stack.pop()
   for e in v.link_edges:
    if not e.is_boundary:continue
    q=e.other_vert(v)
    if q in candidates:candidates.remove(q);component.add(q);stack.append(q)
  components.append(component)
 component=max(components,key=len);first=next(iter(component));boundary=[first];previous=None;current=first
 while True:
  opts=[e.other_vert(current) for e in current.link_edges if e.is_boundary and e.other_vert(current) in component and e.other_vert(current)!=previous]
  nxt=next((v for v in opts if v not in boundary),None)
  if nxt is None:break
  boundary.append(nxt);previous,current=current,nxt
 print('LID_COMPONENTS',sign,[(len(c),[round(min(v.co[i] for v in c),4) for i in range(3)],[round(max(v.co[i] for v in c),4) for i in range(3)]) for c in components],'ORDERED',len(boundary));count=len(boundary);colors={};rows=[boundary]
 for v in boundary:
  cs=[]
  for l in v.link_loops:
   u,vv=l[uv].uv;cs.append(pixels[int(vv*th)%th,int(u*tw)%tw,:3])
  colors[v]=(*np.power(np.mean(cs,axis=0),2.2),1)
 for t in [.45,.85,.98,1.0]:
  row=[]
  for ov in boundary:
   p=ov.co;a=math.atan2((p.z-.092)/.034,(p.x-cx)/.060);dx=.043*math.cos(a);dz=.0145*math.sin(a)-.002;inner=Vector((cx+dx,-.245-math.sqrt(max(.00001,.046**2-dx**2-dz**2))-.0015,.092+dz));co=p.lerp(inner,t);co.y-=.001*math.sin(math.pi*t);v=bm.verts.new(co);row.append(v)
   col=np.array(colors[ov][:3])*(1-t)+skin*.94*t
   if t==1.0 and math.sin(a)>0:col=np.array([.055,.028,.019])
   colors[v]=(*col,1)
  rows.append(row)
 for j in range(len(rows)-1):
  for i in range(count):
   k=(i+1)%count;f=bm.faces.new((rows[j][i],rows[j][k],rows[j+1][k],rows[j+1][i]));f.material_index=mi;f.smooth=True
   for l in f.loops:l[cl]=colors[l.vert]
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free()
out=root/'candidates/viktoria_spherical_eyes';out.mkdir(exist_ok=True);bpy.ops.export_scene.gltf(filepath=str(out/'viktoria_spherical_eyes.glb'),export_format='GLB');bpy.ops.wm.save_as_mainfile(filepath=str(out/'viktoria_spherical_eyes.blend'))




