from pathlib import Path
import json,struct,hashlib,io
from PIL import Image
S=Path(__file__).parent
rows=[]
for p in sorted((S/'models').glob('*.glb')):
 b=p.read_bytes();j=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]]);blob=b[28+struct.unpack_from('<I',b,12)[0]:]
 r=json.loads(p.with_suffix('.json').read_text());assert hashlib.sha256(b).hexdigest()==r['sha256'];assert not any(m.get('doubleSided',False) for m in j['materials'])
 images=[];bc=raw=0;seen=set()
 for im in j.get('images',[]):
  v=j['bufferViews'][im['bufferView']];data=blob[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']];sha=hashlib.sha256(data).hexdigest()
  if sha in seen:continue
  seen.add(sha);image=Image.open(io.BytesIO(data));w,h=image.size;images.append(dict(name=im.get('name'),width=w,height=h))
  while True:
   bc+=((w+3)//4)*((h+3)//4)*16;raw+=w*h*4
   if w==h==1:break
   w=max(1,w//2);h=max(1,h//2)
 r.update(textures=images,bc7MipBytes=bc,rgba32MipBytes=raw,stagedModel=str(p.relative_to(S)),meshCount=len(j['meshes']),boneCount=len(j.get('skins',[{'joints':[]}])[0]['joints']))
 if p.stem.startswith('fps_'):assert r['triangles']<=25000 and bc<=2*1024*1024,r
 if p.stem=='weapon_belt_90s':assert bc<=2*1024*1024,(p,bc)
 rows.append(r)
(S/'manifest.json').write_text(json.dumps(dict(status='STAGED_ONLY',assets=rows),indent=2))
print('MANIFEST_READY',len(rows),'models',sum(r['bytes'] for r in rows),'bytes')
