"""CPU source candidate: remove authored neck ridges and mirrored-atlas artifacts.
No rendering, installed Assets, rig/weights, other modules, or frozen source writes.
"""
from pathlib import Path
import bpy,json,math,hashlib,struct,collections,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from types import SimpleNamespace
O=Path(__file__).parent;source=O/'review_r9/Hero_Garment25_Neutral.blend'
assert hashlib.sha256(source.read_bytes()).hexdigest()=='9f09e86ce7540cdaba669d88a04d8836900659bad0a210b6cd75cb7ba04d38aa'
dest=O/'candidate_neck26';dest.mkdir(exist_ok=True)
assert not (dest/'Hero_Garment26_Neutral.blend').exists(),'Never overwrite a reviewed candidate'
bpy.ops.wm.open_mainfile(filepath=str(source))
head=bpy.data.objects['MODULE_Head'];me=head.data;me.calc_loop_triangles()
mods=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
def signature(ob):
 h=hashlib.sha256()
 for v in ob.data.vertices:
  h.update(struct.pack('<3f',*v.co))
  for g in v.groups:h.update(struct.pack('<If',g.group,g.weight))
 for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
 for layer in ob.data.uv_layers:
  for uv in layer.data:h.update(struct.pack('<2f',*uv.uv))
 for n in ob.data.corner_normals:h.update(struct.pack('<3f',*n.vector))
 return h.hexdigest()
other={o.name:signature(o) for o in mods if o!=head}
old=np.array([v.co[:] for v in me.vertices]);old_normals=np.array([n.vector[:] for n in me.corner_normals])
old_weights=[[(g.group,g.weight) for g in v.groups] for v in me.vertices]
old_uvs=[np.array([uv.uv[:] for uv in layer.data]) for layer in me.uv_layers]
old_faces=[tuple(p.vertices) for p in me.polygons]
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
si=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin.') and 'Neck' not in m.name)
nv={i for p in me.polygons if p.material_index==ni for i in p.vertices}
alltris=[SimpleNamespace(vertices=tuple(t.vertices),loops=tuple(t.loops),material_index=t.material_index) for t in me.loop_triangles]
skintris=[t for t in alltris if t.material_index in (si,ni)]
tree=BVHTree.FromPolygons([v.co for v in me.vertices],[tuple(t.vertices) for t in skintris],all_triangles=True)
center=np.array([0.,.021]);angles=np.arange(256)*2*np.pi/256;zlevels=np.linspace(1.42001,1.535,48)
profiles=[];sample_misses=0
for z in zlevels:
 radii=[]
 for a in angles:
  hit,n,ti,d=tree.ray_cast(Vector((*center,z)),Vector((math.sin(a),math.cos(a),0)),.2)
  if hit is None:raise RuntimeError('Open skin cross-section at '+str(z))
  radii.append(d)
 radii=np.array(radii);freq=np.fft.rfft(radii);freq[5:]=0
 profiles.append(np.fft.irfft(freq,n=256))
profiles=np.array(profiles)
def smooth(t):return np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
def angular(points):return np.mod(np.arctan2(points[...,0]-center[0],points[...,1]-center[1]),2*np.pi)
# Low angular harmonics remove narrow longitudinal ridges, retaining the broad
# oval throat shape. Gradual fade leaves chin, mouth and face above1.535m intact.
updated=old.copy();a=angular(old);xf=a/(2*np.pi)*256;xi=np.floor(xf).astype(int)%256;fx=xf-np.floor(xf)
zf=np.clip((old[:,2]-zlevels[0])/(zlevels[-1]-zlevels[0])*(len(zlevels)-1),0,len(zlevels)-1);zi=zf.astype(int);fz=zf-zi
radius=(profiles[zi,xi]*(1-fx)+profiles[zi,(xi+1)%256]*fx)*(1-fz)+(profiles[np.minimum(zi+1,len(zlevels)-1),xi]*(1-fx)+profiles[np.minimum(zi+1,len(zlevels)-1),(xi+1)%256]*fx)*fz
blend=1-smooth((old[:,2]-1.485)/.05);active=(old[:,2]<1.535)&(np.linalg.norm(old[:,:2]-center,axis=1)>.01)
desired=center+radius[:,None]*np.column_stack((np.sin(a),np.cos(a)))
updated[active,:2]=old[active,:2]*(1-blend[active,None])+desired[active]*blend[active,None]
delta=np.linalg.norm(updated-old,axis=1);assert delta.max()<.013,delta.max()
for v,p in zip(me.vertices,updated):v.co=p
me.update()
# Geometric area normals across shared positions; transition to original face
# normals only above the modified lower-throat region.
acc=np.zeros_like(updated)
for t in alltris:
 ids=np.array(t.vertices);p=updated[ids];n=np.cross(p[1]-p[0],p[2]-p[0]);acc[ids]+=n
