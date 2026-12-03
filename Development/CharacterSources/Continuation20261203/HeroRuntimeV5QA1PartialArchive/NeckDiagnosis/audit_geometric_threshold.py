"""Reproduce Unity Vector3.normalized threshold in transient geometric A/B."""
from pathlib import Path
import json,struct,hashlib,collections,numpy as np
O=Path(__file__).parent;source=O.parent/'hero_runtime_v5/Models/Hero90s_Unity.glb';raw=source.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);buf=raw[28+ln:]
def data(i):
 a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']];dt={5126:'<f4',5123:'<u2',5125:'<u4',5121:'u1'}[a['componentType']];n={'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16,'SCALAR':1}[a['type']]
 return np.ndarray((a['count'],n),dtype=dt,buffer=buf,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',np.dtype(dt).itemsize*n),np.dtype(dt).itemsize)).copy()
node=next(n for n in doc['nodes'] if n.get('name')=='MODULE_Head');mesh=doc['meshes'][node['mesh']];positions=[];triangles=[];spans=[];offset=0
for primitive in mesh['primitives']:
 p=data(primitive['attributes']['POSITION']);p[:,0]*=-1;ix=data(primitive['indices']).reshape(-1,3)[:,[0,2,1]]+offset
 positions.append(p);triangles.append(ix);spans.append((doc['materials'][primitive['material']]['name'],offset,offset+len(p)));offset+=len(p)
p=np.concatenate(positions);acc=np.zeros_like(p,dtype=np.float32)
for ix in triangles:
 ns=np.cross(p[ix[:,1]]-p[ix[:,0]],p[ix[:,2]]-p[ix[:,0]])
 for k in range(3):np.add.at(acc,ix[:,k],ns)
groups=collections.defaultdict(list)
for i,point in enumerate(p):groups[tuple(np.rint(point*1e6).astype(int))].append(i)
sums=np.zeros_like(acc)
for ids in groups.values():sums[ids]=acc[ids].sum(0,dtype=np.float32)
mag=np.linalg.norm(sums,axis=1);rows=[]
for name,start,end in spans:
 ids=np.arange(start,end);small=ids[(mag[ids]>0)&(mag[ids]<=1e-5)];zero=ids[mag[ids]==0]
 rows.append({'material':name,'vertices':end-start,'wouldBecomeZeroNormalAtUnityEpsilon':len(small)+len(zero),'nonzeroButBelowUnityEpsilon':len(small),'exactCancellation':len(zero),'minimumAccumulatedNormalMagnitude':float(mag[ids].min()),'examples':[{'position':p[i].tolist(),'magnitude':float(mag[i])} for i in small[:12]]})
report={'modelSHA':hashlib.sha256(raw).hexdigest(),'headVertices':len(p),'UnityVector3NormalizationEpsilon':1e-5,'rows':rows,'diagnosis':'Transient geometric-normal A/B uses Vector3.normalized on raw triangle area sums. Small valid triangles fall below Unity1e-5 and become zero normals; this diagnostic mode is invalid and must not be adopted. Production source normals are unit length.','sourceOrAssetsChanged':False}
(O/'geometric_threshold_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps({**report,'rows':[{k:v for k,v in r.items() if k!='examples'} for r in rows]},indent=2))
