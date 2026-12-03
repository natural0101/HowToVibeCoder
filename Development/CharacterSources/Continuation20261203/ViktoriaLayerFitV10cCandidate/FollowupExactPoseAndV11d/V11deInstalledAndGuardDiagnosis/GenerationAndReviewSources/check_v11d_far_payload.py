from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent
exec((s/'verify_scoped_v11d.py').read_text().split('old=GLB(')[0])
out=base/'viktoria_inner_shirt_fit_v11d_lods_20261203';rows=[]
for lod in [1,2]:
 idle=GLB(out/f'Viktoria_LOD{lod}_Idle_Time0.glb');neutral=GLB(out/f'Viktoria_LOD{lod}_Neutral.glb');assert not neutral.j.get('animations');assert idle.j['materials']==neutral.j['materials'];assert idle.j['skins']==neutral.j['skins'];assert np.array_equal(idle.acc(idle.j['skins'][0]['inverseBindMatrices']),neutral.acc(neutral.j['skins'][0]['inverseBindMatrices']))
 for node in idle.j['nodes']:
  if 'mesh' not in node:continue
  a=idle.mesh(node['name']);b=neutral.mesh(node['name']);assert len(a['primitives'])==len(b['primitives'])
  for x,y in zip(a['primitives'],b['primitives']):
   assert x['material']==y['material'] and x['attributes'].keys()==y['attributes'].keys();assert np.array_equal(idle.acc(x['indices']),neutral.acc(y['indices']))
   for k in x['attributes']:assert np.array_equal(idle.acc(x['attributes'][k]),neutral.acc(y['attributes'][k])),(lod,node['name'],k)
 for label in ['extreme','idle_mid']:
  snap=json.loads((s/f'v10c_{label}_actual_pose.skin.json').read_text());mats=np.asarray(snap['worldSkinMatrices']).reshape(49,4,4).transpose(0,2,1);assert snap['jointNames']==[neutral.j['nodes'][i]['name'] for i in neutral.j['skins'][0]['joints']]
  for name in ['Shirt_Body','Jacket_Sleeve_L','Jacket_Sleeve_R']:
   p=neutral.mesh(name)['primitives'][0];a=p['attributes'];rest=neutral.acc(a['POSITION']).astype(float);rest[:,0]*=-1;ix=neutral.acc(p['indices']).reshape(-1,3)[:,[0,2,1]];j=neutral.acc(a['JOINTS_0']);w=neutral.acc(a['WEIGHTS_0']);h=np.column_stack([rest,np.ones(len(rest))]);pos=np.zeros((len(rest),4));mat=np.zeros((len(rest),3,3))
   for k in range(4):pos+=np.einsum('vij,vj->vi',mats[j[:,k]],h)*w[:,k,None];mat+=mats[j[:,k],:3,:3]*w[:,k,None,None]
   pos=pos[:,:3];n=np.cross(rest[ix[:,1]]-rest[ix[:,0]],rest[ix[:,2]]-rest[ix[:,0]]);pn=np.cross(pos[ix[:,1]]-pos[ix[:,0]],pos[ix[:,2]]-pos[ix[:,0]]);expected=np.einsum('tij,tj->ti',mat[ix].mean(axis=1),n);badix=np.flatnonzero(np.einsum('ti,ti->t',pn,expected)<-1e-14);bad=len(badix);invalid=int(np.sum((abs(w.sum(1)-1)>1e-5)|(w<0).any(1)|((w>1e-8).sum(1)>4)));rows.append({'lod':lod,'pose':label,'module':name,'invertedTriangles':bad,'invertedTriangleIds':badix.tolist(),'invertedRestTrianglePositions':rest[ix[badix]].tolist(),'invalidSkinVertices':invalid})
report={'status':'FAR_NEUTRAL_PAYLOAD_DIAGNOSTIC_PENDING' if any(r['invertedTriangles'] or r['invalidSkinVertices'] for r in rows) else 'FAR_NEUTRAL_PAYLOAD_STRUCTURAL_PASS_UNITY_VISUAL_PENDING','idleNeutralAll29MeshAttributesMaterialsBindsExact':True,'neutralAnimationsAbsent':True,'capturedUnityMatrixChecks':rows,'payloadSha256':{f'Viktoria_LOD{i}_Neutral.glb':hashlib.sha256((out/f'Viktoria_LOD{i}_Neutral.glb').read_bytes()).hexdigest() for i in [1,2]}}
(out/'far_payload_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
