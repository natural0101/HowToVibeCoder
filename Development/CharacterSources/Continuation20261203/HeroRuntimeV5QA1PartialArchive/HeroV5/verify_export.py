"""Independent GLB delta proof: all32 non-head modules, rig and hardware exact."""
from pathlib import Path
import json,struct,hashlib,copy
import numpy as np
S=Path(__file__).parent;sha=lambda b:hashlib.sha256(b).hexdigest()
class Glb:
 def __init__(self,path):
  raw=path.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];self.d=json.loads(raw[20:20+ln]);self.buf=raw[28+ln:];self.nodes={n['name']:n for n in self.d['nodes']};self.sha=sha(raw)
 def a(self,i):
  a=self.d['accessors'][i];v=self.d['bufferViews'][a['bufferView']];dt={5126:'<f4',5123:'<u2',5125:'<u4',5121:'u1'}[a['componentType']];n={'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16,'SCALAR':1}[a['type']]
  return np.ndarray((a['count'],n),dtype=dt,buffer=self.buf,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',np.dtype(dt).itemsize*n),np.dtype(dt).itemsize)).copy()
 def texture(self,i):
  t=self.d['textures'][i];image=self.d['images'][t['source']];v=self.d['bufferViews'][image['bufferView']]
  return {'imageSHA':sha(self.buf[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]),'sampler':self.d['samplers'][t['sampler']] if 'sampler' in t else None}
 def material(self,i):
  def convert(x):
   if isinstance(x,list):return [convert(v) for v in x]
   if isinstance(x,dict):return {k:self.texture(v) if k=='index' else convert(v) for k,v in x.items()}
   return x
  return convert(self.d['materials'][i])
 def primitives(self,name):return self.d['meshes'][self.nodes[name]['mesh']]['primitives']
old=Glb(S.parent/'hero_runtime_v4/Models/Hero90s_Unity.glb');new=Glb(S/'Models/Hero90s_Unity.glb')
assert old.nodes.keys()==new.nodes.keys()
for name,n in old.nodes.items():
 other=new.nodes[name]
 for key in ('translation','rotation','scale','matrix'):assert n.get(key)==other.get(key),(name,key)
 assert [old.d['nodes'][i]['name'] for i in n.get('children',[])]==[new.d['nodes'][i]['name'] for i in other.get('children',[])]
assert len(old.d['skins'])==len(new.d['skins'])==1
os=old.d['skins'][0];ns=new.d['skins'][0]
assert [old.d['nodes'][i]['name'] for i in os['joints']]==[new.d['nodes'][i]['name'] for i in ns['joints']]
assert np.array_equal(old.a(os['inverseBindMatrices']),new.a(ns['inverseBindMatrices']))
modules=[n for n in new.nodes if n.startswith('MODULE_')];assert len(modules)==33
rows=[]
for name in modules:
 a=old.primitives(name);b=new.primitives(name);assert len(a)==len(b)
 if name=='MODULE_Head':continue
 for x,y in zip(a,b):
  assert x['attributes'].keys()==y['attributes'].keys()
  for key in x['attributes']:assert np.array_equal(old.a(x['attributes'][key]),new.a(y['attributes'][key])),(name,key)
  assert np.array_equal(old.a(x['indices']),new.a(y['indices'])),(name,'indices')
  assert old.material(x['material'])==new.material(y['material']),(name,'material')
 rows.append({'module':name,'allAttributesIndicesMaterialTexturesExact':True})
for p in new.primitives('MODULE_Head'):
 for key in p['attributes']:assert np.isfinite(new.a(p['attributes'][key])).all(),key
 ws=new.a(p['attributes']['WEIGHTS_0']);assert np.max(np.abs(ws.sum(1)-1))<2e-6
 pts=new.a(p['attributes']['POSITION']);indices=new.a(p['indices']).reshape(-1,3);area=np.linalg.norm(np.cross(pts[indices[:,1]]-pts[indices[:,0]],pts[indices[:,2]]-pts[indices[:,0]]),axis=1)*.5
 assert area.min()>1e-12
config=json.loads((S/'Config/hero_shotgun_grip_v16.json').read_text());baseline=json.loads((S.parent/'hero_runtime_v4/Config/hero_shotgun_grip_v16.json').read_text());want=copy.deepcopy(baseline);want['modelSha256']=new.sha;assert config==want
assert config['version']==2 and len(config['rigidAttachments'])==3 and sum(len(r['vertices']) for r in config['rigidAttachments'])==9
for name in ('HeroWeaponPoseDriver.cs','HeroRigidAttachments.cs','HeroRigidAttachments.cs.meta'):assert (S/name).read_bytes()==(S.parent/'hero_runtime_v4'/name).read_bytes()
assert len(new.d['skins'][0]['joints'])==49 and sum(len(m['primitives']) for m in new.d['meshes'])==39 and not new.d.get('animations')
report={'pass':True,'modelSHA':new.sha,'baselineModelSHA':old.sha,'unchangedModules':rows,'rigNodesRestTransformsHierarchyBindMatricesExact':True,'configChangeOnly':'modelSha256','rigidAttachmentsAndGripProfileExact':True,'runtimeCodeExactV4':True,'bones':49,'modules':33,'primitives':39,'scope':'GLB export/data delta; root Unity and standalone pending'}
(S/'export_delta_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v if k!='unchangedModules' else len(v) for k,v in report.items()}))
