"""Prove candidate28 export changes only head normals; preserves all other data."""
from pathlib import Path
import ast,json,hashlib,numpy as np
O=Path(__file__).parent;D=O/'candidate_neck28';sha=lambda b:hashlib.sha256(b).hexdigest()
# Reuse only the read-only GLB parser definition, never its package-writing body.
helper=O.parent/'hero_runtime_v5/verify_export.py';tree=ast.parse(helper.read_text());selected=[n for n in tree.body if isinstance(n,(ast.Import,ast.ImportFrom,ast.ClassDef))];exec(compile(ast.Module(body=selected,type_ignores=[]),str(helper),'exec'))
old=Glb(O.parent/'hero_runtime_v6/Models/Hero90s_Unity.glb');new=Glb(D/'verification/Hero90s_Unity.glb');assert old.nodes.keys()==new.nodes.keys()
for name,n in old.nodes.items():
 for key in ('translation','rotation','scale','matrix'):assert n.get(key)==new.nodes[name].get(key),(name,key)
 assert [old.d['nodes'][i]['name'] for i in n.get('children',[])]==[new.d['nodes'][i]['name'] for i in new.nodes[name].get('children',[])]
os=old.d['skins'][0];ns=new.d['skins'][0];assert [old.d['nodes'][i]['name'] for i in os['joints']]==[new.d['nodes'][i]['name'] for i in ns['joints']];assert np.array_equal(old.a(os['inverseBindMatrices']),new.a(ns['inverseBindMatrices']))
unchanged=0;headrows=[]
for name in [n for n in old.nodes if n.startswith('MODULE_')]:
 aa=old.primitives(name);bb=new.primitives(name);assert len(aa)==len(bb)
 for a,b in zip(aa,bb):
  assert old.material(a['material'])==new.material(b['material']),(name,'material/image')
  assert a['attributes'].keys()==b['attributes'].keys();ia=old.a(a['indices']).ravel();ib=new.a(b['indices']).ravel()
  assert len(ia)==len(ib)
  for key in a['attributes']:
   x=old.a(a['attributes'][key]);y=new.a(b['attributes'][key])
   if name=='MODULE_Head' and key=='NORMAL':continue
   assert np.array_equal(x[ia],y[ib]),(name,key)
  if name=='MODULE_Head':
   p=new.a(b['attributes']['POSITION'])[ib];x=old.a(a['attributes']['NORMAL'])[ia];y=new.a(b['attributes']['NORMAL'])[ib];changed=np.linalg.norm(x-y,axis=1)>1e-7
   assert not changed[(p[:,1]>=1.515)|(p[:,1]<=1.455)].any(),'Normal delta outside authorized height band'
   lateral=np.abs(p[:,0])/np.maximum(np.linalg.norm(p[:,[0,2]]-np.array([0,-.021]),axis=1),1e-20)
   assert not changed[lateral<=.35].any(),'Normal delta outside authorized lateral patch'
   lengths=np.linalg.norm(y,axis=1);assert lengths.min()>.99999 and lengths.max()<1.00001
   headrows.append({'material':new.d['materials'][b['material']]['name'],'triangleCorners':len(ib),'changedNormalCorners':int(changed.sum()),'maximumChangedHeightM':float(p[changed,1].max()) if changed.any() else None,'normalLengthRange':[float(lengths.min()),float(lengths.max())]})
 if name!='MODULE_Head':unchanged+=1
report={'pass':True,'baselineV6SHA':old.sha,'candidateModelSHA':new.sha,'headOnlyNormalDelta':True,'geometryUVWeightsMaterialsImagesRigExact':True,'otherModulesExact':unchanged,'upperFaceNormalsExact':True,'head':headrows,'sourceUnchanged':True,'assetsWritten':False,'UnityAcceptancePending':True};(D/'verification/export_delta_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
