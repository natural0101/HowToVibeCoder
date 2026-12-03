from pathlib import Path
import json,struct,io,hashlib,numpy as np
from PIL import Image
root=Path('work/colab/office_props_20261203/clean_atlas_v7')
def load(path):
    raw=path.read_bytes();assert struct.unpack_from('<III',raw)==(0x46546c67,2,len(raw))
    size=struct.unpack_from('<I',raw,12)[0];d=json.loads(raw[20:20+size]);binary=raw[28+size:]
    def array(i):
        a=d['accessors'][i];v=d['bufferViews'][a['bufferView']]
        dt={5126:'<f4',5125:'<u4',5123:'<u2'}[a['componentType']]
        width={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
        return np.frombuffer(binary,dtype=dt,count=a['count']*width,offset=v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(a['count'],width)
    return raw,d,binary,array
reports=[]
for level in range(3):
    path=root/f'office_boucle_chair_LOD{level}.glb';raw,d,data,array=load(path)
    _,src,_,source_array=load(root/f'cloud_clean_LOD{level}.glb')
    p=d['meshes'][0]['primitives'][0];sp=src['meshes'][0]['primitives'][0]
    v=array(p['attributes']['POSITION']);n=array(p['attributes']['NORMAL']);uv=array(p['attributes']['TEXCOORD_0']);f=array(p['indices']).reshape(-1,3)
    assert all(np.isfinite(a).all() for a in [v,n,uv]) and f.max()<len(v)
    assert np.array_equal(n,source_array(sp['attributes']['NORMAL']))
    assert np.array_equal(uv,source_array(sp['attributes']['TEXCOORD_0']))
    assert np.array_equal(f,source_array(sp['indices']).reshape(-1,3))
    assert abs(float(v[:,1].min()))<1e-7 and abs(float(v[:,1].max())-.874)<1e-6
    assert len(d['images'])==1 and len(d['textures'])==1
    bv=d['bufferViews'][d['images'][0]['bufferView']];tex=Image.open(io.BytesIO(data[bv['byteOffset']:bv['byteOffset']+bv['byteLength']]))
    assert tex.size==((2048,2048) if level==0 else (1024,1024))
    mat=d['materials'][0]['pbrMetallicRoughness'];assert mat['metallicFactor']==0 and mat['roughnessFactor']==.88
    assert 'metallicRoughnessTexture' not in mat
    cross=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]);area=np.linalg.norm(cross,axis=1)
    vn=n[f].mean(axis=1);dot=(cross*vn).sum(axis=1)
    assert not (area<1e-12).any()
    # Sample seven interior barycentric locations; quantifies atlas padding leakage.
    pixels=np.asarray(tex.convert('RGB'));black=[]
    for bary in [[1/3]*3,[.6,.2,.2],[.2,.6,.2],[.2,.2,.6],[.8,.1,.1],[.1,.8,.1],[.1,.1,.8]]:
        sample=(uv[f]*np.array(bary)[None,:,None]).sum(axis=1)
        x=np.clip((sample[:,0]*tex.width).astype(int),0,tex.width-1)
        y=np.clip(((1-sample[:,1])*tex.height).astype(int),0,tex.height-1)
        black.append(float(area[pixels[y,x].max(axis=1)<35].sum()/area.sum()))
    reports.append({'file':path.name,'bytes':len(raw),'triangles':len(f),'texture':list(tex.size),'height_m':.874,'finite_attributes':True,'normals_uv_indices_preserved':True,'negative_normal_dot_area_fraction':float(area[dot<0].sum()/area.sum()),'black_atlas_area_fraction_samples':black,'sha256':hashlib.sha256(raw).hexdigest()})
(root/'FINAL_CHECK.json').write_text(json.dumps(reports,indent=2));print(json.dumps(reports,indent=2))
