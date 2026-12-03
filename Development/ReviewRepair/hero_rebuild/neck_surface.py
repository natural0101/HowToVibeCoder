"""Remove inherited baked collar noise only on the anatomical neck UV region."""
import numpy as np
def clean_neck(ob,mat):
 me=ob.data;me.calc_loop_triangles();uv=me.uv_layers.active
 if not uv:return
 def smooth(a,b,x):
  t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
 nodes=[n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
 for node in nodes:
  image=node.image;w,h=image.size
  if w<8 or h<8:continue
  pixels=np.array(image.pixels[:],dtype=np.float32).reshape(h,w,4);mask=np.zeros((h,w),np.float32);samples=[]
  for tri in me.loop_triangles:
   co=np.array([me.vertices[i].co[:] for i in tri.vertices]);tex=np.array([uv.data[i].uv[:] for i in tri.loops])*[w-1,h-1]
   if np.any((co[:,2]>1.545)&(co[:,2]<1.565)&(co[:,1]>.025)):
    q=tex.mean(axis=0).astype(int);samples.append(pixels[np.clip(q[1],0,h-1),np.clip(q[0],0,w-1),:3])
   if co[:,2].min()>1.565:continue
   lo=np.maximum(0,np.floor(tex.min(axis=0)).astype(int));hi=np.minimum([w-1,h-1],np.ceil(tex.max(axis=0)).astype(int))
   if np.any(hi<lo):continue
   x,y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1));p=np.stack([x,y],axis=-1)
   a,b,c=tex;v0=b-a;v1=c-a;det=v0[0]*v1[1]-v0[1]*v1[0]
   if abs(det)<1e-8:continue
   delta=p-a;v=(delta[...,0]*v1[1]-delta[...,1]*v1[0])/det;t=(v0[0]*delta[...,1]-v0[1]*delta[...,0])/det;u=1-v-t
   inside=(u>=-.015)&(v>=-.015)&(t>=-.015);pos=u[...,None]*co[0]+v[...,None]*co[1]+t[...,None]*co[2]
   weight=np.maximum(smooth(1.565,1.525,pos[...,2])*smooth(-.06,.015,pos[...,1]),smooth(1.515,1.49,pos[...,2]))*inside
   region=mask[lo[1]:hi[1]+1,lo[0]:hi[0]+1];np.maximum(region,weight,out=region)
  isnormal=image.colorspace_settings.name=='Non-Color'
  target=np.array([.5,.5,1] if isnormal else np.median(samples,axis=0),dtype=np.float32)
  pixels[:,:,:3]=pixels[:,:,:3]*(1-mask[:,:,None])+target*mask[:,:,None]
  clean=image.copy();clean.name=image.name+'_NeckClean';clean.pixels.foreach_set(pixels.ravel());clean.pack();node.image=clean
