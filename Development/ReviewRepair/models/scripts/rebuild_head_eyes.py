import bpy,bmesh,math,numpy as np,json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
root=Path(__file__).parents[1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/viktoria_head_matte/viktoria_head_matte.glb'))
body=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=body;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
verts=[v.co.copy() for v in body.data.vertices];bvh=BVHTree.FromPolygons(verts,[list(f.vertices) for f in body.data.polygons])
for sign in [-1,1]:
 cx=sign*.101;cz=.092;rx=.047;rz=.018
 hit=bvh.ray_cast(Vector((cx,-2,cz)),Vector((0,1,0)))[0];print('EYE_CENTER',sign,list(hit))
 points=[];colors=[];faces=[];rows=26;n=80
 samples=[];ys=[]
 for a in np.linspace(0,2*math.pi,48,endpoint=False):
  dx=rx*math.cos(a);dz=rz*math.sin(a)*(abs(math.sin(a))**.35);edge=bvh.ray_cast(Vector((cx+dx,-2,cz+dz)),Vector((0,1,0)))[0]
  if edge is not None:samples.append([1,dx,dz,dx*dx,dx*dz,dz*dz]);ys.append(edge.y)
 coeff=np.linalg.lstsq(np.array(samples),np.array(ys),rcond=None)[0]
 for j in range(rows):
  s=j/(rows-1)
  for i in range(n):
   a=2*math.pi*i/n;dx=rx*math.cos(a);dz=rz*math.sin(a)*(abs(math.sin(a))**.35)
   edge=bvh.ray_cast(Vector((cx+dx,-2,cz+dz)),Vector((0,1,0)))[0]
   if edge is None:edge=hit
   u=dx*s;v=dz*s;y=float(np.dot(coeff,[1,u,v,u*u,u*v,v*v]))-.003-.006*(1-s*s)
   x=cx+dx*s;z=cz+dz*s;points.append((x,y,z))
   iris_r=math.sqrt((x-cx)**2+(z-cz)**2);rad=iris_r/.021
   if rad<.36:col=(.003,.004,.004,1)
   elif rad<.91:
    noise=.5+.5*math.sin(math.atan2(z-cz,x-cx)*37+rad*12);col=(.022+.013*noise,.044+.017*noise,.027+.012*noise,1)
   elif rad<1.04:col=(.015,.026,.021,1)
   else:col=(.32,.31,.28,1)
   if s>.965:col=(.033,.021,.017,1)
   colors.append(col)
 for j in range(rows-1):
  for i in range(n):k=(i+1)%n;faces.append(((j+1)*n+i,(j+1)*n+k,j*n+k,j*n+i))
 mesh=bpy.data.meshes.new('AlmondEye');mesh.from_pydata(points,[],faces);mesh.update();ob=bpy.data.objects.new('RebuiltEye'+str(sign),mesh);bpy.context.collection.objects.link(ob)
 ca=mesh.color_attributes.new(name='EyeColor',type='FLOAT_COLOR',domain='POINT')
 for i,c in enumerate(colors):ca.data[i].color=c
 mat=bpy.data.materials.new('NaturalEye'+str(sign));mat.use_nodes=True;mat.use_backface_culling=True;bs=mat.node_tree.nodes.get('Principled BSDF');vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='EyeColor';mat.node_tree.links.new(vc.outputs['Color'],bs.inputs['Base Color']);bs.inputs['Roughness'].default_value=.32;bs.inputs['Metallic'].default_value=0;mesh.materials.append(mat)
 for f in mesh.polygons:f.use_smooth=True
bm=bmesh.new();bm.from_mesh(body.data)
for v in bm.verts:
 p=v.co
 if p.y<-.23 and ((abs(p.x)-.101)/.047)**2+((p.z-.092)/.021)**2<1.04:p.y+=.018
bm.to_mesh(body.data);bm.free()
out=root/'candidates/viktoria_head_eyes';out.mkdir(exist_ok=True);bpy.ops.export_scene.gltf(filepath=str(out/'viktoria_head_eyes.glb'),export_format='GLB');bpy.ops.wm.save_as_mainfile(filepath=str(out/'viktoria_head_eyes.blend'))