groups=collections.defaultdict(list)
for i,p in enumerate(updated):groups[tuple(np.round(p,6))].append(i)
for ids in groups.values():acc[ids]=acc[ids].sum(0)
acc/=np.maximum(np.linalg.norm(acc,axis=1)[:,None],1e-20)
normals=old_normals.copy()
for loop in me.loops:
 i=loop.vertex_index;t=1-smooth((updated[i,2]-1.52)/.015)
 if t>0:normals[loop.index]=acc[i]*t+old_normals[loop.index]*(1-t)
normals/=np.maximum(np.linalg.norm(normals,axis=1)[:,None],1e-20);me.normals_split_custom_set(normals.tolist())
# Sample healthy lower-cheek complexion, not the damaged lower atlas boundary.
uv=me.uv_layers.active.data;skin=me.materials[si]
image_node=next(n for n in skin.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
image=image_node.image;pixels=np.array(image.pixels[:],dtype=np.float32).reshape(image.size[1],image.size[0],4)
def bary(p,a,b,c):
 u=b-a;v=c-a;w=p-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 s=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;t=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den
 return [1-s-t,s,t]
def sample(uvp):
 x=np.clip(uvp[0]*image.size[0]-.5,0,image.size[0]-1);y=np.clip(uvp[1]*image.size[1]-.5,0,image.size[1]-1);ix=int(x);iy=int(y);fx=x-ix;fy=y-iy
 return (pixels[iy,ix]*(1-fx)+pixels[iy,min(ix+1,image.size[0]-1)]*fx)*(1-fy)+(pixels[min(iy+1,image.size[1]-1),ix]*(1-fx)+pixels[min(iy+1,image.size[1]-1),min(ix+1,image.size[0]-1)]*fx)*fy
samples=[]
for z in (1.542,1.548,1.554):
 ring=[]
 for a in angles:
  hit,n,ti,d=tree.ray_cast(Vector((*center,z)),Vector((math.sin(a),math.cos(a),0)),.2)
  assert hit is not None
  tri=skintris[ti];bc=bary(hit,*[Vector(old[i]) for i in tri.vertices]);uvp=sum((uv[li].uv*w for li,w in zip(tri.loops,bc)),Vector((0,0)));ring.append(sample(uvp))
 samples.append(ring)
colors=np.median(np.array(samples),axis=0);freq=np.fft.rfft(colors,axis=0);freq[4:]=0;colors=np.clip(np.fft.irfft(freq,n=256,axis=0),0,1);colors[:,3]=1
def complexion(points):
 p=np.asarray(points);a=angular(p);xf=a/(2*np.pi)*256;xi=xf.astype(int)%256;f=xf-np.floor(xf)
 c=colors[xi]*(1-f[...,None])+colors[(xi+1)%256]*f[...,None]
 # Subtle isotropic pore-scale color variation, no mirrored seams or long bands.
 noise=(np.sin(p[...,0]*6311+p[...,2]*2371)*np.sin(p[...,1]*5347-p[...,2]*3413)+.5*np.sin(p[...,0]*9917+p[...,1]*7517+p[...,2]*6719))*.0013
 c[...,:3]+=noise[...,None];c[...,3]=1;return np.clip(c,0,1)
# Replace only affected lower-head UV pixels. The same analytic surface field
# drives both sides of the physical seam, with a smooth fade below the chin.
new_pixels=pixels.copy();mask=np.zeros(pixels.shape[:2],dtype=np.float32);affected=np.zeros_like(new_pixels);uv_collision=0
for tri in skintris:
 if tri.material_index!=si:continue
 ids=np.array(tri.vertices);ps=updated[ids]
 if ps[:,2].min()>=1.54:continue
 coords=np.array([uv[li].uv[:] for li in tri.loops])*np.array(image.size[:])-0.5
 lo=np.maximum(np.floor(coords.min(0)).astype(int),0);hi=np.minimum(np.ceil(coords.max(0)).astype(int),np.array(image.size[:])-1)
 if np.any(hi<lo):continue
 xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1));q=np.stack((xx,yy),axis=-1)
 v0=coords[1]-coords[0];v1=coords[2]-coords[0];v2=q-coords[0];den=v0[0]*v1[1]-v1[0]*v0[1]
 if abs(den)<1e-10:continue
 b=(v2[...,0]*v1[1]-v1[0]*v2[...,1])/den;c=(v0[0]*v2[...,1]-v2[...,0]*v0[1])/den;a=1-b-c
 inside=(a>=-1e-5)&(b>=-1e-5)&(c>=-1e-5);positions=a[...,None]*ps[0]+b[...,None]*ps[1]+c[...,None]*ps[2]
 amount=(1-smooth((positions[...,2]-1.49)/.05))*inside
 ys,xs=np.where(amount>0);gy=yy[ys,xs];gx=xx[ys,xs];vals=amount[ys,xs]
 existing=mask[gy,gx];new=vals>=existing
 gy=gy[new];gx=gx[new];ys=ys[new];xs=xs[new];mask[gy,gx]=vals[new];affected[gy,gx]=complexion(positions[ys,xs])
