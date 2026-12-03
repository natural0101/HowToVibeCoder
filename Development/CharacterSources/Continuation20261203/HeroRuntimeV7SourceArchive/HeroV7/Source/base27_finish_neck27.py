"""CPU27 candidate: continuous lower-neck normals only; preserve all other data."""
from pathlib import Path
import bpy,json,hashlib,struct,collections,shutil,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;src=O/'candidate_neck26b';dest=O/'candidate_neck27';dest.mkdir(exist_ok=True)
source=src/'Hero_Garment26b_Neutral.blend';out=dest/'Hero_Garment27_Neutral.blend';assert not out.exists(),'Preserve prior candidates'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(source)=='1d593fc04ff2ae827cb3021e41e7b776c8775465be5d5c628cdb06e23ed766c2'
bpy.ops.wm.open_mainfile(filepath=str(source));head=bpy.data.objects['MODULE_Head'];me=head.data;me.calc_loop_triangles()
def signature(ob,include_normals=True):
 h=hashlib.sha256()
 for v in ob.data.vertices:
  h.update(struct.pack('<3f',*v.co))
  for g in v.groups:h.update(struct.pack('<If',g.group,g.weight))
 for p in ob.data.polygons:h.update(str((tuple(p.vertices),p.material_index)).encode())
 for layer in ob.data.uv_layers:
  for uv in layer.data:h.update(struct.pack('<2f',*uv.uv))
 if include_normals:
  for n in ob.data.corner_normals:h.update(struct.pack('<3f',*n.vector))
 return h.hexdigest()
mods=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')];before={o.name:signature(o,o!=head) for o in mods}
textures={im.name:hashlib.sha256(bytes(im.packed_file.data)).hexdigest() for im in bpy.data.images if im.packed_file}
material_names=[m.name for m in me.materials];geometry=np.array([v.co[:] for v in me.vertices]);old_normals=np.array([n.vector[:] for n in me.corner_normals]);old_encoded=[tuple(v.value) for v in me.attributes['custom_normal'].data];old_sharp=[e.use_edge_sharp for e in me.edges]
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
si=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Seam'))
tris=[tuple(t.vertices) for t in me.loop_triangles if t.material_index in (si,ni)];tree=BVHTree.FromPolygons([v.co for v in me.vertices],tris,all_triangles=True)
def basis(a):return np.column_stack([np.ones_like(a)]+[f(k*a) for k in range(1,5) for f in (np.sin,np.cos)])
def deriv(a):return np.column_stack([np.zeros_like(a)]+[v for k in range(1,5) for v in (k*np.cos(k*a),-k*np.sin(k*a))])
center=np.array([0.,.021]);ringids=collections.defaultdict(set)
for p in me.polygons:
 if p.material_index==ni:
  for vi in p.vertices:
   if np.linalg.norm(geometry[vi,:2]-center)>.01:ringids[round(float(geometry[vi,2]),6)].add(vi)
fits={}
for z,ids in ringids.items():
 p=geometry[list(ids)];a=np.arctan2(p[:,0]-center[0],p[:,1]-center[1]);r=np.linalg.norm(p[:,:2]-center,axis=1);fits[z]=np.linalg.lstsq(basis(a),r,rcond=None)[0]
# Continue the field into the lower head so the physical material seam uses
# identical normals; fade to original face normals only above1.495m.
a=np.arange(256)*2*np.pi/256
for z in [1.485,1.495,1.505,1.515,1.525]:
 radii=[]
 for theta in a:
  hit,n,ti,d=tree.ray_cast(Vector((*center,z)),Vector((np.sin(theta),np.cos(theta),0)),.2)
  assert hit is not None,('Open skin section',z,theta);radii.append(d)
 fits[z]=np.linalg.lstsq(basis(a),np.array(radii),rcond=None)[0]
zs=np.array(sorted(fits));coefs=np.array([fits[z] for z in zs]);slopes=np.gradient(coefs,zs,axis=0,edge_order=1)
def field(points):
 p=np.asarray(points);z=p[:,2];a=np.arctan2(p[:,0]-center[0],p[:,1]-center[1]);idx=np.clip(np.searchsorted(zs,z,side='right')-1,0,len(zs)-2);h=zs[idx+1]-zs[idx];t=np.clip((z-zs[idx])/h,0,1)
 c=(2*t**3-3*t**2+1)[:,None]*coefs[idx]+(t**3-2*t**2+t)[:,None]*h[:,None]*slopes[idx]+(-2*t**3+3*t**2)[:,None]*coefs[idx+1]+(t**3-t**2)[:,None]*h[:,None]*slopes[idx+1]
 cz=((6*t**2-6*t)[:,None]*coefs[idx]+(3*t**2-4*t+1)[:,None]*h[:,None]*slopes[idx]+(-6*t**2+6*t)[:,None]*coefs[idx+1]+(3*t**2-2*t)[:,None]*h[:,None]*slopes[idx+1])/h[:,None]
 r=(basis(a)*c).sum(1);ra=(deriv(a)*c).sum(1);rz=(basis(a)*cz).sum(1)
 pt=np.column_stack((ra*np.sin(a)+r*np.cos(a),ra*np.cos(a)-r*np.sin(a),np.zeros_like(a)));pz=np.column_stack((rz*np.sin(a),rz*np.cos(a),np.ones_like(a)))
 n=np.cross(pz,pt);lengths=np.linalg.norm(n,axis=1);assert lengths.min()>1e-8;return n/lengths[:,None]
analytic=field(geometry);result=old_normals.copy();changed=np.zeros(len(me.loops),dtype=bool)
cap_edges=[]
for edge in me.edges:
 if all(abs(geometry[i,2]-1.4200003)<1e-5 and np.linalg.norm(geometry[i,:2]-center)>.01 for i in edge.vertices):edge.use_edge_sharp=True;cap_edges.append(edge.index)
