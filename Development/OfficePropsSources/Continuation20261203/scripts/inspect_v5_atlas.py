from pathlib import Path
import struct,json,io
from PIL import Image
p=Path('office_props_20261203/clean_atlas_v5/cloud_clean_LOD0.glb')
b=p.read_bytes();s=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+s]);data=b[28+s:]
for i,img in enumerate(d['images']):
 v=d['bufferViews'][img['bufferView']];im=Image.open(io.BytesIO(data[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]))
 im.save(p.parent/f'atlas_LOD0_{i}.png')
print({'materials':d['materials'],'accessors':[(a['type'],a['count']) for a in d['accessors']]})
