from pathlib import Path
import json,struct,hashlib,shutil,sys
sys.path=[p for p in sys.path if p and Path(p).resolve()!=Path.cwd().resolve()]
import numpy as np
O=Path(__file__).parent.parent/'hero_garment_v17';P=O/'package_review_r9';S=Path(__file__).parent;raw=(P/'Hero90s_Unity.glb').read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);buf=raw[28+ln:]
def accessor(i):
 a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']];dt={5126:'<f4',5123:'<u2',5125:'<u4',5121:'u1'}[a['componentType']];n={'VEC3':3,'VEC4':4,'MAT4':16,'SCALAR':1}[a['type']]
 return np.ndarray((a['count'],n),dtype=dt,buffer=buf,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',np.dtype(dt).itemsize*n),np.dtype(dt).itemsize)).copy()
node=next(n for n in doc['nodes'] if n.get('name')=='MODULE_JacketBody');assert not any(k in node for k in ['matrix','translation','rotation','scale']),node
primitive=doc['meshes'][node['mesh']]['primitives'][0];assert len(doc['meshes'][node['mesh']]['primitives'])==1
positions=accessor(primitive['attributes']['POSITION']);positions[:,0]*=-1
joints=accessor(primitive['attributes']['JOINTS_0']);ws=accessor(primitive['attributes']['WEIGHTS_0']);skin=doc['skins'][node['skin']];names=[doc['nodes'][i]['name'] for i in skin['joints']]
profile=json.loads((P/'hero_shotgun_grip_v16.json').read_text());source=json.loads((O/'review_r9/button_attachments.json').read_text());attachments=[];audit=[]
for row in source['attachments']:
 dest={'module':row['module'],'supportModule':row['supportModule'],'barycentric':dict(zip('xyz',row['barycentric'])),'vertices':[]}
 for point in row['vertices']:
  x,y,z=point['position'];want=np.array([-x,z,-y]);ds=np.linalg.norm(positions-want,axis=1);idx=int(np.argmin(ds));assert ds[idx]<.00002
  w={names[int(i)]:float(v) for i,v in zip(joints[idx],ws[idx]) if v>1e-7};expected={n:v for n,v in point['weights'].items() if v>.0001};total=sum(expected.values());expected={n:v/total for n,v in expected.items()};error=max(abs(w.get(n,0)-expected.get(n,0)) for n in set(w)|set(expected));assert error<1e-5,(w,expected)
  dest['vertices'].append({'position':dict(zip('xyz',map(float,positions[idx]))),'influences':[{'bone':n,'weight':v} for n,v in w.items()]});audit.append({'module':row['module'],'exportVertex':idx,'positionErrorM':float(ds[idx]),'weightError':error})
 attachments.append(dest)
profile['version']=2;profile['rigidAttachments']=attachments
(S/'Config').mkdir(exist_ok=True);(S/'Models').mkdir(exist_ok=True)
(S/'Config/hero_shotgun_grip_v16.json').write_text(json.dumps(profile,indent=2));shutil.copy2(P/'Hero90s_Unity.glb',S/'Models/Hero90s_Unity.glb')
(S/'attachment_export_audit.json').write_text(json.dumps({'pass':True,'points':audit,'source':'Exact exported GLB positions/JOINTS_0/WEIGHTS_0; <=4 normalized weights','modelSha256':profile['modelSha256']},indent=2));print('Profile v2 and9export-matched support points prepared')
# Additional independent exported neutral-bind contract for rigid renderers.
def local(n):
 if 'matrix' in n:return np.array(n['matrix']).reshape(4,4).T
 x,y,z,w=n.get('rotation',[0,0,0,1]);m=np.eye(4);m[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])@np.diag(n.get('scale',[1,1,1]));m[:3,3]=n.get('translation',[0,0,0]);return m
parents={c:i for i,n in enumerate(doc['nodes']) for c in n.get('children',[])};cache={}
def world(i):
 if i not in cache:cache[i]=(world(parents[i]) if i in parents else np.eye(4))@local(doc['nodes'][i])
 return cache[i]
fixtures=[];proof=[]
for row in attachments:
 i=next(i for i,n in enumerate(doc['nodes']) if n.get('name')==row['module']);n=doc['nodes'][i];pr=doc['meshes'][n['mesh']]['primitives'][0];p=accessor(pr['attributes']['POSITION']);p[:,0]*=-1
 fixtures.append({'module':row['module'],'vertices':[dict(zip('xyz',map(float,v))) for v in p]})
 sk=doc['skins'][n['skin']];ibms=accessor(sk['inverseBindMatrices']);err=max(float(np.abs(world(j)@ibms[k].reshape(4,4).T-world(i)).max()) for k,j in enumerate(sk['joints']));assert err<2e-6
 proof.append({'module':row['module'],'neutralBoneSkinMatrixVersusMeshNodeError':err,'meshNodeIdentityError':float(np.abs(world(i)-np.eye(4)).max())})
(S/'tests/button_mesh_fixture.json').write_text(json.dumps(fixtures));(S/'neutral_rigid_bind_audit.json').write_text(json.dumps({'pass':True,'scope':'Exported mesh positions are already neutral bind-local; a MeshRenderer on the original node adds no skin bind offset','modules':proof},indent=2));print('Neutral mesh/bind audit passed')
