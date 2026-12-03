"""Independent actual Unity sharedMesh dump versus frozen exported attributes."""
from pathlib import Path
import json,struct,hashlib,numpy as np
O=Path(__file__).parent;source=O.parent/'hero_runtime_v5/Models/Hero90s_Unity.glb';raw=source.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);buf=raw[28+ln:]
dump=Path(r'C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/hero-runtime-v1/hero-v5-headmesh-live01/headmesh.json');unity=json.loads(dump.read_text());assert unity['modelSha']==hashlib.sha256(raw).hexdigest()
def data(i):
 a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']];dt={5126:'<f4',5123:'<u2',5125:'<u4',5121:'u1'}[a['componentType']];n={'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16,'SCALAR':1}[a['type']]
 return np.ndarray((a['count'],n),dtype=dt,buffer=buf,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',np.dtype(dt).itemsize*n),np.dtype(dt).itemsize)).copy()
node=next(n for n in doc['nodes'] if n.get('name')=='MODULE_Head');mesh=doc['meshes'][node['mesh']]
up=np.array(unity['positions']);un=np.array(unity['normals']);uu=np.array(unity['uv']);offset=0;rows=[]
for primitive,sub in zip(mesh['primitives'],unity['submeshes']):
 attrs=primitive['attributes'];p=data(attrs['POSITION']);n=data(attrs['NORMAL']);uv=data(attrs['TEXCOORD_0']);p[:,0]*=-1;n[:,0]*=-1;uv[:,1]=1-uv[:,1];ix=data(primitive['indices']).reshape(-1,3)[:,[0,2,1]]+offset
 mat=doc['materials'][primitive['material']]['name'];assert sub['material']==mat
 count=len(p);ps=up[offset:offset+count];ns=un[offset:offset+count];us=uu[offset:offset+count]
 pe=float(np.max(np.abs(p-ps)));ne=float(np.max(np.abs(n-ns)));ue=float(np.max(np.abs(uv-us)))
 actual_indices=np.array(sub['triangles']).reshape(-1,3)
 # Triangle order may rotate cyclically during handedness conversion.
 keys=lambda arr:sorted(tuple(min((tuple(t),tuple(np.roll(t,1)),tuple(np.roll(t,2))))) for t in arr)
 topology=keys(ix)==keys(actual_indices)
 assert pe<1e-7 and ne<1e-7 and ue<1e-7 and topology,(mat,pe,ne,ue,topology)
 lengths=np.linalg.norm(ns,axis=1)
 rows.append({'material':mat,'vertices':count,'maxPositionComponentErrorM':pe,'maxNormalComponentError':ne,'maxUVComponentError':ue,'trianglesMatchWithExpectedHandedness':topology,'normalLengthRange':[float(lengths.min()),float(lengths.max())],'zeroNormals':int((lengths<.5).sum())});offset+=count
assert offset==unity['vertexCount']==12015
report={'pass':True,'actualDumpSource':unity['source'],'modelSHA':unity['modelSha'],'vertices':offset,'materials':rows,'coordinateConversions':['X reflection for position/normal and reversed triangle winding','V flipped for Unity texture convention'],'conclusion':'Actual Unity sharedMesh positions, normals, UVs and triangles match frozen GLB to JSON float precision after coordinate conventions. Residual shading bands originate in source normal field, not changed import UV/normals.','assetsChanged':False}
(O/'actual_unity_import_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
