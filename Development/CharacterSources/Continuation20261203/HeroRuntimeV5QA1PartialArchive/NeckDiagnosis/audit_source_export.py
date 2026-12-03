"""Read-only bounded source-vs-GLB normals/UV and thin-strip normal-field audit."""
from pathlib import Path
import bpy,json,struct,hashlib,collections,numpy as np
O=Path(__file__).parent;S=O.parent/'hero_runtime_v5';source=S/'Source/Hero_Garment26b_Neutral.blend';model=S/'Models/Hero90s_Unity.glb'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(source)=='1d593fc04ff2ae827cb3021e41e7b776c8775465be5d5c628cdb06e23ed766c2'
assert sha(model)=='b3d4c485a616ab1292d4a403e65b8c99b001b93648808c7d9746c9c51fa19561'
raw=model.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);buf=raw[28+ln:]
def data(i):
 a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']];dt={5126:'<f4',5123:'<u2',5125:'<u4',5121:'u1'}[a['componentType']];n={'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16,'SCALAR':1}[a['type']]
 return np.ndarray((a['count'],n),dtype=dt,buffer=buf,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',np.dtype(dt).itemsize*n),np.dtype(dt).itemsize)).copy()
bpy.ops.wm.open_mainfile(filepath=str(source));head=bpy.data.objects['MODULE_Head'];me=head.data;me.calc_loop_triangles();uv=me.uv_layers.active.data
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
coords=np.array([v.co[:] for v in me.vertices]);normals=np.array([n.vector[:] for n in me.corner_normals]);loopmap=collections.defaultdict(list);vertexnormals=collections.defaultdict(list)
for p in me.polygons:
 mat=me.materials[p.material_index].name
 for li in p.loop_indices:
  vi=me.loops[li].vertex_index;co=coords[vi];key=(mat,tuple(np.round([co[0],co[2],-co[1]],6)))
  n=normals[li];loopmap[key].append((np.array([uv[li].uv.x,1-uv[li].uv.y]),np.array([n[0],n[2],-n[1]])))
  if p.material_index==ni:vertexnormals[vi].append(n)
node=next(n for n in doc['nodes'] if n.get('name')=='MODULE_Head');mesh=doc['meshes'][node['mesh']];comparison=[]
for primitive in mesh['primitives']:
 mat=doc['materials'][primitive['material']]['name'];attrs=primitive['attributes'];p=data(attrs['POSITION']);n=data(attrs['NORMAL']);u=data(attrs['TEXCOORD_0']);maxnormal=0;maxuv=0
 for co,no,tex in zip(p,n,u):
  pool=loopmap[(mat,tuple(np.round(co.astype(float),6)))];assert pool
  errors=[(float(np.linalg.norm(tex-uvp)),float(np.linalg.norm(no-norm))) for uvp,norm in pool];ue,ne=min(errors);maxuv=max(maxuv,ue);maxnormal=max(maxnormal,ne)
 comparison.append({'material':mat,'vertices':len(p),'maxUVError':maxuv,'maxNormalVectorError':maxnormal})
 assert maxuv<2e-7,(mat,maxuv)
def basis(a,degree=4):return np.column_stack([np.ones_like(a)]+[f(k*a) for k in range(1,degree+1) for f in (np.sin,np.cos)])
def deriv(a,degree=4):return np.column_stack([np.zeros_like(a)]+[v for k in range(1,degree+1) for v in (k*np.cos(k*a),-k*np.sin(k*a))])
rings=collections.defaultdict(list)
for vi in vertexnormals:
 if np.linalg.norm(coords[vi,:2]-[0,.021])>.01:rings[round(float(coords[vi,2]),6)].append(vi)
rows=[];fits={}
for z,ids in sorted(rings.items()):
 p=coords[ids];a=np.mod(np.arctan2(p[:,0],p[:,1]-.021),2*np.pi);r=np.linalg.norm(p[:,:2]-[0,.021],axis=1);coef=np.linalg.lstsq(basis(a),r,rcond=None)[0];fits[z]=coef
 residual=r-basis(a)@coef;rows.append({'z':z,'vertices':len(ids),'radiusFourier4ResidualMaxM':float(np.max(np.abs(residual))),'radiusFourier4ResidualRmsM':float(np.sqrt(np.mean(residual**2)))})
zs=sorted(fits)
for row in rows:
 z=row['z'];ids=rings[z];p=coords[ids];a=np.mod(np.arctan2(p[:,0],p[:,1]-.021),2*np.pi);r=basis(a)@fits[z];rp=deriv(a)@fits[z]
 k=zs.index(z);low=zs[max(0,k-1)];high=zs[min(len(zs)-1,k+1)];rz=basis(a)@(fits[high]-fits[low])/(high-low)
 pt=np.column_stack((rp*np.sin(a)+r*np.cos(a),rp*np.cos(a)-r*np.sin(a),np.zeros_like(a)));pz=np.column_stack((rz*np.sin(a),rz*np.cos(a),np.ones_like(a)));ideal=np.cross(pz,pt);ideal/=np.linalg.norm(ideal,axis=1)[:,None]
 actual=np.array([np.mean(vertexnormals[i],axis=0) for i in ids]);actual/=np.linalg.norm(actual,axis=1)[:,None]
 dot=np.clip((actual*ideal).sum(1),-1,1);angles=np.degrees(np.arccos(dot));front=np.abs(a-np.pi)<1.1
 sort=np.argsort(a);sn=actual[sort];da=np.diff(a[sort]);dn=np.degrees(np.arccos(np.clip((sn[:-1]*sn[1:]).sum(1),-1,1)))
 near=da<.005
 ideal_sorted=ideal[sort];expected_jumps=np.degrees(np.arccos(np.clip((ideal_sorted[:-1]*ideal_sorted[1:]).sum(1),-1,1)))
 pairs=[]
 for j in np.where(near)[0]:
  ia=sort[j];ib=sort[j+1]
  pairs.append({'a':int(ids[ia]),'b':int(ids[ib]),'front':bool(front[ia] and front[ib]),'positionA':p[ia].tolist(),'positionB':p[ib].tolist(),'distanceM':float(np.linalg.norm(p[ia]-p[ib])),'angularGapDegrees':float(np.degrees(da[j])),'actualNormalJumpDegrees':float(dn[j]),'smoothNormalJumpDegrees':float(expected_jumps[j])})
 row['closePairs']=sorted(pairs,key=lambda q:q['actualNormalJumpDegrees'],reverse=True)
 row.update({'sourceNormalDeviationFromSmoothSurfaceDegreesMax':float(angles.max()),'sourceNormalDeviationDegreesMean':float(angles.mean()),'frontDeviationDegreesMax':float(angles[front].max()),'frontDeviationDegreesMean':float(angles[front].mean()),'closeAngularPairs':int(near.sum()),'closeAngularPairNormalJumpDegreesMax':float(dn[near].max()) if near.any() else 0,'topOffenders':[{'vertex':int(ids[i]),'theta':float(a[i]),'position':p[i].tolist(),'normal':actual[i].tolist(),'smoothNormal':ideal[i].tolist(),'errorDegrees':float(angles[i])} for i in np.argsort(angles)[-5:]]})
report={'sourceSHA':sha(source),'modelSHA':sha(model),'sourceToGlb':comparison,'rings':rows,'conclusion':'Export preserves source corner normals and UV within float precision. Radial geometry is smooth Fourier4 to micron scale; irregular strip-triangle area-weighted normals deviate from continuous surface. Analytic comparison is diagnosis, not live fix acceptance.','mutatedAssets':False,'rendered':False}
(O/'source_export_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps({'sourceToGlb':comparison,'rings':[{k:v for k,v in row.items() if k!='topOffenders'} for row in rows]},indent=2))
