from pathlib import Path
import sys,os,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,struct,hashlib
s=Path(__file__).parent;base=s.parent.parent/'models/candidates';out=base/'viktoria_inner_shirt_fit_v11d_20261203'
class GLB:
 def __init__(self,p):
  self.path=p;self.b=p.read_bytes();n=struct.unpack_from('<I',self.b,12)[0];self.j=json.loads(self.b[20:20+n]);self.bin=self.b[28+n:]
 def acc(self,i):
  a=self.j['accessors'][i];v=self.j['bufferViews'][a['bufferView']];dtype={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']];dim={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']];sz=np.dtype(dtype).itemsize;return np.ndarray((a['count'],dim),dtype=dtype,buffer=self.bin,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',dim*sz),sz)).copy()
 def mesh(self,name):
  node=next(x for x in self.j['nodes'] if x.get('name')==name);return self.j['meshes'][node['mesh']]
old=GLB(base/'viktoria_collar_v7b_time0_20261203/Viktoria_LOD0_Idle_Time0.glb');new=GLB(out/'Viktoria_LOD0_Idle_Time0.glb');rows=[]
for node in old.j['nodes']:
 name=node.get('name')
 if 'mesh' not in node:continue
 a=old.mesh(name);b=new.mesh(name);assert len(a['primitives'])==len(b['primitives'])
 equal=[]
 for x,y in zip(a['primitives'],b['primitives']):
  equal.append(np.array_equal(old.acc(x['indices']),new.acc(y['indices'])) and x['material']==y['material'] and x['attributes'].keys()==y['attributes'].keys() and all(np.array_equal(old.acc(x['attributes'][k]),new.acc(y['attributes'][k])) for k in x['attributes']))
 rows.append({'name':name,'allExportedMeshAttributesByteEqual':all(equal)})
 if name not in ['Jacket_Body','Jacket_Collar','Hand_L','Hand_R','Shirt_Cuff_L','Shirt_Cuff_R','Jacket_Sleeve_L','Jacket_Sleeve_R','Shirt_Body']:assert all(equal),name
assert old.j['materials']==new.j['materials']
assert len(new.j['skins'])==len(old.j['skins'])==1
assert sum('mesh' in n and 'skin' in n for n in new.j['nodes'])==29
for a,b in zip(old.j['skins'],new.j['skins']):
 assert a['joints']==b['joints'] and len(b['joints'])==49;assert np.array_equal(old.acc(a['inverseBindMatrices']),new.acc(b['inverseBindMatrices']))
# Match animation channel semantics and numeric times/output samples.
a=old.j['animations'][0];b=new.j['animations'][0];assert a['channels']==b['channels'];assert len(a['samplers'])==len(b['samplers']);time_ranges=[]
for x,y in zip(a['samplers'],b['samplers']):
 assert np.array_equal(old.acc(x['output']),new.acc(y['output']));t=new.acc(y['input']);time_ranges.append([float(t.min()),float(t.max())]);assert t.min()==0 and abs(t.max()-3)<1e-6
report={'status':'SCOPED_EXPORT_STRUCTURAL_PASS_VISUAL_PENDING','newSha256':hashlib.sha256(new.b).hexdigest(),'unchanged20ModulesAllExportedAttributesIdentical':True,'meshRows':rows,'materialsExact':True,'all29ModulesShareExact49JointSkinAndBindMatrices':True,'animationOutputsExact':True,'animationTimesZeroToThree':True,'animationSamplerTimeRanges':time_ranges}
(out/'export_regression_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k not in ['meshRows','animationSamplerTimeRanges']},indent=2))
