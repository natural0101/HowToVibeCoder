from pathlib import Path
import os,json,struct,hashlib,datetime
os.environ['OMP_NUM_THREADS']='2';os.environ['OPENBLAS_NUM_THREADS']='2'
import numpy as np
B=Path(__file__).parent;S=B.parent.parent/'env03_security';R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def glb(path):
 raw=path.read_bytes();n=struct.unpack_from('<I',raw,12)[0];g=json.loads(raw[20:20+n]);binary=raw[28+n:]
 def read(i):
  a=g['accessors'][i];v=g['bufferViews'][a['bufferView']];code={5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']];dim={'VEC3':3,'VEC2':2,'VEC4':4,'SCALAR':1}[a['type']];fmt='<'+code*dim;stride=v.get('byteStride',struct.calcsize(fmt));start=v.get('byteOffset',0)+a.get('byteOffset',0)
  return np.array([struct.unpack_from(fmt,binary,start+j*stride) for j in range(a['count'])])
 parts={}
 for mesh in g['meshes']:
  for p in mesh['primitives']:
   name=g['materials'][p['material']]['name'];assert name not in parts
   parts[name]={'p':read(p['attributes']['POSITION']),'n':read(p['attributes']['NORMAL']),'i':read(p['indices']).reshape(-1).astype(int)}
 return g,parts
installation=json.loads((S/'window_clearance_v1/installation.json').read_text(encoding='utf-8-sig'))
for entry in installation['entries']:assert sha(R/entry['target'])==entry['after']
old_path=S/'window_clearance_v1/rollback/f2_window_bay.glb';new_path=R/'Assets/Models/Floor2_CAD/f2_window_bay.glb'
old,op=glb(old_path);new,np_=glb(new_path)
assert old['materials']==new['materials'] and not old.get('textures') and not new.get('textures')
assert np.array_equal(op['Architectural glass']['p'],np_['Architectural glass']['p']) and np.array_equal(op['Architectural glass']['n'],np_['Architectural glass']['n']) and np.array_equal(op['Architectural glass']['i'],np_['Architectural glass']['i'])
a=op['Black anodized frame'];b=np_['Black anodized frame']
def triangles(part,lower=False):
 p=part['p'][part['i'].reshape(-1,3)];n=part['n'][part['i'].reshape(-1,3)]
 if lower:
  keep=p[:,:,1].max(1)<4.2;p=p[keep];n=n[keep]
 return sorted(tuple(np.round(np.concatenate([v,w],axis=1).reshape(-1),6)) for v,w in zip(p,n))
assert triangles(a,True)==triangles(b,True)
def topinfo(part):
 p=part['p'][part['p'][:,1]>4.3];return {'min_y':float(p[:,1].min()),'max_y':float(p[:,1].max()),'unique_y':np.unique(np.round(p[:,1],6)).tolist()}
before=topinfo(a);after=topinfo(b)
assert abs(before['min_y']-4.34)<1e-5 and abs(after['min_y']-4.32)<1e-5 and abs(before['max_y']-after['max_y'])<1e-6
tri_count=sum(len(p['i'])//3 for p in np_.values());assert tri_count==940
# Position weld for topological edge incidence, independent of UV/normal splits.
edges={}
for part in np_.values():
 for tri in part['p'][part['i'].reshape(-1,3)]:
  v=[tuple(np.round(x,6)) for x in tri]
  for i in range(3):
   key=tuple(sorted((v[i],v[(i+1)%3])));edges[key]=edges.get(key,0)+1
nonmanifold=sum(count!=2 for count in edges.values());assert nonmanifold==0
phase=json.loads((S/'window_installed_phase_receipt.json').read_text(encoding='utf-8-sig'))
assert phase['sourceFilesUnchanged'] and phase['consoleBefore']['errors']==0 and phase['consoleAfter']['errors']==0
receipt={'status':'INSTALLED_WINDOW_TRANSOM_GEOMETRY_VERIFIED','created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'source_entries':installation['entries'],'old_glb_sha256':sha(old_path),'installed_glb_sha256':sha(new_path),'glass_positions_normals_indices_exact':True,'materials_exact':True,'no_textures':True,'lower_frame_geometry_normals_exact_rounded_1e6':True,'triangles':tri_count,'non_manifold_welded_edges':nonmanifold,'top_transom_before':before,'top_transom_after':after,'precise_change':'Generator upper transom center4.37->4.36m and height.06->.08m, preserving top4.40m. Lower plane4.34->4.32m separates by20mm from ceiling soffit4.34m. Bottom transom unchanged.','source_cause':'Actual renderer ray and primitive isolation identify Black anodized frame underside at coplanar ceiling junction, not glass or static batching.','source_unchanged_during_root_capture':True,'console_before':phase['consoleBefore'],'console_after':phase['consoleAfter'],'legacy_phase_status':'TRANSIENT_NORMAL_AB_CAPTURED_REVIEW_PENDING is inherited helper wording; root acceptance recorded separately, never rewritten.','standalone_accepted':False,'whole_ENV03_closed':False,'worker_Assets_writes':False}
(B/'geometry_verification.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8')
print(json.dumps(receipt,indent=2))
