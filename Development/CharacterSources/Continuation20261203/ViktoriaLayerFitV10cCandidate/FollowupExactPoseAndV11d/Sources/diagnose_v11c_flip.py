from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent
exec((s/'verify_scoped_v8.py').read_text(encoding='utf-8-sig').split('old=GLB(')[0]);base=s.parents[1]/'models/candidates';rows=[]
for candidate,folder in [('v10c','viktoria_layer_fit_v10c_20261203'),('v11c','viktoria_inner_shirt_fit_v11c_20261203')]:
 g=GLB(base/folder/'Viktoria_LOD0_Idle_Time0.glb');p=g.mesh('Shirt_Body')['primitives'][0];a=p['attributes'];rest=g.acc(a['POSITION']).astype(float);rest[:,0]*=-1;ix=g.acc(p['indices']).reshape(-1,3)[:,[0,2,1]];j=g.acc(a['JOINTS_0']);w=g.acc(a['WEIGHTS_0']);n=np.cross(rest[ix[:,1]]-rest[ix[:,0]],rest[ix[:,2]]-rest[ix[:,0]])
 for label in ['extreme','idle_mid']:
  mats=np.asarray(json.loads((s/f'v10c_{label}_actual_pose.skin.json').read_text())['worldSkinMatrices']).reshape(49,4,4).transpose(0,2,1);pos=np.load(s/f'{candidate}_{label}_render_Shirt_Body.npz')['position'];mat=np.zeros((len(rest),3,3))
  for k in range(4):mat+=mats[j[:,k],:3,:3]*w[:,k,None,None]
  pn=np.cross(pos[ix[:,1]]-pos[ix[:,0]],pos[ix[:,2]]-pos[ix[:,0]]);ex=np.einsum('tij,tj->ti',mat[ix].mean(axis=1),n);bad=np.flatnonzero(np.einsum('ti,ti->t',pn,ex)<-1e-14);fail=[]
  for ti in bad:
   ids=ix[ti];fail.append({'triangle':int(ti),'restBlender':[[-p[0],-p[2],p[1]] for p in rest[ids]],'weights':[{g.j['nodes'][g.j['skins'][0]['joints'][int(b)]]['name']:float(value) for b,value in zip(j[v],w[v]) if value>1e-8} for v in ids],'restAreaMm2':float(np.linalg.norm(n[ti])/2*1e6),'posedAreaMm2':float(np.linalg.norm(pn[ti])/2*1e6)})
  rows.append({'candidate':candidate,'pose':label,'inversions':len(bad),'failures':fail})
(s/'v11c_flip_diagnosis.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
