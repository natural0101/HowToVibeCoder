"""Scoped R4 source correction. No rendering, Assets writes, rig or face edits."""
from pathlib import Path
import bpy,json,math,hashlib,struct,collections,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r4/Hero_Garment20_Neutral.blend'))
mods=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
def signature(ob,skin=True):
 h=hashlib.sha256()
 for v in ob.data.vertices:
  h.update(struct.pack('<3f',*v.co))
  if skin:
   for g in v.groups:h.update((ob.vertex_groups[g.group].name+':'+repr(g.weight)).encode())
 for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
 for n in ob.data.corner_normals:h.update(struct.pack('<3f',*n.vector))
 for layer in ob.data.uv_layers:
  for uv in layer.data:h.update(struct.pack('<2f',*uv.uv))
 return h.hexdigest()
original={o.name:signature(o) for o in mods}
def assign(ob,vi,w):
 for g in list(ob.data.vertices[vi].groups):ob.vertex_groups[g.group].remove([vi])
 total=sum(w.values())
 for name,value in w.items():
  if value>1e-8:ob.vertex_groups[name].add([vi],value/total,'REPLACE')
body=bpy.data.objects['MODULE_JacketBody'];me=body.data;me.calc_loop_triangles();tris=[tuple(t.vertices) for t in me.loop_triangles]
tree=BVHTree.FromPolygons([v.co for v in me.vertices],tris,all_triangles=True)
def bary(p,a,b,c):
 u=b-a;v=c-a;w=p-a;d=u.dot(u)*v.dot(v)-u.dot(v)**2
 s=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/d;t=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/d
 return [1-s-t,s,t]
def support_weights(p,ti):
 ids=tris[ti];bc=bary(p,*[me.vertices[i].co for i in ids]);w=collections.defaultdict(float)
 for vi,k in zip(ids,bc):
  for g in me.vertices[vi].groups:w[body.vertex_groups[g.group].name]+=k*g.weight
 return {bn:max(0,v) for bn,v in w.items()}
pocket=bpy.data.objects['MODULE_BreastPocket']
for vertex in pocket.data.vertices:
 p,n,ti,d=tree.find_nearest(vertex.co);assign(pocket,vertex.index,support_weights(p,ti))
# Third button was hidden behind the outer overlapping front. Seat its planar
# back on the actual foremost cloth surface, preserving the button's dimensions.
button=bpy.data.objects['MODULE_Button_9'];old=[v.co.copy() for v in button.data.vertices];shift=0;contacts=[]
for v in button.data.vertices:
 hit,n,ti,d=tree.ray_cast(Vector((v.co.x,-.4,v.co.z)),Vector((0,1,0)),.7)
 if hit is None:raise RuntimeError('No front-panel button support')
 contacts.append((hit,ti));shift=min(shift,hit.y-.0005-v.co.y)
for v in button.data.vertices:v.co.y+=shift
for vertex,(p,ti) in zip(button.data.vertices,contacts):assign(button,vertex.index,support_weights(p,ti))
# The generated neck is five physical rings and a bottom cap. Give side and cap
# disjoint, noncollapsed atlas charts; leave ALL original head UV corners intact.
head=bpy.data.objects['MODULE_Head'];me=head.data;me.calc_loop_triangles();uv=me.uv_layers.active.data
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
si=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin.') and not m.name.startswith('Mat_Hero_Skin_Neck'))
neckfaces=[p for p in me.polygons if p.material_index==ni];nv={i for p in neckfaces for i in p.vertices}
faceuv=[(li,list(uv[li].uv)) for p in me.polygons if p.material_index!=ni for li in p.loop_indices]
headcoords=[tuple(v.co) for v in me.vertices];headweights=[[(g.group,g.weight) for g in v.groups] for v in me.vertices]
z0=min(me.vertices[i].co.z for i in nv);z1=max(me.vertices[i].co.z for i in nv)
ring=[i for i in nv if abs(me.vertices[i].co.z-z1)<1e-5];center=sum((me.vertices[i].co for i in ring),Vector())/len(ring)
def angle(p):return (math.atan2(p.x-center.x,p.y-center.y)/(2*math.pi))%1
for p in neckfaces:
 cap=max(me.vertices[i].co.z for i in p.vertices)<z0+.00001
 us=[angle(me.vertices[i].co) for i in p.vertices]
 if max(us)-min(us)>.5:us=[u+1 if u<.5 else u for u in us]
 for li,u in zip(p.loop_indices,us):
  co=me.vertices[me.loops[li].vertex_index].co
  uv[li].uv=(.125+(co.x-center.x)*1.8,.125+(co.y-center.y)*1.8) if cap else (.01+.98*u,.28+.71*(co.z-z0)/(z1-z0))
