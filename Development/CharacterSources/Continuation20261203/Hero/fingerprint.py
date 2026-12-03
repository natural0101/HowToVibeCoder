from pathlib import Path
import json,struct,hashlib,sys
S=Path(__file__).parent;data=(S/'Hero_Modular.glb').read_bytes();jlen=struct.unpack_from('<I',data,12)[0];g=json.loads(data[20:20+jlen]);blob=data[28+jlen:]
sizes={5120:1,5121:1,5122:2,5123:2,5125:4,5126:4};counts={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def raw(i):
 a=g['accessors'][i];v=g['bufferViews'][a['bufferView']];step=sizes[a['componentType']]*counts[a['type']];stride=v.get('byteStride',step);start=v.get('byteOffset',0)+a.get('byteOffset',0)
 return b''.join(blob[start+n*stride:start+n*stride+step] for n in range(a['count']))
result={}
for n in g['nodes']:
 if 'mesh' not in n:continue
 h=hashlib.sha256()
 for p in g['meshes'][n['mesh']]['primitives']:
  h.update(raw(p['indices']))
  for k,i in sorted(p['attributes'].items()):h.update(k.encode());h.update(raw(i))
 result[n['name']]=h.hexdigest()
out=S/(sys.argv[1] if len(sys.argv)>1 else 'fingerprint.json');out.write_text(json.dumps(result,indent=2));print(json.dumps(result,indent=2))
