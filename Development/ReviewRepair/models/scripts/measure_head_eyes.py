import bpy,numpy as np,json
from pathlib import Path
root=Path(__file__).parents[1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/viktoria_head_matte/viktoria_head_matte.glb'));body=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=body;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
t=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;w,h=t.size;px=np.empty(w*h*4,dtype=np.float32);t.pixels.foreach_get(px);px=px.reshape(h,w,4);samples=[]
for f in body.data.polygons:
 p=np.mean([v.co[:] for v in [body.data.vertices[i] for i in f.vertices]],axis=0)
 if .02<p[0]<.20 and -.015<p[2]<.17 and p[1]<-.23:
  c=np.mean([px[int(body.data.uv_layers.active.data[li].uv.y*h)%h,int(body.data.uv_layers.active.data[li].uv.x*w)%w,:3] for li in f.loop_indices],axis=0);samples.append([*p,*c])
a=np.array(samples)
for z in np.arange(.025,.16,.012):
 q=a[(abs(a[:,2]-z)<.006)&(a[:,3]<.37)];print('DARKROW',round(float(z),3),'xrange',np.percentile(q[:,0],[5,50,95]).tolist() if len(q) else [])
np.save(str(root/'head_eye_samples.npy'),a)
