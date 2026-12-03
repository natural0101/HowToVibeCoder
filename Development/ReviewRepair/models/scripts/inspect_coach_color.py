import bpy,numpy as np,json
from pathlib import Path
src=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Floor2_Characters\f2_employee_resource_coach.glb')
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(src));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());p=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);h=p[:,2].max()-p[:,2].min();p/=h
tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;w,hh=tex.size;px=np.empty(w*hh*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(hh,w,4);cols=np.zeros((len(p),3));ct=np.zeros(len(p))
for loop,uv in zip(body.data.loops,body.data.uv_layers.active.data):cols[loop.vertex_index]+=px[int(uv.uv.y*hh)%hh,int(uv.uv.x*w)%w,:3];ct[loop.vertex_index]+=1
cols/=np.maximum(1,ct)[:,None]
for z in np.arange(.86,.97,.005):
 mask=(p[:,2]>z)&(p[:,2]<z+.005)&(p[:,1]<0)&(abs(p[:,0])>.01)&(abs(p[:,0])<.045)&(abs(cols[:,0]-cols[:,1])<.08)&(cols[:,0]>.2)
 if mask.sum():print('GRAY',round(z,3),int(mask.sum()),p[mask].min(0).tolist(),p[mask].max(0).tolist(),cols[mask].mean(0).tolist())
mask=(p[:,2]>.85)&(p[:,1]<-.025)&(abs(p[:,0])>.01)&(abs(p[:,0])<.035)&(cols.min(1)>.65)
print('WHITE',p[mask].tolist())
print('H',h)