# Source sampler: real adjacent lower-head skin projected radially. The neck
# continues the lower skin with mirrored surface distance; this is a texture
# reprojection onto an independent 2D chart, not collapsed UV columns or flat tint.
source=me.materials[si];node=next(n for n in source.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
im=node.image;pix=np.array(im.pixels[:],dtype=np.float32).reshape(im.size[1],im.size[0],4)
skintri=[t for t in me.loop_triangles if t.material_index==si];skintree=BVHTree.FromPolygons([v.co for v in me.vertices],[tuple(t.vertices) for t in skintri],all_triangles=True)
def sample(uvp):
 x=np.clip(uvp.x*im.size[0]-.5,0,im.size[0]-1);y=np.clip(uvp.y*im.size[1]-.5,0,im.size[1]-1);ix=int(x);iy=int(y);fx=x-ix;fy=y-iy
 return (pix[iy,ix]*(1-fx)+pix[iy,min(ix+1,im.size[0]-1)]*fx)*(1-fy)+(pix[min(iy+1,im.size[1]-1),ix]*(1-fx)+pix[min(iy+1,im.size[1]-1),min(ix+1,im.size[0]-1)]*fx)*fy
W,H=1024,512;out=np.ones((H,W,4),dtype=np.float32);miss=0
# Reproject 512 angular x 192 vertical samples, then resample into padded atlas.
SW,SH=512,192;strip=np.ones((SH,SW,4),dtype=np.float32)
for y in range(SH):
 v=y/(SH-1);z=z1+(1-v)*(z1-z0)+.000005
 for x in range(SW):
  a=x/(SW-1)*2*math.pi;direction=Vector((math.sin(a),math.cos(a),0));origin=Vector((center.x,center.y,z));hit,n,ti,d=skintree.ray_cast(origin,direction,.3)
  if hit is None:
   hit,n,ti,d=skintree.find_nearest(origin+direction*.05);miss+=1
  t=skintri[ti];bc=bary(hit,*[me.vertices[i].co for i in t.vertices]);uvp=sum((uv[li].uv*w for li,w in zip(t.loops,bc)),Vector((0,0)))
  strip[y,x]=sample(uvp)
for y in range(H):
 sy=np.clip(((y+.5)/H-.28)/.71*(SH-1),0,SH-1);iy=int(sy);fy=sy-iy
 for x in range(W):
  sx=np.clip(((x+.5)/W-.01)/.98*(SW-1),0,SW-1);ix=int(sx);fx=sx-ix
  out[y,x]=(strip[iy,ix]*(1-fx)+strip[iy,min(ix+1,SW-1)]*fx)*(1-fy)+(strip[min(iy+1,SH-1),ix]*(1-fx)+strip[min(iy+1,SH-1),min(ix+1,SW-1)]*fx)*fy
# Hidden bottom-cap disc samples actual corresponding lower neck skin angle.
for y in range(int(.25*H)):
 for x in range(int(.25*W)):
  dx=(x+.5)/W-.125;dy=(y+.5)/H-.125;a=(math.atan2(dx,dy)/(2*math.pi))%1;out[y,x]=strip[0,min(SW-1,int(a*(SW-1)))]
tex=bpy.data.images.new('Hero_Neck_SurfaceReproject21',width=W,height=H,alpha=True)
tex.colorspace_settings.name=im.colorspace_settings.name;tex.pixels.foreach_set(out.ravel());tex.update();tex.pack()
neckmat=me.materials[ni].copy();neckmat.name='Mat_Hero_Skin_Neck_Continuous21'
for n in neckmat.node_tree.nodes:
 if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name:n.image=tex
me.materials[ni]=neckmat
areas=[]
for t in me.loop_triangles:
 if t.material_index==ni:
  a,b,c=[uv[i].uv for i in t.loops];areas.append(abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))*.5)
assert min(areas)>1e-10,min(areas)
assert headcoords==[tuple(v.co) for v in me.vertices]
assert headweights==[[(g.group,g.weight) for g in v.groups] for v in me.vertices]
assert all(list(uv[li].uv)==value for li,value in faceuv)
unchanged=[o.name for o in mods if o.name not in ['MODULE_Head','MODULE_BreastPocket','MODULE_Button_9']]
assert all(signature(bpy.data.objects[name])==original[name] for name in unchanged)
file=O/'Hero_Garment21_Neutral.blend';bpy.ops.wm.save_as_mainfile(filepath=str(file))
report={'status':'STAGED_NOT_VISUALLY_ACCEPTED','sourceSha256':hashlib.sha256(file.read_bytes()).hexdigest(),'neck':{'triangles':len(areas),'minimumUvTriangleArea':min(areas),'zeroUvAreaTriangles':0,'projectionFallbacks':miss,'textureSize':[W,H],'sourceHeadGeometryWeightsOriginalFaceUVUnchanged':True,'method':'Cylindrical sides and separate bottom cap; radial adjacent lower-head diffuse reprojection with mirrored vertical surface distance'},'button9':{'translation':[0,shift,0],'dimensionsUnchanged':True,'support':'frontmost panel ray, per-vertex barycentric weights'},'pocket':{'geometryUnchanged':True,'support':'nearest rest jacket triangle barycentric skin transfer'},'unchangedModules':unchanged,'moduleCount':len(mods)}
(O/'garment21_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
