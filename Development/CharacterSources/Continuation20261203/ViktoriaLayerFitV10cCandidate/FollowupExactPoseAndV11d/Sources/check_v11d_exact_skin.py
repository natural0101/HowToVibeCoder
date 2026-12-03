from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent
exec((s/'verify_scoped_v8.py').read_text(encoding='utf-8-sig').split('old=GLB(')[0]);o=s.parents[1]/'models/candidates/viktoria_inner_shirt_fit_v11d_20261203';g=GLB(o/'Viktoria_LOD0_Idle_Time0.glb');rows=[]
for label in ['extreme','idle_mid']:
 mats=np.asarray(json.loads((s/f'v10c_{label}_actual_pose.skin.json').read_text())['worldSkinMatrices']).reshape(49,4,4).transpose(0,2,1)
 for name in ['Shirt_Body','Jacket_Sleeve_L','Jacket_Sleeve_R']:
  p=g.mesh(name)['primitives'][0];a=p['attributes'];rest=g.acc(a['POSITION']).astype(float);rest[:,0]*=-1;ix=g.acc(p['indices']).reshape(-1,3)[:,[0,2,1]];j=g.acc(a['JOINTS_0']);w=g.acc(a['WEIGHTS_0']);pos=np.load(s/f'v11d_{label}_render_{name}.npz')['position'];mat=np.zeros((len(rest),3,3))
  for k in range(4):mat+=mats[j[:,k],:3,:3]*w[:,k,None,None]
  n=np.cross(rest[ix[:,1]]-rest[ix[:,0]],rest[ix[:,2]]-rest[ix[:,0]]);pn=np.cross(pos[ix[:,1]]-pos[ix[:,0]],pos[ix[:,2]]-pos[ix[:,0]]);expected=np.einsum('tij,tj->ti',mat[ix].mean(axis=1),n);bad=int(np.sum(np.einsum('ti,ti->t',pn,expected)<-1e-14));invalid=int(np.sum((abs(w.sum(1)-1)>1e-5)|(w<0).any(1)|((w>1e-8).sum(1)>4)));rows.append({'pose':label,'module':name,'invertedTriangles':bad,'invalidSkinVertices':invalid});assert bad==invalid==0,(rows[-1],np.flatnonzero(np.einsum('ti,ti->t',pn,expected)<-1e-14).tolist())
before=json.loads((s/'v10c_hem_normal_attribution.json').read_text());after=json.loads((s/'v11d_hem_normal_attribution.json').read_text());selected=[r for r in after if r['pixel'][1]==505 and r['module']=='Jacket_Sleeve_R'];angles=[a for r in selected for a in r['cornerNormalFaceAngleDeg']];assert max(angles)<3
receipt={'status':'CAPTURED_UNITY_EXTREME_IDLE_SKIN_AND_HEM_NORMAL_PASS_VISUAL_PENDING','rows':rows,'hemSampleCornerMaxAngleBeforeDeg':max(a for r in before if r['pixel'][1]==505 for a in r['cornerNormalFaceAngleDeg']),'hemSampleCornerMaxAngleAfterDeg':max(angles),'predictedExposedShirtPixelsInCollarCrop':json.loads((s/'v11d_predicted_surface_attribution.json').read_text())[0]['visibleMeshes'].get('Shirt_Body',0)}
(o/'exact_skin_and_hem_receipt.json').write_text(json.dumps(receipt,indent=2));print(json.dumps(receipt))
