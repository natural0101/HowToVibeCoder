from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent;exec((s/'verify_scoped_v11d.py').read_text().split('old=GLB(')[0]);oldfolder=base/'viktoria_inner_shirt_fit_v11d_lods_20261203';newfolder=base/'viktoria_lod2_cap_adjacency_v11e_20261203';rows=[]
for filename in ['Viktoria_LOD2_Idle_Time0.glb','Viktoria_LOD2_Neutral.glb']:
 old=GLB(oldfolder/filename);new=GLB(newfolder/filename);assert old.j['materials']==new.j['materials'];assert old.j['skins']==new.j['skins'];assert np.array_equal(old.acc(old.j['skins'][0]['inverseBindMatrices']),new.acc(new.j['skins'][0]['inverseBindMatrices']))
 for node in old.j['nodes']:
  if 'mesh' not in node:continue
  name=node['name'];a=old.mesh(name);b=new.mesh(name);assert len(a['primitives'])==len(b['primitives'])
  for x,y in zip(a['primitives'],b['primitives']):
   ix=old.acc(x['indices']).ravel();iy=new.acc(y['indices']).ravel();assert len(ix)==len(iy);assert x['material']==y['material'];assert x['attributes'].keys()==y['attributes'].keys()
   for attr in x['attributes']:
    u=old.acc(x['attributes'][attr]);v=new.acc(y['attributes'][attr])
    if name=='Jacket_Body' and attr=='NORMAL':continue
    assert np.array_equal(u[ix],v[iy]),(filename,name,attr)
    if name!='Jacket_Body':assert np.array_equal(u,v),(filename,name,attr,'Unrelated array changed')
 if 'Idle' in filename:
  assert old.j['animations'][0]['channels']==new.j['animations'][0]['channels']
  for a,b in zip(old.j['animations'][0]['samplers'],new.j['animations'][0]['samplers']):
   for key in ['input','output']:assert np.array_equal(old.acc(a[key]),new.acc(b[key]))
 else:assert not new.j.get('animations')
 for a,b in zip(old.j['images'],new.j['images']):
  av=old.j['bufferViews'][a['bufferView']];bv=new.j['bufferViews'][b['bufferView']];assert old.bin[av.get('byteOffset',0):av.get('byteOffset',0)+av['byteLength']]==new.bin[bv.get('byteOffset',0):bv.get('byteOffset',0)+bv['byteLength']]
 rows.append({'file':filename,'sha256':hashlib.sha256(new.b).hexdigest(),'onlyBodyNormalsChange':True,'allGeometryUvWeightsMaterialsBindsAndImagesExact':True,'unrelated28ModulesExact':True})
report={'status':'V11E_LOD2_SCOPED_EXPORT_PASS_ROOT_VISUAL_PENDING','rows':rows};(newfolder/'export_preservation_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
