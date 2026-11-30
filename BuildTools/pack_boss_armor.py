"""Attach the Blender armor to the unchanged Stage D skeleton and animation samplers."""
import struct,json,pathlib,tempfile,numpy as np
D=pathlib.Path(tempfile.gettempdir())
def read(name):
 b=(D/name).read_bytes(); n=struct.unpack_from('<I',b,12)[0];return json.loads(b[20:20+n]),bytearray(b[28+n:])
j,raw=read(pathlib.Path('3D_Handoff_Floor1/09_stage_d_rigged/f1_boss_ai_agent_v01.glb').resolve());g,data=read('mech-shell.glb')
pr=g['meshes'][0]['primitives'];print('tris',sum(g['accessors'][p['indices']]['count']//3 for p in pr))
def arr(g,d,idx):
 a=g['accessors'][idx];v=g['bufferViews'][a['bufferView']];dt={5121:'u1',5123:'<u2',5126:'<f4',5125:'<u4'}[a['componentType']];dim={'VEC4':4,'VEC3':3,'SCALAR':1,'VEC2':2,'MAT4':16}[a['type']]
 return np.ndarray((a['count'],dim),dt,d,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',np.dtype(dt).itemsize*dim),np.dtype(dt).itemsize))
ids=[j['nodes'][i]['name'] for i in j['skins'][0]['joints']]
lut=np.array([ids.index(g['nodes'][i]['name']) for i in g['skins'][0]['joints']])
for idx in {p['attributes']['JOINTS_0'] for p in pr}:
 a=arr(g,data,idx);a[:]=lut[a]
for p in pr:
 w=arr(g,data,p['attributes']['WEIGHTS_0']);assert (w[:,0]==1).all() and (w[:,1:]==0).all()
# keep only source skin and animation payloads, preserving their raw bytes
from copy import deepcopy
base=deepcopy(j);new=bytearray();j['accessors']=[];j['bufferViews']=[]
def view(blob):
 new.extend(bytes((-len(new))%4));i=len(j['bufferViews']);j['bufferViews'].append(dict(buffer=0,byteOffset=len(new),byteLength=len(blob)));new.extend(blob);return i
cache={}
def acc(idx):
 if idx not in cache:
  a=deepcopy(base['accessors'][idx]);v=base['bufferViews'][a['bufferView']];o=v.get('byteOffset',0);a['bufferView']=view(raw[o:o+v['byteLength']]);cache[idx]=len(j['accessors']);j['accessors'].append(a)
 return cache[idx]
j['skins'][0]['inverseBindMatrices']=acc(j['skins'][0]['inverseBindMatrices'])
for anim in j['animations']:
 for s in anim['samplers']:
  for k in ['input','output']:s[k]=acc(s[k])
new.extend(bytes((-len(new))%4));offset=len(new);new.extend(data);vo=len(j['bufferViews']);ao=len(j['accessors'])
for v in g['bufferViews']:v['byteOffset']=offset+v.get('byteOffset',0);j['bufferViews'].append(v)
for a in g['accessors']:a['bufferView']+=vo;j['accessors'].append(a)
for p in pr:
 p['indices']+=ao
 for k in p['attributes']:p['attributes'][k]+=ao
for k in ['meshes','materials','textures','images','samplers','extensionsUsed']:
 if k in g:j[k]=g[k]
 else:j.pop(k,None)
for im in j['images']:im['bufferView']+=vo
new.extend(bytes((-len(new))%4));j['buffers']=[dict(byteLength=len(new))];jb=json.dumps(j,separators=(',',':')).encode();jb+=b' '*((-len(jb))%4)
b=struct.pack('<4sIIII',b'glTF',2,28+len(jb)+len(new),len(jb),0x4e4f534a)+jb+struct.pack('<II',len(new),0x004e4942)+new
for path in [next(pathlib.Path('Assets').rglob('f1_boss_ai_agent_v01.glb')),next(pathlib.Path('3D_Handoff_Floor1/04_out_glb_from_3d_chat').glob('f1_boss_ai_agent_v01.glb'))]:path.write_bytes(b)