# Two-pixel padding into atlas gutters avoids bilinear sampling of old fragments.
for _ in range(2):
 additions=[]
 for dy,dx in ((1,0),(-1,0),(0,1),(0,-1)):
  srcmask=np.roll(mask,(dy,dx),(0,1));sel=(mask==0)&(srcmask>.98)
  additions.append((sel,srcmask,np.roll(affected,(dy,dx),(0,1))))
 for sel,srcmask,vals in additions:mask[sel]=srcmask[sel];affected[sel]=vals[sel]
new_pixels=new_pixels*(1-mask[...,None])+affected*mask[...,None];new_pixels[...,3]=pixels[...,3]
def packed(name,array,original):
 im=bpy.data.images.new(name,width=array.shape[1],height=array.shape[0],alpha=True);im.colorspace_settings.name=original.colorspace_settings.name;im.pixels.foreach_set(array.astype(np.float32).ravel());im.update();im.pack();return im
new_skin=skin.copy();new_skin.name='Mat_Hero_Skin_SeamFair26'
for node in new_skin.node_tree.nodes:
 if node.type=='TEX_IMAGE' and node.image==image:node.image=packed('Hero_LowerHead_SeamFair26',new_pixels,image)
 elif node.type=='TEX_IMAGE' and node.image and 'nrm' in node.image.name:
  normal=np.array(node.image.pixels[:],dtype=np.float32).reshape(node.image.size[1],node.image.size[0],4);assert normal.shape==pixels.shape
  neutral=np.array([.5,.5,1,1]);normal=normal*(1-mask[...,None])+neutral*mask[...,None];node.image=packed('Hero_LowerHead_nrm_SeamFair26',normal,node.image)
me.materials[si]=new_skin
W,H=1024,512;xs=(np.arange(W)+.5)/W;ys=(np.arange(H)+.5)/H
u,v=np.meshgrid(xs,ys);a=np.mod((u-.01)/.98,1)*2*np.pi;z=1.42+np.clip((v-.28)/.71,0,1)*.055
pts=np.stack((center[0]+.05*np.sin(a),center[1]+.05*np.cos(a),z),axis=-1);neck_pixels=complexion(pts)
neckmat=me.materials[ni].copy();neckmat.name='Mat_Hero_Skin_Neck_SeamFair26'
for node in neckmat.node_tree.nodes:
 if node.type=='TEX_IMAGE' and node.image and 'nrm' not in node.image.name:node.image=packed('Hero_Neck_SeamFair26',neck_pixels,image)
me.materials[ni]=neckmat
assert all(signature(bpy.data.objects[n])==h for n,h in other.items())
assert old_weights==[[(g.group,g.weight) for g in v.groups] for v in me.vertices]
assert old_faces==[tuple(p.vertices) for p in me.polygons]
assert all(np.array_equal(before,np.array([uv.uv[:] for uv in layer.data])) for before,layer in zip(old_uvs,me.uv_layers))
assert np.array_equal(old[old[:,2]>=1.535],updated[old[:,2]>=1.535])
path=dest/'Hero_Garment26_Neutral.blend';bpy.ops.wm.save_as_mainfile(filepath=str(path))
report={'status':'SOURCE_CANDIDATE_ROOT_VISUAL_PENDING','sourceSha256':hashlib.sha256(source.read_bytes()).hexdigest(),'candidateSha256':hashlib.sha256(path.read_bytes()).hexdigest(),'changedVertices':int((delta>1e-8).sum()),'maxDisplacementM':float(delta.max()),'geometryFadeRangeM':[1.485,1.535],'textureFadeRangeM':[1.49,1.54],'modifiedHeadPixels':int((mask>0).sum()),'textureMeanRgb':colors[:,:3].mean(0).tolist(),'otherModulesUnchanged':len(other),'rigWeightsTopologyUVUnchanged':True,'faceAbove1535mmUnchanged':True,'assetsWritten':False,'rendered':False,'geometryMethod':'radial lowpass4 harmonics, smooth height fade; area normals across shared positions','textureMethod':'healthy lower-cheek angular complexion, lowpass3 harmonics, pore-scale variation; common field across repaired head/neck; no mirrored damaged atlas'}
(dest/'receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
