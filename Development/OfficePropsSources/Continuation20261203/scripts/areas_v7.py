from pathlib import Path
import struct,json,numpy as np
out=[]
for level in range(1):
 p=Path(f'office_props_20261203/clean_atlas_v7/cloud_clean_LOD{level}.glb');b=p.read_bytes();s=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+s]);raw=b[28+s:]
 def arr(i):
  a=d['accessors'][i];v=d['bufferViews'][a['bufferView']];return np.frombuffer(raw,{5126:'<f4',5125:'<u4',5123:'<u2'}[a['componentType']],count=a['count']*{'VEC3':3,'SCALAR':1}[a['type']],offset=v.get('byteOffset',0)+a.get('byteOffset',0))
 pr=d['meshes'][0]['primitives'][0];v=arr(pr['attributes']['POSITION']).reshape(-1,3);f=arr(pr['indices']).reshape(-1,3)
 _,ix=np.unique(v,axis=0,return_inverse=True);w=ix[f];edges=np.sort(np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]),axis=1);u,ct=np.unique(edges,axis=0,return_counts=True)
 cross=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]);area=np.linalg.norm(cross,axis=1)
 uf,cnt=np.unique(np.sort(w,axis=1),axis=0,return_counts=True)
 print('SMALLEST_AREAS',np.sort(area)[:10].tolist());print('DETAIL',{'zero_area':int((area<1e-12).sum()),'duplicate_welded_faces':int((cnt-1).sum()),'vertices':len(v),'welded_vertices':len(np.unique(ix)),'area':float(area.sum())})
 out.append({'level':level,'welded_boundary_edges':int((ct==1).sum()),'welded_nonmanifold_edges':int((ct>2).sum()),'coincident_weld_precision_m':1e-6})
Path('office_props_20261203/clean_atlas_v7/cloud_topology_exact_LOD0.json').write_text(json.dumps(out,indent=2));print(json.dumps(out))
