import bpy,numpy as np,json
from mathutils.kdtree import KDTree
from pathlib import Path
root=Path(__file__).parents[1];name='f2_employee_resource_coach';src=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Floor2_Characters')/(name+'.glb')
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(src));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);height=coords[:,2].max()-coords[:,2].min();coords/=height
tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;tex.scale(2048,2048);w,hh=tex.size;pixels=np.empty(w*hh*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(hh,w,4);uvs=body.data.uv_layers.active.data
samples=[];sample_positions=[]
for loop,uv in zip(body.data.loops,uvs):
 p=coords[loop.vertex_index];c=pixels[int(uv.uv.y*hh)%hh,int(uv.uv.x*w)%w,:3]
 if .868<p[2]<.89 and .012<abs(p[0])<.035 and p[1]<-.025 and c[0]>c[1]*1.65 and c[0]>c[2]*2 and c[0]>.4:samples.append(c.copy());sample_positions.append(p.copy())
skin=np.median(samples,axis=0);changed=0;kd=KDTree(len(samples))
for i,p in enumerate(sample_positions):kd.insert(p,i)
kd.balance()
for f in body.data.polygons:
 if len(f.vertices)!=3:continue
 ps=coords[list(f.vertices)]
 if ps[:,2].max()<.874 or ps[:,2].min()>.903 or ps[:,1].min()>-.01:continue
 uv=np.array([uvs[li].uv[:] for li in f.loop_indices])*[w,hh];lo=np.maximum(0,np.floor(uv.min(0)).astype(int));hi=np.minimum([w-1,hh-1],np.ceil(uv.max(0)).astype(int))
 if np.any(hi<lo):continue
 xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5);q=np.stack([xx.ravel(),yy.ravel()],1);a,b,c=uv;det=np.cross(b-a,c-a)
 if abs(det)<1e-8:continue
 wb=((q[:,0]-a[0])*(c[1]-a[1])-(q[:,1]-a[1])*(c[0]-a[0]))/det;wc=((b[0]-a[0])*(q[:,1]-a[1])-(b[1]-a[1])*(q[:,0]-a[0]))/det;wa=1-wb-wc
 inside=(wa>=-.02)&(wb>=-.02)&(wc>=-.02);world=wa[:,None]*ps[0]+wb[:,None]*ps[1]+wc[:,None]*ps[2]
 mask=inside*np.clip((world[:,2]-.874)/.004,0,1)*np.clip((.903-world[:,2])/.002,0,1)*np.clip((abs(world[:,0])-.012)/.004,0,1)*np.clip((.049-abs(world[:,0]))/.006,0,1)*(world[:,1]<-.015)
 inds=np.flatnonzero(mask>0)
 if not len(inds):continue
 px=q[inds,0].astype(int);py=q[inds,1].astype(int);old=pixels[py,px,:3]
 gray=np.clip((.30-(old[:,0]-old[:,1]))/.10,0,1)*(old.mean(1)>.15)*(old.mean(1)<.67)
 amt=(mask[inds]*gray)[:,None];target=[]
 for pos in world[inds]:
  neighbors=kd.find_n(pos,min(12,len(samples)));ww=np.array([1/max(d,.0001)**2 for _,j,d in neighbors]);target.append(sum((samples[j]*weight for (_,j,d),weight in zip(neighbors,ww)))/ww.sum())
 target=np.array(target);pixels[py,px,:3]=old*(1-amt)+target*amt;changed+=int((amt>.1).sum())
tex.pixels.foreach_set(pixels.ravel());tex.update();tex.pack()
for img in bpy.data.images:
 if img.name not in {'Render Result','Viewer Node'} and max(img.size)>2048:img.scale(2048,2048);img.pack()
rig.animation_data.action=action
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
out=root/'candidates/coach_face';out.mkdir(exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('COACH_FACE',skin.tolist(),changed)