for p in me.polygons:
 if p.material_index not in (si,ni):continue
 cap=p.material_index==ni and max(geometry[i,2] for i in p.vertices)<1.42001
 for li in p.loop_indices:
  vi=me.loops[li].vertex_index;z=geometry[vi,2]
  if cap:result[li]=[0,0,-1];changed[li]=True;continue
  if z>=1.525 or np.linalg.norm(geometry[vi,:2]-center)<.01:continue
  u=np.clip((z-1.495)/.03,0,1);amount=1-u*u*(3-2*u)
  n=analytic[vi]*amount+old_normals[li]*(1-amount);n/=np.linalg.norm(n);result[li]=n;changed[li]=True
# The hidden planar bottom cap gets its physically correct hard normal rim.
# This separates cap and wall normal spaces without adding/moving any vertex or
# face. Smooth side/head seam remains continuous. Preserve other encoded data.
me.normals_split_custom_set(result.tolist());sharp_changes=[e.index for e in me.edges if e.use_edge_sharp!=old_sharp[e.index]]
assert set(sharp_changes)<=set(cap_edges),'Unexpected non-cap sharp normal edge'
encoded=me.attributes['custom_normal'].data
for li in np.where(~changed)[0]:encoded[int(li)].value=old_encoded[int(li)]
me.update();actual=np.array([n.vector[:] for n in me.corner_normals]);encoding_iterations=[float(np.linalg.norm(actual[changed]-result[changed],axis=1).max())]
assert encoding_iterations[-1]<.001,encoding_iterations
lengths=np.linalg.norm(actual,axis=1)
assert lengths.min()>.99999 and lengths.max()<1.00001
assert np.array_equal(old_normals[~changed],actual[~changed]),float(np.abs(old_normals[~changed]-actual[~changed]).max())
assert all(signature(o,o!=head)==before[o.name] for o in mods)
assert material_names==[m.name for m in me.materials]
assert textures=={im.name:hashlib.sha256(bytes(im.packed_file.data)).hexdigest() for im in bpy.data.images if im.packed_file}
# Numerical continuity at shared face/neck seam and over clustered angular pairs.
vertex_side_normals=collections.defaultdict(list);seam=collections.defaultdict(list)
for p in me.polygons:
 if p.material_index not in (si,ni):continue
 cap=p.material_index==ni and max(geometry[i,2] for i in p.vertices)<1.42001
 for li in p.loop_indices:
  vi=me.loops[li].vertex_index;seam[vi].append((p.material_index,actual[li]));
  if p.material_index==ni and not cap:vertex_side_normals[vi].append(actual[li])
shared=[row for row in seam.values() if len(set(i for i,n in row))>1]
seam_dot=min(float(a@b) for row in shared for _,a in row for _,b in row)
continuity=[]
for z,ids in sorted(ringids.items()):
 ids=list(ids);p=geometry[ids];a=np.mod(np.arctan2(p[:,0],p[:,1]-.021),2*np.pi);order=np.argsort(a);da=np.diff(a[order]);norms=np.array([np.mean(vertex_side_normals[i],axis=0) for i in ids]);norms/=np.linalg.norm(norms,axis=1)[:,None];sn=norms[order];jumps=np.degrees(np.arccos(np.clip((sn[:-1]*sn[1:]).sum(1),-1,1)));near=da<.005
 continuity.append({'z':z,'closeAngularPairs':int(near.sum()),'closePairNormalJumpDegreesMax':float(jumps[near].max()),'sourceNormalDeviationFromFieldMaxVector':float(np.linalg.norm(norms-analytic[ids],axis=1).max())})
 assert jumps[near].max()<1.0,continuity[-1]
assert len(shared)==220 and seam_dot>.999999
bpy.ops.wm.save_as_mainfile(filepath=str(out));manifest=json.loads((src/'manifest.json').read_text());manifest.update(sourceFile=out.name,sourceSha256=sha(out),status='NORMAL_FIELD27_CPU_PASS_ROOT_PIXELS_PENDING',baseEvidenceNote='Geometry/UV/skin/materials same as26b. Only lower-neck/lower-head corner normals changed; new source and Unity pixel acceptance required.');(dest/'manifest.json').write_text(json.dumps(manifest,indent=2));shutil.copy2(src/'bone_basis.json',dest/'bone_basis.json')
report={'status':'NORMAL_FIELD27_CPU_PASS_ROOT_PIXELS_PENDING','sourceSHA':sha(source),'candidateSHA':sha(out),'changedCornerNormals':int(changed.sum()),'normalHeightFade':[1.495,1.525],'hiddenPlanarCapNormals':[0,0,-1],'bottomCapSharpNormalEdges':len(sharp_changes),'allOtherSharpFlagsExact':True,'unmodifiedCornerEncodedAndDecodedExact':True,'decodedNormalFieldMaxVectorError':encoding_iterations[-1],'other32ModulesExact':True,'geometryTopologyUVWeightsMaterialsTexturesExact':True,'seamSharedVertices':len(shared),'seamMinimumNormalDot':seam_dot,'rings':continuity,'assetsWritten':False,'rendered':False,'method':'Fourier4 radial surface derivatives with cubic Hermite height interpolation; identical field across head/neck material seam; smooth fade to old lower-head normals; hidden planar cap has independent normal fan'}
(dest/'normal_field_audit.json').write_text(json.dumps(report,indent=2));(dest/'normal_field_coefficients.json').write_text(json.dumps({'z':zs.tolist(),'coefficients':coefs.tolist(),'heightSlopes':slopes.tolist()},indent=2));print(json.dumps(report,indent=2))
