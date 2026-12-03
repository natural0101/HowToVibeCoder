from pathlib import Path
import json,struct,hashlib
O=Path(__file__).parent.parent/'models/candidates/viktoria_collar_v7b_20261203'
def load(p):
 b=p.read_bytes();n=struct.unpack_from('<I',b,12)[0];return json.loads(b[20:20+n]),b[28+n:]
def fingerprint(j,b):
 def access(i):
  a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];off=v.get('byteOffset',0)+a.get('byteOffset',0);size={5120:1,5121:1,5122:2,5123:2,5125:4,5126:4}[a['componentType']]*{'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']];stride=v.get('byteStride',size)
  return hashlib.sha256(b''.join(b[off+k*stride:off+k*stride+size] for k in range(a['count']))).hexdigest()
 meshes={}
 for node in j['nodes']:
  if 'mesh' in node:meshes[node['name']]=[{'indices':access(p['indices']),'attributes':{k:access(v) for k,v in p['attributes'].items()},'material':j['materials'][p['material']]} for p in j['meshes'][node['mesh']]['primitives']]
 return meshes
rows=[]
for lod in [0,1,2]:
 a,ab=load(O/f'Viktoria_LOD{lod}_Neutral.glb');b,bb=load(O/f'Viktoria_LOD{lod}_Idle.glb');fa=fingerprint(a,ab);fb=fingerprint(b,bb)
 rows.append({'lod':lod,'exactMeshAttributesIndicesAndMaterials':fa==fb,'neutralAnimations':len(a.get('animations',[])),'idleAnimationNames':[x['name'] for x in b['animations']]})
(O/'neutral_animation_binary_check.json').write_text(json.dumps(rows,indent=2));print(rows);assert all(r['exactMeshAttributesIndicesAndMaterials'] and r['neutralAnimations']==0 and r['idleAnimationNames']==['Idle'] for r in rows)
