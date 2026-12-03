"""Read-only GLB structural check; does not launch Blender or render."""
import json,struct,hashlib,sys
from pathlib import Path
import numpy as np
out=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).parents[1]/'candidates/viktoria_modular_cpu_20261203'
reports=[]
for path in sorted(out.glob('*.glb')):
    raw=path.read_bytes();magic,version,total=struct.unpack_from('<4sII',raw)
    assert magic==b'glTF' and version==2 and total==len(raw),path.name
    at=12;doc=None;binary=None
    while at<len(raw):
        length,kind=struct.unpack_from('<II',raw,at);data=raw[at+8:at+8+length];at+=8+length
        if kind==0x4e4f534a:doc=json.loads(data)
        elif kind==0x004e4942:binary=data
    assert doc is not None and binary is not None
    assert all('uri' not in image for image in doc.get('images',[])),path.name
    def array(ai):
        accessor=doc['accessors'][ai];view=doc['bufferViews'][accessor['bufferView']]
        assert view.get('byteOffset',0)+view['byteLength']<=len(binary)
        dtype={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[accessor['componentType']]
        size={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[accessor['type']]
        offset=view.get('byteOffset',0)+accessor.get('byteOffset',0);item=np.dtype(dtype).itemsize
        return np.ndarray((accessor['count'],size),dtype=dtype,buffer=binary,offset=offset,strides=(view.get('byteStride',size*item),item))
    vertices=triangles=0
    for mesh in doc['meshes']:
        for primitive in mesh['primitives']:
            pos=array(primitive['attributes']['POSITION']);assert np.isfinite(pos).all(),path.name
            vertices+=len(pos)
            if 'indices' in primitive:
                ix=array(primitive['indices']);assert int(ix.max())<len(pos)
                if primitive.get('mode',4)==4:triangles+=len(ix)//3
    reports.append({'file':path.name,'sha256':hashlib.sha256(raw).hexdigest(),'bytes':len(raw),'meshes':len(doc['meshes']),'vertices_with_material_splits':vertices,'triangles':triangles,'embedded_images':len(doc.get('images',[])),'finite_positions':True,'valid_indices':True})
preserved=[]
for path in (out/'preserved_modules').glob('*.glb'):
    current=out.parent/'viktoria_mpfb/modules'/path.name
    unchanged=path.read_bytes()==current.read_bytes();assert unchanged,path.name
    preserved.append({'file':path.name,'matches_current_source':unchanged})
report={'status':'STRUCTURE_CHECKED_NOT_VISUALLY_REVIEWED','files':reports,'preserved_modules':preserved}
(out/'structural_check.json').write_text(json.dumps(report,indent=2))
print(json.dumps({'checked_files':len(reports),'preserved_modules':len(preserved),'finite_positions':True,'valid_indices':True,'visual_status':'UNREVIEWED'}))
